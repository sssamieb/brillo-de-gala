using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Npgsql;
using TiendaVestidos.Data;
using TiendaVestidos.Models;

namespace TiendaVestidos.Controllers;

// Clientes (/Cliente): listado con búsqueda, ficha en ventana, registrar, editar y eliminar.
// Las consultas están en Data/PersonaRepositorio.cs (ClienteRepositorio).
[Authorize(Roles = Roles.Personal)]
public class ClienteController(ClienteRepositorio repo, AlquilerRepositorio alquileres) : BaseController
{
    // GET /Cliente?q=lopez&estado=activos
    public async Task<IActionResult> Index(string? q, string? estado)
    {
        ViewBag.Q = q;
        ViewBag.Estado = estado;
        bool? activo = estado switch { "activos" => true, "inactivos" => false, _ => null };
        return View(await repo.ListarAsync(q, activo));
    }

    public async Task<IActionResult> Details(int id)
    {
        var cliente = await repo.ObtenerAsync(id);
        if (cliente is null) return NotFound();
        ViewBag.Alquileres = await alquileres.ListarAsync(null, null, id);
        // Desde la lista se pide solo la ficha, para mostrarla en una ventana encima.
        if (Request.Headers["X-Ficha"] == "1") return PartialView("_Modal", cliente);
        return View(cliente);
    }

    public IActionResult Create() => View(new Cliente());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Cliente cliente, string? volver)
    {
        if (!ModelState.IsValid) return View(cliente);
        try
        {
            var id = await repo.CrearAsync(cliente);
            Exito($"Cliente {cliente.NombreCompleto} registrado.");
            // Si vino desde "Nuevo alquiler", vuelve al alquiler con la clienta ya elegida.
            if (volver == "alquiler") return RedirectToAction("Create", "Alquiler", new { idCliente = id });
            return RedirectToAction(nameof(Details), new { id });
        }
        catch (PostgresException ex) when (ex.SqlState == ErroresBaseDatos.ValorDuplicado)
        {
            ModelState.AddModelError(nameof(Cliente.Ci), "Ya existe un cliente con ese CI.");
            return View(cliente);
        }
    }

    public async Task<IActionResult> Edit(int id)
    {
        var cliente = await repo.ObtenerAsync(id);
        return cliente is null ? NotFound() : View(cliente);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Cliente cliente)
    {
        if (id != cliente.IdCliente) return BadRequest();
        if (!ModelState.IsValid) return View(cliente);
        try
        {
            if (await repo.ActualizarAsync(cliente) == 0) return NotFound();
            Exito("Cambios guardados.");
            return RedirectToAction(nameof(Details), new { id });
        }
        catch (PostgresException ex) when (ex.SqlState == ErroresBaseDatos.ValorDuplicado)
        {
            ModelState.AddModelError(nameof(Cliente.Ci), "Ya existe otro cliente con ese CI.");
            return View(cliente);
        }
    }

    // Confirmación: si el cliente tiene alquileres, se informa que no se puede eliminar.
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Delete(int id)
    {
        var cliente = await repo.ObtenerAsync(id);
        if (cliente is null) return NotFound();
        ViewBag.Referencias = await repo.ContarAlquileresAsync(id);
        return View(cliente);
    }

    [Authorize(Roles = Roles.Admin)]

    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var referencias = await repo.ContarAlquileresAsync(id);
        if (referencias > 0)
        {
            Aviso($"No se puede eliminar: el cliente tiene {referencias} alquiler(es) en el historial. Puede marcarlo como inactivo.");
            return RedirectToAction(nameof(Details), new { id });
        }
        try
        {
            await repo.EliminarAsync(id);
            Exito("Cliente eliminado.");
            return RedirectToAction(nameof(Index));
        }
        catch (PostgresException ex) when (ex.SqlState == ErroresBaseDatos.ClaveForanea)
        {
            Aviso("No se puede eliminar: el cliente está relacionado con otras operaciones.");
            return RedirectToAction(nameof(Details), new { id });
        }
    }
}
