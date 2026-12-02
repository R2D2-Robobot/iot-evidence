using Microsoft.AspNetCore.Mvc;
using WebApiNCapas.Api.Common;
using WebApiNCapas.Business.Services;
using WebApiNCapas.Entities.Dtos;

namespace WebApiNCapas.Api.Controllers;

/// <summary>
/// Acceso a la caja con tarjeta NFC/RFID.
///   N4 (lector): POST api/accesos con el UID de la tarjeta.
///   N5 (al despertar): GET api/nodos/{mac}/acceso para leer isAuthorizedAccess.
/// Tablas: registro_acceso, tarjeta_rfid, usuario, viaje
/// </summary>
[ApiController]
[Route("api/accesos")]
public class AccesosController : ControllerBase
{
    private readonly IAccesoService _accesoService;

    public AccesosController(IAccesoService accesoService)
    {
        _accesoService = accesoService;
    }

    /// <summary>
    /// POST api/accesos — el nodo lector envía { mac, uid }. Responde 201 con
    /// datos.resultado = PERMITIDO o DENEGADO y datos.isAuthorizedAccess.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Registrar([FromBody] RegistrarAccesoDto dto)
        => this.ARespuesta(await _accesoService.RegistrarAccesoAsync(dto), StatusCodes.Status201Created);

    /// <summary>
    /// GET api/nodos/{mac}/acceso — isAuthorizedAccess de la caja del nodo: true durante
    /// un minuto (AccesoAutorizadoSegundos) después de una tarjeta PERMITIDO.
    /// </summary>
    [HttpGet("/api/nodos/{mac}/acceso")]
    public async Task<IActionResult> ObtenerEstado(string mac)
        => this.ARespuesta(await _accesoService.ObtenerEstadoAccesoAsync(mac));
}
