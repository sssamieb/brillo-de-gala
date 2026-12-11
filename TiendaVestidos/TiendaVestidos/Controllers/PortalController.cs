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
    CatalogoRepositorio catalogos, ClienteRepositorio clientes, UsuarioRepositorio usuarios, TiendaVestidos.Services.AlquilerService servicio, TiendaVestidos.Services.ReglasTienda reglas) : BaseController
{
    private int IdCliente => User.Entero(Sesion.IdCliente) ?? throw new InvalidOperationException("La sesión no tiene cliente.");

    public async Task<IActionResult> Index()
    {
        var lista = await alquileres.ListarAsync(null, null, idCliente: IdCliente);
        var filas = new List<AlquilerDelCliente>();
        foreach (var a in lista)
        {
            a.Detalles = await alquileres.ListarDetallesAsync(a.IdAlquiler);   // para la foto y los nombres en el historial
            filas.Add(new AlquilerDelCliente(a, await alquileres.ResumenAsync(a.IdAlquiler)));
        }

        var hoy = DateOnly.FromDateTime(DateTime.Today);
        // El próximo: el entregado que tiene ahora, o la reserva más cercana.
        var proximo = filas.Where(f => f.Alquiler.Estado == Estados.Alquiler.Entregado).OrderBy(f => f.Alquiler.FechaFin).FirstOrDefault()
            ?? filas.Where(f => f.Alquiler.Estado == Estados.Alquiler.Reservado).OrderBy(f => f.Alquiler.FechaInicio).FirstOrDefault();

        // El historial, del más nuevo al más viejo (por la fecha en que se retira el vestido).
        filas = filas.OrderByDescending(f => f.Alquiler.FechaInicio ?? DateOnly.MinValue).ThenByDescending(f => f.Alquiler.IdAlquiler).ToList();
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

    // Comprobante del alquiler en PDF: el cliente solo baja la copia del cliente de sus propios alquileres.
    public async Task<IActionResult> Comprobante(int id, bool descargar = false)
    {
        var a = await alquileres.ObtenerAsync(id);
        if (a is null || a.IdCliente != IdCliente) return NotFound();
        const string copia = TiendaVestidos.Services.ComprobanteAlquiler.CopiaCliente;
        var pdf = TiendaVestidos.Services.ComprobanteAlquiler.Generar(a, await alquileres.ResumenAsync(id) ?? new ResumenCuenta(),
            await pagos.ListarAsync(id, null, null), reglas.Actuales, [copia]);
        return Pdf(pdf, TiendaVestidos.Services.ComprobanteAlquiler.NombreArchivo(id, copia), descargar);
    }

    // Ficha del vestido para el cliente (en una ventana desde el catálogo): fotos, precio y, si está libre
    // en las fechas elegidas, el botón para reservarlo.
    public async Task<IActionResult> Vestido(int id, DateOnly? inicio, DateOnly? fin)
    {
        var v = await vestidos.ObtenerAsync(id);
        if (v is null || v.Estado == Estados.Vestido.Baja) return NotFound();
        var hoy = DateOnly.FromDateTime(DateTime.Today);
        (inicio, fin) = (Fechas.Acotar(inicio), Fechas.Acotar(fin));
        var ini = inicio is DateOnly i && i >= hoy ? i : hoy.AddDays(1);
        var fn = fin is DateOnly f && f >= ini ? f : ini.AddDays(1);
        var libre = (await vestidos.DisponiblesAsync(ini, fn, null, null)).Any(x => x.IdVestido == id);
        var modelo = new VestidoParaCliente(v, ini, fn, libre, reglas.Actuales, await ProblemaParaReservarAsync(ini, fn));
        return Request.Headers["X-Ficha"] == "1" ? PartialView("_Vestido", modelo) : View("Vestido", modelo);
    }

    // El cliente reserva un vestido: queda un alquiler RESERVADO a su nombre, sin pagos. Se paga y se retira en la tienda.
    // Las mismas reglas que en el mostrador (vestido operativo, sin choques de fechas ni arreglos) las revisa AlquilerService.
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Reservar(int idVestido, DateOnly inicio, DateOnly fin)
    {
        var hoy = DateOnly.FromDateTime(DateTime.Today);
        var volver = RedirectToAction(nameof(Catalogo), new { Inicio = inicio.ToString("yyyy-MM-dd"), Fin = fin.ToString("yyyy-MM-dd") });
        if (inicio < hoy || fin < inicio || Fechas.Acotar(inicio) is null || Fechas.Acotar(fin) is null)
        {
            Aviso("Revise las fechas: deben ser desde hoy en adelante y «hasta» no puede ser antes de «desde».");
            return volver;
        }
        if (await ProblemaParaReservarAsync(inicio, fin) is string problema)
        {
            Aviso(problema);
            return volver;
        }
        if (await usuarios.EmpleadoReservasWebAsync() is not int idEmpleado)
        {
            Aviso("Por ahora no se puede reservar por internet. Llame a la tienda, por favor.");
            return volver;
        }
        var r = await servicio.RegistrarAsync(esAdmin: false, reservasWebMaximas: reglas.Actuales.ReservasWebMaximas, vm: new AlquilerNuevo
        {
            IdCliente = IdCliente,
            IdEmpleado = idEmpleado,
            Observaciones = Estados.Alquiler.NotaReservaWeb,
            Detalles = [new DetalleNuevo { IdVestido = idVestido, FechaInicio = inicio, FechaFin = fin }],
        });
        if (!r.Exito)
        {
            Aviso("No se pudo reservar: " + string.Join(" ", r.Errores));
            return volver;
        }
        Exito($"¡Listo! El vestido quedó reservado a su nombre. Pague el anticipo en la tienda en las próximas {reglas.Actuales.HorasParaPagarAnticipo} horas; si no, la reserva se cancela sola.");
        return RedirectToAction(nameof(Alquiler), new { id = r.Id });
    }

    // Límites de las reservas por internet (Ajustes › Reglas de la tienda). null = puede reservar.
    private async Task<string?> ProblemaParaReservarAsync(DateOnly inicio, DateOnly fin)
    {
        var r = reglas.Actuales;
        if (inicio > DateOnly.FromDateTime(DateTime.Today).AddMonths(r.MesesAnticipacionWeb))
            return $"Por internet se reserva con hasta {r.MesesAnticipacionWeb} {(r.MesesAnticipacionWeb == 1 ? "mes" : "meses")} de anticipación. Para fechas más lejanas, llame a la tienda.";
        if (fin >= inicio && DetalleAlquiler.DiasDeAlquiler(inicio, fin) > Fechas.DiasMaximosWeb)
            return $"Por internet se reserva por {Fechas.DiasMaximosWeb} días como máximo. Para más días, llame a la tienda.";
        var tiene = await alquileres.ContarReservasAsync(IdCliente);
        if (tiene >= r.ReservasWebMaximas)
            return $"Ya tiene {tiene} {(tiene == 1 ? "reserva" : "reservas")} sin retirar; por internet se pueden tener hasta {r.ReservasWebMaximas} a la vez. Retire o cancele una para reservar otra.";
        return null;
    }

    // El cliente puede cancelar su reserva mientras no haya retirado el vestido ni pagado nada.
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancelar(int id)
    {
        var a = await alquileres.ObtenerAsync(id);
        if (a is null || a.IdCliente != IdCliente) return NotFound();
        var resumen = await alquileres.ResumenAsync(id);
        if (a.Estado != Estados.Alquiler.Reservado || resumen is { PagadoAlquiler: > 0 } || resumen is { GarantiaEnCaja: > 0 })
        {
            Aviso("Esta reserva ya no se puede cancelar desde aquí. Llame a la tienda, por favor.");
            return RedirectToAction(nameof(Alquiler), new { id });
        }
        var r = await servicio.CancelarAsync(id, soloSinPagos: true);
        if (r.Exito) Exito("Su reserva quedó cancelada."); else Aviso(string.Join(" ", r.Errores));
        return RedirectToAction(nameof(Alquiler), new { id });
    }

    public async Task<IActionResult> Catalogo(ReporteDisponibles r)
    {
        ViewBag.Categorias = new SelectList(await catalogos.ListarAsync(TipoCatalogo.Categoria), "Id", "Nombre", r.IdCategoria);
        ViewBag.Tallas = new SelectList(await catalogos.ListarAsync(TipoCatalogo.Talla), "Id", "Nombre", r.IdTalla);
        ModelState.Clear();

        var hoy = DateOnly.FromDateTime(DateTime.Today);
        (r.Inicio, r.Fin) = (Fechas.Acotar(r.Inicio), Fechas.Acotar(r.Fin));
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

    // Mi perfil: se abre tocando el nombre o la foto de arriba (ya no está en el menú).
    public async Task<IActionResult> Cuenta()
    {
        var cliente = await clientes.ObtenerAsync(IdCliente);
        if (cliente is null) return NotFound();
        var usuario = await usuarios.ObtenerAsync(User.Entero(System.Security.Claims.ClaimTypes.NameIdentifier) ?? 0);
        var lista = await alquileres.ListarAsync(null, null, idCliente: IdCliente);
        return View(new PerfilCliente(cliente, usuario, lista));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Contacto(string? telefono, string? correo, string? direccion)
    {
        static string? Limpio(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
        (telefono, correo, direccion) = (Limpio(telefono), Limpio(correo), Limpio(direccion));
        var errores = new List<string>();
        if (telefono is { Length: > 20 }) errores.Add("El teléfono admite hasta 20 caracteres.");
        if (correo is { Length: > 100 }) errores.Add("El correo admite hasta 100 caracteres.");
        else if (correo is not null && !new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(correo))
            errores.Add("El correo no tiene un formato válido (ej.: nombre@correo.com).");
        if (direccion is { Length: > 200 }) errores.Add("La dirección admite hasta 200 caracteres.");
        if (errores.Count > 0) Aviso(string.Join(" ", errores));
        else
        {
            await clientes.CambiarContactoAsync(IdCliente, telefono, correo, direccion);
            Exito("Sus datos de contacto quedaron guardados.");
        }
        return RedirectToAction(nameof(Cuenta));
    }
}

public sealed record PerfilCliente(Cliente Cliente, Usuario? Usuario, List<Alquiler> Alquileres)
{
    private List<Alquiler> Validos => Alquileres.Where(a => a.Estado != Estados.Alquiler.Cancelado).ToList();
    public int Cantidad => Validos.Count;
    public int Vestidos => Validos.Sum(a => a.CantidadVestidos);
    public decimal Deuda => Validos.Sum(a => a.Deuda);
    public Alquiler? Proximo => Validos.Where(a => a.Estado is Estados.Alquiler.Reservado or Estados.Alquiler.Entregado)
        .OrderBy(a => a.FechaInicio).FirstOrDefault();
}

public sealed record VestidoParaCliente(Vestido Vestido, DateOnly Inicio, DateOnly Fin, bool Libre,
    TiendaVestidos.Services.Reglas Reglas, string? Problema)
{
    public int Dias => DetalleAlquiler.DiasDeAlquiler(Inicio, Fin);
    public decimal Total => Vestido.PrecioAlquiler * Dias;
}
