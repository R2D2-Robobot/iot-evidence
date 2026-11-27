using WebApiNCapas.Business.Common;
using WebApiNCapas.Entities;
using WebApiNCapas.Entities.Dtos;

namespace WebApiNCapas.Business.Services;

/// <summary>
/// Reglas de negocio de los eventos que reporta el nodo (alarma encendida/apagada, nodo iniciado...).
/// Tablas: evento, actuador
/// </summary>
public interface IEventoService
{
    /// <summary>Registra el evento del NodeMCU y actualiza el estado de los actuadores involucrados.</summary>
    Task<Resultado<EventoRegistradoDto>> RegistrarEventoAsync(RegistrarEventoDto dto);

    Task<Resultado<Evento>> ObtenerPorIdAsync(int idEvento);

    Task<Resultado<IEnumerable<Evento>>> ListarPorViajeAsync(int idViaje, int? limite);
}
