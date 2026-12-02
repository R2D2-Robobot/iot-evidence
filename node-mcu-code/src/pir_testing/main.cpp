/*
  PIR-testing - Depuración del sensor PIR (HC-SR501) en el NodeMCU de N5, SIN WiFi.

  Objetivo: medir cada pulso de la salida del PIR (incluso los muy cortos que un
  multímetro no ve) para distinguir detecciones reales de disparos falsos.

  - El WiFi queda APAGADO todo el tiempo (sin ruido de radio).
  - Sin deep sleep: el nodo se queda despierto.
  - Una interrupción en D2 mide cada pulso (subida -> bajada) con precisión de microsegundos.
  - Cada pulso se imprime con su hora desde el arranque y su duración.
  - Cada 60 s imprime un resumen: pulsos totales, cortos, largos, más corto y más largo.
  - Cuenta los reinicios en la memoria RTC: si la salida del PIR sigue conectada al
    circuito de despertar (RST), aquí se ve si un pulso reinicia la placa.

  Conexiones (las mismas de N5):
    PIR OUT -> D2     LED RGB cátodo común -> D8 rojo, D6 verde, D7 azul (HIGH = encendido)

  LED:
    azul  = la salida del PIR está en HIGH en este momento (sigue al PIR en tiempo real)
    rojo  = destello de 300 ms cuando llega un pulso CORTO (posible disparo falso)
    verde = destello breve al arrancar (listo)

  Comandos por el monitor serie:
    r = reiniciar estadísticas      s = imprimir el resumen ahora

  Cargar:   pio run -e PIR-testing -t upload
  Monitor:  pio device monitor -e PIR-testing
*/

#include <Arduino.h>
#include <ESP8266WiFi.h>

// --- Pines ---
#define PIR_PIN        D2   // GPIO4: PIR OUT en el nodo de entrada del capacitor de 1 uF (como el esquemático de referencia)
#define LED_ROJO_PIN   D8
#define LED_VERDE_PIN  D6
#define LED_AZUL_PIN   D7

// --- Ajustes de la prueba ---
const uint32_t CALENTAMIENTO_MS = 60000;   // el HC-SR501 dispara al azar el primer minuto
const uint32_t PULSO_CORTO_MS   = 100;     // un disparo real del HC-SR501 dura >= ~1 s
const uint32_t RESUMEN_CADA_MS  = 60000;
const uint32_t DESTELLO_ROJO_MS = 300;

// --- Contador de arranques en memoria RTC (sobrevive a RST y deep sleep, no a un corte de energía) ---
struct DatosRTC {
  uint32_t marca;
  uint32_t arranques;
};
const uint32_t MARCA_VALIDA = 0x9E1A7E57;

// --- Pulsos capturados por la interrupción (buffer circular) ---
struct Pulso {
  uint32_t inicioMs;   // millis() al subir
  uint32_t duracionUs; // tiempo en HIGH
};
const uint8_t TAM_BUFFER = 32;
volatile Pulso buffer[TAM_BUFFER];
volatile uint8_t cabeza = 0;
volatile uint8_t cola = 0;
volatile uint32_t pulsosPerdidos = 0;
volatile uint32_t subidaUs = 0;
volatile uint32_t subidaMs = 0;
volatile bool enAlto = false;

// --- Estadísticas ---
uint32_t totalPulsos = 0, pulsosCortos = 0, pulsosLargos = 0, pulsosCalentamiento = 0;
uint32_t duracionMinUs = UINT32_MAX, duracionMaxUs = 0;
uint32_t ultimoResumenMs = 0;
uint32_t finDestelloRojoMs = 0;

// Se ejecuta en cada cambio de D2. Debe ser corta y estar en IRAM.
void IRAM_ATTR alCambiarPir() {
  uint32_t ahoraUs = micros();
  if (digitalRead(PIR_PIN) == HIGH) {
    subidaUs = ahoraUs;
    subidaMs = millis();
    enAlto = true;
  } else if (enAlto) {
    enAlto = false;
    uint8_t siguiente = (cabeza + 1) % TAM_BUFFER;
    if (siguiente == cola) {          // buffer lleno: se pierde el pulso
      pulsosPerdidos++;
      return;
    }
    buffer[cabeza].inicioMs = subidaMs;
    buffer[cabeza].duracionUs = ahoraUs - subidaUs;
    cabeza = siguiente;
  }
}

// "mm:ss.mmm" desde el arranque
String formatoTiempo(uint32_t ms) {
  char texto[16];
  snprintf(texto, sizeof(texto), "%02lu:%02lu.%03lu",
           (unsigned long)(ms / 60000), (unsigned long)((ms / 1000) % 60), (unsigned long)(ms % 1000));
  return String(texto);
}

String formatoDuracion(uint32_t us) {
  if (us < 1000) return String(us) + " us";
  if (us < 1000000) return String(us / 1000.0, 1) + " ms";
  return String(us / 1000000.0, 2) + " s";
}

void reiniciarEstadisticas() {
  totalPulsos = pulsosCortos = pulsosLargos = pulsosCalentamiento = 0;
  duracionMinUs = UINT32_MAX;
  duracionMaxUs = 0;
  noInterrupts();
  pulsosPerdidos = 0;
  interrupts();
  Serial.println("\n--- Estadísticas reiniciadas ---");
}

void imprimirResumen() {
  uint32_t ahora = millis();
  noInterrupts();
  uint32_t perdidos = pulsosPerdidos;
  interrupts();

  Serial.println();
  Serial.printf("===== Resumen a %s =====\n", formatoTiempo(ahora).c_str());
  Serial.printf("Pulsos totales: %lu  (cortos < %lu ms: %lu | largos: %lu | durante calentamiento: %lu)\n",
                (unsigned long)totalPulsos, (unsigned long)PULSO_CORTO_MS, (unsigned long)pulsosCortos,
                (unsigned long)pulsosLargos, (unsigned long)pulsosCalentamiento);
  if (totalPulsos > 0) {
    Serial.printf("Duración: mínima %s, máxima %s\n",
                  formatoDuracion(duracionMinUs).c_str(), formatoDuracion(duracionMaxUs).c_str());
  }
  if (perdidos > 0) {
    Serial.printf("Pulsos perdidos (buffer lleno): %lu\n", (unsigned long)perdidos);
  }
  Serial.printf("Salida del PIR ahora: %s\n", digitalRead(PIR_PIN) == HIGH ? "HIGH" : "LOW");
  Serial.println("==============================");
}

void setup() {
  // Leer el PIR antes que nada, igual que N5
  pinMode(PIR_PIN, INPUT);
  bool pirAlArrancar = digitalRead(PIR_PIN) == HIGH;

  pinMode(LED_ROJO_PIN, OUTPUT);
  pinMode(LED_VERDE_PIN, OUTPUT);
  pinMode(LED_AZUL_PIN, OUTPUT);
  digitalWrite(LED_ROJO_PIN, LOW);
  digitalWrite(LED_VERDE_PIN, LOW);
  digitalWrite(LED_AZUL_PIN, LOW);

  // WiFi apagado: sin radio durante toda la prueba
  WiFi.mode(WIFI_OFF);
  WiFi.forceSleepBegin();
  delay(1);

  Serial.begin(115200);
  Serial.println();

  // Contador de arranques
  DatosRTC rtc;
  ESP.rtcUserMemoryRead(0, (uint32_t*)&rtc, sizeof(rtc));
  if (rtc.marca != MARCA_VALIDA) {
    rtc.marca = MARCA_VALIDA;
    rtc.arranques = 0;
  }
  rtc.arranques++;
  ESP.rtcUserMemoryWrite(0, (uint32_t*)&rtc, sizeof(rtc));

  Serial.println("========== PIR-testing (sin WiFi) ==========");
  Serial.printf("Arranque #%lu desde el último corte de energía\n", (unsigned long)rtc.arranques);
  Serial.printf("Razón de reinicio: %s\n", ESP.getResetReason().c_str());
  Serial.printf("PIR al arrancar: %s\n", pirAlArrancar ? "HIGH" : "LOW");
  if (rtc.arranques > 1) {
    Serial.println("AVISO: la placa se reinició sin perder energía. Si la salida del PIR está conectada");
    Serial.println("       al circuito de despertar (RST), un pulso del PIR pudo causar este reinicio.");
  }
  Serial.printf("Calentamiento del PIR: los pulsos de los primeros %lu s se marcan aparte.\n",
                (unsigned long)(CALENTAMIENTO_MS / 1000));
  Serial.println("Comandos: r = reiniciar estadísticas, s = resumen ahora");
  Serial.println("============================================");

  // Si el PIR ya está en HIGH al arrancar, se mide ese pulso desde ahora
  if (pirAlArrancar) {
    subidaUs = micros();
    subidaMs = millis();
    enAlto = true;
  }
  attachInterrupt(digitalPinToInterrupt(PIR_PIN), alCambiarPir, CHANGE);

  // Destello verde: listo
  digitalWrite(LED_VERDE_PIN, HIGH);
  delay(200);
  digitalWrite(LED_VERDE_PIN, LOW);

  ultimoResumenMs = millis();
}

void loop() {
  uint32_t ahora = millis();

  // LED azul = estado actual del PIR
  bool pirAlto = digitalRead(PIR_PIN) == HIGH;
  digitalWrite(LED_AZUL_PIN, pirAlto ? HIGH : LOW);

  // Procesar los pulsos que capturó la interrupción
  while (true) {
    noInterrupts();
    if (cola == cabeza) {
      interrupts();
      break;
    }
    uint32_t inicioMs = buffer[cola].inicioMs;
    uint32_t duracionUs = buffer[cola].duracionUs;
    cola = (cola + 1) % TAM_BUFFER;
    interrupts();

    totalPulsos++;
    bool calentamiento = inicioMs < CALENTAMIENTO_MS;
    bool corto = duracionUs < PULSO_CORTO_MS * 1000;
    if (calentamiento) pulsosCalentamiento++;
    if (corto) pulsosCortos++; else pulsosLargos++;
    if (duracionUs < duracionMinUs) duracionMinUs = duracionUs;
    if (duracionUs > duracionMaxUs) duracionMaxUs = duracionUs;

    Serial.printf("[%s] Pulso #%lu: %s%s%s\n",
                  formatoTiempo(inicioMs).c_str(), (unsigned long)totalPulsos,
                  formatoDuracion(duracionUs).c_str(),
                  corto ? "  <-- CORTO (posible disparo falso)" : "  (detección completa)",
                  calentamiento ? "  [calentamiento]" : "");

    if (corto) {
      digitalWrite(LED_ROJO_PIN, HIGH);
      finDestelloRojoMs = ahora + DESTELLO_ROJO_MS;
    }
  }

  // Apagar el destello rojo
  if (finDestelloRojoMs != 0 && (int32_t)(ahora - finDestelloRojoMs) >= 0) {
    digitalWrite(LED_ROJO_PIN, LOW);
    finDestelloRojoMs = 0;
  }

  // Resumen periódico
  if (ahora - ultimoResumenMs >= RESUMEN_CADA_MS) {
    ultimoResumenMs = ahora;
    imprimirResumen();
  }

  // Comandos por el monitor serie
  while (Serial.available()) {
    char c = Serial.read();
    if (c == 'r' || c == 'R') reiniciarEstadisticas();
    if (c == 's' || c == 'S') imprimirResumen();
  }

  delay(5);
}
