using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace TiendaVestidos.Models;

// Íconos de Lucide guardados en wwwroot/img/iconos.svg. Uso en una vista: @Html.Ico("calendar")
public static class Iconos
{
    public static IHtmlContent Ico(this IHtmlHelper _, string nombre, string? clase = null) =>
        new HtmlString($"<svg class=\"ico {clase}\" aria-hidden=\"true\"><use href=\"/img/iconos.svg#{System.Net.WebUtility.HtmlEncode(nombre)}\"></use></svg>");
}
