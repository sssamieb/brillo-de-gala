using Npgsql;
using TiendaVestidos.Models;

namespace TiendaVestidos.Data;

// Un solo repositorio para categoria, talla y color.
// El nombre de la tabla NO viene del usuario: sale de InfoCatalogo (lista fija), por eso
// se puede poner en el SQL; los valores siguen yendo como parámetros.
public sealed class CatalogoRepositorio(Db db)
{
    private static string Select(InfoCatalogo i) => $"""
        SELECT c.{i.ColumnaId} AS id, c.nombre, {(i.TieneDescripcion ? "c.descripcion" : "NULL::varchar AS descripcion")},
               {(i.Tipo == TipoCatalogo.Color ? "c.muestra" : "NULL::varchar AS muestra")},
               (SELECT COUNT(*)::int FROM vestido v WHERE v.{i.ColumnaId} = c.{i.ColumnaId}) AS vestidos
        FROM {i.Tabla} c
        """;

    private static Catalogo Mapear(NpgsqlDataReader r) => new()
    {
        Id = r.Valor<int>("id"),
        Nombre = r.Valor<string>("nombre"),
        Descripcion = r.Valor<string?>("descripcion"),
        Muestra = r.Valor<string?>("muestra"),
        Vestidos = r.Valor<int>("vestidos"),
    };

    public Task<List<Catalogo>> ListarAsync(TipoCatalogo tipo)
    {
        var i = InfoCatalogo.Todos[tipo];
        // Las tallas se ordenan por id (XXS, XS, S...), el resto alfabéticamente.
        var orden = tipo == TipoCatalogo.Talla ? "c.id_talla" : "c.nombre";
        return db.ListarAsync($"{Select(i)} ORDER BY {orden}", Mapear);
    }

    public Task<Catalogo?> ObtenerAsync(TipoCatalogo tipo, int id)
    {
        var i = InfoCatalogo.Todos[tipo];
        return db.ObtenerAsync($"{Select(i)} WHERE c.{i.ColumnaId} = @id", Mapear, ("id", id));
    }

    public async Task<int> CrearAsync(TipoCatalogo tipo, Catalogo c)
    {
        var i = InfoCatalogo.Todos[tipo];
        if (tipo == TipoCatalogo.Color)
        {
            var id = await db.EscalarAsync<int>("INSERT INTO color (nombre, muestra) VALUES (@nombre, @muestra) RETURNING id_color",
                ("nombre", c.Nombre.Trim()), ("muestra", c.Muestra));
            await CargarColoresAsync();
            return id;
        }
        return await (i.TieneDescripcion
            ? db.EscalarAsync<int>($"INSERT INTO {i.Tabla} (nombre, descripcion) VALUES (@nombre, @descripcion) RETURNING {i.ColumnaId}",
                ("nombre", c.Nombre.Trim()), ("descripcion", c.Descripcion.Limpio()))
            : db.EscalarAsync<int>($"INSERT INTO {i.Tabla} (nombre) VALUES (@nombre) RETURNING {i.ColumnaId}",
                ("nombre", c.Nombre.Trim())));
    }

    public async Task<int> ActualizarAsync(TipoCatalogo tipo, Catalogo c)
    {
        var i = InfoCatalogo.Todos[tipo];
        if (tipo == TipoCatalogo.Color)
        {
            var n = await db.EjecutarAsync("UPDATE color SET nombre = @nombre, muestra = @muestra WHERE id_color = @id",
                ("nombre", c.Nombre.Trim()), ("muestra", c.Muestra), ("id", c.Id));
            await CargarColoresAsync();
            return n;
        }
        return await (i.TieneDescripcion
            ? db.EjecutarAsync($"UPDATE {i.Tabla} SET nombre = @nombre, descripcion = @descripcion WHERE {i.ColumnaId} = @id",
                ("nombre", c.Nombre.Trim()), ("descripcion", c.Descripcion.Limpio()), ("id", c.Id))
            : db.EjecutarAsync($"UPDATE {i.Tabla} SET nombre = @nombre WHERE {i.ColumnaId} = @id",
                ("nombre", c.Nombre.Trim()), ("id", c.Id)));
    }

    // Pasa a memoria los colores de muestra (al arrancar y cada vez que se guarda un color).
    public async Task CargarColoresAsync() =>
        ColoresVestido.Cargar(await db.ListarAsync("SELECT nombre, muestra FROM color",
            r => (r.Valor<string>("nombre"), r.Valor<string?>("muestra"))));

    public Task<int> EliminarAsync(TipoCatalogo tipo, int id)
    {
        var i = InfoCatalogo.Todos[tipo];
        return db.EjecutarAsync($"DELETE FROM {i.Tabla} WHERE {i.ColumnaId} = @id", ("id", id));
    }
}
