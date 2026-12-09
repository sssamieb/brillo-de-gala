using System.Net.Sockets;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Npgsql;

namespace TiendaVestidos.Data;

// Atrapa los errores de PostgreSQL que no manejó el controlador (servidor apagado, contraseña
// incorrecta, base inexistente...) y muestra la vista ErrorBaseDatos con un mensaje claro.
public sealed class FiltroErroresBaseDatos(IModelMetadataProvider metadatos, ILogger<FiltroErroresBaseDatos> log) : IExceptionFilter
{
    public void OnException(ExceptionContext contexto)
    {
        var ex = contexto.Exception;
        if (ex is not (NpgsqlException or SocketException or TimeoutException)) return;

        log.LogError(ex, "Error de base de datos");
        var mensaje = ex is NpgsqlException n && n is not PostgresException && n.Message.Contains("password", StringComparison.OrdinalIgnoreCase)
            ? "Falta la contraseña de PostgreSQL. Configúrela en los secretos de usuario del proyecto (ver README)."
            : ErroresBaseDatos.Mensaje(ex);

        contexto.Result = new ViewResult
        {
            ViewName = "ErrorBaseDatos",
            ViewData = new ViewDataDictionary<string>(metadatos, contexto.ModelState) { Model = mensaje },
            StatusCode = 503,
        };
        contexto.ExceptionHandled = true;
    }
}
