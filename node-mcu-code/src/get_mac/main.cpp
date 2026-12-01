/*
  Lector de MAC del NodeMCU (ESP8266)
  - Imprime la MAC de la placa por el monitor serie cada 3 segundos, para que
    se vea aunque el monitor se abra tarde.
  - La MAC sale igual que la usa el firmware de los nodos (WiFi.macAddress()):
    mayusculas con ':' , lista para @mac en scripts_registro/0X_NX.sql.
  - El LED integrado parpadea en cada impresion.
  - No se conecta a ninguna red ni necesita sensores conectados.

  Uso:
    pio run -e GetMac -t upload
    pio device monitor -e GetMac
*/

#include <Arduino.h>
#include <ESP8266WiFi.h>

const int PIN_LED = LED_BUILTIN;   // D4 (GPIO2), activo en BAJO
const unsigned long INTERVALO_MS = 3000;

void setup() {
  Serial.begin(115200);
  pinMode(PIN_LED, OUTPUT);
  digitalWrite(PIN_LED, HIGH);

  // Modo estacion (el mismo que usan los nodos): la MAC de estacion es la que
  // llega a la API. El modo AP tiene otra MAC distinta.
  WiFi.mode(WIFI_STA);
  WiFi.disconnect();
}

void loop() {
  String mac = WiFi.macAddress();

  Serial.println();
  Serial.println("==============================================");
  Serial.printf("MAC del nodo: %s\n", mac.c_str());
  Serial.printf("Para el script: SET @mac = UPPER(TRIM('%s'));\n", mac.c_str());
  Serial.printf("Chip ID: %08X\n", ESP.getChipId());
  Serial.println("==============================================");

  digitalWrite(PIN_LED, LOW);
  delay(100);
  digitalWrite(PIN_LED, HIGH);

  delay(INTERVALO_MS);
}
