/*
  PIR-testing-wake - Depuración del PIR CON el circuito de despertar (deep sleep), SIN WiFi.

  Hace el mismo ciclo que N5, pero sin radio y midiendo todo:
    deep sleep 60 s  ->  despierta (temporizador por D0, o PIR por el circuito a RST)
    ->  clasifica el despertar  ->  mide los pulsos del PIR  ->  vuelve a dormir

  Clasificación de cada arranque, por el TIEMPO REAL DORMIDO (contador RTC del ESP8266,
  que sigue contando durante el deep sleep) y no solo por el nivel del PIR:
    ENERGIA         encendido de la placa (las estadísticas empiezan de cero; el PIR calienta ~60 s)
    A_MITAD_CICLO   el ciclo anterior no terminó: algo reinició la placa mientras estaba despierta
    TEMPORIZADOR    durmió ~60 s -> lo despertó D0. Si además el PIR estaba en HIGH, se avisa:
                    el PIR estaba alto pero NO fue quien lo despertó.
    PIR             despertó ANTES de tiempo y el PIR estaba en HIGH -> lo despertó el circuito del PIR
    TEMPRANO_SIN_PIR  despertó antes de tiempo con el PIR en LOW -> pulso en RST sin detección (glitch)
  Si el contador RTC no sirve (se reinició), se usa el criterio anterior (nivel del PIR) y se marca
  como "sin tiempo".

  Para cada despertar por PIR mide cuánto dura el pulso que lo despertó:
    >= 100 ms  detección real (el HC-SR501 mantiene HIGH ~1-9 s)
    <  100 ms  glitch (un pulso tan corto no es una detección del PIR)

  Las estadísticas se guardan en la memoria RTC: sobreviven al deep sleep y a RST,
  y se reinician al cortar la energía.

  El monitor muestra la hora de la computadora en cada línea (monitor_filters = time),
  así se ve si un despertar "TEMPORIZADOR" llegó antes de los 60 s.

  Conexiones (las de N5):
    PIR OUT -> D2 y al circuito de despertar (1 uF -> transistor -> RST)
    D0 -> diodo 1N5819 -> RST        LED RGB: D8 rojo, D6 verde, D7 azul

  LED al despertar: rojo = PIR, verde = temporizador, azul = otro (energía, RST, a mitad de ciclo).
  Después, el LED azul sigue a la salida del PIR mientras el nodo está despierto.

  Cargar (desconectar el circuito del PIR y el diodo de D0 durante la carga):
    pio run -e PIR-testing-wake -t upload
    pio device monitor -e PIR-testing-wake
  Comando (solo mientras está despierto): r = reiniciar estadísticas
*/

#include <Arduino.h>
#include <ESP8266WiFi.h>
extern "C" {
#include "user_interface.h"   // system_get_rtc_time, system_rtc_clock_cali_proc
}

// --- Pines ---
#define PIR_PIN        D2   // GPIO4: PIR OUT en el nodo de entrada del capacitor de 1 uF (como el esquemático de referencia)
#define LED_ROJO_PIN   D8
#define LED_VERDE_PIN  D6
#define LED_AZUL_PIN   D7

// --- Ajustes ---
const uint64_t SUENO_US          = 60ULL * 1000000ULL;  // igual que N5
const uint32_t DESPIERTO_MIN_MS  = 10000;               // tiempo mínimo despierto midiendo
const uint32_t DESPIERTO_MAX_MS  = 20000;               // espera máxima a que el PIR baje antes de dormir
const uint32_t PULSO_CORTO_MS    = 100;
const uint64_t UMBRAL_TEMPRANO_US = SUENO_US * 85 / 100;   // durmió menos del 85 % (51 s) = despertó antes de tiempo

// --- Estadísticas en memoria RTC ---
struct DatosRTC {
  uint32_t marca;
  uint32_t ocupado;             // 1 mientras el nodo está despierto; si arranca con 1, el ciclo se interrumpió
  uint32_t arranques;
  uint32_t porPir;
  uint32_t porPirGlitch;        // despertares por PIR cuyo pulso duró < 100 ms
  uint32_t porTemporizador;
  uint32_t pirAltoEnTemporizador;   // despertó por tiempo pero el PIR estaba en HIGH
  uint32_t tempranoSinPir;
  uint32_t aMitadCiclo;
  uint32_t sinTiempo;           // despertares en los que el contador RTC no se pudo usar
  uint32_t pulsosDespierto;     // pulsos del PIR que llegaron mientras estaba despierto
  uint32_t pulsosCortosDespierto;
  uint32_t ticksAlDormir;       // system_get_rtc_time() justo antes de dormir
  uint32_t caliAlDormir;        // system_rtc_clock_cali_proc(): us por tick en formato Q12
  uint32_t pirAlDormir;         // nivel del PIR justo antes de dormir
  uint32_t durmioValido;        // 1 si ticksAlDormir es válido
};
const uint32_t MARCA_VALIDA = 0x9E1AA4E6;   // cambia si cambia la estructura
DatosRTC rtc;

// --- Pulsos capturados por la interrupción ---
struct Pulso { uint32_t inicioMs; uint32_t duracionUs; bool inicial; };
const uint8_t TAM_BUFFER = 32;
volatile Pulso buffer[TAM_BUFFER];
volatile uint8_t cabeza = 0, cola = 0;
volatile uint32_t subidaUs = 0, subidaMs = 0;
volatile bool enAlto = false;
volatile bool pulsoInicial = false;   // el pulso que estaba en HIGH al arrancar

void IRAM_ATTR alCambiarPir() {
  uint32_t ahoraUs = micros();
  if (digitalRead(PIR_PIN) == HIGH) {
    subidaUs = ahoraUs;
    subidaMs = millis();
    enAlto = true;
    pulsoInicial = false;
  } else if (enAlto) {
    enAlto = false;
    uint8_t siguiente = (cabeza + 1) % TAM_BUFFER;
    if (siguiente == cola) return;
    buffer[cabeza].inicioMs = subidaMs;
    buffer[cabeza].duracionUs = ahoraUs - subidaUs;
    buffer[cabeza].inicial = pulsoInicial;
    cabeza = siguiente;
  }
}

void guardarRtc() {
  ESP.rtcUserMemoryWrite(0, (uint32_t*)&rtc, sizeof(rtc));
}

void ledColor(bool r, bool g, bool b) {
  digitalWrite(LED_ROJO_PIN, r ? HIGH : LOW);
  digitalWrite(LED_VERDE_PIN, g ? HIGH : LOW);
  digitalWrite(LED_AZUL_PIN, b ? HIGH : LOW);
}

String formatoDuracion(uint32_t us) {
  if (us < 1000) return String(us) + " us";
  if (us < 1000000) return String(us / 1000.0, 1) + " ms";
  return String(us / 1000000.0, 2) + " s";
}

void imprimirAcumulado() {
  Serial.println("----- Acumulado desde el último corte de energía -----");
  Serial.printf("Arranques: %lu | PIR (temprano): %lu (glitch < 100 ms: %lu) | temporizador: %lu (con PIR en HIGH: %lu)\n",
                (unsigned long)rtc.arranques, (unsigned long)rtc.porPir, (unsigned long)rtc.porPirGlitch,
                (unsigned long)rtc.porTemporizador, (unsigned long)rtc.pirAltoEnTemporizador);
  Serial.printf("Temprano sin PIR: %lu | a mitad de ciclo: %lu | sin tiempo RTC: %lu | pulsos despierto: %lu (cortos: %lu)\n",
                (unsigned long)rtc.tempranoSinPir, (unsigned long)rtc.aMitadCiclo, (unsigned long)rtc.sinTiempo,
                (unsigned long)rtc.pulsosDespierto, (unsigned long)rtc.pulsosCortosDespierto);
  Serial.println("------------------------------------------------------");
}

void setup() {
  // 1. Leer el PIR antes que nada (igual que N5)
  pinMode(PIR_PIN, INPUT);
  bool pirAlArrancar = digitalRead(PIR_PIN) == HIGH;
  uint32_t inicioUs = micros();

  pinMode(LED_ROJO_PIN, OUTPUT);
  pinMode(LED_VERDE_PIN, OUTPUT);
  pinMode(LED_AZUL_PIN, OUTPUT);
  ledColor(false, false, false);

  // 2. WiFi apagado
  WiFi.mode(WIFI_OFF);
  WiFi.forceSleepBegin();
  delay(1);

  Serial.begin(115200);
  Serial.println();

  // 3. Estadísticas
  uint32_t razon = ESP.getResetInfoPtr()->reason;
  ESP.rtcUserMemoryRead(0, (uint32_t*)&rtc, sizeof(rtc));
  bool energia = rtc.marca != MARCA_VALIDA || razon == REASON_DEFAULT_RST;
  if (energia) {
    memset(&rtc, 0, sizeof(rtc));
    rtc.marca = MARCA_VALIDA;
  }
  bool cicloInterrumpido = !energia && rtc.ocupado == 1;
  rtc.arranques++;

  // Tiempo real dormido: diferencia del contador RTC, convertido a us con la calibración guardada
  uint32_t ticksAhora = system_get_rtc_time();
  bool tiempoValido = !energia && !cicloInterrumpido && rtc.durmioValido == 1 && ticksAhora > rtc.ticksAlDormir;
  uint64_t durmioUs = 0;
  if (tiempoValido) {
    durmioUs = ((uint64_t)(ticksAhora - rtc.ticksAlDormir) * rtc.caliAlDormir) >> 12;
  }
  bool pirAlDormir = rtc.pirAlDormir == 1;

  // 4. Clasificar el despertar
  const char* tipo;
  if (energia) {
    tipo = "ENERGIA";
  } else if (cicloInterrumpido) {
    tipo = "A_MITAD_CICLO";
    rtc.aMitadCiclo++;
  } else if (tiempoValido && durmioUs >= UMBRAL_TEMPRANO_US) {
    tipo = "TEMPORIZADOR";
    rtc.porTemporizador++;
    if (pirAlArrancar) rtc.pirAltoEnTemporizador++;
  } else if (tiempoValido) {
    if (pirAlArrancar) {
      tipo = "PIR";
      rtc.porPir++;
    } else {
      tipo = "TEMPRANO_SIN_PIR";
      rtc.tempranoSinPir++;
    }
  } else {
    // Sin contador RTC confiable: criterio anterior (nivel del PIR)
    rtc.sinTiempo++;
    if (pirAlArrancar) {
      tipo = "PIR";
      rtc.porPir++;
    } else {
      tipo = "TEMPORIZADOR";
      rtc.porTemporizador++;
    }
  }
  rtc.ocupado = 1;
  rtc.durmioValido = 0;
  guardarRtc();

  // LED según el tipo de despertar
  bool esPir = strcmp(tipo, "PIR") == 0;
  bool esTemporizador = strcmp(tipo, "TEMPORIZADOR") == 0;
  ledColor(esPir, esTemporizador, !esPir && !esTemporizador);

  Serial.println("==================================================");
  Serial.printf("Arranque #%lu  ->  %s\n", (unsigned long)rtc.arranques, tipo);
  Serial.printf("Razón de reinicio: %s (%lu) | PIR al arrancar: %s\n",
                ESP.getResetReason().c_str(), (unsigned long)razon, pirAlArrancar ? "HIGH" : "LOW");
  if (energia) {
    Serial.println("Encendido: estadísticas en cero. El PIR necesita ~60 s de calentamiento.");
  }
  if (cicloInterrumpido) {
    Serial.printf("El ciclo anterior se interrumpió: un pulso reinició la placa estando despierta (PIR ahora: %s).\n",
                  pirAlArrancar ? "HIGH" : "LOW");
  }
  if (tiempoValido) {
    Serial.printf("Durmió %.1f s (esperado %.0f s; antes de %.0f s se considera despertar temprano)\n",
                  durmioUs / 1e6, SUENO_US / 1e6, UMBRAL_TEMPRANO_US / 1e6);
  } else if (!energia) {
    Serial.println("Tiempo dormido desconocido (contador RTC reiniciado): clasificado por el nivel del PIR.");
  }
  if (!energia) {
    Serial.printf("PIR al dormir: %s -> PIR al despertar: %s\n",
                  pirAlDormir ? "HIGH" : "LOW", pirAlArrancar ? "HIGH" : "LOW");
  }
  if (esTemporizador && pirAlArrancar) {
    Serial.println("AVISO: el PIR estaba en HIGH, pero lo despertó el TEMPORIZADOR, no el PIR.");
    if (pirAlDormir) {
      Serial.println("       Ya estaba en HIGH al dormir: sin un flanco de subida el circuito no puede despertar al nodo.");
      Serial.println("       Revisar si el PIR se queda pegado en HIGH (medir D2 con el multímetro mientras duerme).");
    } else {
      Serial.println("       Al dormir estaba en LOW: el PIR se activó justo al despertar (posible ruido de arranque).");
    }
  }

  // 5. Medir pulsos (incluido el que despertó al nodo, si sigue en HIGH)
  if (pirAlArrancar) {
    subidaUs = inicioUs;
    subidaMs = 0;
    enAlto = true;
    pulsoInicial = true;
  }
  attachInterrupt(digitalPinToInterrupt(PIR_PIN), alCambiarPir, CHANGE);
  delay(200);
  ledColor(false, false, false);

  // Si el PIR ya había bajado antes de activar la interrupción, el pulso inicial fue muy corto
  if (pirAlArrancar && digitalRead(PIR_PIN) == LOW && enAlto) {
    noInterrupts();
    enAlto = false;
    uint8_t siguiente = (cabeza + 1) % TAM_BUFFER;
    if (siguiente != cola) {
      buffer[cabeza].inicioMs = 0;
      buffer[cabeza].duracionUs = micros() - inicioUs;   // cota superior
      buffer[cabeza].inicial = true;
      cabeza = siguiente;
    }
    interrupts();
  }

  // 6. Quedarse despierto: mínimo DESPIERTO_MIN_MS y hasta que el PIR baje (máx. DESPIERTO_MAX_MS)
  bool inicialMedido = !pirAlArrancar;
  while (true) {
    uint32_t ahora = millis();
    digitalWrite(LED_AZUL_PIN, digitalRead(PIR_PIN) == HIGH ? HIGH : LOW);

    while (true) {
      noInterrupts();
      if (cola == cabeza) { interrupts(); break; }
      uint32_t inicioMs = buffer[cola].inicioMs;
      uint32_t duracionUs = buffer[cola].duracionUs;
      bool inicial = buffer[cola].inicial;
      cola = (cola + 1) % TAM_BUFFER;
      interrupts();

      bool corto = duracionUs < PULSO_CORTO_MS * 1000;
      if (inicial) {
        inicialMedido = true;
        if (esPir && corto) rtc.porPirGlitch++;
        Serial.printf("Pulso que despertó al nodo: %s  %s\n", formatoDuracion(duracionUs).c_str(),
                      corto ? "<-- GLITCH (no es una detección real)" : "(detección real)");
      } else {
        rtc.pulsosDespierto++;
        if (corto) rtc.pulsosCortosDespierto++;
        Serial.printf("[+%lu ms] Pulso estando despierto: %s  %s\n", (unsigned long)inicioMs,
                      formatoDuracion(duracionUs).c_str(), corto ? "<-- CORTO" : "(detección completa)");
      }
      guardarRtc();
    }

    while (Serial.available()) {
      char c = Serial.read();
      if (c == 'r' || c == 'R') {
        memset(&rtc, 0, sizeof(rtc));
        rtc.marca = MARCA_VALIDA;
        rtc.ocupado = 1;
        guardarRtc();
        Serial.println("--- Estadísticas reiniciadas ---");
      }
    }

    bool pirBajo = digitalRead(PIR_PIN) == LOW;
    if (ahora >= DESPIERTO_MIN_MS && pirBajo && inicialMedido) break;
    if (ahora >= DESPIERTO_MAX_MS) {
      if (!pirBajo) Serial.println("Aviso: el PIR sigue en HIGH después de 20 s; se duerme igual.");
      break;
    }
    delay(5);
  }

  // 7. Cerrar el ciclo y dormir
  detachInterrupt(digitalPinToInterrupt(PIR_PIN));
  imprimirAcumulado();
  rtc.pirAlDormir = digitalRead(PIR_PIN) == HIGH ? 1 : 0;
  rtc.caliAlDormir = system_rtc_clock_cali_proc();
  rtc.ticksAlDormir = system_get_rtc_time();
  rtc.durmioValido = 1;
  rtc.ocupado = 0;
  guardarRtc();
  Serial.printf("PIR al dormir: %s\n", rtc.pirAlDormir ? "HIGH" : "LOW");
  ledColor(false, false, false);
  Serial.println("Deep sleep 60 s (o hasta que el PIR lo despierte)...");
  Serial.flush();
  ESP.deepSleep(SUENO_US);
}

void loop() {
  // No se llega aquí: el nodo duerme al final de setup() y al despertar vuelve a setup().
}
