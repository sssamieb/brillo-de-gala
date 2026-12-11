using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using TiendaVestidos.Data;
using TiendaVestidos.Models;

namespace TiendaVestidos.Services;

// En cada pedido revisa la cuenta en la base: si la bloquearon, dieron de baja a la persona,
// le cambiaron el rol o la contraseña, la sesión se cierra en ese momento (no al vencer la cookie).
// También cierra las sesiones de un arranque anterior de la aplicación y, mientras haya actividad,
// vuelve a contar los minutos de Sesion.Inactividad.
public sealed class ValidarSesion(UsuarioRepositorio usuarios) : CookieAuthenticationEvents
{
    public override async Task ValidatePrincipal(CookieValidatePrincipalContext ctx)
    {
        var principal = ctx.Principal!;

        // Sesión de antes de reiniciar la aplicación: no vale, se vuelve al login.
        if (principal.FindFirstValue(Sesion.Arranque) != Sesion.ArranqueActual)
        {
            ctx.RejectPrincipal();
            await ctx.HttpContext.SignOutAsync(ctx.Scheme.Name);
            return;
        }

        // Los archivos (imágenes, estilos, scripts) no necesitan la consulta; toda página del sistema sí,
        // aunque su dirección termine en «.css» o algo parecido.
        if (!Sesion.EsPagina(ctx.HttpContext)) return;

        var u = principal.Entero(ClaimTypes.NameIdentifier) is int id ? await usuarios.ObtenerAsync(id) : null;
        if (u is null || !u.Activo || u.Sello != principal.FindFirstValue(Sesion.Sello))
        {
            ctx.RejectPrincipal();
            await ctx.HttpContext.SignOutAsync(ctx.Scheme.Name);
            return;
        }

        if (u.DebeCambiar) ctx.HttpContext.Items[Sesion.DebeCambiar] = true;

        // Hubo actividad (se abrió una página o se hizo una acción): vuelven a contar los 3 minutos.
        ctx.ShouldRenew = true;

        // Si corrigieron el nombre o el cargo, se actualiza lo que muestra la pantalla.
        if (u.Persona != principal.FindFirstValue(Sesion.Persona) || (u.Detalle ?? "") != principal.FindFirstValue(Sesion.Detalle))
            ctx.ReplacePrincipal(Sesion.Crear(u, ctx.Scheme.Name));
    }
}
