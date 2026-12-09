using System.Collections.Concurrent;
using System.Globalization;

namespace TiendaVestidos.Models;

// Color del punto de muestra de cada color de vestido. Se guarda en la columna color.muestra
// y se tiene en memoria para no consultar la base en cada tarjeta; se recarga al guardar un color.
// Claro = el ícono va oscuro para que se vea sobre el fondo.
public static class ColoresVestido
{
    public const string PorDefecto = "#222c5c";
    private static ConcurrentDictionary<string, string> tonos = new(StringComparer.OrdinalIgnoreCase);

    public static void Cargar(IEnumerable<(string Nombre, string? Muestra)> colores) =>
        tonos = new(colores.Where(c => c.Muestra is not null).Select(c => KeyValuePair.Create(c.Nombre, c.Muestra!)),
                    StringComparer.OrdinalIgnoreCase);

    public static (string Hex, bool Claro) De(string? color)
    {
        var hex = color is not null && tonos.TryGetValue(color, out var t) ? t : PorDefecto;
        return (hex, EsClaro(hex));
    }

    // Luminancia aproximada: por encima de 0.6 se considera un color claro.
    private static bool EsClaro(string hex)
    {
        int c(int i) => int.Parse(hex.AsSpan(i, 2), NumberStyles.HexNumber);
        return (0.299 * c(1) + 0.587 * c(3) + 0.114 * c(5)) / 255 > 0.6;
    }
}
