namespace WebApiNCapas.Entities;

/// <summary>
/// Caja refrigerada donde viajan los lotes y se instalan los nodos.
/// Tabla: caja
/// </summary>
public class Caja
{
    public int IdCaja { get; set; }
    public string? Descripcion { get; set; }
    public int? Capacidad { get; set; }
    public string? EstadoCaja { get; set; }
}
