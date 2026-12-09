namespace TiendaVestidos.Services;

// Las 4 fotos de la franja de arriba del inicio de sesión. Las originales están en wwwroot/img/franja1..4.jpg;
// las que sube el administrador se guardan aparte, en wwwroot/img/inicio/franja1..4.(jpg|png|webp),
// así siempre se puede volver a la original.
public sealed class FotosInicio(IWebHostEnvironment env)
{
    public const int Cantidad = 4;
    private static readonly string[] Extensiones = [".jpg", ".png", ".webp"];

    private string Carpeta => Path.Combine(env.WebRootPath, "img", "inicio");

    public static bool Valida(int n) => n is >= 1 and <= Cantidad;

    private string? Propia(int n) =>
        Extensiones.Select(e => Path.Combine(Carpeta, $"franja{n}{e}")).FirstOrDefault(File.Exists);

    public bool EsPropia(int n) => Propia(n) is not null;

    // La foto que se muestra: la que subió la tienda o, si no hay, la original.
    public string Url(int n)
    {
        var archivo = Propia(n) ?? Path.Combine(env.WebRootPath, "img", $"franja{n}.jpg");
        var version = File.Exists(archivo) ? File.GetLastWriteTimeUtc(archivo).Ticks.ToString("x") : "0";
        var relativa = Path.GetRelativePath(env.WebRootPath, archivo).Replace('\\', '/');
        return $"/{relativa}?v={version}";
    }

    public async Task<string?> GuardarAsync(int n, IFormFile foto)
    {
        var (extension, error) = await FotosVestido.RevisarAsync(foto);
        if (error is not null) return error;
        Directory.CreateDirectory(Carpeta);
        VolverAOriginal(n);
        await using var salida = File.Create(Path.Combine(Carpeta, $"franja{n}{extension}"));
        await foto.CopyToAsync(salida);
        return null;
    }

    public void VolverAOriginal(int n)
    {
        foreach (var e in Extensiones)
        {
            var archivo = Path.Combine(Carpeta, $"franja{n}{e}");
            if (File.Exists(archivo)) File.Delete(archivo);
        }
    }
}
