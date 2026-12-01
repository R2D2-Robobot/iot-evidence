using WebApiNCapas.Data.Mappers;
using WebApiNCapas.Entities;

namespace WebApiNCapas.Data.Repositories;

/// <summary>
/// Implementación de IEventoRepository con ADO.NET y procedimientos almacenados.
/// Tabla: evento
/// </summary>
public class EventoRepository : IEventoRepository
{
    private readonly DbConnectionFactory _db;

    public EventoRepository(DbConnectionFactory db)
    {
        _db = db;
    }

    /// <summary>
    /// sp_event_insert: guarda un evento y devuelve su nuevo id.
    /// Si evento.FechaHoraEvento es default (no asignada), se envía NULL y MySQL usa la hora del servidor.
    /// </summary>
    public Task<int> InsertarAsync(Evento evento) =>
        _db.EscalarAsync("sp_event_insert",
            Parametro.Texto("@p_event_type", evento.TipoEvento, 30),
            Parametro.FechaHora("@p_event_datetime", evento.FechaHoraEvento),
            Parametro.Texto("@p_description", evento.DescEvento, 200),
            Parametro.Texto("@p_action", evento.Accion, 100),
            Parametro.Texto("@p_reason", evento.Motivo, 100),
            Parametro.Entero("@p_trip_id", evento.IdViaje),
            Parametro.Entero("@p_node_id", evento.IdNodo),
            Parametro.Entero("@p_actuator_id", evento.IdActuador));

    /// <summary>sp_event_get_by_id: un evento por id. Devuelve null si no existe.</summary>
    public Task<Evento?> ObtenerPorIdAsync(int idEvento) =>
        _db.ObtenerAsync("sp_event_get_by_id", EventoMapper.MapearDesdeReader,
            Parametro.Entero("@p_event_id", idEvento));

    /// <summary>sp_event_list_by_trip: eventos de un viaje, del más reciente al más antiguo. limite null = todos.</summary>
    public async Task<IEnumerable<Evento>> ListarPorViajeAsync(int idViaje, int? limite = null) =>
        await _db.ListarAsync("sp_event_list_by_trip", EventoMapper.MapearDesdeReader,
            Parametro.Entero("@p_trip_id", idViaje),
            Parametro.Entero("@p_limit", limite));
}
