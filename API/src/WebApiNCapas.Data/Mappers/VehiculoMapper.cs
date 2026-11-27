using MySqlConnector;
using WebApiNCapas.Entities;

namespace WebApiNCapas.Data.Mappers;

/// <summary>
/// Convierte una fila de la tabla vehiculo en un objeto Vehiculo.
/// </summary>
public static class VehiculoMapper
{
    public static Vehiculo MapearDesdeReader(MySqlDataReader reader)
    {
        return new Vehiculo
        {
            IdVehiculo = reader.GetInt32(reader.GetOrdinal("id_vehiculo")),
            Placas     = reader.GetString(reader.GetOrdinal("placas")),
            Marca      = reader.GetStringOrNull("marca"),
            Modelo     = reader.GetStringOrNull("modelo")
        };
    }
}
