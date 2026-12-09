using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TiendaVestidos.Data;
using TiendaVestidos.Models;
using TiendaVestidos.Services;

namespace TiendaVestidos.Controllers;

// Cobros (/Pago): lista de pagos, registrar un pago y devolver dinero al cliente.
// Los máximos de cada concepto los controla PagoService (Services/OperacionesService.cs).
[Authorize(Roles = Roles.Personal)]
public class PagoController(PagoRepositorio repo, PagoService servicio, AlquilerRepositorio alquileres) : BaseController
{
    public async Task<IActionResult> Index(int? idAlquiler, string? concepto, string? metodo)
    {
        ViewBag.IdAlquiler = idAlquiler;
        ViewBag.Concepto = concepto;
        ViewBag.Metodo = metodo;
        return View(await repo.ListarAsync(idAlquiler, concepto, metodo));
    }

    // Se registra siempre sobre un alquiler: /Pago/Create?idAlquiler=5
    public async Task<IActionResult> Create(int idAlquiler, string? concepto)
    {
        var pago = new Pago { IdAlquiler = idAlquiler, Concepto = concepto ?? Estados.Pago.Anticipo };
        return await FormularioAsync(pago);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Pago pago)
    {
        if (!ModelState.IsValid) return await FormularioAsync(pago);
        var resultado = await servicio.RegistrarAsync(pago);
        if (!resultado.Exito)
        {
            AgregarErrores(resultado);
            return await FormularioAsync(pago);
        }
        Exito(resultado.Mensaje);
        return RedirectToAction("Details", "Alquiler", new { id = pago.IdAlquiler });
    }

    // «Devolver al cliente» desde el detalle del alquiler (terminado o cancelado).
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DevolverAlCliente(int idAlquiler, string metodoPago, string? referencia)
    {
        var resultado = await servicio.DevolverAlClienteAsync(idAlquiler, metodoPago, referencia);
        if (resultado.Exito) Exito(resultado.Mensaje); else Aviso(string.Join(" ", resultado.Errores));
        return RedirectToAction("Details", "Alquiler", new { id = idAlquiler });
    }

    private async Task<IActionResult> FormularioAsync(Pago pago)
    {
        var resumen = await alquileres.ResumenAsync(pago.IdAlquiler);
        if (resumen is null) return NotFound();
        ViewBag.Resumen = resumen;
        return View(pago);
    }
}
