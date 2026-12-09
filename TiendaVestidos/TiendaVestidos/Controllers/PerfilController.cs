using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TiendaVestidos.Data;
using TiendaVestidos.Models;

namespace TiendaVestidos.Controllers;

// «Mi perfil»: cada persona del personal ve sus datos, cambia su teléfono y su contraseña,
// y ve los alquileres que registró. Los demás datos (nombre, CI, cargo) los corrige el administrador.
[Authorize(Roles = Roles.Personal)]
public class PerfilController(EmpleadoRepositorio empleados, UsuarioRepositorio usuarios, AlquilerRepositorio alquileres) : BaseController
{
    public async Task<IActionResult> Index()
    {
        var usuario = await usuarios.ObtenerAsync(User.Entero(ClaimTypes.NameIdentifier)!.Value);
        if (usuario is null) return RedirectToAction("Salir", "Cuenta");
        var empleado = usuario.IdEmpleado is int id ? await empleados.ObtenerAsync(id) : null;
        var registrados = empleado is null ? [] : await alquileres.ListarAsync(null, null, idEmpleado: empleado.IdEmpleado);
        return View(new PerfilPersonal(usuario, empleado, registrados));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Telefono(string? telefono)
    {
        telefono = string.IsNullOrWhiteSpace(telefono) ? null : telefono.Trim();
        if (telefono is { Length: > 20 })
        {
            Aviso("El teléfono admite hasta 20 caracteres.");
            return RedirectToAction(nameof(Index));
        }
        if (User.Entero(Sesion.IdEmpleado) is not int id) return RedirectToAction(nameof(Index));
        await empleados.CambiarTelefonoAsync(id, telefono);
        Exito(telefono is null ? "Se quitó su teléfono." : "Teléfono guardado.");
        return RedirectToAction(nameof(Index));
    }
}

public sealed record PerfilPersonal(Usuario Usuario, Empleado? Empleado, List<Alquiler> Alquileres)
{
    public int EsteMes => Alquileres.Count(a => a.FechaRegistro.Year == DateTime.Today.Year && a.FechaRegistro.Month == DateTime.Today.Month);
}
