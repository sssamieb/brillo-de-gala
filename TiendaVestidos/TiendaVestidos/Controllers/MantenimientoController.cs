using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TiendaVestidos.Data;
using TiendaVestidos.Models;
using TiendaVestidos.Services;

namespace TiendaVestidos.Controllers;

// Vestidos en arreglo (/Mantenimiento): lavados, reparaciones y ajustes; iniciar, terminar y reabrir.
// Las reglas están en MantenimientoService (Services/OperacionesService.cs).
[Authorize(Roles = Roles.Personal)]
public class MantenimientoController(MantenimientoRepositorio repo, MantenimientoService servicio, VestidoRepositorio vestidos) : BaseController
{
    public async Task<IActionResult> Index(string? estado, string? tipo)
    {
        ViewBag.Estado = estado;
        ViewBag.Tipo = tipo;
        return View(await repo.ListarAsync(estado, tipo, null));
    }

    public async Task<IActionResult> Create(int? idVestido)
    {
        var m = new Mantenimiento { IdVestido = idVestido ?? 0, FechaInicio = DateOnly.FromDateTime(DateTime.Today) };
        return await FormularioAsync(m);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Mantenimiento m)
    {
        if (!ModelState.IsValid) return await FormularioAsync(m);
        var resultado = await servicio.RegistrarAsync(m);
        if (!resultado.Exito)
        {
            AgregarErrores(resultado);
            return await FormularioAsync(m);
        }
        Exito(resultado.Mensaje);
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var m = await repo.ObtenerAsync(id);
        if (m is null) return NotFound();
        if (!m.Abierto)
        {
            Aviso("Este arreglo ya está terminado y no se puede cambiar.");
            return RedirectToAction(nameof(Index));
        }
        return await FormularioAsync(m);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Mantenimiento m)
    {
        if (id != m.IdMantenimiento) return BadRequest();
        if (!ModelState.IsValid) return await FormularioAsync(m);
        var resultado = await servicio.ActualizarAsync(m);
        if (!resultado.Exito)
        {
            AgregarErrores(resultado);
            return await FormularioAsync(m);
        }
        Exito(resultado.Mensaje);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Iniciar(int id) => Responder(await servicio.IniciarAsync(id));

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Finalizar(int id)
    {
        var antes = await repo.ObtenerAsync(id);
        var resultado = await servicio.FinalizarAsync(id);
        if (resultado.Exito && antes is not null)
        {
            resultado.Mensaje = $"Listo: {antes.NombreVestido} ya se puede alquilar.";
            OfrecerDeshacer(Url.Action(nameof(Reabrir), new { id, estado = antes.Estado, fin = antes.FechaFin?.ToString("yyyy-MM-dd") }));
        }
        return Responder(resultado);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Reabrir(int id, string estado, DateOnly? fin)
    {
        var resultado = await servicio.ReabrirAsync(id, estado, fin);
        if (resultado.Exito) resultado.Mensaje = "Se deshizo: el arreglo sigue abierto.";
        return Responder(resultado);
    }

    private IActionResult Responder(Resultado resultado)
    {
        if (resultado.Exito) Exito(resultado.Mensaje);
        else Aviso(string.Join(" ", resultado.Errores));
        return RedirectToAction(nameof(Index));
    }

    private async Task<IActionResult> FormularioAsync(Mantenimiento m)
    {
        // Al volver a mostrar el formulario de edición, se recupera el nombre del vestido (no viaja en el formulario).
        if (m.IdMantenimiento > 0 && m.CodigoVestido is null && await vestidos.ObtenerAsync(m.IdVestido) is { } v)
            (m.CodigoVestido, m.NombreVestido) = (v.Codigo, v.Nombre);
        ViewBag.Vestidos = await vestidos.ListarNoBajaAsync();
        return View(m);
    }
}
