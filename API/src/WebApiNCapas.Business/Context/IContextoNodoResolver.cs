using WebApiNCapas.Business.Common;

namespace WebApiNCapas.Business.Context;

/// <summary>
/// Obtiene el ContextoNodo a partir de la MAC que envía el NodeMCU.
/// </summary>
public interface IContextoNodoResolver
{
    /// <param name="mac">MAC del nodo, con ':' o '-' o sin separadores, en mayúsculas o minúsculas.</param>
    /// <param name="paraRegistrarDatos">
    /// true (registrar lecturas y eventos): falla con Conflicto si el nodo no está ACTIVO o no hay viaje EN_CURSO.
    /// false (consultar el estado del nodo): no exige nada de eso; ViajeActivo puede quedar en null.
    /// </param>
    Task<Resultado<ContextoNodo>> ResolverAsync(string mac, bool paraRegistrarDatos = true);
}
