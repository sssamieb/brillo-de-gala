namespace TiendaVestidos.Models.ViewModels;

// Página de inicio: resumen de operaciones
public class ResumenInicio
{
    public int ClientesActivos { get; set; }
    public int VestidosOperativos { get; set; }
    public int VestidosMantenimiento { get; set; }
    public int VestidosBaja { get; set; }
    public int AlquileresReservados { get; set; }
    public int AlquileresEntregados { get; set; }
    public int PendientesDevolucion { get; set; }
    public int DevolucionesVencidas { get; set; }
    public decimal IngresosMes { get; set; }
    public decimal SaldoPendiente { get; set; }
    public int MantenimientosAbiertos { get; set; }
    public List<Alquiler> UltimosAlquileres { get; set; } = [];

    // Dashboard del administrador
    public int AlquileresMes { get; set; }
    public decimal IngresosMesAnterior { get; set; }
    public List<Barra> IngresosPorMes { get; set; } = [];
    public List<Barra> PorCategoria { get; set; } = [];
    public List<Barra> TopVestidos { get; set; } = [];
    public List<Barra> PorMetodo { get; set; } = [];
    public List<Barra> PorEmpleado { get; set; } = [];
}

// Una barra de un gráfico: etiqueta, valor y un texto extra para la ayuda al pasar el mouse.
public sealed record Barra(string Etiqueta, decimal Valor, string? Nota = null);

// Datos que recibe la vista parcial _Barras.
public sealed record GraficoBarras(List<Barra> Barras, bool Moneda, string Titulo, string? Vacio = null);

// Reporte 1: vestidos disponibles en un intervalo
public class ReporteDisponibles
{
    public DateOnly? Inicio { get; set; }
    public DateOnly? Fin { get; set; }
    public int? IdCategoria { get; set; }
    public int? IdTalla { get; set; }
    public List<Vestido> Vestidos { get; set; } = [];
    public bool Consultado { get; set; }
}

// Reporte 2: historial de alquileres de un cliente
public class ReporteHistorial
{
    public int? IdCliente { get; set; }
    public Cliente? Cliente { get; set; }
    public List<Alquiler> Alquileres { get; set; } = [];
}

// Reporte 3: detalles entregados pendientes de devolución
public class PendienteDevolucion
{
    public int IdDetalle { get; set; }
    public int IdAlquiler { get; set; }
    public string Cliente { get; set; } = "";
    public string? Telefono { get; set; }
    public string CodigoVestido { get; set; } = "";
    public string NombreVestido { get; set; } = "";
    public DateOnly FechaInicio { get; set; }
    public DateOnly FechaPrevista { get; set; }
    public int DiasRetraso { get; set; }
}

// Reporte 5: ingresos por alquiler en un intervalo
public class ReporteIngresos
{
    public DateOnly Desde { get; set; }
    public DateOnly Hasta { get; set; }
    public List<(string Metodo, decimal Anticipos, decimal Alquileres)> PorMetodo { get; set; } = [];
    public List<Pago> Pagos { get; set; } = [];
    public decimal Total => PorMetodo.Sum(m => m.Anticipos + m.Alquileres);
}

// Portal del cliente: su próximo alquiler y su historial, cada uno con lo pagado y el saldo.
public sealed record AlquilerDelCliente(Alquiler Alquiler, ResumenCuenta? Resumen);

public class PortalInicio
{
    public AlquilerDelCliente? Proximo { get; set; }
    public List<AlquilerDelCliente> Historial { get; set; } = [];
}

// Mostrador de hoy del empleado.
public class MostradorHoy
{
    public List<Alquiler> Entregas { get; set; } = [];             // reservas que empiezan hoy o mañana (se entregan desde el día anterior)
    public List<Alquiler> NoVinieron { get; set; } = [];           // reservas cuyo día de inicio ya pasó y nadie retiró
    public Dictionary<int, decimal> Saldos { get; set; } = [];      // lo que falta cobrar para entregar (alquiler + garantía)
    public List<PendienteDevolucion> Devoluciones { get; set; } = []; // vestidos que vencen hoy o están atrasados
    public List<(string Metodo, decimal Monto, int Cobros)> Caja { get; set; } = [];
}
