using MySqlConnector;
using WebApiNCapas.Entities;

namespace WebApiNCapas.Data.Mappers;

/// <summary>
/// Convierte una fila de la tabla sensor en un objeto Sensor.
/// </summary>
public static class SensorMapper
{
    public static Sensor MapearDesdeReader(MySqlDataReader reader)
    {
        return new Sensor
        {
            IdSensor     = reader.GetInt32(reader.GetOrdinal("id_sensor")),
            NombreSensor = reader.GetStringOrNull("nombre_sensor"),
            ModeloSensor = reader.GetStringOrNull("modelo_sensor"),
            TipoSensor   = reader.GetStringOrNull("tipo_sensor"),
            EstadoSensor = reader.GetStringOrNull("estado_sensor"),
            IdNodo       = reader.GetInt32(reader.GetOrdinal("id_nodo"))
        };
    }
}
