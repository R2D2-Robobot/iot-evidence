/*
  Nodo N4 - Acceso con tarjeta NFC/RFID + deteccion de golpes (NodeMCU ESP8266)

  Que hace:
  - Tarjeta: la API decide si abre la caja. N4 manda el UID a POST /api/accesos
    y la API responde PERMITIDO (tarjeta ACTIVA del doctor del viaje) o DENEGADO.
    Cada lectura queda en registro_acceso. Ya no hay lista local de tarjetas:
    para autorizar otra tarjeta se registra en la base (scripts_registro/06_tarjeta_doctor.sql).
  - Si es PERMITIDO, el LED verde queda encendido los segundos que dice la API
    (segundosVigencia, 60 s por defecto): es el tiempo de isAuthorizedAccess.
  - Boton (simula la tapa): pregunta a la API GET /api/nodos/{mac}/acceso y manda
    APERTURA_AUTORIZADA o APERTURA_NO_AUTORIZADA. Es la misma regla que usa N5.
  - Acelerometro HW-013 por el multiplexor: manda ACELERACION cada 10 s y
    GOLPE_DETECTADO cuando hay un cambio brusco.

  El LED es solo un indicador local (N4 no tiene actuadores en la base).
  No usa deep sleep: el lector tiene que estar atento todo el tiempo y D0 es el RST del RC522.

  Requiere en la base:
    scripts_registro/04_N4.sql              (el nodo, MAC 48:3F:DA:0D:F1:37)
    scripts_registro/04b_N4_acelerometro.sql (el sensor ACELERACION)
    scripts_registro/06_tarjeta_doctor.sql  (la tarjeta autorizada)
    API/database/create_stored_procedures.sql (sp_access_register y sp_access_status_by_trip)

  Uso:
    pio run -e N4 -t upload
    pio device monitor -e N4
*/

#include <ESP8266WiFi.h>
#include <ESP8266HTTPClient.h>
#include <ArduinoJson.h>
#include <SPI.h>
#include <MFRC522.h>

// ---------------- Configuracion de red ----------------
const char* WIFI_SSID     = "Tec-IoT";
const char* WIFI_PASSWORD = "spotless.magnetic.bridge";

const char* API_BASE_URL  = "http://10.14.255.113:5000";

#define WIFI_TIMEOUT_MS  20000UL
#define HTTP_TIMEOUT_MS  4000

// ---------------- Pines del nodo N4 ----------------
// RC522 por SPI: SCK = D5, MISO = D6, MOSI = D7 (son fijos del NodeMCU)
#define RFID_SDA_PIN  D8      // SDA del RC522
#define RFID_RST_PIN  D0      // RST del RC522
#define MUX_A_PIN     D4      // pata 10 (A) del SN74HC4852
#define MUX_B_PIN     D3      // pata 9 (B) del SN74HC4852
#define ACEL_PIN      A0      // pata 13 (X comun) del SN74HC4852
#define BOTON_PIN     D2      // la otra pata del boton va a GND
#define LED_PIN       D1      // Lnerate Copilot summaryED verde de acceso (con resistencia de 330)

// Canales del multiplexor (B A)
#define CANAL_X  0   // B=0 A=0 -> eje X
#define CANAL_Y  1   // B=0 A=1 -> eje Y
#define CANAL_Z  2   // B=1 A=0 -> eje Z

// ---------------- Ajustes ----------------
#define CUENTAS_POR_G         102.0    // HW-013 a 3.3 V: aprox. 0.33 V por g = 102 cuentas del A0
#define GOLPE_G               1.0      // cambio brusco (en g) que se toma como golpe
#define ESPERA_GOLPE_MS       5000UL   // para no mandar varios eventos por el mismo golpe
#define VENTANA_POR_DEFECTO_S 60       // si la API no manda segundosVigencia (AccesoAutorizadoSegundos)
#define ENVIO_LECTURA_MS      10000UL  // cada cuanto se manda la aceleracion a la API
#define MUESTREO_MS           20UL     // cada cuanto se lee el acelerometro

MFRC522 rfid(RFID_SDA_PIN, RFID_RST_PIN);
String macNodo;

// Estado del nodo
bool accesoAbierto = false;          // copia local de isAuthorizedAccess (para el LED)
unsigned long inicioAcceso = 0;
unsigned long ventanaAccesoMs = VENTANA_POR_DEFECTO_S * 1000UL;
bool botonAntes = HIGH;
unsigned long ultimoMuestreo = 0;
unsigned long ultimoEnvio = 0;
unsigned long ultimoGolpe = 0;
int xAntes = 0, yAntes = 0, zAntes = 0;
float maxCambioG = 0;


// ---------------- LED ----------------

void ledAcceso(bool encender) {
  digitalWrite(LED_PIN, encender ? HIGH : LOW);
}

void parpadear(int veces) {
  for (int i = 0; i < veces; i++) {
    ledAcceso(true);
    delay(150);
    ledAcceso(false);
    delay(150);
  }
  ledAcceso(accesoAbierto);   // regresa como estaba
}


// ---------------- API ----------------

// Hace la peticion y, si respuesta no es nullptr, guarda el JSON que contesto la API
// ({ exito, mensaje, datos }). Devuelve true si la API respondio 2xx.
bool pedirApi(const char* metodo, const String& ruta, JsonDocument* cuerpoJson, JsonDocument* respuesta) {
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
    Serial.printf("\n%s %s\n%s\n", metodo, ruta.c_str(), cuerpo.c_str());
    http.addHeader("Content-Type", "application/json");
    codigo = http.POST(cuerpo);
  } else {
    Serial.printf("\n%s %s\n", metodo, ruta.c_str());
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
  return pedirApi("POST", ruta, &doc, nullptr);
}

// tipoSensor: "ACELERACION" (debe coincidir con sensor.tipo_sensor en la base)
bool enviarLectura(const char* tipoSensor, float valor) {
  JsonDocument doc;
  doc["mac"] = macNodo;
  doc["tipoSensor"] = tipoSensor;
  doc["valor"] = valor;
  return enviarJson("/api/lecturas", doc);
}

// Eventos sin actuador: N4 no tiene actuadores registrados (su LED es local)
bool enviarEvento(const char* tipoEvento, const char* descripcion, const char* motivo) {
  JsonDocument doc;
  doc["mac"] = macNodo;
  doc["tipoEvento"] = tipoEvento;
  if (descripcion != nullptr) doc["descripcion"] = descripcion;
  if (motivo != nullptr) doc["motivo"] = motivo;
  return enviarJson("/api/eventos", doc);
}

// POST /api/accesos: la API guarda la lectura y decide. Devuelve true si es PERMITIDO.
// segundos: cuanto dura la autorizacion (segundosVigencia de la API).
bool registrarTarjeta(const String& uid, int& segundos) {
  JsonDocument doc;
  doc["mac"] = macNodo;
  doc["uid"] = uid;   // la API acepta "79 24 32 A5" o "792432A5"

  JsonDocument respuesta;
  if (!pedirApi("POST", "/api/accesos", &doc, &respuesta)) {
    return false;   // sin respuesta de la API no se autoriza (falla cerrado)
  }

  JsonObject datos = respuesta["datos"];
  segundos = datos["segundosVigencia"] | VENTANA_POR_DEFECTO_S;
  const char* motivo = datos["motivo"] | "";
  const char* usuario = datos["nombreUsuario"] | "";
  bool permitido = datos["isAuthorizedAccess"] | false;

  Serial.printf("Resultado: %s (%s) %s\n", permitido ? "PERMITIDO" : "DENEGADO", motivo, usuario);
  return permitido;
}

// GET /api/nodos/{mac}/acceso: isAuthorizedAccess de la caja (la misma que consulta N5).
// Si la API no responde, se usa la copia local.
bool consultarAccesoAutorizado() {
  JsonDocument respuesta;
  if (!pedirApi("GET", "/api/nodos/" + macNodo + "/acceso", nullptr, &respuesta)) {
    Serial.println("Sin respuesta de la API: se usa el estado local.");
    return accesoAbierto;
  }
  return respuesta["datos"]["isAuthorizedAccess"] | false;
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
    Serial.println("\nNo se pudo conectar a WiFi. Se sigue intentando en segundo plano.");
    return false;
  }

  Serial.printf("\nWiFi conectado. IP del nodo: %s\n", WiFi.localIP().toString().c_str());
  return true;
}


// ---------------- Acelerometro (por el multiplexor) ----------------

// Elige un canal del multiplexor y lee A0
int leerCanal(int canal) {
  digitalWrite(MUX_A_PIN, (canal & 1) ? HIGH : LOW);
  digitalWrite(MUX_B_PIN, (canal & 2) ? HIGH : LOW);
  delayMicroseconds(200);   // tiempo para que el multiplexor cambie de canal
  return analogRead(ACEL_PIN);
}

// Lee los 3 ejes y regresa cuanto cambio (en g) contra la lectura anterior.
// Un golpe es un cambio muy brusco entre dos lecturas seguidas.
float leerCambioG() {
  int x = leerCanal(CANAL_X);
  int y = leerCanal(CANAL_Y);
  int z = leerCanal(CANAL_Z);

  float dx = (x - xAntes) / CUENTAS_POR_G;
  float dy = (y - yAntes) / CUENTAS_POR_G;
  float dz = (z - zAntes) / CUENTAS_POR_G;

  xAntes = x;
  yAntes = y;
  zAntes = z;

  return sqrt(dx * dx + dy * dy + dz * dz);
}

void revisarAcelerometro() {
  unsigned long ahora = millis();
  if (ahora - ultimoMuestreo < MUESTREO_MS) return;

  // Si el nodo estuvo ocupado (por ejemplo mandando a la API), esta lectura
  // solo sirve de referencia para no confundir un movimiento lento con un golpe.
  bool huboPausa = (ahora - ultimoMuestreo > 200);
  ultimoMuestreo = ahora;

  float cambio = leerCambioG();
  if (huboPausa) return;

  if (cambio > maxCambioG) maxCambioG = cambio;

  if (cambio >= GOLPE_G && ahora - ultimoGolpe >= ESPERA_GOLPE_MS) {
    ultimoGolpe = ahora;
    Serial.printf("GOLPE detectado: %.2f g\n", cambio);
    char motivo[50];
    snprintf(motivo, sizeof(motivo), "Cambio brusco de %.2f g", cambio);
    enviarEvento("GOLPE_DETECTADO", "Se detecto un golpe en la caja", motivo);
  }

  if (ahora - ultimoEnvio >= ENVIO_LECTURA_MS) {
    ultimoEnvio = millis();
    // La API acepta ACELERACION de -16 a 16 g
    float valor = maxCambioG > 16 ? 16 : maxCambioG;
    Serial.printf("Aceleracion maxima en los ultimos 10 s: %.2f g\n", valor);
    enviarLectura("ACELERACION", valor);
    maxCambioG = 0;
  }
}


// ---------------- RFID ----------------w
// Convierte el UID de la tarjeta a texto, por ejemplo "79 24 32 A5"
String leerUid() {
  String uid = "";
  for (byte i = 0; i < rfid.uid.size; i++) {
    if (rfid.uid.uidByte[i] < 0x10) uid += "0";
    uid += String(rfid.uid.uidByte[i], HEX);
    if (i < rfid.uid.size - 1) uid += " ";
  }
  uid.toUpperCase();
  return uid;
}

void revisarTarjeta() {
  if (!rfid.PICC_IsNewCardPresent()) return;
  if (!rfid.PICC_ReadCardSerial()) return;

  String uid = leerUid();
  Serial.printf("\nTarjeta leida: %s\n", uid.c_str());

  // Se libera la tarjeta antes de llamar a la API (la peticion tarda)
  rfid.PICC_HaltA();
  rfid.PCD_StopCrypto1();

  int segundos = VENTANA_POR_DEFECTO_S;
  if (registrarTarjeta(uid, segundos)) {
    Serial.printf("Acceso AUTORIZADO. Tienes %d s para abrir la caja.\n", segundos);
    accesoAbierto = true;
    inicioAcceso = millis();
    ventanaAccesoMs = (unsigned long)segundos * 1000UL;
    ledAcceso(true);
  } else {
    Serial.println("Acceso DENEGADO (o la API no respondio).");
    parpadear(3);
  }
}

// Apaga el LED cuando se acaba el tiempo de acceso (el mismo que usa la API)
void revisarVentanaAcceso() {
  if (accesoAbierto && millis() - inicioAcceso >= ventanaAccesoMs) {
    accesoAbierto = false;
    ledAcceso(false);
    Serial.println("Se acabo el tiempo de acceso.");
  }
}


// ---------------- Boton (simula la apertura de la tapa) ----------------

void revisarBoton() {
  bool ahora = digitalRead(BOTON_PIN);

  if (botonAntes == HIGH && ahora == LOW) {   // se acaba de presionar
    delay(50);                                // antirrebote
    if (digitalRead(BOTON_PIN) == LOW) {
      if (consultarAccesoAutorizado()) {
        Serial.println("Caja abierta con una tarjeta valida.");
        enviarEvento("APERTURA_AUTORIZADA",
                     "Se abrio la caja despues de una tarjeta valida", nullptr);
      } else {
        Serial.println("ALERTA: caja abierta sin tarjeta valida.");
        parpadear(5);
        enviarEvento("APERTURA_NO_AUTORIZADA",
                     "Se abrio la caja sin tarjeta valida", "Sin tarjeta autorizada en el ultimo minuto");
      }
    }
  }

  botonAntes = ahora;
}


// ---------------- Programa principal ----------------

void setup() {
  pinMode(LED_PIN, OUTPUT);
  pinMode(MUX_A_PIN, OUTPUT);
  pinMode(MUX_B_PIN, OUTPUT);
  pinMode(BOTON_PIN, INPUT_PULLUP);
  ledAcceso(false);

  Serial.begin(115200);
  Serial.println();
  Serial.println("Nodo N4: acceso con RFID + deteccion de golpes");

  // RC522
  SPI.begin();
  rfid.PCD_Init();
  delay(50);   // tiempo para que el RC522 quede listo
  rfid.PCD_DumpVersionToSerial();   // si sale 0x00 o 0xFF, el RC522 esta mal conectado

  // Primera lectura del acelerometro (referencia)
  leerCambioG();

  // WiFi
  WiFi.mode(WIFI_STA);
  WiFi.setAutoReconnect(true);
  macNodo = WiFi.macAddress();
  Serial.printf("MAC del nodo: %s\n", macNodo.c_str());

  if (conectarWifi()) {
    enviarEvento("NODO_INICIADO", "Nodo N4 encendido y conectado a WiFi", nullptr);
  }

  ultimoMuestreo = millis();
  ultimoEnvio = millis();
  Serial.println("Listo. Acerca una tarjeta o presiona el boton.");
}

void loop() {
  revisarTarjeta();
  revisarBoton();
  revisarVentanaAcceso();
  revisarAcelerometro();
}
