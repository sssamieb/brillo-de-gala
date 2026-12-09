namespace TiendaVestidos.Models;

// Límites de fechas: evitan alquileres eternos y errores con fechas absurdas escritas en la dirección.
public static class Fechas
{
    public const int DiasMaximos = 60;      // un vestido, como mucho, por este tiempo (en el mostrador)
    public const int DiasMaximosWeb = 15;   // reservas que hace el cliente por internet

    private static readonly DateOnly Minima = new(2000, 1, 1);
    private static readonly DateOnly Maxima = new(2100, 12, 31);

    // Una fecha fuera de lo razonable se trata como si no se hubiera escrito.
    public static DateOnly? Acotar(DateOnly? f) => f is DateOnly d && d >= Minima && d <= Maxima ? d : null;
}
