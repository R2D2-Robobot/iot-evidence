namespace WebApiNCapas.Entities.Dtos;

/// <summary>
/// Resultado de una lectura de tarjeta (fila de sp_access_register) que se devuelve al nodo lector.
/// Tabla: registro_acceso (+ tarjeta_rfid y usuario)
/// </summary>
public class AccesoRegistradoDto
{
    public int IdAcceso { get; set; }
    public string Uid { get; set; } = string.Empty;
    public DateTime FechaHora { get; set; }

    /// <summary>PERMITIDO o DENEGADO.</summary>
    public string Resultado { get; set; } = string.Empty;
    public string? Motivo { get; set; }
    public int? IdViaje { get; set; }

    /// <summary>null si la tarjeta no está registrada.</summary>
    public int? IdTarjeta { get; set; }
    public int? IdUsuario { get; set; }
    public string? NombreUsuario { get; set; }
    public string? TipoUsuario { get; set; }

    /// <summary>true si la tarjeta abrió la autorización (Resultado = PERMITIDO).</summary>
    public bool IsAuthorizedAccess { get; set; }

    /// <summary>Segundos que dura la autorización después de esta lectura (0 si fue DENEGADO).</summary>
    public int SegundosVigencia { get; set; }
}
