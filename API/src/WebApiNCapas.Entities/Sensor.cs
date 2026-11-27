namespace WebApiNCapas.Entities;

/// <summary>
/// Sensor conectado a un nodo (por ejemplo, el PIR).
/// Tabla: sensor
/// </summary>
public class Sensor
{
    public int IdSensor { get; set; }
    public string? NombreSensor { get; set; }
    public string? ModeloSensor { get; set; }
    public string? TipoSensor { get; set; }
    public string? EstadoSensor { get; set; }
    public int IdNodo { get; set; }
}
