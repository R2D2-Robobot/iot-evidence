using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using WebApiNCapas.Business.Configuration;
using WebApiNCapas.Business.Context;
using WebApiNCapas.Business.Services;

namespace WebApiNCapas.Business.Tests.Fakes;

/// <summary>Crea los servicios reales conectados a los repositorios falsos.</summary>
public static class Servicios
{
    private static ContextoNodoResolver Resolver(BaseDatosFalsa db) =>
        new(new NodoRepositoryFalso(db), new ActuadorRepositoryFalso(db), NullLogger<ContextoNodoResolver>.Instance);

    private static IOptions<ReglasNegocioOptions> Reglas() => Options.Create(new ReglasNegocioOptions());

    public static LecturaService Lecturas(BaseDatosFalsa db) =>
        new(Resolver(db), new LecturaRepositoryFalso(db), Reglas(), NullLogger<LecturaService>.Instance);

    public static EventoService Eventos(BaseDatosFalsa db) =>
        new(Resolver(db), new EventoRepositoryFalso(db), new ActuadorRepositoryFalso(db), Reglas(), NullLogger<EventoService>.Instance);

    public static NodoService Nodos(BaseDatosFalsa db) =>
        new(Resolver(db), new LecturaRepositoryFalso(db), Reglas(), NullLogger<NodoService>.Instance);

    public static AccesoService Accesos(BaseDatosFalsa db) =>
        new(Resolver(db), new AccesoRepositoryFalso(db), Reglas(), NullLogger<AccesoService>.Instance);
}
