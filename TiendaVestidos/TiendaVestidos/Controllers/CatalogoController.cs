using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Npgsql;
using TiendaVestidos.Data;
using TiendaVestidos.Models;

namespace TiendaVestidos.Controllers;

// Categorías, tallas y colores: /Catalogo?tipo=Categoria | Talla | Color
[Authorize(Roles = Roles.Admin)]
public class CatalogoController(CatalogoRepositorio repo) : BaseController
{
    public async Task<IActionResult> Index(TipoCatalogo tipo = TipoCatalogo.Categoria)
    {
        ViewBag.Info = InfoCatalogo.Todos[tipo];
        return View(await repo.ListarAsync(tipo));
    }

    public IActionResult Create(TipoCatalogo tipo)
    {
        ViewBag.Info = InfoCatalogo.Todos[tipo];
        return View("Form", new Catalogo());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(TipoCatalogo tipo, Catalogo catalogo)
    {
        var info = InfoCatalogo.Todos[tipo];
        ViewBag.Info = info;
        ValidarLargo(info, catalogo);
        if (!ModelState.IsValid) return View("Form", catalogo);
        try
        {
            await repo.CrearAsync(tipo, catalogo);
            Exito($"Se registró {info.Articulo} {info.Singular} «{catalogo.Nombre.Trim()}».");
            return RedirectToAction(nameof(Index), new { tipo });
        }
        catch (PostgresException ex) when (ex.SqlState == ErroresBaseDatos.ValorDuplicado)
        {
            ModelState.AddModelError(nameof(Catalogo.Nombre), $"Ya existe ese nombre en {info.Plural.ToLower()}.");
            return View("Form", catalogo);
        }
    }

    public async Task<IActionResult> Edit(TipoCatalogo tipo, int id)
    {
        ViewBag.Info = InfoCatalogo.Todos[tipo];
        var catalogo = await repo.ObtenerAsync(tipo, id);
        return catalogo is null ? NotFound() : View("Form", catalogo);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(TipoCatalogo tipo, int id, Catalogo catalogo)
    {
        var info = InfoCatalogo.Todos[tipo];
        ViewBag.Info = info;
        catalogo.Id = id;
        ValidarLargo(info, catalogo);
        if (!ModelState.IsValid) return View("Form", catalogo);
        try
        {
            if (await repo.ActualizarAsync(tipo, catalogo) == 0) return NotFound();
            Exito("Cambios guardados.");
            return RedirectToAction(nameof(Index), new { tipo });
        }
        catch (PostgresException ex) when (ex.SqlState == ErroresBaseDatos.ValorDuplicado)
        {
            ModelState.AddModelError(nameof(Catalogo.Nombre), $"Ya existe ese nombre en {info.Plural.ToLower()}.");
            return View("Form", catalogo);
        }
    }

    // Solo se elimina si ningún vestido lo usa (la clave foránea lo impediría igual).
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(TipoCatalogo tipo, int id)
    {
        var catalogo = await repo.ObtenerAsync(tipo, id);
        if (catalogo is null) return NotFound();
        if (catalogo.Vestidos > 0)
        {
            Aviso($"No se puede eliminar «{catalogo.Nombre}»: la usan {catalogo.Vestidos.Contar("vestido", "vestidos")}.");
            return RedirectToAction(nameof(Index), new { tipo });
        }
        try
        {
            await repo.EliminarAsync(tipo, id);
            Exito($"«{catalogo.Nombre}» eliminado.");
        }
        catch (PostgresException ex) when (ex.SqlState == ErroresBaseDatos.ClaveForanea)
        {
            Aviso($"No se puede eliminar «{catalogo.Nombre}»: está relacionado con vestidos.");
        }
        return RedirectToAction(nameof(Index), new { tipo });
    }

    // Talla admite 10 caracteres y color 40 (la anotación del modelo usa el máximo, 50).
    private void ValidarLargo(InfoCatalogo info, Catalogo c)
    {
        if (c.Nombre?.Trim().Length > info.LargoNombre)
            ModelState.AddModelError(nameof(Catalogo.Nombre), $"El nombre admite hasta {info.LargoNombre} caracteres.");
    }
}
