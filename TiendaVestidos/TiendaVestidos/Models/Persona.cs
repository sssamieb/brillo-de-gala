using System.ComponentModel.DataAnnotations;

namespace TiendaVestidos.Models;

// Tabla cliente
public class Cliente
{
    public int IdCliente { get; set; }

    [Display(Name = "CI")]
    [Required(ErrorMessage = "El CI es obligatorio.")]
    [StringLength(15, ErrorMessage = "El CI admite hasta 15 caracteres.")]
    public string Ci { get; set; } = "";

    [Required(ErrorMessage = "Los nombres son obligatorios.")]
    [StringLength(80, ErrorMessage = "Los nombres admiten hasta 80 caracteres.")]
    public string Nombres { get; set; } = "";

    [Required(ErrorMessage = "Los apellidos son obligatorios.")]
    [StringLength(80, ErrorMessage = "Los apellidos admiten hasta 80 caracteres.")]
    public string Apellidos { get; set; } = "";

    [Display(Name = "Teléfono")]
    [StringLength(20, ErrorMessage = "El teléfono admite hasta 20 caracteres.")]
    public string? Telefono { get; set; }

    [Display(Name = "Correo")]
    [EmailAddress(ErrorMessage = "El correo no tiene un formato válido.")]
    [StringLength(100, ErrorMessage = "El correo admite hasta 100 caracteres.")]
    public string? Correo { get; set; }

    [Display(Name = "Dirección")]
    [StringLength(150, ErrorMessage = "La dirección admite hasta 150 caracteres.")]
    public string? Direccion { get; set; }

    [Display(Name = "Fecha de registro")]
    public DateOnly? FechaRegistro { get; set; }

    public bool Activo { get; set; } = true;

    public string NombreCompleto => $"{Nombres} {Apellidos}";
}

// Tabla empleado
public class Empleado
{
    public int IdEmpleado { get; set; }

    [Display(Name = "CI")]
    [Required(ErrorMessage = "El CI es obligatorio.")]
    [StringLength(15, ErrorMessage = "El CI admite hasta 15 caracteres.")]
    public string Ci { get; set; } = "";

    [Required(ErrorMessage = "Los nombres son obligatorios.")]
    [StringLength(80, ErrorMessage = "Los nombres admiten hasta 80 caracteres.")]
    public string Nombres { get; set; } = "";

    [Required(ErrorMessage = "Los apellidos son obligatorios.")]
    [StringLength(80, ErrorMessage = "Los apellidos admiten hasta 80 caracteres.")]
    public string Apellidos { get; set; } = "";

    [StringLength(50, ErrorMessage = "El cargo admite hasta 50 caracteres.")]
    public string? Cargo { get; set; }

    [Display(Name = "Teléfono")]
    [StringLength(20, ErrorMessage = "El teléfono admite hasta 20 caracteres.")]
    public string? Telefono { get; set; }

    [Range(0, 99999999.99, ErrorMessage = "El salario no puede ser negativo.")]
    public decimal? Salario { get; set; }

    public bool Activo { get; set; } = true;

    public string NombreCompleto => $"{Nombres} {Apellidos}";
}
