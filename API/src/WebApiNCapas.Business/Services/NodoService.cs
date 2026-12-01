using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WebApiNCapas.Business.Common;
using WebApiNCapas.Business.Configuration;
using WebApiNCapas.Business.Context;
using WebApiNCapas.Data.Errors;
using WebApiNCapas.Data.Repositories;
using WebApiNCapas.Entities.Dtos;

namespace WebApiNCapas.Business.Services;

/// <summary>
/// Implementación de INodoService. En el estado del nodo no es error que el nodo esté
/// inactivo o no tenga viaje en curso: solo se informa. El problema de temperatura sí
/// necesita un viaje en curso, porque se calcula con las lecturas de ese viaje.
/// Tablas: nodo, sensor, mide, actuador, viaje, lectura, lote, vacuna
/// </summary>
public class NodoService : INodoService
{
    private readonly IContextoNodoResolver _contextoResolver;
    private readonly ILecturaRepository _lecturaRepository;
    private readonly ReglasNegocioOptions _reglas;
    private readonly ILogger<NodoService> _logger;

    public NodoService(
        IContextoNodoResolver contextoResolver,
        ILecturaRepository lecturaRepository,
        IOptions<ReglasNegocioOptions> reglas,
        ILogger<NodoService> logger)
    {
        _contextoResolver = contextoResolver;
        _lecturaRepository = lecturaRepository;
        _reglas = reglas.Value;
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

    public async Task<Resultado<EstadoTemperaturaDto>> ObtenerEstadoTemperaturaAsync(string mac)
    {
        try
        {
            // 1. Nodo registrado, ACTIVO y con viaje EN_CURSO
            var contexto = await _contextoResolver.ResolverAsync(mac);
            if (!contexto.Exito)
            {
                return Resultado<EstadoTemperaturaDto>.FalloDe(contexto);
            }

            // 2. La rutina SQL combina todos los sensores de temperatura del viaje
            var estado = await _lecturaRepository.ObtenerEstadoTemperaturaAsync(
                contexto.Datos!.ViajeActivo!.IdViaje,
                _reglas.TemperaturaMinima,
                _reglas.TemperaturaMaxima,
                _reglas.TemperaturaVigenciaMinutos);

            return Resultado<EstadoTemperaturaDto>.Ok(estado, $"Temperatura: {estado.Problema}");
        }
        catch (ErrorDatosException ex)
        {
            return ErroresDatos.AResultado<EstadoTemperaturaDto>(ex, _logger);
        }
    }
}
