using TiendaVestidos.Data;
using TiendaVestidos.Models;
using static TiendaVestidos.Services.Formato;

namespace TiendaVestidos.Services;

// Pagos: controla que no se cobre ni se devuelva de más.
// El alquiler, la garantía y las multas se controlan por separado.
public sealed class PagoService(Db db)
{
    public async Task<Resultado> RegistrarAsync(Pago p)
    {
        var errores = new List<string>();
        if (!Estados.Pago.Metodos.Contains(p.MetodoPago)) errores.Add("El método de pago no es válido.");
        if (!Estados.Pago.Conceptos.Contains(p.Concepto)) errores.Add("El concepto del pago no es válido.");
        if (p.Monto <= 0) errores.Add("El monto debe ser mayor a cero.");
        if (Decimal.Round(p.Monto, 2) != p.Monto) errores.Add("El monto admite hasta dos decimales.");
        if (p.MetodoPago != "EFECTIVO" && string.IsNullOrWhiteSpace(p.Referencia))
            errores.Add("Para pagos por QR, transferencia o tarjeta escriba la referencia (número de transacción).");
        if (string.Equals(p.Referencia?.Trim(), Estados.Pago.PagadoConGarantia, StringComparison.OrdinalIgnoreCase))
            errores.Add("Esa referencia la usa el sistema para lo que se paga con la garantía. Escriba otra.");
        if (errores.Count > 0) return Resultado.Error(errores);

        await using var cn = await db.AbrirAsync();
        await using var tx = await cn.BeginTransactionAsync();

        // Se bloquea el alquiler para que dos pagos simultáneos no superen el saldo.
        var estado = await AlquilerRepositorio.EstadoBloqueadoAsync(cn, tx, p.IdAlquiler);
        if (estado is null) return Resultado.Error("El alquiler no existe.");
        var r = (await AlquilerRepositorio.ResumenAsync(cn, tx, p.IdAlquiler))!;

        if (estado == Estados.Alquiler.Cancelado && !Estados.Pago.EsSalida(p.Concepto))
            return Resultado.Error("El alquiler está cancelado: solo se puede devolver al cliente lo que pagó.");

        string? error = p.Concepto switch
        {
            Estados.Pago.Anticipo when estado != Estados.Alquiler.Reservado =>
                "El anticipo se cobra antes de la entrega (alquiler RESERVADO). Use el concepto ALQUILER.",
            Estados.Pago.Anticipo or Estados.Pago.Alquiler when r.SaldoAlquiler <= 0 =>
                "El alquiler ya está pagado por completo.",
            Estados.Pago.Anticipo or Estados.Pago.Alquiler when p.Monto > r.SaldoAlquiler =>
                $"El monto supera el saldo pendiente del alquiler ({Bs(r.SaldoAlquiler)}).",
            Estados.Pago.Garantia when estado == Estados.Alquiler.Finalizado =>
                "La garantía se cobra antes o al entregar los vestidos; este alquiler ya está FINALIZADO.",
            Estados.Pago.Garantia when r.GarantiaPorCobrar <= 0 =>
                "La garantía de este alquiler ya fue cobrada por completo.",
            Estados.Pago.Garantia when p.Monto > r.GarantiaPorCobrar =>
                $"El monto supera la garantía pendiente de cobro ({Bs(r.GarantiaPorCobrar)}).",
            Estados.Pago.DevolucionGarantia when estado == Estados.Alquiler.Entregado =>
                "La garantía se devuelve cuando los vestidos vuelven a la tienda (registre antes las devoluciones).",
            Estados.Pago.DevolucionGarantia when r.GarantiaEnCaja <= 0 =>
                "No hay garantía cobrada para devolver.",
            Estados.Pago.DevolucionGarantia when p.Monto > r.GarantiaEnCaja =>
                $"No se puede devolver más de la garantía cobrada que queda ({Bs(r.GarantiaEnCaja)}).",
            Estados.Pago.DevolucionGarantia when estado == Estados.Alquiler.Finalizado && r.Deuda > 0 && p.Monto > Math.Max(0, r.GarantiaEnCaja - r.Deuda) =>
                $"El cliente todavía debe {Bs(r.Deuda)}. Use «Devolver al cliente»: primero paga la deuda con la garantía y devuelve el resto.",
            Estados.Pago.DevolucionPago when estado != Estados.Alquiler.Cancelado =>
                "Lo pagado del alquiler se devuelve solo si la reserva se canceló y no se llevó el vestido.",
            Estados.Pago.DevolucionPago when r.PagadoAlquiler <= 0 =>
                "No hay nada pagado del alquiler para devolver.",
            Estados.Pago.DevolucionPago when p.Monto > r.PagadoAlquiler =>
                $"No se puede devolver más de lo pagado ({Bs(r.PagadoAlquiler)}).",
            Estados.Pago.Multa when r.MultasPendientes <= 0 =>
                "El alquiler no tiene multas pendientes de pago.",
            Estados.Pago.Multa when p.Monto > r.MultasPendientes =>
                $"El monto supera las multas pendientes ({Bs(r.MultasPendientes)}).",
            _ => null
        };
        if (error is not null) return Resultado.Error(error);

        var id = await PagoRepositorio.InsertarAsync(cn, tx, p);
        await tx.CommitAsync();

        var saldo = p.Concepto is Estados.Pago.Anticipo or Estados.Pago.Alquiler
            ? $" Saldo pendiente del alquiler: {Bs(r.SaldoAlquiler - p.Monto)}." : "";
        return Resultado.Ok(id, $"Pago {Estados.Texto(p.Concepto).ToLower()} de {Bs(p.Monto)} registrado.{saldo}");
    }

    // «Devolver al cliente», cuando ya no hay vestidos fuera:
    //  - alquiler CANCELADO (no se llevó el vestido): se le devuelve lo pagado y la garantía;
    //  - alquiler FINALIZADO: con la garantía se paga lo que debe (saldo y multas) y se devuelve el resto.
    //    Pagar con la garantía son dos movimientos que se compensan (el pago y la salida de la garantía),
    //    marcados «Pagado con la garantía»: no entra ni sale plata de la caja.
    public async Task<Resultado> DevolverAlClienteAsync(int idAlquiler, string metodo, string? referencia)
    {
        if (!Estados.Pago.Metodos.Contains(metodo)) return Resultado.Error("El método de pago no es válido.");
        if (metodo != "EFECTIVO" && string.IsNullOrWhiteSpace(referencia))
            return Resultado.Error("Para devolver por QR, transferencia o tarjeta escriba el número de transacción.");

        await using var cn = await db.AbrirAsync();
        await using var tx = await cn.BeginTransactionAsync();
        var estado = await AlquilerRepositorio.EstadoBloqueadoAsync(cn, tx, idAlquiler);
        if (estado is null) return Resultado.Error("El alquiler no existe.");
        if (estado is not (Estados.Alquiler.Cancelado or Estados.Alquiler.Finalizado))
            return Resultado.Error("Se devuelve al cliente cuando el alquiler terminó o se canceló.");
        var r = (await AlquilerRepositorio.ResumenAsync(cn, tx, idAlquiler))!;

        async Task Mover(decimal monto, string concepto, string metodoPago, string? refe)
        {
            if (monto > 0)
                await PagoRepositorio.InsertarAsync(cn, tx, new Pago { IdAlquiler = idAlquiler, Monto = monto, MetodoPago = metodoPago, Concepto = concepto, Referencia = refe });
        }

        var partes = new List<string>();
        decimal entregado;
        if (estado == Estados.Alquiler.Cancelado)
        {
            entregado = Math.Max(0, r.PagadoAlquiler) + r.GarantiaEnCaja;
            if (entregado <= 0) return Resultado.Error("No hay nada que devolver.");
            await Mover(Math.Max(0, r.PagadoAlquiler), Estados.Pago.DevolucionPago, metodo, referencia);
            await Mover(r.GarantiaEnCaja, Estados.Pago.DevolucionGarantia, metodo, referencia);
            if (r.PagadoAlquiler > 0) partes.Add($"{Bs(r.PagadoAlquiler)} que había pagado");
            if (r.GarantiaEnCaja > 0) partes.Add($"{Bs(r.GarantiaEnCaja)} de garantía");
        }
        else
        {
            if (r.GarantiaEnCaja <= 0) return Resultado.Error("No queda garantía para devolver.");
            var paraSaldo = Math.Min(Math.Max(0, r.SaldoAlquiler), r.GarantiaEnCaja);
            var paraMultas = Math.Min(Math.Max(0, r.MultasPendientes), r.GarantiaEnCaja - paraSaldo);
            await Mover(paraSaldo, Estados.Pago.Alquiler, "EFECTIVO", Estados.Pago.PagadoConGarantia);
            await Mover(paraMultas, Estados.Pago.Multa, "EFECTIVO", Estados.Pago.PagadoConGarantia);
            await Mover(paraSaldo + paraMultas, Estados.Pago.DevolucionGarantia, "EFECTIVO", Estados.Pago.PagadoConGarantia);
            entregado = r.GarantiaEnCaja - paraSaldo - paraMultas;
            await Mover(entregado, Estados.Pago.DevolucionGarantia, metodo, referencia);
            if (paraSaldo > 0) partes.Add($"se pagaron {Bs(paraSaldo)} del alquiler");
            if (paraMultas > 0) partes.Add($"se pagaron {Bs(paraMultas)} de multas");
            var sigueDebiendo = r.Deuda - paraSaldo - paraMultas;
            partes.Add(entregado > 0 ? $"se le devuelven {Bs(entregado)}" : "no queda nada para devolverle");
            if (sigueDebiendo > 0) partes.Add($"todavía debe {Bs(sigueDebiendo)}");
        }
        await tx.CommitAsync();
        return Resultado.Ok(idAlquiler, estado == Estados.Alquiler.Cancelado
            ? $"Devuelto al cliente: {string.Join(" y ", partes)} ({Bs(entregado)} en total)."
            : $"Con la garantía de {Bs(r.GarantiaEnCaja)}: {string.Join(", ", partes)}.");
    }
}

// Devoluciones: una por detalle entregado. Cambia el detalle a DEVUELTO,
// manda la prenda a mantenimiento si volvió manchada o dañada y finaliza el alquiler cuando corresponde.
public sealed class DevolucionService(Db db)
{
    public async Task<Resultado> RegistrarAsync(Devolucion d, bool enviarAMantenimiento)
    {
        if (!Estados.Devolucion.EstadosVestido.Contains(d.EstadoVestido))
            return Resultado.Error("El estado del vestido no es válido.");

        await using var cn = await db.AbrirAsync();
        await using var tx = await cn.BeginTransactionAsync();

        // Primero se bloquea el alquiler: si dos personas reciben a la vez los vestidos del mismo alquiler,
        // la segunda espera y ve lo que hizo la primera (así el alquiler se finaliza bien).
        var idAlquiler = await Db.EscalarAsync<int?>(cn, tx, "SELECT id_alquiler FROM detalle_alquiler WHERE id_detalle = @id", ("id", d.IdDetalle));
        if (idAlquiler is null) return Resultado.Error("El detalle de alquiler no existe.");
        if (await AlquilerRepositorio.EstadoBloqueadoAsync(cn, tx, idAlquiler.Value) != Estados.Alquiler.Entregado)
            return Resultado.Error("Solo se reciben vestidos de un alquiler entregado.");

        var detalles = await Db.ListarAsync(cn, tx, """
            SELECT d.estado, d.id_alquiler, d.id_vestido, d.fecha_inicio, d.fecha_fin, v.nombre,
                   EXISTS (SELECT 1 FROM devolucion x WHERE x.id_detalle = d.id_detalle) AS tiene_devolucion
            FROM detalle_alquiler d JOIN vestido v ON v.id_vestido = d.id_vestido
            WHERE d.id_detalle = @id
            FOR UPDATE OF d
            """, r => new DetalleADevolver(r.Valor<string>("estado"), r.Valor<int>("id_alquiler"), r.Valor<int>("id_vestido"),
                       r.Valor<DateOnly>("fecha_inicio"), r.Valor<DateOnly>("fecha_fin"), r.Valor<string>("nombre"),
                       r.Valor<bool>("tiene_devolucion")),
            ("id", d.IdDetalle));
        if (detalles.Count == 0) return Resultado.Error("El detalle de alquiler no existe.");
        var x = detalles[0];

        var errores = new List<string>();
        if (x.TieneDevolucion) errores.Add($"{x.Nombre}: este vestido ya tiene una devolución registrada.");
        else if (x.Estado != Estados.Detalle.Entregado)
            errores.Add($"{x.Nombre}: está {Estados.Texto(x.Estado).ToLower()}; solo se recibe un vestido que salió de la tienda.");
        if (d.FechaDevolucion < x.Inicio) errores.Add($"La fecha de devolución no puede ser anterior al inicio del alquiler ({F(x.Inicio)}).");
        if (d.FechaDevolucion > Hoy) errores.Add("La fecha de devolución no puede ser futura.");
        if (d.MultaRetraso < 0 || d.MultaDanio < 0) errores.Add("Las multas no pueden ser negativas.");
        if (Decimal.Round(d.MultaRetraso, 2) != d.MultaRetraso || Decimal.Round(d.MultaDanio, 2) != d.MultaDanio)
            errores.Add("Las multas admiten hasta dos decimales.");
        if (d.MultaRetraso > 0 && d.FechaDevolucion <= x.Fin)
            errores.Add($"No corresponde multa por retraso: se devuelve hasta la fecha prevista ({F(x.Fin)}).");
        if (d.MultaDanio > 0 && d.EstadoVestido == "BUENO")
            errores.Add("Si el vestido volvió en buen estado, no corresponde multa por daño.");
        if (errores.Count > 0) return Resultado.Error(errores);

        await DevolucionRepositorio.InsertarAsync(cn, tx, d);
        await Db.EjecutarAsync(cn, tx, "UPDATE detalle_alquiler SET estado = 'DEVUELTO' WHERE id_detalle = @id", ("id", d.IdDetalle));

        var mensajes = new List<string> { $"{x.Nombre} quedó recibido." };

        // Prenda manchada -> LAVADO; dañada -> REPARACION. Queda en estado MANTENIMIENTO hasta finalizarlo.
        if (enviarAMantenimiento && d.EstadoVestido != "BUENO")
        {
            var tipo = d.EstadoVestido == "MANCHADO" ? "LAVADO" : "REPARACION";
            await MantenimientoRepositorio.InsertarAsync(cn, tx, new Mantenimiento
            {
                IdVestido = x.IdVestido, Tipo = tipo, FechaInicio = d.FechaDevolucion, Costo = 0,
                Estado = Estados.Mantenimiento.Pendiente,
                Descripcion = $"Generado al devolver el alquiler N.º {x.IdAlquiler}: vestido {Estados.Texto(d.EstadoVestido).ToLower()}.",
            });
            await MantenimientoRepositorio.SincronizarEstadoVestidoAsync(cn, tx, x.IdVestido);
            mensajes.Add($"Se creó un mantenimiento de {Estados.Texto(tipo).ToLower()} pendiente.");
        }

        // Si ya no quedan vestidos reservados ni entregados, el alquiler se FINALIZA (cierre de la entrega física).
        var pendientes = await Db.EscalarAsync<int>(cn, tx, """
            SELECT COUNT(*)::int FROM detalle_alquiler WHERE id_alquiler = @id AND estado IN ('RESERVADO', 'ENTREGADO')
            """, ("id", x.IdAlquiler));
        if (pendientes == 0)
        {
            await AlquilerRepositorio.CambiarEstadoAsync(cn, tx, x.IdAlquiler, Estados.Alquiler.Finalizado);
            mensajes.Add($"Volvieron todos los vestidos: el alquiler N.º {x.IdAlquiler} quedó terminado.");
        }
        else mensajes.Add($"Faltan {pendientes.Contar("vestido", "vestidos")} por devolver en el alquiler N.º {x.IdAlquiler}.");

        var multa = d.MultaRetraso + d.MultaDanio;
        if (multa > 0) mensajes.Add($"Hay una multa de {Bs(multa)}: cóbrela con «Cobrar» en el alquiler.");

        await tx.CommitAsync();
        return Resultado.Ok(x.IdAlquiler, string.Join(" ", mensajes));
    }

    private sealed record DetalleADevolver(string Estado, int IdAlquiler, int IdVestido, DateOnly Inicio, DateOnly Fin, string Nombre, bool TieneDevolucion);
}

// Mantenimiento: valida fechas y choques con alquileres, y coordina el estado de la prenda.
public sealed class MantenimientoService(Db db)
{
    public async Task<Resultado> RegistrarAsync(Mantenimiento m) => await GuardarAsync(m, nuevo: true);

    public async Task<Resultado> ActualizarAsync(Mantenimiento m) => await GuardarAsync(m, nuevo: false);

    // Deshacer «Ya está listo»: el arreglo vuelve a como estaba (estado y fecha de fin anteriores).
    public async Task<Resultado> ReabrirAsync(int id, string estado, DateOnly? fechaFin)
    {
        var m = await new MantenimientoRepositorio(db).ObtenerAsync(id);
        if (m is null || m.Estado != Estados.Mantenimiento.Finalizado) return Resultado.Error("Ya no se puede deshacer: el arreglo no está terminado.");
        if (estado != Estados.Mantenimiento.Pendiente && estado != Estados.Mantenimiento.EnProceso) return Resultado.Error("No se puede deshacer.");
        m.Estado = estado;
        m.FechaFin = fechaFin;
        return await GuardarAsync(m, nuevo: false, reabrir: true);
    }

    private async Task<Resultado> GuardarAsync(Mantenimiento m, bool nuevo, bool reabrir = false)
    {
        await using var cn = await db.AbrirAsync();
        await using var tx = await cn.BeginTransactionAsync();

        // Un arreglo no cambia de vestido: al editar se usa el de la base, no el que manda el formulario.
        if (!nuevo)
        {
            var delArreglo = await Db.EscalarAsync<int?>(cn, tx, "SELECT id_vestido FROM mantenimiento WHERE id_mantenimiento = @id", ("id", m.IdMantenimiento));
            if (delArreglo is null) return Resultado.Error("El mantenimiento no existe.");
            m.IdVestido = delArreglo.Value;
        }

        var vestidos = await Disponibilidad.BloquearVestidosAsync(cn, tx, [m.IdVestido]);
        if (vestidos.Count == 0) return Resultado.Error("El vestido no existe.");
        var v = vestidos[0];

        if (!nuevo)
        {
            var anterior = await Db.EscalarAsync<string?>(cn, tx,
                "SELECT estado FROM mantenimiento WHERE id_mantenimiento = @id FOR UPDATE", ("id", m.IdMantenimiento));
            if (anterior is null) return Resultado.Error("El mantenimiento no existe.");
            if (anterior == Estados.Mantenimiento.Finalizado && !reabrir)
                return Resultado.Error("Este arreglo ya está terminado y no se puede cambiar.");
        }

        var errores = await ValidarAsync(cn, tx, m, v.Nombre, v.Estado);
        if (errores.Count > 0) return Resultado.Error(errores);

        var id = m.IdMantenimiento;
        if (nuevo) id = await MantenimientoRepositorio.InsertarAsync(cn, tx, m);
        else await MantenimientoRepositorio.ActualizarAsync(cn, tx, m);
        await MantenimientoRepositorio.SincronizarEstadoVestidoAsync(cn, tx, m.IdVestido);
        var estadoVestido = await Db.EscalarAsync<string>(cn, tx, "SELECT estado FROM vestido WHERE id_vestido = @id", ("id", m.IdVestido));
        await tx.CommitAsync();

        return Resultado.Ok(id, $"{(nuevo ? "Arreglo registrado" : "Arreglo guardado")}: {v.Nombre} {(estadoVestido == Estados.Vestido.Mantenimiento ? "está en arreglo y no se puede alquilar por ahora" : "se puede alquilar")}.");
    }

    private static async Task<List<string>> ValidarAsync(Npgsql.NpgsqlConnection cn, Npgsql.NpgsqlTransaction tx, Mantenimiento m, string nombre, string estadoVestido)
    {
        var errores = new List<string>();
        if (!Estados.Mantenimiento.Tipos.Contains(m.Tipo)) errores.Add("El tipo de mantenimiento no es válido.");
        if (!Estados.Mantenimiento.Todos.Contains(m.Estado)) errores.Add("El estado del mantenimiento no es válido.");
        if (m.FechaFin is DateOnly fin && fin < m.FechaInicio) errores.Add("La fecha de fin no puede ser anterior a la fecha de inicio.");
        if (m.Costo < 0) errores.Add("El costo no puede ser negativo.");
        if (Decimal.Round(m.Costo, 2) != m.Costo) errores.Add("El costo admite hasta dos decimales.");

        if (m.Estado == Estados.Mantenimiento.Finalizado)
        {
            if (m.FechaFin is null) errores.Add("Para marcarlo como terminado indique la fecha en que se terminó.");
            else if (m.FechaFin > Hoy) errores.Add("No se puede finalizar con una fecha de fin futura.");
        }
        else
        {
            if (estadoVestido == Estados.Vestido.Baja) errores.Add($"{nombre} está dado de baja; no se le programan arreglos.");
            if (m.Estado == Estados.Mantenimiento.EnProceso && m.FechaInicio > Hoy)
                errores.Add("Un arreglo que ya empezó no puede tener fecha de inicio futura; déjelo «por empezar».");

            // Un mantenimiento abierto no puede chocar con reservas o entregas del vestido.
            foreach (var c in await Disponibilidad.AlquileresQueSeCruzanAsync(cn, tx, m.IdVestido, m.FechaInicio, m.FechaFin))
                errores.Add($"{nombre} está {Estados.Texto(c.Estado).ToLower()} del {F(c.Inicio)} al {F(c.Fin!.Value)} (alquiler N.º {c.Id}); " +
                            "elija otras fechas o espere la devolución.");
        }
        return errores;
    }

    // PENDIENTE -> EN_PROCESO (si estaba programado a futuro, empieza hoy).
    public async Task<Resultado> IniciarAsync(int id)
    {
        var m = await ObtenerAbiertoAsync(id);
        if (m is null) return Resultado.Error("El mantenimiento no existe o ya está finalizado.");
        if (m.Estado != Estados.Mantenimiento.Pendiente) return Resultado.Error("Este arreglo ya empezó.");
        if (m.FechaInicio > Hoy) m.FechaInicio = Hoy;
        if (m.FechaFin is DateOnly f && f < m.FechaInicio) m.FechaFin = null;
        m.Estado = Estados.Mantenimiento.EnProceso;
        return await ActualizarAsync(m);
    }

    // -> FINALIZADO con fecha de fin = hoy (o la fecha prevista, si ya pasó). El vestido vuelve a OPERATIVO.
    public async Task<Resultado> FinalizarAsync(int id)
    {
        var m = await ObtenerAbiertoAsync(id);
        if (m is null) return Resultado.Error("El mantenimiento no existe o ya está finalizado.");
        if (m.FechaInicio > Hoy)
            return Resultado.Error($"El mantenimiento empieza el {F(m.FechaInicio)}; no se puede finalizar antes de empezar.");
        if (m.FechaFin is null || m.FechaFin > Hoy) m.FechaFin = Hoy;
        m.Estado = Estados.Mantenimiento.Finalizado;
        return await ActualizarAsync(m);
    }

    private async Task<Mantenimiento?> ObtenerAbiertoAsync(int id)
    {
        var m = await new MantenimientoRepositorio(db).ObtenerAsync(id);
        return m is { Abierto: true } ? m : null;
    }
}
