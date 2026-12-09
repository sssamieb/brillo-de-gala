using Npgsql;
using TiendaVestidos.Models;

namespace TiendaVestidos.Data;

// Consultas de las tablas cliente y empleado (ClienteRepositorio y EmpleadoRepositorio).
public sealed class ClienteRepositorio(Db db)
{
    private const string Columnas = "id_cliente, ci, nombres, apellidos, telefono, correo, direccion, fecha_registro, activo";

    private static Cliente Mapear(NpgsqlDataReader r) => new()
    {
        IdCliente = r.Valor<int>("id_cliente"),
        Ci = r.Valor<string>("ci"),
        Nombres = r.Valor<string>("nombres"),
        Apellidos = r.Valor<string>("apellidos"),
        Telefono = r.Valor<string?>("telefono"),
        Correo = r.Valor<string?>("correo"),
        Direccion = r.Valor<string?>("direccion"),
        FechaRegistro = r.Valor<DateOnly?>("fecha_registro"),
        Activo = r.Valor<bool>("activo"),
    };

    // Búsqueda por CI, nombres o apellidos (sin distinguir mayúsculas) y filtro por estado.
    public Task<List<Cliente>> ListarAsync(string? buscar, bool? activo) => db.ListarAsync($"""
        SELECT {Columnas} FROM cliente
        WHERE (@q::text IS NULL OR ci ILIKE '%' || @q || '%'
               OR (nombres || ' ' || apellidos) ILIKE '%' || @q || '%'
               OR (apellidos || ' ' || nombres) ILIKE '%' || @q || '%')
          AND (@activo::boolean IS NULL OR activo = @activo)
        ORDER BY apellidos, nombres
        """, Mapear, ("q", buscar.Limpio()), ("activo", activo));

    public Task<List<Cliente>> ListarActivosAsync() => ListarAsync(null, true);

    public Task<Cliente?> ObtenerAsync(int id) =>
        db.ObtenerAsync($"SELECT {Columnas} FROM cliente WHERE id_cliente = @id", Mapear, ("id", id));

    public Task<int> CrearAsync(Cliente c) => db.EscalarAsync<int>("""
        INSERT INTO cliente (ci, nombres, apellidos, telefono, correo, direccion, activo)
        VALUES (@ci, @nombres, @apellidos, @telefono, @correo, @direccion, @activo)
        RETURNING id_cliente
        """, Parametros(c));

    // El cliente corrige desde su perfil cómo contactarlo (nombre y CI solo los cambia la tienda).
    public Task<int> CambiarContactoAsync(int id, string? telefono, string? correo, string? direccion) => db.EjecutarAsync(
        "UPDATE cliente SET telefono = @telefono, correo = @correo, direccion = @direccion WHERE id_cliente = @id",
        ("telefono", telefono), ("correo", correo), ("direccion", direccion), ("id", id));

    public Task<int> ActualizarAsync(Cliente c) => db.EjecutarAsync("""
        UPDATE cliente SET ci = @ci, nombres = @nombres, apellidos = @apellidos, telefono = @telefono,
               correo = @correo, direccion = @direccion, activo = @activo
        WHERE id_cliente = @id
        """, [.. Parametros(c), ("id", c.IdCliente)]);

    public Task<int> ContarAlquileresAsync(int id) =>
        db.EscalarAsync<int>("SELECT COUNT(*)::int FROM alquiler WHERE id_cliente = @id", ("id", id));

    public Task<int> EliminarAsync(int id) =>
        db.EjecutarAsync("DELETE FROM cliente WHERE id_cliente = @id", ("id", id));

    private static (string, object?)[] Parametros(Cliente c) =>
    [
        ("ci", c.Ci.Trim().ToUpperInvariant()), ("nombres", c.Nombres.Trim()), ("apellidos", c.Apellidos.Trim()),
        ("telefono", c.Telefono.Limpio()), ("correo", c.Correo.Limpio()), ("direccion", c.Direccion.Limpio()),
        ("activo", c.Activo),
    ];
}

public sealed class EmpleadoRepositorio(Db db)
{
    private const string Columnas = "id_empleado, ci, nombres, apellidos, cargo, telefono, salario, activo";

    private static Empleado Mapear(NpgsqlDataReader r) => new()
    {
        IdEmpleado = r.Valor<int>("id_empleado"),
        Ci = r.Valor<string>("ci"),
        Nombres = r.Valor<string>("nombres"),
        Apellidos = r.Valor<string>("apellidos"),
        Cargo = r.Valor<string?>("cargo"),
        Telefono = r.Valor<string?>("telefono"),
        Salario = r.Valor<decimal?>("salario"),
        Activo = r.Valor<bool>("activo"),
    };

    public Task<List<Empleado>> ListarAsync(string? buscar, bool? activo) => db.ListarAsync($"""
        SELECT {Columnas} FROM empleado
        WHERE (@q::text IS NULL OR ci ILIKE '%' || @q || '%'
               OR (nombres || ' ' || apellidos) ILIKE '%' || @q || '%'
               OR (apellidos || ' ' || nombres) ILIKE '%' || @q || '%'
               OR cargo ILIKE '%' || @q || '%')
          AND (@activo::boolean IS NULL OR activo = @activo)
        ORDER BY apellidos, nombres
        """, Mapear, ("q", buscar.Limpio()), ("activo", activo));

    public Task<List<Empleado>> ListarActivosAsync() => ListarAsync(null, true);

    public Task<Empleado?> ObtenerAsync(int id) =>
        db.ObtenerAsync($"SELECT {Columnas} FROM empleado WHERE id_empleado = @id", Mapear, ("id", id));

    public Task<int> CrearAsync(Empleado e) => db.EscalarAsync<int>("""
        INSERT INTO empleado (ci, nombres, apellidos, cargo, telefono, salario, activo)
        VALUES (@ci, @nombres, @apellidos, @cargo, @telefono, @salario, @activo)
        RETURNING id_empleado
        """, Parametros(e));

    // Lo único que cada empleado cambia de sus propios datos (desde «Mi perfil»).
    public Task<int> CambiarTelefonoAsync(int id, string? telefono) =>
        db.EjecutarAsync("UPDATE empleado SET telefono = @telefono WHERE id_empleado = @id", ("telefono", telefono), ("id", id));

    public Task<int> ActualizarAsync(Empleado e) => db.EjecutarAsync("""
        UPDATE empleado SET ci = @ci, nombres = @nombres, apellidos = @apellidos, cargo = @cargo,
               telefono = @telefono, salario = @salario, activo = @activo
        WHERE id_empleado = @id
        """, [.. Parametros(e), ("id", e.IdEmpleado)]);

    public Task<int> ContarAlquileresAsync(int id) =>
        db.EscalarAsync<int>("SELECT COUNT(*)::int FROM alquiler WHERE id_empleado = @id", ("id", id));

    public Task<int> EliminarAsync(int id) =>
        db.EjecutarAsync("DELETE FROM empleado WHERE id_empleado = @id", ("id", id));

    private static (string, object?)[] Parametros(Empleado e) =>
    [
        ("ci", e.Ci.Trim().ToUpperInvariant()), ("nombres", e.Nombres.Trim()), ("apellidos", e.Apellidos.Trim()),
        ("cargo", e.Cargo.Limpio()), ("telefono", e.Telefono.Limpio()), ("salario", e.Salario), ("activo", e.Activo),
    ];
}
