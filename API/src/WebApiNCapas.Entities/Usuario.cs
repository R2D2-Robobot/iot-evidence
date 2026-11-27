namespace WebApiNCapas.Entities;

/// <summary>
/// Usuario del sistema (administrador, laboratorista, transportista o doctor).
/// Tabla: usuario
/// </summary>
public class Usuario
{
    public int IdUsuario { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string ApellidoPat { get; set; } = string.Empty;
    public string? ApellidoMat { get; set; }
    public string? Telefono { get; set; }
    public string? Correo { get; set; }
    public string TipoUsuario { get; set; } = string.Empty;
}
