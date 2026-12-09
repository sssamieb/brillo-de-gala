namespace TiendaVestidos.Models;

// Modelo de la página de error genérica (Views/Shared/Error.cshtml).
public class ErrorViewModel
{
    public string? RequestId { get; set; }

    public bool ShowRequestId => !string.IsNullOrEmpty(RequestId);
}
