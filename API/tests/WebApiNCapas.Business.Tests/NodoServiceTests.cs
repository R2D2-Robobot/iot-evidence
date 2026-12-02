using WebApiNCapas.Business.Common;
using WebApiNCapas.Business.Context;
using WebApiNCapas.Business.Tests.Fakes;

namespace WebApiNCapas.Business.Tests;

/// <summary>Consulta del estado del nodo y normalización de la MAC.</summary>
public class NodoServiceTests
{
    [Fact]
    public async Task EstadoNodo_IncluyeSensoresActuadoresYViaje()
    {
        var r = await Servicios.Nodos(BaseDatosFalsa.EscenarioCompleto()).ObtenerEstadoNodoAsync(BaseDatosFalsa.Mac);

        Assert.True(r.Exito, r.Mensaje);
        Assert.Equal(2, r.Datos!.Sensores.Count);
        Assert.Equal(new[] { 100 }, r.Datos.Sensores[0].IdsVariables);
        Assert.Equal(2, r.Datos.Actuadores.Count);
        Assert.Equal(5, r.Datos.ViajeActivo!.IdViaje);
    }

    [Fact]
    public async Task SinViajeNiNodoActivo_NoEsError()
    {
        var db = BaseDatosFalsa.EscenarioCompleto();
        db.Viajes.Clear();
        db.Nodos[0].EstadoNodo = "INACTIVO";

        var r = await Servicios.Nodos(db).ObtenerEstadoNodoAsync(BaseDatosFalsa.Mac);

        Assert.True(r.Exito, r.Mensaje);
        Assert.Null(r.Datos!.ViajeActivo);
    }

    [Fact]
    public async Task MacNoRegistrada_EsNoEncontrado()
    {
        var r = await Servicios.Nodos(BaseDatosFalsa.EscenarioCompleto()).ObtenerEstadoNodoAsync("11:22:33:44:55:66");

        Assert.Equal(TipoError.NoEncontrado, r.Error);
    }

    [Fact]
    public async Task Temperatura_LlamaLaRutinaConElViajeYLasReglas()
    {
        var db = BaseDatosFalsa.EscenarioCompleto();
        db.EstadoTemperatura = new() { Problema = "ALTA", TemperaturaMaxima = 9.1m, SensoresConDatos = 2, IdViaje = 5 };

        var r = await Servicios.Nodos(db).ObtenerEstadoTemperaturaAsync("aa-bb-cc-dd-ee-ff");

        Assert.True(r.Exito, r.Mensaje);
        Assert.Equal("ALTA", r.Datos!.Problema);
        Assert.Equal((5, 18m, 30m, 5), db.ConsultaTemperatura);   // viaje EN_CURSO y valores por defecto de appsettings
    }

    [Fact]
    public async Task Temperatura_SinViajeEnCurso_EsConflictoYNoConsulta()
    {
        var db = BaseDatosFalsa.EscenarioCompleto();
        db.Viajes.Clear();

        var r = await Servicios.Nodos(db).ObtenerEstadoTemperaturaAsync(BaseDatosFalsa.Mac);

        Assert.Equal(TipoError.Conflicto, r.Error);
        Assert.Null(db.ConsultaTemperatura);
    }

    [Fact]
    public async Task Temperatura_MacNoRegistrada_EsNoEncontrado()
    {
        var r = await Servicios.Nodos(BaseDatosFalsa.EscenarioCompleto()).ObtenerEstadoTemperaturaAsync("11:22:33:44:55:66");

        Assert.Equal(TipoError.NoEncontrado, r.Error);
    }

    [Fact]
    public async Task Temperatura_BaseDeDatosCaida_EsNoDisponible()
    {
        var db = BaseDatosFalsa.EscenarioCompleto();
        db.Caida = true;

        var r = await Servicios.Nodos(db).ObtenerEstadoTemperaturaAsync(BaseDatosFalsa.Mac);

        Assert.Equal(TipoError.NoDisponible, r.Error);
    }

    [Theory]
    [InlineData("AA:BB:CC:DD:EE:FF", "AA:BB:CC:DD:EE:FF")]
    [InlineData("aa-bb-cc-dd-ee-ff", "AA:BB:CC:DD:EE:FF")]
    [InlineData("aabbccddeeff", "AA:BB:CC:DD:EE:FF")]
    [InlineData(" AA:BB:CC:DD:EE:FF ", "AA:BB:CC:DD:EE:FF")]
    [InlineData("AA:BB:CC:DD:EE", null)]
    [InlineData("GG:BB:CC:DD:EE:FF", null)]
    [InlineData("", null)]
    public void NormalizarMac(string entrada, string? esperado)
    {
        Assert.Equal(esperado, ContextoNodoResolver.NormalizarMac(entrada));
    }
}
