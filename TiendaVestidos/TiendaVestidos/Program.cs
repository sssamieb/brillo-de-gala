using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using System.Text.Encodings.Web;
using System.Text.Unicode;
using Microsoft.Extensions.WebEncoders;
using Microsoft.AspNetCore.Localization;
using Npgsql;
using TiendaVestidos.Data;
using TiendaVestidos.Models;
using TiendaVestidos.Services;

var builder = WebApplication.CreateBuilder(args);

// QuestPDF (comprobantes de alquiler en PDF): licencia gratuita Community.
QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;

// Cadena de conexión: servidor, base y usuario están en appsettings.json;
// la contraseña va en los secretos de usuario (no se publica en el código)
var cadena = builder.Configuration.GetConnectionString("TiendaVestidos")
    ?? throw new InvalidOperationException("Falta la cadena de conexión «TiendaVestidos» en appsettings.json.");

// Pool de conexiones a PostgreSQL (una sola instancia para toda la aplicación).
builder.Services.AddSingleton(NpgsqlDataSource.Create(cadena));
builder.Services.AddSingleton<Db>();

// Data: repositorios (consultas SQL parametrizadas)
builder.Services.AddScoped<ClienteRepositorio>();
builder.Services.AddScoped<EmpleadoRepositorio>();
builder.Services.AddScoped<CatalogoRepositorio>();
builder.Services.AddScoped<VestidoRepositorio>();
builder.Services.AddSingleton<TiendaVestidos.Services.FotosVestido>();
builder.Services.AddSingleton<TiendaVestidos.Services.FotosInicio>();
builder.Services.AddSingleton<TiendaVestidos.Services.ReglasTienda>();
builder.Services.AddHostedService<TiendaVestidos.Services.VencerReservas>();
builder.Services.AddScoped<AlquilerRepositorio>();
builder.Services.AddScoped<PagoRepositorio>();
builder.Services.AddScoped<DevolucionRepositorio>();
builder.Services.AddScoped<MantenimientoRepositorio>();
builder.Services.AddScoped<InicioRepositorio>();
builder.Services.AddScoped<UsuarioRepositorio>();

// Services: reglas del negocio
builder.Services.AddScoped<AlquilerService>();
builder.Services.AddScoped<PagoService>();
builder.Services.AddScoped<DevolucionService>();
builder.Services.AddScoped<MantenimientoService>();

// Inicio de sesión con cookie. Cada página pide estar dentro (política por defecto);
// las que no lo necesitan (ingresar, crear cuenta) lo dicen con [AllowAnonymous].
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.LoginPath = "/Cuenta/Login";
        o.LogoutPath = "/Cuenta/Salir";
        o.AccessDeniedPath = "/Cuenta/AccesoDenegado";
        o.Cookie.Name = "BrilloDeGala.Sesion";
        o.Cookie.HttpOnly = true;
        o.Cookie.SameSite = SameSiteMode.Lax;
        o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        // Sesión solo de navegador (al cerrarlo o abrir otro hay que volver a entrar)
        // y que se cierra tras 3 minutos sin hacer nada. ValidarSesion vuelve a contar los 3 minutos en cada página
        // y cierra las sesiones de un arranque anterior de la aplicación.
        o.ExpireTimeSpan = Sesion.Inactividad;
        o.SlidingExpiration = false;
        o.EventsType = typeof(ValidarSesion);
    });
builder.Services.AddScoped<ValidarSesion>();
builder.Services.AddAuthorization(o =>
    o.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

// Frena los intentos repetidos de contraseña: 10 por minuto desde una misma dirección.
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("ingreso", http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "sin-ip",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));
});

builder.Services.AddControllersWithViews(o =>
{
    // Si PostgreSQL no responde o falla la conexión, se muestra una página con un mensaje claro.
    o.Filters.Add<FiltroErroresBaseDatos>();
    // Mensajes de validación del enlace de datos en español.
    var m = o.ModelBindingMessageProvider;
    m.SetValueMustBeANumberAccessor(campo => $"El campo {campo} debe ser un número.");
    m.SetAttemptedValueIsInvalidAccessor((valor, campo) => $"El valor «{valor}» no es válido para {campo}.");
    m.SetValueMustNotBeNullAccessor(campo => $"El campo {campo} es obligatorio.");
    m.SetMissingBindRequiredValueAccessor(campo => $"Falta el valor de {campo}.");
    m.SetValueIsInvalidAccessor(valor => $"El valor «{valor}» no es válido.");
});

// Las vistas escriben tildes y eñes tal cual (sin convertirlas a &#xED;).
builder.Services.Configure<WebEncoderOptions>(o => o.TextEncoderSettings = new TextEncoderSettings(UnicodeRanges.All));

var app = builder.Build();

// Colores de muestra de los vestidos: se leen una vez al arrancar.
using (var alcance = app.Services.CreateScope())
    await alcance.ServiceProvider.GetRequiredService<CatalogoRepositorio>().CargarColoresAsync();

// Cultura es-BO, pero con punto decimal: así coincide con lo que envían los campos numéricos del navegador.
var cultura = (CultureInfo)CultureInfo.GetCultureInfo("es-BO").Clone();
cultura.NumberFormat.NumberDecimalSeparator = ".";
cultura.NumberFormat.NumberGroupSeparator = ",";
cultura.NumberFormat.CurrencyDecimalSeparator = ".";
cultura.NumberFormat.CurrencyGroupSeparator = ",";
CultureInfo.DefaultThreadCurrentCulture = cultura;
CultureInfo.DefaultThreadCurrentUICulture = cultura;
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(cultura),
    SupportedCultures = [cultura],
    SupportedUICultures = [cultura],
});

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
// Fotos que se suben con la app en marcha (vestidos e inicio de sesión): MapStaticAssets solo conoce los archivos
// que existían al compilar, así que estas dos carpetas se sirven aparte y sin pedir sesión (se ven en el login).
foreach (var carpeta in new[] { "vestidos", "inicio" })
{
    var ruta = Path.Combine(app.Environment.WebRootPath, "img", carpeta);
    Directory.CreateDirectory(ruta);
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(ruta),
        RequestPath = "/img/" + carpeta,
    });
}
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
// Contraseña temporal: hasta cambiarla, cualquier página lleva a «Cambiar contraseña».
app.Use(async (http, siguiente) =>
{
    var ruta = http.Request.Path;
    if (http.Items.ContainsKey(Sesion.DebeCambiar) && Sesion.EsPagina(http)
        && !ruta.StartsWithSegments("/Cuenta/Clave") && !ruta.StartsWithSegments("/Cuenta/Salir"))
    {
        http.Response.Redirect("/Cuenta/Clave");
        return;
    }
    await siguiente();
});
app.UseAuthorization();
// Las páginas con sesión no se guardan en caché: tras salir, «Atrás» no muestra datos y lleva al login.
app.Use(async (ctx, next) =>
{
    if (ctx.User.Identity?.IsAuthenticated == true)
        ctx.Response.OnStarting(() =>
        {
            if (!ctx.Response.Headers.ContainsKey("Cache-Control"))
                ctx.Response.Headers.CacheControl = "no-store, no-cache";
            return Task.CompletedTask;
        });
    await next();
});
app.MapStaticAssets().AllowAnonymous();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
