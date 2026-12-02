/*
  Escritura de tarjetas RFID con el RC522 (NodeMCU ESP8266)

  Graba un texto de hasta 32 caracteres en la tarjeta y lo vuelve a leer para
  confirmar que quedo bien. Usa la misma placa y los mismos pines que src/rfid/.

  Pasos:
    1. pio run -e RFID_WRITE -t upload
    2. pio device monitor -e RFID_WRITE
    3. Escribe el texto en el monitor y presiona Enter.
    4. Acerca la tarjeta y dejala quieta hasta que diga "Escritura verificada".

  Donde se guarda:
    - MIFARE Classic 1K/4K (las tarjetas blancas y llaveros azules tipicos):
      bloques 4 y 5 (sector 1), con la llave de fabrica FF FF FF FF FF FF.
      No se toca el bloque 0 (UID de fabrica) ni el bloque 7 (llaves del sector).
    - MIFARE Ultralight / NTAG21x (stickers NFC): paginas 4 a 11.
    El resto del espacio se rellena con ceros.

  El UID no cambia al escribir: la base sigue identificando la tarjeta por su
  uid_hash (ver src/rfid/).

  Conexiones (RC522 -> NodeMCU), el RC522 se alimenta SOLO con 3.3 V:
    SDA (SS) -> D8    SCK  -> D5    MOSI -> D7    MISO -> D6
    RST      -> D0    IRQ  -> sin conectar
    LED      -> D1    se enciende 1 s cuando la escritura queda verificada
*/

#include <SPI.h>
#include <MFRC522.h>

#define SS_PIN  D8
#define RST_PIN D0
#define LED_PIN D1

#define MAX_TEXTO 32   // 2 bloques de 16 bytes

// Classic: bloques 4 y 5. Ultralight/NTAG: paginas 4 a 11 (4 bytes cada una).
const byte BLOQUES_CLASSIC[] = {4, 5};
const byte BLOQUE_TRAILER_CLASSIC = 7;
const byte PAGINA_INICIAL_ULTRALIGHT = 4;

MFRC522 rfid(SS_PIN, RST_PIN);
MFRC522::MIFARE_Key llave;

String textoPendiente;
String entrada;


void imprimirEstado(const char* paso, MFRC522::StatusCode estado) {
  Serial.print(paso);
  Serial.print(": ");
  Serial.println(MFRC522::GetStatusCodeName(estado));
}

bool esClassic(MFRC522::PICC_Type tipo) {
  return tipo == MFRC522::PICC_TYPE_MIFARE_MINI ||
         tipo == MFRC522::PICC_TYPE_MIFARE_1K ||
         tipo == MFRC522::PICC_TYPE_MIFARE_4K;
}

// Copia el texto a 32 bytes, rellenando con ceros
void textoABytes(const String& texto, byte* datos) {
  memset(datos, 0, MAX_TEXTO);
  memcpy(datos, texto.c_str(), min((size_t)texto.length(), (size_t)MAX_TEXTO));
}

String bytesATexto(const byte* datos) {
  String texto;
  for (byte i = 0; i < MAX_TEXTO && datos[i] != 0; i++) texto += (char)datos[i];
  return texto;
}

bool escribirClassic(const byte* datos) {
  MFRC522::StatusCode estado = rfid.PCD_Authenticate(
      MFRC522::PICC_CMD_MF_AUTH_KEY_A, BLOQUE_TRAILER_CLASSIC, &llave, &rfid.uid);
  if (estado != MFRC522::STATUS_OK) {
    imprimirEstado("Autenticacion", estado);
    Serial.println("La tarjeta no usa la llave de fabrica en el sector 1.");
    return false;
  }
  for (byte i = 0; i < 2; i++) {
    estado = rfid.MIFARE_Write(BLOQUES_CLASSIC[i], (byte*)datos + i * 16, 16);
    if (estado != MFRC522::STATUS_OK) {
      imprimirEstado("Escritura", estado);
      return false;
    }
  }
  return true;
}

bool escribirUltralight(const byte* datos) {
  for (byte i = 0; i < MAX_TEXTO / 4; i++) {
    MFRC522::StatusCode estado =
        rfid.MIFARE_Ultralight_Write(PAGINA_INICIAL_ULTRALIGHT + i, (byte*)datos + i * 4, 4);
    if (estado != MFRC522::STATUS_OK) {
      imprimirEstado("Escritura", estado);
      return false;
    }
  }
  return true;
}

// Lee los 32 bytes. En Classic ya debe estar autenticado el sector 1.
bool leerDatos(bool classic, byte* datos) {
  byte buffer[18];   // MIFARE_Read devuelve 16 bytes + 2 de CRC
  for (byte i = 0; i < 2; i++) {
    byte tam = sizeof(buffer);
    byte bloque = classic ? BLOQUES_CLASSIC[i] : PAGINA_INICIAL_ULTRALIGHT + i * 4;
    MFRC522::StatusCode estado = rfid.MIFARE_Read(bloque, buffer, &tam);
    if (estado != MFRC522::STATUS_OK) {
      imprimirEstado("Lectura", estado);
      return false;
    }
    memcpy(datos + i * 16, buffer, 16);
  }
  return true;
}

void escribirTarjeta() {
  MFRC522::PICC_Type tipo = rfid.PICC_GetType(rfid.uid.sak);
  Serial.print("\nTarjeta: ");
  Serial.println(MFRC522::PICC_GetTypeName(tipo));

  bool classic = esClassic(tipo);
  if (!classic && tipo != MFRC522::PICC_TYPE_MIFARE_UL) {
    Serial.println("Tipo no soportado: usa una MIFARE Classic o Ultralight/NTAG.");
    return;
  }

  byte datos[MAX_TEXTO];
  textoABytes(textoPendiente, datos);

  bool ok = classic ? escribirClassic(datos) : escribirUltralight(datos);
  if (!ok) {
    Serial.println("No se pudo escribir. Acerca la tarjeta otra vez.");
    return;
  }

  byte leidos[MAX_TEXTO];
  if (!leerDatos(classic, leidos) || memcmp(datos, leidos, MAX_TEXTO) != 0) {
    Serial.println("La lectura de verificacion no coincide. Acerca la tarjeta otra vez.");
    return;
  }

  Serial.printf("Escritura verificada: \"%s\"\n", bytesATexto(leidos).c_str());
  digitalWrite(LED_PIN, HIGH);
  delay(1000);
  digitalWrite(LED_PIN, LOW);

  textoPendiente = "";
  Serial.println("\nEscribe otro texto y presiona Enter para grabar otra tarjeta.");
}

// Junta lo que llega por el monitor serial hasta Enter
void leerSerial() {
  while (Serial.available()) {
    char c = Serial.read();
    if (c == '\r' || c == '\n') {
      if (entrada.length() == 0) continue;
      if (entrada.length() > MAX_TEXTO) {
        Serial.printf("\nTexto de %u caracteres: el maximo es %d. Intenta otra vez.\n",
                      entrada.length(), MAX_TEXTO);
      } else {
        textoPendiente = entrada;
        Serial.printf("\nTexto a grabar: \"%s\". Acerca la tarjeta...\n", textoPendiente.c_str());
      }
      entrada = "";
    } else {
      entrada += c;
    }
  }
}


void setup() {
  pinMode(LED_PIN, OUTPUT);
  digitalWrite(LED_PIN, LOW);

  Serial.begin(115200);
  Serial.println();

  SPI.begin();
  rfid.PCD_Init();
  delay(10);

  byte version = rfid.PCD_ReadRegister(MFRC522::VersionReg);
  Serial.printf("RC522 version: 0x%02X\n", version);
  if (version == 0x00 || version == 0xFF) {
    Serial.println("No se detecta el lector: revisar cables, 3.3 V y que MISO/MOSI no esten cruzados.");
  }

  for (byte i = 0; i < 6; i++) llave.keyByte[i] = 0xFF;   // llave de fabrica

  Serial.printf("Escribe el texto a grabar (maximo %d caracteres) y presiona Enter.\n", MAX_TEXTO);
}

void loop() {
  leerSerial();
  if (textoPendiente.length() == 0) return;

  if (!rfid.PICC_IsNewCardPresent() || !rfid.PICC_ReadCardSerial()) return;

  escribirTarjeta();

  rfid.PICC_HaltA();
  rfid.PCD_StopCrypto1();
}
