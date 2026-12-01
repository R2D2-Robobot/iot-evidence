-- ===================================================================
-- 03_N3.sql  -  Cadena Frio IoT
-- Nodo N3: pared de la caja.
--   Sensores  : HX711 + celda de carga -> PESO, en gramos (firmware: src/n3, factor 110.7)
--   Actuadores: Alarma -> BUZZER, LED RGB -> LED
--
-- Requiere haber corrido 00_base.sql (viaje EN_CURSO).
-- Orden por llaves foraneas: nodo -> sensor y actuador -> variable -> mide
-- ===================================================================

USE iot_cadena_frio;

-- 1. MAC del nodo (mayusculas con ':' , como la imprime WiFi.macAddress())
SET @mac = UPPER(TRIM('C4:5B:BE:72:F9:27'));   -- MAC del NodeMCU N3 (etiqueta de la placa)

-- 2. Caja del viaje en curso.
--    Se reinicia antes porque SELECT ... INTO no cambia la variable si no hay filas.
--    Si sale NULL, el INSERT del nodo falla por id_caja NOT NULL (es lo esperado).
SET @caja = NULL;
SELECT id_caja INTO @caja FROM viaje WHERE estado_viaje = 'EN_CURSO' LIMIT 1;
SELECT @caja;

-- 3. La MAC no debe estar registrada.
SELECT COUNT(*) AS mac_registrada        -- debe dar 0
FROM nodo
WHERE direccion_mac = @mac;

-- Frenos: si la MAC ya existe o no tiene formato AA:BB:CC:DD:EE:FF, la
-- subconsulta devuelve 2 filas, MySQL lanza el error 1242 y Workbench se detiene.
SET @freno = (SELECT 1 FROM nodo WHERE direccion_mac = @mac UNION ALL SELECT 1);
SET @freno = (SELECT 1 FROM DUAL WHERE NOT (@mac REGEXP '^([0-9A-F]{2}:){5}[0-9A-F]{2}$')
              UNION ALL SELECT 1);

START TRANSACTION;

-- 4. Nodo
INSERT INTO nodo (nombre_nodo, modelo_microcontrolador, direccion_mac, ubicacion, estado_nodo, id_caja)
VALUES ('N3', 'NodeMCU ESP8266', @mac, 'Pared de la caja', 'ACTIVO', @caja);
SET @nodo = LAST_INSERT_ID();              -- id del nodo N3

-- 5. Sensores (uno por tipo_sensor; la API busca el sensor por tipo_sensor)
INSERT INTO sensor (nombre_sensor, modelo_sensor, tipo_sensor, estado_sensor, id_nodo)
VALUES ('HX711 peso', 'HX711 + celda de carga', 'PESO', 'ACTIVO', @nodo);  -- PENDIENTE: capacidad de la celda
SET @s_peso = LAST_INSERT_ID();         -- id del HX711 (peso)

-- 6. Actuadores
INSERT INTO actuador (nombre_actuador, tipo_actuador, modelo_act, estado_actual, id_nodo)
VALUES ('Alarma', 'BUZZER', 'Buzzer', 'APAGADO', @nodo);
SET @a_buzzer = LAST_INSERT_ID();          -- id del buzzer (alarma)

INSERT INTO actuador (nombre_actuador, tipo_actuador, modelo_act, estado_actual, id_nodo)
VALUES ('LED', 'LED', 'LED RGB', 'APAGADO', @nodo);
SET @a_led = LAST_INSERT_ID();             -- id del LED RGB

-- 7. Variables (una por magnitud, con el nombre del nodo)
INSERT INTO variable (nombre_variable, unidad_medida) VALUES ('Peso N3', 'g');
SET @v_peso = LAST_INSERT_ID();         -- id de Peso N3

-- 8. Mide: una fila por sensor (la API exige exactamente una)
INSERT INTO mide (id_sensor, id_variable) VALUES (@s_peso, @v_peso);

COMMIT;

-- 9. Verificacion: debe devolver 1 fila (HX711 peso - Peso N3).
SELECT n.id_nodo, n.nombre_nodo, n.direccion_mac,
       s.id_sensor, s.nombre_sensor, s.tipo_sensor,
       va.nombre_variable, va.unidad_medida,
       vi.id_viaje, vi.estado_viaje
FROM nodo n
JOIN viaje         vi ON vi.id_caja    = n.id_caja AND vi.estado_viaje = 'EN_CURSO'
LEFT JOIN sensor   s  ON s.id_nodo     = n.id_nodo
LEFT JOIN mide     m  ON m.id_sensor   = s.id_sensor
LEFT JOIN variable va ON va.id_variable = m.id_variable
WHERE n.direccion_mac = @mac;

-- Actuadores: debe devolver 2 filas (BUZZER y LED).
SELECT a.id_actuador, a.nombre_actuador, a.tipo_actuador, a.estado_actual
FROM actuador a
JOIN nodo n ON n.id_nodo = a.id_nodo
WHERE n.direccion_mac = @mac;

-- -------------------------------------------------------------------
-- PENDIENTE: cuando se confirme la capacidad de la celda de carga (1 kg, 5 kg...),
-- agregarla al modelo con:
-- -------------------------------------------------------------------
-- UPDATE sensor SET modelo_sensor = 'HX711 + celda de carga 5 kg'
-- WHERE tipo_sensor = 'PESO'
--   AND id_nodo = (SELECT id_nodo FROM nodo WHERE nombre_nodo = 'N3');

-- -------------------------------------------------------------------
-- LIMPIEZA (comentada). Antes del COMMIT basta con:  ROLLBACK;
-- Despues del COMMIT, en orden inverso a las llaves foraneas
-- (falla si la API ya guardo lecturas o eventos de este nodo):
-- -------------------------------------------------------------------
-- DELETE FROM mide     WHERE id_sensor IN (SELECT id_sensor FROM sensor WHERE id_nodo = @nodo);
-- DELETE FROM variable WHERE nombre_variable LIKE '% N3';
-- DELETE FROM actuador WHERE id_nodo = @nodo;
-- DELETE FROM sensor   WHERE id_nodo = @nodo;
-- DELETE FROM nodo     WHERE id_nodo = @nodo;
