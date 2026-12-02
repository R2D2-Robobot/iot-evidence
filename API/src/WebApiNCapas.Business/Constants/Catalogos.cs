namespace WebApiNCapas.Business.Constants;

/// <summary>
/// Valores permitidos que la base de datos no valida por sí sola (tipos de sensor,
/// actuador y evento) y los estados que usa la lógica de negocio.
/// Las comparaciones no distinguen mayúsculas/minúsculas, igual que MySQL.
/// </summary>
public static class Catalogos
{
    public static readonly StringComparer Comparador = StringComparer.OrdinalIgnoreCase;

    /// <summary>
    /// Valores de sensor.tipo_sensor. El rango válido y la regla de ALERTA de cada uno
    /// están en Reglas/ReglasSensores.cs: un tipo solo se acepta si tiene regla ahí.
    /// </summary>
    public static class TiposSensor
    {
        public const string Movimiento = "MOVIMIENTO";     // PIR
        public const string Luz = "LUZ";                   // Fotorresistencia (LDR)
        public const string Temperatura = "TEMPERATURA";   // DHT11
        public const string Humedad = "HUMEDAD";           // DHT11
        public const string Voltaje = "VOLTAJE";           // Reservado (por ejemplo INA219); ningún nodo lo usa hoy
        public const string Corriente = "CORRIENTE";       // ACS712-05B (N1)
        public const string Aceleracion = "ACELERACION";   // HW-013
        public const string Peso = "PESO";                 // Sensor de peso
    }

    /// <summary>Valores de actuador.tipo_actuador.</summary>
    public static class TiposActuador
    {
        public const string Led = "LED";
        public const string Buzzer = "BUZZER";
        public const string Ventilador = "VENTILADOR";

        public static readonly HashSet<string> Todos = new(Comparador) { Led, Buzzer, Ventilador };
    }

    /// <summary>Valores de evento.tipo_evento.</summary>
    public static class TiposEvento
    {
        public const string NodoIniciado = "NODO_INICIADO";
        public const string MovimientoDetectado = "MOVIMIENTO_DETECTADO";
        public const string CajaAbierta = "CAJA_ABIERTA";
        public const string AlarmaApagada = "ALARMA_APAGADA";
        public const string TemperaturaAlta = "TEMPERATURA_ALTA";                 // N1: enciende el ventilador
        public const string TemperaturaBaja = "TEMPERATURA_BAJA";                 // N1: enciende el LED
        public const string TemperaturaNormalizada = "TEMPERATURA_NORMALIZADA";   // N1: apaga el ventilador
        public const string HumedadAlta = "HUMEDAD_ALTA";                         // N1: sin actuador
        public const string PesoNormal = "PESO_NORMAL";                           // N3: la caja tiene su carga completa
        public const string PesoBajo = "PESO_BAJO";                               // N3: posible retiro de medicamentos
        public const string AlarmaPeso = "ALARMA_PESO";                           // N3: peso por debajo del límite crítico
        public const string AperturaAutorizada = "APERTURA_AUTORIZADA";           // N5: caja abierta con isAuthorizedAccess = true
        public const string AperturaNoAutorizada = "APERTURA_NO_AUTORIZADA";      // N5: caja abierta sin tarjeta autorizada (LED rojo)
        public const string GolpeDetectado = "GOLPE_DETECTADO";                   // N4: cambio brusco en el acelerómetro

        public static readonly HashSet<string> Todos = new(Comparador)
        {
            NodoIniciado, MovimientoDetectado, CajaAbierta, AlarmaApagada,
            TemperaturaAlta, TemperaturaBaja, TemperaturaNormalizada, HumedadAlta,
            PesoNormal, PesoBajo, AlarmaPeso, AperturaAutorizada, AperturaNoAutorizada, GolpeDetectado
        };
    }

    /// <summary>Acción que reporta el nodo y el estado de actuador que le corresponde.</summary>
    public static class Acciones
    {
        public const string Encender = "ENCENDER";
        public const string Apagar = "APAGAR";

        public static readonly Dictionary<string, string> EstadoResultante = new(Comparador)
        {
            [Encender] = EstadosActuador.Encendido,
            [Apagar] = EstadosActuador.Apagado
        };
    }

    /// <summary>Valores de actuador.estado_actual (CHECK chk_actuador_estado).</summary>
    public static class EstadosActuador
    {
        public const string Encendido = "ENCENDIDO";
        public const string Apagado = "APAGADO";
        public const string Falla = "FALLA";
    }

    /// <summary>
    /// Valores de lectura.estado_lectura (CHECK chk_lectura_estado).
    /// La mayoría de los sensores usa NORMAL / ALERTA; el PESO usa NORMAL / ADVERTENCIA / CRITICO.
    /// </summary>
    public static class EstadosLectura
    {
        public const string Normal = "NORMAL";
        public const string Alerta = "ALERTA";
        public const string Advertencia = "ADVERTENCIA";   // PESO: entre el límite crítico y el normal
        public const string Critico = "CRITICO";           // PESO: por debajo del límite crítico
        public const string EsperandoCarga = "ESPERANDO_CARGA";   // PESO: el nodo aún no detecta la caja cargada
        public const string Error = "ERROR";
    }

    /// <summary>Estado que deben tener el nodo y el sensor para aceptar datos.</summary>
    public const string EstadoActivo = "ACTIVO";

    /// <summary>Estado del viaje al que se asocian las lecturas y eventos.</summary>
    public const string ViajeEnCurso = "EN_CURSO";
}
