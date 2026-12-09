using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using TiendaVestidos.Data;
using TiendaVestidos.Models;
using TiendaVestidos.Models.ViewModels;

namespace TiendaVestidos.Controllers;

// Portal del cliente: ve solo sus propios alquileres y pagos, y el catálogo de vestidos libres.
// El id del cliente sale de la sesión, nunca de la URL: así no puede ver datos de otra persona.
[Authorize(Roles = Roles.Cliente)]
public class PortalController(AlquilerRepositorio alquileres, PagoRepositorio pagos, VestidoRepositorio vestidos,
    CatalogoRepositorio catalogos, ClienteRepositorio clientes) : BaseController
{
    private int IdCliente => User.Entero(Sesion.IdCliente) ?? throw new InvalidOperationException("La sesión no tiene cliente.");

    public async Task<IActionResult> Index()
    {
        var lista = await alquileres.ListarAsync(null, null, idCliente: IdCliente);
        var filas = new List<AlquilerDelCliente>();
        foreach (var a in lista)
            filas.Add(new AlquilerDelCliente(a, await alquileres.ResumenAsync(a.IdAlquiler)));

        var hoy = DateOnly.FromDateTime(DateTime.Today);
        // El próximo: el entregado que tiene ahora, o la reserva más cercana.
        var proximo = filas.Where(f => f.Alquiler.Estado == Estados.Alquiler.Entregado).OrderBy(f => f.Alquiler.FechaFin).FirstOrDefault()
            ?? filas.Where(f => f.Alquiler.Estado == Estados.Alquiler.Reservado).OrderBy(f => f.Alquiler.FechaInicio).FirstOrDefault();
        if (proximo is not null)
            proximo.Alquiler.Detalles = await alquileres.ListarDetallesAsync(proximo.Alquiler.IdAlquiler);

        return View(new PortalInicio { Proximo = proximo, Historial = filas });
    }

    public async Task<IActionResult> Alquiler(int id)
    {
        var a = await alquileres.ObtenerAsync(id);
        if (a is null || a.IdCliente != IdCliente) return NotFound();
        ViewBag.Resumen = await alquileres.ResumenAsync(id);
        ViewBag.Pagos = await pagos.ListarAsync(id, null, null);
        return View(a);
    }

    public async Task<IActionResult> Catalogo(ReporteDisponibles r)
    {
        ViewBag.Categorias = new SelectList(await catalogos.ListarAsync(TipoCatalogo.Categoria), "Id", "Nombre", r.IdCategoria);
        ViewBag.Tallas = new SelectList(await catalogos.ListarAsync(TipoCatalogo.Talla), "Id", "Nombre", r.IdTalla);
        ModelState.Clear();

        var hoy = DateOnly.FromDateTime(DateTime.Today);
        r.Inicio ??= hoy.AddDays(1);
        r.Fin ??= r.Inicio.Value.AddDays(1);
        if (r.Fin < r.Inicio)
        {
            ModelState.AddModelError(string.Empty, "La fecha «hasta» no puede ser anterior a «desde».");
            return View(r);
        }
        if (r.Inicio < hoy)
        {
            ModelState.AddModelError(string.Empty, "Elija fechas desde hoy en adelante.");
            return View(r);
        }
        r.Vestidos = await vestidos.DisponiblesAsync(r.Inicio.Value, r.Fin.Value, r.IdCategoria, r.IdTalla);
        r.Consultado = true;
        return View(r);
    }

    public async Task<IActionResult> Cuenta() => View(await clientes.ObtenerAsync(IdCliente));
}
