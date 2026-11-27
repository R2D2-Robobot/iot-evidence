namespace WebApiNCapas.Entities;

/// <summary>
/// Nodo IoT (microcontrolador) instalado en una caja.
/// Tabla: nodo
/// </summary>
public class Nodo
{
    public int IdNodo { get; set; }
    public string? NombreNodo { get; set; }
    public string? ModeloMicrocontrolador { get; set; }
    public string? DireccionMac { get; set; }
    public string? Ubicacion { get; set; }
    public string? EstadoNodo { get; set; }
    public int IdCaja { get; set; }
}
