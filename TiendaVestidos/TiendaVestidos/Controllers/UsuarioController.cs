using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TiendaVestidos.Data;
using TiendaVestidos.Models;

namespace TiendaVestidos.Controllers;

// Usuarios: una sola página para el administrador con dos pestañas.
//  - Personal (primero): todos los empleados; los que entran al sistema muestran su cuenta.
//  - Clientes: las cuentas que los clientes crearon desde la página de inicio.
// El superusuario (cuenta protegida) no se bloquea y solo él cambia su contraseña.
// Desde aquí se da una contraseña nueva o se bloquea una cuenta. Al personal se lo registra
// (y se le da acceso) con el formulario del empleado (EmpleadoController).
[Authorize(Roles = Roles.Admin)]
public class UsuarioController(UsuarioRepositorio usuarios) : BaseController
{
    public const string VerPersonal = "personal";
    public const string VerClientes = "clientes";

    public async Task<IActionResult> Index(string? ver, string? q)
    {
        var personal = ver != VerClientes;
        ViewBag.Ver = personal ? VerPersonal : VerClientes;
        ViewBag.Q = q;

        var clientes = await usuarios.ListarAsync(Roles.Cliente);
        var equipo = await usuarios.PersonalAsync();
        ViewBag.TotalClientes = clientes.Count;
        ViewBag.TotalPersonal = equipo.Count;

        bool Coincide(params string?[] textos) => string.IsNullOrWhiteSpace(q) ||
            textos.Any(t => t is not null && t.Contains(q.Trim(), StringComparison.CurrentCultureIgnoreCase));
        ViewBag.Clientes = clientes.Where(u => Coincide(u.Persona, u.NombreUsuario, u.Detalle)).ToList();
        ViewBag.Personal = equipo.Where(f => Coincide(f.Empleado.NombreCompleto, f.Empleado.Cargo, f.Cuenta?.NombreUsuario)).ToList();
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Restablecer(int id, string? ver)
    {
        var u = await usuarios.ObtenerAsync(id);
        if (u is null) return NotFound();
        if (u.Protegido && User.Entero(ClaimTypes.NameIdentifier) != id)
        {
            Aviso("La contraseña del superusuario solo la cambia él mismo, desde Ajustes › Cambiar mi contraseña.");
            return RedirectToAction(nameof(Index), new { ver });
        }
        var clave = await usuarios.RestablecerAsync(id);
        TempData["ClaveTemporal"] = $"{u.NombreUsuario}|{clave}";
        Exito($"{u.Persona} tiene una contraseña nueva.");
        return RedirectToAction(nameof(Index), new { ver });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Activo(int id, bool activo, string? ver)
    {
        if (!activo && User.Entero(ClaimTypes.NameIdentifier) == id)
        {
            Aviso("No puede bloquear su propia cuenta.");
            return RedirectToAction(nameof(Index), new { ver });
        }
        var u = await usuarios.ObtenerAsync(id);
        if (u is null) return NotFound();
        if (u.Protegido && !activo)
        {
            Aviso("El superusuario no se puede bloquear.");
            return RedirectToAction(nameof(Index), new { ver });
        }
        await usuarios.CambiarActivoAsync(id, activo);
        Exito(activo ? $"{u.Persona} ya puede entrar de nuevo." : $"{u.Persona} ya no puede entrar al sistema.");
        return RedirectToAction(nameof(Index), new { ver });
    }
}
