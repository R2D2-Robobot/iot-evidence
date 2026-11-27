using System.Data;
using MySqlConnector;
using WebApiNCapas.Data.Errors;
using WebApiNCapas.Data.Mappers;
using WebApiNCapas.Entities;

namespace WebApiNCapas.Data.Repositories;

/// <summary>
/// Implementación de IActuadorRepository con ADO.NET y procedimientos almacenados.
/// Tabla: actuador
/// </summary>
public class ActuadorRepository : IActuadorRepository
{
    private readonly DbConnectionFactory _connectionFactory;

    public ActuadorRepository(DbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    /// <summary>sp_actuator_list_by_node: actuadores instalados en el nodo.</summary>
    public async Task<IEnumerable<Actuador>> ListarPorNodoAsync(int idNodo)
    {
        try
        {
            var lista = new List<Actuador>();

            await using var connection = _connectionFactory.CreateConnection();
            await connection.OpenAsync();

            await using var command = new MySqlCommand("sp_actuator_list_by_node", connection)
            {
                CommandType = CommandType.StoredProcedure
            };
            command.Parameters.Add(new MySqlParameter("@p_node_id", MySqlDbType.Int32) { Value = idNodo });

            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                lista.Add(ActuadorMapper.MapearDesdeReader(reader));
            }

            return lista;
        }
        catch (MySqlException ex)
        {
            throw ErrorDatosTraductor.Traducir(ex, "sp_actuator_list_by_node");
        }
    }

    /// <summary>sp_actuator_get_by_id: un actuador por id. Devuelve null si no existe.</summary>
    public async Task<Actuador?> ObtenerPorIdAsync(int idActuador)
    {
        try
        {
            await using var connection = _connectionFactory.CreateConnection();
            await connection.OpenAsync();

            await using var command = new MySqlCommand("sp_actuator_get_by_id", connection)
            {
                CommandType = CommandType.StoredProcedure
            };
            command.Parameters.Add(new MySqlParameter("@p_actuator_id", MySqlDbType.Int32) { Value = idActuador });

            await using var reader = await command.ExecuteReaderAsync();
            return await reader.ReadAsync() ? ActuadorMapper.MapearDesdeReader(reader) : null;
        }
        catch (MySqlException ex)
        {
            throw ErrorDatosTraductor.Traducir(ex, "sp_actuator_get_by_id");
        }
    }

    /// <summary>
    /// sp_actuator_update_status: cambia el estado (ENCENDIDO, APAGADO, FALLA).
    /// Devuelve false si el actuador no existe. Un estado no permitido lanza ErrorDatosException (ViolacionRegla).
    /// </summary>
    public async Task<bool> ActualizarEstadoAsync(int idActuador, string estado)
    {
        try
        {
            await using var connection = _connectionFactory.CreateConnection();
            await connection.OpenAsync();

            await using var command = new MySqlCommand("sp_actuator_update_status", connection)
            {
                CommandType = CommandType.StoredProcedure
            };
            command.Parameters.Add(new MySqlParameter("@p_actuator_id", MySqlDbType.Int32) { Value = idActuador });
            command.Parameters.Add(new MySqlParameter("@p_status", MySqlDbType.VarChar, 20) { Value = estado });

            var resultado = await command.ExecuteScalarAsync();
            return Convert.ToInt32(resultado) > 0;
        }
        catch (MySqlException ex)
        {
            throw ErrorDatosTraductor.Traducir(ex, "sp_actuator_update_status");
        }
    }
}
