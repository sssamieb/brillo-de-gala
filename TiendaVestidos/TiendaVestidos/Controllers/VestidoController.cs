using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Npgsql;
using TiendaVestidos.Data;
using TiendaVestidos.Models;
using TiendaVestidos.Services;

namespace TiendaVestidos.Controllers;

// Vestidos (/Vestido): catálogo con filtros, ficha, registrar, editar, fotos y vestidos libres por fechas.
// Las consultas están en Data/VestidoRepositorio.cs; la disponibilidad, en Data/Disponibilidad.cs.
[Authorize(Roles = Roles.Personal)]
public class VestidoController(VestidoRepositorio repo, CatalogoRepositorio catalogos,
    AlquilerRepositorio alquileres, MantenimientoRepositorio mantenimientos, FotosVestido fotos) : BaseController
{
    // Listado con búsqueda y filtros por categoría, talla, color y estado.
    public async Task<IActionResult> Index(FiltroVestido filtro)
    {
        await CargarCatalogosAsync();
        ViewBag.Filtro = filtro;
        return View(await repo.ListarAsync(filtro));
    }

    // inicio/fin: si se abre desde "¿Qué vestidos están libres?", el botón "Alquilar este vestido" lleva esas fechas.
    public async Task<IActionResult> Details(int id, DateOnly? inicio, DateOnly? fin)
    {
        ViewBag.Inicio = inicio;
        ViewBag.Fin = fin;
        var vestido = await repo.ObtenerAsync(id);
        if (vestido is null) return NotFound();
        ViewBag.Alquileres = await alquileres.DetallesPorVestidoAsync(id);
        ViewBag.Mantenimientos = await mantenimientos.ListarAsync(null, null, id);
        // Desde la lista se pide solo la ficha, para mostrarla en una ventana encima.
        if (Request.Headers["X-Ficha"] == "1") return PartialView("_Modal", vestido);
        return View(vestido);
    }

    // Para el formulario de alquiler: qué vestidos están libres entre esas fechas (lista de ids).
    public async Task<IActionResult> Libres(DateOnly inicio, DateOnly fin)
    {
        if (fin < inicio) return Json(Array.Empty<int>());
        var libres = await repo.DisponiblesAsync(inicio, fin, null, null);
        return Json(libres.Select(v => v.IdVestido));
    }

    [Authorize(Roles = Roles.Admin)]

    public async Task<IActionResult> Create()
    {
        await CargarCatalogosAsync();
        // El código se pone solo con el siguiente libre; se puede cambiar si hace falta.
        return View(new Vestido { FechaAdquisicion = DateOnly.FromDateTime(DateTime.Today), Codigo = await repo.SiguienteCodigoAsync() });
    }

    [Authorize(Roles = Roles.Admin)]

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(FotosVestido.TamanoMaximo + 1024 * 1024)]
    public async Task<IActionResult> Create(Vestido vestido, IFormFile? foto)
    {
        vestido.Estado = Estados.Vestido.Operativo;   // una prenda nueva entra operativa
        if (string.IsNullOrWhiteSpace(vestido.Codigo))   // si lo dejaron vacío, se pone el siguiente libre
        {
            vestido.Codigo = await repo.SiguienteCodigoAsync();
            ModelState.Remove(nameof(Vestido.Codigo));
        }
        vestido.Codigo = vestido.Codigo.Trim().ToUpperInvariant();
        ValidarMontos(vestido);
        if (!ModelState.IsValid) return await FormularioAsync(vestido);
        try
        {
            var id = await repo.CrearAsync(vestido);
            if (foto is not null && await fotos.GuardarAsync(id, foto) is string errorFoto)
            {
                Aviso($"{vestido.Nombre.Trim()} quedó registrado, pero la foto no se guardó: {errorFoto} Puede subirla con «Editar».");
                return RedirectToAction(nameof(Details), new { id });
            }
            Exito($"{vestido.Nombre.Trim()} quedó registrado (código {vestido.Codigo.ToUpperInvariant()}).");
            return RedirectToAction(nameof(Details), new { id });
        }
        catch (PostgresException ex) when (ex.SqlState == ErroresBaseDatos.ValorDuplicado)
        {
            ModelState.AddModelError(nameof(Vestido.Codigo), "Ya existe un vestido con ese código.");
            return await FormularioAsync(vestido);
        }
        catch (PostgresException ex) when (ex.SqlState == ErroresBaseDatos.ClaveForanea)
        {
            ModelState.AddModelError(string.Empty, "La categoría, talla o color elegido ya no existe.");
            return await FormularioAsync(vestido);
        }
    }

    [Authorize(Roles = Roles.Admin)]

    public async Task<IActionResult> Edit(int id)
    {
        var vestido = await repo.ObtenerAsync(id);
        return vestido is null ? NotFound() : await FormularioAsync(vestido);
    }

    [Authorize(Roles = Roles.Admin)]

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(FotosVestido.TamanoMaximo + 1024 * 1024)]
    public async Task<IActionResult> Edit(int id, Vestido vestido, IFormFile? foto, bool quitarFoto)
    {
        if (id != vestido.IdVestido) return BadRequest();
        var actual = await repo.ObtenerAsync(id);
        if (actual is null) return NotFound();

        ValidarMontos(vestido);
        // El estado MANTENIMIENTO lo maneja el módulo de mantenimiento; aquí solo se da de baja o se reactiva.
        if (!EstadosPermitidos(actual.Estado).Contains(vestido.Estado))
            ModelState.AddModelError(nameof(Vestido.Estado), "Cambio de estado no permitido. El mantenimiento se gestiona en el módulo Mantenimiento.");
        if (vestido.Estado == Estados.Vestido.Baja && actual.Estado != Estados.Vestido.Baja)
        {
            var activos = await repo.ContarDetallesActivosAsync(id);
            if (activos > 0)
                ModelState.AddModelError(nameof(Vestido.Estado), $"No se puede dar de baja: tiene {activos} reserva(s) o entrega(s) vigentes.");
        }
        if (!ModelState.IsValid) return await FormularioAsync(vestido, actual.Estado);

        try
        {
            await repo.ActualizarAsync(vestido);
            if (actual.Estado == Estados.Vestido.Baja && vestido.Estado == Estados.Vestido.Operativo)
                await repo.SincronizarEstadoAsync(id);
            if (foto is not null)
            {
                if (await fotos.GuardarAsync(id, foto) is string errorFoto)
                {
                    Aviso($"Los datos se guardaron, pero la foto no: {errorFoto}");
                    return RedirectToAction(nameof(Details), new { id });
                }
            }
            else if (quitarFoto) fotos.Quitar(id);
            Exito(foto is not null ? "Cambios y foto guardados." : quitarFoto ? "Cambios guardados; se quitó la foto." : "Cambios guardados.");
            return RedirectToAction(nameof(Details), new { id });
        }
        catch (PostgresException ex) when (ex.SqlState == ErroresBaseDatos.ValorDuplicado)
        {
            ModelState.AddModelError(nameof(Vestido.Codigo), "Ya existe otro vestido con ese código.");
            return await FormularioAsync(vestido, actual.Estado);
        }
    }

    // Foto soltada sobre la tarjeta del vestido en la lista: se guarda sin abrir el formulario. Responde JSON.
    [Authorize(Roles = Roles.Admin)]
    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(FotosVestido.TamanoMaximo + 1024 * 1024)]
    public async Task<IActionResult> Foto(int id, IFormFile? foto)
    {
        var vestido = await repo.ObtenerAsync(id);
        if (vestido is null) return NotFound(new { ok = false, mensaje = "Ese vestido ya no existe." });
        if (foto is null) return BadRequest(new { ok = false, mensaje = "No llegó ninguna foto. Pruebe de nuevo." });
        if (await fotos.GuardarAsync(id, foto) is string error) return BadRequest(new { ok = false, mensaje = error });
        return Json(new { ok = true, url = fotos.Url(id), mensaje = $"Foto de {vestido.Nombre} guardada." });
    }

    [Authorize(Roles = Roles.Admin)]

    public async Task<IActionResult> Delete(int id)
    {
        var vestido = await repo.ObtenerAsync(id);
        if (vestido is null) return NotFound();
        ViewBag.Referencias = await repo.ContarReferenciasAsync(id);
        return View(vestido);
    }

    [Authorize(Roles = Roles.Admin)]

    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var referencias = await repo.ContarReferenciasAsync(id);
        if (referencias > 0)
        {
            Aviso($"No se puede eliminar: el vestido tiene {referencias.Contar("alquiler o arreglo", "alquileres o arreglos")} guardados. Si ya no se usa, márquelo como «de baja».");
            return RedirectToAction(nameof(Details), new { id });
        }
        try
        {
            await repo.EliminarAsync(id);
            fotos.Quitar(id);
            Exito("Vestido eliminado.");
            return RedirectToAction(nameof(Index));
        }
        catch (PostgresException ex) when (ex.SqlState == ErroresBaseDatos.ClaveForanea)
        {
            Aviso("No se puede eliminar: el vestido está relacionado con otras operaciones.");
            return RedirectToAction(nameof(Details), new { id });
        }
    }

    private static string[] EstadosPermitidos(string actual) => actual == Estados.Vestido.Mantenimiento
        ? [Estados.Vestido.Mantenimiento, Estados.Vestido.Baja]
        : [Estados.Vestido.Operativo, Estados.Vestido.Baja];

    private void ValidarMontos(Vestido v)
    {
        if (Decimal.Round(v.PrecioAlquiler, 2) != v.PrecioAlquiler || Decimal.Round(v.Garantia, 2) != v.Garantia
            || v.PrecioCompra is decimal c && Decimal.Round(c, 2) != c)
            ModelState.AddModelError(string.Empty, "Los montos admiten hasta dos decimales.");
    }

    private async Task<IActionResult> FormularioAsync(Vestido vestido, string? estadoActual = null)
    {
        await CargarCatalogosAsync();
        ViewBag.Estados = EstadosPermitidos(estadoActual ?? vestido.Estado);
        return View(vestido);
    }

    private async Task CargarCatalogosAsync()
    {
        ViewBag.Categorias = new SelectList(await catalogos.ListarAsync(TipoCatalogo.Categoria), "Id", "Nombre");
        ViewBag.Tallas = new SelectList(await catalogos.ListarAsync(TipoCatalogo.Talla), "Id", "Nombre");
        ViewBag.Colores = new SelectList(await catalogos.ListarAsync(TipoCatalogo.Color), "Id", "Nombre");
    }
}
