using MySqlConnector;
using WebApiNCapas.Entities;

namespace WebApiNCapas.Data.Mappers;

/// <summary>
/// Convierte una fila de la tabla registro_acceso en un objeto RegistroAcceso.
/// </summary>
public static class RegistroAccesoMapper
{
    public static RegistroAcceso MapearDesdeReader(MySqlDataReader reader)
    {
        return new RegistroAcceso
        {
            IdAcceso         = reader.GetInt32(reader.GetOrdinal("id_acceso")),
            UidDetectadoHash = reader.GetString(reader.GetOrdinal("uid_detectado_hash")),
            FechaHora        = reader.GetDateTime(reader.GetOrdinal("fecha_hora")),
            Resultado        = reader.GetStringOrNull("resultado"),
            Motivo           = reader.GetStringOrNull("motivo"),
            IdViaje          = reader.GetInt32OrNull("id_viaje"),
            IdTarjeta        = reader.GetInt32OrNull("id_tarjeta")
        };
    }
}
