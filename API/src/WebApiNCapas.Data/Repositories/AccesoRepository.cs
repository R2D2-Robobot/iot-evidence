using WebApiNCapas.Data.Mappers;
using WebApiNCapas.Entities.Dtos;

namespace WebApiNCapas.Data.Repositories;

/// <summary>
/// Implementación de IAccesoRepository con ADO.NET y procedimientos almacenados.
/// La regla de autorización y la duración están en las rutinas SQL (sp_access_*).
/// Tablas: registro_acceso, tarjeta_rfid, usuario, viaje
/// </summary>
public class AccesoRepository : IAccesoRepository
{
    private readonly DbConnectionFactory _db;

    public AccesoRepository(DbConnectionFactory db)
    {
        _db = db;
    }

    /// <summary>sp_access_register: guarda la lectura en registro_acceso y devuelve esa fila con el dueño de la tarjeta.</summary>
    public async Task<AccesoRegistradoDto> RegistrarAsync(int idViaje, string uid) =>
        (await _db.ObtenerAsync("sp_access_register", AccesoMapper.MapearRegistrado,
            Parametro.Entero("@p_trip_id", idViaje),
            Parametro.Texto("@p_uid", uid, 64)))!;

    /// <summary>sp_access_status_by_trip: siempre devuelve una fila.</summary>
    public async Task<EstadoAccesoDto> ObtenerEstadoAsync(int idViaje, int vigenciaSegundos) =>
        (await _db.ObtenerAsync("sp_access_status_by_trip", AccesoMapper.MapearEstado,
            Parametro.Entero("@p_trip_id", idViaje),
            Parametro.Entero("@p_valid_seconds", vigenciaSegundos)))!;
}
