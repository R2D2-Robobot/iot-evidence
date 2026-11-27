using WebApiNCapas.Business.Constants;
using WebApiNCapas.Entities;

namespace WebApiNCapas.Business.Context;

/// <summary>
/// Todo lo que se sabe de un nodo en una petición: el nodo, su viaje en curso,
/// sus sensores, qué variable mide cada sensor (tabla mide) y sus actuadores.
/// Se carga una sola vez con ContextoNodoResolver y lo usan los servicios.
/// </summary>
public class ContextoNodo
{
    public Nodo Nodo { get; init; } = new();
    public Viaje? ViajeActivo { get; init; }
    public List<Sensor> Sensores { get; init; } = new();
    public List<Mide> SensorVariables { get; init; } = new();
    public List<Actuador> Actuadores { get; init; } = new();

    /// <summary>Primer sensor del nodo con ese tipo_sensor, o null.</summary>
    public Sensor? BuscarSensor(string tipoSensor) =>
        Sensores.FirstOrDefault(s => Catalogos.Comparador.Equals(s.TipoSensor, tipoSensor));

    /// <summary>Ids de las variables que mide el sensor (según la tabla mide).</summary>
    public List<int> VariablesDe(int idSensor) =>
        SensorVariables.Where(m => m.IdSensor == idSensor).Select(m => m.IdVariable).ToList();

    /// <summary>Primer actuador del nodo con ese tipo_actuador, o null.</summary>
    public Actuador? BuscarActuador(string tipoActuador) =>
        Actuadores.FirstOrDefault(a => Catalogos.Comparador.Equals(a.TipoActuador, tipoActuador));
}
