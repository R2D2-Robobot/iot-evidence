namespace WebApiNCapas.Entities;

/// <summary>
/// Tarjeta RFID asignada a un usuario (máximo una por usuario). Se guarda solo el hash del UID.
/// Tabla: tarjeta_rfid
/// </summary>
public class TarjetaRfid
{
    public int IdTarjeta { get; set; }
    public string UidHash { get; set; } = string.Empty;
    public string Estado { get; set; } = string.Empty;
    public DateOnly? FechaAsignacion { get; set; }
    public int IdUsuario { get; set; }
}
