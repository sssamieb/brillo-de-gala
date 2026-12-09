using System.ComponentModel.DataAnnotations;

namespace TiendaVestidos.Models.ViewModels;

// Formulario de registro de un alquiler: cabecera + uno o más detalles.
public class AlquilerNuevo
{
    [Display(Name = "Cliente")]
    [Range(1, int.MaxValue, ErrorMessage = "Elija un cliente.")]
    public int IdCliente { get; set; }

    [Display(Name = "Empleado")]
    [Range(1, int.MaxValue, ErrorMessage = "Elija el empleado que registra.")]
    public int IdEmpleado { get; set; }

    public string? Observaciones { get; set; }

    public List<DetalleNuevo> Detalles { get; set; } = [];
}

public class DetalleNuevo
{
    [Range(1, int.MaxValue, ErrorMessage = "Elija un vestido.")]
    public int IdVestido { get; set; }

    [Required(ErrorMessage = "La fecha de inicio es obligatoria.")]
    public DateOnly? FechaInicio { get; set; }

    [Required(ErrorMessage = "La fecha de fin es obligatoria.")]
    public DateOnly? FechaFin { get; set; }

    // Si se deja vacío, se copia el precio vigente del vestido.
    [Range(0.01, 99999999.99, ErrorMessage = "El precio debe ser mayor a cero.")]
    public decimal? PrecioAlquiler { get; set; }

    [Range(0, 99999999.99, ErrorMessage = "El descuento no puede ser negativo.")]
    public decimal Descuento { get; set; }

    // Si se deja vacío, se copia la garantía vigente del vestido.
    [Range(0, 99999999.99, ErrorMessage = "La garantía no puede ser negativa.")]
    public decimal? Garantia { get; set; }
}
