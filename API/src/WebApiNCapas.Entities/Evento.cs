namespace WebApiNCapas.Entities;

/// <summary>
/// Evento ocurrido en un nodo durante un viaje (alerta, activación de actuador, etc.).
/// Tabla: evento
/// </summary>
public class Evento
{
    public int IdEvento { get; set; }
    public string TipoEvento { get; set; } = string.Empty;
    public DateTime FechaHoraEvento { get; set; }
    public string? DescEvento { get; set; }
    public string? Accion { get; set; }
    public string? Motivo { get; set; }
    public int IdViaje { get; set; }
    public int IdNodo { get; set; }
    public int? IdActuador { get; set; }
}
