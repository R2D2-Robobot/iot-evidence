#include <Arduino.h>

void setup() {
  delay(5000);          // tiempo para soltar el botón del puente
  ESP.deepSleep(0);     // duerme indefinidamente
}
void loop() {}