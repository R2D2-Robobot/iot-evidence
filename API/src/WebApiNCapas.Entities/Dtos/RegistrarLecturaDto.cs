namespace WebApiNCapas.Entities.Dtos;

/// <summary>
/// Lectura que envía el NodeMCU: su MAC, el tipo de sensor y el valor medido.
/// Ejemplo JSON: { "mac": "AA:BB:CC:DD:EE:FF", "tipoSensor": "MOVIMIENTO", "valor": 1 }
/// </summary>
public class RegistrarLecturaDto
{
    public string Mac { get; set; } = string.Empty;
    public string TipoSensor { get; set; } = string.Empty;
    public decimal? Valor { get; set; }
}
