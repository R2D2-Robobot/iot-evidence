using MySqlConnector;
using WebApiNCapas.Entities;

namespace WebApiNCapas.Data.Mappers;

/// <summary>
/// Convierte una fila de la tabla caja en un objeto Caja.
/// </summary>
public static class CajaMapper
{
    public static Caja MapearDesdeReader(MySqlDataReader reader)
    {
        return new Caja
        {
            IdCaja      = reader.GetInt32(reader.GetOrdinal("id_caja")),
            Descripcion = reader.GetStringOrNull("descripcion"),
            Capacidad   = reader.GetInt32OrNull("capacidad"),
            EstadoCaja  = reader.GetStringOrNull("estado_caja")
        };
    }
}
