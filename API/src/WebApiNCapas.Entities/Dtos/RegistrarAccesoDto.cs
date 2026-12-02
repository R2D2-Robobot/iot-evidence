namespace WebApiNCapas.Entities.Dtos;

/// <summary>
/// Lectura de una tarjeta NFC/RFID que envía el nodo lector (N4): su MAC y el UID de la tarjeta.
/// Ejemplo JSON: { "mac": "AA:BB:CC:DD:EE:FF", "uid": "792432A5" }
/// El UID se acepta con espacios, ':' o '-' y en minúsculas ("79 24 32 a5").
/// </summary>
public class RegistrarAccesoDto
{
    public string Mac { get; set; } = string.Empty;
    public string Uid { get; set; } = string.Empty;
}
