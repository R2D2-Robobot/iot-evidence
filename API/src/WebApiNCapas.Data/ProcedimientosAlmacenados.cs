using System.Data;
using MySqlConnector;
using WebApiNCapas.Data.Errors;

namespace WebApiNCapas.Data;

/// <summary>
/// Ejecuta procedimientos almacenados con ADO.NET. Concentra en un solo lugar lo que
/// todos los repositorios repetían: abrir la conexión, crear el comando, leer el
/// resultado y traducir MySqlException a ErrorDatosException.
/// </summary>
public static class ProcedimientosAlmacenados
{
    /// <summary>Devuelve todas las filas, convertidas con el mapper.</summary>
    public static Task<List<T>> ListarAsync<T>(this DbConnectionFactory db, string procedimiento,
        Func<MySqlDataReader, T> mapear, params MySqlParameter[] parametros) =>
        EjecutarAsync(db, procedimiento, parametros, async command =>
        {
            var lista = new List<T>();
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                lista.Add(mapear(reader));
            }
            return lista;
        });

    /// <summary>Devuelve la primera fila convertida con el mapper, o null si no hay filas.</summary>
    public static Task<T?> ObtenerAsync<T>(this DbConnectionFactory db, string procedimiento,
        Func<MySqlDataReader, T> mapear, params MySqlParameter[] parametros) where T : class =>
        EjecutarAsync(db, procedimiento, parametros, async command =>
        {
            await using var reader = await command.ExecuteReaderAsync();
            return await reader.ReadAsync() ? mapear(reader) : null;
        });

    /// <summary>Devuelve el primer valor del resultado como entero (un id nuevo o filas afectadas).</summary>
    public static Task<int> EscalarAsync(this DbConnectionFactory db, string procedimiento,
        params MySqlParameter[] parametros) =>
        EjecutarAsync(db, procedimiento, parametros,
            async command => Convert.ToInt32(await command.ExecuteScalarAsync()));

    private static async Task<TResultado> EjecutarAsync<TResultado>(DbConnectionFactory db, string procedimiento,
        MySqlParameter[] parametros, Func<MySqlCommand, Task<TResultado>> leer)
    {
        try
        {
            await using var connection = db.CreateConnection();
            await connection.OpenAsync();

            await using var command = new MySqlCommand(procedimiento, connection)
            {
                CommandType = CommandType.StoredProcedure
            };
            command.Parameters.AddRange(parametros);

            return await leer(command);
        }
        catch (MySqlException ex)
        {
            throw ErrorDatosTraductor.Traducir(ex, procedimiento);
        }
    }
}

/// <summary>
/// Atajos para crear parámetros. Un valor null se envía como NULL de MySQL.
/// </summary>
public static class Parametro
{
    public static MySqlParameter Entero(string nombre, int? valor) =>
        new(nombre, MySqlDbType.Int32) { Value = (object?)valor ?? DBNull.Value };

    public static MySqlParameter Texto(string nombre, string? valor, int longitud) =>
        new(nombre, MySqlDbType.VarChar, longitud) { Value = (object?)valor ?? DBNull.Value };

    public static MySqlParameter Decimal(string nombre, decimal valor) =>
        new(nombre, MySqlDbType.Decimal) { Precision = 10, Scale = 2, Value = valor };

    /// <summary>Una fecha sin asignar (default) se envía como NULL para que MySQL use la hora del servidor.</summary>
    public static MySqlParameter FechaHora(string nombre, DateTime valor) =>
        new(nombre, MySqlDbType.DateTime) { Value = valor == default ? DBNull.Value : valor };
}
