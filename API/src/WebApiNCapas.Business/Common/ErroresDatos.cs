using Microsoft.Extensions.Logging;
using WebApiNCapas.Data.Errors;

namespace WebApiNCapas.Business.Common;

/// <summary>
/// Convierte una ErrorDatosException de la capa Data en un Resultado con mensaje claro.
/// </summary>
public static class ErroresDatos
{
    public static Resultado<T> AResultado<T>(ErrorDatosException ex, ILogger logger)
    {
        switch (ex.Tipo)
        {
            case TipoErrorDatos.ViolacionRegla:
                logger.LogWarning(ex, "Valor rechazado por una regla de la base de datos");
                return Resultado<T>.Fallo(TipoError.Validacion, "Un valor no cumple las reglas de la base de datos (estado o rango no permitido).");

            case TipoErrorDatos.ValorRequerido:
                logger.LogWarning(ex, "Falta un valor obligatorio");
                return Resultado<T>.Fallo(TipoError.Validacion, "Falta un valor obligatorio.");

            case TipoErrorDatos.ReferenciaInvalida:
                logger.LogWarning(ex, "Referencia a un registro inexistente");
                return Resultado<T>.Fallo(TipoError.Conflicto, "Un dato hace referencia a un registro que no existe (por ejemplo, el sensor no mide esa variable).");

            case TipoErrorDatos.Duplicado:
                logger.LogWarning(ex, "Registro duplicado");
                return Resultado<T>.Fallo(TipoError.Conflicto, "El registro ya existe.");

            case TipoErrorDatos.BaseDatosNoDisponible:
                logger.LogError(ex, "Base de datos no disponible");
                return Resultado<T>.Fallo(TipoError.NoDisponible, "La base de datos no está disponible. Intente más tarde.");

            default:
                logger.LogError(ex, "Error de base de datos no clasificado");
                return Resultado<T>.Fallo(TipoError.ErrorInterno, "Error interno al acceder a la base de datos.");
        }
    }
}
