using WebApiNCapas.Business.Common;
using WebApiNCapas.Entities.Dtos;

namespace WebApiNCapas.Business.Services;

/// <summary>
/// Consultas sobre un nodo: su estado completo y el problema de temperatura de su caja.
/// Tablas: nodo, sensor, mide, actuador, viaje, lectura, lote, vacuna
/// </summary>
public interface INodoService
{
    Task<Resultado<EstadoNodoDto>> ObtenerEstadoNodoAsync(string mac);

    /// <summary>
    /// Problema de temperatura de la caja del nodo (ALTA, BAJA, NORMAL o SIN_DATOS),
    /// combinando la última lectura de todos los sensores de temperatura del viaje en curso.
    /// </summary>
    Task<Resultado<EstadoTemperaturaDto>> ObtenerEstadoTemperaturaAsync(string mac);
}
