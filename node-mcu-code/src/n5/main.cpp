/*
  Nodo N5 - PIR + fotorresistencia + LED RGB (NodeMCU ESP8266)

  - Cada 60 s despierta (o antes, si el PIR lo despierta), manda MOVIMIENTO y LUZ
    a la API y vuelve a dormir.
  - Cuando el PIR lo despierta (se abrio la caja), pregunta a la API si hay un
    acceso autorizado vigente: GET /api/nodos/{mac}/acceso -> datos.isAuthorizedAccess.
    Es true durante 60 s despues de que N4 lee una tarjeta autorizada.
      * true : registra APERTURA_AUTORIZADA (sin alarma).
      * false: enciende el LED rojo 5 s y registra APERTURA_NO_AUTORIZADA
              (ENCENDER LED) y luego ALARMA_APAGADA (APAGAR LED).
    Si no hay WiFi o la API no responde, la apertura se trata como NO autorizada.
  - Doble verificación: un PIR en HIGH solo cuenta como apertura si la LDR también ve
    luz (LUZ >= UMBRAL_LUZ_APERTURA durante una ventana de 2 s). Si el PIR se activó
    pero la caja sigue oscura, se descarta como disparo falso y el ciclo es de RUTINA.

  Conexiones:
    D0 (GPIO16) -> RST, para despertar del deep sleep
    PIR -> D2 y tambien a RST (capacitor 1 uF + transistor) para despertar al detectar movimiento
    LDR -> A0 (divisor: 3V3 -> LDR -> A0 -> ~3 kOhm -> GND; más luz = valor más alto)     LED RGB -> D8 (rojo), D6 (verde), D7 (azul)

  Uso:
    pio run -e N5 -t upload
    pio device monitor -e N5
*/

#include <ESP8266WiFi.h>
#include <ESP8266HTTPClient.h>
#include <ArduinoJson.h>


const char* WIFI_SSID     = "Tec-IoT";
const char* WIFI_PASSWORD = "spotless.magnetic.bridge";

const char* API_BASE_URL  = "http://10.14.255.113:5000";

#define SLEEP_DURATION_US   (60ULL * 1000000ULL)   // despertar de rutina cada 60 s
#define ALARMA_DURACION_MS  5000UL                 // LED rojo 5 s en una apertura no autorizada
#define WIFI_TIMEOUT_MS     20000UL
#define HTTP_TIMEOUT_MS     4000
#define UMBRAL_LUZ_APERTURA 600     // igual a ReglasNegocio.UmbralLuzAlerta de la API (calibrado con LDR-testing)
#define VENTANA_LUZ_MS      2000UL  // tras el PIR, cuánto tiempo se busca luz (la tapa puede tardar en abrirse)


#define PIR_PIN       D2   // GPIO4, igual que el circuito de despertar
#define LDR_PIN       A0
#define LED_ROJO_PIN  D8
#define LED_VERDE_PIN D6
#define LED_AZUL_PIN  D7


enum TipoDespertar { ARRANQUE, MOVIMIENTO, RUTINA };

TipoDespertar tipoDespertar = RUTINA;
bool alarmaActiva = false;
unsigned long alarmaInicioMs = 0;
String macNodo;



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



// Hace la petición: POST si cuerpoJson no es nullptr, GET si es nullptr.
// Si respuesta no es nullptr, guarda el JSON que contestó la API ({ exito, mensaje, datos }).
// Devuelve true si la API respondió 2xx.
bool pedirApi(const String& ruta, JsonDocument* cuerpoJson, JsonDocument* respuesta) {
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
      Serial.println("La respuesta no es JSON válido.");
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

// GET /api/nodos/{mac}/acceso: true si N4 leyó una tarjeta autorizada en el último minuto.
// Si la API no responde, devuelve false (la apertura se trata como no autorizada).
bool consultarAccesoAutorizado() {
  JsonDocument respuesta;
  if (!pedirApi("/api/nodos/" + macNodo + "/acceso", nullptr, &respuesta)) {
    Serial.println("No se pudo consultar el acceso: se trata como NO autorizado.");
    return false;
  }
  bool autorizado = respuesta["datos"]["isAuthorizedAccess"] | false;
  Serial.printf("isAuthorizedAccess = %s\n", autorizado ? "true" : "false");
  return autorizado;
}

// Doble verificación de apertura: busca LUZ >= UMBRAL_LUZ_APERTURA durante VENTANA_LUZ_MS.
// Devuelve true en cuanto una lectura supera el umbral; guarda en valorLuz la lectura más alta.
bool confirmarAperturaConLuz(int& valorLuz) {
  unsigned long inicio = millis();
  do {
    int v = analogRead(LDR_PIN);
    if (v > valorLuz) valorLuz = v;
    if (v >= UMBRAL_LUZ_APERTURA) return true;
    delay(100);
  } while (millis() - inicio < VENTANA_LUZ_MS);
  return false;
}

// Alarma local: LED rojo durante ALARMA_DURACION_MS
void encenderAlarma() {
  ledColor(true, false, false);
  alarmaActiva = true;
  alarmaInicioMs = millis();
  Serial.println("Apertura NO autorizada: LED rojo encendido.");
}



// Explica en el monitor serial por que no conecto: estado del WiFi y si la red se ve
void diagnosticarWifi() {
  wl_status_t estado = WiFi.status();
  const char* texto =
      estado == WL_NO_SSID_AVAIL  ? "no encuentra la red (nombre mal escrito, fuera de alcance o red de 5 GHz)" :
      estado == WL_WRONG_PASSWORD ? "contraseña incorrecta" :
      estado == WL_CONNECT_FAILED ? "la red rechazo la conexion (contraseña o filtro por MAC)" :
      estado == WL_DISCONNECTED   ? "sin respuesta de la red (filtro por MAC, señal debil o router lleno)" :
      estado == WL_IDLE_STATUS    ? "sigue intentando (señal debil)" : "otro";
  Serial.printf("Diagnostico WiFi: estado %d = %s\n", estado, texto);
  Serial.printf("MAC de esta placa: %s (si la red filtra por MAC, debe estar registrada)\n",
                WiFi.macAddress().c_str());

  // Busca la red para saber si se ve y con que señal (tarda unos 2 s)
  int redes = WiFi.scanNetworks();
  bool encontrada = false;
  for (int i = 0; i < redes; i++) {
    if (WiFi.SSID(i) == WIFI_SSID) {
      encontrada = true;
      Serial.printf("La red \"%s\" SI se ve: señal %d dBm, canal %d %s\n", WIFI_SSID, WiFi.RSSI(i),
                    WiFi.channel(i), WiFi.RSSI(i) < -80 ? "(muy debil: acerca el nodo)" : "");
    }
  }
  if (!encontrada) {
    Serial.printf("La red \"%s\" NO se ve. Redes encontradas: %d\n", WIFI_SSID, redes);
    for (int i = 0; i < redes && i < 8; i++) {
      Serial.printf("  - %s (%d dBm)\n", WiFi.SSID(i).c_str(), WiFi.RSSI(i));
    }
  }
  WiFi.scanDelete();
}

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
    diagnosticarWifi();
    return false;
  }

  Serial.printf("\nWiFi conectado. IP del nodo: %s\n", WiFi.localIP().toString().c_str());
  return true;
}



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
    tipoDespertar = MOVIMIENTO;   // se confirma con la LDR más abajo
  } else {
    tipoDespertar = RUTINA;
  }

  int valorLuz = analogRead(LDR_PIN);

  // 1b. Doble verificación: PIR en HIGH + luz = caja abierta. Sin luz = disparo falso del PIR.
  if (tipoDespertar == MOVIMIENTO) {
    if (confirmarAperturaConLuz(valorLuz)) {
      Serial.printf("PIR en HIGH y luz %d >= %d: apertura confirmada.\n", valorLuz, UMBRAL_LUZ_APERTURA);
    } else {
      Serial.printf("PIR en HIGH pero luz %d < %d durante %lu s: disparo falso descartado.\n",
                    valorLuz, UMBRAL_LUZ_APERTURA, VENTANA_LUZ_MS / 1000);
      tipoDespertar = RUTINA;
    }
  }

  // 2. Con MOVIMIENTO todavía no se enciende la alarma: primero se pregunta a la API
  //    si la apertura fue autorizada (tarjeta en N4 en el último minuto).
  if (tipoDespertar == MOVIMIENTO) {
    Serial.println("Despertar por MOVIMIENTO: se revisa si hay acceso autorizado.");
  } else {
    Serial.println(tipoDespertar == ARRANQUE ? "Despertar por ARRANQUE." : "Despertar de RUTINA.");
  }

  Serial.printf("Lecturas: presencia=%s, luz=%d\n", pirActivo ? "SI" : "NO", valorLuz);

  WiFi.mode(WIFI_STA);
  macNodo = WiFi.macAddress();
  Serial.printf("MAC del nodo: %s\n", macNodo.c_str());

  // 3. Envío a la API
  bool conectado = conectarWifi();

  // 3a. Apertura: ¿autorizada? (sin WiFi no se puede saber: se trata como no autorizada)
  bool aperturaAutorizada = false;
  if (tipoDespertar == MOVIMIENTO) {
    aperturaAutorizada = conectado && consultarAccesoAutorizado();
    if (!aperturaAutorizada) {
      encenderAlarma();
    }
  }

  if (conectado) {
    if (tipoDespertar == ARRANQUE) {
      enviarEvento("NODO_INICIADO", nullptr, nullptr, "Nodo encendido y conectado a WiFi", nullptr);
    }

    // En el arranque el PIR no es confiable: se reporta 0
    enviarLectura("MOVIMIENTO", tipoDespertar == MOVIMIENTO ? 1 : 0);
    atenderAlarma();
    enviarLectura("LUZ", valorLuz);
    atenderAlarma();

    if (tipoDespertar == MOVIMIENTO && aperturaAutorizada) {
      enviarEvento("APERTURA_AUTORIZADA", nullptr, nullptr,
                  "Caja abierta con tarjeta autorizada", "Tarjeta leída en N4 en el último minuto");
    } else if (tipoDespertar == MOVIMIENTO) {
      enviarEvento("APERTURA_NO_AUTORIZADA", "ENCENDER", "LED",
                  "Caja abierta sin tarjeta autorizada", "Sin tarjeta autorizada en el último minuto");
    }
  }

  // Esperar a que se cumplan los 5 s de alarma (si aún no)
  while (alarmaActiva) {
    atenderAlarma();
    delay(50);
  }

  if (conectado && tipoDespertar == MOVIMIENTO && !aperturaAutorizada) {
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
