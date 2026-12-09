using Npgsql;
using TiendaVestidos.Models;
using TiendaVestidos.Models.ViewModels;

namespace TiendaVestidos.Data;

// Consultas de las tablas alquiler y detalle_alquiler: listados, ficha, historial y pendientes de devolución.
// Los métodos que reciben (cn, tx) se usan dentro de las transacciones de AlquilerService.
public sealed class AlquilerRepositorio(Db db)
{
    // Cabecera con datos del cliente, del empleado y totales de los detalles no cancelados.
    private const string Select = """
        SELECT a.id_alquiler, a.id_cliente, a.id_empleado, a.fecha_registro, a.estado, a.observaciones,
               c.nombres || ' ' || c.apellidos AS cliente, c.ci AS ci_cliente,
               e.nombres || ' ' || e.apellidos AS empleado,
               COUNT(d.id_detalle) FILTER (WHERE d.estado <> 'CANCELADO')::int AS cantidad,
               COALESCE(SUM(d.subtotal) FILTER (WHERE d.estado <> 'CANCELADO'), 0) AS total,
               MIN(d.fecha_inicio) AS fecha_inicio, MAX(d.fecha_fin) AS fecha_fin,
               string_agg(v.nombre, ', ' ORDER BY d.id_detalle) AS vestidos,
               GREATEST(COALESCE(SUM(d.subtotal) FILTER (WHERE d.estado <> 'CANCELADO'), 0)
                        - (SELECT COALESCE(SUM(CASE WHEN p.concepto = 'DEVOLUCION_PAGO' THEN -p.monto ELSE p.monto END), 0)
                           FROM pago p WHERE p.id_alquiler = a.id_alquiler AND p.concepto IN ('ANTICIPO', 'ALQUILER', 'DEVOLUCION_PAGO')), 0)
               + GREATEST((SELECT COALESCE(SUM(dv.total_multa), 0) FROM devolucion dv
                           JOIN detalle_alquiler x ON x.id_detalle = dv.id_detalle WHERE x.id_alquiler = a.id_alquiler)
                        - (SELECT COALESCE(SUM(p.monto), 0) FROM pago p WHERE p.id_alquiler = a.id_alquiler AND p.concepto = 'MULTA'), 0) AS deuda
        FROM alquiler a
        JOIN cliente c ON c.id_cliente = a.id_cliente
        JOIN empleado e ON e.id_empleado = a.id_empleado
        LEFT JOIN detalle_alquiler d ON d.id_alquiler = a.id_alquiler
        LEFT JOIN vestido v ON v.id_vestido = d.id_vestido
        """;

    private const string GroupBy = " GROUP BY a.id_alquiler, c.id_cliente, e.id_empleado ";

    private static Alquiler Mapear(NpgsqlDataReader r) => new()
    {
        IdAlquiler = r.Valor<int>("id_alquiler"),
        IdCliente = r.Valor<int>("id_cliente"),
        IdEmpleado = r.Valor<int>("id_empleado"),
        FechaRegistro = r.Valor<DateTime>("fecha_registro"),
        Estado = r.Valor<string>("estado"),
        Observaciones = r.Valor<string?>("observaciones"),
        Cliente = r.Valor<string>("cliente"),
        CiCliente = r.Valor<string>("ci_cliente"),
        Empleado = r.Valor<string>("empleado"),
        CantidadVestidos = r.Valor<int>("cantidad"),
        Total = r.Valor<decimal>("total"),
        FechaInicio = r.Valor<DateOnly?>("fecha_inicio"),
        FechaFin = r.Valor<DateOnly?>("fecha_fin"),
        Vestidos = r.Valor<string?>("vestidos"),
        Deuda = r.Valor<decimal>("deuda"),
    };

    public Task<List<Alquiler>> ListarAsync(string? estado, string? buscar, int? idCliente = null, int? idEmpleado = null) => db.ListarAsync($"""
        {Select}
        WHERE (@estado::text IS NULL OR a.estado = @estado)
          AND (@cliente::int IS NULL OR a.id_cliente = @cliente)
          AND (@empleado::int IS NULL OR a.id_empleado = @empleado)
          AND (@q::text IS NULL OR c.ci ILIKE '%' || @q || '%'
               OR (c.nombres || ' ' || c.apellidos) ILIKE '%' || @q || '%'
               OR a.id_alquiler::text = @q)
        {GroupBy}
        ORDER BY a.fecha_registro DESC, a.id_alquiler DESC
        """, Mapear, ("estado", estado.Limpio()), ("cliente", idCliente), ("empleado", idEmpleado), ("q", buscar.Limpio()));

    public Task<List<Alquiler>> UltimosAsync(int cantidad) => db.ListarAsync($"""
        {Select} {GroupBy}
        ORDER BY a.fecha_registro DESC, a.id_alquiler DESC
        LIMIT @n
        """, Mapear, ("n", cantidad));

    public async Task<Alquiler?> ObtenerAsync(int id)
    {
        var alquiler = await db.ObtenerAsync($"{Select} WHERE a.id_alquiler = @id {GroupBy}", Mapear, ("id", id));
        if (alquiler is null) return null;
        alquiler.Detalles = await ListarDetallesAsync(id);
        return alquiler;
    }

    // Detalles del alquiler, con la devolución si existe.
    public Task<List<DetalleAlquiler>> ListarDetallesAsync(int idAlquiler) => db.ListarAsync("""
        SELECT d.*, v.codigo, v.nombre AS nombre_vestido,
               dv.id_devolucion, dv.fecha_devolucion, dv.estado_vestido, dv.multa_retraso, dv.multa_danio,
               dv.total_multa, dv.observaciones AS obs_devolucion
        FROM detalle_alquiler d
        JOIN vestido v ON v.id_vestido = d.id_vestido
        LEFT JOIN devolucion dv ON dv.id_detalle = d.id_detalle
        WHERE d.id_alquiler = @id
        ORDER BY d.id_detalle
        """, MapearDetalle, ("id", idAlquiler));

    public Task<DetalleAlquiler?> ObtenerDetalleAsync(int idDetalle) => db.ObtenerAsync("""
        SELECT d.*, v.codigo, v.nombre AS nombre_vestido,
               dv.id_devolucion, dv.fecha_devolucion, dv.estado_vestido, dv.multa_retraso, dv.multa_danio,
               dv.total_multa, dv.observaciones AS obs_devolucion
        FROM detalle_alquiler d
        JOIN vestido v ON v.id_vestido = d.id_vestido
        LEFT JOIN devolucion dv ON dv.id_detalle = d.id_detalle
        WHERE d.id_detalle = @id
        """, MapearDetalle, ("id", idDetalle));

    private static DetalleAlquiler MapearDetalle(NpgsqlDataReader r) => new()
    {
        IdDetalle = r.Valor<int>("id_detalle"),
        IdAlquiler = r.Valor<int>("id_alquiler"),
        IdVestido = r.Valor<int>("id_vestido"),
        FechaInicio = r.Valor<DateOnly>("fecha_inicio"),
        FechaFin = r.Valor<DateOnly>("fecha_fin"),
        PrecioAlquiler = r.Valor<decimal>("precio_alquiler"),
        Descuento = r.Valor<decimal>("descuento"),
        Garantia = r.Valor<decimal>("garantia"),
        Subtotal = r.Valor<decimal>("subtotal"),
        Estado = r.Valor<string>("estado"),
        CodigoVestido = r.Valor<string>("codigo"),
        NombreVestido = r.Valor<string>("nombre_vestido"),
        Devolucion = r.Valor<int?>("id_devolucion") is int idDev ? new Devolucion
        {
            IdDevolucion = idDev,
            IdDetalle = r.Valor<int>("id_detalle"),
            FechaDevolucion = r.Valor<DateOnly>("fecha_devolucion"),
            EstadoVestido = r.Valor<string>("estado_vestido"),
            MultaRetraso = r.Valor<decimal>("multa_retraso"),
            MultaDanio = r.Valor<decimal>("multa_danio"),
            TotalMulta = r.Valor<decimal>("total_multa"),
            Observaciones = r.Valor<string?>("obs_devolucion"),
            FechaFinPrevista = r.Valor<DateOnly>("fecha_fin"),
        } : null,
    };

    // ---------- Saldos (reporte 4 y detalle del alquiler) ----------
    // Detalles, pagos y multas se agregan por separado (CTE) para no multiplicar filas
    // (misma idea que la consulta 18 del solucionario).
    private const string SqlResumen = """
        WITH det AS (
            SELECT id_alquiler, SUM(subtotal) AS total, SUM(garantia) AS garantia
            FROM detalle_alquiler WHERE estado <> 'CANCELADO' GROUP BY id_alquiler
        ), pag AS (
            SELECT id_alquiler,
                   SUM(CASE WHEN concepto = 'DEVOLUCION_PAGO' THEN -monto ELSE monto END)
                       FILTER (WHERE concepto IN ('ANTICIPO', 'ALQUILER', 'DEVOLUCION_PAGO')) AS alquiler,
                   SUM(monto) FILTER (WHERE concepto = 'GARANTIA') AS garantia,
                   SUM(monto) FILTER (WHERE concepto = 'DEVOLUCION_GARANTIA') AS devuelto,
                   SUM(monto) FILTER (WHERE concepto = 'MULTA') AS multa
            FROM pago GROUP BY id_alquiler
        ), mul AS (
            SELECT d.id_alquiler, SUM(dv.total_multa) AS total
            FROM devolucion dv JOIN detalle_alquiler d ON d.id_detalle = dv.id_detalle
            GROUP BY d.id_alquiler
        )
        SELECT a.id_alquiler, c.nombres || ' ' || c.apellidos AS cliente, a.estado,
               COALESCE(det.total, 0) AS total_alquiler, COALESCE(pag.alquiler, 0) AS pagado_alquiler,
               COALESCE(det.garantia, 0) AS garantia_exigida, COALESCE(pag.garantia, 0) AS garantia_cobrada,
               COALESCE(pag.devuelto, 0) AS garantia_devuelta,
               COALESCE(mul.total, 0) AS multas_total, COALESCE(pag.multa, 0) AS multas_pagadas
        FROM alquiler a
        JOIN cliente c ON c.id_cliente = a.id_cliente
        LEFT JOIN det ON det.id_alquiler = a.id_alquiler
        LEFT JOIN pag ON pag.id_alquiler = a.id_alquiler
        LEFT JOIN mul ON mul.id_alquiler = a.id_alquiler
        """;

    private static ResumenCuenta MapearResumen(NpgsqlDataReader r) => new()
    {
        IdAlquiler = r.Valor<int>("id_alquiler"),
        Cliente = r.Valor<string>("cliente"),
        Estado = r.Valor<string>("estado"),
        TotalAlquiler = r.Valor<decimal>("total_alquiler"),
        PagadoAlquiler = r.Valor<decimal>("pagado_alquiler"),
        GarantiaExigida = r.Valor<decimal>("garantia_exigida"),
        GarantiaCobrada = r.Valor<decimal>("garantia_cobrada"),
        GarantiaDevuelta = r.Valor<decimal>("garantia_devuelta"),
        MultasTotal = r.Valor<decimal>("multas_total"),
        MultasPagadas = r.Valor<decimal>("multas_pagadas"),
    };

    public Task<List<ResumenCuenta>> ResumenesAsync() =>
        db.ListarAsync($"{SqlResumen} WHERE a.estado <> 'CANCELADO' ORDER BY a.id_alquiler", MapearResumen);

    public Task<ResumenCuenta?> ResumenAsync(int id) =>
        db.ObtenerAsync($"{SqlResumen} WHERE a.id_alquiler = @id", MapearResumen, ("id", id));

    // Versión dentro de una transacción (para validar un pago justo antes de guardarlo).
    public static async Task<ResumenCuenta?> ResumenAsync(NpgsqlConnection cn, NpgsqlTransaction tx, int id) =>
        (await Db.ListarAsync(cn, tx, $"{SqlResumen} WHERE a.id_alquiler = @id", MapearResumen, ("id", id))).FirstOrDefault();

    // Reservas vigentes (sin retirar) de un cliente: para el límite de reservas por internet.
    public Task<int> ContarReservasAsync(int idCliente) => db.EscalarAsync<int>(
        "SELECT COUNT(*)::int FROM alquiler WHERE id_cliente = @c AND estado = 'RESERVADO'", ("c", idCliente));

    // ---------- Reporte 3: entregados pendientes de devolución ----------
    public Task<List<PendienteDevolucion>> PendientesDevolucionAsync() => db.ListarAsync("""
        SELECT d.id_detalle, d.id_alquiler, c.nombres || ' ' || c.apellidos AS cliente, c.telefono,
               v.codigo, v.nombre, d.fecha_inicio, d.fecha_fin,
               GREATEST(CURRENT_DATE - d.fecha_fin, 0) AS dias_retraso
        FROM detalle_alquiler d
        JOIN alquiler a ON a.id_alquiler = d.id_alquiler
        JOIN cliente c ON c.id_cliente = a.id_cliente
        JOIN vestido v ON v.id_vestido = d.id_vestido
        WHERE d.estado = 'ENTREGADO'
          AND NOT EXISTS (SELECT 1 FROM devolucion dv WHERE dv.id_detalle = d.id_detalle)
        ORDER BY d.fecha_fin, d.id_detalle
        """, r => new PendienteDevolucion
    {
        IdDetalle = r.Valor<int>("id_detalle"),
        IdAlquiler = r.Valor<int>("id_alquiler"),
        Cliente = r.Valor<string>("cliente"),
        Telefono = r.Valor<string?>("telefono"),
        CodigoVestido = r.Valor<string>("codigo"),
        NombreVestido = r.Valor<string>("nombre"),
        FechaInicio = r.Valor<DateOnly>("fecha_inicio"),
        FechaPrevista = r.Valor<DateOnly>("fecha_fin"),
        DiasRetraso = r.Valor<int>("dias_retraso"),
    });

    // Alquileres de un vestido (historial en la ficha del vestido).
    public Task<List<DetalleAlquiler>> DetallesPorVestidoAsync(int idVestido) => db.ListarAsync("""
        SELECT d.*, v.codigo, v.nombre AS nombre_vestido,
               dv.id_devolucion, dv.fecha_devolucion, dv.estado_vestido, dv.multa_retraso, dv.multa_danio,
               dv.total_multa, dv.observaciones AS obs_devolucion
        FROM detalle_alquiler d
        JOIN vestido v ON v.id_vestido = d.id_vestido
        LEFT JOIN devolucion dv ON dv.id_detalle = d.id_detalle
        WHERE d.id_vestido = @id
        ORDER BY d.fecha_inicio DESC
        """, MapearDetalle, ("id", idVestido));

    // ---------- Escrituras dentro de una transacción (las coordina AlquilerService) ----------

    public static Task<int> InsertarCabeceraAsync(NpgsqlConnection cn, NpgsqlTransaction tx, int idCliente, int idEmpleado, string? observaciones) =>
        Db.EscalarAsync<int>(cn, tx, """
            INSERT INTO alquiler (id_cliente, id_empleado, estado, observaciones)
            VALUES (@cliente, @empleado, 'RESERVADO', @obs)
            RETURNING id_alquiler
            """, ("cliente", idCliente), ("empleado", idEmpleado), ("obs", observaciones.Limpio()));

    // subtotal NO se inserta: PostgreSQL lo calcula (GENERATED ALWAYS AS precio_alquiler - descuento).
    public static Task<int> InsertarDetalleAsync(NpgsqlConnection cn, NpgsqlTransaction tx, int idAlquiler, int idVestido,
        DateOnly inicio, DateOnly fin, decimal precio, decimal descuento, decimal garantia) =>
        Db.EscalarAsync<int>(cn, tx, """
            INSERT INTO detalle_alquiler (id_alquiler, id_vestido, fecha_inicio, fecha_fin, precio_alquiler, descuento, garantia, estado)
            VALUES (@alquiler, @vestido, @inicio, @fin, @precio, @descuento, @garantia, 'RESERVADO')
            RETURNING id_detalle
            """, ("alquiler", idAlquiler), ("vestido", idVestido), ("inicio", inicio), ("fin", fin),
            ("precio", precio), ("descuento", descuento), ("garantia", garantia));

    // Lee y bloquea la cabecera para cambiar su estado sin que otra operación la modifique a la vez.
    public static async Task<string?> EstadoBloqueadoAsync(NpgsqlConnection cn, NpgsqlTransaction tx, int id) =>
        (await Db.ListarAsync(cn, tx, "SELECT estado FROM alquiler WHERE id_alquiler = @id FOR UPDATE",
            r => r.Valor<string>("estado"), ("id", id))).FirstOrDefault();

    public static Task<int> CambiarEstadoAsync(NpgsqlConnection cn, NpgsqlTransaction tx, int id, string estado) =>
        Db.EjecutarAsync(cn, tx, "UPDATE alquiler SET estado = @estado WHERE id_alquiler = @id", ("estado", estado), ("id", id));

    public static Task<int> CambiarEstadoDetallesAsync(NpgsqlConnection cn, NpgsqlTransaction tx, int idAlquiler, string desde, string hacia) =>
        Db.EjecutarAsync(cn, tx, "UPDATE detalle_alquiler SET estado = @hacia WHERE id_alquiler = @id AND estado = @desde",
            ("hacia", hacia), ("id", idAlquiler), ("desde", desde));

    public Task<int> ActualizarObservacionesAsync(int id, string? observaciones) =>
        db.EjecutarAsync("UPDATE alquiler SET observaciones = @obs WHERE id_alquiler = @id", ("obs", observaciones.Limpio()), ("id", id));
}
