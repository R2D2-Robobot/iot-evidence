namespace WebApiNCapas.Entities;

/// <summary>
/// Viaje de transporte de vacunas, con sus responsables, vehículo y caja.
/// Tabla: viaje
/// </summary>
public class Viaje
{
    public int IdViaje { get; set; }
    public string Origen { get; set; } = string.Empty;
    public string Destino { get; set; } = string.Empty;
    public DateOnly? FechaSalida { get; set; }
    public TimeOnly? HoraSalida { get; set; }
    public DateOnly? FechaLlegada { get; set; }
    public TimeOnly? HoraLlegada { get; set; }
    public string? EstadoViaje { get; set; }
    public int IdLaboratorista { get; set; }
    public int IdTransportista { get; set; }
    public int IdDoctor { get; set; }
    public int IdVehiculo { get; set; }
    public int IdCaja { get; set; }
}
