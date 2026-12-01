using WebApiNCapas.Entities;
using WebApiNCapas.Entities.Dtos;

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

    /// <summary>
    /// Problema de temperatura del viaje con la última lectura de cada sensor de temperatura.
    /// minimoPorDefecto y maximoPorDefecto se usan si las vacunas del viaje no tienen rango.
    /// </summary>
    Task<EstadoTemperaturaDto> ObtenerEstadoTemperaturaAsync(int idViaje, decimal minimoPorDefecto,
        decimal maximoPorDefecto, int vigenciaMinutos);
}
