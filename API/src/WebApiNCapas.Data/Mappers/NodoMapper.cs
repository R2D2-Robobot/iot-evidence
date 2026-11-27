using MySqlConnector;
using WebApiNCapas.Entities;

namespace WebApiNCapas.Data.Mappers;

/// <summary>
/// Convierte una fila de la tabla nodo en un objeto Nodo.
/// </summary>
public static class NodoMapper
{
    public static Nodo MapearDesdeReader(MySqlDataReader reader)
    {
        return new Nodo
        {
            IdNodo                 = reader.GetInt32(reader.GetOrdinal("id_nodo")),
            NombreNodo             = reader.GetStringOrNull("nombre_nodo"),
            ModeloMicrocontrolador = reader.GetStringOrNull("modelo_microcontrolador"),
            DireccionMac           = reader.GetStringOrNull("direccion_mac"),
            Ubicacion              = reader.GetStringOrNull("ubicacion"),
            EstadoNodo             = reader.GetStringOrNull("estado_nodo"),
            IdCaja                 = reader.GetInt32(reader.GetOrdinal("id_caja"))
        };
    }
}
