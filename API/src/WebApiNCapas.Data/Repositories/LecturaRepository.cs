using WebApiNCapas.Data.Mappers;
using WebApiNCapas.Entities;
using WebApiNCapas.Entities.Dtos;

namespace WebApiNCapas.Data.Repositories;

/// <summary>
/// Implementación de ILecturaRepository con ADO.NET y procedimientos almacenados.
/// Tabla: lectura
/// </summary>
public class LecturaRepository : ILecturaRepository
{
    private readonly DbConnectionFactory _db;

    public LecturaRepository(DbConnectionFactory db)
    {
        _db = db;
    }

    /// <summary>
    /// sp_reading_insert: guarda una lectura y devuelve su nuevo id.
    /// Si lectura.FechaHora es default (no asignada), se envía NULL y MySQL usa la hora del servidor.
    /// Si el par sensor/variable no existe en mide, lanza ErrorDatosException (ReferenciaInvalida).
    /// </summary>
    public Task<int> InsertarAsync(Lectura lectura) =>
        _db.EscalarAsync("sp_reading_insert",
            Parametro.Decimal("@p_value", lectura.Valor),
            Parametro.FechaHora("@p_reading_datetime", lectura.FechaHora),
            Parametro.Texto("@p_reading_status", lectura.EstadoLectura, 20),
            Parametro.Entero("@p_sensor_id", lectura.IdSensor),
            Parametro.Entero("@p_variable_id", lectura.IdVariable),
            Parametro.Entero("@p_trip_id", lectura.IdViaje));

    /// <summary>sp_reading_get_by_id: una lectura por id. Devuelve null si no existe.</summary>
    public Task<Lectura?> ObtenerPorIdAsync(int idLectura) =>
        _db.ObtenerAsync("sp_reading_get_by_id", LecturaMapper.MapearDesdeReader,
            Parametro.Entero("@p_reading_id", idLectura));

    /// <summary>sp_reading_list_by_trip: lecturas de un viaje, de la más reciente a la más antigua. limite null = todas.</summary>
    public async Task<IEnumerable<Lectura>> ListarPorViajeAsync(int idViaje, int? limite = null) =>
        await _db.ListarAsync("sp_reading_list_by_trip", LecturaMapper.MapearDesdeReader,
            Parametro.Entero("@p_trip_id", idViaje),
            Parametro.Entero("@p_limit", limite));

    /// <summary>
    /// sp_temperature_status_by_trip: problema de temperatura (ALTA, BAJA, NORMAL, SIN_DATOS)
    /// con la última lectura de cada sensor de temperatura del viaje. Siempre devuelve una fila.
    /// </summary>
    public async Task<EstadoTemperaturaDto> ObtenerEstadoTemperaturaAsync(int idViaje, decimal minimoPorDefecto,
        decimal maximoPorDefecto, int vigenciaMinutos) =>
        (await _db.ObtenerAsync("sp_temperature_status_by_trip", EstadoTemperaturaMapper.MapearDesdeReader,
            Parametro.Entero("@p_trip_id", idViaje),
            Parametro.Decimal("@p_default_min", minimoPorDefecto),
            Parametro.Decimal("@p_default_max", maximoPorDefecto),
            Parametro.Entero("@p_max_age_minutes", vigenciaMinutos)))!;
}
