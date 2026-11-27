// ===================================================================
// Node1 - NodeMCU ESP8266
//
// Hardware
//   PIR (HC-SR501) -> D5, and its wake-up circuit pulls RST on motion
//   Fotorresistencia (LDR) -> A0
//   LED RGB cátodo común -> rojo D8, verde D6, azul D7 (HIGH = encendido)
//   D0 -> RST para despertar del deep sleep cada 60 s
//
// Ciclo (cada vez que el nodo arranca)
//   1. Determina por qué despertó:
//        - Encendido / reset manual  -> NODO_INICIADO (no se usa el PIR: tarda ~60 s en estabilizarse)
//        - PIR en HIGH al arrancar   -> despertó por movimiento
//        - PIR en LOW                -> despertar de rutina (temporizador de 60 s)
//   2. Si fue por movimiento, enciende el LED rojo de inmediato (alarma local, 5 s)
//   3. Se conecta a WiFi y envía a la API:
//        - lectura MOVIMIENTO (0/1) y lectura LUZ (0-1023)
//        - por movimiento: evento MOVIMIENTO_DETECTADO (ENCENDER LED)
//          y, al apagar el LED, evento ALARMA_APAGADA (APAGAR LED)
//   4. Duerme 60 s (deep sleep). Un movimiento lo despierta antes.
//
// Formato que espera la API (ver API/src/WebApiNCapas.Api/WebApiNCapas.Api.http)
//   POST /api/lecturas  { "mac", "tipoSensor", "valor" }
//   POST /api/eventos   { "mac", "tipoEvento", "accion", "actuadores", "descripcion", "motivo" }
// ===================================================================

#include <ESP8266WiFi.h>
#include <ESP8266HTTPClient.h>
#include <ArduinoJson.h>

// --- Configuración ---
const char* WIFI_SSID     = "Tec-IoT";
const char* WIFI_PASSWORD = "spotless.magnetic.bridge";

// IP y puerto de la máquina donde corre la API:
//   laptop (dotnet run) -> puerto 5057    servidor de la universidad -> puerto 5000
const char* API_BASE_URL  = "http://192.168.1.100:5000";

#define SLEEP_DURATION_US   (60ULL * 1000000ULL)   // despertar de rutina cada 60 s
#define ALARMA_DURACION_MS  5000UL                 // LED encendido 5 s al detectar movimiento
#define WIFI_TIMEOUT_MS     20000UL
#define HTTP_TIMEOUT_MS     4000

// --- Pines ---
#define PIR_PIN       D5
#define LDR_PIN       A0
#define LED_ROJO_PIN  D8
#define LED_VERDE_PIN D6
#define LED_AZUL_PIN  D7

// --- Estado de este ciclo ---
enum TipoDespertar { ARRANQUE, MOVIMIENTO, RUTINA };

TipoDespertar tipoDespertar = RUTINA;
bool alarmaActiva = false;
unsigned long alarmaInicioMs = 0;
String macNodo;

// ===================================================================
// LED RGB
// ===================================================================

void ledColor(bool rojo, bool verde, bool azul) {
  digitalWrite(LED_ROJO_PIN, rojo ? HIGH : LOW);
  digitalWrite(LED_VERDE_PIN, verde ? HIGH : LOW);
  digitalWrite(LED_AZUL_PIN, azul ? HIGH : LOW);
}

void ledApagar() {
  ledColor(false, false, false);
}

// Apaga el LED cuando se cumplen los 5 s. Se llama también mientras se
// espera el WiFi, para que la alarma dure 5 s aunque la conexión tarde.
void atenderAlarma() {
  if (alarmaActiva && millis() - alarmaInicioMs >= ALARMA_DURACION_MS) {
    ledApagar();
    alarmaActiva = false;
    Serial.println("Alarma: LED apagado (5 s cumplidos).");
  }
}

// ===================================================================
// Envío a la API
// ===================================================================

// Envía el JSON por POST. Devuelve true si la API respondió 2xx.
bool enviarJson(const char* ruta, JsonDocument& doc) {
  if (WiFi.status() != WL_CONNECTED) {
    Serial.println("WiFi desconectado: no se envía.");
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

// tipoSensor: "MOVIMIENTO" o "LUZ" (deben coincidir con sensor.tipo_sensor)
bool enviarLectura(const char* tipoSensor, int valor) {
  JsonDocument doc;
  doc["mac"] = macNodo;
  doc["tipoSensor"] = tipoSensor;
  doc["valor"] = valor;
  return enviarJson("/api/lecturas", doc);
}

// accion: "ENCENDER", "APAGAR" o nullptr (evento sin actuador).
// actuador: "LED" o nullptr.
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

// ===================================================================
// WiFi
// ===================================================================

bool conectarWifi() {
  WiFi.begin(WIFI_SSID, WIFI_PASSWORD);
  Serial.print("Conectando a WiFi");

  unsigned long inicio = millis();
  while (WiFi.status() != WL_CONNECTED && millis() - inicio < WIFI_TIMEOUT_MS) {
    atenderAlarma();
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

// ===================================================================
// Ciclo principal (se ejecuta una vez por despertar)
// ===================================================================

void setup() {
  // 0. Pines: lo primero es leer el PIR, antes de que pase su tiempo en HIGH
  pinMode(PIR_PIN, INPUT);
  pinMode(LED_ROJO_PIN, OUTPUT);
  pinMode(LED_VERDE_PIN, OUTPUT);
  pinMode(LED_AZUL_PIN, OUTPUT);
  ledApagar();

  bool pirActivo = digitalRead(PIR_PIN) == HIGH;
  uint32_t razonReset = ESP.getResetInfoPtr()->reason;

  Serial.begin(115200);
  Serial.println();
  Serial.printf("Despertando. Razón de reset: %s (%u)\n", ESP.getResetReason().c_str(), razonReset);

  // 1. ¿Por qué despertó?
  if (razonReset == REASON_DEFAULT_RST || (razonReset == REASON_EXT_SYS_RST && !pirActivo)) {
    // Encendido (el PIR aún no es confiable) o botón de reset sin movimiento
    tipoDespertar = ARRANQUE;
  } else if (pirActivo) {
    tipoDespertar = MOVIMIENTO;
  } else {
    tipoDespertar = RUTINA;
  }

  // 2. Alarma local inmediata (antes del WiFi)
  if (tipoDespertar == MOVIMIENTO) {
    ledColor(true, false, false);   // rojo
    alarmaActiva = true;
    alarmaInicioMs = millis();
    Serial.println("Despertar por MOVIMIENTO: LED rojo encendido.");
  } else {
    Serial.println(tipoDespertar == ARRANQUE ? "Despertar por ARRANQUE." : "Despertar de RUTINA.");
  }

  int valorLuz = analogRead(LDR_PIN);
  Serial.printf("Lecturas: presencia=%s, luz=%d\n", pirActivo ? "SI" : "NO", valorLuz);

  WiFi.mode(WIFI_STA);
  macNodo = WiFi.macAddress();
  Serial.printf("MAC del nodo: %s\n", macNodo.c_str());

  // 3. Envío a la API
  bool conectado = conectarWifi();

  if (conectado) {
    if (tipoDespertar == ARRANQUE) {
      enviarEvento("NODO_INICIADO", nullptr, nullptr, "Nodo encendido y conectado a WiFi", nullptr);
    }

    // En el arranque el PIR no es confiable: se reporta 0
    enviarLectura("MOVIMIENTO", tipoDespertar == MOVIMIENTO ? 1 : 0);
    atenderAlarma();
    enviarLectura("LUZ", valorLuz);
    atenderAlarma();

    if (tipoDespertar == MOVIMIENTO) {
      enviarEvento("MOVIMIENTO_DETECTADO", "ENCENDER", "LED",
                   "PIR detectó movimiento dentro de la caja", "Despertar por PIR");
    }
  }

  // Esperar a que se cumplan los 5 s de alarma (si aún no)
  while (alarmaActiva) {
    atenderAlarma();
    delay(50);
  }

  if (conectado && tipoDespertar == MOVIMIENTO) {
    enviarEvento("ALARMA_APAGADA", "APAGAR", "LED",
                 "LED apagado después de 5 segundos", nullptr);
  }

  // 4. Dormir hasta el siguiente ciclo (o hasta que el PIR lo despierte)
  ledApagar();
  WiFi.disconnect(true);
  WiFi.mode(WIFI_OFF);
  Serial.println("Entrando en deep sleep 60 s...");
  Serial.flush();

  ESP.deepSleep(SLEEP_DURATION_US);
}

void loop() {
  // Vacío: el ESP8266 se reinicia al despertar del deep sleep y vuelve a setup().
}
