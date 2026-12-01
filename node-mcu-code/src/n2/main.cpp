/*
  Nodo N2 - Punto B de la caja, opuesto a N1 (NodeMCU ESP8266)
  PLANTILLA basada en el firmware de N1 y N3. Revisar las marcas PENDIENTE.

  - DHT11 (temperatura y humedad) en D5
  - Acelerometro HW-013 (PENDIENTE: confirmar el modelo y completar leerAceleracionG)
  - LED RGB en D7/D8/D6 (no usa D4: GPIO2 debe estar en HIGH al arrancar)
  - Cada 60 s despierta, envia TEMPERATURA (promedio de 3 lecturas), HUMEDAD y
    ACELERACION a la API y vuelve a dormir.
  - No controla el ventilador ni manda eventos de temperatura: eso lo hace N1
    con la temperatura de toda la caja (GET /api/nodos/{mac}/temperatura).
    N2 solo aporta su lectura. El LED es un indicador local.

  Conexiones:
    D0 (GPIO16) -> RST, para despertar del deep sleep (quitarlo al cargar el codigo si falla)
    D1 / D2     -> libres para el acelerometro si es I2C (SCL / SDA)

  Uso:
    pio run -e N2 -t upload
    pio device monitor -e N2
*/

#include <ESP8266WiFi.h>
#include <ESP8266HTTPClient.h>
#include <ArduinoJson.h>
#include "DHT.h"

// ---------------- Configuracion de red ----------------
const char* WIFI_SSID     = "Tec-IoT";
const char* WIFI_PASSWORD = "spotless.magnetic.bridge";

const char* API_BASE_URL  = "http://10.14.255.113:5000";

#define SLEEP_DURATION_US   (60ULL * 1000000ULL)   // despertar de rutina cada 60 s
#define WIFI_TIMEOUT_MS     20000UL
#define HTTP_TIMEOUT_MS     4000

// Ponlo en false si todavia no conectas el cable D0 -> RST.
// En false, el nodo espera 60 s y se reinicia en lugar de dormir.
const bool USAR_DEEP_SLEEP = true;

// ---------------- Pines del nodo N2 ----------------
#define DHT_PIN        D5
#define DHT_TIPO       DHT11
#define LED_ROJO_PIN   D7
#define LED_VERDE_PIN  D8      // GPIO15: debe estar en LOW al arrancar; el LED a GND lo ayuda
#define LED_AZUL_PIN   D6
// Acelerometro: D1 (SCL) y D2 (SDA) si es I2C, o A0 si es analogico

// ---------------- Umbrales (los mismos que N1) ----------------
#define TEMP_MIN            2.0    // abajo de esto: critica baja
#define TEMP_NORMAL_MIN     4.0    // zona normal: 4 <= T < 6
#define TEMP_NORMAL_MAX     6.0    // desde 6 empieza la advertencia
#define TEMP_MAX            8.0    // arriba de esto: critica alta
#define LECTURAS_CONFIRMAR  3      // lecturas de temperatura que se promedian

enum Zona { NORMAL, ADVERTENCIA, CRITICA_BAJA, CRITICA_ALTA };

DHT dht(DHT_PIN, DHT_TIPO);
String macNodo;
bool conectado = false;


// ---------------- LED (indicador local) ----------------

void ledColor(bool rojo, bool verde, bool azul) {
  digitalWrite(LED_ROJO_PIN, rojo ? HIGH : LOW);
  digitalWrite(LED_VERDE_PIN, verde ? HIGH : LOW);
  digitalWrite(LED_AZUL_PIN, azul ? HIGH : LOW);
}

void ledApagar() {
  ledColor(false, false, false);
}

// Verde = normal, amarillo (rojo + verde) = advertencia, rojo = critica
void ledSegunZona(Zona zona) {
  if (zona == NORMAL) {
    ledColor(false, true, false);
  } else if (zona == ADVERTENCIA) {
    ledColor(true, true, false);
  } else {
    ledColor(true, false, false);
  }
}


// ---------------- Sensores ----------------

Zona zonaDe(float t) {
  if (t > TEMP_MAX) return CRITICA_ALTA;
  if (t < TEMP_MIN) return CRITICA_BAJA;
  if (t >= TEMP_NORMAL_MAX || t < TEMP_NORMAL_MIN) return ADVERTENCIA;
  return NORMAL;
}

const char* nombreZona(Zona zona) {
  if (zona == NORMAL) return "NORMAL";
  if (zona == ADVERTENCIA) return "ADVERTENCIA";
  if (zona == CRITICA_BAJA) return "CRITICA BAJA";
  return "CRITICA ALTA";
}

// Promedio de LECTURAS_CONFIRMAR lecturas validas del DHT11, una cada 2 s.
// El DHT11 tiene +-2 C de precision: promediar evita que una lectura con ruido
// encienda el ventilador de N1. Devuelve NAN si ninguna lectura fue valida.
float leerTemperaturaPromedio() {
  float suma = 0;
  int validas = 0;

  for (int i = 0; i < LECTURAS_CONFIRMAR; i++) {
    float t = dht.readTemperature();
    if (!isnan(t)) {
      Serial.printf("Lectura %d: %.1f C\n", i + 1, t);
      suma += t;
      validas++;
    } else {
      Serial.printf("Lectura %d: error del DHT11\n", i + 1);
    }
    if (i < LECTURAS_CONFIRMAR - 1) delay(2000);
  }

  return validas > 0 ? suma / validas : NAN;
}

// PENDIENTE: completar segun el modelo real del HW-013.
// Debe devolver la aceleracion en g (la API acepta de -16 a 16) o NAN si no hay lectura.
// Ejemplos:
//   - I2C (MPU6050, ADXL345): leer los 3 ejes por D1/D2 y devolver la magnitud
//     sqrt(ax*ax + ay*ay + az*az) (en reposo da unos 1.0 g).
//   - Analogico de un eje (ADXL335) en A0: g = (voltaje - 1.65) / 0.33,
//     con voltaje = analogRead(A0) * 3.2 / 1024 (la NodeMCU tiene un divisor en A0).
// Mientras devuelva NAN, el nodo simplemente no envia ACELERACION.
float leerAceleracionG() {
  return NAN;
}


// ---------------- API ----------------

// Envia el JSON por POST. Devuelve true si la API respondio 2xx.
bool enviarJson(const char* ruta, JsonDocument& doc) {
  if (WiFi.status() != WL_CONNECTED) {
    Serial.println("WiFi desconectado: no se envia.");
    return false;
  }

  WiFiClient cliente;
  HTTPClient http;
  String url = String(API_BASE_URL) + ruta;

  if (!http.begin(cliente, url)) {
    Serial.println("No se pudo iniciar HTTP.");
    return false;
  }
  http.setTimeout(HTTP_TIMEOUT_MS);
  http.addHeader("Content-Type", "application/json");

  String cuerpo;
  serializeJson(doc, cuerpo);
  Serial.printf("\nPOST %s\n%s\n", ruta, cuerpo.c_str());

  int codigo = http.POST(cuerpo);
  bool ok = codigo >= 200 && codigo < 300;

  if (codigo > 0) {
    Serial.printf("HTTP %d: %s\n", codigo, http.getString().c_str());
  } else {
    Serial.printf("Error HTTP: %s\n", http.errorToString(codigo).c_str());
  }

  http.end();
  return ok;
}

// tipoSensor: "TEMPERATURA", "HUMEDAD" o "ACELERACION" (deben coincidir con sensor.tipo_sensor)
bool enviarLectura(const char* tipoSensor, float valor) {
  JsonDocument doc;
  doc["mac"] = macNodo;
  doc["tipoSensor"] = tipoSensor;
  doc["valor"] = valor;
  return enviarJson("/api/lecturas", doc);
}

// Evento sin actuadores (N2 solo manda NODO_INICIADO)
bool enviarEvento(const char* tipoEvento, const char* descripcion) {
  JsonDocument doc;
  doc["mac"] = macNodo;
  doc["tipoEvento"] = tipoEvento;
  if (descripcion != nullptr) doc["descripcion"] = descripcion;
  return enviarJson("/api/eventos", doc);
}

bool conectarWifi() {
  WiFi.begin(WIFI_SSID, WIFI_PASSWORD);
  Serial.print("Conectando a WiFi");

  unsigned long inicio = millis();
  while (WiFi.status() != WL_CONNECTED && millis() - inicio < WIFI_TIMEOUT_MS) {
    delay(250);
    Serial.print(".");
  }

  if (WiFi.status() != WL_CONNECTED) {
    Serial.println("\nNo se pudo conectar a WiFi. Las lecturas de este ciclo se pierden.");
    return false;
  }

  Serial.printf("\nWiFi conectado. IP del nodo: %s\n", WiFi.localIP().toString().c_str());
  return true;
}


// ---------------- Programa principal ----------------

void setup() {
  pinMode(LED_ROJO_PIN, OUTPUT);
  pinMode(LED_VERDE_PIN, OUTPUT);
  pinMode(LED_AZUL_PIN, OUTPUT);
  ledApagar();

  Serial.begin(115200);
  Serial.println();
  uint32_t razonReset = ESP.getResetInfoPtr()->reason;
  Serial.printf("Despertando. Razon de reset: %s (%u)\n", ESP.getResetReason().c_str(), razonReset);
  bool arranque = (razonReset == REASON_DEFAULT_RST || razonReset == REASON_EXT_SYS_RST);

  dht.begin();
  delay(2000);   // el DHT11 necesita un momento despues de encender

  // 1. Lecturas
  float temperatura = leerTemperaturaPromedio();
  float humedad = dht.readHumidity();
  float aceleracion = leerAceleracionG();

  // 2. Indicador local
  if (!isnan(temperatura)) {
    Zona zona = zonaDe(temperatura);
    Serial.printf("Promedio: T=%.1f C  H=%.1f %%  A=%.2f g  Zona: %s\n",
                  temperatura, humedad, aceleracion, nombreZona(zona));
    ledSegunZona(zona);
  } else {
    Serial.println("No hubo lecturas validas del DHT11.");
    ledColor(false, false, true);   // azul = error del sensor
  }

  // 3. Envio a la API
  WiFi.mode(WIFI_STA);
  macNodo = WiFi.macAddress();
  Serial.printf("MAC del nodo: %s\n", macNodo.c_str());
  conectado = conectarWifi();

  if (conectado) {
    if (arranque) {
      enviarEvento("NODO_INICIADO", "Nodo N2 encendido y conectado a WiFi");
    }
    if (!isnan(temperatura)) enviarLectura("TEMPERATURA", temperatura);
    if (!isnan(humedad)) enviarLectura("HUMEDAD", humedad);
    if (!isnan(aceleracion)) enviarLectura("ACELERACION", aceleracion);
  }

  delay(3000);   // deja ver el color del LED un momento

  // 4. Dormir hasta el siguiente ciclo
  ledApagar();
  WiFi.disconnect(true);
  WiFi.mode(WIFI_OFF);

  if (USAR_DEEP_SLEEP) {
    Serial.println("Entrando en deep sleep 60 s...");
    Serial.flush();
    ESP.deepSleep(SLEEP_DURATION_US);
  } else {
    Serial.println("Modo prueba: esperando 60 s y reiniciando...");
    delay(60000);
    ESP.restart();
  }
}

void loop() {
  // Vacio: el ESP8266 se reinicia al despertar del deep sleep y vuelve a setup().
}
