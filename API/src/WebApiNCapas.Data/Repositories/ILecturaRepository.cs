using WebApiNCapas.Entities;

namespace WebApiNCapas.Data.Repositories;

/// <summary>
/// Acceso a datos de las lecturas de los sensores.
/// Tabla: lectura
/// </summary>
public interface ILecturaRepository
{
    Task<int> InsertarAsync(Lectura lectura);
    Task<Lectura?> ObtenerPorIdAsync(int idLectura);
    Task<IEnumerable<Lectura>> ListarPorViajeAsync(int idViaje, int? limite = null);
}
