namespace WebApiNCapas.Entities;

/// <summary>
/// Relación muchos a muchos: qué variables mide cada sensor. La clave primaria es (IdSensor, IdVariable).
/// Tabla: mide
/// </summary>
public class Mide
{
    public int IdSensor { get; set; }
    public int IdVariable { get; set; }
}
