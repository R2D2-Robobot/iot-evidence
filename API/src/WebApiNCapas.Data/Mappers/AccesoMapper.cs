using MySqlConnector;
using WebApiNCapas.Entities.Dtos;

namespace WebApiNCapas.Data.Mappers;

/// <summary>
/// Convierte las filas de sp_access_register y sp_access_status_by_trip en sus DTOs.
/// </summary>
public static class AccesoMapper
{
    public static AccesoRegistradoDto MapearRegistrado(MySqlDataReader reader) => new()
    {
        IdAcceso      = reader.GetInt32(reader.GetOrdinal("id_acceso")),
        Uid           = reader.GetString(reader.GetOrdinal("uid_detectado_hash")),
        FechaHora     = reader.GetDateTime(reader.GetOrdinal("fecha_hora")),
        Resultado     = reader.GetString(reader.GetOrdinal("resultado")),
        Motivo        = reader.GetStringOrNull("motivo"),
        IdViaje       = reader.GetInt32OrNull("id_viaje"),
        IdTarjeta     = reader.GetInt32OrNull("id_tarjeta"),
        IdUsuario     = reader.GetInt32OrNull("id_usuario"),
        NombreUsuario = reader.GetStringOrNull("nombre_usuario"),
        TipoUsuario   = reader.GetStringOrNull("tipo_usuario")
    };

    public static EstadoAccesoDto MapearEstado(MySqlDataReader reader)
    {
        var fecha = reader.GetOrdinal("fecha_hora");

        return new EstadoAccesoDto
        {
            IdViaje            = reader.GetInt32(reader.GetOrdinal("id_viaje")),
            IsAuthorizedAccess = Convert.ToInt32(reader.GetValue(reader.GetOrdinal("is_authorized"))) == 1,
            SegundosRestantes  = Convert.ToInt32(reader.GetValue(reader.GetOrdinal("segundos_restantes"))),
            IdAcceso           = reader.GetInt32OrNull("id_acceso"),
            FechaHoraAcceso    = reader.IsDBNull(fecha) ? null : reader.GetDateTime(fecha),
            NombreUsuario      = reader.GetStringOrNull("nombre_usuario")
        };
    }
}
