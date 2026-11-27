namespace WebApiNCapas.Entities;

/// <summary>
/// Intento de acceso con tarjeta RFID. IdTarjeta es null si la tarjeta no está registrada
/// e IdViaje es null si no había un viaje activo.
/// Tabla: registro_acceso
/// </summary>
public class RegistroAcceso
{
    public int IdAcceso { get; set; }
    public string UidDetectadoHash { get; set; } = string.Empty;
    public DateTime FechaHora { get; set; }
    public string? Resultado { get; set; }
    public string? Motivo { get; set; }
    public int? IdViaje { get; set; }
    public int? IdTarjeta { get; set; }
}
