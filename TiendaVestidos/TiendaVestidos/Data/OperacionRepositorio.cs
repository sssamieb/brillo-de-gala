using Npgsql;
using TiendaVestidos.Models;
using TiendaVestidos.Models.ViewModels;

namespace TiendaVestidos.Data;

// Consultas de pago, devolucion y mantenimiento (un repositorio por tabla, en este mismo archivo).
public sealed class PagoRepositorio(Db db)
{
    private const string Select = """
        SELECT p.id_pago, p.id_alquiler, p.fecha_pago, p.monto, p.metodo_pago, p.concepto, p.referencia,
               c.nombres || ' ' || c.apellidos AS cliente
        FROM pago p
        JOIN alquiler a ON a.id_alquiler = p.id_alquiler
        JOIN cliente c ON c.id_cliente = a.id_cliente
        """;

    private static Pago Mapear(NpgsqlDataReader r) => new()
    {
        IdPago = r.Valor<int>("id_pago"),
        IdAlquiler = r.Valor<int>("id_alquiler"),
        FechaPago = r.Valor<DateTime>("fecha_pago"),
        Monto = r.Valor<decimal>("monto"),
        MetodoPago = r.Valor<string>("metodo_pago"),
        Concepto = r.Valor<string>("concepto"),
        Referencia = r.Valor<string?>("referencia"),
        Cliente = r.Valor<string>("cliente"),
    };

    public Task<List<Pago>> ListarAsync(int? idAlquiler, string? concepto, string? metodo) => db.ListarAsync($"""
        {Select}
        WHERE (@alquiler::int IS NULL OR p.id_alquiler = @alquiler)
          AND (@concepto::text IS NULL OR p.concepto = @concepto)
          AND (@metodo::text IS NULL OR p.metodo_pago = @metodo)
        ORDER BY p.fecha_pago DESC, p.id_pago DESC
        """, Mapear, ("alquiler", idAlquiler), ("concepto", concepto.Limpio()), ("metodo", metodo.Limpio()));

    public static Task<int> InsertarAsync(NpgsqlConnection cn, NpgsqlTransaction tx, Pago p) => Db.EscalarAsync<int>(cn, tx, """
        INSERT INTO pago (id_alquiler, monto, metodo_pago, concepto, referencia)
        VALUES (@alquiler, @monto, @metodo, @concepto, @referencia)
        RETURNING id_pago
        """, ("alquiler", p.IdAlquiler), ("monto", p.Monto), ("metodo", p.MetodoPago), ("concepto", p.Concepto),
        ("referencia", p.Referencia.Limpio()));

    // Reporte 5: ingresos por alquiler = pagos ANTICIPO + ALQUILER del intervalo.
    // No incluye GARANTIA (dinero que se devuelve), DEVOLUCION_GARANTIA (salida) ni MULTA.
    // Lo devuelto al cancelar una reserva (DEVOLUCION_PAGO) se resta de los anticipos, que es lo que se devuelve.
    // El límite superior es exclusivo (hasta + 1 día) para incluir todas las horas del último día.
    public async Task<ReporteIngresos> IngresosAsync(DateOnly desde, DateOnly hasta)
    {
        var reporte = new ReporteIngresos { Desde = desde, Hasta = hasta };
        reporte.PorMetodo = await db.ListarAsync("""
            SELECT metodo_pago,
                   COALESCE(SUM(monto) FILTER (WHERE concepto = 'ANTICIPO'), 0)
                   - COALESCE(SUM(monto) FILTER (WHERE concepto = 'DEVOLUCION_PAGO'), 0) AS anticipos,
                   COALESCE(SUM(monto) FILTER (WHERE concepto = 'ALQUILER'), 0) AS alquileres
            FROM pago
            WHERE concepto IN ('ANTICIPO', 'ALQUILER', 'DEVOLUCION_PAGO')
              AND fecha_pago >= @desde AND fecha_pago < @hasta::date + 1
            GROUP BY metodo_pago
            ORDER BY SUM(monto) DESC, metodo_pago
            """, r => (r.Valor<string>("metodo_pago"), r.Valor<decimal>("anticipos"), r.Valor<decimal>("alquileres")),
            ("desde", desde), ("hasta", hasta));
        reporte.Pagos = await db.ListarAsync($"""
            {Select}
            WHERE p.concepto IN ('ANTICIPO', 'ALQUILER', 'DEVOLUCION_PAGO')
              AND p.fecha_pago >= @desde AND p.fecha_pago < @hasta::date + 1
            ORDER BY p.fecha_pago, p.id_pago
            """, Mapear, ("desde", desde), ("hasta", hasta));
        return reporte;
    }

    // Ingresos del mes actual para la página de inicio.
    public Task<decimal> IngresosMesActualAsync() => db.EscalarAsync<decimal>("""
        SELECT COALESCE(SUM(CASE WHEN concepto = 'DEVOLUCION_PAGO' THEN -monto ELSE monto END), 0) FROM pago
        WHERE concepto IN ('ANTICIPO', 'ALQUILER', 'DEVOLUCION_PAGO')
          AND fecha_pago >= date_trunc('month', CURRENT_DATE)
          AND fecha_pago < date_trunc('month', CURRENT_DATE) + INTERVAL '1 month'
        """);
}

public sealed class DevolucionRepositorio(Db db)
{
    public Task<List<Devolucion>> ListarAsync(string? estadoVestido) => db.ListarAsync("""
        SELECT dv.*, d.id_alquiler, d.id_vestido, d.fecha_fin, v.codigo, v.nombre,
               c.nombres || ' ' || c.apellidos AS cliente
        FROM devolucion dv
        JOIN detalle_alquiler d ON d.id_detalle = dv.id_detalle
        JOIN alquiler a ON a.id_alquiler = d.id_alquiler
        JOIN cliente c ON c.id_cliente = a.id_cliente
        JOIN vestido v ON v.id_vestido = d.id_vestido
        WHERE (@estado::text IS NULL OR dv.estado_vestido = @estado)
        ORDER BY dv.fecha_devolucion DESC, dv.id_devolucion DESC
        """, r => new Devolucion
    {
        IdDevolucion = r.Valor<int>("id_devolucion"),
        IdDetalle = r.Valor<int>("id_detalle"),
        FechaDevolucion = r.Valor<DateOnly>("fecha_devolucion"),
        EstadoVestido = r.Valor<string>("estado_vestido"),
        MultaRetraso = r.Valor<decimal>("multa_retraso"),
        MultaDanio = r.Valor<decimal>("multa_danio"),
        Observaciones = r.Valor<string?>("observaciones"),
        TotalMulta = r.Valor<decimal>("total_multa"),
        IdAlquiler = r.Valor<int>("id_alquiler"),
        IdVestido = r.Valor<int>("id_vestido"),
        CodigoVestido = r.Valor<string>("codigo"),
        NombreVestido = r.Valor<string>("nombre"),
        Cliente = r.Valor<string>("cliente"),
        FechaFinPrevista = r.Valor<DateOnly>("fecha_fin"),
    }, ("estado", estadoVestido.Limpio()));

    // total_multa NO se inserta: PostgreSQL lo calcula (multa_retraso + multa_danio).
    public static Task<int> InsertarAsync(NpgsqlConnection cn, NpgsqlTransaction tx, Devolucion d) => Db.EscalarAsync<int>(cn, tx, """
        INSERT INTO devolucion (id_detalle, fecha_devolucion, estado_vestido, multa_retraso, multa_danio, observaciones)
        VALUES (@detalle, @fecha, @estado, @retraso, @danio, @obs)
        RETURNING id_devolucion
        """, ("detalle", d.IdDetalle), ("fecha", d.FechaDevolucion), ("estado", d.EstadoVestido),
        ("retraso", d.MultaRetraso), ("danio", d.MultaDanio), ("obs", d.Observaciones.Limpio()));
}

public sealed class MantenimientoRepositorio(Db db)
{
    private const string Select = """
        SELECT m.*, v.codigo, v.nombre AS nombre_vestido, co.nombre AS color_vestido
        FROM mantenimiento m
        JOIN vestido v ON v.id_vestido = m.id_vestido
        JOIN color co ON co.id_color = v.id_color
        """;

    private static Mantenimiento Mapear(NpgsqlDataReader r) => new()
    {
        IdMantenimiento = r.Valor<int>("id_mantenimiento"),
        IdVestido = r.Valor<int>("id_vestido"),
        Tipo = r.Valor<string>("tipo"),
        FechaInicio = r.Valor<DateOnly>("fecha_inicio"),
        FechaFin = r.Valor<DateOnly?>("fecha_fin"),
        Costo = r.Valor<decimal>("costo"),
        Descripcion = r.Valor<string?>("descripcion"),
        Estado = r.Valor<string>("estado"),
        CodigoVestido = r.Valor<string>("codigo"),
        NombreVestido = r.Valor<string>("nombre_vestido"),
        ColorVestido = r.Valor<string?>("color_vestido"),
    };

    public Task<List<Mantenimiento>> ListarAsync(string? estado, string? tipo, int? idVestido) => db.ListarAsync($"""
        {Select}
        WHERE (@estado::text IS NULL OR m.estado = @estado)
          AND (@tipo::text IS NULL OR m.tipo = @tipo)
          AND (@vestido::int IS NULL OR m.id_vestido = @vestido)
        ORDER BY (m.estado = 'FINALIZADO'), m.fecha_inicio DESC, m.id_mantenimiento DESC
        """, Mapear, ("estado", estado.Limpio()), ("tipo", tipo.Limpio()), ("vestido", idVestido));

    public Task<Mantenimiento?> ObtenerAsync(int id) =>
        db.ObtenerAsync($"{Select} WHERE m.id_mantenimiento = @id", Mapear, ("id", id));

    public static Task<int> InsertarAsync(NpgsqlConnection cn, NpgsqlTransaction tx, Mantenimiento m) => Db.EscalarAsync<int>(cn, tx, """
        INSERT INTO mantenimiento (id_vestido, tipo, fecha_inicio, fecha_fin, costo, descripcion, estado)
        VALUES (@vestido, @tipo, @inicio, @fin, @costo, @descripcion, @estado)
        RETURNING id_mantenimiento
        """, ("vestido", m.IdVestido), ("tipo", m.Tipo), ("inicio", m.FechaInicio), ("fin", m.FechaFin),
        ("costo", m.Costo), ("descripcion", m.Descripcion.Limpio()), ("estado", m.Estado));

    public static Task<int> ActualizarAsync(NpgsqlConnection cn, NpgsqlTransaction tx, Mantenimiento m) => Db.EjecutarAsync(cn, tx, """
        UPDATE mantenimiento SET tipo = @tipo, fecha_inicio = @inicio, fecha_fin = @fin, costo = @costo,
               descripcion = @descripcion, estado = @estado
        WHERE id_mantenimiento = @id
        """, ("tipo", m.Tipo), ("inicio", m.FechaInicio), ("fin", m.FechaFin), ("costo", m.Costo),
        ("descripcion", m.Descripcion.Limpio()), ("estado", m.Estado), ("id", m.IdMantenimiento));

    // Coordina el estado de la prenda con sus mantenimientos:
    //  - BAJA no se toca (la decide el usuario en la ficha del vestido);
    //  - si tiene un mantenimiento abierto que ya empezó (inicio <= hoy) -> MANTENIMIENTO;
    //  - si no -> OPERATIVO. Un mantenimiento programado a futuro no cambia el estado,
    //    pero igual bloquea los alquileres en esas fechas (ver Disponibilidad).
    public static Task<int> SincronizarEstadoVestidoAsync(NpgsqlConnection cn, NpgsqlTransaction tx, int idVestido) =>
        Db.EjecutarAsync(cn, tx, """
            UPDATE vestido v SET estado = CASE
                WHEN EXISTS (SELECT 1 FROM mantenimiento m
                             WHERE m.id_vestido = v.id_vestido
                               AND m.estado IN ('PENDIENTE', 'EN_PROCESO')
                               AND m.fecha_inicio <= CURRENT_DATE)
                THEN 'MANTENIMIENTO' ELSE 'OPERATIVO' END
            WHERE v.id_vestido = @id AND v.estado <> 'BAJA'
            """, ("id", idVestido));
}
