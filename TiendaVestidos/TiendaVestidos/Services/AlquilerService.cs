using Npgsql;
using TiendaVestidos.Data;
using TiendaVestidos.Models;
using TiendaVestidos.Models.ViewModels;
using static TiendaVestidos.Services.Formato;

namespace TiendaVestidos.Services;

// Reglas del negocio de los alquileres: disponibilidad, registro en transacción y cambios de estado.
public sealed class AlquilerService(Db db)
{
    // Registra la cabecera y todos los detalles en UNA transacción.
    // Si cualquier verificación o INSERT falla, se revierte todo (no queda un alquiler a medias).
    public async Task<Resultado> RegistrarAsync(AlquilerNuevo vm)
    {
        var errores = ValidarFormulario(vm);
        if (errores.Count > 0) return Resultado.Error(errores);

        await using var cn = await db.AbrirAsync();
        await using var tx = await cn.BeginTransactionAsync();

        // Cliente y empleado deben existir y estar activos.
        var clienteActivo = await Db.EscalarAsync<bool?>(cn, tx, "SELECT activo FROM cliente WHERE id_cliente = @id", ("id", vm.IdCliente));
        if (clienteActivo != true) errores.Add("El cliente elegido no existe o está inactivo.");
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

            // Precio y garantía: si no se escriben, se copia el valor vigente del vestido (precio histórico).
            var precio = d.PrecioAlquiler ?? v.Precio;
            var garantia = d.Garantia ?? v.Garantia;
            if (d.Descuento > precio)
                errores.Add($"{v.Nombre}: el descuento ({Bs(d.Descuento)}) no puede ser mayor al precio ({Bs(precio)}).");
            filas.Add((d, precio, garantia));
        }

        if (errores.Count > 0)
        {
            await tx.RollbackAsync();
            return Resultado.Error(errores.Distinct());
        }

        var idAlquiler = await AlquilerRepositorio.InsertarCabeceraAsync(cn, tx, vm.IdCliente, vm.IdEmpleado, vm.Observaciones);
        foreach (var (d, precio, garantia) in filas)
            await AlquilerRepositorio.InsertarDetalleAsync(cn, tx, idAlquiler, d.IdVestido,
                d.FechaInicio!.Value, d.FechaFin!.Value, precio, d.Descuento, garantia);

        await tx.CommitAsync();
        return Resultado.Ok(idAlquiler, $"Alquiler N.º {idAlquiler} guardado: {filas.Count.Contar("vestido reservado", "vestidos reservados")}.");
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
        foreach (var c in await Disponibilidad.AlquileresQueSeCruzanAsync(cn, tx, idVestido, inicio, fin))
        {
            mensajes.Add(c.Estado == Estados.Detalle.Entregado && c.Fin < Hoy
                ? $"{nombre}: salió en el alquiler N.º {c.Id} y todavía no volvió (debía volver el {F(c.Fin!.Value)})."
                : $"{nombre}: no está libre; ya está {Estados.Texto(c.Estado).ToLower()} del {F(c.Inicio)} al {F(c.Fin!.Value)} (alquiler N.º {c.Id}).");
        }
        foreach (var m in await Disponibilidad.MantenimientosQueSeCruzanAsync(cn, tx, idVestido, inicio, fin))
        {
            var hasta = m.Fin is DateOnly f ? $"al {F(f)}" : "sin fecha de fin";
            mensajes.Add($"{nombre}: va a estar en arreglo del {F(m.Inicio)} {hasta}.");
        }
        return mensajes;
    }

    // RESERVADO -> ENTREGADO: el cliente se lleva los vestidos.
    public async Task<Resultado> EntregarAsync(int id)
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
        if (errores.Count > 0) return Resultado.Error(errores);

        await AlquilerRepositorio.CambiarEstadoDetallesAsync(cn, tx, id, Estados.Detalle.Reservado, Estados.Detalle.Entregado);
        await AlquilerRepositorio.CambiarEstadoAsync(cn, tx, id, Estados.Alquiler.Entregado);
        await tx.CommitAsync();
        return Resultado.Ok(id, $"Alquiler N.º {id} entregado: {problemas.Count.Contar("vestido salió", "vestidos salieron")} de la tienda.");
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
    public async Task<Resultado> CancelarAsync(int id)
    {
        await using var cn = await db.AbrirAsync();
        await using var tx = await cn.BeginTransactionAsync();

        var estado = await AlquilerRepositorio.EstadoBloqueadoAsync(cn, tx, id);
        if (estado is null) return Resultado.Error("El alquiler no existe.");
        if (estado != Estados.Alquiler.Reservado)
            return Resultado.Error($"Este alquiler no se puede cancelar porque está {Estados.Texto(estado).ToLower()}. Si los vestidos ya salieron, registre la devolución.");

        await AlquilerRepositorio.CambiarEstadoDetallesAsync(cn, tx, id, Estados.Detalle.Reservado, Estados.Detalle.Cancelado);
        await AlquilerRepositorio.CambiarEstadoAsync(cn, tx, id, Estados.Alquiler.Cancelado);

        var resumen = await AlquilerRepositorio.ResumenAsync(cn, tx, id);
        await tx.CommitAsync();

        var aviso = resumen is { PagadoAlquiler: > 0 } || resumen is { GarantiaEnCaja: > 0 }
            ? $" El cliente había pagado {Bs(resumen.PagadoAlquiler)} de alquiler y {Bs(resumen.GarantiaEnCaja)} de garantía: revise los pagos."
            : "";
        return Resultado.Ok(id, $"Alquiler N.º {id} cancelado. Los vestidos quedan libres para esas fechas.{aviso}");
    }
}
