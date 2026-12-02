using WebApiNCapas.Business.Common;
using WebApiNCapas.Business.Tests.Fakes;
using WebApiNCapas.Entities;
using WebApiNCapas.Entities.Dtos;

namespace WebApiNCapas.Business.Tests;

/// <summary>Reglas de EventoService: un evento por actuador y actualización de su estado.</summary>
public class EventoServiceTests
{
    private static RegistrarEventoDto Dto(string tipo, string? accion, params string[] actuadores) =>
        new() { Mac = BaseDatosFalsa.Mac, TipoEvento = tipo, Accion = accion, Actuadores = actuadores.ToList() };

    [Fact]
    public async Task EncenderLedYBuzzer_CreaUnEventoPorActuadorYLosEnciende()
    {
        var db = BaseDatosFalsa.EscenarioCompleto();

        var r = await Servicios.Eventos(db).RegistrarEventoAsync(Dto("MOVIMIENTO_DETECTADO", "ENCENDER", "LED", "BUZZER"));

        Assert.True(r.Exito, r.Mensaje);
        Assert.Equal(2, db.Eventos.Count);
        Assert.Equal(new int?[] { 20, 21 }, db.Eventos.Select(e => e.IdActuador));
        Assert.All(db.Eventos, e => Assert.Equal(5, e.IdViaje));
        Assert.All(db.Actuadores, a => Assert.Equal("ENCENDIDO", a.EstadoActual));
        Assert.Equal("ENCENDIDO", r.Datos!.EstadosActuadores["BUZZER"]);
    }

    [Fact]
    public async Task Apagar_DejaActuadoresApagados()
    {
        var db = BaseDatosFalsa.EscenarioCompleto();
        db.Actuadores.ForEach(a => a.EstadoActual = "ENCENDIDO");

        var r = await Servicios.Eventos(db).RegistrarEventoAsync(Dto("ALARMA_APAGADA", "apagar", "led", "buzzer"));

        Assert.True(r.Exito, r.Mensaje);
        Assert.All(db.Actuadores, a => Assert.Equal("APAGADO", a.EstadoActual));
    }

    [Fact]
    public async Task SinActuadores_CreaUnSoloEventoSinActuador()
    {
        var db = BaseDatosFalsa.EscenarioCompleto();

        var r = await Servicios.Eventos(db).RegistrarEventoAsync(Dto("NODO_INICIADO", null));

        Assert.True(r.Exito, r.Mensaje);
        var evento = Assert.Single(db.Eventos);
        Assert.Null(evento.IdActuador);
    }

    [Fact]
    public async Task ActuadorRepetido_SoloSeRegistraUnaVez()
    {
        var db = BaseDatosFalsa.EscenarioCompleto();

        await Servicios.Eventos(db).RegistrarEventoAsync(Dto("MOVIMIENTO_DETECTADO", "ENCENDER", "LED", "led"));

        Assert.Single(db.Eventos);
    }

    [Fact]
    public async Task ActuadorQueNoTieneElNodo_EsNoEncontradoYNoGuardaNada()
    {
        var db = BaseDatosFalsa.EscenarioCompleto();
        db.Actuadores.RemoveAll(a => a.TipoActuador == "BUZZER");

        var r = await Servicios.Eventos(db).RegistrarEventoAsync(Dto("MOVIMIENTO_DETECTADO", "ENCENDER", "LED", "BUZZER"));

        Assert.Equal(TipoError.NoEncontrado, r.Error);
        Assert.Empty(db.Eventos);
        Assert.Equal("APAGADO", db.Actuadores.Single().EstadoActual);
    }

    [Fact]
    public async Task TemperaturaAlta_EnciendeElVentilador()
    {
        var db = BaseDatosFalsa.EscenarioCompleto();
        db.Actuadores.Add(new Actuador { IdActuador = 22, NombreActuador = "Ventilador", TipoActuador = "VENTILADOR", EstadoActual = "APAGADO", IdNodo = 1 });

        var r = await Servicios.Eventos(db).RegistrarEventoAsync(Dto("TEMPERATURA_ALTA", "ENCENDER", "VENTILADOR"));

        Assert.True(r.Exito, r.Mensaje);
        Assert.Equal(22, Assert.Single(db.Eventos).IdActuador);
        Assert.Equal("ENCENDIDO", db.Actuadores.Single(a => a.IdActuador == 22).EstadoActual);
    }

    /// <summary>Los eventos tal como los envía el firmware de N1 y de N3.</summary>
    [Theory]
    [InlineData("TEMPERATURA_ALTA", "ENCENDER", "VENTILADOR", "ENCENDIDO")]
    [InlineData("TEMPERATURA_NORMALIZADA", "APAGAR", "VENTILADOR", "APAGADO")]
    [InlineData("TEMPERATURA_BAJA", "ENCENDER", "LED", "ENCENDIDO")]
    [InlineData("HUMEDAD_ALTA", null, null, null)]
    [InlineData("PESO_NORMAL", null, null, null)]
    [InlineData("PESO_BAJO", "ENCENDER", "LED", "ENCENDIDO")]
    [InlineData("ALARMA_PESO", "ENCENDER", "LED", "ENCENDIDO")]
    [InlineData("APERTURA_AUTORIZADA", null, null, null)]
    [InlineData("APERTURA_NO_AUTORIZADA", "ENCENDER", "LED", "ENCENDIDO")]
    [InlineData("GOLPE_DETECTADO", null, null, null)]
    public async Task EventosDeLosNodos_SeRegistran(string tipo, string? accion, string? actuador, string? estadoEsperado)
    {
        var db = BaseDatosFalsa.EscenarioCompleto();
        db.Actuadores.Add(new Actuador { IdActuador = 22, NombreActuador = "Ventilador", TipoActuador = "VENTILADOR", EstadoActual = "ENCENDIDO", IdNodo = 1 });
        var actuadores = actuador is null ? Array.Empty<string>() : new[] { actuador };

        var r = await Servicios.Eventos(db).RegistrarEventoAsync(Dto(tipo, accion, actuadores));

        Assert.True(r.Exito, r.Mensaje);
        Assert.Equal(tipo, Assert.Single(db.Eventos).TipoEvento);
        if (actuador is not null)
        {
            Assert.Equal(estadoEsperado, db.Actuadores.First(a => a.TipoActuador == actuador).EstadoActual);
        }
    }

    [Fact]
    public async Task TipoActuadorDesconocido_EsValidacionYNoGuardaNada()
    {
        var db = BaseDatosFalsa.EscenarioCompleto();

        var r = await Servicios.Eventos(db).RegistrarEventoAsync(Dto("MOVIMIENTO_DETECTADO", "ENCENDER", "LED", "MOTOR"));

        Assert.Equal(TipoError.Validacion, r.Error);
        Assert.Empty(db.Eventos);
    }

    [Fact]
    public async Task ActuadoresSinAccion_EsValidacion()
    {
        var r = await Servicios.Eventos(BaseDatosFalsa.EscenarioCompleto()).RegistrarEventoAsync(Dto("MOVIMIENTO_DETECTADO", null, "LED"));

        Assert.Equal(TipoError.Validacion, r.Error);
    }

    [Fact]
    public async Task AccionDesconocida_EsValidacion()
    {
        var r = await Servicios.Eventos(BaseDatosFalsa.EscenarioCompleto()).RegistrarEventoAsync(Dto("MOVIMIENTO_DETECTADO", "PARPADEAR", "LED"));

        Assert.Equal(TipoError.Validacion, r.Error);
    }

    [Fact]
    public async Task TipoEventoDesconocido_EsValidacion()
    {
        var r = await Servicios.Eventos(BaseDatosFalsa.EscenarioCompleto()).RegistrarEventoAsync(Dto("TERREMOTO", null));

        Assert.Equal(TipoError.Validacion, r.Error);
    }

    [Fact]
    public async Task SinViajeEnCurso_EsConflicto()
    {
        var db = BaseDatosFalsa.EscenarioCompleto();
        db.Viajes.Clear();

        var r = await Servicios.Eventos(db).RegistrarEventoAsync(Dto("MOVIMIENTO_DETECTADO", "ENCENDER", "LED"));

        Assert.Equal(TipoError.Conflicto, r.Error);
    }
}
