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
    // Lo que el cliente todavía debe (saldo del alquiler + multas sin pagar). En un alquiler terminado
    // se muestra «Con deuda»: FINALIZADO quiere decir que volvieron los vestidos, no que se cerraron las cuentas.
    public decimal Deuda { get; set; }
    public bool ConDeuda => Deuda > 0 && Estado != Estados.Alquiler.Cancelado;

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

    public int Dias => DiasDeAlquiler(FechaInicio, FechaFin);
    public decimal PrecioPorDia => Dias > 0 ? Math.Round(PrecioAlquiler / Dias, 2) : PrecioAlquiler;

    // Se cobra por día: lo lleva el viernes y lo devuelve el sábado = 1 día. Si lo devuelve el mismo día, también es 1.
    public static int DiasDeAlquiler(DateOnly inicio, DateOnly fin) => Math.Max(1, fin.DayNumber - inicio.DayNumber);
}

// Saldos de un alquiler. El alquiler, la garantía y las multas se controlan por separado.
public class ResumenCuenta
{
    public int IdAlquiler { get; set; }
    public string Cliente { get; set; } = "";
    public string Estado { get; set; } = "";

    public decimal TotalAlquiler { get; set; }        // suma de subtotales de detalles no cancelados
    public decimal PagadoAlquiler { get; set; }       // pagos ANTICIPO + ALQUILER − DEVOLUCION_PAGO
    public decimal SaldoAlquiler => TotalAlquiler - PagadoAlquiler;

    public decimal GarantiaExigida { get; set; }      // suma de garantías de detalles no cancelados
    public decimal GarantiaCobrada { get; set; }      // pagos GARANTIA
    public decimal GarantiaDevuelta { get; set; }     // pagos DEVOLUCION_GARANTIA (salida de dinero)
    // Mientras los vestidos no volvieron (reservado o entregado) falta lo que no está en caja: si la garantía
    // se devolvió antes de entregar, vuelve a quedar pendiente y hay que cobrarla otra vez para entregar.
    // Terminado o cancelado, lo devuelto es el cierre normal (o se usó para pagar deudas) y no se vuelve a pedir.
    public decimal GarantiaPorCobrar => Math.Max(0, GarantiaExigida -
        (Estado is Estados.Alquiler.Reservado or Estados.Alquiler.Entregado ? GarantiaEnCaja : GarantiaCobrada));
    public decimal GarantiaEnCaja => GarantiaCobrada - GarantiaDevuelta;

    public decimal MultasTotal { get; set; }          // suma de total_multa de las devoluciones
    public decimal MultasPagadas { get; set; }        // pagos MULTA
    public decimal MultasPendientes => MultasTotal - MultasPagadas;

    // Lo que debe el cliente y lo que la tienda le tiene que devolver.
    public decimal Deuda => Math.Max(0, SaldoAlquiler) + Math.Max(0, MultasPendientes);
    public decimal FaltaParaEntregar => Math.Max(0, SaldoAlquiler) + GarantiaPorCobrar;
}
