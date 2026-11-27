using MySqlConnector;
using WebApiNCapas.Entities;

namespace WebApiNCapas.Data.Mappers;

/// <summary>
/// Convierte una fila de la tabla usuario en un objeto Usuario.
/// </summary>
public static class UsuarioMapper
{
    public static Usuario MapearDesdeReader(MySqlDataReader reader)
    {
        return new Usuario
        {
            IdUsuario   = reader.GetInt32(reader.GetOrdinal("id_usuario")),
            Nombre      = reader.GetString(reader.GetOrdinal("nombre")),
            ApellidoPat = reader.GetString(reader.GetOrdinal("apellido_pat")),
            ApellidoMat = reader.GetStringOrNull("apellido_mat"),
            Telefono    = reader.GetStringOrNull("telefono"),
            Correo      = reader.GetStringOrNull("correo"),
            TipoUsuario = reader.GetString(reader.GetOrdinal("tipo_usuario"))
        };
    }
}
