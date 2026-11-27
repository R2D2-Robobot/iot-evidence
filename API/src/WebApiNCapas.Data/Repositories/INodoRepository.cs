using WebApiNCapas.Entities;

namespace WebApiNCapas.Data.Repositories;

/// <summary>
/// Acceso a datos del nodo IoT y de lo que está instalado en él (sensores, viaje activo).
/// Tablas: nodo, sensor, mide, viaje
/// </summary>
public interface INodoRepository
{
    Task<Nodo?> ObtenerPorMacAsync(string direccionMac);
    Task<IEnumerable<Sensor>> ListarSensoresAsync(int idNodo);
    Task<IEnumerable<Mide>> ListarSensorVariableAsync(int idNodo);
    Task<Viaje?> ObtenerViajeActivoAsync(int idNodo);
}
