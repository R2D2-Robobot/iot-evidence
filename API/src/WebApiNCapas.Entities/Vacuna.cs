namespace WebApiNCapas.Entities;

/// <summary>
/// Vacuna y su rango de temperatura permitido.
/// Tabla: vacuna
/// </summary>
public class Vacuna
{
    public int IdVacuna { get; set; }
    public string NombreVacuna { get; set; } = string.Empty;
    public string? Fabricante { get; set; }
    public decimal? TempMin { get; set; }
    public decimal? TempMax { get; set; }
}
