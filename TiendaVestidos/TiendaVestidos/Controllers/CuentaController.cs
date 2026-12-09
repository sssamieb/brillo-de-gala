using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using TiendaVestidos.Data;
using TiendaVestidos.Models;

namespace TiendaVestidos.Controllers;

// Inicio de sesión, cuenta nueva de cliente, cambio de contraseña y salida.
public class CuentaController(UsuarioRepositorio usuarios) : BaseController
{
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl)
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Home");
        return View(new InicioSesion { ReturnUrl = returnUrl });
    }

    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("ingreso")]
    public async Task<IActionResult> Login(InicioSesion vm)
    {
        if (!ModelState.IsValid) return View(vm);

        var u = await usuarios.ValidarAsync(vm.Usuario, vm.Clave);
        if (u is null)
        {
            // Mismo mensaje si el usuario no existe o si la contraseña está mal (no revela cuál).
            ModelState.AddModelError(string.Empty, "El usuario o la contraseña no coinciden.");
            vm.Clave = "";
            return View(vm);
        }
        if (!u.Activo)
        {
            ModelState.AddModelError(string.Empty, "Esta cuenta está bloqueada. Comuníquese con la tienda.");
            vm.Clave = "";
            return View(vm);
        }

        await IniciarAsync(u, vm.Recordar);
        await usuarios.RegistrarIngresoAsync(u.IdUsuario);

        if (u.DebeCambiar)
        {
            Aviso("Su contraseña es temporal. Elija una nueva para continuar.");
            return RedirectToAction(nameof(Clave));
        }
        return Url.IsLocalUrl(vm.ReturnUrl) ? Redirect(vm.ReturnUrl!) : RedirectToAction("Index", "Home");
    }

    // Sugerencia de nombre de usuario libre para el personal (formulario del empleado).
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> SugerirUsuario(string? nombres, string? apellidos) =>
        Json(new { usuario = string.IsNullOrWhiteSpace(nombres) || string.IsNullOrWhiteSpace(apellidos) ? "" : await usuarios.SugerirUsuarioAsync(nombres, apellidos) });

    [AllowAnonymous]
    public IActionResult Registro()
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Home");
        return View(new RegistroCliente());
    }

    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("ingreso")]
    public async Task<IActionResult> Registro(RegistroCliente vm)
    {
        if (!ModelState.IsValid) return View(vm);

        var resultado = await usuarios.RegistrarClienteAsync(vm);
        if (!resultado.Exito)
        {
            AgregarErrores(resultado);
            return View(vm);
        }

        var u = await usuarios.ObtenerAsync(resultado.Id);
        await IniciarAsync(u!, recordar: false);
        await usuarios.RegistrarIngresoAsync(u!.IdUsuario);
        Exito(resultado.Mensaje);
        return RedirectToAction("Index", "Portal");
    }

    [AllowAnonymous]
    public IActionResult Recuperar() => View(new RecuperarClave());

    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("ingreso")]
    public async Task<IActionResult> Recuperar(RecuperarClave vm)
    {
        if (!ModelState.IsValid) return View(vm);
        if (!await usuarios.RecuperarAsync(vm.Usuario, vm.Ci, vm.Telefono, vm.Nueva))
        {
            // No dice qué dato falló, para no ayudar a adivinar cuentas.
            ModelState.AddModelError(string.Empty, "Esos datos no coinciden con ninguna cuenta activa. Revíselos o pida en la tienda que restablezcan su contraseña.");
            vm.Nueva = vm.NuevaRepetida = "";
            return View(vm);
        }
        Exito("Contraseña cambiada. Ya puede entrar con la nueva.");
        return RedirectToAction(nameof(Login));
    }

    [Authorize]
    public IActionResult Clave() => View(new CambioClave());

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Clave(CambioClave vm)
    {
        if (!ModelState.IsValid) return View(vm);
        var id = User.Entero(ClaimTypes.NameIdentifier)!.Value;
        if (!await usuarios.CambiarClaveAsync(id, vm.Actual, vm.Nueva))
        {
            ModelState.AddModelError(nameof(vm.Actual), "La contraseña actual no es correcta.");
            return View(vm);
        }
        Exito("Contraseña cambiada.");
        return User.EsPersonal() ? RedirectToAction("Index", "Perfil") : RedirectToAction("Cuenta", "Portal");
    }

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Salir()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Login));
    }

    [AllowAnonymous]
    public IActionResult AccesoDenegado() => View();

    private async Task IniciarAsync(Usuario u, bool recordar)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, u.IdUsuario.ToString()),
            new(ClaimTypes.Name, u.NombreUsuario),
            new(ClaimTypes.Role, u.Rol),
            new(Sesion.Persona, u.Persona),
            new(Sesion.Detalle, u.Detalle ?? ""),
        };
        if (u.IdEmpleado is int e) claims.Add(new(Sesion.IdEmpleado, e.ToString()));
        if (u.IdCliente is int c) claims.Add(new(Sesion.IdCliente, c.ToString()));

        var identidad = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identidad),
            new AuthenticationProperties { IsPersistent = recordar });
    }
}
