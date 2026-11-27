/*
  Prueba de despertar del Nodo N5 (NodeMCU ESP8266) con PIR HC-SR501
  - Al despertar, el LED integrado parpadea.
  - Se queda despierto 40 s vigilando el PIR.
  - Luego duerme en deep sleep hasta 60 s, o hasta que el PIR lo despierte.

  Conexiones:
    PIR VCC -> 5 V (salida del UBEC o VIN)
    PIR GND -> GND (tierra comun)
    PIR OUT -> D5 (GPIO14)  y  -> capacitor de 1 uF del circuito de despertar
    Circuito de despertar: 1 uF + 4.7 kOhm + transistor NPN -> RST
    D0 (GPIO16) -> diodo 1N5819 (franja hacia D0) -> RST   (despertar por temporizador)
  LED: LED integrado (D4 / GPIO2), activo en BAJO.

  Nota: si la carga del programa falla, desconecta el diodo de D0, sube el codigo
  y vuelve a conectarlo.
*/

#include <Arduino.h>
#include <ESP8266WiFi.h>

// ---------- Pines ----------
const int PIN_LED    = LED_BUILTIN;  // D4 (GPIO2)
const int PIN_SENSOR = D5;           // GPIO14

const int LED_ON  = LOW;   // el LED integrado esta invertido
const int LED_OFF = HIGH;

// ---------- Tiempos (ajustables) ----------
const unsigned long TIEMPO_DESPIERTO_MS = 40UL * 1000;       // 40 s despierto
const uint64_t      TIEMPO_SUENO_US     = 60ULL * 1000000;   // 60 s dormido

// ---------- Contador de arranques en la memoria RTC ----------
// La memoria RTC sobrevive al deep sleep y al RST, pero no a un corte de energia.
struct DatosRTC {
  uint32_t marca;     // valor fijo para saber si los datos son validos
  uint32_t arranques;
};
const uint32_t MARCA_VALIDA = 0xCAFE5005;
DatosRTC rtc;

// ---------- Estado ----------
int state = LOW;
unsigned long inicio = 0;

// Parpadea el LED 'veces' veces con periodo 'ms'
void parpadear(int veces, int ms) {
  for (int i = 0; i < veces; i++) {
    digitalWrite(PIN_LED, LED_ON);
    delay(ms);
    digitalWrite(PIN_LED, LED_OFF);
    delay(ms);
  }
}

void setup() {
  // 1) Leer el PIR lo antes posible: si sigue en alto, fue el PIR quien desperto al nodo
  pinMode(PIN_SENSOR, INPUT);
  bool pirAlArrancar = (digitalRead(PIN_SENSOR) == HIGH);

  pinMode(PIN_LED, OUTPUT);
  digitalWrite(PIN_LED, LED_OFF);

  // 2) Apagar el Wi-Fi: no se usa en esta prueba y su ruido puede dar falsas detecciones
  WiFi.mode(WIFI_OFF);
  WiFi.forceSleepBegin();
  delay(1);

  Serial.begin(115200);
  Serial.println();

  // 3) Contador de arranques
  ESP.rtcUserMemoryRead(0, (uint32_t*)&rtc, sizeof(rtc));
  if (rtc.marca != MARCA_VALIDA) {   // primer encendido: memoria con basura
    rtc.marca = MARCA_VALIDA;
    rtc.arranques = 0;
  }
  rtc.arranques++;
  ESP.rtcUserMemoryWrite(0, (uint32_t*)&rtc, sizeof(rtc));

  // 4) Motivo del despertar
  Serial.printf("Arranque #%u\n", rtc.arranques);
  Serial.println("Motivo de reinicio: " + ESP.getResetReason());

  if (pirAlArrancar) {
    Serial.println("Desperto por: PIR (salida en alto al arrancar)");
  } else if (ESP.getResetInfoPtr()->reason == REASON_DEEP_SLEEP_AWAKE) {
    Serial.println("Desperto por: temporizador");
  } else {
    Serial.println("Desperto por: encendido o reinicio manual");
    Serial.println("Aviso: el PIR necesita ~60 s de calentamiento tras conectar la energia.");
  }

  // 5) Parpadeo al despertar
  parpadear(3, 150);

  Serial.println("Despierto 40 s, vigilando el PIR...");
  inicio = millis();
}

void loop() {
  // Vigilar el PIR mientras esta despierto
  int val = digitalRead(PIN_SENSOR);
  if (val == HIGH && state == LOW) {
    Serial.println("Movimiento detectado!");
    state = HIGH;
  } else if (val == LOW && state == HIGH) {
    Serial.println("Movimiento terminado.");
    state = LOW;
  }

  // Al cumplir 40 s, dormir
  if (millis() - inicio >= TIEMPO_DESPIERTO_MS) {
    Serial.println("A dormir: 60 s o hasta que el PIR me despierte.");
    Serial.flush();                  // termina de enviar el texto antes de dormir
    digitalWrite(PIN_LED, LED_OFF);
    ESP.deepSleep(TIEMPO_SUENO_US);  // D0 debe estar unido a RST por el diodo
  }

  delay(50);
}