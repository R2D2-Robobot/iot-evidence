/*
  Nodo N1 - Punto A de la caja (NodeMCU ESP8266)
  - DHT11 (temperatura y humedad), ACS712-05B (corriente del ventilador) en A0
  - Ventilador controlado por D6, LED RGB en D7/D8/D4
  - Envia TEMPERATURA, HUMEDAD y CORRIENTE a la API y los eventos
    TEMPERATURA_ALTA, TEMPERATURA_BAJA, TEMPERATURA_NORMALIZADA, HUMEDAD_ALTA

  Uso:
    pio run -e N1 -t upload
    pio device monitor -e N1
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

// ---------------- Pines del nodo N1 ----------------
#define DHT_PIN        D5
#define DHT_TIPO       DHT11
#define CORRIENTE_PIN  A0      // OUT del ACS712
#define RELE_PIN       D6      // rele del ventilador
#define LED_ROJO_PIN   D7
#define LED_VERDE_PIN  D8
#define LED_AZUL_PIN   D4      // PENDIENTE de hardware: mover a D2 (ver PENDIENTES_HARDWARE.md)

// ---------------- Umbrales (Tarea 3.2) ----------------
#define TEMP_MIN            2.0    // abajo de esto: critica baja
#define TEMP_NORMAL_MIN     4.0    // zona normal: 4 <= T < 6
#define TEMP_NORMAL_MAX     6.0    // desde 6 empieza la advertencia
#define TEMP_MAX            8.0    // arriba de esto: critica alta (ventilador)
#define HISTERESIS          1.0    // el ventilador se apaga hasta bajar de 7 C
#define HUMEDAD_MAX         65.0
#define LECTURAS_CONFIRMAR  3      // lecturas seguidas para confirmar un cambio

// ---------------- ACS712 ----------------
// Sensibilidad segun el chip: 05B = 0.185, 20A = 0.100, 30A = 0.066 (V/A)
#define ACS_SENSIBILIDAD  0.185
// Escala completa de A0 en la NodeMCU: tiene un divisor 220k/100k en la placa,
// asi que analogRead() = 1024 equivale a unos 3.2 V (no 3.3 V).
#define ADC_ESCALA_V      3.2
// Lectura de A0 con 0 A. Se mide en cada arranque con el ventilador apagado
// (calibrarCorriente), porque el cero real del ACS712 depende de su alimentacion.
float acsCeroAdc = 512;

// Si tu rele se activa con LOW, cambia esto a false
const bool RELE_ACTIVO_HIGH = true;

enum Zona { NORMAL, ADVERTENCIA, CRITICA_BAJA, CRITICA_ALTA };

DHT dht(DHT_PIN, DHT_TIPO);
String macNodo;
bool conectado = false;


// ---------------- Actuadores ----------------

void ledColor(bool rojo, bool verde, bool azul) {
  digitalWrite(LED_ROJO_PIN, rojo ? HIGH : LOW);
  digitalWrite(LED_VERDE_PIN, verde ? HIGH : LOW);
  digitalWrite(LED_AZUL_PIN, azul ? HIGH : LOW);
}

void ledApagar() {
  ledColor(false, false, false);
}

void ventilador(bool encender) {
  if (RELE_ACTIVO_HIGH) {
    digitalWrite(RELE_PIN, encender ? HIGH : LOW);
  } else {
    digitalWrite(RELE_PIN, encender ? LOW : HIGH);
  }
  Serial.println(encender ? "Ventilador: ENCENDIDO" : "Ventilador: APAGADO");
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

// Promedia varias lecturas de A0 porque la senal del ACS712 tiene ruido
float leerAdcPromedio(int muestras) {
  long suma = 0;
  for (int i = 0; i < muestras; i++) {
    suma += analogRead(CORRIENTE_PIN);
    delay(2);
  }
  return suma / (float)muestras;
}

// Mide el cero del ACS712. Llamar con el ventilador APAGADO.
void calibrarCorriente() {
  delay(100);   // deja que el ventilador se detenga
  acsCeroAdc = leerAdcPromedio(50);
  Serial.printf("ACS712: cero en %.1f (ADC)\n", acsCeroAdc);
}

// Corriente en mA como diferencia contra el cero calibrado.
// Resolucion: unos 17 mA por escalon del ADC (3.2 V / 1024 / 0.185 V/A).
float leerCorrienteMa() {
  float delta = leerAdcPromedio(20) - acsCeroAdc;
  return delta * (ADC_ESCALA_V / 1024.0) / ACS_SENSIBILIDAD * 1000.0;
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

// tipoSensor: "TEMPERATURA", "HUMEDAD" o "CORRIENTE" (deben coincidir con sensor.tipo_sensor)
bool enviarLectura(const char* tipoSensor, float valor) {
  JsonDocument doc;
  doc["mac"] = macNodo;
  doc["tipoSensor"] = tipoSensor;
  doc["valor"] = valor;
  return enviarJson("/api/lecturas", doc);
}

// accion: "ENCENDER", "APAGAR" o nullptr (evento sin actuador).
// actuador: "VENTILADOR", "LED" o nullptr.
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
    Serial.println("\nNo se pudo conectar a WiFi. Las lecturas de este ciclo se pierden.");
    return false;
  }

  Serial.printf("\nWiFi conectado. IP del nodo: %s\n", WiFi.localIP().toString().c_str());
  return true;
}

void enviarLecturas(float temperatura, float humedad, float corrienteMa) {
  if (!conectado) return;
  enviarLectura("TEMPERATURA", temperatura);
  if (!isnan(humedad)) enviarLectura("HUMEDAD", humedad);
  enviarLectura("CORRIENTE", corrienteMa);
}


// ---------------- Ventilacion ----------------
// El nodo se queda despierto mientras el ventilador este encendido.
// Mide la temperatura cada 2 s, la corriente cada 5 s y la humedad cada 10 s.
// Apaga el ventilador cuando hay 3 lecturas seguidas abajo de 7 C (8 - 1 de histeresis).
void ventilar() {
  ventilador(true);
  ledColor(true, false, false);

  int lecturasFrias = 0;
  int segundos = 0;
  float humedad = dht.readHumidity();
  float corrienteMa = leerCorrienteMa();

  while (lecturasFrias < LECTURAS_CONFIRMAR) {
    delay(2000);
    segundos += 2;

    float t = dht.readTemperature();
    if (isnan(t)) {
      Serial.println("DHT11: lectura fallida, se ignora.");
      continue;
    }

    if (segundos % 10 == 0) humedad = dht.readHumidity();
    if (segundos % 6 == 0) corrienteMa = leerCorrienteMa();   // aprox. cada 5 s

    Serial.printf("Ventilando... T=%.1f C  H=%.1f %%  I=%.0f mA\n", t, humedad, corrienteMa);

    if (t <= TEMP_MAX - HISTERESIS) {
      lecturasFrias++;
    } else {
      lecturasFrias = 0;
    }

    if (segundos % 10 == 0) {
      enviarLecturas(t, humedad, corrienteMa);
    }
  }

  ventilador(false);
  if (conectado) {
    enviarEvento("TEMPERATURA_NORMALIZADA", "APAGAR", "VENTILADOR",
                 "Ventilador apagado, la temperatura bajo de 7 C", "3 lecturas seguidas abajo de 7 C");
  }
}


// ---------------- Programa principal ----------------

void setup() {
  pinMode(RELE_PIN, OUTPUT);
  pinMode(LED_ROJO_PIN, OUTPUT);
  pinMode(LED_VERDE_PIN, OUTPUT);
  pinMode(LED_AZUL_PIN, OUTPUT);
  ventilador(false);
  ledApagar();

  Serial.begin(115200);
  Serial.println();
  uint32_t razonReset = ESP.getResetInfoPtr()->reason;
  Serial.printf("Despertando. Razon de reset: %s (%u)\n", ESP.getResetReason().c_str(), razonReset);
  bool arranque = (razonReset == REASON_DEFAULT_RST || razonReset == REASON_EXT_SYS_RST);

  calibrarCorriente();   // con el ventilador apagado, antes de cualquier lectura de corriente

  dht.begin();
  delay(2000);   // el DHT11 necesita un momento despues de encender

  // 1. Tres lecturas de temperatura, una cada 2 s, para confirmar la zona
  float suma = 0;
  int validas = 0;
  int arriba = 0;   // lecturas > 8 C
  int abajo = 0;    // lecturas < 2 C

  for (int i = 0; i < LECTURAS_CONFIRMAR; i++) {
    float t = dht.readTemperature();
    if (!isnan(t)) {
      Serial.printf("Lectura %d: %.1f C\n", i + 1, t);
      suma += t;
      validas++;
      if (t > TEMP_MAX) arriba++;
      if (t < TEMP_MIN) abajo++;
    } else {
      Serial.printf("Lectura %d: error del DHT11\n", i + 1);
    }
    if (i < LECTURAS_CONFIRMAR - 1) delay(2000);
  }

  float humedad = dht.readHumidity();
  float corrienteMa = leerCorrienteMa();

  // 2. Decidir la zona
  Zona zona = NORMAL;
  float temperatura = NAN;
  if (validas > 0) {
    temperatura = suma / validas;
    if (arriba == LECTURAS_CONFIRMAR) {
      zona = CRITICA_ALTA;
    } else if (abajo == LECTURAS_CONFIRMAR) {
      zona = CRITICA_BAJA;
    } else {
      zona = zonaDe(temperatura);
      if (zona == CRITICA_ALTA || zona == CRITICA_BAJA) zona = ADVERTENCIA;  // aun no confirmada
    }
    Serial.printf("Promedio: T=%.1f C  H=%.1f %%  I=%.0f mA  Zona: %s\n",
                  temperatura, humedad, corrienteMa, nombreZona(zona));
  } else {
    Serial.println("No hubo lecturas validas del DHT11.");
  }

  // 3. Alarma local inmediata (antes del WiFi)
  if (validas > 0) ledSegunZona(zona);

  // 4. Envio a la API
  WiFi.mode(WIFI_STA);
  macNodo = WiFi.macAddress();
  Serial.printf("MAC del nodo: %s\n", macNodo.c_str());
  conectado = conectarWifi();

  if (conectado) {
    if (arranque) {
      enviarEvento("NODO_INICIADO", nullptr, nullptr, "Nodo N1 encendido y conectado a WiFi", nullptr);
    }

    if (validas > 0) {
      enviarLecturas(temperatura, humedad, corrienteMa);
    }

    if (zona == CRITICA_ALTA) {
      enviarEvento("TEMPERATURA_ALTA", "ENCENDER", "VENTILADOR",
                   "Temperatura arriba de 8 C dentro de la caja", "3 lecturas seguidas arriba de 8 C");
    } else if (zona == CRITICA_BAJA) {
      enviarEvento("TEMPERATURA_BAJA", "ENCENDER", "LED",
                   "Temperatura abajo de 2 C dentro de la caja", "3 lecturas seguidas abajo de 2 C");
    }

    if (!isnan(humedad) && humedad > HUMEDAD_MAX) {
      enviarEvento("HUMEDAD_ALTA", nullptr, nullptr, "Humedad arriba del limite", "Humedad mayor a 65 %");
    }
  }

  // 5. Si hace demasiado calor, se queda despierto ventilando
  if (zona == CRITICA_ALTA) {
    ventilar();
  } else {
    delay(3000);   // deja ver el color del LED un momento
  }

  // 6. Dormir hasta el siguiente ciclo
  ventilador(false);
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
