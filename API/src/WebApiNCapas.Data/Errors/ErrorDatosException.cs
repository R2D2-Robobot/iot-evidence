namespace WebApiNCapas.Data.Errors;

/// <summary>
/// Excepción que lanzan los repositorios cuando falla la base de datos.
/// Envuelve el error original de MySQL (InnerException) y lo clasifica con TipoErrorDatos,
/// para que la capa Business no dependa de MySqlConnector.
/// </summary>
public class ErrorDatosException : Exception
{
    public TipoErrorDatos Tipo { get; }

    public ErrorDatosException(TipoErrorDatos tipo, string mensaje, Exception? inner = null)
        : base(mensaje, inner)
    {
        Tipo = tipo;
    }
}
