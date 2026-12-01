using WebApiNCapas.Data.Mappers;
using WebApiNCapas.Entities;

namespace WebApiNCapas.Data.Repositories;

/// <summary>
/// Implementación de INodoRepository con ADO.NET y procedimientos almacenados.
/// Tablas: nodo, sensor, mide, viaje
/// </summary>
public class NodoRepository : INodoRepository
{
    private readonly DbConnectionFactory _db;

    public NodoRepository(DbConnectionFactory db)
    {
        _db = db;
    }

    /// <summary>sp_node_get_by_mac: busca el nodo por su dirección MAC. Devuelve null si no existe.</summary>
    public Task<Nodo?> ObtenerPorMacAsync(string direccionMac) =>
        _db.ObtenerAsync("sp_node_get_by_mac", NodoMapper.MapearDesdeReader,
            Parametro.Texto("@p_mac_address", direccionMac, 17));

    /// <summary>sp_sensor_list_by_node: sensores instalados en el nodo.</summary>
    public async Task<IEnumerable<Sensor>> ListarSensoresAsync(int idNodo) =>
        await _db.ListarAsync("sp_sensor_list_by_node", SensorMapper.MapearDesdeReader,
            Parametro.Entero("@p_node_id", idNodo));

    /// <summary>sp_sensor_variable_list_by_node: qué variable mide cada sensor del nodo (tabla mide).</summary>
    public async Task<IEnumerable<Mide>> ListarSensorVariableAsync(int idNodo) =>
        await _db.ListarAsync("sp_sensor_variable_list_by_node", MideMapper.MapearDesdeReader,
            Parametro.Entero("@p_node_id", idNodo));

    /// <summary>sp_trip_get_active_by_node: viaje EN_CURSO de la caja del nodo. Devuelve null si no hay.</summary>
    public Task<Viaje?> ObtenerViajeActivoAsync(int idNodo) =>
        _db.ObtenerAsync("sp_trip_get_active_by_node", ViajeMapper.MapearDesdeReader,
            Parametro.Entero("@p_node_id", idNodo));
}
