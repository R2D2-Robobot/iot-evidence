/*
  Nodo N1 - Ventilador de la caja (NodeMCU ESP8266)
  - DHT11 (temperatura y humedad) en D5, ACS712-05B (corriente del ventilador) en A0
  - Ventilador (rele) en D6, LED RGB en D7 (rojo), D8 (verde), D4 (azul)
  - Envia TEMPERATURA, HUMEDAD y CORRIENTE a la API y los eventos
    TEMPERATURA_ALTA, TEMPERATURA_BAJA, TEMPERATURA_NORMALIZADA, HUMEDAD_ALTA

  El ventilador decide con el PROMEDIO DE LA CAJA que calcula la base de datos:
    GET /api/nodos/{mac}/temperatura -> datos.temperaturaPromedio
    = promedio de la ultima lectura (de los ultimos 5 min) de cada sensor de
      TEMPERATURA del viaje (hoy el DHT11 de N1 y el de N2).
  N1 manda primero su propia lectura y despues pide el promedio, para que incluya la suya.
  Si no hay WiFi, la API no responde o no hay lecturas recientes, usa solo su DHT11
  (3 lecturas seguidas, como antes).

  Umbrales de prueba a temperatura ambiente (18-30 C). La API usa los mismos en
  appsettings.json -> ReglasNegocio -> TemperaturaMinima / TemperaturaMaxima.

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
// En false, el nodo espera 20 s entre mediciones en lugar de dormir.
const bool USAR_DEEP_SLEEP = false;   // false = mide cada 20 s sin dormir ni reiniciar

// ---------------- Pines del nodo N1 ----------------
#define DHT_PIN        D5
#define DHT_TIPO       DHT11
#define CORRIENTE_PIN  A0      // OUT del ACS712
#define RELE_PIN       D6      // rele del ventilador
#define LED_ROJO_PIN   D7
#define LED_VERDE_PIN  D8
#define LED_AZUL_PIN   D4

// ---------------- Umbrales de temperatura ----------------
// Deben coincidir con TemperaturaMinima (18) y TemperaturaMaxima (30) de la API.
#define TEMP_MIN            18.0   // abajo de esto: critica baja
#define TEMP_NORMAL_MIN     22.0   // zona normal: 22 <= T < 26
#define TEMP_NORMAL_MAX     26.0   // desde 26 empieza la advertencia
#define TEMP_MAX            30.0   // arriba de esto: critica alta (ventilador)
#define HISTERESIS          1.0    // el ventilador se apaga hasta bajar de 29 C
#define HUMEDAD_MAX         65.0
#define LECTURAS_CONFIRMAR  3      // lecturas locales seguidas para confirmar un cambio (sin API)
#define CONSULTAS_APAGAR    2      // promedios de la base seguidos abajo de 29 C para apagar
#define VENTILANDO_ENVIO_S  10     // mientras ventila: cada cuanto manda lecturas y pide el promedio

// ---------------- ACS712 ----------------
// Sensibilidad segun el chip: 05B = 0.185, 20A = 0.100, 30A = 0.066 (V/A)
#define ACS_SENSIBILIDAD  0.185
#define ACS_CERO          2.5     // voltaje de salida con 0 A

// Si tu rele se activa con LOW, cambia esto a false
const bool RELE_ACTIVO_HIGH = true;

enum Zona { NORMAL, ADVERTENCIA, CRITICA_BAJA, CRITICA_ALTA };

DHT dht(DHT_PIN, DHT_TIPO);
String macNodo;
bool conectado = false;

// Promedio de la caja que devolvio la API en la ultima consulta
struct PromedioCaja {
  bool valido = false;      // false: sin WiFi, sin respuesta o sin lecturas recientes
  float temperatura = NAN;
  int sensores = 0;
  String detalle;           // por ejemplo "N1=24.0, N2=25.0"
};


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

// Promedia varias lecturas del ACS712 porque la senal tiene ruido
float leerCorrienteMa() {
  long suma = 0;
  for (int i = 0; i < 20; i++) {
    suma += analogRead(CORRIENTE_PIN);
    delay(2);
  }
  float lectura = suma / 20.0;
  float voltaje = lectura * 3.3 / 1023.0;
  float corriente = (voltaje - ACS_CERO) / ACS_SENSIBILIDAD;
  return corriente * 1000.0;
}


// ---------------- API ----------------

// Hace la peticion: POST si cuerpoJson no es nullptr, GET si es nullptr.
// Si respuesta no es nullptr, guarda el JSON que contesto la API ({ exito, mensaje, datos }).
// Devuelve true si la API respondio 2xx.
bool pedirApi(const String& ruta, JsonDocument* cuerpoJson, JsonDocument* respuesta) {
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

  int codigo;
  if (cuerpoJson != nullptr) {
    String cuerpo;
    serializeJson(*cuerpoJson, cuerpo);
    Serial.printf("\nPOST %s\n%s\n", ruta.c_str(), cuerpo.c_str());
    http.addHeader("Content-Type", "application/json");
    codigo = http.POST(cuerpo);
  } else {
    Serial.printf("\nGET %s\n", ruta.c_str());
    codigo = http.GET();
  }

  bool ok = codigo >= 200 && codigo < 300;
  if (codigo > 0) {
    String texto = http.getString();
    Serial.printf("HTTP %d: %s\n", codigo, texto.c_str());
    if (respuesta != nullptr && deserializeJson(*respuesta, texto)) {
      Serial.println("La respuesta no es JSON valido.");
      ok = false;
    }
  } else {
    Serial.printf("Error HTTP: %s\n", http.errorToString(codigo).c_str());
  }

  http.end();
  return ok;
}

bool enviarJson(const char* ruta, JsonDocument& doc) {
  return pedirApi(ruta, &doc, nullptr);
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

// GET /api/nodos/{mac}/temperatura: promedio de la ultima lectura de cada sensor
// de temperatura del viaje (calculado en MySQL con sp_temperature_status_by_trip).
PromedioCaja consultarPromedioCaja() {
  PromedioCaja p;
  if (!conectado) return p;

  JsonDocument respuesta;
  if (!pedirApi("/api/nodos/" + macNodo + "/temperatura", nullptr, &respuesta)) {
    Serial.println("Sin promedio de la base: se usa el DHT11 de N1.");
    return p;
  }

  JsonObject datos = respuesta["datos"];
  p.sensores = datos["sensoresConDatos"] | 0;
  if (p.sensores <= 0 || datos["temperaturaPromedio"].isNull()) {
    Serial.println("La base no tiene lecturas recientes de temperatura: se usa el DHT11 de N1.");
    return p;
  }

  p.valido = true;
  p.temperatura = datos["temperaturaPromedio"].as<float>();
  p.detalle = datos["detalle"] | "";
  Serial.printf("Promedio de la caja: %.2f C con %d sensores (%s)\n",
                p.temperatura, p.sensores, p.detalle.c_str());
  return p;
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
  if (!isnan(temperatura)) enviarLectura("TEMPERATURA", temperatura);
  if (!isnan(humedad)) enviarLectura("HUMEDAD", humedad);
  enviarLectura("CORRIENTE", corrienteMa);
}


// ---------------- Ventilacion ----------------
// El nodo se queda ventilando mientras el promedio de la caja siga alto.
// Mide su DHT11 cada 2 s; cada 10 s manda sus lecturas y pide el promedio a la base.
// Se apaga con CONSULTAS_APAGAR promedios seguidos <= 29 C (30 - 1 de histeresis).
// Si la API no responde, se apaga con 3 lecturas locales seguidas <= 29 C (como antes).
void ventilar() {
  ventilador(true);
  ledColor(true, false, false);

  int lecturasFrias = 0;    // lecturas locales seguidas <= 29 C
  int consultasFrias = 0;   // promedios de la base seguidos <= 29 C
  bool usandoBase = false;  // la ultima consulta a la base respondio con un promedio
  int segundos = 0;
  float humedad = dht.readHumidity();
  float corrienteMa = leerCorrienteMa();
  float ultimoPromedio = NAN;

  while (true) {
    delay(2000);
    segundos += 2;

    float t = dht.readTemperature();
    if (segundos % 10 == 0) humedad = dht.readHumidity();
    if (segundos % 6 == 0) corrienteMa = leerCorrienteMa();   // aprox. cada 5 s

    if (isnan(t)) {
      Serial.println("DHT11: lectura fallida, se ignora.");
    } else {
      Serial.printf("Ventilando... T(N1)=%.1f C  H=%.1f %%  I=%.0f mA\n", t, humedad, corrienteMa);
      lecturasFrias = (t <= TEMP_MAX - HISTERESIS) ? lecturasFrias + 1 : 0;
    }

    if (segundos % VENTILANDO_ENVIO_S == 0) {
      if (!conectado) conectado = (WiFi.status() == WL_CONNECTED);
      enviarLecturas(t, humedad, corrienteMa);
      PromedioCaja p = consultarPromedioCaja();
      usandoBase = p.valido;
      if (p.valido) {
        ultimoPromedio = p.temperatura;
        consultasFrias = (p.temperatura <= TEMP_MAX - HISTERESIS) ? consultasFrias + 1 : 0;
      }
    }

    if (usandoBase && consultasFrias >= CONSULTAS_APAGAR) break;
    if (!usandoBase && lecturasFrias >= LECTURAS_CONFIRMAR) break;
  }

  ventilador(false);
  if (conectado) {
    char descripcion[100];
    char motivo[100];
    if (usandoBase) {
      snprintf(descripcion, sizeof(descripcion),
               "Ventilador apagado, promedio de la caja %.1f C", ultimoPromedio);
      snprintf(motivo, sizeof(motivo), "%d promedios seguidos abajo de %.0f C",
               CONSULTAS_APAGAR, TEMP_MAX - HISTERESIS);
    } else {
      snprintf(descripcion, sizeof(descripcion),
               "Ventilador apagado, la temperatura de N1 bajo de %.0f C", TEMP_MAX - HISTERESIS);
      snprintf(motivo, sizeof(motivo), "%d lecturas seguidas de N1 abajo de %.0f C (sin API)",
               LECTURAS_CONFIRMAR, TEMP_MAX - HISTERESIS);
    }
    enviarEvento("TEMPERATURA_NORMALIZADA", "APAGAR", "VENTILADOR", descripcion, motivo);
  }
}


// ---------------- Programa principal ----------------

// Un ciclo completo: medir, mandar a la API, pedir el promedio de la caja,
// decidir la zona, prender el LED y ventilar si hace falta.
void cicloMedicion(bool arranque) {
  // 1. Tres lecturas del DHT11 de N1, una cada 2 s
  float suma = 0;
  int validas = 0;
  int arriba = 0;   // lecturas > 30 C
  int abajo = 0;    // lecturas < 18 C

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

  // 2. Zona local (respaldo si no hay API), con 3 lecturas seguidas para lo critico
  Zona zonaLocal = NORMAL;
  float temperaturaN1 = NAN;
  if (validas > 0) {
    temperaturaN1 = suma / validas;
    if (arriba == LECTURAS_CONFIRMAR) {
      zonaLocal = CRITICA_ALTA;
    } else if (abajo == LECTURAS_CONFIRMAR) {
      zonaLocal = CRITICA_BAJA;
    } else {
      zonaLocal = zonaDe(temperaturaN1);
      if (zonaLocal == CRITICA_ALTA || zonaLocal == CRITICA_BAJA) zonaLocal = ADVERTENCIA;  // aun no confirmada
    }
    Serial.printf("N1: T=%.1f C  H=%.1f %%  I=%.0f mA  Zona local: %s\n",
                  temperaturaN1, humedad, corrienteMa, nombreZona(zonaLocal));
    ledSegunZona(zonaLocal);   // alarma local inmediata (antes del WiFi)
  } else {
    Serial.println("No hubo lecturas validas del DHT11.");
  }

  // 3. Envio a la API (si se perdio el WiFi, se vuelve a conectar)
  conectado = (WiFi.status() == WL_CONNECTED);
  if (!conectado) conectado = conectarWifi();

  if (conectado) {
    if (arranque) {
      enviarEvento("NODO_INICIADO", nullptr, nullptr, "Nodo N1 encendido y conectado a WiFi", nullptr);
    }
    if (validas > 0) {
      enviarLecturas(temperaturaN1, humedad, corrienteMa);
    }
  }

  // 4. Decidir con el promedio de la caja (ya incluye la lectura que se acaba de mandar)
  PromedioCaja p = consultarPromedioCaja();
  Zona zona;
  bool hayDatos;
  if (p.valido) {
    zona = zonaDe(p.temperatura);
    hayDatos = true;
    Serial.printf("Decision con el PROMEDIO DE LA CAJA: %.2f C -> %s\n", p.temperatura, nombreZona(zona));
  } else {
    zona = zonaLocal;
    hayDatos = validas > 0;
    Serial.printf("Decision con el DHT11 de N1 (respaldo): %s\n", hayDatos ? nombreZona(zona) : "sin datos");
  }
  if (hayDatos) ledSegunZona(zona);

  // 5. Eventos
  if (conectado && hayDatos) {
    char descripcion[200];
    char motivo[100];
    if (zona == CRITICA_ALTA || zona == CRITICA_BAJA) {
      bool alta = zona == CRITICA_ALTA;
      if (p.valido) {
        snprintf(descripcion, sizeof(descripcion), "Promedio de la caja %.1f C (%s)",
                 p.temperatura, p.detalle.c_str());
        snprintf(motivo, sizeof(motivo), "Promedio de %d sensores %s de %.0f C",
                 p.sensores, alta ? "arriba" : "abajo", alta ? TEMP_MAX : TEMP_MIN);
      } else {
        snprintf(descripcion, sizeof(descripcion), "Temperatura de N1 %.1f C (sin promedio de la base)",
                 temperaturaN1);
        snprintf(motivo, sizeof(motivo), "3 lecturas seguidas de N1 %s de %.0f C",
                 alta ? "arriba" : "abajo", alta ? TEMP_MAX : TEMP_MIN);
      }
      if (alta) {
        enviarEvento("TEMPERATURA_ALTA", "ENCENDER", "VENTILADOR", descripcion, motivo);
      } else {
        enviarEvento("TEMPERATURA_BAJA", "ENCENDER", "LED", descripcion, motivo);
      }
    }

    if (!isnan(humedad) && humedad > HUMEDAD_MAX) {
      enviarEvento("HUMEDAD_ALTA", nullptr, nullptr, "Humedad arriba del limite", "Humedad mayor a 65 %");
    }
  }

  // 6. Si la caja esta demasiado caliente, se queda ventilando hasta que baje
  if (hayDatos && zona == CRITICA_ALTA) {
    ventilar();
    ledSegunZona(ADVERTENCIA);   // ya bajo de 29 C: queda en amarillo
  }
}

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

  dht.begin();
  delay(2000);   // el DHT11 necesita un momento despues de encender

  WiFi.mode(WIFI_STA);
  WiFi.setAutoReconnect(true);
  macNodo = WiFi.macAddress();
  Serial.printf("MAC del nodo: %s\n", macNodo.c_str());

  cicloMedicion(arranque);

  if (USAR_DEEP_SLEEP) {
    delay(3000);   // deja ver el color del LED un momento
    ventilador(false);
    ledApagar();
    WiFi.disconnect(true);
    WiFi.mode(WIFI_OFF);
    Serial.println("Entrando en deep sleep 60 s...");
    Serial.flush();
    ESP.deepSleep(SLEEP_DURATION_US);
  }

  Serial.println("Siguiente medicion en 20 s. El LED se queda con el color de la zona.");
}

void loop() {
  // Solo llega aqui si USAR_DEEP_SLEEP es false:
  // espera 20 s y vuelve a medir, sin dormir ni reiniciar.
  delay(20000);
  Serial.println("\n--- Nueva medicion ---");
  cicloMedicion(false);
  Serial.println("Siguiente medicion en 20 s.");
}
