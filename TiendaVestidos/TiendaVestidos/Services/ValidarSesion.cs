using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using TiendaVestidos.Data;
using TiendaVestidos.Models;

namespace TiendaVestidos.Services;

// En cada pedido revisa la cuenta en la base: si la bloquearon, dieron de baja a la persona,
// le cambiaron el rol o la contraseña, la sesión se cierra en ese momento (no al vencer la cookie).
public sealed class ValidarSesion(UsuarioRepositorio usuarios) : CookieAuthenticationEvents
{
    public override async Task ValidatePrincipal(CookieValidatePrincipalContext ctx)
    {
        // Los archivos (imágenes, estilos, scripts) no necesitan la consulta; toda página del sistema sí,
        // aunque su dirección termine en «.css» o algo parecido.
        if (!Sesion.EsPagina(ctx.HttpContext)) return;

        var principal = ctx.Principal!;
        var u = principal.Entero(ClaimTypes.NameIdentifier) is int id ? await usuarios.ObtenerAsync(id) : null;
        if (u is null || !u.Activo || u.Sello != principal.FindFirstValue(Sesion.Sello))
        {
            ctx.RejectPrincipal();
            await ctx.HttpContext.SignOutAsync(ctx.Scheme.Name);
            return;
        }

        if (u.DebeCambiar) ctx.HttpContext.Items[Sesion.DebeCambiar] = true;

        // Si corrigieron el nombre o el cargo, se actualiza lo que muestra la pantalla.
        if (u.Persona != principal.FindFirstValue(Sesion.Persona) || (u.Detalle ?? "") != principal.FindFirstValue(Sesion.Detalle))
        {
            ctx.ReplacePrincipal(Sesion.Crear(u, ctx.Scheme.Name));
            ctx.ShouldRenew = true;
        }
    }
}
