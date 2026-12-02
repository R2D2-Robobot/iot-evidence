using WebApiNCapas.Business.Common;
using WebApiNCapas.Business.Tests.Fakes;
using WebApiNCapas.Entities.Dtos;

namespace WebApiNCapas.Business.Tests;

/// <summary>Acceso con tarjeta NFC/RFID: registro de la lectura (N4) e isAuthorizedAccess (N5).</summary>
public class AccesoServiceTests
{
    private static RegistrarAccesoDto Dto(string uid, string mac = BaseDatosFalsa.Mac) => new() { Mac = mac, Uid = uid };

    [Theory]
    [InlineData("792432A5")]
    [InlineData("79 24 32 a5")]   // como lo imprime el lector MFRC522
    [InlineData("79:24:32:A5")]
    public async Task Registrar_NormalizaElUidYUsaElViajeDelNodo(string uid)
    {
        var db = BaseDatosFalsa.EscenarioCompleto();

        var r = await Servicios.Accesos(db).RegistrarAccesoAsync(Dto(uid));

        Assert.True(r.Exito, r.Mensaje);
        Assert.Equal((5, "792432A5"), db.ConsultaRegistroAcceso);
    }

    [Fact]
    public async Task Registrar_Permitido_DaIsAuthorizedAccessPorUnMinuto()
    {
        var db = BaseDatosFalsa.EscenarioCompleto();

        var r = await Servicios.Accesos(db).RegistrarAccesoAsync(Dto("792432A5"));

        Assert.True(r.Exito, r.Mensaje);
        Assert.True(r.Datos!.IsAuthorizedAccess);
        Assert.Equal(60, r.Datos.SegundosVigencia);
    }

    [Fact]
    public async Task Registrar_Denegado_EsExitosoPeroSinAutorizacion()
    {
        var db = BaseDatosFalsa.EscenarioCompleto();
        db.AccesoRegistrado = new AccesoRegistradoDto { IdAcceso = 2, Resultado = "DENEGADO", Motivo = "Tarjeta no registrada" };

        var r = await Servicios.Accesos(db).RegistrarAccesoAsync(Dto("DEADBEEF"));

        Assert.True(r.Exito, r.Mensaje);
        Assert.False(r.Datos!.IsAuthorizedAccess);
        Assert.Equal(0, r.Datos.SegundosVigencia);
        Assert.Contains("DENEGADO", r.Mensaje);
    }

    [Theory]
    [InlineData("")]
    [InlineData("XYZ12345")]      // no es hexadecimal
    [InlineData("1234")]          // muy corto
    public async Task Registrar_UidInvalido_EsValidacionYNoConsultaLaBase(string uid)
    {
        var db = BaseDatosFalsa.EscenarioCompleto();

        var r = await Servicios.Accesos(db).RegistrarAccesoAsync(Dto(uid));

        Assert.Equal(TipoError.Validacion, r.Error);
        Assert.Null(db.ConsultaRegistroAcceso);
    }

    [Fact]
    public async Task Registrar_SinViajeEnCurso_EsConflicto()
    {
        var db = BaseDatosFalsa.EscenarioCompleto();
        db.Viajes.Clear();

        var r = await Servicios.Accesos(db).RegistrarAccesoAsync(Dto("792432A5"));

        Assert.Equal(TipoError.Conflicto, r.Error);
        Assert.Null(db.ConsultaRegistroAcceso);
    }

    [Theory]
    [InlineData(true, 42)]
    [InlineData(false, 0)]
    public async Task Estado_DevuelveIsAuthorizedAccessDelViaje(bool autorizado, int segundos)
    {
        var db = BaseDatosFalsa.EscenarioCompleto();
        db.EstadoAcceso = new EstadoAccesoDto { IdViaje = 5, IsAuthorizedAccess = autorizado, SegundosRestantes = segundos };

        var r = await Servicios.Accesos(db).ObtenerEstadoAccesoAsync(BaseDatosFalsa.Mac);

        Assert.True(r.Exito, r.Mensaje);
        Assert.Equal(autorizado, r.Datos!.IsAuthorizedAccess);
        Assert.Equal((5, 60), db.ConsultaEstadoAcceso);   // viaje del nodo y vigencia de 60 s
    }

    [Fact]
    public async Task Estado_MacNoRegistrada_EsNoEncontrado()
    {
        var r = await Servicios.Accesos(BaseDatosFalsa.EscenarioCompleto()).ObtenerEstadoAccesoAsync("11:22:33:44:55:66");

        Assert.Equal(TipoError.NoEncontrado, r.Error);
    }

    [Fact]
    public async Task BaseDeDatosCaida_EsNoDisponible()
    {
        var db = BaseDatosFalsa.EscenarioCompleto();
        db.Caida = true;

        var r = await Servicios.Accesos(db).ObtenerEstadoAccesoAsync(BaseDatosFalsa.Mac);

        Assert.Equal(TipoError.NoDisponible, r.Error);
    }
}
