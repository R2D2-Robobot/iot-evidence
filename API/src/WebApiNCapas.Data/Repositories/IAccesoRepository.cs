using WebApiNCapas.Entities.Dtos;

namespace WebApiNCapas.Data.Repositories;

/// <summary>
/// Acceso a datos de las lecturas de tarjetas NFC/RFID.
/// Tablas: registro_acceso, tarjeta_rfid, usuario, viaje
/// </summary>
public interface IAccesoRepository
{
    /// <summary>
    /// Guarda la lectura de la tarjeta y decide si es PERMITIDO (tarjeta ACTIVA del doctor del viaje)
    /// o DENEGADO. uid debe venir normalizado (hexadecimal en mayúsculas, sin espacios).
    /// </summary>
    Task<AccesoRegistradoDto> RegistrarAsync(int idViaje, string uid);

    /// <summary>Acceso autorizado vigente del viaje: la última lectura PERMITIDO de hace a lo más vigenciaSegundos.</summary>
    Task<EstadoAccesoDto> ObtenerEstadoAsync(int idViaje, int vigenciaSegundos);
}
