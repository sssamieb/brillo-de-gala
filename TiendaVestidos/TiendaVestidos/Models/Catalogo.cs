using System.ComponentModel.DataAnnotations;

namespace TiendaVestidos.Models;

// Las tablas categoria, talla y color tienen la misma forma (id + nombre),
// por eso se manejan con un solo modelo y un solo controlador.
public enum TipoCatalogo { Categoria, Talla, Color }

public class Catalogo
{
    public int Id { get; set; }

    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(50, ErrorMessage = "El nombre admite hasta {1} caracteres.")]
    public string Nombre { get; set; } = "";

    // Solo la tabla categoria tiene descripción.
    [Display(Name = "Descripción")]
    [StringLength(200, ErrorMessage = "La descripción admite hasta 200 caracteres.")]
    public string? Descripcion { get; set; }

    // Solo la tabla color: el color del punto de muestra (#rrggbb).
    [RegularExpression("^#[0-9a-fA-F]{6}$", ErrorMessage = "Elija un color de muestra.")]
    public string? Muestra { get; set; }

    // Cantidad de vestidos que usan este registro (para saber si se puede eliminar).
    public int Vestidos { get; set; }
}

// Datos de cada tabla de catálogo: nombre de la tabla, de la clave y largo máximo del nombre.
public sealed record InfoCatalogo(TipoCatalogo Tipo, string Tabla, string ColumnaId, int LargoNombre, string Articulo, string Singular, string Plural)
{
    public bool TieneDescripcion => Tipo == TipoCatalogo.Categoria;

    public static readonly IReadOnlyDictionary<TipoCatalogo, InfoCatalogo> Todos = new Dictionary<TipoCatalogo, InfoCatalogo>
    {
        [TipoCatalogo.Categoria] = new(TipoCatalogo.Categoria, "categoria", "id_categoria", 50, "la", "categoría", "Categorías"),
        [TipoCatalogo.Talla] = new(TipoCatalogo.Talla, "talla", "id_talla", 10, "la", "talla", "Tallas"),
        [TipoCatalogo.Color] = new(TipoCatalogo.Color, "color", "id_color", 40, "el", "color", "Colores"),
    };
}
