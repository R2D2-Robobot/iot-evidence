namespace WebApiNCapas.Entities;

/// <summary>
/// Vehículo que realiza los viajes.
/// Tabla: vehiculo
/// </summary>
public class Vehiculo
{
    public int IdVehiculo { get; set; }
    public string Placas { get; set; } = string.Empty;
    public string? Marca { get; set; }
    public string? Modelo { get; set; }
}
