namespace WebApiNCapas.Entities.Dtos;

/// <summary>
/// Vista completa de un nodo: sus datos, sensores (con las variables que miden),
/// actuadores con su estado actual y el viaje en curso (null si no hay).
/// </summary>
public class EstadoNodoDto
{
    public Nodo Nodo { get; set; } = new();
    public List<SensorConVariablesDto> Sensores { get; set; } = new();
    public List<Actuador> Actuadores { get; set; } = new();
    public Viaje? ViajeActivo { get; set; }
}

/// <summary>
/// Sensor con los ids de las variables que mide (tabla mide).
/// </summary>
public class SensorConVariablesDto
{
    public Sensor Sensor { get; set; } = new();
    public List<int> IdsVariables { get; set; } = new();
}
