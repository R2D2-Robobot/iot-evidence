using MySqlConnector;
using WebApiNCapas.Entities;

namespace WebApiNCapas.Data.Mappers;

/// <summary>
/// Convierte una fila de la tabla lectura en un objeto Lectura.
/// </summary>
public static class LecturaMapper
{
    public static Lectura MapearDesdeReader(MySqlDataReader reader)
    {
        return new Lectura
        {
            IdLectura     = reader.GetInt32(reader.GetOrdinal("id_lectura")),
            Valor         = reader.GetDecimal(reader.GetOrdinal("valor")),
            FechaHora     = reader.GetDateTime(reader.GetOrdinal("fecha_hora")),
            EstadoLectura = reader.GetStringOrNull("estado_lectura"),
            IdSensor      = reader.GetInt32(reader.GetOrdinal("id_sensor")),
            IdVariable    = reader.GetInt32(reader.GetOrdinal("id_variable")),
            IdViaje       = reader.GetInt32(reader.GetOrdinal("id_viaje"))
        };
    }
}
