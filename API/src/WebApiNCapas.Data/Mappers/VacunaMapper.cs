using MySqlConnector;
using WebApiNCapas.Entities;

namespace WebApiNCapas.Data.Mappers;

/// <summary>
/// Convierte una fila de la tabla vacuna en un objeto Vacuna.
/// </summary>
public static class VacunaMapper
{
    public static Vacuna MapearDesdeReader(MySqlDataReader reader)
    {
        return new Vacuna
        {
            IdVacuna     = reader.GetInt32(reader.GetOrdinal("id_vacuna")),
            NombreVacuna = reader.GetString(reader.GetOrdinal("nombre_vacuna")),
            Fabricante   = reader.GetStringOrNull("fabricante"),
            TempMin      = reader.GetDecimalOrNull("temp_min"),
            TempMax      = reader.GetDecimalOrNull("temp_max")
        };
    }
}
