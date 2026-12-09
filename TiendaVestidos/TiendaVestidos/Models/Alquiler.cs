namespace TiendaVestidos.Models;

// Tabla alquiler (cabecera)
public class Alquiler
{
    public int IdAlquiler { get; set; }
    public int IdCliente { get; set; }
    public int IdEmpleado { get; set; }
    public DateTime FechaRegistro { get; set; }
    public string Estado { get; set; } = Estados.Alquiler.Reservado;
    public string? Observaciones { get; set; }

    // Datos de las tablas relacionadas (JOIN)
    public string Cliente { get; set; } = "";
    public string? CiCliente { get; set; }
    public string Empleado { get; set; } = "";
    public int CantidadVestidos { get; set; }
    public decimal Total { get; set; }
    public DateOnly? FechaInicio { get; set; }
    public DateOnly? FechaFin { get; set; }
    public string? Vestidos { get; set; }   // códigos de los vestidos, separados por coma

    public List<DetalleAlquiler> Detalles { get; set; } = [];
}

// Tabla detalle_alquiler
public class DetalleAlquiler
{
    public int IdDetalle { get; set; }
    public int IdAlquiler { get; set; }
    public int IdVestido { get; set; }
    public DateOnly FechaInicio { get; set; }
    public DateOnly FechaFin { get; set; }
    public decimal PrecioAlquiler { get; set; }
    public decimal Descuento { get; set; }
    public decimal Garantia { get; set; }
    public decimal Subtotal { get; set; }   // columna generada por PostgreSQL: solo se lee
    public string Estado { get; set; } = Estados.Detalle.Reservado;

    public string CodigoVestido { get; set; } = "";
    public string NombreVestido { get; set; } = "";
    public Devolucion? Devolucion { get; set; }

    public int Dias => FechaFin.DayNumber - FechaInicio.DayNumber + 1;
}

// Saldos de un alquiler. El alquiler, la garantía y las multas se controlan por separado.
public class ResumenCuenta
{
    public int IdAlquiler { get; set; }
    public string Cliente { get; set; } = "";
    public string Estado { get; set; } = "";

    public decimal TotalAlquiler { get; set; }        // suma de subtotales de detalles no cancelados
    public decimal PagadoAlquiler { get; set; }       // pagos ANTICIPO + ALQUILER
    public decimal SaldoAlquiler => TotalAlquiler - PagadoAlquiler;

    public decimal GarantiaExigida { get; set; }      // suma de garantías de detalles no cancelados
    public decimal GarantiaCobrada { get; set; }      // pagos GARANTIA
    public decimal GarantiaDevuelta { get; set; }     // pagos DEVOLUCION_GARANTIA (salida de dinero)
    public decimal GarantiaPorCobrar => Math.Max(0, GarantiaExigida - GarantiaCobrada);
    public decimal GarantiaEnCaja => GarantiaCobrada - GarantiaDevuelta;

    public decimal MultasTotal { get; set; }          // suma de total_multa de las devoluciones
    public decimal MultasPagadas { get; set; }        // pagos MULTA
    public decimal MultasPendientes => MultasTotal - MultasPagadas;
}
