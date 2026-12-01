/*
  Nodo N4 - Tapa de la caja (NodeMCU ESP8266)
  PLANTILLA basada en el firmware de N1 y N3. Revisar las marcas PENDIENTE.

  Hoy N4 esta registrado solo como nodo (scripts_registro/04_N4.sql), sin
  sensores ni actuadores. Esta plantilla ya funciona:
  - Al encenderse manda NODO_INICIADO a la API.
  - Cada 60 s despierta, ejecuta leerYEnviarSensores() y vuelve a dormir.

  Para agregar un sensor:
    1. Registrarlo en la base (plantilla en scripts_registro/04_N4.sql).
    2. Su tipo_sensor debe tener regla en API/src/WebApiNCapas.Business/Reglas/ReglasSensores.cs.
    3. Leerlo y enviarlo en leerYEnviarSensores() con enviarLectura("TIPO", valor).

  Nota RFID: si N4 lleva lector RFID, NO es un sensor. Las lecturas de tarjeta
  van a tarjeta_rfid / registro_acceso (no tienen id_nodo ni id_sensor) y la API
  todavia no tiene endpoint para eso.

  Conexiones:
    D0 (GPIO16) -> RST, para despertar del deep sleep (quitarlo al cargar el codigo si falla)
    Pines libres sin problemas de arranque: D1, D2, D5, D6, D7, A0
    Evitar: D3 (GPIO0), D4 (GPIO2) y D8 (GPIO15), que deciden el modo de arranque

  Uso:
    pio run -e N4 -t upload
    pio device monitor -e N4
*/

#include <ESP8266WiFi.h>
#include <ESP8266HTTPClient.h>
#include <ArduinoJson.h>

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

// ---------------- Pines del nodo N4 ----------------
// PENDIENTE: definir los pines de los sensores cuando se conecten. Ejemplo:
// #define SENSOR_TAPA_PIN  D5

String macNodo;
bool conectado = false;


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

// tipoSensor: debe coincidir con sensor.tipo_sensor del nodo en la base
bool enviarLectura(const char* tipoSensor, float valor) {
  JsonDocument doc;
  doc["mac"] = macNodo;
  doc["tipoSensor"] = tipoSensor;
  doc["valor"] = valor;
  return enviarJson("/api/lecturas", doc);
}

// accion: "ENCENDER", "APAGAR" o nullptr (evento sin actuador).
// actuador: tipo_actuador registrado en el nodo ("LED", "BUZZER"...) o nullptr.
bool enviarEvento(const char* tipoEvento, const char* accion, const char* actuador,
                  const char* descripcion, const char* motivo) {
  JsonDocument doc;
  doc["mac"] = macNodo;
  doc["tipoEvento"] = tipoEvento;
  if (accion != nullptr) doc["accion"] = accion;
  if (actuador != nullptr) doc["actuadores"].add(actuador);
  if (descripcion != nullptr) doc["descripcion"] = descripcion;
  if (motivo != nullptr) doc["motivo"] = motivo;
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
    Serial.println("\nNo se pudo conectar a WiFi.");
    return false;
  }

  Serial.printf("\nWiFi conectado. IP del nodo: %s\n", WiFi.localIP().toString().c_str());
  return true;
}


// ---------------- Sensores ----------------

// PENDIENTE: leer los sensores de N4 y enviarlos. Por ahora no hay ninguno.
// Ejemplo con un sensor de la tapa en D5 (un tipo como "TAPA" necesitaria regla en la API):
//   int abierta = digitalRead(SENSOR_TAPA_PIN) == HIGH ? 1 : 0;
//   enviarLectura("TAPA", abierta);
//   if (abierta) enviarEvento("CAJA_ABIERTA", nullptr, nullptr, "La tapa se abrio", nullptr);
void leerYEnviarSensores() {
}


// ---------------- Programa principal ----------------

void setup() {
  // PENDIENTE: pinMode() de los sensores y actuadores de N4

  Serial.begin(115200);
  Serial.println();
  uint32_t razonReset = ESP.getResetInfoPtr()->reason;
  Serial.printf("Despertando. Razon de reset: %s (%u)\n", ESP.getResetReason().c_str(), razonReset);
  bool arranque = (razonReset == REASON_DEFAULT_RST || razonReset == REASON_EXT_SYS_RST);

  WiFi.mode(WIFI_STA);
  macNodo = WiFi.macAddress();
  Serial.printf("MAC del nodo: %s\n", macNodo.c_str());
  conectado = conectarWifi();

  if (conectado) {
    if (arranque) {
      enviarEvento("NODO_INICIADO", nullptr, nullptr, "Nodo N4 encendido y conectado a WiFi", nullptr);
    }
    leerYEnviarSensores();
  }

  // Dormir hasta el siguiente ciclo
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
