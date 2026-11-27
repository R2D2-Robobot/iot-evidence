using MySqlConnector;
using WebApiNCapas.Entities;

namespace WebApiNCapas.Data.Mappers;

/// <summary>
/// Convierte una fila de la tabla variable en un objeto Variable.
/// </summary>
public static class VariableMapper
{
    public static Variable MapearDesdeReader(MySqlDataReader reader)
    {
        return new Variable
        {
            IdVariable     = reader.GetInt32(reader.GetOrdinal("id_variable")),
            NombreVariable = reader.GetString(reader.GetOrdinal("nombre_variable")),
            UnidadMedida   = reader.GetStringOrNull("unidad_medida")
        };
    }
}
