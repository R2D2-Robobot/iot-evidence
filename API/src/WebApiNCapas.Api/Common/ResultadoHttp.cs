using Microsoft.AspNetCore.Mvc;
using WebApiNCapas.Business.Common;
using WebApiNCapas.Entities;

namespace WebApiNCapas.Api.Common;

/// <summary>
/// Convierte el Resultado de la capa Business en una respuesta HTTP con el formato ApiResponse.
/// Validacion = 400, NoEncontrado = 404, Conflicto = 409, NoDisponible = 503, ErrorInterno = 500.
/// </summary>
public static class ResultadoHttp
{
    public static IActionResult ARespuesta<T>(this ControllerBase controller, Resultado<T> resultado, int codigoExito = StatusCodes.Status200OK)
    {
        if (resultado.Exito)
        {
            return controller.StatusCode(codigoExito, ApiResponse<T>.Ok(resultado.Datos!, resultado.Mensaje));
        }

        var codigo = resultado.Error switch
        {
            TipoError.Validacion => StatusCodes.Status400BadRequest,
            TipoError.NoEncontrado => StatusCodes.Status404NotFound,
            TipoError.Conflicto => StatusCodes.Status409Conflict,
            TipoError.NoDisponible => StatusCodes.Status503ServiceUnavailable,
            _ => StatusCodes.Status500InternalServerError
        };

        return controller.StatusCode(codigo, ApiResponse<T>.Error(resultado.Mensaje));
    }
}
