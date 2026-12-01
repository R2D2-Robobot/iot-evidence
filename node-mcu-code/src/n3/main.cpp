/*
  Nodo N3 - Pared de la caja (NodeMCU ESP8266)
  - HX711 + celda de carga (peso de los medicamentos, en gramos)
  - LED RGB en D7/D2/D5, buzzer en D6
  - Envia NODO_INICIADO al conectarse, PESO a la API cada 60 s y un evento cuando
    cambia el estado del peso (PESO_NORMAL, PESO_BAJO, ALARMA_PESO, ALARMA_APAGADA)
  - Si el HX711 no responde al arrancar, lo vuelve a buscar cada 5 s

  Uso:
    pio run -e N3 -t upload
    pio device monitor -e N3
*/

#include "HX711.h"
#include <ESP8266WiFi.h>
#include <ESP8266HTTPClient.h>
#include <ArduinoJson.h>

// Configuracion WiFi
const char* WIFI_SSID = "Tec-IoT";
const char* WIFI_PASSWORD = "spotless.magnetic.bridge";

// Servidor API
const char* API_BASE_URL = "http://10.14.255.113:5000";

// Pines del RGB
const int rojo = D7;
const int verde = D2;
const int azul = D5;

// Buzzer
const int buzzer = D6;

// Pines HX711
const int pinDT = D0;
const int pinSCK = D1;

// Calibracion
const float factor = 110.7;

// Limites de peso
const float pesoNormal = 75.0;
const float pesoCritico = 10.0;

// Tiempo entre envios de la lectura de peso (60 s, igual que los otros nodos)
const unsigned long intervaloEnvio = 60000;
unsigned long ultimoEnvio = 0;
unsigned long ultimoIntentoWifi = 0;
unsigned long ultimoIntentoInicio = 0;
unsigned long ultimoIntentoSensor = 0;
unsigned long ultimoIntentoEvento = 0;

HX711 balanza;

bool sensorListo = false;
bool alarmaHabilitada = false;
bool inicioRegistrado = false;   // ya se envio NODO_INICIADO en este arranque

String macNodo;
String estadoAnterior = "";

// Control del RGB
void ledColor(bool r, bool v, bool a) {
  digitalWrite(rojo, r ? HIGH : LOW);
  digitalWrite(verde, v ? HIGH : LOW);
  digitalWrite(azul, a ? HIGH : LOW);
}

// Conexion WiFi
void conectarWifi() {
  WiFi.mode(WIFI_STA);
  WiFi.begin(WIFI_SSID, WIFI_PASSWORD);

  Serial.println("Conectando a WiFi...");
}

// Enviar JSON a la API
bool enviarJson(const char* ruta, JsonDocument& doc) {

  if (WiFi.status() != WL_CONNECTED) {
    Serial.println("WiFi desconectado");
    return false;
  }

  WiFiClient cliente;
  HTTPClient http;

  String url = String(API_BASE_URL) + ruta;

  if (!http.begin(cliente, url)) {
    Serial.println("Error al iniciar HTTP");
    return false;
  }

  http.setTimeout(4000);
  http.addHeader("Content-Type", "application/json");

  String cuerpo;
  serializeJson(doc, cuerpo);

  Serial.print("Enviando: ");
  Serial.println(cuerpo);

  int codigo = http.POST(cuerpo);

  Serial.print("Respuesta HTTP: ");
  Serial.println(codigo);

  bool correcto = codigo >= 200 && codigo < 300;

  http.end();

  return correcto;
}

// Enviar lectura de peso
bool enviarLectura(float peso) {

  JsonDocument doc;

  doc["mac"] = macNodo;
  doc["tipoSensor"] = "PESO";
  doc["valor"] = peso;

  return enviarJson("/api/lecturas", doc);
}

// Evento de arranque: se envia una vez por encendido, en cuanto hay WiFi
bool enviarInicio() {

  JsonDocument doc;

  doc["mac"] = macNodo;
  doc["tipoEvento"] = "NODO_INICIADO";
  doc["descripcion"] = sensorListo ? "Nodo N3 encendido, sensor de peso listo"
                                   : "Nodo N3 encendido, sensor de peso no detectado";

  return enviarJson("/api/eventos", doc);
}

// Arma y envia un evento. accion: "ENCENDER", "APAGAR" o nullptr (sin actuadores).
// led / alarma indican que actuadores cambian (LED y BUZZER en la base de datos).
bool enviarEventoApi(const char* tipoEvento, const char* accion, bool led, bool alarma,
                     const char* descripcion, const char* motivo) {

  JsonDocument doc;

  doc["mac"] = macNodo;
  doc["tipoEvento"] = tipoEvento;

  if (accion != nullptr) {
    doc["accion"] = accion;
    JsonArray actuadores = doc["actuadores"].to<JsonArray>();
    if (led) actuadores.add("LED");
    if (alarma) actuadores.add("BUZZER");
  }

  if (descripcion != nullptr) doc["descripcion"] = descripcion;
  if (motivo != nullptr) doc["motivo"] = motivo;

  return enviarJson("/api/eventos", doc);
}

// Enviar los eventos de un cambio de estado del peso. En la base, el LED ENCENDIDO
// significa "alerta de peso" (amarillo o rojo) y el BUZZER sigue al buzzer fisico.
bool enviarEvento(String estado, String estadoPrevio) {

  if (estado == "NORMAL") {

    // Verde y buzzer apagado: se apagan las alertas
    return enviarEventoApi("PESO_NORMAL", "APAGAR", true, true,
                           "Peso de medicamentos normal", nullptr);

  } else if (estado == "ADVERTENCIA") {

    // Si venia de CRITICO, el buzzer se acaba de apagar
    bool alarmaApagada = true;
    if (estadoPrevio == "CRITICO") {
      alarmaApagada = enviarEventoApi("ALARMA_APAGADA", "APAGAR", false, true,
                                      "Buzzer apagado, el peso subio del limite critico", nullptr);
    }

    bool pesoBajo = enviarEventoApi("PESO_BAJO", "ENCENDER", true, false,
                                    "Disminucion del peso", "Posible retiro de medicamentos");
    return alarmaApagada && pesoBajo;

  } else if (estado == "CRITICO") {

    // Rojo y buzzer encendido
    return enviarEventoApi("ALARMA_PESO", "ENCENDER", true, true,
                           "Retiro de medicamentos", "Peso por debajo del limite");
  }

  return false;
}

// Busca el HX711 y hace la tara. Devuelve true si respondio dentro de "esperaMs".
bool detectarSensor(unsigned long esperaMs) {

  if (!balanza.wait_ready_timeout(esperaMs)) {
    return false;
  }

  balanza.tare(20);
  Serial.println("Sensor listo");
  return true;
}

void setup() {

  Serial.begin(115200);

  pinMode(rojo, OUTPUT);
  pinMode(verde, OUTPUT);
  pinMode(azul, OUTPUT);
  pinMode(buzzer, OUTPUT);

  ledColor(false, false, false);
  digitalWrite(buzzer, LOW);

  // Inicializar sensor
  balanza.begin(pinDT, pinSCK);
  balanza.set_scale(factor);

  delay(2000);

  sensorListo = detectarSensor(3000);

  if (!sensorListo) {

    ledColor(true, false, false);
    Serial.println("Sensor no detectado, se reintenta cada 5 s");
  }

  // Inicializar WiFi
  conectarWifi();

  macNodo = WiFi.macAddress();

  Serial.print("MAC del nodo: ");
  Serial.println(macNodo);
}

void loop() {

  // Intentar reconectar WiFi
  if (WiFi.status() != WL_CONNECTED) {

    if (millis() - ultimoIntentoWifi >= 20000) {

      ultimoIntentoWifi = millis();
      WiFi.reconnect();

    }
  }

  // Registrar el arranque una sola vez, en cuanto hay WiFi.
  // Si la API no responde, se reintenta como maximo cada 20 s.
  if (!inicioRegistrado && WiFi.status() == WL_CONNECTED &&
      (ultimoIntentoInicio == 0 || millis() - ultimoIntentoInicio >= 20000)) {

    ultimoIntentoInicio = millis();
    inicioRegistrado = enviarInicio();

  }

  // Si el HX711 no respondio al arrancar (cable flojo, sin alimentacion),
  // se vuelve a buscar cada 5 s en lugar de quedarse en error para siempre.
  if (!sensorListo && millis() - ultimoIntentoSensor >= 5000) {

    ultimoIntentoSensor = millis();
    Serial.println("Buscando el HX711...");
    sensorListo = detectarSensor(500);

  }

  if (sensorListo && balanza.is_ready()) {

    float peso = balanza.get_units(10);

    // Ruido de la celda: lo que quede abajo de 2 g, incluidos los negativos
    // despues de la tara, cuenta como 0 (la API no acepta pesos negativos).
    if (peso < 2) {
      peso = 0;
    }

    String estado;

    // Habilitar alarma despues de cargar la caja
    if (peso >= pesoNormal) {
      alarmaHabilitada = true;
    }

    // Control de alarmas
    if (!alarmaHabilitada) {

      estado = "ESPERANDO CARGA";

      ledColor(false, false, true);
      digitalWrite(buzzer, LOW);

    } else if (peso >= pesoNormal) {

      estado = "NORMAL";

      ledColor(false, true, false);
      digitalWrite(buzzer, LOW);

    } else if (peso >= pesoCritico) {

      estado = "ADVERTENCIA";

      ledColor(true, true, false);   // amarillo (rojo + verde)
      digitalWrite(buzzer, LOW);

    } else {

      estado = "CRITICO";

      ledColor(true, false, false);
      digitalWrite(buzzer, HIGH);
    }

    // Mostrar peso y estado
    Serial.print("Peso: ");
    Serial.print(peso, 1);
    Serial.print(" g | Estado: ");
    Serial.println(estado);

    // Enviar peso cada 60 segundos. La primera lectura sale en cuanto hay WiFi,
    // y solo se cuenta el intervalo si habia red (para no perder la primera).
    if (WiFi.status() == WL_CONNECTED &&
        (ultimoEnvio == 0 || millis() - ultimoEnvio >= intervaloEnvio)) {

      ultimoEnvio = millis();
      enviarLectura(peso);

    }

    // Enviar evento solamente cuando cambia el estado.
    // Si falla (sin WiFi, o la API responde error), se reintenta como maximo cada 20 s.
    if (estado != estadoAnterior) {

      if (estado == "ESPERANDO CARGA") {

        estadoAnterior = estado;

      } else if (ultimoIntentoEvento == 0 || millis() - ultimoIntentoEvento >= 20000) {

        if (enviarEvento(estado, estadoAnterior)) {
          estadoAnterior = estado;
          ultimoIntentoEvento = 0;
        } else {
          ultimoIntentoEvento = millis();
        }

      }
    }

  } else {

    ledColor(true, false, false);
    digitalWrite(buzzer, LOW);

    Serial.println("Error del sensor");
  }

  delay(500);
}
