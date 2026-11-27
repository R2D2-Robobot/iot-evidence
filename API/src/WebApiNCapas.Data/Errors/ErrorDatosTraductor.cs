using MySqlConnector;

namespace WebApiNCapas.Data.Errors;

/// <summary>
/// Traduce una MySqlException a ErrorDatosException según el número de error de MySQL.
/// </summary>
public static class ErrorDatosTraductor
{
    // Errores de conexión: no se encontró el servidor, acceso denegado, conexión perdida.
    private static readonly int[] ErroresConexion = { 1042, 1045, 2002, 2003, 2006, 2013 };

    public static ErrorDatosException Traducir(MySqlException ex, string procedimiento)
    {
        var tipo = ex.Number switch
        {
            3819 => TipoErrorDatos.ViolacionRegla,
            1452 => TipoErrorDatos.ReferenciaInvalida,
            1062 => TipoErrorDatos.Duplicado,
            1048 => TipoErrorDatos.ValorRequerido,
            _ when ErroresConexion.Contains(ex.Number) || ex.IsTransient => TipoErrorDatos.BaseDatosNoDisponible,
            _ => TipoErrorDatos.Desconocido
        };

        return new ErrorDatosException(tipo, $"Error en {procedimiento} (MySQL {ex.Number}): {ex.Message}", ex);
    }
}
