using Microsoft.AspNetCore.Mvc;
using WebApiNCapas.Api.Common;
using WebApiNCapas.Business.Services;

namespace WebApiNCapas.Api.Controllers;

/// <summary>
/// Consultas de un nodo: su estado (sensores, actuadores y viaje en curso) y el problema
/// de temperatura de su caja.
/// Tablas: nodo, sensor, mide, actuador, viaje, lectura, lote, vacuna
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

    /// <summary>
    /// GET api/nodos/{mac}/temperatura — problema de temperatura de la caja del nodo
    /// (ALTA, BAJA, NORMAL o SIN_DATOS) con la última lectura de cada sensor de temperatura
    /// del viaje en curso. Lo consulta N1 para decidir si enciende el ventilador.
    /// </summary>
    [HttpGet("{mac}/temperatura")]
    public async Task<IActionResult> ObtenerEstadoTemperatura(string mac)
        => this.ARespuesta(await _nodoService.ObtenerEstadoTemperaturaAsync(mac));
}
