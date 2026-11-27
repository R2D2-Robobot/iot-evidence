using Microsoft.Extensions.Logging;
using WebApiNCapas.Business.Common;
using WebApiNCapas.Business.Constants;
using WebApiNCapas.Data.Repositories;

namespace WebApiNCapas.Business.Context;

/// <summary>
/// Implementación de IContextoNodoResolver: MAC → nodo, viaje en curso, sensores, mide y actuadores.
/// Las ErrorDatosException de los repositorios no se capturan aquí: las maneja el servicio que lo llama.
/// </summary>
public class ContextoNodoResolver : IContextoNodoResolver
{
    private readonly INodoRepository _nodoRepository;
    private readonly IActuadorRepository _actuadorRepository;
    private readonly ILogger<ContextoNodoResolver> _logger;

    public ContextoNodoResolver(
        INodoRepository nodoRepository,
        IActuadorRepository actuadorRepository,
        ILogger<ContextoNodoResolver> logger)
    {
        _nodoRepository = nodoRepository;
        _actuadorRepository = actuadorRepository;
        _logger = logger;
    }

    public async Task<Resultado<ContextoNodo>> ResolverAsync(string mac, bool paraRegistrarDatos = true)
    {
        // 1. MAC con formato válido
        var macNormalizada = NormalizarMac(mac);
        if (macNormalizada is null)
        {
            return Resultado<ContextoNodo>.Fallo(TipoError.Validacion,
                "La MAC no tiene un formato válido (ejemplo: AA:BB:CC:DD:EE:FF).");
        }

        // 2. El nodo existe
        var nodo = await _nodoRepository.ObtenerPorMacAsync(macNormalizada);
        if (nodo is null)
        {
            _logger.LogWarning("Petición de un nodo no registrado: {Mac}", macNormalizada);
            return Resultado<ContextoNodo>.Fallo(TipoError.NoEncontrado,
                $"No hay ningún nodo registrado con la MAC {macNormalizada}.");
        }

        // 3. El nodo está activo (solo se exige al registrar datos)
        if (paraRegistrarDatos && !Catalogos.Comparador.Equals(nodo.EstadoNodo, Catalogos.EstadoActivo))
        {
            _logger.LogWarning("Nodo {IdNodo} no activo (estado: {Estado})", nodo.IdNodo, nodo.EstadoNodo);
            return Resultado<ContextoNodo>.Fallo(TipoError.Conflicto,
                $"El nodo {nodo.IdNodo} no está ACTIVO (estado actual: {nodo.EstadoNodo ?? "sin estado"}).");
        }

        // 4. Viaje en curso de la caja del nodo
        var viaje = await _nodoRepository.ObtenerViajeActivoAsync(nodo.IdNodo);
        if (viaje is null && paraRegistrarDatos)
        {
            _logger.LogWarning("Nodo {IdNodo}: no hay viaje EN_CURSO para la caja {IdCaja}", nodo.IdNodo, nodo.IdCaja);
            return Resultado<ContextoNodo>.Fallo(TipoError.Conflicto,
                $"No hay un viaje EN_CURSO para la caja {nodo.IdCaja} del nodo {nodo.IdNodo}.");
        }

        // 5-7. Sensores, variables que miden y actuadores
        var sensores = await _nodoRepository.ListarSensoresAsync(nodo.IdNodo);
        var sensorVariables = await _nodoRepository.ListarSensorVariableAsync(nodo.IdNodo);
        var actuadores = await _actuadorRepository.ListarPorNodoAsync(nodo.IdNodo);

        return Resultado<ContextoNodo>.Ok(new ContextoNodo
        {
            Nodo = nodo,
            ViajeActivo = viaje,
            Sensores = sensores.ToList(),
            SensorVariables = sensorVariables.ToList(),
            Actuadores = actuadores.ToList()
        });
    }

    /// <summary>
    /// Convierte cualquier formato de MAC al que guarda la base de datos: "AA:BB:CC:DD:EE:FF".
    /// Acepta ':' o '-' como separador, o ninguno. Devuelve null si no son 12 dígitos hexadecimales.
    /// </summary>
    public static string? NormalizarMac(string? mac)
    {
        if (string.IsNullOrWhiteSpace(mac))
        {
            return null;
        }

        var hex = new string(mac.Where(c => c != ':' && c != '-' && !char.IsWhiteSpace(c)).ToArray()).ToUpperInvariant();
        if (hex.Length != 12 || !hex.All(Uri.IsHexDigit))
        {
            return null;
        }

        return string.Join(":", Enumerable.Range(0, 6).Select(i => hex.Substring(i * 2, 2)));
    }
}
