using Npgsql;
using TiendaVestidos.Data;
using TiendaVestidos.Models;
using TiendaVestidos.Models.ViewModels;
using static TiendaVestidos.Services.Formato;

namespace TiendaVestidos.Services;

// Reglas del negocio de los alquileres: disponibilidad, registro en transacción y cambios de estado.
public sealed class AlquilerService(Db db, ReglasTienda reglas)
{
    // Registra la cabecera y todos los detalles en UNA transacción.
    // Si cualquier verificación o INSERT falla, se revierte todo (no queda un alquiler a medias).
    // Se cobra por día: el precio del vestido es por día y el detalle guarda el total (precio por día × días).
    // esAdmin: solo el administrador cambia el precio o la garantía; el empleado puede descontar hasta el
    // porcentaje de Ajustes › Reglas de la tienda.
    // reservasWebMaximas: solo para las reservas del portal (cuántas puede tener el cliente a la vez).
    public async Task<Resultado> RegistrarAsync(AlquilerNuevo vm, bool esAdmin, int? reservasWebMaximas = null)
    {
        var errores = ValidarFormulario(vm);
        var r = reglas.Actuales;
        if (errores.Count > 0) return Resultado.Error(errores);

        await using var cn = await db.AbrirAsync();
        await using var tx = await cn.BeginTransactionAsync();

        // Cliente y empleado deben existir y estar activos. La fila del cliente queda bloqueada:
        // si manda dos reservas a la vez, la segunda espera a la primera y cuenta bien cuántas tiene.
        var clienteActivo = await Db.EscalarAsync<bool?>(cn, tx, "SELECT activo FROM cliente WHERE id_cliente = @id FOR UPDATE", ("id", vm.IdCliente));
        if (clienteActivo != true) errores.Add("El cliente elegido no existe o está inactivo.");
        if (reservasWebMaximas is int maximo && clienteActivo == true)
        {
            var tiene = await Db.EscalarAsync<int>(cn, tx,
                "SELECT COUNT(*)::int FROM alquiler WHERE id_cliente = @c AND estado = 'RESERVADO'", ("c", vm.IdCliente));
            if (tiene >= maximo)
                return Resultado.Error($"Ya tiene {tiene} {(tiene == 1 ? "reserva" : "reservas")} sin retirar; por internet se pueden tener hasta {maximo} a la vez.");
        }
        var empleadoActivo = await Db.EscalarAsync<bool?>(cn, tx, "SELECT activo FROM empleado WHERE id_empleado = @id", ("id", vm.IdEmpleado));
        if (empleadoActivo != true) errores.Add("El empleado elegido no existe o está inactivo.");

        // Se bloquean las filas de los vestidos y se verifica la disponibilidad otra vez, justo antes de guardar.
        var ids = vm.Detalles.Select(d => d.IdVestido).Distinct().ToArray();
        var vestidos = (await Disponibilidad.BloquearVestidosAsync(cn, tx, ids)).ToDictionary(v => v.Id);

        var filas = new List<(DetalleNuevo D, decimal Precio, decimal Garantia)>();
        foreach (var d in vm.Detalles)
        {
            if (!vestidos.TryGetValue(d.IdVestido, out var v))
            {
                errores.Add("Uno de los vestidos elegidos ya no existe.");
                continue;
            }
            var inicio = d.FechaInicio!.Value;
            var fin = d.FechaFin!.Value;

            if (v.Estado != Estados.Vestido.Operativo)
                errores.Add($"{v.Nombre}: está {Estados.Texto(v.Estado).ToLower()}; solo se alquilan vestidos que están en la tienda listos para usar.");

            errores.AddRange(await ConflictosAsync(cn, tx, d.IdVestido, v.Nombre, inicio, fin));

            // Precio por día y garantía: si no se escriben (o no es el administrador), se copia el valor vigente del vestido.
            var porDia = esAdmin ? d.PrecioAlquiler ?? v.Precio : v.Precio;
            var garantia = esAdmin ? d.Garantia ?? v.Garantia : v.Garantia;
            var dias = DetalleAlquiler.DiasDeAlquiler(inicio, fin);
            var precio = porDia * dias;
            if (d.Descuento > precio)
                errores.Add($"{v.Nombre}: el descuento ({Bs(d.Descuento)}) no puede ser mayor al precio ({Bs(precio)}).");
            else if (!esAdmin && d.Descuento > Math.Round(precio * r.DescuentoMaximoEmpleado / 100m, 2))
                errores.Add($"{v.Nombre}: el descuento máximo que puede dar es {r.DescuentoMaximoEmpleado} % ({Bs(Math.Round(precio * r.DescuentoMaximoEmpleado / 100m, 2))}). Para más, pídaselo al administrador.");
            filas.Add((d, precio, garantia));
        }

        if (errores.Count > 0)
        {
            await tx.RollbackAsync();
            return Resultado.Error(errores.Distinct());
        }

        var idAlquiler = await AlquilerRepositorio.InsertarCabeceraAsync(cn, tx, vm.IdCliente, vm.IdEmpleado, vm.Observaciones);
        var totalAlquiler = filas.Sum(f => f.Precio - f.D.Descuento);
        foreach (var (d, precio, garantia) in filas)
            await AlquilerRepositorio.InsertarDetalleAsync(cn, tx, idAlquiler, d.IdVestido,
                d.FechaInicio!.Value, d.FechaFin!.Value, precio, d.Descuento, garantia);

        await tx.CommitAsync();
        return Resultado.Ok(idAlquiler, $"Alquiler N.º {idAlquiler} guardado: {filas.Count.Contar("vestido reservado", "vestidos reservados")} por {Bs(totalAlquiler)}.");
    }

    // Validaciones que no necesitan la base de datos.
    private static List<string> ValidarFormulario(AlquilerNuevo vm)
    {
        var errores = new List<string>();
        if (vm.Detalles.Count == 0)
        {
            errores.Add("Agregue al menos un vestido al alquiler.");
            return errores;
        }

        for (var i = 0; i < vm.Detalles.Count; i++)
        {
            var d = vm.Detalles[i];
            var fila = $"Fila {i + 1}";
            if (d.FechaInicio is null || d.FechaFin is null) continue;   // ya lo informa la validación del modelo
            if (d.FechaFin < d.FechaInicio)
                errores.Add($"{fila}: la fecha de fin no puede ser anterior a la fecha de inicio.");
            if (d.FechaInicio < Hoy)
                errores.Add($"{fila}: no se puede reservar en fechas pasadas (inicio {F(d.FechaInicio.Value)}).");
            if (d.FechaInicio > Hoy.AddYears(1))
                errores.Add($"{fila}: se reserva con hasta un año de anticipación.");
            if (d.FechaFin >= d.FechaInicio && DetalleAlquiler.DiasDeAlquiler(d.FechaInicio.Value, d.FechaFin.Value) > Fechas.DiasMaximos)
                errores.Add($"{fila}: un vestido se alquila por {Fechas.DiasMaximos} días como máximo.");
            if (d.Descuento < 0)
                errores.Add($"{fila}: el descuento no puede ser negativo.");
            if (d.PrecioAlquiler is decimal p && Decimal.Round(p, 2) != p || Decimal.Round(d.Descuento, 2) != d.Descuento
                || d.Garantia is decimal g && Decimal.Round(g, 2) != g)
                errores.Add($"{fila}: los montos admiten hasta dos decimales.");

            // El mismo vestido dos veces en el mismo alquiler con fechas que se cruzan.
            for (var j = 0; j < i; j++)
            {
                var o = vm.Detalles[j];
                if (o.IdVestido == d.IdVestido && o.FechaInicio <= d.FechaFin && o.FechaFin >= d.FechaInicio)
                    errores.Add($"Filas {j + 1} y {i + 1}: el mismo vestido está repetido con fechas que se cruzan.");
            }
        }
        return errores;
    }

    // Mensajes de los alquileres y mantenimientos que impiden usar el vestido en el intervalo.
    private static async Task<List<string>> ConflictosAsync(NpgsqlConnection cn, NpgsqlTransaction tx, int idVestido, string nombre, DateOnly inicio, DateOnly fin)
    {
        var mensajes = new List<string>();
        foreach (var c in await Disponibilidad.AlquileresQueSeCruzanAsync(cn, tx, idVestido, inicio, fin, Disponibilidad.DiasParaLavar))
        {
            var seCruzan = c.Inicio <= fin && c.Fin >= inicio;
            mensajes.Add(c.Estado == Estados.Detalle.Entregado && c.Fin < Hoy
                ? $"{nombre}: salió en el alquiler N.º {c.Id} y todavía no volvió (debía volver el {F(c.Fin!.Value)})."
                : seCruzan
                    ? $"{nombre}: no está libre; ya está {Estados.Texto(c.Estado).ToLower()} del {F(c.Inicio)} al {F(c.Fin!.Value)} (alquiler N.º {c.Id})."
                    : $"{nombre}: está {Estados.Texto(c.Estado).ToLower()} del {F(c.Inicio)} al {F(c.Fin!.Value)} (alquiler N.º {c.Id}) y entre un alquiler y otro se deja un día libre para lavarlo.");
        }
        foreach (var m in await Disponibilidad.MantenimientosQueSeCruzanAsync(cn, tx, idVestido, inicio, fin))
        {
            var hasta = m.Fin is DateOnly f ? $"al {F(f)}" : "sin fecha de fin";
            mensajes.Add($"{nombre}: va a estar en arreglo del {F(m.Inicio)} {hasta}.");
        }
        return mensajes;
    }

    // RESERVADO -> ENTREGADO: el cliente se lleva los vestidos.
    // Reglas: se entrega desde el día anterior al inicio, y con el alquiler pagado y la garantía cobrada.
    // forzar (solo el administrador): entrega aunque falte cobrar.
    public async Task<Resultado> EntregarAsync(int id, bool forzar = false)
    {
        await using var cn = await db.AbrirAsync();
        await using var tx = await cn.BeginTransactionAsync();

        var estado = await AlquilerRepositorio.EstadoBloqueadoAsync(cn, tx, id);
        if (estado is null) return Resultado.Error("El alquiler no existe.");
        if (estado != Estados.Alquiler.Reservado)
            return Resultado.Error($"Este alquiler no se puede entregar porque está {Estados.Texto(estado).ToLower()}. Solo se entregan los reservados.");

        // La prenda debe estar en la tienda: operativa y sin otra entrega pendiente de devolución.
        var problemas = await Db.ListarAsync(cn, tx, """
            SELECT v.nombre, v.estado,
                   (SELECT MIN(o.id_alquiler) FROM detalle_alquiler o
                    WHERE o.id_vestido = d.id_vestido AND o.estado = 'ENTREGADO') AS otro
            FROM detalle_alquiler d JOIN vestido v ON v.id_vestido = d.id_vestido
            WHERE d.id_alquiler = @id AND d.estado = 'RESERVADO'
            """, r => (Nombre: r.Valor<string>("nombre"), Estado: r.Valor<string>("estado"), Otro: r.Valor<int?>("otro")), ("id", id));

        var errores = new List<string>();
        foreach (var p in problemas)
        {
            if (p.Estado != Estados.Vestido.Operativo)
                errores.Add($"{p.Nombre}: está {Estados.Texto(p.Estado).ToLower()}; no se puede entregar.");
            if (p.Otro is int otro)
                errores.Add($"{p.Nombre}: todavía no volvió del alquiler N.º {otro}.");
        }
        if (problemas.Count == 0) errores.Add("El alquiler no tiene vestidos reservados para entregar.");

        var inicio = await Db.EscalarAsync<DateOnly?>(cn, tx,
            "SELECT MIN(fecha_inicio) FROM detalle_alquiler WHERE id_alquiler = @id AND estado = 'RESERVADO'", ("id", id));
        if (inicio is DateOnly ini && ini > Hoy.AddDays(1))
            errores.Add($"Todavía no se puede entregar: el alquiler empieza el {F(ini)}. Se entrega desde el día anterior ({F(ini.AddDays(-1))}).");
        var fin = await Db.EscalarAsync<DateOnly?>(cn, tx,
            "SELECT MAX(fecha_fin) FROM detalle_alquiler WHERE id_alquiler = @id AND estado = 'RESERVADO'", ("id", id));
        if (fin is DateOnly fn && fn < Hoy && !forzar)
            errores.Add($"Las fechas de este alquiler ya pasaron (terminaba el {F(fn)}). Cancele la reserva y registre una nueva con las fechas de ahora.");

        var cuenta = (await AlquilerRepositorio.ResumenAsync(cn, tx, id))!;
        var aviso = "";
        if (cuenta.FaltaParaEntregar > 0)
        {
            var falta = new List<string>();
            if (cuenta.SaldoAlquiler > 0) falta.Add($"el alquiler ({Bs(cuenta.SaldoAlquiler)})");
            if (cuenta.GarantiaPorCobrar > 0) falta.Add($"la garantía ({Bs(cuenta.GarantiaPorCobrar)})");
            if (forzar) aviso = $" Se entregó sin cobrar {string.Join(" y ", falta)}.";
            else errores.Add($"Antes de entregar cobre {string.Join(" y ", falta)}.");
        }
        if (errores.Count > 0) return Resultado.Error(errores);

        await AlquilerRepositorio.CambiarEstadoDetallesAsync(cn, tx, id, Estados.Detalle.Reservado, Estados.Detalle.Entregado);
        await AlquilerRepositorio.CambiarEstadoAsync(cn, tx, id, Estados.Alquiler.Entregado);
        await tx.CommitAsync();
        return Resultado.Ok(id, $"Alquiler N.º {id} entregado: {problemas.Count.Contar("vestido salió", "vestidos salieron")} de la tienda.{aviso}");
    }

    // Deshacer una entrega hecha por error: ENTREGADO -> RESERVADO, solo si todavía no volvió ningún vestido.
    public async Task<Resultado> DeshacerEntregaAsync(int id)
    {
        await using var cn = await db.AbrirAsync();
        await using var tx = await cn.BeginTransactionAsync();

        var estado = await AlquilerRepositorio.EstadoBloqueadoAsync(cn, tx, id);
        if (estado is null) return Resultado.Error("El alquiler no existe.");
        if (estado != Estados.Alquiler.Entregado)
            return Resultado.Error("Ya no se puede deshacer: el alquiler no está entregado.");
        var hayDevoluciones = await Db.EscalarAsync<bool>(cn, tx, """
            SELECT EXISTS (SELECT 1 FROM devolucion dv JOIN detalle_alquiler d ON d.id_detalle = dv.id_detalle
                           WHERE d.id_alquiler = @id)
            """, ("id", id));
        if (hayDevoluciones)
            return Resultado.Error("Ya no se puede deshacer: alguno de los vestidos ya fue devuelto.");

        await AlquilerRepositorio.CambiarEstadoDetallesAsync(cn, tx, id, Estados.Detalle.Entregado, Estados.Detalle.Reservado);
        await AlquilerRepositorio.CambiarEstadoAsync(cn, tx, id, Estados.Alquiler.Reservado);
        await tx.CommitAsync();
        return Resultado.Ok(id, $"Se deshizo la entrega. El alquiler N.º {id} vuelve a estar reservado.");
    }

    // RESERVADO -> CANCELADO. Un alquiler ya entregado no se cancela: se registra la devolución.
    public async Task<Resultado> CancelarAsync(int id, bool soloSinPagos = false)
    {
        await using var cn = await db.AbrirAsync();
        await using var tx = await cn.BeginTransactionAsync();

        var estado = await AlquilerRepositorio.EstadoBloqueadoAsync(cn, tx, id);
        if (estado is null) return Resultado.Error("El alquiler no existe.");
        if (soloSinPagos && await Db.EscalarAsync<bool>(cn, tx, "SELECT EXISTS (SELECT 1 FROM pago WHERE id_alquiler = @id)", ("id", id)))
            return Resultado.Error("Esta reserva ya tiene pagos: para cancelarla, llame a la tienda.");
        if (estado != Estados.Alquiler.Reservado)
            return Resultado.Error($"Este alquiler no se puede cancelar porque está {Estados.Texto(estado).ToLower()}. Si los vestidos ya salieron, registre la devolución.");

        await AlquilerRepositorio.CambiarEstadoDetallesAsync(cn, tx, id, Estados.Detalle.Reservado, Estados.Detalle.Cancelado);
        await AlquilerRepositorio.CambiarEstadoAsync(cn, tx, id, Estados.Alquiler.Cancelado);

        var resumen = await AlquilerRepositorio.ResumenAsync(cn, tx, id);
        await tx.CommitAsync();

        var devolver = (resumen?.PagadoAlquiler ?? 0) + (resumen?.GarantiaEnCaja ?? 0);
        var aviso = devolver > 0
            ? $" Como no se llevó el vestido, hay que devolverle {Bs(devolver)}: use «Devolver al cliente»."
            : "";
        return Resultado.Ok(id, $"Alquiler N.º {id} cancelado. Los vestidos quedan libres para esas fechas.{aviso}");
    }

    // Reservas hechas desde el portal que no pagaron nada en el plazo (Ajustes › Reglas): se cancelan solas
    // para que los vestidos queden libres. Lo llama un servicio de fondo cada hora y la pantalla «Hoy».
    public async Task<int> VencerReservasWebAsync()
    {
        var horas = reglas.Actuales.HorasParaPagarAnticipo;
        await using var cn = await db.AbrirAsync();
        await using var tx = await cn.BeginTransactionAsync();
        var vencidas = await Db.ListarAsync(cn, tx, """
            SELECT a.id_alquiler FROM alquiler a
            WHERE a.estado = 'RESERVADO' AND a.observaciones LIKE @nota || '%'
              AND a.fecha_registro < now() - make_interval(hours => @horas)
              AND NOT EXISTS (SELECT 1 FROM pago p WHERE p.id_alquiler = a.id_alquiler)
            FOR UPDATE
            """, r => r.Valor<int>("id_alquiler"), ("nota", Estados.Alquiler.NotaReservaWeb), ("horas", horas));
        foreach (var id in vencidas)
        {
            // Ya con la fila bloqueada se mira otra vez: pudo entrar un anticipo mientras se esperaba.
            if (await Db.EscalarAsync<bool>(cn, tx, "SELECT EXISTS (SELECT 1 FROM pago WHERE id_alquiler = @id)", ("id", id))) continue;
            await AlquilerRepositorio.CambiarEstadoDetallesAsync(cn, tx, id, Estados.Detalle.Reservado, Estados.Detalle.Cancelado);
            await AlquilerRepositorio.CambiarEstadoAsync(cn, tx, id, Estados.Alquiler.Cancelado);
            await Db.EjecutarAsync(cn, tx, "UPDATE alquiler SET observaciones = observaciones || @mas WHERE id_alquiler = @id",
                ("id", id), ("mas", $" Se canceló sola: no pagó el anticipo en {horas} horas."));
        }
        await tx.CommitAsync();
        return vencidas.Count;
    }
}
