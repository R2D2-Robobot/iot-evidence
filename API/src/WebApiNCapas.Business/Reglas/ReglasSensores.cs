using WebApiNCapas.Business.Configuration;
using WebApiNCapas.Business.Constants;
using E = WebApiNCapas.Business.Constants.Catalogos.EstadosLectura;
using T = WebApiNCapas.Business.Constants.Catalogos.TiposSensor;

namespace WebApiNCapas.Business.Reglas;

/// <summary>
/// Regla de un tipo de sensor: rango de valores válidos (inclusivo) y el estado con que se guarda la lectura.
/// </summary>
/// <param name="Minimo">Valor mínimo aceptado.</param>
/// <param name="Maximo">Valor máximo aceptado.</param>
/// <param name="Estado">Devuelve el estado_lectura del valor (Catalogos.EstadosLectura).</param>
/// <param name="SoloEnteros">true si el valor no puede tener decimales (por ejemplo, el PIR).</param>
public sealed record ReglaSensor(decimal Minimo, decimal Maximo, Func<decimal, string> Estado, bool SoloEnteros = false)
{
    /// <summary>Devuelve el mensaje de error, o null si el valor es válido.</summary>
    public string? Validar(string tipoSensor, decimal valor)
    {
        if (valor < Minimo || valor > Maximo || (SoloEnteros && valor != decimal.Truncate(valor)))
        {
            var enteros = SoloEnteros ? "enteros " : "";
            return $"El sensor {tipoSensor.ToUpperInvariant()} acepta valores {enteros}de {Minimo} a {Maximo}.";
        }
        return null;
    }
}

/// <summary>
/// Una regla por cada tipo de sensor que acepta la API.
/// Para agregar un sensor nuevo: su constante en Catalogos.TiposSensor y una línea aquí.
/// </summary>
public static class ReglasSensores
{
    /// <summary>ALERTA si se cumple la condición; si no, NORMAL.</summary>
    private static Func<decimal, string> AlertaSi(Func<decimal, bool> condicion) =>
        v => condicion(v) ? E.Alerta : E.Normal;

    private static readonly Func<decimal, string> SinAlerta = _ => E.Normal;

    /// <summary>PESO: NORMAL desde PesoNormalMinimo, ADVERTENCIA desde PesoAdvertenciaMinimo, CRITICO abajo.</summary>
    private static Func<decimal, string> EstadoPeso(ReglasNegocioOptions o) =>
        v => v >= o.PesoNormalMinimo ? E.Normal
           : v >= o.PesoAdvertenciaMinimo ? E.Advertencia
           : E.Critico;

    public static IReadOnlyDictionary<string, ReglaSensor> Crear(ReglasNegocioOptions o) =>
        new Dictionary<string, ReglaSensor>(Catalogos.Comparador)
        {
            // PIR: 1 = movimiento detectado
            [T.Movimiento]  = new(0, 1, AlertaSi(v => v == 1), SoloEnteros: true),
            // LDR: analogRead del ESP8266 (0-1024); mucha luz = caja abierta
            [T.Luz]         = new(0, o.RangoLuzMaximo, AlertaSi(v => v >= o.UmbralLuzAlerta)),
            // DHT11, en °C: fuera del rango de la vacuna (2-8 °C por defecto) = ALERTA
            [T.Temperatura] = new(-40, 80, AlertaSi(v => v < o.TemperaturaMinima || v > o.TemperaturaMaxima)),
            // DHT11, en %
            [T.Humedad]     = new(0, 100, SinAlerta),
            // Voltaje en V (0-26, rango de un INA219); hoy ningún nodo lo envía
            [T.Voltaje]     = new(0, 26, SinAlerta),
            // ACS712-05B (N1, en A0), en mA: mide ±5 A. Un valor fuera de rango indica
            // una falla del sensor (por ejemplo A0 en 0 daría unos -13500 mA).
            [T.Corriente]   = new(-5000, 5000, SinAlerta),
            // HW-013, en g
            [T.Aceleracion] = new(-16, 16, SinAlerta),
            // HX711 + celda de carga (N3), en g, no negativo: >= 75 NORMAL, 10-75 ADVERTENCIA, < 10 CRITICO
            [T.Peso]        = new(0, 99_999_999.99m, EstadoPeso(o))
        };
}
