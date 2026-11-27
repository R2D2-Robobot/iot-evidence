using System.Data;
using MySqlConnector;
using WebApiNCapas.Data.Errors;
using WebApiNCapas.Data.Mappers;
using WebApiNCapas.Entities;

namespace WebApiNCapas.Data.Repositories;

/// <summary>
/// Implementación de IEventoRepository con ADO.NET y procedimientos almacenados.
/// Tabla: evento
/// </summary>
public class EventoRepository : IEventoRepository
{
    private readonly DbConnectionFactory _connectionFactory;

    public EventoRepository(DbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    /// <summary>
    /// sp_event_insert: guarda un evento y devuelve su nuevo id.
    /// Si evento.FechaHoraEvento es default (no asignada), se envía NULL y MySQL usa la hora del servidor.
    /// </summary>
    public async Task<int> InsertarAsync(Evento evento)
    {
        try
        {
            await using var connection = _connectionFactory.CreateConnection();
            await connection.OpenAsync();

            await using var command = new MySqlCommand("sp_event_insert", connection)
            {
                CommandType = CommandType.StoredProcedure
            };
            command.Parameters.Add(new MySqlParameter("@p_event_type", MySqlDbType.VarChar, 30) { Value = evento.TipoEvento });
            command.Parameters.Add(new MySqlParameter("@p_event_datetime", MySqlDbType.DateTime)
            {
                Value = evento.FechaHoraEvento == default ? DBNull.Value : evento.FechaHoraEvento
            });
            command.Parameters.Add(new MySqlParameter("@p_description", MySqlDbType.VarChar, 200) { Value = (object?)evento.DescEvento ?? DBNull.Value });
            command.Parameters.Add(new MySqlParameter("@p_action", MySqlDbType.VarChar, 100) { Value = (object?)evento.Accion ?? DBNull.Value });
            command.Parameters.Add(new MySqlParameter("@p_reason", MySqlDbType.VarChar, 100) { Value = (object?)evento.Motivo ?? DBNull.Value });
            command.Parameters.Add(new MySqlParameter("@p_trip_id", MySqlDbType.Int32) { Value = evento.IdViaje });
            command.Parameters.Add(new MySqlParameter("@p_node_id", MySqlDbType.Int32) { Value = evento.IdNodo });
            command.Parameters.Add(new MySqlParameter("@p_actuator_id", MySqlDbType.Int32) { Value = (object?)evento.IdActuador ?? DBNull.Value });

            var resultado = await command.ExecuteScalarAsync();
            return Convert.ToInt32(resultado);
        }
        catch (MySqlException ex)
        {
            throw ErrorDatosTraductor.Traducir(ex, "sp_event_insert");
        }
    }

    /// <summary>sp_event_get_by_id: un evento por id. Devuelve null si no existe.</summary>
    public async Task<Evento?> ObtenerPorIdAsync(int idEvento)
    {
        try
        {
            await using var connection = _connectionFactory.CreateConnection();
            await connection.OpenAsync();

            await using var command = new MySqlCommand("sp_event_get_by_id", connection)
            {
                CommandType = CommandType.StoredProcedure
            };
            command.Parameters.Add(new MySqlParameter("@p_event_id", MySqlDbType.Int32) { Value = idEvento });

            await using var reader = await command.ExecuteReaderAsync();
            return await reader.ReadAsync() ? EventoMapper.MapearDesdeReader(reader) : null;
        }
        catch (MySqlException ex)
        {
            throw ErrorDatosTraductor.Traducir(ex, "sp_event_get_by_id");
        }
    }

    /// <summary>sp_event_list_by_trip: eventos de un viaje, del más reciente al más antiguo. limite null = todos.</summary>
    public async Task<IEnumerable<Evento>> ListarPorViajeAsync(int idViaje, int? limite = null)
    {
        try
        {
            var lista = new List<Evento>();

            await using var connection = _connectionFactory.CreateConnection();
            await connection.OpenAsync();

            await using var command = new MySqlCommand("sp_event_list_by_trip", connection)
            {
                CommandType = CommandType.StoredProcedure
            };
            command.Parameters.Add(new MySqlParameter("@p_trip_id", MySqlDbType.Int32) { Value = idViaje });
            command.Parameters.Add(new MySqlParameter("@p_limit", MySqlDbType.Int32) { Value = (object?)limite ?? DBNull.Value });

            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                lista.Add(EventoMapper.MapearDesdeReader(reader));
            }

            return lista;
        }
        catch (MySqlException ex)
        {
            throw ErrorDatosTraductor.Traducir(ex, "sp_event_list_by_trip");
        }
    }
}
