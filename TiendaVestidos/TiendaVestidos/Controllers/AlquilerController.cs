using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TiendaVestidos.Data;
using TiendaVestidos.Models;
using TiendaVestidos.Models.ViewModels;
using TiendaVestidos.Services;

namespace TiendaVestidos.Controllers;

// Alquileres (/Alquiler): listado, ficha, nuevo alquiler, entregar, deshacer la entrega y cancelar.
// Las reglas no están aquí: las aplica AlquilerService (Services/AlquilerService.cs).
[Authorize(Roles = Roles.Personal)]
public class AlquilerController(AlquilerRepositorio repo, AlquilerService servicio, ClienteRepositorio clientes,
    EmpleadoRepositorio empleados, VestidoRepositorio vestidos, PagoRepositorio pagos, ReglasTienda reglas) : BaseController
{
    public async Task<IActionResult> Index(string? estado, string? q)
    {
        ViewBag.Estado = estado;
        ViewBag.Q = q;
        return View(await repo.ListarAsync(estado, q));
    }

    // Detalle: vestidos, subtotales generados por PostgreSQL, pagos, saldos y acciones según el estado.
    public async Task<IActionResult> Details(int id)
    {
        var alquiler = await repo.ObtenerAsync(id);
        if (alquiler is null) return NotFound();
        ViewBag.Resumen = await repo.ResumenAsync(id);
        ViewBag.Reglas = reglas.Actuales;
        ViewBag.Pagos = await pagos.ListarAsync(id, null, null);
        // Desde una lista se pide solo la ficha, para mostrarla en una ventana encima.
        if (Request.Headers["X-Ficha"] == "1") return PartialView("_Modal", alquiler);
        return View(alquiler);
    }

    // Se puede llegar con la clienta elegida (desde su ficha) o con el vestido y las fechas (desde "¿Qué vestidos están libres?").
    public async Task<IActionResult> Create(int? idCliente, int? idVestido, DateOnly? inicio, DateOnly? fin)
    {
        var hoy = DateOnly.FromDateTime(DateTime.Today);
        (inicio, fin) = (Fechas.Acotar(inicio), Fechas.Acotar(fin));
        var desde = inicio is { } i && i >= hoy ? i : hoy.AddDays(1);
        var hasta = fin is { } f && f >= desde ? f : desde.AddDays(1);
        var vm = new AlquilerNuevo { IdCliente = idCliente ?? 0, IdEmpleado = IdEmpleadoSesion };
        var detalle = new DetalleNuevo { FechaInicio = desde, FechaFin = hasta };
        if (idVestido is { } v && await vestidos.ObtenerAsync(v) is { } vestido)
        {
            detalle.IdVestido = vestido.IdVestido;
            detalle.PrecioAlquiler = vestido.PrecioAlquiler;
            detalle.Garantia = vestido.Garantia;
        }
        vm.Detalles.Add(detalle);
        return await FormularioAsync(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(AlquilerNuevo vm)
    {
        // El alquiler lo registra siempre quien inició sesión (no se puede elegir a otro empleado).
        vm.IdEmpleado = IdEmpleadoSesion;
        ModelState.Remove(nameof(vm.IdEmpleado));
        if (!ModelState.IsValid) return await FormularioAsync(vm);

        var resultado = await servicio.RegistrarAsync(vm, User.EsAdmin());
        if (!resultado.Exito)
        {
            AgregarErrores(resultado);
            return await FormularioAsync(vm);
        }
        Exito(resultado.Mensaje);
        TempData["ComprobanteNuevo"] = true;   // la ficha ofrece enseguida imprimir o descargar el comprobante
        return RedirectToAction(nameof(Details), new { id = resultado.Id });
    }

    // Comprobante en PDF: dos hojas, una para el cliente y otra para la tienda.
    // descargar=true lo baja como archivo; si no, se abre en el navegador para imprimirlo.
    public async Task<IActionResult> Comprobante(int id, bool descargar = false)
    {
        var alquiler = await repo.ObtenerAsync(id);
        if (alquiler is null) return NotFound();
        var pdf = ComprobanteAlquiler.Generar(alquiler, await repo.ResumenAsync(id) ?? new ResumenCuenta(),
            await pagos.ListarAsync(id, null, null), reglas.Actuales, ComprobanteAlquiler.AmbasCopias);
        return Pdf(pdf, ComprobanteAlquiler.NombreArchivo(id, null), descargar);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Entregar(int id, bool forzar = false)
    {
        // Entregar sin haber cobrado todo: solo el administrador.
        var resultado = await servicio.EntregarAsync(id, forzar && User.EsAdmin());
        if (resultado.Exito && User.EsAdmin()) OfrecerDeshacer(Url.Action(nameof(DeshacerEntrega), new { id }));
        return Responder(resultado, id);
    }

    // Deshacer una entrega abre la puerta a cancelar y devolver todo el dinero: solo el administrador.
    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> DeshacerEntrega(int id) => Responder(await servicio.DeshacerEntregaAsync(id), id);

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancelar(int id) => Responder(await servicio.CancelarAsync(id), id);

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Observaciones(int id, string? observaciones)
    {
        await repo.ActualizarObservacionesAsync(id, observaciones);
        Exito("Observaciones guardadas.");
        return RedirectToAction(nameof(Details), new { id });
    }

    private IActionResult Responder(Resultado resultado, int id)
    {
        if (resultado.Exito) Exito(resultado.Mensaje);
        else Aviso(string.Join(" ", resultado.Errores));
        return RedirectToAction(nameof(Details), new { id });
    }

    private int IdEmpleadoSesion => User.Entero(Sesion.IdEmpleado) ?? 0;

    // Solo se ofrecen clientes y empleados activos, y vestidos OPERATIVOS.
    private async Task<IActionResult> FormularioAsync(AlquilerNuevo vm)
    {
        if (vm.Detalles.Count == 0) vm.Detalles.Add(new DetalleNuevo());
        ViewBag.Clientes = await clientes.ListarActivosAsync();
        ViewBag.Empleados = await empleados.ListarActivosAsync();
        ViewBag.Vestidos = await vestidos.ListarOperativosAsync();
        ViewBag.Reglas = reglas.Actuales;
        return View(vm);
    }
}
