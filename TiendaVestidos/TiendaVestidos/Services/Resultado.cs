using System.Globalization;

namespace TiendaVestidos.Services;

// Resultado de una operación del negocio: si salió bien, el id creado y un mensaje;
// si no, la lista de errores para mostrar en el formulario.
public sealed class Resultado
{
    public bool Exito => Errores.Count == 0;
    public List<string> Errores { get; } = [];
    public int Id { get; init; }
    public string? Mensaje { get; set; }

    public static Resultado Ok(int id = 0, string? mensaje = null) => new() { Id = id, Mensaje = mensaje };

    public static Resultado Error(params IEnumerable<string> errores)
    {
        var r = new Resultado();
        r.Errores.AddRange(errores);
        return r;
    }
}

// Formatos para los mensajes de los servicios.
internal static class Formato
{
    public static string F(DateOnly fecha) => fecha.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
    public static string Bs(decimal monto) => "Bs " + monto.ToString("N2", CultureInfo.InvariantCulture);
    public static DateOnly Hoy => DateOnly.FromDateTime(DateTime.Today);
}
