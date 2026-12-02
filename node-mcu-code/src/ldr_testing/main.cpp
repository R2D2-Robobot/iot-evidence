/*
  LDR-testing - Calibración de la fotorresistencia (LDR) de N5, SIN WiFi.

  Objetivo: medir los valores reales de A0 con la caja cerrada y abierta para elegir
  el umbral de la API (appsettings.json -> ReglasNegocio -> UmbralLuzAlerta, hoy 600:
  una lectura LUZ >= umbral se guarda como ALERTA = probable apertura de la caja).

  Supone el cableado de N5:
    3.3 V -> LDR -> A0 -> resistencia (~10 kOhm) -> GND   (más luz = valor más alto)
    LED RGB cátodo común: D8 rojo, D6 verde, D7 azul (HIGH = encendido)
  analogRead del ESP8266 devuelve 0-1024. El WiFi queda apagado (el radio altera el ADC).

  Qué hace:
    - Cada 500 ms imprime el promedio de 10 muestras, el ruido (desviación estándar),
      el mínimo y el máximo desde el último reinicio, y una barra.
    - LED: rojo = la lectura supera el umbral actual (contaría como ALERTA), verde = por debajo.
    - Calibración con comandos del monitor serie (cada uno mide 5 s y guarda el promedio):
        c = CERRADA  (caja cerrada / oscuro)
        a = ABIERTA  (caja abierta con la luz normal del lugar)
        b = BAJA     (opcional: caja apenas entreabierta o luz débil; el caso más difícil)
        s = resumen y umbral sugerido      r = reiniciar mínimo/máximo
    - Avisa si la lectura está saturada (1024 constante o 0 constante) o si el divisor
      está invertido (más luz = valor más bajo), porque la API supone lo contrario.

  Cargar:  pio run -e LDR-testing -t upload
  Monitor: pio device monitor -e LDR-testing
*/

#include <Arduino.h>
#include <ESP8266WiFi.h>

// --- Pines ---
#define LDR_PIN        A0
#define LED_ROJO_PIN   D8
#define LED_VERDE_PIN  D6
#define LED_AZUL_PIN   D7

// --- Ajustes ---
const int      UMBRAL_API_ACTUAL   = 600;   // ReglasNegocio.UmbralLuzAlerta por defecto
const int      VALOR_MAXIMO        = 1024;
const uint8_t  MUESTRAS_POR_LECTURA = 10;
const uint32_t INTERVALO_MS        = 500;
const uint32_t CAPTURA_MS          = 5000;

// --- Estado ---
int umbralActual = UMBRAL_API_ACTUAL;
int minimo = VALOR_MAXIMO, maximo = 0;
uint32_t ultimaLecturaMs = 0;

struct Captura {
  bool hecha = false;
  float promedio = 0, ruido = 0;
  int minimo = 0, maximo = 0;
};
Captura cerrada, abierta, baja;

void ledColor(bool r, bool g, bool b) {
  digitalWrite(LED_ROJO_PIN, r ? HIGH : LOW);
  digitalWrite(LED_VERDE_PIN, g ? HIGH : LOW);
  digitalWrite(LED_AZUL_PIN, b ? HIGH : LOW);
}

// Promedio y desviación estándar de n muestras (2 ms entre muestras)
void medir(uint8_t n, float& promedio, float& ruido, int* minLocal = nullptr, int* maxLocal = nullptr) {
  long suma = 0;
  long sumaCuadrados = 0;
  int mn = VALOR_MAXIMO, mx = 0;
  for (uint8_t i = 0; i < n; i++) {
    int v = analogRead(LDR_PIN);
    suma += v;
    sumaCuadrados += (long)v * v;
    if (v < mn) mn = v;
    if (v > mx) mx = v;
    delay(2);
  }
  promedio = (float)suma / n;
  float varianza = (float)sumaCuadrados / n - promedio * promedio;
  ruido = varianza > 0 ? sqrtf(varianza) : 0;
  if (minLocal) *minLocal = mn;
  if (maxLocal) *maxLocal = mx;
}

String barra(float valor) {
  int largo = (int)(valor * 40 / VALOR_MAXIMO);
  int marca = umbralActual * 40 / VALOR_MAXIMO;
  String b = "|";
  for (int i = 0; i < 40; i++) {
    if (i == marca) b += '!';
    else b += i < largo ? '#' : '.';
  }
  return b + "|";
}

void capturar(Captura& c, const char* nombre) {
  Serial.printf("\n>>> Midiendo %s durante %lu s: no muevas la caja ni la mano...\n",
                nombre, (unsigned long)(CAPTURA_MS / 1000));
  long suma = 0, sumaCuadrados = 0, n = 0;
  int mn = VALOR_MAXIMO, mx = 0;
  uint32_t inicio = millis();
  while (millis() - inicio < CAPTURA_MS) {
    ledColor(false, false, ((millis() / 200) % 2) == 0);   // azul parpadeando = midiendo
    int v = analogRead(LDR_PIN);
    suma += v;
    sumaCuadrados += (long)v * v;
    n++;
    if (v < mn) mn = v;
    if (v > mx) mx = v;
    delay(5);
  }
  c.hecha = true;
  c.promedio = (float)suma / n;
  float varianza = (float)sumaCuadrados / n - c.promedio * c.promedio;
  c.ruido = varianza > 0 ? sqrtf(varianza) : 0;
  c.minimo = mn;
  c.maximo = mx;
  Serial.printf(">>> %s: promedio %.1f, ruido ±%.1f, rango %d-%d (%ld muestras)\n",
                nombre, c.promedio, c.ruido, mn, mx, n);
}

void imprimirResumen() {
  Serial.println("\n================ Resumen de calibración ================");
  if (cerrada.hecha) Serial.printf("CERRADA: %.1f (rango %d-%d, ruido ±%.1f)\n", cerrada.promedio, cerrada.minimo, cerrada.maximo, cerrada.ruido);
  else Serial.println("CERRADA: sin medir (comando c)");
  if (baja.hecha) Serial.printf("BAJA:    %.1f (rango %d-%d, ruido ±%.1f)\n", baja.promedio, baja.minimo, baja.maximo, baja.ruido);
  if (abierta.hecha) Serial.printf("ABIERTA: %.1f (rango %d-%d, ruido ±%.1f)\n", abierta.promedio, abierta.minimo, abierta.maximo, abierta.ruido);
  else Serial.println("ABIERTA: sin medir (comando a)");
  Serial.printf("Mínimo / máximo vistos: %d / %d\n", minimo, maximo);

  if (cerrada.hecha && abierta.hecha) {
    if (abierta.promedio < cerrada.promedio) {
      Serial.println("PROBLEMA: con la caja ABIERTA el valor es MÁS BAJO que cerrada: el divisor está invertido.");
      Serial.println("          La API marca ALERTA cuando LUZ >= umbral. Intercambia la LDR y la resistencia");
      Serial.println("          (3.3 V -> LDR -> A0 -> resistencia -> GND) y vuelve a calibrar.");
    } else if (abierta.minimo - cerrada.maximo < 20) {
      Serial.println("PROBLEMA: los valores de CERRADA y ABIERTA casi se tocan: no hay margen para un umbral confiable.");
      Serial.println("          Revisa la resistencia del divisor (prueba otro valor) o la posición de la LDR.");
    } else {
      // Umbral: punto medio entre el máximo de CERRADA y el mínimo del caso abierto más débil medido
      int referenciaAbierta = baja.hecha && baja.minimo > cerrada.maximo ? baja.minimo : abierta.minimo;
      int sugerido = (cerrada.maximo + referenciaAbierta) / 2;
      umbralActual = sugerido;
      Serial.printf("Margen entre cerrada (máx %d) y abierta (mín %d): %d\n",
                    cerrada.maximo, referenciaAbierta, referenciaAbierta - cerrada.maximo);
      Serial.printf("UMBRAL SUGERIDO: %d  (el LED y la barra ya usan este valor)\n", sugerido);
      Serial.println("Para usarlo en la API, en appsettings.json:");
      Serial.printf("  \"ReglasNegocio\": { \"UmbralLuzAlerta\": %d }\n", sugerido);
      if (baja.hecha && baja.minimo <= cerrada.maximo) {
        Serial.println("Aviso: el caso BAJA se mezcla con CERRADA: una apertura mínima no se distinguiría.");
      }
    }
  } else {
    Serial.printf("Mide CERRADA (c) y ABIERTA (a) para calcular un umbral. Umbral actual: %d\n", umbralActual);
  }
  Serial.println("========================================================");
}

void setup() {
  pinMode(LED_ROJO_PIN, OUTPUT);
  pinMode(LED_VERDE_PIN, OUTPUT);
  pinMode(LED_AZUL_PIN, OUTPUT);
  ledColor(false, false, false);

  WiFi.mode(WIFI_OFF);
  WiFi.forceSleepBegin();
  delay(1);

  Serial.begin(115200);
  delay(100);
  Serial.println();
  Serial.println("========== LDR-testing (sin WiFi) ==========");
  Serial.println("Cableado esperado: 3.3 V -> LDR -> A0 -> resistencia ~10 kOhm -> GND (más luz = valor más alto)");
  Serial.printf("Umbral actual de la API: %d (LUZ >= umbral = ALERTA). Rango de A0: 0-%d\n", UMBRAL_API_ACTUAL, VALOR_MAXIMO);
  Serial.println("Comandos: c = medir CERRADA, a = medir ABIERTA, b = medir BAJA (entreabierta),");
  Serial.println("          s = resumen y umbral sugerido, r = reiniciar mínimo/máximo");
  Serial.println("Prueba rápida: tapa la LDR con el dedo y luego apúntale una linterna; el valor debe bajar y subir.");
  Serial.println("============================================");
}

void loop() {
  uint32_t ahora = millis();

  if (ahora - ultimaLecturaMs >= INTERVALO_MS) {
    ultimaLecturaMs = ahora;
    float promedio, ruido;
    int mn, mx;
    medir(MUESTRAS_POR_LECTURA, promedio, ruido, &mn, &mx);
    if (mn < minimo) minimo = mn;
    if (mx > maximo) maximo = mx;

    bool alerta = promedio >= umbralActual;
    ledColor(alerta, !alerta, false);

    Serial.printf("LUZ %6.1f ±%4.1f  %s  %s  [min %d, max %d]",
                  promedio, ruido, barra(promedio).c_str(), alerta ? "ALERTA" : "normal", minimo, maximo);
    if (promedio >= VALOR_MAXIMO - 2) Serial.print("  <- SATURADO (máximo): revisa la resistencia a GND");
    else if (promedio <= 2) Serial.print("  <- en 0: ¿LDR desconectada o sin 3.3 V?");
    Serial.println();
  }

  while (Serial.available()) {
    char cmd = Serial.read();
    switch (cmd) {
      case 'c': case 'C': capturar(cerrada, "CERRADA"); break;
      case 'a': case 'A': capturar(abierta, "ABIERTA"); break;
      case 'b': case 'B': capturar(baja, "BAJA"); break;
      case 's': case 'S': imprimirResumen(); break;
      case 'r': case 'R':
        minimo = VALOR_MAXIMO; maximo = 0;
        Serial.println("--- Mínimo y máximo reiniciados ---");
        break;
      default: break;
    }
  }
}
