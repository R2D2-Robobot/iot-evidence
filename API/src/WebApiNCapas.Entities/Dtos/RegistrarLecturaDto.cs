namespace WebApiNCapas.Entities.Dtos;

/// <summary>
/// Lectura que envía el NodeMCU: su MAC, el tipo de sensor y el valor medido.
/// Ejemplo JSON: { "mac": "AA:BB:CC:DD:EE:FF", "tipoSensor": "MOVIMIENTO", "valor": 1 }
/// Con estado (solo PESO): { "mac": "...", "tipoSensor": "PESO", "valor": 0, "estado": "ESPERANDO_CARGA" }
/// </summary>
public class RegistrarLecturaDto
{
    public string Mac { get; set; } = string.Empty;
    public string TipoSensor { get; set; } = string.Empty;
    public decimal? Valor { get; set; }

    /// <summary>
    /// Opcional. Estado que calculó el propio nodo; si viene, se guarda en estado_lectura
    /// en lugar del que calcula la API. Solo lo aceptan los sensores que lo permiten (PESO).
    /// </summary>
    public string? Estado { get; set; }
}
