using Npgsql;

namespace TiendaVestidos.Data;

// Acceso a PostgreSQL con Npgsql. Todas las consultas usan parámetros (@nombre),
// nunca se concatena texto del usuario en el SQL.
// La conexión viene de un NpgsqlDataSource (pool de conexiones) registrado en Program.cs.
public sealed class Db(NpgsqlDataSource fuente)
{
    public ValueTask<NpgsqlConnection> AbrirAsync() => fuente.OpenConnectionAsync();

    // ----- Sin transacción: abre y cierra su propia conexión -----

    public async Task<List<T>> ListarAsync<T>(string sql, Func<NpgsqlDataReader, T> mapear, params (string, object?)[] parametros)
    {
        await using var cn = await AbrirAsync();
        return await ListarAsync(cn, null, sql, mapear, parametros);
    }

    public async Task<T?> ObtenerAsync<T>(string sql, Func<NpgsqlDataReader, T> mapear, params (string, object?)[] parametros)
        => (await ListarAsync(sql, mapear, parametros)).FirstOrDefault();

    public async Task<int> EjecutarAsync(string sql, params (string, object?)[] parametros)
    {
        await using var cn = await AbrirAsync();
        return await EjecutarAsync(cn, null, sql, parametros);
    }

    public async Task<T> EscalarAsync<T>(string sql, params (string, object?)[] parametros)
    {
        await using var cn = await AbrirAsync();
        return await EscalarAsync<T>(cn, null, sql, parametros);
    }

    // ----- Con una conexión y transacción ya abiertas (operaciones de varios pasos) -----

    public static async Task<List<T>> ListarAsync<T>(NpgsqlConnection cn, NpgsqlTransaction? tx, string sql,
        Func<NpgsqlDataReader, T> mapear, params (string, object?)[] parametros)
    {
        await using var cmd = Comando(cn, tx, sql, parametros);
        await using var lector = await cmd.ExecuteReaderAsync();
        var lista = new List<T>();
        while (await lector.ReadAsync())
            lista.Add(mapear(lector));
        return lista;
    }

    public static async Task<int> EjecutarAsync(NpgsqlConnection cn, NpgsqlTransaction? tx, string sql, params (string, object?)[] parametros)
    {
        await using var cmd = Comando(cn, tx, sql, parametros);
        return await cmd.ExecuteNonQueryAsync();
    }

    public static async Task<T> EscalarAsync<T>(NpgsqlConnection cn, NpgsqlTransaction? tx, string sql, params (string, object?)[] parametros)
    {
        await using var cmd = Comando(cn, tx, sql, parametros);
        var valor = await cmd.ExecuteScalarAsync();
        return valor is null or DBNull ? default! : (T)valor;
    }

    private static NpgsqlCommand Comando(NpgsqlConnection cn, NpgsqlTransaction? tx, string sql, (string Nombre, object? Valor)[] parametros)
    {
        var cmd = new NpgsqlCommand(sql, cn, tx);
        foreach (var (nombre, valor) in parametros)
            cmd.Parameters.AddWithValue(nombre, valor ?? DBNull.Value);
        return cmd;
    }
}

public static class LectorExtensiones
{
    // Lee una columna por nombre; si es NULL devuelve el valor por defecto (null para tipos anulables).
    public static T Valor<T>(this NpgsqlDataReader lector, string columna)
    {
        var i = lector.GetOrdinal(columna);
        return lector.IsDBNull(i) ? default! : lector.GetFieldValue<T>(i);
    }

    // Convierte "" en null antes de guardar (campos opcionales).
    public static string? Limpio(this string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();
}
