using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WebApiNCapas.Business.Common;
using WebApiNCapas.Business.Configuration;
using WebApiNCapas.Business.Constants;
using WebApiNCapas.Business.Context;
using WebApiNCapas.Data.Errors;
using WebApiNCapas.Data.Repositories;
using WebApiNCapas.Entities;
using WebApiNCapas.Entities.Dtos;

namespace WebApiNCapas.Business.Services;

/// <summary>
/// Implementación de ILecturaService: convierte la lectura simple del NodeMCU en un registro
/// completo (sensor, variable, viaje, estado) y valida el valor según el tipo de sensor.
/// Tabla: lectura
/// </summary>
public class LecturaService : ILecturaService
{
    private readonly IContextoNodoResolver _contextoResolver;
    private readonly ILecturaRepository _lecturaRepository;
    private readonly ReglasNegocioOptions _reglas;
    private readonly ILogger<LecturaService> _logger;

    public LecturaService(
        IContextoNodoResolver contextoResolver,
        ILecturaRepository lecturaRepository,
        IOptions<ReglasNegocioOptions> reglas,
        ILogger<LecturaService> logger)
    {
        _contextoResolver = contextoResolver;
        _lecturaRepository = lecturaRepository;
        _reglas = reglas.Value;
        _logger = logger;
    }

    public async Task<Resultado<LecturaRegistradaDto>> RegistrarLecturaAsync(RegistrarLecturaDto dto)
    {
        // 1. Datos básicos
        if (string.IsNullOrWhiteSpace(dto.Mac) || string.IsNullOrWhiteSpace(dto.TipoSensor) || dto.Valor is null)
        {
            return Resultado<LecturaRegistradaDto>.Fallo(TipoError.Validacion,
                "Se requieren 'mac', 'tipoSensor' y 'valor'.");
        }

        // 2. Tipo de sensor conocido
        if (!Catalogos.TiposSensor.Todos.Contains(dto.TipoSensor))
        {
            return Resultado<LecturaRegistradaDto>.Fallo(TipoError.Validacion,
                $"Tipo de sensor desconocido: '{dto.TipoSensor}'. Valores permitidos: {string.Join(", ", Catalogos.TiposSensor.Todos)}.");
        }

        // 7 (antes de consultar la base de datos). Valor válido para ese tipo de sensor
        var valor = dto.Valor.Value;
        var errorValor = ValidarValor(dto.TipoSensor, valor);
        if (errorValor is not null)
        {
            return Resultado<LecturaRegistradaDto>.Fallo(TipoError.Validacion, errorValor);
        }

        try
        {
            // 3. Contexto del nodo (nodo activo + viaje en curso)
            var contexto = await _contextoResolver.ResolverAsync(dto.Mac);
            if (!contexto.Exito)
            {
                return Resultado<LecturaRegistradaDto>.FalloDe(contexto);
            }
            var ctx = contexto.Datos!;

            // 4. El nodo tiene un sensor de ese tipo
            var sensor = ctx.BuscarSensor(dto.TipoSensor);
            if (sensor is null)
            {
                return Resultado<LecturaRegistradaDto>.Fallo(TipoError.NoEncontrado,
                    $"El nodo {ctx.Nodo.IdNodo} no tiene un sensor de tipo {dto.TipoSensor.ToUpperInvariant()}.");
            }

            // 5. El sensor está activo
            if (!Catalogos.Comparador.Equals(sensor.EstadoSensor, Catalogos.EstadoActivo))
            {
                _logger.LogWarning("Sensor {IdSensor} no activo (estado: {Estado})", sensor.IdSensor, sensor.EstadoSensor);
                return Resultado<LecturaRegistradaDto>.Fallo(TipoError.Conflicto,
                    $"El sensor {sensor.IdSensor} no está ACTIVO (estado actual: {sensor.EstadoSensor ?? "sin estado"}).");
            }

            // 6. Variable que mide el sensor (exactamente una por ahora)
            var variables = ctx.VariablesDe(sensor.IdSensor);
            if (variables.Count == 0)
            {
                return Resultado<LecturaRegistradaDto>.Fallo(TipoError.Conflicto,
                    $"El sensor {sensor.IdSensor} no tiene ninguna variable asignada en la tabla mide.");
            }
            if (variables.Count > 1)
            {
                return Resultado<LecturaRegistradaDto>.Fallo(TipoError.Conflicto,
                    $"El sensor {sensor.IdSensor} mide varias variables; todavía no se soporta elegir cuál.");
            }

            // 8. Estado de la lectura y 9. guardado (la hora la pone el servidor)
            var lectura = new Lectura
            {
                Valor = valor,
                EstadoLectura = DeterminarEstado(dto.TipoSensor, valor),
                IdSensor = sensor.IdSensor,
                IdVariable = variables[0],
                IdViaje = ctx.ViajeActivo!.IdViaje
            };
            lectura.IdLectura = await _lecturaRepository.InsertarAsync(lectura);

            if (lectura.EstadoLectura == Catalogos.EstadosLectura.Alerta)
            {
                _logger.LogInformation("Lectura en ALERTA: sensor {TipoSensor} = {Valor}, viaje {IdViaje}",
                    dto.TipoSensor.ToUpperInvariant(), valor, lectura.IdViaje);
            }

            // 10. Respuesta
            return Resultado<LecturaRegistradaDto>.Ok(new LecturaRegistradaDto
            {
                IdLectura = lectura.IdLectura,
                IdViaje = lectura.IdViaje,
                IdSensor = lectura.IdSensor,
                IdVariable = lectura.IdVariable,
                Valor = lectura.Valor,
                EstadoLectura = lectura.EstadoLectura
            }, "Lectura registrada");
        }
        catch (ErrorDatosException ex)
        {
            return ErroresDatos.AResultado<LecturaRegistradaDto>(ex, _logger);
        }
    }

    public async Task<Resultado<Lectura>> ObtenerPorIdAsync(int idLectura)
    {
        try
        {
            var lectura = await _lecturaRepository.ObtenerPorIdAsync(idLectura);
            return lectura is null
                ? Resultado<Lectura>.Fallo(TipoError.NoEncontrado, $"No existe la lectura {idLectura}.")
                : Resultado<Lectura>.Ok(lectura);
        }
        catch (ErrorDatosException ex)
        {
            return ErroresDatos.AResultado<Lectura>(ex, _logger);
        }
    }

    public async Task<Resultado<IEnumerable<Lectura>>> ListarPorViajeAsync(int idViaje, int? limite)
    {
        var limiteValido = LimiteListado.Resolver(limite, _reglas);
        if (!limiteValido.Exito)
        {
            return Resultado<IEnumerable<Lectura>>.FalloDe(limiteValido);
        }

        try
        {
            var lecturas = await _lecturaRepository.ListarPorViajeAsync(idViaje, limiteValido.Datos);
            return Resultado<IEnumerable<Lectura>>.Ok(lecturas);
        }
        catch (ErrorDatosException ex)
        {
            return ErroresDatos.AResultado<IEnumerable<Lectura>>(ex, _logger);
        }
    }

    /// <summary>
    /// Valida el valor según el tipo de sensor. Devuelve el mensaje de error, o null si es válido.
    /// MOVIMIENTO (PIR): solo 0 o 1. LUZ (LDR): de 0 a RangoLuzMaximo.
    /// </summary>
    private string? ValidarValor(string tipoSensor, decimal valor)
    {
        if (Catalogos.Comparador.Equals(tipoSensor, Catalogos.TiposSensor.Movimiento))
        {
            return valor is 0 or 1 ? null : "El sensor MOVIMIENTO (PIR) solo acepta 0 o 1.";
        }

        if (Catalogos.Comparador.Equals(tipoSensor, Catalogos.TiposSensor.Luz))
        {
            return valor >= 0 && valor <= _reglas.RangoLuzMaximo
                ? null
                : $"El sensor LUZ acepta valores de 0 a {_reglas.RangoLuzMaximo}.";
        }

        return null;
    }

    /// <summary>
    /// Decide el estado de la lectura. MOVIMIENTO: 1 = ALERTA. LUZ: igual o mayor al umbral = ALERTA.
    /// Marcar ALERTA no crea eventos ni enciende actuadores: eso lo decide y lo reporta el nodo.
    /// </summary>
    private string DeterminarEstado(string tipoSensor, decimal valor)
    {
        if (Catalogos.Comparador.Equals(tipoSensor, Catalogos.TiposSensor.Movimiento))
        {
            return valor == 1 ? Catalogos.EstadosLectura.Alerta : Catalogos.EstadosLectura.Normal;
        }

        if (Catalogos.Comparador.Equals(tipoSensor, Catalogos.TiposSensor.Luz))
        {
            return valor >= _reglas.UmbralLuzAlerta ? Catalogos.EstadosLectura.Alerta : Catalogos.EstadosLectura.Normal;
        }

        return Catalogos.EstadosLectura.Normal;
    }
}
