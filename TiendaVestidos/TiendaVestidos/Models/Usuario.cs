using System.ComponentModel.DataAnnotations;
using System.Security.Claims;

namespace TiendaVestidos.Models;

// Roles del sistema (columna usuario.rol).
public static class Roles
{
    public const string Admin = "admin";
    public const string Empleado = "empleado";
    public const string Cliente = "cliente";

    // Personal de la tienda: los dos roles que atienden el mostrador.
    public const string Personal = Admin + "," + Empleado;

    public static string Texto(string rol) => rol switch
    {
        Admin => "Administrador",
        Empleado => "Empleado",
        Cliente => "Cliente",
        _ => rol,
    };
}

// Datos guardados en la cookie de sesión (claims), leídos desde el controlador o la vista.
public static class Sesion
{
    public const string IdEmpleado = "id_empleado";
    public const string IdCliente = "id_cliente";
    public const string Persona = "persona";
    public const string Detalle = "detalle";
    public const string Sello = "sello";              // cambia si cambian la contraseña, el rol o la persona de la cuenta
    public const string DebeCambiar = "debe_cambiar"; // marca en HttpContext.Items: contraseña temporal pendiente

    // ¿El pedido va a una página del sistema (un controlador) y no a un archivo?
    public static bool EsPagina(Microsoft.AspNetCore.Http.HttpContext http) =>
        http.GetEndpoint()?.Metadata.GetMetadata<Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor>() is not null;

    // La sesión se arma siempre igual: al ingresar y cuando se refrescan los datos de la persona.
    public static ClaimsPrincipal Crear(Usuario u, string esquema)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, u.IdUsuario.ToString()),
            new(ClaimTypes.Name, u.NombreUsuario),
            new(ClaimTypes.Role, u.Rol),
            new(Persona, u.Persona),
            new(Detalle, u.Detalle ?? ""),
            new(Sello, u.Sello),
            new(Arranque, ArranqueActual),
        };
        if (u.IdEmpleado is int e) claims.Add(new(IdEmpleado, e.ToString()));
        if (u.IdCliente is int c) claims.Add(new(IdCliente, c.ToString()));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, esquema));
    }

    // Marca del arranque de la aplicación: una sesión de un arranque anterior ya no vale.
    public const string Arranque = "arranque";
    public static readonly string ArranqueActual = Guid.NewGuid().ToString("N");
    // Si el usuario no hace nada durante este tiempo, la sesión se cierra y vuelve al login.
    public static readonly TimeSpan Inactividad = TimeSpan.FromMinutes(3);

    public static int? Entero(this ClaimsPrincipal u, string tipo) =>
        int.TryParse(u.FindFirstValue(tipo), out var n) ? n : null;

    public static string NombrePersona(this ClaimsPrincipal u) => u.FindFirstValue(Persona) ?? u.Identity?.Name ?? "";
    public static string Iniciales(this ClaimsPrincipal u) =>
        string.Concat(u.NombrePersona().Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(p => char.ToUpperInvariant(p[0])));
    public static string PrimerNombre(this ClaimsPrincipal u) => u.NombrePersona().Split(' ')[0];
    public static bool EsAdmin(this ClaimsPrincipal u) => u.IsInRole(Roles.Admin);
    public static bool EsPersonal(this ClaimsPrincipal u) => u.IsInRole(Roles.Admin) || u.IsInRole(Roles.Empleado);
}

// Tabla usuario (con el nombre de la persona a la que pertenece).
public class Usuario
{
    public int IdUsuario { get; set; }
    public string NombreUsuario { get; set; } = "";
    public string Rol { get; set; } = Roles.Cliente;
    public int? IdEmpleado { get; set; }
    public int? IdCliente { get; set; }
    public bool Activo { get; set; } = true;
    public bool DebeCambiar { get; set; }
    public bool Protegido { get; set; }   // superusuario: no se borra ni se bloquea
    public DateTime Creado { get; set; }
    public DateTime? UltimoIngreso { get; set; }

    public string Persona { get; set; } = "";
    public string? Detalle { get; set; }   // cargo del empleado o CI del cliente
    public string Sello { get; set; } = "";  // huella de la contraseña, el rol y la persona (no es la contraseña)
}

public class InicioSesion
{
    [Display(Name = "Usuario")]
    [Required(ErrorMessage = "Escriba su usuario.")]
    public string Usuario { get; set; } = "";

    [Display(Name = "Contraseña")]
    [Required(ErrorMessage = "Escriba su contraseña.")]
    [DataType(DataType.Password)]
    public string Clave { get; set; } = "";

    public string? ReturnUrl { get; set; }
}

// Cuenta que un cliente crea por su cuenta desde la página de inicio.
public class RegistroCliente
{
    [Required(ErrorMessage = "Escriba sus nombres.")]
    [StringLength(80, ErrorMessage = "Los nombres admiten hasta 80 caracteres.")]
    public string Nombres { get; set; } = "";

    [Required(ErrorMessage = "Escriba sus apellidos.")]
    [StringLength(80, ErrorMessage = "Los apellidos admiten hasta 80 caracteres.")]
    public string Apellidos { get; set; } = "";

    [Display(Name = "Carnet de identidad")]
    [Required(ErrorMessage = "Escriba su carnet de identidad.")]
    [StringLength(15, ErrorMessage = "El carnet admite hasta 15 caracteres.")]
    public string Ci { get; set; } = "";

    [Display(Name = "Teléfono")]
    [StringLength(20, ErrorMessage = "El teléfono admite hasta 20 caracteres.")]
    public string? Telefono { get; set; }

    [Display(Name = "Correo electrónico")]
    [EmailAddress(ErrorMessage = "El correo no tiene un formato válido.")]
    [StringLength(100, ErrorMessage = "El correo admite hasta 100 caracteres.")]
    public string? Correo { get; set; }

    [Display(Name = "Nombre de usuario")]
    [Required(ErrorMessage = "Elija un nombre de usuario.")]
    [RegularExpression(@"^[A-Za-z0-9._]{4,30}$", ErrorMessage = "Use de 4 a 30 letras, números, punto o guion bajo, sin espacios.")]
    public string NombreUsuario { get; set; } = "";

    [Display(Name = "Contraseña")]
    [Required(ErrorMessage = "Elija una contraseña.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "La contraseña debe tener al menos 8 caracteres.")]
    [DataType(DataType.Password)]
    public string Clave { get; set; } = "";

    [Display(Name = "Repetir contraseña")]
    [Required(ErrorMessage = "Repita la contraseña.")]
    [Compare(nameof(Clave), ErrorMessage = "Las dos contraseñas no coinciden.")]
    [DataType(DataType.Password)]
    public string ClaveRepetida { get; set; } = "";
}

// Cuenta de personal que crea el administrador.
public class UsuarioNuevo
{
    [Required(ErrorMessage = "Elija el rol.")]
    [RegularExpression("^(admin|empleado)$", ErrorMessage = "El rol debe ser administrador o empleado.")]
    public string Rol { get; set; } = Roles.Empleado;

    [Display(Name = "Empleado")]
    [Range(1, int.MaxValue, ErrorMessage = "Elija el empleado.")]
    public int IdEmpleado { get; set; }

    [Display(Name = "Nombre de usuario")]
    [Required(ErrorMessage = "Escriba el nombre de usuario.")]
    [RegularExpression(@"^[A-Za-z0-9._]{4,30}$", ErrorMessage = "Use de 4 a 30 letras, números, punto o guion bajo, sin espacios.")]
    public string NombreUsuario { get; set; } = "";

    public bool DebeCambiar { get; set; } = true;
}

// Parte del formulario de empleado: si va a entrar al sistema y con qué usuario.
public class AccesoEmpleado
{
    // "" = no entra al sistema; "empleado" o "admin" = se le crea la cuenta al guardar.
    [RegularExpression("^(|admin|empleado)$", ErrorMessage = "Elija si entra al sistema.")]
    public string? Rol { get; set; }

    [Display(Name = "Nombre de usuario")]
    [RegularExpression(@"^[A-Za-z0-9._]{4,30}$", ErrorMessage = "Use de 4 a 30 letras, números, punto o guion bajo, sin espacios.")]
    public string? NombreUsuario { get; set; }

    public bool DebeCambiar { get; set; } = true;

    public bool Entra => !string.IsNullOrEmpty(Rol);
}

public class CambioClave
{
    [Display(Name = "Contraseña actual")]
    [Required(ErrorMessage = "Escriba su contraseña actual.")]
    [DataType(DataType.Password)]
    public string Actual { get; set; } = "";

    [Display(Name = "Contraseña nueva")]
    [Required(ErrorMessage = "Escriba la contraseña nueva.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "La contraseña debe tener al menos 8 caracteres.")]
    [DataType(DataType.Password)]
    public string Nueva { get; set; } = "";

    [Display(Name = "Repetir contraseña nueva")]
    [Required(ErrorMessage = "Repita la contraseña nueva.")]
    [Compare(nameof(Nueva), ErrorMessage = "Las dos contraseñas no coinciden.")]
    [DataType(DataType.Password)]
    public string NuevaRepetida { get; set; } = "";
}

// "¿Olvidó su contraseña?": la persona demuestra quién es con su CI y el teléfono que tiene registrado en la tienda.
public class RecuperarClave
{
    [Display(Name = "Usuario")]
    [Required(ErrorMessage = "Escriba su usuario.")]
    public string Usuario { get; set; } = "";

    [Display(Name = "CI")]
    [Required(ErrorMessage = "Escriba su CI.")]
    public string Ci { get; set; } = "";

    [Display(Name = "Teléfono registrado")]
    [Required(ErrorMessage = "Escriba el teléfono que dio en la tienda.")]
    public string Telefono { get; set; } = "";

    [Display(Name = "Contraseña nueva")]
    [Required(ErrorMessage = "Escriba la contraseña nueva.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "La contraseña debe tener al menos 8 caracteres.")]
    [DataType(DataType.Password)]
    public string Nueva { get; set; } = "";

    [Display(Name = "Repetir contraseña")]
    [Required(ErrorMessage = "Repita la contraseña nueva.")]
    [Compare(nameof(Nueva), ErrorMessage = "Las dos contraseñas no coinciden.")]
    [DataType(DataType.Password)]
    public string NuevaRepetida { get; set; } = "";
}
