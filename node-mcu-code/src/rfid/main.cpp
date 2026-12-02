/*
  Prueba del lector RFID RC522 (NodeMCU ESP8266)

  Lee tarjetas y muestra en el monitor serial:
    - El UID, en el formato "B0 AC 7E 7A".
    - El SHA-256 del UID: el valor que va en tarjeta_rfid.uid_hash y en
      registro_acceso.uid_detectado_hash (64 caracteres hex en minusculas).
    - Si la tarjeta esta en la lista TARJETAS_AUTORIZADAS: PERMITIDO o DENEGADO.

  Todavia no manda nada a la API: no existe endpoint para registro_acceso.
  Sirve para probar el cableado y obtener el uid_hash de cada tarjeta y
  registrarla en la base.

  El hash se calcula sobre el UID en hexadecimal mayusculas, sin espacios
  (ej. "B0AC7E7A"). La API debe usar el mismo formato cuando valide tarjetas.

  Conexiones (RC522 -> NodeMCU), el RC522 se alimenta SOLO con 3.3 V:
    SDA (SS) -> D8 (GPIO15)
    SCK      -> D5 (GPIO14)   SPI por hardware
    MOSI     -> D7 (GPIO13)   SPI por hardware
    MISO     -> D6 (GPIO12)   SPI por hardware
    IRQ      -> sin conectar
    GND      -> GND
    RST      -> D0 (GPIO16)
    3.3V     -> 3V3

  Otros pines de la placa:
    LED      -> D1 (GPIO5)    se enciende 1 s cuando la tarjeta es PERMITIDO
    BOTON    -> D2 (GPIO4)    reservado, este programa no lo usa
    A0       -> acelerador    reservado, este programa no lo usa
    D3, D4   -> multiplexor   reservados, este programa no los usa

  Nota: D0 ya no queda libre para el cable D0 -> RST del deep sleep.

  Uso:
    pio run -e RFID -t upload
    pio device monitor -e RFID
*/

#include <SPI.h>
#include <MFRC522.h>
#include <bearssl/bearssl_hash.h>

#define SS_PIN  D8
#define RST_PIN D0
#define LED_PIN D1

#define ESPERA_ENTRE_LECTURAS_MS 3000UL
#define LED_PERMITIDO_MS         1000UL

// UIDs con acceso, en el mismo formato que se imprime ("B0 AC 7E 7A").
const char* TARJETAS_AUTORIZADAS[] = {
  "B0 AC 7E 7A",
};
const size_t NUM_TARJETAS = sizeof(TARJETAS_AUTORIZADAS) / sizeof(TARJETAS_AUTORIZADAS[0]);

MFRC522 rfid(SS_PIN, RST_PIN);


// "B0 AC 7E 7A" (con separador) o "B0AC7E7A" (sin separador)
String uidHex(const MFRC522::Uid& uid, bool conEspacios) {
  String texto;
  char byteHex[3];
  for (byte i = 0; i < uid.size; i++) {
    if (conEspacios && i > 0) texto += ' ';
    snprintf(byteHex, sizeof(byteHex), "%02X", uid.uidByte[i]);
    texto += byteHex;
  }
  return texto;
}

// SHA-256 del texto en 64 caracteres hex (minusculas)
String sha256Hex(const String& texto) {
  br_sha256_context ctx;
  uint8_t hash[32];
  br_sha256_init(&ctx);
  br_sha256_update(&ctx, texto.c_str(), texto.length());
  br_sha256_out(&ctx, hash);

  String resultado;
  char byteHex[3];
  for (uint8_t b : hash) {
    snprintf(byteHex, sizeof(byteHex), "%02x", b);
    resultado += byteHex;
  }
  return resultado;
}

bool estaAutorizada(const String& uid) {
  for (size_t i = 0; i < NUM_TARJETAS; i++) {
    if (uid.equals(TARJETAS_AUTORIZADAS[i])) return true;
  }
  return false;
}


void setup() {
  pinMode(LED_PIN, OUTPUT);
  digitalWrite(LED_PIN, LOW);

  Serial.begin(115200);
  Serial.println();

  SPI.begin();
  rfid.PCD_Init();
  delay(10);

  // Version del chip: 0x91 o 0x92 es un RC522 real; 0x00 o 0xFF = revisar cableado
  byte version = rfid.PCD_ReadRegister(MFRC522::VersionReg);
  Serial.printf("RC522 version: 0x%02X\n", version);
  if (version == 0x00 || version == 0xFF) {
    Serial.println("No se detecta el lector: revisar cables, 3.3 V y que MISO/MOSI no esten cruzados.");
  }

  Serial.println("Acerca una tarjeta al lector...");
}

void loop() {
  if (!rfid.PICC_IsNewCardPresent() || !rfid.PICC_ReadCardSerial()) {
    return;
  }

  String uid = uidHex(rfid.uid, true);
  String hash = sha256Hex(uidHex(rfid.uid, false));
  bool permitido = estaAutorizada(uid);

  Serial.println();
  Serial.printf("UID:       %s\n", uid.c_str());
  Serial.print("Tipo:      ");
  Serial.println(MFRC522::PICC_GetTypeName(rfid.PICC_GetType(rfid.uid.sak)));
  Serial.printf("uid_hash:  %s\n", hash.c_str());
  Serial.printf("Resultado: %s\n", permitido ? "PERMITIDO" : "DENEGADO");

  // Libera la tarjeta para que la siguiente lectura sea nueva
  rfid.PICC_HaltA();
  rfid.PCD_StopCrypto1();

  if (permitido) {
    digitalWrite(LED_PIN, HIGH);
    delay(LED_PERMITIDO_MS);
    digitalWrite(LED_PIN, LOW);
    delay(ESPERA_ENTRE_LECTURAS_MS - LED_PERMITIDO_MS);
  } else {
    delay(ESPERA_ENTRE_LECTURAS_MS);
  }
}
