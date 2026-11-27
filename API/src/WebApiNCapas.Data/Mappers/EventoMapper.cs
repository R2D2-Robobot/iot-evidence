using MySqlConnector;
using WebApiNCapas.Entities;

namespace WebApiNCapas.Data.Mappers;

/// <summary>
/// Convierte una fila de la tabla evento en un objeto Evento.
/// </summary>
public static class EventoMapper
{
    public static Evento MapearDesdeReader(MySqlDataReader reader)
    {
        return new Evento
        {
            IdEvento        = reader.GetInt32(reader.GetOrdinal("id_evento")),
            TipoEvento      = reader.GetString(reader.GetOrdinal("tipo_evento")),
            FechaHoraEvento = reader.GetDateTime(reader.GetOrdinal("fecha_hora_evento")),
            DescEvento      = reader.GetStringOrNull("desc_evento"),
            Accion          = reader.GetStringOrNull("accion"),
            Motivo          = reader.GetStringOrNull("motivo"),
            IdViaje         = reader.GetInt32(reader.GetOrdinal("id_viaje")),
            IdNodo          = reader.GetInt32(reader.GetOrdinal("id_nodo")),
            IdActuador      = reader.GetInt32OrNull("id_actuador")
        };
    }
}
