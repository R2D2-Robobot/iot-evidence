using MySqlConnector;
using WebApiNCapas.Entities;

namespace WebApiNCapas.Data.Mappers;

/// <summary>
/// Convierte una fila de la tabla lote en un objeto Lote.
/// </summary>
public static class LoteMapper
{
    public static Lote MapearDesdeReader(MySqlDataReader reader)
    {
        return new Lote
        {
            IdLote           = reader.GetInt32(reader.GetOrdinal("id_lote")),
            NumeroLote       = reader.GetString(reader.GetOrdinal("numero_lote")),
            Cantidad         = reader.GetInt32OrNull("cantidad"),
            FechaFabricacion = reader.GetDateOnlyOrNull("fecha_fabricacion"),
            FechaCaducidad   = reader.GetDateOnlyOrNull("fecha_caducidad"),
            IdVacuna         = reader.GetInt32(reader.GetOrdinal("id_vacuna")),
            IdViaje          = reader.GetInt32(reader.GetOrdinal("id_viaje"))
        };
    }
}
