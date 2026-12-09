using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TiendaVestidos.Data;
using TiendaVestidos.Models;
using TiendaVestidos.Services;

namespace TiendaVestidos.Controllers;

// Devoluciones (/Devolucion): lista y registro de la devolución de cada vestido entregado.
// Las reglas (multas, estados, lavado automático) están en DevolucionService (Services/OperacionesService.cs).
[Authorize(Roles = Roles.Personal)]
public class DevolucionController(DevolucionRepositorio repo, DevolucionService servicio, AlquilerRepositorio alquileres, ReglasTienda reglas) : BaseController
{
    public async Task<IActionResult> Index(string? estado)
    {
        ViewBag.Estado = estado;
        return View(await repo.ListarAsync(estado));
    }

    // Se registra sobre un detalle entregado: /Devolucion/Create?idDetalle=21
    public async Task<IActionResult> Create(int idDetalle)
    {
        var detalle = await alquileres.ObtenerDetalleAsync(idDetalle);
        if (detalle is null) return NotFound();
        if (detalle.Estado != Estados.Detalle.Entregado || detalle.Devolucion is not null)
        {
            Aviso($"{detalle.NombreVestido}: está {Estados.Texto(detalle.Estado).ToLower()}; solo se recibe un vestido que salió y todavía no volvió.");
            return RedirectToAction("Details", "Alquiler", new { id = detalle.IdAlquiler });
        }
        ViewBag.Detalle = detalle;
        ViewBag.EnviarAMantenimiento = true;
        ViewBag.MultaPorDia = reglas.Actuales.MultaPorDia;
        // Multa por retraso sugerida: días de atraso × multa por día (Ajustes › Reglas de la tienda). Se puede cambiar.
        var hoy = DateOnly.FromDateTime(DateTime.Today);
        var atraso = Math.Max(0, hoy.DayNumber - detalle.FechaFin.DayNumber);
        return View(new Devolucion { IdDetalle = idDetalle, FechaDevolucion = hoy, MultaRetraso = atraso * reglas.Actuales.MultaPorDia });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Devolucion devolucion, bool enviarAMantenimiento)
    {
        var detalle = await alquileres.ObtenerDetalleAsync(devolucion.IdDetalle);
        if (detalle is null) return NotFound();
        ViewBag.Detalle = detalle;
        ViewBag.EnviarAMantenimiento = enviarAMantenimiento;
        ViewBag.MultaPorDia = reglas.Actuales.MultaPorDia;
        if (!ModelState.IsValid) return View(devolucion);

        var resultado = await servicio.RegistrarAsync(devolucion, enviarAMantenimiento);
        if (!resultado.Exito)
        {
            AgregarErrores(resultado);
            return View(devolucion);
        }
        Exito(resultado.Mensaje);
        return RedirectToAction("Details", "Alquiler", new { id = detalle.IdAlquiler });
    }
}
