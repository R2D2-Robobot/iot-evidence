using WebApiNCapas.Business.Common;
using WebApiNCapas.Entities.Dtos;

namespace WebApiNCapas.Business.Services;

/// <summary>
/// Acceso a la caja con tarjeta NFC/RFID: N4 registra la lectura de la tarjeta y N5 consulta
/// si hay un acceso autorizado vigente (isAuthorizedAccess) cuando detecta la apertura.
/// Tablas: registro_acceso, tarjeta_rfid, usuario, viaje
/// </summary>
public interface IAccesoService
{
    /// <summary>
    /// Registra la lectura de una tarjeta en el viaje en curso del nodo lector.
    /// Un DENEGADO también es un registro exitoso: el resultado va en los datos.
    /// </summary>
    Task<Resultado<AccesoRegistradoDto>> RegistrarAccesoAsync(RegistrarAccesoDto dto);

    /// <summary>
    /// isAuthorizedAccess de la caja del nodo: true durante AccesoAutorizadoSegundos
    /// después de la última tarjeta PERMITIDO del viaje en curso.
    /// </summary>
    Task<Resultado<EstadoAccesoDto>> ObtenerEstadoAccesoAsync(string mac);
}
