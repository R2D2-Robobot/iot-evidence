using System.Text.RegularExpressions;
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
/// Implementación de IAccesoService. La regla de autorización (tarjeta ACTIVA de un usuario DOCTOR)
/// y la duración de isAuthorizedAccess se resuelven en SQL (sp_access_register y
/// sp_access_status_by_trip), con la hora del servidor de MySQL.
/// isAuthorizedAccess no se guarda en memoria: sale de registro_acceso, así que sobrevive a
/// un reinicio de la API y es el mismo para todos los nodos de la caja.
/// Tablas: registro_acceso, tarjeta_rfid, usuario, viaje
/// </summary>
public partial class AccesoService : IAccesoService
{
    public const string Permitido = "PERMITIDO";

    private readonly IContextoNodoResolver _contextoResolver;
    private readonly IAccesoRepository _accesoRepository;
    private readonly ReglasNegocioOptions _reglas;
    private readonly ILogger<AccesoService> _logger;

    public AccesoService(
        IContextoNodoResolver contextoResolver,
        IAccesoRepository accesoRepository,
        IOptions<ReglasNegocioOptions> reglas,
        ILogger<AccesoService> logger)
    {
        _contextoResolver = contextoResolver;
        _accesoRepository = accesoRepository;
        _reglas = reglas.Value;
        _logger = logger;
    }

    /// <summary>UID de 4, 7 o 10 bytes (8, 14 o 20 caracteres hexadecimales).</summary>
    [GeneratedRegex("^[0-9A-F]{8,20}$")]
    private static partial Regex UidValido();

    /// <summary>"79 24 32 a5", "79:24:32:A5" y "79-24-32-a5" quedan como "792432A5".</summary>
    public static string NormalizarUid(string uid) =>
        new string(uid.Where(c => c is not (' ' or ':' or '-')).ToArray()).Trim().ToUpperInvariant();

    public async Task<Resultado<AccesoRegistradoDto>> RegistrarAccesoAsync(RegistrarAccesoDto dto)
    {
        // 1. Datos básicos y formato del UID (antes de consultar la base de datos)
        if (string.IsNullOrWhiteSpace(dto.Mac) || string.IsNullOrWhiteSpace(dto.Uid))
        {
            return Resultado<AccesoRegistradoDto>.Fallo(TipoError.Validacion, "Se requieren 'mac' y 'uid'.");
        }

        var uid = NormalizarUid(dto.Uid);
        if (!UidValido().IsMatch(uid))
        {
            return Resultado<AccesoRegistradoDto>.Fallo(TipoError.Validacion,
                $"UID no válido: '{dto.Uid}'. Debe ser hexadecimal de 8 a 20 caracteres (por ejemplo 792432A5).");
        }

        try
        {
            // 2. Nodo lector registrado, ACTIVO y con viaje EN_CURSO
            var contexto = await _contextoResolver.ResolverAsync(dto.Mac);
            if (!contexto.Exito)
            {
                return Resultado<AccesoRegistradoDto>.FalloDe(contexto);
            }

            // 3. La rutina SQL decide PERMITIDO / DENEGADO y guarda el intento
            var acceso = await _accesoRepository.RegistrarAsync(contexto.Datos!.ViajeActivo!.IdViaje, uid);
            acceso.IsAuthorizedAccess = acceso.Resultado == Permitido;
            acceso.SegundosVigencia = acceso.IsAuthorizedAccess ? _reglas.AccesoAutorizadoSegundos : 0;

            if (acceso.IsAuthorizedAccess)
            {
                _logger.LogInformation("Acceso PERMITIDO: tarjeta {Uid} de {Usuario}, viaje {IdViaje}",
                    uid, acceso.NombreUsuario, acceso.IdViaje);
                return Resultado<AccesoRegistradoDto>.Ok(acceso,
                    $"Acceso PERMITIDO por {_reglas.AccesoAutorizadoSegundos} s");
            }

            _logger.LogWarning("Acceso DENEGADO: tarjeta {Uid}, viaje {IdViaje} ({Motivo})", uid, acceso.IdViaje, acceso.Motivo);
            return Resultado<AccesoRegistradoDto>.Ok(acceso, $"Acceso DENEGADO: {acceso.Motivo}");
        }
        catch (ErrorDatosException ex)
        {
            return ErroresDatos.AResultado<AccesoRegistradoDto>(ex, _logger);
        }
    }

    public async Task<Resultado<EstadoAccesoDto>> ObtenerEstadoAccesoAsync(string mac)
    {
        try
        {
            // 1. Nodo registrado, ACTIVO y con viaje EN_CURSO (la autorización es por viaje)
            var contexto = await _contextoResolver.ResolverAsync(mac);
            if (!contexto.Exito)
            {
                return Resultado<EstadoAccesoDto>.FalloDe(contexto);
            }

            // 2. Última tarjeta PERMITIDO del viaje dentro de la vigencia
            var estado = await _accesoRepository.ObtenerEstadoAsync(
                contexto.Datos!.ViajeActivo!.IdViaje, _reglas.AccesoAutorizadoSegundos);

            return Resultado<EstadoAccesoDto>.Ok(estado, estado.IsAuthorizedAccess
                ? $"Acceso autorizado vigente ({estado.SegundosRestantes} s restantes)"
                : "Sin acceso autorizado vigente");
        }
        catch (ErrorDatosException ex)
        {
            return ErroresDatos.AResultado<EstadoAccesoDto>(ex, _logger);
        }
    }
}
