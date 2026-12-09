using Microsoft.AspNetCore.Mvc;
using TiendaVestidos.Services;

namespace TiendaVestidos.Controllers;

// Utilidades comunes: mensajes que se muestran después de redirigir (TempData)
// y paso de los errores de un servicio al formulario (ModelState).
public abstract class BaseController : Controller
{
    protected void Exito(string? mensaje) => TempData["Exito"] = mensaje;
    protected void Aviso(string mensaje) => TempData["Error"] = mensaje;
    // Junto al mensaje de éxito se ofrece un botón «Deshacer» que envía (POST) a esta dirección.
    protected void OfrecerDeshacer(string? url) => TempData["Deshacer"] = url;

    protected void AgregarErrores(Resultado resultado)
    {
        foreach (var error in resultado.Errores)
            ModelState.AddModelError(string.Empty, error);
    }
}
