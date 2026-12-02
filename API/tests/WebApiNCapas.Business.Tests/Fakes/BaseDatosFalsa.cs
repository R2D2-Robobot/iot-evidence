using WebApiNCapas.Data.Errors;
using WebApiNCapas.Entities;
using WebApiNCapas.Entities.Dtos;

namespace WebApiNCapas.Business.Tests.Fakes;

/// <summary>
/// Base de datos en memoria para las pruebas: los repositorios falsos leen y escriben aquí.
/// El escenario por defecto es un nodo ACTIVO con PIR, fotorresistencia, LED, buzzer y un viaje EN_CURSO.
/// </summary>
public class BaseDatosFalsa
{
    public const string Mac = "AA:BB:CC:DD:EE:FF";

    public List<Nodo> Nodos { get; } = new();
    public List<Sensor> Sensores { get; } = new();
    public List<Mide> Mide { get; } = new();
    public List<Actuador> Actuadores { get; } = new();
    public List<Viaje> Viajes { get; } = new();
    public List<Lectura> Lecturas { get; } = new();
    public List<Evento> Eventos { get; } = new();

    /// <summary>Lo que devuelve la rutina sp_temperature_status_by_trip simulada.</summary>
    public EstadoTemperaturaDto EstadoTemperatura { get; set; } = new() { Problema = "NORMAL" };

    /// <summary>Parámetros con los que se llamó la rutina de temperatura (null si no se llamó).</summary>
    public (int IdViaje, decimal Minimo, decimal Maximo, int VigenciaMinutos)? ConsultaTemperatura { get; set; }

    /// <summary>Resultado que devuelve la rutina sp_access_register simulada (PERMITIDO por defecto).</summary>
    public AccesoRegistradoDto AccesoRegistrado { get; set; } = new() { IdAcceso = 1, Resultado = "PERMITIDO", IdViaje = 5 };

    /// <summary>Parámetros con los que se llamó sp_access_register (null si no se llamó).</summary>
    public (int IdViaje, string Uid)? ConsultaRegistroAcceso { get; set; }

    /// <summary>Lo que devuelve la rutina sp_access_status_by_trip simulada.</summary>
    public EstadoAccesoDto EstadoAcceso { get; set; } = new() { IdViaje = 5 };

    /// <summary>Parámetros con los que se llamó sp_access_status_by_trip (null si no se llamó).</summary>
    public (int IdViaje, int VigenciaSegundos)? ConsultaEstadoAcceso { get; set; }

    /// <summary>true = simula que MySQL no responde (cada repositorio lanza BaseDatosNoDisponible).</summary>
    public bool Caida { get; set; }

    public static BaseDatosFalsa EscenarioCompleto()
    {
        var db = new BaseDatosFalsa();
        db.Nodos.Add(new Nodo { IdNodo = 1, NombreNodo = "Nodo caja 1", DireccionMac = Mac, EstadoNodo = "ACTIVO", IdCaja = 1 });
        db.Sensores.Add(new Sensor { IdSensor = 10, NombreSensor = "PIR", TipoSensor = "MOVIMIENTO", EstadoSensor = "ACTIVO", IdNodo = 1 });
        db.Sensores.Add(new Sensor { IdSensor = 11, NombreSensor = "Fotorresistencia", TipoSensor = "LUZ", EstadoSensor = "ACTIVO", IdNodo = 1 });
        db.Mide.Add(new Mide { IdSensor = 10, IdVariable = 100 });
        db.Mide.Add(new Mide { IdSensor = 11, IdVariable = 101 });
        db.Actuadores.Add(new Actuador { IdActuador = 20, NombreActuador = "LED rojo", TipoActuador = "LED", EstadoActual = "APAGADO", IdNodo = 1 });
        db.Actuadores.Add(new Actuador { IdActuador = 21, NombreActuador = "Buzzer", TipoActuador = "BUZZER", EstadoActual = "APAGADO", IdNodo = 1 });
        db.Viajes.Add(new Viaje { IdViaje = 5, Origen = "Laboratorio", Destino = "Hospital", EstadoViaje = "EN_CURSO", IdCaja = 1 });
        return db;
    }

    /// <summary>Agrega al nodo 1 un sensor ACTIVO de ese tipo y su fila en mide (variable = id + 100).</summary>
    public void AgregarSensor(int idSensor, string tipoSensor)
    {
        Sensores.Add(new Sensor { IdSensor = idSensor, NombreSensor = tipoSensor, TipoSensor = tipoSensor, EstadoSensor = "ACTIVO", IdNodo = 1 });
        Mide.Add(new Mide { IdSensor = idSensor, IdVariable = idSensor + 100 });
    }

    public void VerificarDisponible()
    {
        if (Caida)
        {
            throw new ErrorDatosException(TipoErrorDatos.BaseDatosNoDisponible, "Simulación: MySQL no responde");
        }
    }
}
