namespace WebApiNCapas.Business.Common;

/// <summary>
/// Resultado de una operación de negocio: éxito con datos, o falla con un TipoError y un mensaje.
/// Los servicios no lanzan excepciones por casos esperados (nodo no registrado, valor inválido...),
/// devuelven un Resultado para que cada caso quede explícito.
/// </summary>
public class Resultado<T>
{
    public bool Exito { get; }
    public T? Datos { get; }
    public TipoError? Error { get; }
    public string Mensaje { get; }

    private Resultado(bool exito, T? datos, TipoError? error, string mensaje)
    {
        Exito = exito;
        Datos = datos;
        Error = error;
        Mensaje = mensaje;
    }

    public static Resultado<T> Ok(T datos, string mensaje = "Operación realizada con éxito")
        => new(true, datos, null, mensaje);

    public static Resultado<T> Fallo(TipoError error, string mensaje)
        => new(false, default, error, mensaje);

    /// <summary>Copia la falla de otro resultado (de distinto tipo de datos).</summary>
    public static Resultado<T> FalloDe<TOtro>(Resultado<TOtro> otro)
        => new(false, default, otro.Error ?? TipoError.ErrorInterno, otro.Mensaje);
}
