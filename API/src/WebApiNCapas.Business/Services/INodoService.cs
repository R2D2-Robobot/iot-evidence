using WebApiNCapas.Business.Common;
using WebApiNCapas.Entities.Dtos;

namespace WebApiNCapas.Business.Services;

/// <summary>
/// Consulta del estado completo de un nodo, para verificar su registro y depurar.
/// Tablas: nodo, sensor, mide, actuador, viaje
/// </summary>
public interface INodoService
{
    Task<Resultado<EstadoNodoDto>> ObtenerEstadoNodoAsync(string mac);
}
