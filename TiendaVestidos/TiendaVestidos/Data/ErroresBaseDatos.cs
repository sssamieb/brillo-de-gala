using Npgsql;

namespace TiendaVestidos.Data;

// Traduce los errores de PostgreSQL a mensajes comprensibles para el usuario.
public static class ErroresBaseDatos
{
    public const string ClaveForanea = "23503";
    public const string ValorDuplicado = "23505";
    public const string RestriccionCheck = "23514";

    public static bool Es(Exception ex, string codigo) => ex is PostgresException pg && pg.SqlState == codigo;

    // Nombre de la restricción violada (p. ej. cliente_ci_key), para saber qué campo marcar.
    public static string? Restriccion(Exception ex) => (ex as PostgresException)?.ConstraintName;

    public static string Mensaje(Exception ex) => ex switch
    {
        PostgresException { SqlState: "28P01" or "28000" } =>
            "Usuario o contraseña de PostgreSQL incorrectos. Revise la cadena de conexión en los secretos de usuario (ver README).",
        PostgresException { SqlState: "3D000" } =>
            "No existe la base de datos «tienda_vestidos». Restáurela con los scripts de la carpeta bd (ver README).",
        PostgresException { SqlState: "42P01" or "3F000" } =>
            "No se encuentran las tablas en el esquema «tienda». Ejecute los scripts de la carpeta bd (ver README).",
        PostgresException { SqlState: "P0001" } pg => pg.MessageText,
        PostgresException { SqlState: ClaveForanea } =>
            "La operación no se puede realizar porque el registro está relacionado con otras operaciones.",
        PostgresException { SqlState: ValorDuplicado } =>
            "Ya existe un registro con ese valor.",
        PostgresException { SqlState: RestriccionCheck } pg =>
            $"La base de datos rechazó un valor no permitido ({pg.ConstraintName}).",
        PostgresException pg =>
            $"La base de datos rechazó la operación: {pg.MessageText}",
        _ =>
            "No se pudo conectar con PostgreSQL. Verifique que el servidor esté en ejecución y que la cadena de conexión sea correcta."
    };
}
