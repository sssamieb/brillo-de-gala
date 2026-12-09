using System.Globalization;

namespace TiendaVestidos.Models;

// Formatos de presentación usados en las vistas.
public static class Formatos
{
    // Montos negativos se escriben «− Bs 50.00» (signo antes de la moneda), igual en toda la app.
    public static string Bs(this decimal monto) =>
        (monto < 0 ? "− " : "") + "Bs " + Math.Abs(monto).ToString("N2", CultureInfo.InvariantCulture);
    public static string Bs(this decimal? monto) => monto is decimal m ? m.Bs() : "—";
    // "1 día" / "3 días": plurales bien escritos en vez de "día(s)".
    public static string Contar(this int n, string uno, string varios) => n == 1 ? $"1 {uno}" : $"{n} {varios}";

    public static string Fecha(this DateOnly fecha) => fecha.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
    public static string Fecha(this DateOnly? fecha) => fecha is DateOnly f ? f.Fecha() : "—";
    public static string Fecha(this DateTime fecha) => fecha.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);
    public static string Iso(this DateOnly? fecha) => fecha?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "";
    public static string Iso(this DateOnly fecha) => fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    public static string Numero(this decimal? valor) => valor?.ToString("0.00", CultureInfo.InvariantCulture) ?? "";
    public static string Numero(this decimal valor) => valor.ToString("0.00", CultureInfo.InvariantCulture);
}
