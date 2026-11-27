using Microsoft.AspNetCore.Mvc;
using WebApiNCapas.Api.Common;
using WebApiNCapas.Business.Services;
using WebApiNCapas.Entities.Dtos;

namespace WebApiNCapas.Api.Controllers;

/// <summary>
/// Endpoints de lecturas de sensores. El NodeMCU usa POST; los GET son para consulta.
/// Tabla: lectura
/// </summary>
[ApiController]
[Route("api/lecturas")]
public class LecturasController : ControllerBase
{
    private readonly ILecturaService _lecturaService;

    public LecturasController(ILecturaService lecturaService)
    {
        _lecturaService = lecturaService;
    }

    /// <summary>POST api/lecturas — el nodo envía { mac, tipoSensor, valor }.</summary>
    [HttpPost]
    public async Task<IActionResult> Registrar([FromBody] RegistrarLecturaDto dto)
        => this.ARespuesta(await _lecturaService.RegistrarLecturaAsync(dto), StatusCodes.Status201Created);

    /// <summary>GET api/lecturas/{id}</summary>
    [HttpGet("{id:int}")]
    public async Task<IActionResult> ObtenerPorId(int id)
        => this.ARespuesta(await _lecturaService.ObtenerPorIdAsync(id));

    /// <summary>GET api/viajes/{idViaje}/lecturas?limite=100 — de la más reciente a la más antigua.</summary>
    [HttpGet("/api/viajes/{idViaje:int}/lecturas")]
    public async Task<IActionResult> ListarPorViaje(int idViaje, [FromQuery] int? limite)
        => this.ARespuesta(await _lecturaService.ListarPorViajeAsync(idViaje, limite));
}
