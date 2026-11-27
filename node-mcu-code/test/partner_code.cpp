#include <ESP8266WiFi.h>
#include <ESP8266HTTPClient.h>
#include <ArduinoJson.h>
#include <time.h>

// --- Configuración ---
const char* ssid = "Tec-IoT";
const char* password = "spotless.magnetic.bridge";
const char* apiUrl = "http://192.168.1.100:5000/api/lecturas";
#define SLEEP_DURATION_US (60ULL * 1000000ULL)

// Pines del nodo N5
#define PIR_PIN D5
#define LDR_PIN A0

// Variables
int valorLuz = 0;
bool presencia = false;

// Obtener fecha y hora
String obtenerTimestamp() {
  time_t ahora = time(nullptr);
  // Comprobar si el reloj ya se sincronizo
  if (ahora < 1700000000) {
    return "";
  }
  struct tm* tiempo = gmtime(&ahora);
  char fecha[25];
  strftime(fecha, sizeof(fecha), "%Y-%m-%dT%H:%M:%SZ", tiempo);
  return String(fecha);
}

// Enviar json a la API
void enviarLectura(String variable, float valor, String unidad, String timestamp) {

  if (WiFi.status() != WL_CONNECTED) {
    Serial.println("WiFi desconectado.");
    return;
  }
  WiFiClient cliente;
  HTTPClient http;

  // Conectar con la API
  if (!http.begin(cliente, apiUrl)) {
    Serial.println("No se pudo iniciar HTTP.");
    return;
  }
  http.addHeader("Content-Type", "application/json");
  
  // Crear documento JSON
  StaticJsonDocument<256> doc;
  doc["id_nodo"] = "N5";
  doc["variable"] = variable;
  doc["valor"] = valor;
  doc["unidad"] = unidad;
  if (timestamp.length() > 0) {
    doc["timestamp"] = timestamp;
  }

  // Convertir JSON a String
  String jsonString;
  serializeJson(doc, jsonString);
  Serial.println("\nEnviando JSON:");
  Serial.println(jsonString);

  // Enviar mediante POST
  int httpCode = http.POST(jsonString);

  if (httpCode > 0) {
    Serial.printf("Codigo HTTP: %d\n", httpCode);
    String respuesta = http.getString();
    Serial.println("Respuesta del servidor:");
    Serial.println(respuesta);
  } else {
    Serial.print("Error HTTP: ");
    Serial.println(http.errorToString(httpCode));

  }

  http.end();
}

void setup() {
  Serial.begin(115200);
  Serial.println("Despertando...");

   // Configurar sensores
  pinMode(PIR_PIN, INPUT);

  // Leer sensores
  presencia = (digitalRead(PIR_PIN) == HIGH);
  valorLuz = analogRead(LDR_PIN);
  Serial.println("Lecturas obtenidas:");
  Serial.print("Presencia: ");
  Serial.println(presencia ? "SI" : "NO");
  Serial.print("Iluminacion: ");
  Serial.println(valorLuz);
  
  WiFi.mode(WIFI_STA);
  WiFi.begin(ssid, password);

  Serial.print("Conectando a WiFi");

  unsigned long inicio = millis();
  while (WiFi.status() != WL_CONNECTED && millis() - inicio < 20000) {
    delay(500);
    Serial.print(".");
  }

  if (WiFi.status() == WL_CONNECTED) {
    Serial.println("\nWiFi conectado.");
    Serial.print("IP del nodo: ");
    Serial.println(WiFi.localIP());

    // Sincronizar hora mediante NTP (UTC)
    configTime(0, 0, "pool.ntp.org", "time.nist.gov");
    unsigned long inicioNTP = millis();
    while (time(nullptr) < 1700000000 && millis() - inicioNTP < 10000) {
      delay(250);
    }
    String timestamp = obtenerTimestamp();

    // Enviar lecturas json
    // Lectura del PIR
    enviarLectura(
      "presencia",
      presencia ? 1 : 0,
      "boolean",
      timestamp
    );

    // Lectura de la fotorresistencia
    enviarLectura(
      "iluminacion",
      valorLuz,
      "ADC",
      timestamp
    );

  } else {
    Serial.println("\nNo se pudo conectar a WiFi.");
    Serial.println("Se conservaran las lecturas para el siguiente ciclo? No.");
  }

  // 4. Desconectar WiFi y dormir
  WiFi.disconnect(true);
  WiFi.mode(WIFI_OFF);
  Serial.println("Entrando en Deep Sleep...");
  Serial.flush();

  ESP.deepSleep(SLEEP_DURATION_US);
}

void loop() {
  // Vacío: el ESP32 se reinicia antes de llegar aquí.
}