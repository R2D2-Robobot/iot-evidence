namespace WebApiNCapas.Entities.Dtos;

/// <summary>
/// Respuesta al registrar una lectura: el id creado y el estado que asignó el servidor.
/// </summary>
public class LecturaRegistradaDto
{
    public int IdLectura { get; set; }
    public int IdViaje { get; set; }
    public int IdSensor { get; set; }
    public int IdVariable { get; set; }
    public decimal Valor { get; set; }
    public string EstadoLectura { get; set; } = string.Empty;
}
