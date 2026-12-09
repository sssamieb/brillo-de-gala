using TiendaVestidos.Models.ViewModels;

namespace TiendaVestidos.Data;

// Cifras del resumen de la página de inicio (una sola consulta).
public sealed class InicioRepositorio(Db db)
{
    private const string Arreglo = """
        v.estado = 'MANTENIMIENTO' OR EXISTS (SELECT 1 FROM mantenimiento m WHERE m.id_vestido = v.id_vestido
            AND m.estado IN ('PENDIENTE', 'EN_PROCESO') AND m.fecha_inicio <= CURRENT_DATE)
        """;

    public async Task<ResumenInicio> ResumenAsync()
    {
        var resumen = await db.ObtenerAsync($"""
            SELECT
              (SELECT COUNT(*) FROM cliente WHERE activo)::int AS clientes,
              -- "En arreglo" cuenta igual que las tarjetas: estado MANTENIMIENTO o un arreglo abierto que ya empezó.
              (SELECT COUNT(*) FROM vestido v WHERE v.estado <> 'BAJA' AND NOT ({Arreglo}))::int AS operativos,
              (SELECT COUNT(*) FROM vestido v WHERE v.estado <> 'BAJA' AND ({Arreglo}))::int AS en_mantenimiento,
              (SELECT COUNT(*) FROM vestido WHERE estado = 'BAJA')::int AS de_baja,
              (SELECT COUNT(*) FROM alquiler WHERE estado = 'RESERVADO')::int AS reservados,
              (SELECT COUNT(*) FROM alquiler WHERE estado = 'ENTREGADO')::int AS entregados,
              (SELECT COUNT(*) FROM detalle_alquiler WHERE estado = 'ENTREGADO')::int AS pendientes,
              (SELECT COUNT(*) FROM detalle_alquiler WHERE estado = 'ENTREGADO' AND fecha_fin < CURRENT_DATE)::int AS vencidas,
              (SELECT COUNT(*) FROM mantenimiento WHERE estado <> 'FINALIZADO')::int AS mant_abiertos
            """, r => new ResumenInicio
        {
            ClientesActivos = r.Valor<int>("clientes"),
            VestidosOperativos = r.Valor<int>("operativos"),
            VestidosMantenimiento = r.Valor<int>("en_mantenimiento"),
            VestidosBaja = r.Valor<int>("de_baja"),
            AlquileresReservados = r.Valor<int>("reservados"),
            AlquileresEntregados = r.Valor<int>("entregados"),
            PendientesDevolucion = r.Valor<int>("pendientes"),
            DevolucionesVencidas = r.Valor<int>("vencidas"),
            MantenimientosAbiertos = r.Valor<int>("mant_abiertos"),
        });
        return resumen!;
    }

    // Caja de hoy: lo cobrado y devuelto hoy, por método de pago (la devolución de garantía es una salida).
    public Task<List<(string Metodo, decimal Monto, int Cobros)>> CajaDeHoyAsync() => db.ListarAsync("""
        SELECT CASE WHEN concepto IN ('DEVOLUCION_GARANTIA', 'DEVOLUCION_PAGO') THEN 'GARANTIA_DEVUELTA'
                    WHEN concepto = 'GARANTIA' THEN 'GARANTIA'
                    WHEN metodo_pago = 'EFECTIVO' THEN 'EFECTIVO' ELSE 'OTROS' END AS grupo,
               SUM(monto) AS monto, COUNT(*)::int AS cobros
        FROM pago
        WHERE fecha_pago::date = CURRENT_DATE
          AND referencia IS DISTINCT FROM 'Pagado con la garantía'   -- movimiento interno: no entra ni sale plata
        GROUP BY 1
        """, r => (r.Valor<string>("grupo"), r.Valor<decimal>("monto"), r.Valor<int>("cobros")));

    // ---------- Dashboard del administrador ----------
    // Ingreso por alquiler, como lo define la consigna: anticipos y pagos de alquiler
    // (sin garantías, devoluciones de garantía ni multas). Igual que el reporte 5 y la cifra del mes.
    // Lo que se devuelve al cancelar una reserva (DEVOLUCION_PAGO) se resta.
    private const string Ingreso = "p.concepto IN ('ANTICIPO','ALQUILER','DEVOLUCION_PAGO')";
    private const string MontoIngreso = "CASE WHEN p.concepto = 'DEVOLUCION_PAGO' THEN -p.monto ELSE p.monto END";

    public Task<List<Barra>> IngresosPorMesAsync(int meses) => db.ListarAsync($"""
        SELECT to_char(m.mes, 'YYYY-MM') AS mes,
               COALESCE((SELECT SUM({MontoIngreso}) FROM pago p WHERE {Ingreso}
                         AND date_trunc('month', p.fecha_pago) = m.mes), 0) AS monto,
               (SELECT COUNT(*) FROM alquiler a WHERE date_trunc('month', a.fecha_registro) = m.mes)::int AS alquileres
        FROM generate_series(date_trunc('month', CURRENT_DATE) - make_interval(months => @n - 1),
                             date_trunc('month', CURRENT_DATE), interval '1 month') AS m(mes)
        ORDER BY m.mes
        """, r => new Barra(r.Valor<string>("mes"), r.Valor<decimal>("monto"), $"{r.Valor<int>("alquileres")} alquileres registrados"), ("n", meses));

    public Task<List<Barra>> PorCategoriaAsync() => db.ListarAsync("""
        SELECT c.nombre, COUNT(d.id_detalle)::int AS veces, COALESCE(SUM(d.subtotal), 0) AS monto
        FROM categoria c
        JOIN vestido v ON v.id_categoria = c.id_categoria
        JOIN detalle_alquiler d ON d.id_vestido = v.id_vestido AND d.estado <> 'CANCELADO'
        GROUP BY c.nombre
        ORDER BY veces DESC, monto DESC
        """, r => new Barra(r.Valor<string>("nombre"), r.Valor<int>("veces"), $"Bs {r.Valor<decimal>("monto"):N2} en alquileres"));

    public Task<List<Barra>> TopVestidosAsync(int cuantos) => db.ListarAsync("""
        SELECT v.nombre AS vestido, COUNT(d.id_detalle)::int AS veces, COALESCE(SUM(d.subtotal), 0) AS monto
        FROM vestido v
        JOIN detalle_alquiler d ON d.id_vestido = v.id_vestido AND d.estado <> 'CANCELADO'
        GROUP BY v.id_vestido, v.codigo, v.nombre
        ORDER BY monto DESC, veces DESC
        LIMIT @n
        """, r => new Barra(r.Valor<string>("vestido"), r.Valor<decimal>("monto"), $"{r.Valor<int>("veces")} veces alquilado"), ("n", cuantos));

    public Task<List<Barra>> PorMetodoAsync() => db.ListarAsync($"""
        SELECT p.metodo_pago, SUM({MontoIngreso}) AS monto, COUNT(*)::int AS pagos
        FROM pago p WHERE {Ingreso}
        GROUP BY p.metodo_pago
        ORDER BY monto DESC
        """, r => new Barra(Models.Estados.Texto(r.Valor<string>("metodo_pago")), r.Valor<decimal>("monto"), $"{r.Valor<int>("pagos")} pagos"));

    public Task<List<Barra>> PorEmpleadoAsync() => db.ListarAsync("""
        SELECT e.nombres || ' ' || e.apellidos AS empleado, COUNT(a.id_alquiler)::int AS alquileres
        FROM empleado e
        JOIN alquiler a ON a.id_empleado = e.id_empleado AND a.estado <> 'CANCELADO'
        GROUP BY e.id_empleado, e.nombres, e.apellidos
        ORDER BY alquileres DESC
        """, r => new Barra(r.Valor<string>("empleado"), r.Valor<int>("alquileres")));

    public Task<(int Alquileres, decimal IngresoAnterior)> MesAsync() => db.ObtenerAsync($"""
        SELECT (SELECT COUNT(*) FROM alquiler WHERE date_trunc('month', fecha_registro) = date_trunc('month', CURRENT_DATE))::int AS alquileres,
               (SELECT COALESCE(SUM({MontoIngreso}), 0) FROM pago p WHERE {Ingreso}
                AND date_trunc('month', p.fecha_pago) = date_trunc('month', CURRENT_DATE) - interval '1 month') AS anterior
        """, r => (r.Valor<int>("alquileres"), r.Valor<decimal>("anterior")));

    // Contadores del menú lateral: lo que pide atención hoy.
    public async Task<ContadoresMenu> ContadoresMenuAsync() => (await db.ObtenerAsync("""
        SELECT
          (SELECT COUNT(*) FROM alquiler a WHERE a.estado = 'RESERVADO'
             AND (SELECT MIN(d.fecha_inicio) FROM detalle_alquiler d WHERE d.id_alquiler = a.id_alquiler) <= CURRENT_DATE)::int AS entregas,
          (SELECT COUNT(*) FROM detalle_alquiler WHERE estado = 'ENTREGADO' AND fecha_fin <= CURRENT_DATE)::int AS recibir,
          (SELECT COUNT(*) FROM detalle_alquiler WHERE estado = 'ENTREGADO' AND fecha_fin < CURRENT_DATE)::int AS atrasadas,
          (SELECT COUNT(*) FROM mantenimiento WHERE estado <> 'FINALIZADO')::int AS mantenimiento
        """, r => new ContadoresMenu(r.Valor<int>("entregas") + r.Valor<int>("recibir"), r.Valor<int>("atrasadas"), r.Valor<int>("mantenimiento"))))!;

    // ---------- Ajustes: un resumen de lo que hay en cada sección ----------
    public Task<ResumenAjustes?> AjustesAsync() => db.ObtenerAsync("""
        SELECT
          (SELECT COUNT(*) FROM empleado WHERE activo)::int AS empleados_activos,
          (SELECT COUNT(*) FROM empleado WHERE NOT activo)::int AS empleados_inactivos,
          (SELECT COUNT(*) FROM usuario WHERE rol IN ('admin', 'empleado'))::int AS cuentas_personal,
          (SELECT COUNT(*) FROM usuario WHERE rol = 'cliente')::int AS cuentas_clientes,
          (SELECT COUNT(*) FROM usuario WHERE NOT activo)::int AS cuentas_bloqueadas,
          (SELECT string_agg(nombre, '|' ORDER BY nombre) FROM categoria) AS categorias,
          (SELECT string_agg(nombre, '|' ORDER BY id_talla) FROM talla) AS tallas,
          (SELECT string_agg(nombre, '|' ORDER BY nombre) FROM color) AS colores
        """, r => new ResumenAjustes(
            r.Valor<int>("empleados_activos"), r.Valor<int>("empleados_inactivos"),
            r.Valor<int>("cuentas_personal"), r.Valor<int>("cuentas_clientes"), r.Valor<int>("cuentas_bloqueadas"),
            Lista(r, "categorias"), Lista(r, "tallas"), Lista(r, "colores")));

    private static List<string> Lista(Npgsql.NpgsqlDataReader r, string columna) =>
        (r.Valor<string?>(columna) ?? "").Split('|', StringSplitOptions.RemoveEmptyEntries).ToList();
}

public sealed record ResumenAjustes(int EmpleadosActivos, int EmpleadosInactivos, int CuentasPersonal, int CuentasClientes,
    int CuentasBloqueadas, List<string> Categorias, List<string> Tallas, List<string> Colores);
public sealed record ContadoresMenu(int Hoy, int Atrasadas, int Mantenimiento);
