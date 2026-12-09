using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TiendaVestidos.Data;
using TiendaVestidos.Models;
using TiendaVestidos.Models.ViewModels;
using TiendaVestidos.Services;

namespace TiendaVestidos.Controllers;

[Authorize]
public class HomeController(InicioRepositorio inicio, AlquilerRepositorio alquileres, PagoRepositorio pagos, FotosInicio fotosInicio) : BaseController
{
    // Cada rol entra a su propia página de inicio.
    public async Task<IActionResult> Index()
    {
        if (User.IsInRole(Roles.Cliente)) return RedirectToAction("Index", "Portal");
        if (!User.EsAdmin()) return RedirectToAction(nameof(Mostrador));

        // Administrador: resumen de la tienda.
        var resumen = await inicio.ResumenAsync();
        resumen.IngresosMes = await pagos.IngresosMesActualAsync();
        resumen.SaldoPendiente = (await alquileres.ResumenesAsync()).Where(r => r.SaldoAlquiler > 0).Sum(r => r.SaldoAlquiler);
        resumen.UltimosAlquileres = await alquileres.UltimosAsync(6);
        (resumen.AlquileresMes, resumen.IngresosMesAnterior) = await inicio.MesAsync();
        resumen.IngresosPorMes = await inicio.IngresosPorMesAsync(6);
        resumen.PorCategoria = await inicio.PorCategoriaAsync();
        resumen.TopVestidos = await inicio.TopVestidosAsync(5);
        resumen.PorMetodo = await inicio.PorMetodoAsync();
        resumen.PorEmpleado = await inicio.PorEmpleadoAsync();
        return View(resumen);
    }

    // Mostrador de hoy: lo que hay que entregar y recibir hoy, y la caja del día.
    [Authorize(Roles = Roles.Personal)]
    public async Task<IActionResult> Mostrador()
    {
        var hoy = DateOnly.FromDateTime(DateTime.Today);
        var vm = new MostradorHoy
        {
            Entregas = (await alquileres.ListarAsync(Estados.Alquiler.Reservado, null))
                .Where(a => a.FechaInicio <= hoy).OrderBy(a => a.FechaInicio).ToList(),
            Devoluciones = (await alquileres.PendientesDevolucionAsync()).Where(p => p.FechaPrevista <= hoy).ToList(),
            Caja = await inicio.CajaDeHoyAsync(),
        };
        foreach (var a in vm.Entregas)
            vm.Saldos[a.IdAlquiler] = (await alquileres.ResumenAsync(a.IdAlquiler))?.SaldoAlquiler ?? 0;
        return View(vm);
    }

    // Ajustes: lo que el administrador usa poco (empleados, cuentas, catálogos), reunido en una sola página.
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Ajustes() => View(await inicio.AjustesAsync());

    // Ajustes › Fotos del inicio de sesión: las 4 fotos de la franja de arriba.
    [Authorize(Roles = Roles.Admin)]
    public IActionResult FotosInicio() => View();

    [Authorize(Roles = Roles.Admin), HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(FotosVestido.TamanoMaximo + 1024 * 1024)]
    public async Task<IActionResult> FotoInicio(int n, IFormFile? foto)
    {
        if (!Services.FotosInicio.Valida(n)) return BadRequest();
        if (foto is null) Aviso("Primero elija una foto con «Cambiar foto».");
        else if (await fotosInicio.GuardarAsync(n, foto) is string error) Aviso(error);
        else Exito($"Foto {n} cambiada. Así se ve ahora el inicio de sesión.");
        return RedirectToAction(nameof(FotosInicio));
    }

    [Authorize(Roles = Roles.Admin), HttpPost, ValidateAntiForgeryToken]
    public IActionResult FotoInicioOriginal(int n)
    {
        if (!Services.FotosInicio.Valida(n)) return BadRequest();
        fotosInicio.VolverAOriginal(n);
        Exito($"La foto {n} volvió a ser la original.");
        return RedirectToAction(nameof(FotosInicio));
    }

    [AllowAnonymous]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() =>
        View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
}
