using WebApiNCapas.Entities;

namespace WebApiNCapas.Data.Repositories;

/// <summary>
/// Acceso a datos de los eventos de los nodos (alertas, activación de actuadores).
/// Tabla: evento
/// </summary>
public interface IEventoRepository
{
    Task<int> InsertarAsync(Evento evento);
    Task<Evento?> ObtenerPorIdAsync(int idEvento);
    Task<IEnumerable<Evento>> ListarPorViajeAsync(int idViaje, int? limite = null);
}
