using MySqlConnector;
using WebApiNCapas.Entities;

namespace WebApiNCapas.Data.Mappers;

/// <summary>
/// Convierte una fila de la tabla mide en un objeto Mide.
/// </summary>
public static class MideMapper
{
    public static Mide MapearDesdeReader(MySqlDataReader reader)
    {
        return new Mide
        {
            IdSensor   = reader.GetInt32(reader.GetOrdinal("id_sensor")),
            IdVariable = reader.GetInt32(reader.GetOrdinal("id_variable"))
        };
    }
}
