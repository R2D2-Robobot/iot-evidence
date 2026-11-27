using Microsoft.AspNetCore.Mvc;
using WebApiNCapas.Api.Common;
using WebApiNCapas.Business.Services;
using WebApiNCapas.Entities.Dtos;

namespace WebApiNCapas.Api.Controllers;

/// <summary>
/// Endpoints de eventos. El NodeMCU usa POST para reportar lo que hizo (encender/apagar LED y buzzer).
/// Tablas: evento, actuador
/// </summary>
[ApiController]
[Route("api/eventos")]
public class EventosController : ControllerBase
{
    private readonly IEventoService _eventoService;

    public EventosController(IEventoService eventoService)
    {
        _eventoService = eventoService;
    }

    /// <summary>POST api/eventos — el nodo envía { mac, tipoEvento, accion, actuadores, descripcion, motivo }.</summary>
    [HttpPost]
    public async Task<IActionResult> Registrar([FromBody] RegistrarEventoDto dto)
        => this.ARespuesta(await _eventoService.RegistrarEventoAsync(dto), StatusCodes.Status201Created);

    /// <summary>GET api/eventos/{id}</summary>
    [HttpGet("{id:int}")]
    public async Task<IActionResult> ObtenerPorId(int id)
        => this.ARespuesta(await _eventoService.ObtenerPorIdAsync(id));

    /// <summary>GET api/viajes/{idViaje}/eventos?limite=100 — del más reciente al más antiguo.</summary>
    [HttpGet("/api/viajes/{idViaje:int}/eventos")]
    public async Task<IActionResult> ListarPorViaje(int idViaje, [FromQuery] int? limite)
        => this.ARespuesta(await _eventoService.ListarPorViajeAsync(idViaje, limite));
}
