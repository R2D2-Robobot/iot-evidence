# Pendientes de hardware

Cambios en los circuitos que no se resuelven con código. Al terminar uno, márcalo con `[x]`.

## Nodo N1 (ventilador)

Esquemático corregido: [esquematico_n1.svg](esquematico_n1.svg).

- [ ] **Alimentar VIN directo del riel de 5 V, sin pasar por el ACS712.**
  En el diagrama anterior VIN salía del "punto de unión" después de IP−, así que el ACS712 medía
  NodeMCU + ventilador: el cero calibrado al arrancar incluía unos 80 mA de la placa y los picos del WiFi
  (hasta unos 300 mA) aparecían como corriente del ventilador.
  - Cable de VIN al riel rojo de 5 V del MB102.
  - IP− conectado solo al COM del relé (camino: 5 V → IP+ → IP− → COM → NO → ventilador → GND).

- [ ] **Pull-down en el control del ventilador (D6 / GPIO12).**
  En deep sleep el pin queda flotando y el ventilador puede encenderse solo.
  - MOSFET de canal N: resistencia de 10 kΩ entre la compuerta y GND.
  - Latch: verificar que arranque en "apagado" y que su entrada de control también tenga pull-down.
  - Relevador: si el módulo se activa con LOW, poner `RELE_ACTIVO_HIGH = false` en `src/n1/main.cpp`.
  - Prueba: con el nodo dormido, la compuerta debe medir 0 V con el multímetro.
  - Importa también para la corriente: el cero del ACS712 se mide al arrancar con el ventilador apagado.

- [ ] **Alimentar el ACS712 con 5 V.** Con 3.3 V no funciona bien (necesita 4.5–5.5 V).
  Con un ventilador de 5 V (0.1–0.3 A) la salida queda en 2.52–2.56 V, dentro del rango de A0 (unos 3.2 V); no hace falta divisor.

- [ ] **Confirmar el modelo del ACS712** en la etiqueta del chip.
  - 05B: nada que cambiar (`ACS_SENSIBILIDAD 0.185`, la API acepta ±5000 mA).
  - 20A: `ACS_SENSIBILIDAD 0.100` y ampliar `CORRIENTE` a ±20000 mA en `API/src/WebApiNCapas.Business/Reglas/ReglasSensores.cs`.
  - 30A: `ACS_SENSIBILIDAD 0.066` y ampliar `CORRIENTE` a ±30000 mA.

- [ ] **Mover el LED azul de D4 (GPIO2) a D2 (GPIO4).**
  GPIO2 debe estar en HIGH al arrancar, y el nodo arranca cada 60 s al salir del deep sleep: el LED a GND
  lo deja en el límite y la placa podría no despertar. Además D4 es el LED integrado de la placa, que queda
  encendido todo el ciclo.
  - Al mover el cable, cambiar en `src/n1/main.cpp`: `#define LED_AZUL_PIN D4` → `D2`, y volver a cargar el
    firmware (`pio run -e N1 -t upload`). Cable y código deben cambiar juntos.
  - Alternativa: desconectar el azul (el firmware nunca lo enciende) y quitarlo del código.
