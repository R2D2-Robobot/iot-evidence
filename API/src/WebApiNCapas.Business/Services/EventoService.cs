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
/// Implementación de IEventoService. El nodo decide y ejecuta la alarma (LED, buzzer);
/// este servicio solo la registra: un evento por actuador, y actualiza estado_actual de cada uno.
/// Tablas: evento, actuador
/// </summary>
public class EventoService : IEventoService
{
    private readonly IContextoNodoResolver _contextoResolver;
    private readonly IEventoRepository _eventoRepository;
    private readonly IActuadorRepository _actuadorRepository;
    private readonly ReglasNegocioOptions _reglas;
    private readonly ILogger<EventoService> _logger;

    public EventoService(
        IContextoNodoResolver contextoResolver,
        IEventoRepository eventoRepository,
        IActuadorRepository actuadorRepository,
        IOptions<ReglasNegocioOptions> reglas,
        ILogger<EventoService> logger)
    {
        _contextoResolver = contextoResolver;
        _eventoRepository = eventoRepository;
        _actuadorRepository = actuadorRepository;
        _reglas = reglas.Value;
        _logger = logger;
    }

    public async Task<Resultado<EventoRegistradoDto>> RegistrarEventoAsync(RegistrarEventoDto dto)
    {
        // 1. Datos básicos
        if (string.IsNullOrWhiteSpace(dto.Mac) || string.IsNullOrWhiteSpace(dto.TipoEvento))
        {
            return Resultado<EventoRegistradoDto>.Fallo(TipoError.Validacion, "Se requieren 'mac' y 'tipoEvento'.");
        }

        // 2. Tipo de evento conocido
        if (!Catalogos.TiposEvento.Todos.Contains(dto.TipoEvento))
        {
            return Resultado<EventoRegistradoDto>.Fallo(TipoError.Validacion,
                $"Tipo de evento desconocido: '{dto.TipoEvento}'. Valores permitidos: {string.Join(", ", Catalogos.TiposEvento.Todos)}.");
        }

        // 3. Actuadores de tipo conocido; acción obligatoria si hay actuadores, y siempre ENCENDER o APAGAR si se envía
        var nombresActuadores = dto.Actuadores
            .Where(a => !string.IsNullOrWhiteSpace(a))
            .Distinct(Catalogos.Comparador)
            .ToList();

        var desconocido = nombresActuadores.FirstOrDefault(a => !Catalogos.TiposActuador.Todos.Contains(a));
        if (desconocido is not null)
        {
            return Resultado<EventoRegistradoDto>.Fallo(TipoError.Validacion,
                $"Tipo de actuador desconocido: '{desconocido}'. Valores permitidos: {string.Join(", ", Catalogos.TiposActuador.Todos)}.");
        }

        string? estadoResultante = null;
        if (!string.IsNullOrWhiteSpace(dto.Accion))
        {
            if (!Catalogos.Acciones.EstadoResultante.TryGetValue(dto.Accion, out estadoResultante))
            {
                return Resultado<EventoRegistradoDto>.Fallo(TipoError.Validacion,
                    $"Acción desconocida: '{dto.Accion}'. Valores permitidos: {Catalogos.Acciones.Encender}, {Catalogos.Acciones.Apagar}.");
            }
        }
        else if (nombresActuadores.Count > 0)
        {
            return Resultado<EventoRegistradoDto>.Fallo(TipoError.Validacion,
                "Si se envían 'actuadores', 'accion' es obligatoria (ENCENDER o APAGAR).");
        }

        try
        {
            // 4. Contexto del nodo (nodo activo + viaje en curso)
            var contexto = await _contextoResolver.ResolverAsync(dto.Mac);
            if (!contexto.Exito)
            {
                return Resultado<EventoRegistradoDto>.FalloDe(contexto);
            }
            var ctx = contexto.Datos!;

            // 5. Cada actuador existe en el nodo
            var actuadores = new List<Actuador>();
            foreach (var nombre in nombresActuadores)
            {
                var actuador = ctx.BuscarActuador(nombre);
                if (actuador is null)
                {
                    return Resultado<EventoRegistradoDto>.Fallo(TipoError.NoEncontrado,
                        $"El nodo {ctx.Nodo.IdNodo} no tiene un actuador de tipo {nombre.ToUpperInvariant()}.");
                }
                actuadores.Add(actuador);
            }

            var respuesta = new EventoRegistradoDto { IdViaje = ctx.ViajeActivo!.IdViaje };
            var accion = dto.Accion?.ToUpperInvariant();

            // 6. Guardar eventos: uno sin actuador, o uno por cada actuador
            if (actuadores.Count == 0)
            {
                respuesta.IdsEventos.Add(await _eventoRepository.InsertarAsync(CrearEvento(dto, accion, ctx, null)));
            }
            else
            {
                foreach (var actuador in actuadores)
                {
                    respuesta.IdsEventos.Add(await _eventoRepository.InsertarAsync(CrearEvento(dto, accion, ctx, actuador.IdActuador)));

                    // 7. Actualizar el estado del actuador (ENCENDIDO / APAGADO)
                    await _actuadorRepository.ActualizarEstadoAsync(actuador.IdActuador, estadoResultante!);
                    respuesta.EstadosActuadores[actuador.TipoActuador ?? $"actuador_{actuador.IdActuador}"] = estadoResultante!;
                }
            }

            _logger.LogInformation("Evento {TipoEvento} registrado en viaje {IdViaje}. Actuadores: {Actuadores}",
                dto.TipoEvento.ToUpperInvariant(), respuesta.IdViaje,
                respuesta.EstadosActuadores.Count == 0 ? "ninguno" : string.Join(", ", respuesta.EstadosActuadores.Select(e => $"{e.Key}={e.Value}")));

            // 8. Respuesta
            return Resultado<EventoRegistradoDto>.Ok(respuesta, "Evento registrado");
        }
        catch (ErrorDatosException ex)
        {
            return ErroresDatos.AResultado<EventoRegistradoDto>(ex, _logger);
        }
    }

    public async Task<Resultado<Evento>> ObtenerPorIdAsync(int idEvento)
    {
        try
        {
            var evento = await _eventoRepository.ObtenerPorIdAsync(idEvento);
            return evento is null
                ? Resultado<Evento>.Fallo(TipoError.NoEncontrado, $"No existe el evento {idEvento}.")
                : Resultado<Evento>.Ok(evento);
        }
        catch (ErrorDatosException ex)
        {
            return ErroresDatos.AResultado<Evento>(ex, _logger);
        }
    }

    public async Task<Resultado<IEnumerable<Evento>>> ListarPorViajeAsync(int idViaje, int? limite)
    {
        var limiteValido = LimiteListado.Resolver(limite, _reglas);
        if (!limiteValido.Exito)
        {
            return Resultado<IEnumerable<Evento>>.FalloDe(limiteValido);
        }

        try
        {
            var eventos = await _eventoRepository.ListarPorViajeAsync(idViaje, limiteValido.Datos);
            return Resultado<IEnumerable<Evento>>.Ok(eventos);
        }
        catch (ErrorDatosException ex)
        {
            return ErroresDatos.AResultado<IEnumerable<Evento>>(ex, _logger);
        }
    }

    /// <summary>Arma el registro de evento. La fecha queda sin asignar para que MySQL use la hora del servidor.</summary>
    private static Evento CrearEvento(RegistrarEventoDto dto, string? accion, ContextoNodo ctx, int? idActuador) => new()
    {
        TipoEvento = dto.TipoEvento.ToUpperInvariant(),
        DescEvento = dto.Descripcion,
        Accion = accion,
        Motivo = dto.Motivo,
        IdViaje = ctx.ViajeActivo!.IdViaje,
        IdNodo = ctx.Nodo.IdNodo,
        IdActuador = idActuador
    };
}
