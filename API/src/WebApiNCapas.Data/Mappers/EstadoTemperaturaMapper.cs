using MySqlConnector;
using WebApiNCapas.Entities.Dtos;

namespace WebApiNCapas.Data.Mappers;

/// <summary>
/// Convierte la fila de sp_temperature_status_by_trip en un EstadoTemperaturaDto.
/// </summary>
public static class EstadoTemperaturaMapper
{
    public static EstadoTemperaturaDto MapearDesdeReader(MySqlDataReader reader)
    {
        var i = reader.GetOrdinal("lectura_mas_antigua");

        return new EstadoTemperaturaDto
        {
            Problema            = reader.GetString(reader.GetOrdinal("problema")),
            TemperaturaMaxima   = reader.GetDecimalOrNull("temperatura_maxima"),
            TemperaturaMinima   = reader.GetDecimalOrNull("temperatura_minima"),
            TemperaturaPromedio = reader.GetDecimalOrNull("temperatura_promedio"),
            SensoresConDatos    = Convert.ToInt32(reader.GetValue(reader.GetOrdinal("sensores_con_datos"))),
            Detalle             = reader.GetStringOrNull("detalle"),
            LecturaMasAntigua   = reader.IsDBNull(i) ? null : reader.GetDateTime(i),
            RangoMinimo         = reader.GetDecimal(reader.GetOrdinal("rango_minimo")),
            RangoMaximo         = reader.GetDecimal(reader.GetOrdinal("rango_maximo")),
            OrigenRango         = reader.GetString(reader.GetOrdinal("origen_rango")),
            IdViaje             = reader.GetInt32(reader.GetOrdinal("id_viaje"))
        };
    }
}
