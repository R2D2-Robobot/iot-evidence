namespace WebApiNCapas.Entities.Dtos;

/// <summary>
/// Evento que reporta el NodeMCU, por ejemplo al encender el LED y el buzzer.
/// Ejemplo JSON:
/// { "mac": "AA:BB:CC:DD:EE:FF", "tipoEvento": "MOVIMIENTO_DETECTADO",
///   "accion": "ENCENDER", "actuadores": ["LED", "BUZZER"],
///   "descripcion": "PIR detectó movimiento" }
/// </summary>
public class RegistrarEventoDto
{
    public string Mac { get; set; } = string.Empty;
    public string TipoEvento { get; set; } = string.Empty;
    public string? Accion { get; set; }
    public List<string> Actuadores { get; set; } = new();
    public string? Descripcion { get; set; }
    public string? Motivo { get; set; }
}
