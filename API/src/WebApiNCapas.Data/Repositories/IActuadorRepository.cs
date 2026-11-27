using WebApiNCapas.Entities;

namespace WebApiNCapas.Data.Repositories;

/// <summary>
/// Acceso a datos de los actuadores (LED, buzzer).
/// Tabla: actuador
/// </summary>
public interface IActuadorRepository
{
    Task<IEnumerable<Actuador>> ListarPorNodoAsync(int idNodo);
    Task<Actuador?> ObtenerPorIdAsync(int idActuador);
    Task<bool> ActualizarEstadoAsync(int idActuador, string estado);
}
