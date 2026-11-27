namespace WebApiNCapas.Business.Common;

/// <summary>
/// Tipo de falla de una operación de negocio. La capa API lo convierte en un código HTTP.
/// </summary>
public enum TipoError
{
    /// <summary>Los datos recibidos son incorrectos (HTTP 400).</summary>
    Validacion,

    /// <summary>El nodo, sensor, actuador o registro no existe (HTTP 404).</summary>
    NoEncontrado,

    /// <summary>Los datos son válidos pero el estado del sistema no lo permite (HTTP 409).</summary>
    Conflicto,

    /// <summary>La base de datos no está disponible (HTTP 503).</summary>
    NoDisponible,

    /// <summary>Error inesperado (HTTP 500).</summary>
    ErrorInterno
}
