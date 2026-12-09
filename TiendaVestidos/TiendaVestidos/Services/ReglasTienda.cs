using System.ComponentModel.DataAnnotations;
using System.Text.Json;

namespace TiendaVestidos.Services;

// Números de las reglas de la tienda que el administrador puede cambiar en Ajustes › Reglas de la tienda.
// Se guardan en App_Data/reglas.json (no en la base, así las tablas no cambian). Si el archivo no existe, valen los de abajo.
public sealed class Reglas
{
    [Display(Name = "Multa por cada día de atraso (Bs)")]
    [Range(0, 10000, ErrorMessage = "Escriba un monto entre 0 y 10 000.")]
    public decimal MultaPorDia { get; set; } = 50;

    [Display(Name = "Descuento máximo que puede dar un empleado (%)")]
    [Range(0, 100, ErrorMessage = "Escriba un porcentaje entre 0 y 100.")]
    public int DescuentoMaximoEmpleado { get; set; } = 10;

    [Display(Name = "Reservas por internet al mismo tiempo, por cliente")]
    [Range(1, 20, ErrorMessage = "Escriba un número entre 1 y 20.")]
    public int ReservasWebMaximas { get; set; } = 2;

    [Display(Name = "Con cuántos meses de anticipación se puede reservar por internet")]
    [Range(1, 24, ErrorMessage = "Escriba un número entre 1 y 24.")]
    public int MesesAnticipacionWeb { get; set; } = 3;

    [Display(Name = "Horas para pagar el anticipo de una reserva por internet")]
    [Range(1, 720, ErrorMessage = "Escriba un número entre 1 y 720.")]
    public int HorasParaPagarAnticipo { get; set; } = 48;
}

public sealed class ReglasTienda
{
    private readonly string ruta;
    private readonly Lock candado = new();
    private Reglas actuales;

    public ReglasTienda(IWebHostEnvironment env)
    {
        ruta = Path.Combine(env.ContentRootPath, "App_Data", "reglas.json");
        actuales = Leer();
    }

    public Reglas Actuales { get { lock (candado) return Copia(actuales); } }

    public void Guardar(Reglas nuevas)
    {
        lock (candado)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ruta)!);
            File.WriteAllText(ruta, JsonSerializer.Serialize(nuevas, new JsonSerializerOptions { WriteIndented = true }));
            actuales = Copia(nuevas);
        }
    }

    private Reglas Leer()
    {
        try { return File.Exists(ruta) ? JsonSerializer.Deserialize<Reglas>(File.ReadAllText(ruta)) ?? new() : new(); }
        catch (JsonException) { return new(); }
    }

    private static Reglas Copia(Reglas r) => JsonSerializer.Deserialize<Reglas>(JsonSerializer.Serialize(r))!;
}
