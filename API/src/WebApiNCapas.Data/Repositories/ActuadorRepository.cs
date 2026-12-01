using WebApiNCapas.Data.Mappers;
using WebApiNCapas.Entities;

namespace WebApiNCapas.Data.Repositories;

/// <summary>
/// Implementación de IActuadorRepository con ADO.NET y procedimientos almacenados.
/// Tabla: actuador
/// </summary>
public class ActuadorRepository : IActuadorRepository
{
    private readonly DbConnectionFactory _db;

    public ActuadorRepository(DbConnectionFactory db)
    {
        _db = db;
    }

    /// <summary>sp_actuator_list_by_node: actuadores instalados en el nodo.</summary>
    public async Task<IEnumerable<Actuador>> ListarPorNodoAsync(int idNodo) =>
        await _db.ListarAsync("sp_actuator_list_by_node", ActuadorMapper.MapearDesdeReader,
            Parametro.Entero("@p_node_id", idNodo));

    /// <summary>sp_actuator_get_by_id: un actuador por id. Devuelve null si no existe.</summary>
    public Task<Actuador?> ObtenerPorIdAsync(int idActuador) =>
        _db.ObtenerAsync("sp_actuator_get_by_id", ActuadorMapper.MapearDesdeReader,
            Parametro.Entero("@p_actuator_id", idActuador));

    /// <summary>
    /// sp_actuator_update_status: cambia el estado (ENCENDIDO, APAGADO, FALLA).
    /// Devuelve false si el actuador no existe. Un estado no permitido lanza ErrorDatosException (ViolacionRegla).
    /// </summary>
    public async Task<bool> ActualizarEstadoAsync(int idActuador, string estado) =>
        await _db.EscalarAsync("sp_actuator_update_status",
            Parametro.Entero("@p_actuator_id", idActuador),
            Parametro.Texto("@p_status", estado, 20)) > 0;
}
