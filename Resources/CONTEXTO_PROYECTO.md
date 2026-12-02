# Contexto del proyecto: Cadena de Frío IoT

Resumen de todo lo hecho hasta el 1 de diciembre de 2026, para retomar el trabajo desde otra computadora.
Rama de trabajo: **`changes-before-tuesday-test`** (último commit subido: `c1b4f83`).

---

## 1. Qué es el proyecto

Caja de transporte de **vacunas antirrábicas (2–8 °C)** monitoreada con **5 nodos NodeMCU ESP8266**.
Cada nodo manda sus datos por HTTP a una **API ASP.NET Core (.NET 10) en N capas**, que guarda en **MySQL 8**
(base `iot_cadena_frio`) por medio de **procedimientos almacenados**.

```
NodeMCU (N1..N5) --HTTP/JSON--> API .NET (Api / Business / Data / Entities) --stored procedures--> MySQL iot_cadena_frio
```

- Red WiFi: `Tec-IoT`. Los firmwares apuntan a `http://10.14.255.113:5000` (`API_BASE_URL`).
  **Si la API corre en otra computadora, cambiar esa IP en cada firmware.**
- La red parece filtrar por MAC: una placa nueva puede no conectar hasta registrar su MAC con el departamento.

---

## 2. Nodos

| Nodo | MAC | Hardware | Firmware (`node-mcu-code/src/`) | Qué manda |
|---|---|---|---|---|
| **N1** ventilador | `48:3F:DA:0C:E0:B2` | DHT11 (D5), ACS712-05B (A0), relé SRD-05VDC del ventilador (D6), LED RGB (D7 rojo, D8 verde, D4 azul) | `n1/` (del compañero + calibración del ACS712) | TEMPERATURA, HUMEDAD, CORRIENTE; eventos NODO_INICIADO, TEMPERATURA_ALTA (ENCENDER VENTILADOR), TEMPERATURA_BAJA (ENCENDER LED), TEMPERATURA_NORMALIZADA (APAGAR VENTILADOR), HUMEDAD_ALTA. Deep sleep 60 s |
| **N2** punto B | `24:D7:EB:CC:CA:7E` | DHT11 (D5), LED RGB (D7/D8/D6) | `n2/` (**plantilla**) | TEMPERATURA (promedio de 3), HUMEDAD, NODO_INICIADO. `leerAceleracionG()` devuelve NAN (pendiente). Deep sleep 60 s |
| **N3** peso | `C4:5B:BE:72:F9:27` | HX711 + celda (D0 DT, D1 SCK), LED RGB (D7/D2/D5), buzzer (D6) | `n3/` | PESO cada 60 s; eventos PESO_NORMAL, PESO_BAJO, ALARMA_PESO, ALARMA_APAGADA (LED y BUZZER). Sin deep sleep |
| **N4** tapa / acceso | `48:3F:DA:0D:F1:37` | RC522 (SPI D5/D6/D7, SDA D8, RST D0), HW-013 por multiplexor SN74HC4852 (D4 A, D3 B, A0), botón (D2) simula la tapa, LED verde (D1) | `n4/` | Tarjeta → `POST /api/accesos`; botón → consulta `isAuthorizedAccess` y manda APERTURA_AUTORIZADA / APERTURA_NO_AUTORIZADA; ACELERACION cada 10 s; GOLPE_DETECTADO. Sin deep sleep |
| **N5** PIR / luz | `C4:5B:BE:72:FE:0A` (**placa prestada**, registrada en la red del departamento) | PIR (D5 y a RST), LDR (A0), LED RGB (D8 rojo, D6 verde, D7 azul) | `n5/` | MOVIMIENTO, LUZ; al despertar por PIR consulta `isAuthorizedAccess`: true → APERTURA_AUTORIZADA; false → LED rojo 5 s + APERTURA_NO_AUTORIZADA (ENCENDER LED) + ALARMA_APAGADA. Deep sleep 60 s |

MACs anteriores (ya no se usan): N5 tuvo `24:D7:EB:CC:CA:7E` (ahora es N2) y `50:02:91:F8:1F:BF`.

### Entornos de PlatformIO (`node-mcu-code/platformio.ini`)
`N1`, `N2`, `N3`, `N4`, `N5`, `GetMac` (imprime la MAC de la placa), `RFID` (prueba del RC522: imprime UID y hash),
`RFID_WRITE` (escribe texto en una tarjeta), `nodemcu` y `test-deep-sleep` (`src/main.cpp`).

```bash
cd node-mcu-code
pio run -e N5 -t upload        # compilar y cargar
pio device monitor -e N5       # monitor serial (115200)
pio run -e GetMac -t upload    # leer la MAC de una placa nueva
```

---

## 3. Base de datos

### Orden para montar una base desde cero
1. Estructura de tablas (`Resources/estructurasql3/` en la computadora anterior, ver sección 9; en el repo está `Resources/sql-structure-iot-v2`).
2. `API/database/create_stored_procedures.sql` (16 procedimientos; se puede correr varias veces).
3. `API/database/alter_lectura_estado_peso.sql` y `API/database/alter_lectura_estado_esperando_carga.sql`
   (amplían el CHECK de `lectura.estado_lectura`; el segundo ya incluye todo, se pueden correr varias veces).
4. `scripts_registro/00_base.sql` (caja, 3 usuarios, vehículo, viaje EN_CURSO, vacuna y lote). **Una sola vez.**
5. `scripts_registro/01_N1.sql` … `05_N5.sql` (cada nodo con sus sensores, actuadores, variables y `mide`).
6. `scripts_registro/04b_N4_acelerometro.sql` (HW-013 de N4).
7. `scripts_registro/06_tarjeta_doctor.sql` (tarjeta `792432A5` del doctor del viaje).

Todos los scripts de registro tienen **frenos**: si algo ya existe se detienen con `ERROR 1242` sin insertar
(es lo esperado al correrlos dos veces).

### Reglas importantes
- La API identifica al nodo **por su MAC**. El nodo debe estar `ACTIVO` y su caja debe tener un viaje `EN_CURSO`
  (`nodo.id_caja = viaje.id_caja`); si no, responde 404 / 409.
- `lectura` tiene FK compuesta a `mide (id_sensor, id_variable)`: cada sensor mide exactamente 1 variable.
- `lectura.estado_lectura` acepta: `NORMAL`, `ALERTA`, `ADVERTENCIA`, `CRITICO`, `ESPERANDO_CARGA`, `ERROR`.
- Workbench en **modo seguro** no deja `UPDATE` sin llave: actualizar por `id_nodo` (por ejemplo
  `SELECT id_nodo INTO @id ...; UPDATE nodo SET ... WHERE id_nodo = @id;`).
- Cambiar la placa de un nodo = solo cambiar `nodo.direccion_mac` (el firmware lee la MAC solo).

### Procedimientos almacenados (`create_stored_procedures.sql`)
1–6 nodo/sensores/actuadores, 7 viaje activo, 8–10 lecturas, 11–13 eventos,
14 `sp_temperature_status_by_trip`, 15 `sp_access_register`, 16 `sp_access_status_by_trip`.

---

## 4. API

Correr (desde `API/`, PowerShell o terminal):
```bash
dotnet run --project src/WebApiNCapas.Api --urls http://0.0.0.0:5000
```
La cadena de conexión va en `appsettings.json` / `appsettings.Development.json` o en la variable
`ConnectionStrings__DefaultConnection`. Plantilla: `src/WebApiNCapas.Api/appsettings.example.json`.
Tests: `dotnet test` (109 pasan). Ejemplos de todas las peticiones: `src/WebApiNCapas.Api/WebApiNCapas.Api.http`.

Respuesta siempre `{ exito, mensaje, datos }` en camelCase. Errores: 400 validación, 404 no encontrado,
409 conflicto (nodo inactivo / sin viaje), 503 base no disponible.

### Endpoints
| Método | Ruta | Uso |
|---|---|---|
| POST | `/api/lecturas` | `{ mac, tipoSensor, valor, estado? }` — `estado` solo para PESO |
| POST | `/api/eventos` | `{ mac, tipoEvento, accion?, actuadores?, descripcion?, motivo? }` — un evento por actuador |
| GET | `/api/nodos/{mac}` | Estado del nodo (sensores, actuadores, viaje) |
| GET | `/api/nodos/{mac}/temperatura` | Problema de temperatura de la caja: ALTA / BAJA / NORMAL / SIN_DATOS (última lectura de cada sensor, rango de la vacuna) |
| POST | `/api/accesos` | `{ mac, uid }` — N4 registra una tarjeta; responde PERMITIDO/DENEGADO e `isAuthorizedAccess` |
| GET | `/api/nodos/{mac}/acceso` | `isAuthorizedAccess`: true durante 60 s después de una tarjeta PERMITIDO del viaje |
| GET | `/api/lecturas/{id}`, `/api/eventos/{id}` | Consulta por id |
| GET | `/api/viajes/{id}/lecturas`, `/api/viajes/{id}/eventos` | Listados (`?limite=`) |

### Sensores aceptados (`Business/Reglas/ReglasSensores.cs`)
| tipoSensor | Rango | Estado |
|---|---|---|
| MOVIMIENTO | 0 o 1 | 1 = ALERTA |
| LUZ | 0–1024 | ≥ 600 = ALERTA |
| TEMPERATURA | −40 a 80 °C | fuera de 2–8 = ALERTA |
| HUMEDAD | 0–100 % | NORMAL |
| CORRIENTE | ±5000 mA | NORMAL |
| ACELERACION | ±16 g | NORMAL |
| VOLTAJE | 0–26 V | NORMAL (reservado) |
| PESO | ≥ 0 g | ≥ 75 NORMAL, 10–75 ADVERTENCIA, < 10 CRITICO; o el `estado` que mande N3 (NORMAL, ADVERTENCIA, CRITICO, ESPERANDO_CARGA; "ESPERANDO CARGA" con espacio también) |

Límites configurables en `appsettings.json` → `ReglasNegocio`: `UmbralLuzAlerta`, `RangoLuzMaximo`,
`TemperaturaMinima`, `TemperaturaMaxima`, `TemperaturaVigenciaMinutos`, `PesoNormalMinimo`,
`PesoAdvertenciaMinimo`, `AccesoAutorizadoSegundos` (60), `LimiteListadoPorDefecto`, `LimiteListadoMaximo`.

### Catálogos (`Business/Constants/Catalogos.cs`)
- Actuadores: `LED`, `BUZZER`, `VENTILADOR`. Acciones: `ENCENDER`, `APAGAR`.
- Eventos: `NODO_INICIADO`, `MOVIMIENTO_DETECTADO`, `CAJA_ABIERTA`, `ALARMA_APAGADA`, `TEMPERATURA_ALTA`,
  `TEMPERATURA_BAJA`, `TEMPERATURA_NORMALIZADA`, `HUMEDAD_ALTA`, `PESO_NORMAL`, `PESO_BAJO`, `ALARMA_PESO`,
  `APERTURA_AUTORIZADA`, `APERTURA_NO_AUTORIZADA`, `GOLPE_DETECTADO`.

---

## 5. Flujo de acceso con tarjeta (N4 + N5)

1. El doctor pasa la tarjeta en N4 → `POST /api/accesos { mac, uid: "79 24 32 A5" }`.
2. `sp_access_register` guarda el intento en `registro_acceso` y decide: **PERMITIDO** si la tarjeta existe,
   está `ACTIVA` y su usuario es el **doctor del viaje** (`viaje.id_doctor`); si no, DENEGADO con motivo.
   El UID se normaliza (mayúsculas, sin espacios); `tarjeta_rfid.uid_hash` puede tener el UID o su SHA-256.
3. Durante **60 s** `GET /api/nodos/{mac}/acceso` devuelve `isAuthorizedAccess: true` (sale de `registro_acceso`
   con la hora de MySQL: sobrevive reinicios de la API y es el mismo para todos los nodos de la caja).
4. N5 (o el botón de N4) detecta la apertura y consulta el flag:
   - true → `APERTURA_AUTORIZADA`.
   - false → LED rojo 5 s, `APERTURA_NO_AUTORIZADA` (ENCENDER LED) y luego `ALARMA_APAGADA` (APAGAR LED).
   - Sin WiFi o sin respuesta de la API → se trata como no autorizada.

Tarjeta registrada: `792432A5` (Diana Prueba, DOCTOR). La tarjeta `B0 AC 7E 7A` de la prueba del RC522 **no** está registrada.

---

## 6. Historial de commits en esta rama

| Commit | Qué hizo |
|---|---|
| `f4f1dda` | Todos los tipos de sensor en la API, repositorios y mappers simplificados, scripts de registro 00–05 |
| `ec764e4` | `GET /api/nodos/{mac}/temperatura` + `sp_temperature_status_by_trip`; firmware por nodo (n1–n5, get_mac); esquemático de N1; `PENDIENTES_HARDWARE.md` |
| `459494c` | Estados del peso NORMAL / ADVERTENCIA / CRITICO + `alter_lectura_estado_peso.sql` |
| `105de15` | Campo `estado` opcional en lecturas de PESO + `ESPERANDO_CARGA` + `alter_lectura_estado_esperando_carga.sql` |
| `51522a6` | Acceso con tarjeta: `sp_access_*`, `POST /api/accesos`, `GET /api/nodos/{mac}/acceso`, eventos de apertura, `06_tarjeta_doctor.sql` |
| `e7bb316` | MAC real de N4 en `04_N4.sql` |
| `60d9844` | Firmware de N4 conectado a la API, `GOLPE_DETECTADO`, `04b_N4_acelerometro.sql`, entornos RFID / RFID_WRITE |
| `c1b4f83` | MAC de la placa prestada para N5 en `05_N5.sql` |

---

## 7. Estado actual y pendientes

### Fuera de Git
- `Resources/estructurasql3/` (estructura de tablas v3) nunca se subió al repo: copiarla a mano.
- El firmware de N5 con `isAuthorizedAccess` y el diagnóstico de WiFi (`diagnosticarWifi()`, imprime el motivo
  y si la red `Tec-IoT` se ve) ya está en el repo junto con este documento.

### Firmware
- **N5 no conectaba al WiFi**: sospecha principal, filtro por MAC de la red → se cambió a la placa prestada
  (`C4:5B:BE:72:FE:0A`). Correr `05_N5.sql` en la base (en la base del servidor no existía N5).
- **N5 / PIR → RST**: el reinicio debe ser un **pulso** (capacitor en serie hacia el transistor), no un nivel;
  si RST queda en LOW mientras el PIR está en HIGH, el nodo arranca tarde y lo toma como ARRANQUE.
  HC-SR501: jumper en **H** y perilla Tx al mínimo (~3 s).
- **N4 "NFC no funciona"**: el firmware ahora depende de la API; si la petición falla, niega la tarjeta y parpadea 3 veces.
  Revisar en el monitor: WiFi, IP de la API, API actualizada (404 vacío = versión vieja), N4 registrado,
  procedimientos cargados, tarjeta registrada. Mejoras propuestas sin hacer: timeout HTTP más corto,
  pausa de envíos tras un fallo, parpadeo distinto para "API no disponible".
- **N3**: el repo tiene una versión anterior. El compañero tiene una versión más nueva (buzzer 5 s,
  `ESPERANDO CARGA`, `avisarBuzzerApagado`) que no está en el repo. Para guardar `ESPERANDO_CARGA` debe mandar
  `doc["estado"] = estado;` en `enviarLectura` y llamar `enviarLectura(peso, estado)`. Con esa versión,
  ADVERTENCIA es azul igual que ESPERANDO CARGA, y se perdió el reintento del HX711.
- **N2**: completar `leerAceleracionG()` cuando se sepa el modelo del HW-013 (o quitar el sensor si el HW-013 quedó en N4).
- **N1 tarea pendiente**: que N1 use `GET /api/nodos/{mac}/temperatura` para decidir el ventilador
  (histéresis en firmware, umbrales de la vacuna, vigencia 3 min). Falla del DHT deja el ventilador encendido
  (propuesto: límite de 10 fallas / 10 min). Mandar APAGAR LED.

### Hardware (`node-mcu-code/PENDIENTES_HARDWARE.md` y `esquematico_n1.svg`)
- N1: VIN directo del riel de 5 V (no a través del ACS712), pull-down en D6, ACS712 a 5 V, confirmar modelo del
  ACS712, mover LED azul de D4 a D2. Si el relé se activa con LOW: `RELE_ACTIVO_HIGH = false`.
- `03_N3.sql`: falta la capacidad de la celda de carga.

### Ideas discutidas sin implementar
- Logs de los nodos → API → dashboard: macro `LOG()` con buffer, un POST por ciclo, tabla `log_nodo`,
  `POST /api/logs`, limpieza a 7 días; o UDP para ver logs en vivo. Falta saber qué dashboard usan.
- `ESPERANDO_CARGA` deducido por la API (sin campo `estado`) — se descartó a favor de que N3 mande el estado.

---

## 8. Consultas útiles

```sql
-- Todo lo que mandan los nodos (lecturas, eventos y accesos), lo más reciente primero
SELECT * FROM (
    SELECT l.fecha_hora AS fecha, 'LECTURA' AS origen, n.nombre_nodo AS nodo, s.tipo_sensor AS tipo,
           CAST(l.valor AS CHAR) AS valor, l.estado_lectura AS estado,
           CONCAT(va.nombre_variable, ' (', va.unidad_medida, ')') AS detalle, l.id_lectura AS id
    FROM lectura l JOIN sensor s ON s.id_sensor = l.id_sensor JOIN nodo n ON n.id_nodo = s.id_nodo
    JOIN variable va ON va.id_variable = l.id_variable
    UNION ALL
    SELECT e.fecha_hora_evento, 'EVENTO', n.nombre_nodo, e.tipo_evento, a.tipo_actuador, e.accion,
           CONCAT_WS(' | ', e.desc_evento, e.motivo), e.id_evento
    FROM evento e JOIN nodo n ON n.id_nodo = e.id_nodo LEFT JOIN actuador a ON a.id_actuador = e.id_actuador
    UNION ALL
    SELECT r.fecha_hora, 'ACCESO', 'N4', 'TARJETA', r.uid_detectado_hash, r.resultado,
           CONCAT_WS(' | ', r.motivo, CONCAT(u.nombre, ' ', u.apellido_pat)), r.id_acceso
    FROM registro_acceso r LEFT JOIN tarjeta_rfid t ON t.id_tarjeta = r.id_tarjeta
    LEFT JOIN usuario u ON u.id_usuario = t.id_usuario
) todo
ORDER BY fecha DESC, id DESC
LIMIT 50;

-- Nodos registrados y sus sensores
SELECT n.id_nodo, n.nombre_nodo, n.direccion_mac, n.estado_nodo, GROUP_CONCAT(s.tipo_sensor) AS sensores
FROM nodo n LEFT JOIN sensor s ON s.id_nodo = n.id_nodo GROUP BY n.id_nodo ORDER BY n.id_nodo;

-- Estados que acepta lectura.estado_lectura
SELECT CHECK_CLAUSE FROM information_schema.CHECK_CONSTRAINTS
WHERE CONSTRAINT_SCHEMA = 'iot_cadena_frio' AND CONSTRAINT_NAME = 'chk_lectura_estado';
```

---

## 9. Para seguir en la otra computadora

1. `git fetch` y `git switch changes-before-tuesday-test`.
2. Traer de la computadora anterior lo que no está en Git: `Resources/estructurasql3/`.
3. Instalar .NET 10 SDK, MySQL 8 y PlatformIO (VS Code + extensión PlatformIO).
4. Crear `appsettings.json` desde `appsettings.example.json` con la cadena de conexión.
5. Revisar la IP de la computadora que corre la API (`ipconfig`) contra `API_BASE_URL` de los firmwares.
6. Correr `dotnet test` en `API/` para confirmar que todo compila (109 tests).
