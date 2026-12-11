using System.ComponentModel.DataAnnotations;

namespace TiendaVestidos.Models;

// Tabla vestido
public class Vestido
{
    public int IdVestido { get; set; }

    [Display(Name = "Código")]
    [Required(ErrorMessage = "El código es obligatorio.")]
    [StringLength(15, ErrorMessage = "El código admite hasta 15 caracteres.")]
    public string Codigo { get; set; } = "";

    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(100, ErrorMessage = "El nombre admite hasta 100 caracteres.")]
    public string Nombre { get; set; } = "";

    [Display(Name = "Descripción")]
    public string? Descripcion { get; set; }

    [Display(Name = "Categoría")]
    [Range(1, int.MaxValue, ErrorMessage = "Elija una categoría.")]
    public int IdCategoria { get; set; }

    [Display(Name = "Talla")]
    [Range(1, int.MaxValue, ErrorMessage = "Elija una talla.")]
    public int IdTalla { get; set; }

    [Display(Name = "Color")]
    [Range(1, int.MaxValue, ErrorMessage = "Elija un color.")]
    public int IdColor { get; set; }

    [Display(Name = "Precio de compra (Bs)")]
    [Range(0, 99999999.99, ErrorMessage = "El precio de compra no puede ser negativo.")]
    public decimal? PrecioCompra { get; set; }

    [Display(Name = "Precio por día (Bs)")]
    [Required(ErrorMessage = "El precio de alquiler es obligatorio.")]
    [Range(0.01, 99999999.99, ErrorMessage = "El precio de alquiler debe ser mayor a cero.")]
    public decimal PrecioAlquiler { get; set; }

    [Display(Name = "Garantía (Bs)")]
    [Range(0, 99999999.99, ErrorMessage = "La garantía no puede ser negativa.")]
    public decimal Garantia { get; set; }

    [Display(Name = "Fecha de adquisición")]
    public DateOnly? FechaAdquisicion { get; set; }

    public string Estado { get; set; } = Estados.Vestido.Operativo;

    // Dónde está hoy (solo lectura, lo calcula la consulta).
    public bool Afuera { get; set; }                 // entregado a una clienta, todavía no volvió
    public DateOnly? OcupadoHasta { get; set; }      // alquilado o reservado para hoy, hasta esa fecha
    public bool EnArregloHoy { get; set; }
    public DateOnly? ArregloHasta { get; set; }      // null = arreglo sin fecha de fin
    public DateOnly? ProximaReserva { get; set; }    // la próxima reserva que todavía no empezó

    // Lo que ve el personal en la tarjeta: dónde está el vestido hoy, en palabras simples.
    public (string Texto, string Tono) EstadoHoy
    {
        get
        {
            if (Estado == Estados.Vestido.Baja) return ("De baja", "secondary");
            var hoy = DateOnly.FromDateTime(DateTime.Today);
            if (Afuera && OcupadoHasta is { } vuelve && vuelve < hoy) return ($"Debía volver el {vuelve:dd/MM}", "danger");
            if (Afuera || OcupadoHasta is not null) return ($"Alquilado hasta el {OcupadoHasta:dd/MM}", "info");
            if (EnArregloHoy || Estado == Estados.Vestido.Mantenimiento)
                return ArregloHasta switch
                {
                    { } fin when fin < hoy => ("Arreglo atrasado", "danger"),
                    { } fin => ($"En arreglo hasta el {fin:dd/MM}", "warning"),
                    _ => ("En arreglo", "warning"),
                };
            // Si la próxima reserva empieza mañana, hoy no se puede alquilar: no quedaría el día para lavarlo
            // (la misma regla de Data/Disponibilidad.cs).
            if (ProximaReserva is { } reserva && reserva.DayNumber - hoy.DayNumber <= Data.Disponibilidad.DiasParaLavar)
                return ("Reservado desde mañana", "info");
            return ("Libre hoy", "success");
        }
    }

    // Nombres de los catálogos (solo lectura, vienen de los JOIN).
    public string? Categoria { get; set; }
    public string? Talla { get; set; }
    public string? Color { get; set; }
}

// Filtros del listado de vestidos
public class FiltroVestido
{
    public string? Q { get; set; }
    public int? IdCategoria { get; set; }
    public int? IdTalla { get; set; }
    public int? IdColor { get; set; }
    public string? Estado { get; set; }
}
