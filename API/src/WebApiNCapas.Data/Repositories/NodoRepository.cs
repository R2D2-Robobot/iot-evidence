using System.Data;
using MySqlConnector;
using WebApiNCapas.Data.Errors;
using WebApiNCapas.Data.Mappers;
using WebApiNCapas.Entities;

namespace WebApiNCapas.Data.Repositories;

/// <summary>
/// Implementación de INodoRepository con ADO.NET y procedimientos almacenados.
/// Tablas: nodo, sensor, mide, viaje
/// </summary>
public class NodoRepository : INodoRepository
{
    private readonly DbConnectionFactory _connectionFactory;

    public NodoRepository(DbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    /// <summary>sp_node_get_by_mac: busca el nodo por su dirección MAC. Devuelve null si no existe.</summary>
    public async Task<Nodo?> ObtenerPorMacAsync(string direccionMac)
    {
        try
        {
            await using var connection = _connectionFactory.CreateConnection();
            await connection.OpenAsync();

            await using var command = new MySqlCommand("sp_node_get_by_mac", connection)
            {
                CommandType = CommandType.StoredProcedure
            };
            command.Parameters.Add(new MySqlParameter("@p_mac_address", MySqlDbType.VarChar, 17) { Value = direccionMac });

            await using var reader = await command.ExecuteReaderAsync();
            return await reader.ReadAsync() ? NodoMapper.MapearDesdeReader(reader) : null;
        }
        catch (MySqlException ex)
        {
            throw ErrorDatosTraductor.Traducir(ex, "sp_node_get_by_mac");
        }
    }

    /// <summary>sp_sensor_list_by_node: sensores instalados en el nodo.</summary>
    public async Task<IEnumerable<Sensor>> ListarSensoresAsync(int idNodo)
    {
        try
        {
            var lista = new List<Sensor>();

            await using var connection = _connectionFactory.CreateConnection();
            await connection.OpenAsync();

            await using var command = new MySqlCommand("sp_sensor_list_by_node", connection)
            {
                CommandType = CommandType.StoredProcedure
            };
            command.Parameters.Add(new MySqlParameter("@p_node_id", MySqlDbType.Int32) { Value = idNodo });

            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                lista.Add(SensorMapper.MapearDesdeReader(reader));
            }

            return lista;
        }
        catch (MySqlException ex)
        {
            throw ErrorDatosTraductor.Traducir(ex, "sp_sensor_list_by_node");
        }
    }

    /// <summary>sp_sensor_variable_list_by_node: qué variable mide cada sensor del nodo (tabla mide).</summary>
    public async Task<IEnumerable<Mide>> ListarSensorVariableAsync(int idNodo)
    {
        try
        {
            var lista = new List<Mide>();

            await using var connection = _connectionFactory.CreateConnection();
            await connection.OpenAsync();

            await using var command = new MySqlCommand("sp_sensor_variable_list_by_node", connection)
            {
                CommandType = CommandType.StoredProcedure
            };
            command.Parameters.Add(new MySqlParameter("@p_node_id", MySqlDbType.Int32) { Value = idNodo });

            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                lista.Add(MideMapper.MapearDesdeReader(reader));
            }

            return lista;
        }
        catch (MySqlException ex)
        {
            throw ErrorDatosTraductor.Traducir(ex, "sp_sensor_variable_list_by_node");
        }
    }

    /// <summary>sp_trip_get_active_by_node: viaje EN_CURSO de la caja del nodo. Devuelve null si no hay.</summary>
    public async Task<Viaje?> ObtenerViajeActivoAsync(int idNodo)
    {
        try
        {
            await using var connection = _connectionFactory.CreateConnection();
            await connection.OpenAsync();

            await using var command = new MySqlCommand("sp_trip_get_active_by_node", connection)
            {
                CommandType = CommandType.StoredProcedure
            };
            command.Parameters.Add(new MySqlParameter("@p_node_id", MySqlDbType.Int32) { Value = idNodo });

            await using var reader = await command.ExecuteReaderAsync();
            return await reader.ReadAsync() ? ViajeMapper.MapearDesdeReader(reader) : null;
        }
        catch (MySqlException ex)
        {
            throw ErrorDatosTraductor.Traducir(ex, "sp_trip_get_active_by_node");
        }
    }
}
