using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using TiendaVestidos.Data;
using TiendaVestidos.Models;
using TiendaVestidos.Models.ViewModels;

namespace TiendaVestidos.Controllers;

// Los cinco reportes mínimos de la consigna. Todos consultan PostgreSQL en el momento.
[Authorize(Roles = Roles.Personal)]
public class ReporteController(VestidoRepositorio vestidos, CatalogoRepositorio catalogos, ClienteRepositorio clientes,
    AlquilerRepositorio alquileres, PagoRepositorio pagos) : BaseController
{
    public IActionResult Index() => View();

    // 1. Vestidos disponibles para un intervalo de fechas, con filtros de categoría o talla.
    public async Task<IActionResult> Disponibles(ReporteDisponibles r)
    {
        ViewBag.Categorias = new SelectList(await catalogos.ListarAsync(TipoCatalogo.Categoria), "Id", "Nombre");
        ViewBag.Tallas = new SelectList(await catalogos.ListarAsync(TipoCatalogo.Talla), "Id", "Nombre");
        ModelState.Clear();

        (r.Inicio, r.Fin) = (Fechas.Acotar(r.Inicio), Fechas.Acotar(r.Fin));
        // Primera visita: se muestra lo libre de hoy a mañana, para que la página nunca empiece vacía.
        if (r.Inicio is null && r.Fin is null && Request.Query.Count == 0)
        {
            r.Inicio = DateOnly.FromDateTime(DateTime.Today);
            r.Fin = r.Inicio.Value.AddDays(1);
        }
        if (r.Inicio is null || r.Fin is null) return View(r);   // falta una fecha: solo el formulario
        if (r.Fin < r.Inicio)
        {
            ModelState.AddModelError(string.Empty, "La fecha de fin no puede ser anterior a la fecha de inicio.");
            return View(r);
        }
        r.Vestidos = await vestidos.DisponiblesAsync(r.Inicio.Value, r.Fin.Value, r.IdCategoria, r.IdTalla);
        r.Consultado = true;
        return View(r);
    }

    // 2. Historial de alquileres por cliente.
    public async Task<IActionResult> Historial(int? idCliente)
    {
        ViewBag.Clientes = await clientes.ListarAsync(null, null);
        var r = new ReporteHistorial { IdCliente = idCliente };
        if (idCliente is int id)
        {
            r.Cliente = await clientes.ObtenerAsync(id);
            r.Alquileres = await alquileres.ListarAsync(null, null, id);
        }
        return View(r);
    }

    // 3. Alquileres con detalles entregados pendientes de devolución y fecha prevista.
    public async Task<IActionResult> Pendientes() => View(await alquileres.PendientesDevolucionAsync());

    // 4. Pagos y saldos pendientes, diferenciando garantía y multas.
    public async Task<IActionResult> Saldos(bool soloPendientes = false, bool conDeuda = false)
    {
        ViewBag.SoloPendientes = soloPendientes && !conDeuda;
        ViewBag.ConDeuda = conDeuda;
        var lista = await alquileres.ResumenesAsync();
        if (conDeuda)   // terminados (volvieron los vestidos) que todavía deben alquiler o multas
            lista = lista.Where(r => r.Estado == Estados.Alquiler.Finalizado && r.Deuda > 0).ToList();
        else if (soloPendientes)
            lista = lista.Where(r => r.SaldoAlquiler > 0 || r.GarantiaPorCobrar > 0 || r.MultasPendientes > 0).ToList();
        return View(lista);
    }

    // 5. Ingresos por alquiler en un intervalo (ANTICIPO + ALQUILER).
    public async Task<IActionResult> Ingresos(DateOnly? desde, DateOnly? hasta)
    {
        var hoy = DateOnly.FromDateTime(DateTime.Today);
        var d = Fechas.Acotar(desde) ?? new DateOnly(hoy.Year, hoy.Month, 1);
        var h = Fechas.Acotar(hasta) ?? d.AddMonths(1).AddDays(-1);
        if (h < d)
        {
            ModelState.AddModelError(string.Empty, "La fecha «hasta» no puede ser anterior a «desde».");
            return View(new ReporteIngresos { Desde = d, Hasta = h });
        }
        return View(await pagos.IngresosAsync(d, h));
    }
}
