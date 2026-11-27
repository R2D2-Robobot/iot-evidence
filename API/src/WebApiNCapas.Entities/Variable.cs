namespace WebApiNCapas.Entities;

/// <summary>
/// Variable física que se puede medir (temperatura, movimiento, etc.) y su unidad.
/// Tabla: variable
/// </summary>
public class Variable
{
    public int IdVariable { get; set; }
    public string NombreVariable { get; set; } = string.Empty;
    public string? UnidadMedida { get; set; }
}
