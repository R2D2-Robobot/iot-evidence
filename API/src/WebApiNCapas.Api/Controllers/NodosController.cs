using Microsoft.AspNetCore.Mvc;
using WebApiNCapas.Api.Common;
using WebApiNCapas.Business.Services;

namespace WebApiNCapas.Api.Controllers;

/// <summary>
/// Consulta del estado de un nodo: sensores, actuadores y viaje en curso. Útil para verificar el registro.
/// Tablas: nodo, sensor, mide, actuador, viaje
/// </summary>
[ApiController]
[Route("api/nodos")]
public class NodosController : ControllerBase
{
    private readonly INodoService _nodoService;

    public NodosController(INodoService nodoService)
    {
        _nodoService = nodoService;
    }

    /// <summary>GET api/nodos/{mac} — la MAC puede ir con ':' o '-' (AA:BB:CC:DD:EE:FF o AA-BB-CC-DD-EE-FF).</summary>
    [HttpGet("{mac}")]
    public async Task<IActionResult> ObtenerEstado(string mac)
        => this.ARespuesta(await _nodoService.ObtenerEstadoNodoAsync(mac));
}
