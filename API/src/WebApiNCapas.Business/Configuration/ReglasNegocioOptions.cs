namespace WebApiNCapas.Business.Configuration;

/// <summary>
/// Reglas configurables desde la sección "ReglasNegocio" de appsettings.json.
/// Si la sección no existe, se usan los valores por defecto de abajo.
/// </summary>
public class ReglasNegocioOptions
{
    public const string Seccion = "ReglasNegocio";

    /// <summary>Lectura de luz (ADC) a partir de la cual se marca ALERTA (caja abierta).</summary>
    public int UmbralLuzAlerta { get; set; } = 600;

    /// <summary>Valor máximo válido de la fotorresistencia (analogRead del ESP8266 en A0 devuelve 0-1024).</summary>
    public int RangoLuzMaximo { get; set; } = 1024;

    /// <summary>
    /// Temperatura mínima (°C); por debajo la lectura es ALERTA. Hoy 18, igual que TEMP_MIN de N1
    /// (umbrales de prueba a temperatura ambiente; la vacuna real usa 2).
    /// </summary>
    public decimal TemperaturaMinima { get; set; } = 18;

    /// <summary>
    /// Temperatura máxima (°C); por encima la lectura es ALERTA. Hoy 30, igual que TEMP_MAX de N1
    /// (arriba de esto se enciende el ventilador; la vacuna real usa 8).
    /// </summary>
    public decimal TemperaturaMaxima { get; set; } = 30;

    /// <summary>
    /// Minutos que una lectura de temperatura cuenta para el problema de temperatura de la caja.
    /// Los nodos despiertan cada 60 s, así que 5 minutos tolera algunos ciclos perdidos.
    /// </summary>
    public int TemperaturaVigenciaMinutos { get; set; } = 5;

    /// <summary>Peso (g) a partir del cual la lectura es NORMAL: la caja tiene su carga completa.</summary>
    public decimal PesoNormalMinimo { get; set; } = 75;

    /// <summary>
    /// Peso (g) a partir del cual la lectura es ADVERTENCIA (hasta PesoNormalMinimo, sin incluirlo).
    /// Por debajo de este valor la lectura es CRITICO.
    /// </summary>
    public decimal PesoAdvertenciaMinimo { get; set; } = 10;

    /// <summary>
    /// Segundos que dura isAuthorizedAccess después de leer una tarjeta autorizada (N4).
    /// Si N5 detecta la apertura dentro de ese tiempo, la registra como APERTURA_AUTORIZADA.
    /// </summary>
    public int AccesoAutorizadoSegundos { get; set; } = 60;

    /// <summary>Registros que devuelve un listado si no se indica límite.</summary>
    public int LimiteListadoPorDefecto { get; set; } = 100;

    /// <summary>Máximo de registros que se permite pedir en un listado.</summary>
    public int LimiteListadoMaximo { get; set; } = 1000;
}
