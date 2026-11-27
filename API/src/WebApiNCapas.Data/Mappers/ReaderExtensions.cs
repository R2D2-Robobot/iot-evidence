using MySqlConnector;

namespace WebApiNCapas.Data.Mappers;

/// <summary>
/// Métodos auxiliares para leer columnas que aceptan NULL en MySQL.
/// Si la columna es NULL devuelven null; si no, devuelven el valor con su tipo C#.
/// </summary>
public static class ReaderExtensions
{
    public static string? GetStringOrNull(this MySqlDataReader reader, string columna)
    {
        int i = reader.GetOrdinal(columna);
        return reader.IsDBNull(i) ? null : reader.GetString(i);
    }

    public static int? GetInt32OrNull(this MySqlDataReader reader, string columna)
    {
        int i = reader.GetOrdinal(columna);
        return reader.IsDBNull(i) ? null : reader.GetInt32(i);
    }

    public static decimal? GetDecimalOrNull(this MySqlDataReader reader, string columna)
    {
        int i = reader.GetOrdinal(columna);
        return reader.IsDBNull(i) ? null : reader.GetDecimal(i);
    }

    public static DateOnly? GetDateOnlyOrNull(this MySqlDataReader reader, string columna)
    {
        int i = reader.GetOrdinal(columna);
        return reader.IsDBNull(i) ? null : reader.GetDateOnly(i);
    }

    public static TimeOnly? GetTimeOnlyOrNull(this MySqlDataReader reader, string columna)
    {
        int i = reader.GetOrdinal(columna);
        return reader.IsDBNull(i) ? null : reader.GetTimeOnly(i);
    }
}
