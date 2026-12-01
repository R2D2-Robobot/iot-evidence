namespace WebApiNCapas.Entities.Dtos;

/// <summary>
/// Problema de temperatura de la caja, calculado por sp_temperature_status_by_trip
/// con la última lectura de cada sensor de temperatura del viaje (por ejemplo N1 y N2).
/// </summary>
public class EstadoTemperaturaDto
{
    /// <summary>ALTA, BAJA, NORMAL o SIN_DATOS.</summary>
    public string Problema { get; set; } = string.Empty;

    public decimal? TemperaturaMaxima { get; set; }
    public decimal? TemperaturaMinima { get; set; }
    public decimal? TemperaturaPromedio { get; set; }

    /// <summary>Sensores con una lectura reciente (dentro de la vigencia).</summary>
    public int SensoresConDatos { get; set; }

    /// <summary>Última lectura de cada nodo, por ejemplo "N1=5.40, N2=9.10".</summary>
    public string? Detalle { get; set; }

    /// <summary>Hora de la lectura más vieja que se usó.</summary>
    public DateTime? LecturaMasAntigua { get; set; }

    public decimal RangoMinimo { get; set; }
    public decimal RangoMaximo { get; set; }

    /// <summary>VACUNA si el rango salió de las vacunas del viaje; CONFIGURACION si salió de appsettings.</summary>
    public string OrigenRango { get; set; } = string.Empty;

    public int IdViaje { get; set; }
}
