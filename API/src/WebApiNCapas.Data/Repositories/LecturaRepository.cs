using System.Data;
using MySqlConnector;
using WebApiNCapas.Data.Errors;
using WebApiNCapas.Data.Mappers;
using WebApiNCapas.Entities;

namespace WebApiNCapas.Data.Repositories;

/// <summary>
/// Implementación de ILecturaRepository con ADO.NET y procedimientos almacenados.
/// Tabla: lectura
/// </summary>
public class LecturaRepository : ILecturaRepository
{
    private readonly DbConnectionFactory _connectionFactory;

    public LecturaRepository(DbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    /// <summary>
    /// sp_reading_insert: guarda una lectura y devuelve su nuevo id.
    /// Si lectura.FechaHora es default (no asignada), se envía NULL y MySQL usa la hora del servidor.
    /// Si el par sensor/variable no existe en mide, lanza ErrorDatosException (ReferenciaInvalida).
    /// </summary>
    public async Task<int> InsertarAsync(Lectura lectura)
    {
        try
        {
            await using var connection = _connectionFactory.CreateConnection();
            await connection.OpenAsync();

            await using var command = new MySqlCommand("sp_reading_insert", connection)
            {
                CommandType = CommandType.StoredProcedure
            };
            command.Parameters.Add(new MySqlParameter("@p_value", MySqlDbType.Decimal) { Precision = 10, Scale = 2, Value = lectura.Valor });
            command.Parameters.Add(new MySqlParameter("@p_reading_datetime", MySqlDbType.DateTime)
            {
                Value = lectura.FechaHora == default ? DBNull.Value : lectura.FechaHora
            });
            command.Parameters.Add(new MySqlParameter("@p_reading_status", MySqlDbType.VarChar, 20)
            {
                Value = (object?)lectura.EstadoLectura ?? DBNull.Value
            });
            command.Parameters.Add(new MySqlParameter("@p_sensor_id", MySqlDbType.Int32) { Value = lectura.IdSensor });
            command.Parameters.Add(new MySqlParameter("@p_variable_id", MySqlDbType.Int32) { Value = lectura.IdVariable });
            command.Parameters.Add(new MySqlParameter("@p_trip_id", MySqlDbType.Int32) { Value = lectura.IdViaje });

            var resultado = await command.ExecuteScalarAsync();
            return Convert.ToInt32(resultado);
        }
        catch (MySqlException ex)
        {
            throw ErrorDatosTraductor.Traducir(ex, "sp_reading_insert");
        }
    }

    /// <summary>sp_reading_get_by_id: una lectura por id. Devuelve null si no existe.</summary>
    public async Task<Lectura?> ObtenerPorIdAsync(int idLectura)
    {
        try
        {
            await using var connection = _connectionFactory.CreateConnection();
            await connection.OpenAsync();

            await using var command = new MySqlCommand("sp_reading_get_by_id", connection)
            {
                CommandType = CommandType.StoredProcedure
            };
            command.Parameters.Add(new MySqlParameter("@p_reading_id", MySqlDbType.Int32) { Value = idLectura });

            await using var reader = await command.ExecuteReaderAsync();
            return await reader.ReadAsync() ? LecturaMapper.MapearDesdeReader(reader) : null;
        }
        catch (MySqlException ex)
        {
            throw ErrorDatosTraductor.Traducir(ex, "sp_reading_get_by_id");
        }
    }

    /// <summary>sp_reading_list_by_trip: lecturas de un viaje, de la más reciente a la más antigua. limite null = todas.</summary>
    public async Task<IEnumerable<Lectura>> ListarPorViajeAsync(int idViaje, int? limite = null)
    {
        try
        {
            var lista = new List<Lectura>();

            await using var connection = _connectionFactory.CreateConnection();
            await connection.OpenAsync();

            await using var command = new MySqlCommand("sp_reading_list_by_trip", connection)
            {
                CommandType = CommandType.StoredProcedure
            };
            command.Parameters.Add(new MySqlParameter("@p_trip_id", MySqlDbType.Int32) { Value = idViaje });
            command.Parameters.Add(new MySqlParameter("@p_limit", MySqlDbType.Int32) { Value = (object?)limite ?? DBNull.Value });

            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                lista.Add(LecturaMapper.MapearDesdeReader(reader));
            }

            return lista;
        }
        catch (MySqlException ex)
        {
            throw ErrorDatosTraductor.Traducir(ex, "sp_reading_list_by_trip");
        }
    }
}
