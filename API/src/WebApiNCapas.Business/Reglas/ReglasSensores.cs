using WebApiNCapas.Business.Configuration;
using WebApiNCapas.Business.Constants;
using T = WebApiNCapas.Business.Constants.Catalogos.TiposSensor;

namespace WebApiNCapas.Business.Reglas;

/// <summary>
/// Regla de un tipo de sensor: rango de valores válidos (inclusivo) y cuándo la lectura es ALERTA.
/// </summary>
/// <param name="Minimo">Valor mínimo aceptado.</param>
/// <param name="Maximo">Valor máximo aceptado.</param>
/// <param name="EsAlerta">Devuelve true si el valor debe guardarse como ALERTA.</param>
/// <param name="SoloEnteros">true si el valor no puede tener decimales (por ejemplo, el PIR).</param>
public sealed record ReglaSensor(decimal Minimo, decimal Maximo, Func<decimal, bool> EsAlerta, bool SoloEnteros = false)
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
    private static bool SinAlerta(decimal _) => false;

    public static IReadOnlyDictionary<string, ReglaSensor> Crear(ReglasNegocioOptions o) =>
        new Dictionary<string, ReglaSensor>(Catalogos.Comparador)
        {
            // PIR: 1 = movimiento detectado
            [T.Movimiento]  = new(0, 1, v => v == 1, SoloEnteros: true),
            // LDR: analogRead del ESP8266 (0-1024); mucha luz = caja abierta
            [T.Luz]         = new(0, o.RangoLuzMaximo, v => v >= o.UmbralLuzAlerta),
            // DHT11, en °C: fuera del rango de la vacuna (2-8 °C por defecto) = ALERTA
            [T.Temperatura] = new(-40, 80, v => v < o.TemperaturaMinima || v > o.TemperaturaMaxima),
            // DHT11, en %
            [T.Humedad]     = new(0, 100, SinAlerta),
            // INA219: voltaje del bus en V (0-26) y corriente en mA (±3200 con shunt de 0.1 Ω)
            [T.Voltaje]     = new(0, 26, SinAlerta),
            [T.Corriente]   = new(-3200, 3200, SinAlerta),
            // HW-013, en g
            [T.Aceleracion] = new(-16, 16, SinAlerta),
            // Sensor de peso: valor crudo, no negativo (modelo por confirmar)
            [T.Peso]        = new(0, 99_999_999.99m, SinAlerta)
        };
}
