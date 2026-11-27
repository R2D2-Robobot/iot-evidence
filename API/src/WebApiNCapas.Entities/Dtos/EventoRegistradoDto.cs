namespace WebApiNCapas.Entities.Dtos;

/// <summary>
/// Respuesta al registrar un evento: los ids creados (uno por actuador) y el nuevo estado de cada actuador.
/// </summary>
public class EventoRegistradoDto
{
    public int IdViaje { get; set; }
    public List<int> IdsEventos { get; set; } = new();
    public Dictionary<string, string> EstadosActuadores { get; set; } = new();
}
