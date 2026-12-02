using WebApiNCapas.Data.Repositories;
using WebApiNCapas.Entities;
using WebApiNCapas.Entities.Dtos;

namespace WebApiNCapas.Business.Tests.Fakes;

/// <summary>Repositorio de nodos en memoria (mismas reglas que los procedimientos almacenados).</summary>
public class NodoRepositoryFalso(BaseDatosFalsa db) : INodoRepository
{
    public Task<Nodo?> ObtenerPorMacAsync(string direccionMac)
    {
        db.VerificarDisponible();
        return Task.FromResult(db.Nodos.FirstOrDefault(n => n.DireccionMac == direccionMac));
    }

    public Task<IEnumerable<Sensor>> ListarSensoresAsync(int idNodo)
    {
        db.VerificarDisponible();
        return Task.FromResult<IEnumerable<Sensor>>(db.Sensores.Where(s => s.IdNodo == idNodo).ToList());
    }

    public Task<IEnumerable<Mide>> ListarSensorVariableAsync(int idNodo)
    {
        db.VerificarDisponible();
        var sensores = db.Sensores.Where(s => s.IdNodo == idNodo).Select(s => s.IdSensor).ToHashSet();
        return Task.FromResult<IEnumerable<Mide>>(db.Mide.Where(m => sensores.Contains(m.IdSensor)).ToList());
    }

    public Task<Viaje?> ObtenerViajeActivoAsync(int idNodo)
    {
        db.VerificarDisponible();
        var nodo = db.Nodos.First(n => n.IdNodo == idNodo);
        return Task.FromResult(db.Viajes
            .Where(v => v.IdCaja == nodo.IdCaja && v.EstadoViaje == "EN_CURSO")
            .OrderByDescending(v => v.IdViaje)
            .FirstOrDefault());
    }
}

/// <summary>Repositorio de actuadores en memoria.</summary>
public class ActuadorRepositoryFalso(BaseDatosFalsa db) : IActuadorRepository
{
    public Task<IEnumerable<Actuador>> ListarPorNodoAsync(int idNodo)
    {
        db.VerificarDisponible();
        return Task.FromResult<IEnumerable<Actuador>>(db.Actuadores.Where(a => a.IdNodo == idNodo).ToList());
    }

    public Task<Actuador?> ObtenerPorIdAsync(int idActuador)
    {
        db.VerificarDisponible();
        return Task.FromResult(db.Actuadores.FirstOrDefault(a => a.IdActuador == idActuador));
    }

    public Task<bool> ActualizarEstadoAsync(int idActuador, string estado)
    {
        db.VerificarDisponible();
        var actuador = db.Actuadores.FirstOrDefault(a => a.IdActuador == idActuador);
        if (actuador is null)
        {
            return Task.FromResult(false);
        }
        actuador.EstadoActual = estado;
        return Task.FromResult(true);
    }
}

/// <summary>Repositorio de lecturas en memoria.</summary>
public class LecturaRepositoryFalso(BaseDatosFalsa db) : ILecturaRepository
{
    public Task<int> InsertarAsync(Lectura lectura)
    {
        db.VerificarDisponible();
        lectura.IdLectura = db.Lecturas.Count + 1;
        db.Lecturas.Add(lectura);
        return Task.FromResult(lectura.IdLectura);
    }

    public Task<Lectura?> ObtenerPorIdAsync(int idLectura)
    {
        db.VerificarDisponible();
        return Task.FromResult(db.Lecturas.FirstOrDefault(l => l.IdLectura == idLectura));
    }

    public Task<IEnumerable<Lectura>> ListarPorViajeAsync(int idViaje, int? limite = null)
    {
        db.VerificarDisponible();
        return Task.FromResult<IEnumerable<Lectura>>(db.Lecturas.Where(l => l.IdViaje == idViaje).Take(limite ?? int.MaxValue).ToList());
    }

    /// <summary>Devuelve db.EstadoTemperatura y guarda los parámetros recibidos (la lógica real está en la rutina SQL).</summary>
    public Task<EstadoTemperaturaDto> ObtenerEstadoTemperaturaAsync(int idViaje, decimal minimoPorDefecto,
        decimal maximoPorDefecto, int vigenciaMinutos)
    {
        db.VerificarDisponible();
        db.ConsultaTemperatura = (idViaje, minimoPorDefecto, maximoPorDefecto, vigenciaMinutos);
        return Task.FromResult(db.EstadoTemperatura);
    }
}

/// <summary>Repositorio de eventos en memoria.</summary>
public class EventoRepositoryFalso(BaseDatosFalsa db) : IEventoRepository
{
    public Task<int> InsertarAsync(Evento evento)
    {
        db.VerificarDisponible();
        evento.IdEvento = db.Eventos.Count + 1;
        db.Eventos.Add(evento);
        return Task.FromResult(evento.IdEvento);
    }

    public Task<Evento?> ObtenerPorIdAsync(int idEvento)
    {
        db.VerificarDisponible();
        return Task.FromResult(db.Eventos.FirstOrDefault(e => e.IdEvento == idEvento));
    }

    public Task<IEnumerable<Evento>> ListarPorViajeAsync(int idViaje, int? limite = null)
    {
        db.VerificarDisponible();
        return Task.FromResult<IEnumerable<Evento>>(db.Eventos.Where(e => e.IdViaje == idViaje).Take(limite ?? int.MaxValue).ToList());
    }
}

/// <summary>Repositorio de accesos: devuelve lo preparado en la base falsa (la regla real está en las rutinas SQL).</summary>
public class AccesoRepositoryFalso(BaseDatosFalsa db) : IAccesoRepository
{
    public Task<AccesoRegistradoDto> RegistrarAsync(int idViaje, string uid)
    {
        db.VerificarDisponible();
        db.ConsultaRegistroAcceso = (idViaje, uid);
        return Task.FromResult(db.AccesoRegistrado);
    }

    public Task<EstadoAccesoDto> ObtenerEstadoAsync(int idViaje, int vigenciaSegundos)
    {
        db.VerificarDisponible();
        db.ConsultaEstadoAcceso = (idViaje, vigenciaSegundos);
        return Task.FromResult(db.EstadoAcceso);
    }
}
