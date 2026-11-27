namespace WebApiNCapas.Entities;

/// <summary>
/// Valor medido por un sensor para una variable durante un viaje.
/// Tabla: lectura
/// </summary>
public class Lectura
{
    public int IdLectura { get; set; }
    public decimal Valor { get; set; }
    public DateTime FechaHora { get; set; }
    public string? EstadoLectura { get; set; }
    public int IdSensor { get; set; }
    public int IdVariable { get; set; }
    public int IdViaje { get; set; }
}
