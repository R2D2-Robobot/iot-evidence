using Microsoft.Extensions.Logging;
using WebApiNCapas.Business.Common;
using WebApiNCapas.Business.Context;
using WebApiNCapas.Data.Errors;
using WebApiNCapas.Entities.Dtos;

namespace WebApiNCapas.Business.Services;

/// <summary>
/// Implementación de INodoService. A diferencia de lecturas y eventos, aquí no es error
/// que el nodo esté inactivo o no tenga viaje en curso: solo se informa su estado.
/// Tablas: nodo, sensor, mide, actuador, viaje
/// </summary>
public class NodoService : INodoService
{
    private readonly IContextoNodoResolver _contextoResolver;
    private readonly ILogger<NodoService> _logger;

    public NodoService(IContextoNodoResolver contextoResolver, ILogger<NodoService> logger)
    {
        _contextoResolver = contextoResolver;
        _logger = logger;
    }

    public async Task<Resultado<EstadoNodoDto>> ObtenerEstadoNodoAsync(string mac)
    {
        try
        {
            var contexto = await _contextoResolver.ResolverAsync(mac, paraRegistrarDatos: false);
            if (!contexto.Exito)
            {
                return Resultado<EstadoNodoDto>.FalloDe(contexto);
            }
            var ctx = contexto.Datos!;

            return Resultado<EstadoNodoDto>.Ok(new EstadoNodoDto
            {
                Nodo = ctx.Nodo,
                Sensores = ctx.Sensores
                    .Select(s => new SensorConVariablesDto { Sensor = s, IdsVariables = ctx.VariablesDe(s.IdSensor) })
                    .ToList(),
                Actuadores = ctx.Actuadores,
                ViajeActivo = ctx.ViajeActivo
            });
        }
        catch (ErrorDatosException ex)
        {
            return ErroresDatos.AResultado<EstadoNodoDto>(ex, _logger);
        }
    }
}
