namespace WebApiNCapas.Entities;

/// <summary>
/// Lote de una vacuna transportado en un viaje.
/// Tabla: lote
/// </summary>
public class Lote
{
    public int IdLote { get; set; }
    public string NumeroLote { get; set; } = string.Empty;
    public int? Cantidad { get; set; }
    public DateOnly? FechaFabricacion { get; set; }
    public DateOnly? FechaCaducidad { get; set; }
    public int IdVacuna { get; set; }
    public int IdViaje { get; set; }
}
