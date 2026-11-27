using MySqlConnector;
using WebApiNCapas.Entities;

namespace WebApiNCapas.Data.Mappers;

/// <summary>
/// Convierte una fila de la tabla actuador en un objeto Actuador.
/// </summary>
public static class ActuadorMapper
{
    public static Actuador MapearDesdeReader(MySqlDataReader reader)
    {
        return new Actuador
        {
            IdActuador     = reader.GetInt32(reader.GetOrdinal("id_actuador")),
            NombreActuador = reader.GetStringOrNull("nombre_actuador"),
            TipoActuador   = reader.GetStringOrNull("tipo_actuador"),
            ModeloAct      = reader.GetStringOrNull("modelo_act"),
            EstadoActual   = reader.GetStringOrNull("estado_actual"),
            IdNodo         = reader.GetInt32(reader.GetOrdinal("id_nodo"))
        };
    }
}
