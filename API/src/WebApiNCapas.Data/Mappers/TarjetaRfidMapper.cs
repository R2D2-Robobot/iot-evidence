using MySqlConnector;
using WebApiNCapas.Entities;

namespace WebApiNCapas.Data.Mappers;

/// <summary>
/// Convierte una fila de la tabla tarjeta_rfid en un objeto TarjetaRfid.
/// </summary>
public static class TarjetaRfidMapper
{
    public static TarjetaRfid MapearDesdeReader(MySqlDataReader reader)
    {
        return new TarjetaRfid
        {
            IdTarjeta       = reader.GetInt32(reader.GetOrdinal("id_tarjeta")),
            UidHash         = reader.GetString(reader.GetOrdinal("uid_hash")),
            Estado          = reader.GetString(reader.GetOrdinal("estado")),
            FechaAsignacion = reader.GetDateOnlyOrNull("fecha_asignacion"),
            IdUsuario       = reader.GetInt32(reader.GetOrdinal("id_usuario"))
        };
    }
}
