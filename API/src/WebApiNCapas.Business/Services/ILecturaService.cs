using WebApiNCapas.Business.Common;
using WebApiNCapas.Entities;
using WebApiNCapas.Entities.Dtos;

namespace WebApiNCapas.Business.Services;

/// <summary>
/// Reglas de negocio de las lecturas de sensores.
/// Tabla: lectura
/// </summary>
public interface ILecturaService
{
    /// <summary>Registra la lectura que envía el NodeMCU (MAC + tipo de sensor + valor).</summary>
    Task<Resultado<LecturaRegistradaDto>> RegistrarLecturaAsync(RegistrarLecturaDto dto);

    Task<Resultado<Lectura>> ObtenerPorIdAsync(int idLectura);

    Task<Resultado<IEnumerable<Lectura>>> ListarPorViajeAsync(int idViaje, int? limite);
}
