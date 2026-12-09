namespace TiendaVestidos.Services;

// Fotos de los vestidos: un archivo por vestido en wwwroot/img/vestidos, con el id del vestido como nombre
// (12.jpg). No se agrega ninguna columna a la base: la tabla vestido queda como en el script original.
public sealed class FotosVestido(IWebHostEnvironment env)
{
    public const long TamanoMaximo = 6 * 1024 * 1024;   // 6 MB (el navegador ya la achica antes de subirla)
    private static readonly string[] Extensiones = [".jpg", ".png", ".webp"];

    private string Carpeta => Path.Combine(env.WebRootPath, "img", "vestidos");

    private string? Archivo(int id) =>
        Extensiones.Select(e => Path.Combine(Carpeta, id + e)).FirstOrDefault(File.Exists);

    public bool Tiene(int id) => Archivo(id) is not null;

    // Dirección pública de la foto, o null si el vestido no tiene. El ?v= cambia cuando se reemplaza la foto,
    // así el navegador no muestra la vieja guardada.
    public string? Url(int id)
    {
        var archivo = Archivo(id);
        if (archivo is null) return null;
        var version = File.GetLastWriteTimeUtc(archivo).Ticks.ToString("x");
        return $"/img/vestidos/{Path.GetFileName(archivo)}?v={version}";
    }

    // Guarda la foto; devuelve un mensaje de error para la persona o null si salió bien.
    public async Task<string?> GuardarAsync(int id, IFormFile foto)
    {
        var (extension, error) = await RevisarAsync(foto);
        if (error is not null) return error;

        Directory.CreateDirectory(Carpeta);
        Quitar(id);
        var destino = Path.Combine(Carpeta, id + extension);
        await using var salida = File.Create(destino);
        await foto.CopyToAsync(salida);
        return null;
    }

    // Revisa tamaño y contenido de una foto subida. La usan también las fotos del inicio de sesión.
    public static async Task<(string? Extension, string? Error)> RevisarAsync(IFormFile foto)
    {
        if (foto.Length == 0) return (null, "La foto está vacía. Elija otra.");
        if (foto.Length > TamanoMaximo) return (null, "La foto es muy pesada (más de 6 MB). Elija otra o sáquela con menos calidad.");
        var cabecera = new byte[12];
        await using (var leer = foto.OpenReadStream())
            _ = await leer.ReadAtLeastAsync(cabecera, cabecera.Length, throwOnEndOfStream: false);
        var extension = TipoReal(cabecera);
        return extension is null ? (null, "Ese archivo no es una foto. Use una foto JPG, PNG o WEBP.") : (extension, null);
    }

    public void Quitar(int id)
    {
        foreach (var e in Extensiones)
        {
            var archivo = Path.Combine(Carpeta, id + e);
            if (File.Exists(archivo)) File.Delete(archivo);
        }
    }

    // Se mira el contenido del archivo, no su nombre: así no se puede subir otra cosa con nombre de foto.
    private static string? TipoReal(byte[] b)
    {
        if (b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF) return ".jpg";
        if (b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47) return ".png";
        if (b[0] == 0x52 && b[1] == 0x49 && b[2] == 0x46 && b[3] == 0x46 && b[8] == 0x57 && b[9] == 0x45 && b[10] == 0x42 && b[11] == 0x50) return ".webp";
        return null;
    }
}
