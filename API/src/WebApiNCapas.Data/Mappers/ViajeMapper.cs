using MySqlConnector;
using WebApiNCapas.Entities;

namespace WebApiNCapas.Data.Mappers;

/// <summary>
/// Convierte una fila de la tabla viaje en un objeto Viaje.
/// </summary>
public static class ViajeMapper
{
    public static Viaje MapearDesdeReader(MySqlDataReader reader)
    {
        return new Viaje
        {
            IdViaje         = reader.GetInt32(reader.GetOrdinal("id_viaje")),
            Origen          = reader.GetString(reader.GetOrdinal("origen")),
            Destino         = reader.GetString(reader.GetOrdinal("destino")),
            FechaSalida     = reader.GetDateOnlyOrNull("fecha_salida"),
            HoraSalida      = reader.GetTimeOnlyOrNull("hora_salida"),
            FechaLlegada    = reader.GetDateOnlyOrNull("fecha_llegada"),
            HoraLlegada     = reader.GetTimeOnlyOrNull("hora_llegada"),
            EstadoViaje     = reader.GetStringOrNull("estado_viaje"),
            IdLaboratorista = reader.GetInt32(reader.GetOrdinal("id_laboratorista")),
            IdTransportista = reader.GetInt32(reader.GetOrdinal("id_transportista")),
            IdDoctor        = reader.GetInt32(reader.GetOrdinal("id_doctor")),
            IdVehiculo      = reader.GetInt32(reader.GetOrdinal("id_vehiculo")),
            IdCaja          = reader.GetInt32(reader.GetOrdinal("id_caja"))
        };
    }
}
