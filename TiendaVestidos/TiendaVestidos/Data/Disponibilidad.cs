using Npgsql;

namespace TiendaVestidos.Data;

// Reglas de disponibilidad de un vestido en un intervalo [@inicio, @fin] (fechas inclusivas).
// Se usan en el reporte de disponibles, al registrar un alquiler y al registrar un mantenimiento.
public static class Disponibilidad
{
    // Condición SQL para "el vestido v está libre". Basada en la consulta 17 del solucionario de Base de Datos II:
    //  - el vestido debe estar OPERATIVO;
    //  - no puede tener un detalle RESERVADO o ENTREGADO (de un alquiler no cancelado) que se cruce con el intervalo;
    //  - no puede tener un detalle ENTREGADO y vencido sin devolver (la prenda todavía no volvió a la tienda);
    //  - no puede tener un mantenimiento PENDIENTE o EN_PROCESO que se cruce (fecha_fin NULL = sin cierre).
    // Dos intervalos inclusivos se cruzan si inicio1 <= fin2 y fin1 >= inicio2.
    // Entre dos alquileres del mismo vestido queda 1 día libre para lavarlo y revisarlo (DiasParaLavar):
    // si vuelve el 23, el 24 se lava y se puede volver a alquilar desde el 25.
    public const string CondicionLibre = """
        v.estado = 'OPERATIVO'
        AND NOT EXISTS (
            SELECT 1 FROM detalle_alquiler d JOIN alquiler a ON a.id_alquiler = d.id_alquiler
            WHERE d.id_vestido = v.id_vestido
              AND d.estado IN ('RESERVADO', 'ENTREGADO') AND a.estado <> 'CANCELADO'
              AND ((d.fecha_inicio <= @fin + 1 AND d.fecha_fin + 1 >= @inicio)
                   OR (d.estado = 'ENTREGADO' AND d.fecha_fin < CURRENT_DATE)))
        AND NOT EXISTS (
            SELECT 1 FROM mantenimiento m
            WHERE m.id_vestido = v.id_vestido
              AND m.estado IN ('PENDIENTE', 'EN_PROCESO')
              AND m.fecha_inicio <= @fin AND COALESCE(m.fecha_fin, 'infinity'::date) >= @inicio)
        """;

    public const int DiasParaLavar = 1;   // el «+ 1» de CondicionLibre

    public sealed record Conflicto(string Tipo, int Id, DateOnly Inicio, DateOnly? Fin, string Estado);

    // Alquileres vigentes del vestido que se cruzan con el intervalo (o entregados y vencidos sin devolver).
    // margen: días libres que se dejan antes y después (DiasParaLavar al alquilar; 0 para los arreglos).
    public static Task<List<Conflicto>> AlquileresQueSeCruzanAsync(NpgsqlConnection cn, NpgsqlTransaction? tx,
        int idVestido, DateOnly inicio, DateOnly? fin, int margen = 0) => Db.ListarAsync(cn, tx, """
        SELECT d.id_alquiler, d.fecha_inicio, d.fecha_fin, d.estado
        FROM detalle_alquiler d JOIN alquiler a ON a.id_alquiler = d.id_alquiler
        WHERE d.id_vestido = @vestido
          AND d.estado IN ('RESERVADO', 'ENTREGADO') AND a.estado <> 'CANCELADO'
          AND ((d.fecha_inicio <= COALESCE(@fin, 'infinity'::date) + @margen AND d.fecha_fin + @margen >= @inicio)
               OR (d.estado = 'ENTREGADO' AND d.fecha_fin < CURRENT_DATE))
        ORDER BY d.fecha_inicio
        """, r => new Conflicto("alquiler", r.Valor<int>("id_alquiler"), r.Valor<DateOnly>("fecha_inicio"),
                                r.Valor<DateOnly>("fecha_fin"), r.Valor<string>("estado")),
        ("vestido", idVestido), ("inicio", inicio), ("fin", fin), ("margen", margen));

    // Mantenimientos abiertos del vestido que se cruzan con el intervalo.
    public static Task<List<Conflicto>> MantenimientosQueSeCruzanAsync(NpgsqlConnection cn, NpgsqlTransaction? tx,
        int idVestido, DateOnly inicio, DateOnly? fin, int? excluirMantenimiento = null) => Db.ListarAsync(cn, tx, """
        SELECT m.id_mantenimiento, m.fecha_inicio, m.fecha_fin, m.estado
        FROM mantenimiento m
        WHERE m.id_vestido = @vestido
          AND m.estado IN ('PENDIENTE', 'EN_PROCESO')
          AND (@excluir::int IS NULL OR m.id_mantenimiento <> @excluir)
          AND m.fecha_inicio <= COALESCE(@fin, 'infinity'::date)
          AND COALESCE(m.fecha_fin, 'infinity'::date) >= @inicio
        ORDER BY m.fecha_inicio
        """, r => new Conflicto("mantenimiento", r.Valor<int>("id_mantenimiento"), r.Valor<DateOnly>("fecha_inicio"),
                                r.Valor<DateOnly?>("fecha_fin"), r.Valor<string>("estado")),
        ("vestido", idVestido), ("inicio", inicio), ("fin", fin), ("excluir", excluirMantenimiento));

    // Bloquea la fila del vestido hasta el final de la transacción (SELECT ... FOR UPDATE).
    // Así dos personas no pueden reservar el mismo vestido al mismo tiempo: la segunda espera
    // y, al verificar de nuevo, ve la reserva de la primera.
    public static Task<List<(int Id, string Codigo, string Nombre, string Estado, decimal Precio, decimal Garantia)>> BloquearVestidosAsync(
        NpgsqlConnection cn, NpgsqlTransaction tx, int[] ids) => Db.ListarAsync(cn, tx, """
        SELECT id_vestido, codigo, nombre, estado, precio_alquiler, garantia
        FROM vestido WHERE id_vestido = ANY(@ids)
        ORDER BY id_vestido
        FOR UPDATE
        """, r => (r.Valor<int>("id_vestido"), r.Valor<string>("codigo"), r.Valor<string>("nombre"), r.Valor<string>("estado"),
                   r.Valor<decimal>("precio_alquiler"), r.Valor<decimal>("garantia")),
        ("ids", ids));
}
