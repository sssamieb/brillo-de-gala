using Npgsql;
using TiendaVestidos.Models;

namespace TiendaVestidos.Data;

// Consultas de la tabla vestido: catálogo con filtros, ficha, registrar, editar y estado.
public sealed class VestidoRepositorio(Db db)
{
    private const string Select = """
        SELECT v.id_vestido, v.codigo, v.nombre, v.descripcion, v.id_categoria, v.id_talla, v.id_color,
               v.precio_compra, v.precio_alquiler, v.garantia, v.fecha_adquisicion, v.estado,
               c.nombre AS categoria, t.nombre AS talla, co.nombre AS color,
               hoy.afuera, hoy.ocupado_hasta, arr.arreglo_hoy, arr.arreglo_hasta, prox.proxima_reserva
        FROM vestido v
        JOIN categoria c ON c.id_categoria = v.id_categoria
        JOIN talla t ON t.id_talla = v.id_talla
        JOIN color co ON co.id_color = v.id_color
        -- Dónde está el vestido HOY (para mostrar "Libre hoy", "Alquilado hasta…", "En arreglo hasta…").
        LEFT JOIN LATERAL (
            SELECT bool_or(d.estado = 'ENTREGADO') AS afuera, max(d.fecha_fin) AS ocupado_hasta
            FROM detalle_alquiler d JOIN alquiler a ON a.id_alquiler = d.id_alquiler
            WHERE d.id_vestido = v.id_vestido AND a.estado <> 'CANCELADO'
              AND (d.estado = 'ENTREGADO'
                   OR (d.estado = 'RESERVADO' AND d.fecha_inicio <= CURRENT_DATE AND d.fecha_fin >= CURRENT_DATE))
        ) hoy ON TRUE
        LEFT JOIN LATERAL (
            SELECT TRUE AS arreglo_hoy, max(COALESCE(m.fecha_fin, 'infinity'::date)) AS arreglo_hasta
            FROM mantenimiento m
            WHERE m.id_vestido = v.id_vestido AND m.estado IN ('PENDIENTE', 'EN_PROCESO')
              AND m.fecha_inicio <= CURRENT_DATE   -- ya empezó y nadie lo marcó como listo (aunque esté atrasado)
            HAVING COUNT(*) > 0
        ) arr ON TRUE
        LEFT JOIN LATERAL (
            SELECT min(d.fecha_inicio) AS proxima_reserva
            FROM detalle_alquiler d JOIN alquiler a ON a.id_alquiler = d.id_alquiler
            WHERE d.id_vestido = v.id_vestido AND a.estado <> 'CANCELADO'
              AND d.estado = 'RESERVADO' AND d.fecha_inicio > CURRENT_DATE
        ) prox ON TRUE
        """;

    public static Vestido Mapear(NpgsqlDataReader r) => new()
    {
        IdVestido = r.Valor<int>("id_vestido"),
        Codigo = r.Valor<string>("codigo"),
        Nombre = r.Valor<string>("nombre"),
        Descripcion = r.Valor<string?>("descripcion"),
        IdCategoria = r.Valor<int>("id_categoria"),
        IdTalla = r.Valor<int>("id_talla"),
        IdColor = r.Valor<int>("id_color"),
        PrecioCompra = r.Valor<decimal?>("precio_compra"),
        PrecioAlquiler = r.Valor<decimal>("precio_alquiler"),
        Garantia = r.Valor<decimal>("garantia"),
        FechaAdquisicion = r.Valor<DateOnly?>("fecha_adquisicion"),
        Estado = r.Valor<string>("estado"),
        Categoria = r.Valor<string>("categoria"),
        Talla = r.Valor<string>("talla"),
        Color = r.Valor<string>("color"),
        Afuera = r.Valor<bool?>("afuera") ?? false,
        OcupadoHasta = r.Valor<DateOnly?>("ocupado_hasta"),
        EnArregloHoy = r.Valor<bool?>("arreglo_hoy") ?? false,
        ArregloHasta = Fecha(r, "arreglo_hasta"),
        ProximaReserva = r.Valor<DateOnly?>("proxima_reserva"),
    };

    // 'infinity' (arreglo sin fecha de fin) no cabe en DateOnly: se lee como null = "sin fecha".
    private static DateOnly? Fecha(NpgsqlDataReader r, string columna)
    {
        var i = r.GetOrdinal(columna);
        if (r.IsDBNull(i)) return null;
        var d = r.GetFieldValue<DateOnly>(i);
        return d == DateOnly.MaxValue ? null : d;
    }

    public Task<List<Vestido>> ListarAsync(FiltroVestido f) => db.ListarAsync($"""
        {Select}
        WHERE (@q::text IS NULL OR v.codigo ILIKE '%' || @q || '%' OR v.nombre ILIKE '%' || @q || '%')
          AND (@cat::int IS NULL OR v.id_categoria = @cat)
          AND (@talla::int IS NULL OR v.id_talla = @talla)
          AND (@color::int IS NULL OR v.id_color = @color)
          AND (@estado::text IS NULL OR v.estado = @estado)
        ORDER BY v.codigo
        """, Mapear, ("q", f.Q.Limpio()), ("cat", f.IdCategoria), ("talla", f.IdTalla), ("color", f.IdColor), ("estado", f.Estado.Limpio()));

    // Vestidos que se pueden ofrecer en un alquiler nuevo (la disponibilidad por fechas se verifica al guardar).
    public Task<List<Vestido>> ListarOperativosAsync() =>
        db.ListarAsync($"{Select} WHERE v.estado = 'OPERATIVO' ORDER BY v.codigo", Mapear);

    public Task<List<Vestido>> ListarNoBajaAsync() =>
        db.ListarAsync($"{Select} WHERE v.estado <> 'BAJA' ORDER BY v.codigo", Mapear);

    public Task<Vestido?> ObtenerAsync(int id) =>
        db.ObtenerAsync($"{Select} WHERE v.id_vestido = @id", Mapear, ("id", id));

    // Reporte: vestidos disponibles en un intervalo, con filtros opcionales de categoría y talla.
    public Task<List<Vestido>> DisponiblesAsync(DateOnly inicio, DateOnly fin, int? idCategoria, int? idTalla) => db.ListarAsync($"""
        {Select}
        WHERE {Disponibilidad.CondicionLibre}
          AND (@cat::int IS NULL OR v.id_categoria = @cat)
          AND (@talla::int IS NULL OR v.id_talla = @talla)
        ORDER BY v.codigo
        """, Mapear, ("inicio", inicio), ("fin", fin), ("cat", idCategoria), ("talla", idTalla));

    // Siguiente código libre: VES + el número más alto usado + 1 (VES021, VES022...).
    public Task<string> SiguienteCodigoAsync() => db.EscalarAsync<string>("""
        SELECT 'VES' || lpad((COALESCE(MAX(substring(upper(codigo) FROM '^VES([0-9]+)$')::int), 0) + 1)::text, 3, '0')
        FROM vestido
        """);

    public Task<int> CrearAsync(Vestido v) => db.EscalarAsync<int>("""
        INSERT INTO vestido (codigo, nombre, descripcion, id_categoria, id_talla, id_color,
                             precio_compra, precio_alquiler, garantia, fecha_adquisicion, estado)
        VALUES (@codigo, @nombre, @descripcion, @cat, @talla, @color,
                @compra, @alquiler, @garantia, COALESCE(@adquisicion, CURRENT_DATE), @estado)
        RETURNING id_vestido
        """, Parametros(v));

    public Task<int> ActualizarAsync(Vestido v) => db.EjecutarAsync("""
        UPDATE vestido SET codigo = @codigo, nombre = @nombre, descripcion = @descripcion,
               id_categoria = @cat, id_talla = @talla, id_color = @color, precio_compra = @compra,
               precio_alquiler = @alquiler, garantia = @garantia, fecha_adquisicion = @adquisicion, estado = @estado
        WHERE id_vestido = @id
        """, [.. Parametros(v), ("id", v.IdVestido)]);

    // Al reactivar: OPERATIVO, o MANTENIMIENTO si tiene un arreglo abierto.
    public async Task SincronizarEstadoAsync(int id)
    {
        await using var cn = await db.AbrirAsync();
        await using var tx = await cn.BeginTransactionAsync();
        await MantenimientoRepositorio.SincronizarEstadoVestidoAsync(cn, tx, id);
        await tx.CommitAsync();
    }

    // Alquileres y mantenimientos que usan el vestido (si hay, no se puede eliminar).
    public Task<int> ContarReferenciasAsync(int id) => db.EscalarAsync<int>("""
        SELECT ((SELECT COUNT(*) FROM detalle_alquiler WHERE id_vestido = @id)
              + (SELECT COUNT(*) FROM mantenimiento WHERE id_vestido = @id))::int
        """, ("id", id));

    // Reservas o entregas vigentes (impiden dar de baja el vestido).
    public Task<int> ContarDetallesActivosAsync(int id) => db.EscalarAsync<int>("""
        SELECT COUNT(*)::int FROM detalle_alquiler d JOIN alquiler a ON a.id_alquiler = d.id_alquiler
        WHERE d.id_vestido = @id AND d.estado IN ('RESERVADO', 'ENTREGADO') AND a.estado <> 'CANCELADO'
        """, ("id", id));

    public Task<int> EliminarAsync(int id) =>
        db.EjecutarAsync("DELETE FROM vestido WHERE id_vestido = @id", ("id", id));

    private static (string, object?)[] Parametros(Vestido v) =>
    [
        ("codigo", v.Codigo.Trim().ToUpperInvariant()), ("nombre", v.Nombre.Trim()), ("descripcion", v.Descripcion.Limpio()),
        ("cat", v.IdCategoria), ("talla", v.IdTalla), ("color", v.IdColor), ("compra", v.PrecioCompra),
        ("alquiler", v.PrecioAlquiler), ("garantia", v.Garantia), ("adquisicion", v.FechaAdquisicion), ("estado", v.Estado),
    ];
}
