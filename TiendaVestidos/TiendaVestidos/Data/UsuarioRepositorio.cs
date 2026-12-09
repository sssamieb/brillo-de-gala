using System.Security.Cryptography;
using Npgsql;
using TiendaVestidos.Models;
using TiendaVestidos.Services;

namespace TiendaVestidos.Data;

public sealed record FilaPersonal(Empleado Empleado, Usuario? Cuenta);

// Usuarios y contraseñas. Las contraseñas nunca se guardan ni se comparan en C#:
// PostgreSQL (extensión pgcrypto) guarda un hash bcrypt y lo verifica con crypt().
public sealed class UsuarioRepositorio(Db db)
{
    private const string Select = """
        SELECT u.id_usuario, u.nombre_usuario, u.rol, u.id_empleado, u.id_cliente, u.activo, u.debe_cambiar, u.protegido,
               u.creado, u.ultimo_ingreso,
               COALESCE(e.nombres || ' ' || e.apellidos, c.nombres || ' ' || c.apellidos) AS persona,
               COALESCE(e.cargo, 'CI ' || c.ci) AS detalle,
               COALESCE(e.activo, c.activo) AS persona_activa,
               md5(u.clave_hash || '|' || u.rol || '|' || COALESCE(u.id_empleado, 0) || '|' || COALESCE(u.id_cliente, 0)) AS sello
        FROM usuario u
        LEFT JOIN empleado e ON e.id_empleado = u.id_empleado
        LEFT JOIN cliente c ON c.id_cliente = u.id_cliente
        """;

    private static Usuario Mapear(NpgsqlDataReader r) => new()
    {
        IdUsuario = r.Valor<int>("id_usuario"),
        NombreUsuario = r.Valor<string>("nombre_usuario"),
        Rol = r.Valor<string>("rol"),
        IdEmpleado = r.Valor<int?>("id_empleado"),
        IdCliente = r.Valor<int?>("id_cliente"),
        // Si la persona está inactiva, la cuenta tampoco puede entrar.
        Activo = r.Valor<bool>("activo") && r.Valor<bool>("persona_activa"),
        DebeCambiar = r.Valor<bool>("debe_cambiar"),
        Protegido = r.Valor<bool>("protegido"),
        Creado = r.Valor<DateTime>("creado"),
        UltimoIngreso = r.Valor<DateTime?>("ultimo_ingreso"),
        Persona = r.Valor<string>("persona"),
        Detalle = r.Valor<string?>("detalle"),
        Sello = r.Valor<string>("sello"),
    };

    // Devuelve el usuario solo si la contraseña coincide con el hash guardado.
    public Task<Usuario?> ValidarAsync(string nombre, string clave) => db.ObtenerAsync($"""
        {Select}
        WHERE lower(u.nombre_usuario) = lower(@nombre) AND u.clave_hash = crypt(@clave, u.clave_hash)
        """, Mapear, ("nombre", nombre.Trim()), ("clave", clave));

    public Task<Usuario?> ObtenerAsync(int id) =>
        db.ObtenerAsync($"{Select} WHERE u.id_usuario = @id", Mapear, ("id", id));

    // Cuenta que tiene un empleado (o null si todavía no entra al sistema).
    public Task<Usuario?> DeEmpleadoAsync(int idEmpleado) =>
        db.ObtenerAsync($"{Select} WHERE u.id_empleado = @id", Mapear, ("id", idEmpleado));

    public async Task<bool> NombreLibreAsync(string nombre) =>
        !await db.EscalarAsync<bool>("SELECT EXISTS (SELECT 1 FROM usuario WHERE lower(nombre_usuario) = lower(@n))", ("n", nombre.Trim()));

    // Sugiere un usuario libre: inicial del nombre + primer apellido (María Quispe -> mquispe),
    // y si ya existe, le agrega un número (mquispe2, mquispe3...).
    public async Task<string> SugerirUsuarioAsync(string? nombres, string? apellidos)
    {
        static string Limpio(string? t) => new string((t ?? "").Normalize(System.Text.NormalizationForm.FormD)
            .Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark)
            .Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
        var nombre = Limpio((nombres ?? "").Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault());
        var apellido = Limpio((apellidos ?? "").Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault());
        var base_ = (nombre.Length > 0 ? nombre[..1] : "") + apellido;
        if (base_.Length < 4) base_ = (nombre + apellido).PadRight(4, '1');
        if (base_.Length > 26) base_ = base_[..26];
        for (var n = 1; ; n++)
        {
            var candidato = n == 1 ? base_ : base_ + n;
            if (await NombreLibreAsync(candidato)) return candidato;
        }
    }

    // Empleado a cuyo nombre quedan las reservas que el cliente hace desde el portal (alquiler.id_empleado es obligatorio):
    // el del superusuario, el «Administrador General».
    public Task<int?> EmpleadoReservasWebAsync() => db.EscalarAsync<int?>(
        "SELECT id_empleado FROM usuario WHERE protegido AND id_empleado IS NOT NULL ORDER BY id_usuario LIMIT 1");

    public Task<int> RegistrarIngresoAsync(int id) =>
        db.EjecutarAsync("UPDATE usuario SET ultimo_ingreso = CURRENT_TIMESTAMP WHERE id_usuario = @id", ("id", id));

    public Task<List<Usuario>> ListarAsync(string? rol) => db.ListarAsync($"""
        {Select}
        WHERE (@rol::text IS NULL OR u.rol = @rol)
        ORDER BY CASE u.rol WHEN 'admin' THEN 1 WHEN 'empleado' THEN 2 ELSE 3 END, persona
        """, Mapear, ("rol", rol.Limpio()));

    // Todo el personal, tenga o no cuenta: activos primero.
    public Task<List<FilaPersonal>> PersonalAsync() => db.ListarAsync("""
        SELECT e.id_empleado, e.nombres, e.apellidos, e.cargo, e.activo AS empleado_activo,
               u.id_usuario, u.nombre_usuario, u.rol, u.activo AS cuenta_activa, u.debe_cambiar, u.protegido, u.ultimo_ingreso
        FROM empleado e
        LEFT JOIN usuario u ON u.id_empleado = e.id_empleado
        ORDER BY e.activo DESC, COALESCE(u.protegido, FALSE) DESC, (u.id_usuario IS NULL), e.nombres, e.apellidos
        """, r => new FilaPersonal(
            new Empleado
            {
                IdEmpleado = r.Valor<int>("id_empleado"), Nombres = r.Valor<string>("nombres"),
                Apellidos = r.Valor<string>("apellidos"), Cargo = r.Valor<string?>("cargo"), Activo = r.Valor<bool>("empleado_activo"),
            },
            r.Valor<int?>("id_usuario") is int idU
                ? new Usuario
                {
                    IdUsuario = idU, NombreUsuario = r.Valor<string>("nombre_usuario"), Rol = r.Valor<string>("rol"),
                    IdEmpleado = r.Valor<int>("id_empleado"),
                    Activo = r.Valor<bool>("cuenta_activa") && r.Valor<bool>("empleado_activo"),
                    DebeCambiar = r.Valor<bool>("debe_cambiar"), Protegido = r.Valor<bool>("protegido"), UltimoIngreso = r.Valor<DateTime?>("ultimo_ingreso"),
                }
                : null));

    public async Task<Dictionary<string, int>> ContarPorRolAsync() =>
        (await db.ListarAsync("SELECT rol, COUNT(*)::int AS n FROM usuario GROUP BY rol",
            r => (Rol: r.Valor<string>("rol"), N: r.Valor<int>("n")))).ToDictionary(x => x.Rol, x => x.N);

    // Empleados activos que todavía no tienen cuenta (para el formulario del administrador).
    public Task<List<Empleado>> EmpleadosSinCuentaAsync() => db.ListarAsync("""
        SELECT e.id_empleado, e.nombres, e.apellidos, e.cargo
        FROM empleado e
        WHERE e.activo AND NOT EXISTS (SELECT 1 FROM usuario u WHERE u.id_empleado = e.id_empleado)
        ORDER BY e.apellidos, e.nombres
        """, r => new Empleado
    {
        IdEmpleado = r.Valor<int>("id_empleado"),
        Nombres = r.Valor<string>("nombres"),
        Apellidos = r.Valor<string>("apellidos"),
        Cargo = r.Valor<string?>("cargo"),
    });

    // ---------- Cuenta creada por el propio cliente ----------
    // Si el carnet ya está registrado en la tienda (cliente atendido antes en el mostrador),
    // la cuenta se liga a ese cliente y así ve su historial. Para evitar que alguien tome la
    // cuenta de otra persona con solo su carnet, los nombres y apellidos deben coincidir.
    public async Task<Resultado> RegistrarClienteAsync(RegistroCliente r)
    {
        var ci = r.Ci.Trim().ToUpperInvariant();
        await using var cn = await db.AbrirAsync();
        await using var tx = await cn.BeginTransactionAsync();
        try
        {
            if (await NombreOcupadoAsync(cn, tx, r.NombreUsuario))
                return Resultado.Error("Ese nombre de usuario ya está en uso. Elija otro.");

            var existente = (await Db.ListarAsync(cn, tx, """
                SELECT c.id_cliente, c.nombres, c.apellidos, c.activo, regexp_replace(COALESCE(c.telefono, ''), '\D', '', 'g') AS tel,
                       EXISTS (SELECT 1 FROM usuario u WHERE u.id_cliente = c.id_cliente) AS tiene_cuenta
                FROM cliente c WHERE upper(c.ci) = @ci FOR UPDATE OF c
                """, x => (Id: x.Valor<int>("id_cliente"), Nombres: x.Valor<string>("nombres"), Apellidos: x.Valor<string>("apellidos"),
                           Activo: x.Valor<bool>("activo"), TieneCuenta: x.Valor<bool>("tiene_cuenta"),
                           Tel: x.Valor<string>("tel")), ("ci", ci))).FirstOrDefault();

            int idCliente;
            if (existente.Id != 0)
            {
                if (existente.TieneCuenta)
                    return Resultado.Error("Ya existe una cuenta para ese carnet. Inicie sesión o comuníquese con la tienda.");
                if (!existente.Activo)
                    return Resultado.Error("Ese carnet está registrado como cliente inactivo. Comuníquese con la tienda.");
                if (!Igual(existente.Nombres, r.Nombres) || !Igual(existente.Apellidos, r.Apellidos))
                    return Resultado.Error("Ese carnet ya está registrado en la tienda con otro nombre. Revise sus datos o comuníquese con la tienda.");
                // Para unir la cuenta a un cliente que ya existe, tiene que escribir el teléfono que la tienda tiene registrado.
                var tel = new string((r.Telefono ?? "").Where(char.IsDigit).ToArray());
                if (existente.Tel.Length == 0 || tel != existente.Tel)
                    return Resultado.Error("Ya es cliente de la tienda: para crear su cuenta escriba el teléfono que dejó en la tienda. Si cambió de número, pídalo en el mostrador.");

                idCliente = existente.Id;
                // Completa el teléfono y el correo solo si la tienda no los tenía.
                await Db.EjecutarAsync(cn, tx, """
                    UPDATE cliente SET telefono = COALESCE(telefono, @telefono), correo = COALESCE(correo, @correo)
                    WHERE id_cliente = @id
                    """, ("telefono", r.Telefono.Limpio()), ("correo", r.Correo.Limpio()), ("id", idCliente));
            }
            else
            {
                idCliente = await Db.EscalarAsync<int>(cn, tx, """
                    INSERT INTO cliente (ci, nombres, apellidos, telefono, correo, activo)
                    VALUES (@ci, @nombres, @apellidos, @telefono, @correo, TRUE)
                    RETURNING id_cliente
                    """, ("ci", ci), ("nombres", r.Nombres.Trim()), ("apellidos", r.Apellidos.Trim()),
                    ("telefono", r.Telefono.Limpio()), ("correo", r.Correo.Limpio()));
            }

            var idUsuario = await Db.EscalarAsync<int>(cn, tx, """
                INSERT INTO usuario (nombre_usuario, clave_hash, rol, id_cliente)
                VALUES (@nombre, crypt(@clave, gen_salt('bf', 10)), 'cliente', @cliente)
                RETURNING id_usuario
                """, ("nombre", r.NombreUsuario.Trim()), ("clave", r.Clave), ("cliente", idCliente));

            await tx.CommitAsync();
            return Resultado.Ok(idUsuario, existente.Id != 0
                ? "Cuenta creada. La ligamos a sus alquileres anteriores en la tienda."
                : "Cuenta creada. Ya puede ver el catálogo y sus alquileres.");
        }
        catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            // Otra persona tomó el mismo usuario o carnet en ese mismo momento.
            return Resultado.Error("Ese nombre de usuario o carnet acaba de registrarse. Revise sus datos e intente de nuevo.");
        }
    }

    // ---------- Cuentas de personal (las crea el administrador) ----------
    public async Task<(Resultado Resultado, string? Clave)> CrearPersonalAsync(UsuarioNuevo u)
    {
        var clave = ClaveTemporal();
        await using var cn = await db.AbrirAsync();
        await using var tx = await cn.BeginTransactionAsync();
        try
        {
            if (await NombreOcupadoAsync(cn, tx, u.NombreUsuario))
                return (Resultado.Error("Ese nombre de usuario ya está en uso."), null);

            var libre = await Db.EscalarAsync<bool>(cn, tx, """
                SELECT EXISTS (SELECT 1 FROM empleado e WHERE e.id_empleado = @id AND e.activo
                               AND NOT EXISTS (SELECT 1 FROM usuario x WHERE x.id_empleado = e.id_empleado))
                """, ("id", u.IdEmpleado));
            if (!libre)
                return (Resultado.Error("Ese empleado no existe, está inactivo o ya tiene una cuenta."), null);

            var id = await Db.EscalarAsync<int>(cn, tx, """
                INSERT INTO usuario (nombre_usuario, clave_hash, rol, id_empleado, debe_cambiar)
                VALUES (@nombre, crypt(@clave, gen_salt('bf', 10)), @rol, @empleado, @cambiar)
                RETURNING id_usuario
                """, ("nombre", u.NombreUsuario.Trim()), ("clave", clave), ("rol", u.Rol), ("empleado", u.IdEmpleado),
                ("cambiar", u.DebeCambiar));
            await tx.CommitAsync();
            return (Resultado.Ok(id, $"Usuario {u.NombreUsuario.Trim()} creado."), clave);
        }
        catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            return (Resultado.Error("Ese nombre de usuario o empleado ya tiene una cuenta."), null);
        }
    }

    public async Task<string?> RestablecerAsync(int id)
    {
        var clave = ClaveTemporal();
        var n = await db.EjecutarAsync("""
            UPDATE usuario SET clave_hash = crypt(@clave, gen_salt('bf', 10)), debe_cambiar = TRUE
            WHERE id_usuario = @id
            """, ("clave", clave), ("id", id));
        return n == 1 ? clave : null;
    }

    public Task<int> CambiarActivoAsync(int id, bool activo) =>
        db.EjecutarAsync("UPDATE usuario SET activo = @activo WHERE id_usuario = @id", ("activo", activo), ("id", id));

    // Cambia la contraseña solo si la actual es correcta (devuelve false si no lo es).
    public async Task<bool> CambiarClaveAsync(int id, string actual, string nueva) =>
        await db.EjecutarAsync("""
            UPDATE usuario SET clave_hash = crypt(@nueva, gen_salt('bf', 10)), debe_cambiar = FALSE
            WHERE id_usuario = @id AND clave_hash = crypt(@actual, clave_hash)
            """, ("nueva", nueva), ("id", id), ("actual", actual)) == 1;

    // Cambia la contraseña si el usuario, el CI y el teléfono corresponden a la misma persona y la cuenta está activa.
    // El teléfono se compara solo por sus dígitos (da igual si escribe espacios o guiones).
    public async Task<bool> RecuperarAsync(string usuario, string ci, string telefono, string nueva)
    {
        var digitos = new string(telefono.Where(char.IsDigit).ToArray());
        if (digitos.Length < 6) return false;
        return await db.EjecutarAsync("""
            UPDATE usuario u SET clave_hash = crypt(@nueva, gen_salt('bf', 10)), debe_cambiar = FALSE
            WHERE lower(u.nombre_usuario) = lower(@usuario) AND u.activo
              AND u.rol = 'cliente' AND NOT u.protegido   -- el personal pide «Restablecer» al administrador
              AND EXISTS (SELECT 1 FROM cliente c WHERE c.id_cliente = u.id_cliente AND c.activo
                          AND upper(trim(c.ci)) = upper(@ci) AND regexp_replace(COALESCE(c.telefono, ''), '\D', '', 'g') = @tel)
            """, ("nueva", nueva), ("usuario", usuario.Trim()), ("ci", ci.Trim()), ("tel", digitos)) == 1;
    }

    private static Task<bool> NombreOcupadoAsync(NpgsqlConnection cn, NpgsqlTransaction tx, string nombre) =>
        Db.EscalarAsync<bool>(cn, tx, "SELECT EXISTS (SELECT 1 FROM usuario WHERE lower(nombre_usuario) = lower(@n))",
            ("n", nombre.Trim()));

    private static bool Igual(string a, string b) =>
        string.Equals(Normalizar(a), Normalizar(b), StringComparison.OrdinalIgnoreCase);

    private static string Normalizar(string s) => string.Join(' ', s.Split(' ', StringSplitOptions.RemoveEmptyEntries));

    // Contraseña temporal legible (sin 0/O ni 1/l para no confundirlas al dictarla).
    private static string ClaveTemporal()
    {
        const string letras = "abcdefghjkmnpqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        return string.Concat(Enumerable.Range(0, 10).Select(_ => letras[RandomNumberGenerator.GetInt32(letras.Length)]));
    }
}
