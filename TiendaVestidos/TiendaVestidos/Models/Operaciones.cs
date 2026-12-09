using System.ComponentModel.DataAnnotations;

namespace TiendaVestidos.Models;

// Tabla pago
public class Pago
{
    public int IdPago { get; set; }

    [Display(Name = "Alquiler")]
    [Range(1, int.MaxValue, ErrorMessage = "Elija un alquiler.")]
    public int IdAlquiler { get; set; }

    [Display(Name = "Fecha de pago")]
    public DateTime FechaPago { get; set; }

    [Display(Name = "Monto (Bs)")]
    [Required(ErrorMessage = "El monto es obligatorio.")]
    [Range(0.01, 99999999.99, ErrorMessage = "El monto debe ser mayor a cero.")]
    public decimal Monto { get; set; }

    [Display(Name = "Método de pago")]
    [Required(ErrorMessage = "Elija el método de pago.")]
    public string MetodoPago { get; set; } = "EFECTIVO";

    [Required(ErrorMessage = "Elija el concepto del pago.")]
    public string Concepto { get; set; } = Estados.Pago.Anticipo;

    [StringLength(100, ErrorMessage = "La referencia admite hasta 100 caracteres.")]
    public string? Referencia { get; set; }

    public string? Cliente { get; set; }
}

// Tabla devolucion
public class Devolucion
{
    public int IdDevolucion { get; set; }
    public int IdDetalle { get; set; }

    [Display(Name = "Fecha de devolución")]
    [Required(ErrorMessage = "La fecha de devolución es obligatoria.")]
    public DateOnly FechaDevolucion { get; set; }

    [Display(Name = "Estado del vestido")]
    [Required(ErrorMessage = "Elija el estado del vestido.")]
    public string EstadoVestido { get; set; } = "BUENO";

    [Display(Name = "Multa por retraso (Bs)")]
    [Range(0, 99999999.99, ErrorMessage = "La multa por retraso no puede ser negativa.")]
    public decimal MultaRetraso { get; set; }

    [Display(Name = "Multa por daño (Bs)")]
    [Range(0, 99999999.99, ErrorMessage = "La multa por daño no puede ser negativa.")]
    public decimal MultaDanio { get; set; }

    public string? Observaciones { get; set; }

    public decimal TotalMulta { get; set; }   // columna generada por PostgreSQL: solo se lee

    // Datos del detalle, del vestido y del alquiler (para mostrar)
    public int IdAlquiler { get; set; }
    public int IdVestido { get; set; }
    public string? CodigoVestido { get; set; }
    public string? NombreVestido { get; set; }
    public string? Cliente { get; set; }
    public DateOnly FechaFinPrevista { get; set; }

    public int DiasRetraso => Math.Max(0, FechaDevolucion.DayNumber - FechaFinPrevista.DayNumber);
}

// Tabla mantenimiento
public class Mantenimiento
{
    public int IdMantenimiento { get; set; }

    [Display(Name = "Vestido")]
    [Range(1, int.MaxValue, ErrorMessage = "Elija un vestido.")]
    public int IdVestido { get; set; }

    [Required(ErrorMessage = "Elija el tipo de mantenimiento.")]
    public string Tipo { get; set; } = "LAVADO";

    [Display(Name = "Fecha de inicio")]
    [Required(ErrorMessage = "La fecha de inicio es obligatoria.")]
    public DateOnly FechaInicio { get; set; }

    [Display(Name = "Fecha de fin")]
    public DateOnly? FechaFin { get; set; }

    [Display(Name = "Costo (Bs)")]
    [Range(0, 99999999.99, ErrorMessage = "El costo no puede ser negativo.")]
    public decimal Costo { get; set; }

    [Display(Name = "Descripción")]
    public string? Descripcion { get; set; }

    public string Estado { get; set; } = Estados.Mantenimiento.Pendiente;

    public string? CodigoVestido { get; set; }
    public string? NombreVestido { get; set; }
    public string? ColorVestido { get; set; }

    public bool Abierto => Estado != Estados.Mantenimiento.Finalizado;
}
