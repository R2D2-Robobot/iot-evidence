namespace WebApiNCapas.Entities.Dtos;

/// <summary>
/// Si la caja tiene un acceso autorizado vigente (fila de sp_access_status_by_trip).
/// Lo consulta N5 al despertar para saber si la apertura fue autorizada.
/// Tabla: registro_acceso (+ tarjeta_rfid y usuario)
/// </summary>
public class EstadoAccesoDto
{
    public int IdViaje { get; set; }

    /// <summary>
    /// true durante AccesoAutorizadoSegundos (60 por defecto) después de la última
    /// lectura PERMITIDO de una tarjeta en el viaje.
    /// </summary>
    public bool IsAuthorizedAccess { get; set; }

    /// <summary>Segundos que le quedan a la autorización (0 si no hay).</summary>
    public int SegundosRestantes { get; set; }

    /// <summary>Lectura de tarjeta que dio la autorización (null si no hay).</summary>
    public int? IdAcceso { get; set; }
    public DateTime? FechaHoraAcceso { get; set; }
    public string? NombreUsuario { get; set; }
}
