using WebApiNCapas.Business.Common;
using WebApiNCapas.Business.Tests.Fakes;
using WebApiNCapas.Entities.Dtos;

namespace WebApiNCapas.Business.Tests;

/// <summary>Reglas de LecturaService: validación de valores, estado de la lectura y contexto del nodo.</summary>
public class LecturaServiceTests
{
    private static RegistrarLecturaDto Dto(string tipo, decimal? valor, string mac = BaseDatosFalsa.Mac, string? estado = null) =>
        new() { Mac = mac, TipoSensor = tipo, Valor = valor, Estado = estado };

    [Theory]
    [InlineData(1, "ALERTA")]
    [InlineData(0, "NORMAL")]
    public async Task Pir_GuardaLecturaConEstadoCorrecto(decimal valor, string estadoEsperado)
    {
        var db = BaseDatosFalsa.EscenarioCompleto();

        var r = await Servicios.Lecturas(db).RegistrarLecturaAsync(Dto("MOVIMIENTO", valor));

        Assert.True(r.Exito, r.Mensaje);
        var lectura = Assert.Single(db.Lecturas);
        Assert.Equal(estadoEsperado, lectura.EstadoLectura);
        Assert.Equal(10, lectura.IdSensor);     // PIR
        Assert.Equal(100, lectura.IdVariable);  // variable del PIR en mide
        Assert.Equal(5, lectura.IdViaje);       // viaje EN_CURSO
    }

    [Theory]
    [InlineData(2)]
    [InlineData(-1)]
    [InlineData(0.5)]
    public async Task Pir_ValorDistintoDe0o1_EsValidacion(decimal valor)
    {
        var db = BaseDatosFalsa.EscenarioCompleto();

        var r = await Servicios.Lecturas(db).RegistrarLecturaAsync(Dto("MOVIMIENTO", valor));

        Assert.Equal(TipoError.Validacion, r.Error);
        Assert.Empty(db.Lecturas);
    }

    [Theory]
    [InlineData(100, "NORMAL")]
    [InlineData(599, "NORMAL")]
    [InlineData(600, "ALERTA")]
    [InlineData(1023, "ALERTA")]
    [InlineData(1024, "ALERTA")]
    public async Task Luz_EstadoSegunUmbral(decimal valor, string estadoEsperado)
    {
        var db = BaseDatosFalsa.EscenarioCompleto();

        var r = await Servicios.Lecturas(db).RegistrarLecturaAsync(Dto("LUZ", valor));

        Assert.True(r.Exito, r.Mensaje);
        Assert.Equal(estadoEsperado, r.Datos!.EstadoLectura);
        Assert.Equal(11, r.Datos.IdSensor);
    }

    [Theory]
    [InlineData(1025)]
    [InlineData(-5)]
    public async Task Luz_FueraDeRango_EsValidacion(decimal valor)
    {
        var r = await Servicios.Lecturas(BaseDatosFalsa.EscenarioCompleto()).RegistrarLecturaAsync(Dto("LUZ", valor));

        Assert.Equal(TipoError.Validacion, r.Error);
    }

    [Theory]
    [InlineData("TEMPERATURA", 24, "NORMAL")]
    [InlineData("TEMPERATURA", 18, "NORMAL")]
    [InlineData("TEMPERATURA", 30, "NORMAL")]
    [InlineData("TEMPERATURA", 17.9, "ALERTA")]
    [InlineData("TEMPERATURA", 30.1, "ALERTA")]
    [InlineData("HUMEDAD", 65.5, "NORMAL")]
    [InlineData("VOLTAJE", 4.98, "NORMAL")]
    [InlineData("CORRIENTE", -120, "NORMAL")]
    [InlineData("CORRIENTE", 4324, "NORMAL")]
    [InlineData("ACELERACION", 1.2, "NORMAL")]
    [InlineData("PESO", 512, "NORMAL")]
    public async Task SensoresNuevos_GuardanLecturaConEstadoCorrecto(string tipo, decimal valor, string estadoEsperado)
    {
        var db = BaseDatosFalsa.EscenarioCompleto();
        db.AgregarSensor(30, tipo);

        var r = await Servicios.Lecturas(db).RegistrarLecturaAsync(Dto(tipo, valor));

        Assert.True(r.Exito, r.Mensaje);
        Assert.Equal(estadoEsperado, r.Datos!.EstadoLectura);
        Assert.Equal(30, r.Datos.IdSensor);
        Assert.Equal(130, r.Datos.IdVariable);
    }

    /// <summary>Límites del peso (N3): >= 75 g NORMAL, 10 a 75 g ADVERTENCIA, menos de 10 g CRITICO.</summary>
    [Theory]
    [InlineData(120, "NORMAL")]
    [InlineData(75, "NORMAL")]
    [InlineData(74.99, "ADVERTENCIA")]
    [InlineData(40, "ADVERTENCIA")]
    [InlineData(10, "ADVERTENCIA")]
    [InlineData(9.99, "CRITICO")]
    [InlineData(0, "CRITICO")]
    public async Task Peso_EstadoSegunLimites(decimal valor, string estadoEsperado)
    {
        var db = BaseDatosFalsa.EscenarioCompleto();
        db.AgregarSensor(30, "PESO");

        var r = await Servicios.Lecturas(db).RegistrarLecturaAsync(Dto("PESO", valor));

        Assert.True(r.Exito, r.Mensaje);
        Assert.Equal(estadoEsperado, r.Datos!.EstadoLectura);
        Assert.Equal(estadoEsperado, Assert.Single(db.Lecturas).EstadoLectura);
    }

    /// <summary>Si N3 envía "estado", se guarda ese en lugar del calculado (aunque el valor diga otra cosa).</summary>
    [Theory]
    [InlineData(0, "ESPERANDO_CARGA", "ESPERANDO_CARGA")]
    [InlineData(0, "ESPERANDO CARGA", "ESPERANDO_CARGA")]   // como lo escribe el firmware
    [InlineData(0, "esperando_carga", "ESPERANDO_CARGA")]
    [InlineData(40, "NORMAL", "NORMAL")]
    [InlineData(120, "advertencia", "ADVERTENCIA")]
    [InlineData(5, "CRITICO", "CRITICO")]
    public async Task Peso_ConEstadoDelNodo_GuardaEseEstado(decimal valor, string estadoEnviado, string estadoEsperado)
    {
        var db = BaseDatosFalsa.EscenarioCompleto();
        db.AgregarSensor(30, "PESO");

        var r = await Servicios.Lecturas(db).RegistrarLecturaAsync(Dto("PESO", valor, estado: estadoEnviado));

        Assert.True(r.Exito, r.Mensaje);
        Assert.Equal(estadoEsperado, r.Datos!.EstadoLectura);
        Assert.Equal(estadoEsperado, Assert.Single(db.Lecturas).EstadoLectura);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Peso_EstadoVacio_SeCalcula(string estadoEnviado)
    {
        var db = BaseDatosFalsa.EscenarioCompleto();
        db.AgregarSensor(30, "PESO");

        var r = await Servicios.Lecturas(db).RegistrarLecturaAsync(Dto("PESO", 40, estado: estadoEnviado));

        Assert.True(r.Exito, r.Mensaje);
        Assert.Equal("ADVERTENCIA", r.Datos!.EstadoLectura);
    }

    [Theory]
    [InlineData("PESO", "LLENO")]
    [InlineData("PESO", "ALERTA")]
    [InlineData("TEMPERATURA", "NORMAL")]   // solo el PESO acepta estado
    public async Task EstadoNoPermitido_EsValidacionYNoGuardaNada(string tipo, string estadoEnviado)
    {
        var db = BaseDatosFalsa.EscenarioCompleto();
        db.AgregarSensor(30, tipo);

        var r = await Servicios.Lecturas(db).RegistrarLecturaAsync(Dto(tipo, 5, estado: estadoEnviado));

        Assert.Equal(TipoError.Validacion, r.Error);
        Assert.Empty(db.Lecturas);
    }

    [Theory]
    [InlineData("TEMPERATURA", 81)]
    [InlineData("HUMEDAD", 101)]
    [InlineData("VOLTAJE", -1)]
    [InlineData("CORRIENTE", 5001)]
    [InlineData("CORRIENTE", -13513.5)]
    [InlineData("ACELERACION", -17)]
    [InlineData("PESO", -1)]
    public async Task SensoresNuevos_FueraDeRango_EsValidacion(string tipo, decimal valor)
    {
        var db = BaseDatosFalsa.EscenarioCompleto();
        db.AgregarSensor(30, tipo);

        var r = await Servicios.Lecturas(db).RegistrarLecturaAsync(Dto(tipo, valor));

        Assert.Equal(TipoError.Validacion, r.Error);
        Assert.Empty(db.Lecturas);
    }

    [Fact]
    public async Task MacYTipoEnOtroFormato_SeAceptan()
    {
        var db = BaseDatosFalsa.EscenarioCompleto();

        var r = await Servicios.Lecturas(db).RegistrarLecturaAsync(Dto("movimiento", 1, mac: "aa-bb-cc-dd-ee-ff"));

        Assert.True(r.Exito, r.Mensaje);
    }

    [Fact]
    public async Task FaltaValor_EsValidacion()
    {
        var r = await Servicios.Lecturas(BaseDatosFalsa.EscenarioCompleto()).RegistrarLecturaAsync(Dto("MOVIMIENTO", null));

        Assert.Equal(TipoError.Validacion, r.Error);
    }

    [Fact]
    public async Task TipoSensorDesconocido_EsValidacion()
    {
        var r = await Servicios.Lecturas(BaseDatosFalsa.EscenarioCompleto()).RegistrarLecturaAsync(Dto("HUMO", 1));

        Assert.Equal(TipoError.Validacion, r.Error);
    }

    [Fact]
    public async Task MacNoRegistrada_EsNoEncontrado()
    {
        var r = await Servicios.Lecturas(BaseDatosFalsa.EscenarioCompleto()).RegistrarLecturaAsync(Dto("MOVIMIENTO", 1, mac: "11:22:33:44:55:66"));

        Assert.Equal(TipoError.NoEncontrado, r.Error);
    }

    [Fact]
    public async Task NodoInactivo_EsConflicto()
    {
        var db = BaseDatosFalsa.EscenarioCompleto();
        db.Nodos[0].EstadoNodo = "INACTIVO";

        var r = await Servicios.Lecturas(db).RegistrarLecturaAsync(Dto("MOVIMIENTO", 1));

        Assert.Equal(TipoError.Conflicto, r.Error);
        Assert.Empty(db.Lecturas);
    }

    [Fact]
    public async Task SinViajeEnCurso_EsConflicto()
    {
        var db = BaseDatosFalsa.EscenarioCompleto();
        db.Viajes[0].EstadoViaje = "FINALIZADO";

        var r = await Servicios.Lecturas(db).RegistrarLecturaAsync(Dto("MOVIMIENTO", 1));

        Assert.Equal(TipoError.Conflicto, r.Error);
        Assert.Empty(db.Lecturas);
    }

    [Fact]
    public async Task NodoSinEseSensor_EsNoEncontrado()
    {
        var db = BaseDatosFalsa.EscenarioCompleto();
        db.Sensores.RemoveAll(s => s.TipoSensor == "LUZ");

        var r = await Servicios.Lecturas(db).RegistrarLecturaAsync(Dto("LUZ", 100));

        Assert.Equal(TipoError.NoEncontrado, r.Error);
    }

    [Fact]
    public async Task SensorEnFalla_EsConflicto()
    {
        var db = BaseDatosFalsa.EscenarioCompleto();
        db.Sensores[0].EstadoSensor = "FALLA";

        var r = await Servicios.Lecturas(db).RegistrarLecturaAsync(Dto("MOVIMIENTO", 1));

        Assert.Equal(TipoError.Conflicto, r.Error);
    }

    [Fact]
    public async Task SensorSinVariableEnMide_EsConflicto()
    {
        var db = BaseDatosFalsa.EscenarioCompleto();
        db.Mide.RemoveAll(m => m.IdSensor == 10);

        var r = await Servicios.Lecturas(db).RegistrarLecturaAsync(Dto("MOVIMIENTO", 1));

        Assert.Equal(TipoError.Conflicto, r.Error);
    }

    [Fact]
    public async Task BaseDeDatosCaida_EsNoDisponible()
    {
        var db = BaseDatosFalsa.EscenarioCompleto();
        db.Caida = true;

        var r = await Servicios.Lecturas(db).RegistrarLecturaAsync(Dto("MOVIMIENTO", 1));

        Assert.Equal(TipoError.NoDisponible, r.Error);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1001)]
    public async Task ListarConLimiteInvalido_EsValidacion(int limite)
    {
        var r = await Servicios.Lecturas(BaseDatosFalsa.EscenarioCompleto()).ListarPorViajeAsync(5, limite);

        Assert.Equal(TipoError.Validacion, r.Error);
    }

    [Fact]
    public async Task ObtenerLecturaInexistente_EsNoEncontrado()
    {
        var r = await Servicios.Lecturas(BaseDatosFalsa.EscenarioCompleto()).ObtenerPorIdAsync(999);

        Assert.Equal(TipoError.NoEncontrado, r.Error);
    }
}
