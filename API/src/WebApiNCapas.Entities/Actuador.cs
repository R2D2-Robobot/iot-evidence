namespace WebApiNCapas.Entities;

/// <summary>
/// Actuador conectado a un nodo (por ejemplo, LED o buzzer).
/// Tabla: actuador
/// </summary>
public class Actuador
{
    public int IdActuador { get; set; }
    public string? NombreActuador { get; set; }
    public string? TipoActuador { get; set; }
    public string? ModeloAct { get; set; }
    public string? EstadoActual { get; set; }
    public int IdNodo { get; set; }
}
