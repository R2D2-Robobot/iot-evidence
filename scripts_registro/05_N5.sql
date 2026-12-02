-- ===================================================================
-- 05_N5.sql  -  Cadena Frio IoT
-- Nodo N5: PIR en el exterior y fotorresistencia (LDR) en el interior.
--   Sensores  : PIR -> MOVIMIENTO, LDR -> LUZ   (ambos aceptados por la API)
--   Actuadores: LED RGB -> LED                  (aceptado por la API)
--
-- Antes estaba registrado como "Nodo caja 1"; se da de alta en limpio como "N5".
-- Requiere haber corrido 00_base.sql (viaje EN_CURSO).
-- Orden por llaves foraneas: nodo -> sensor y actuador -> variable -> mide
-- ===================================================================

USE iot_cadena_frio;

-- 1. MAC del nodo (mayusculas con ':' , como la imprime WiFi.macAddress())
SET @mac = UPPER(TRIM('C4:5B:BE:72:FE:0A'));   -- MAC del NodeMCU N5 (placa prestada, registrada en la red del departamento)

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
VALUES ('N5', 'NodeMCU ESP8266', @mac, 'PIR exterior, LDR interior', 'ACTIVO', @caja);
SET @nodo = LAST_INSERT_ID();              -- id del nodo N5

-- 5. Sensores (uno por tipo_sensor; la API busca el sensor por tipo_sensor)
INSERT INTO sensor (nombre_sensor, modelo_sensor, tipo_sensor, estado_sensor, id_nodo)
VALUES ('PIR movimiento', 'PIR', 'MOVIMIENTO', 'ACTIVO', @nodo);
SET @s_movimiento = LAST_INSERT_ID();      -- id del sensor PIR

INSERT INTO sensor (nombre_sensor, modelo_sensor, tipo_sensor, estado_sensor, id_nodo)
VALUES ('LDR luz', 'Fotorresistencia (LDR)', 'LUZ', 'ACTIVO', @nodo);
SET @s_luz = LAST_INSERT_ID();             -- id del sensor LDR

-- 6. Actuadores
INSERT INTO actuador (nombre_actuador, tipo_actuador, modelo_act, estado_actual, id_nodo)
VALUES ('LED', 'LED', 'LED RGB', 'APAGADO', @nodo);
SET @a_led = LAST_INSERT_ID();             -- id del LED RGB

-- 7. Variables (una por magnitud, con el nombre del nodo)
INSERT INTO variable (nombre_variable, unidad_medida) VALUES ('Movimiento N5', 'BOOL');
SET @v_movimiento = LAST_INSERT_ID();      -- id de la variable Movimiento N5

INSERT INTO variable (nombre_variable, unidad_medida) VALUES ('Luz N5', 'ADC');
SET @v_luz = LAST_INSERT_ID();             -- id de la variable Luz N5

-- 8. Mide: que variable mide cada sensor (lectura tiene FK compuesta hacia mide)
INSERT INTO mide (id_sensor, id_variable) VALUES (@s_movimiento, @v_movimiento);
INSERT INTO mide (id_sensor, id_variable) VALUES (@s_luz, @v_luz);

COMMIT;

-- 9. Verificacion: debe devolver 2 filas (PIR-Movimiento N5 y LDR-Luz N5).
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

-- Actuadores: debe devolver 1 fila (LED).
SELECT a.id_actuador, a.nombre_actuador, a.tipo_actuador, a.estado_actual
FROM actuador a
JOIN nodo n ON n.id_nodo = a.id_nodo
WHERE n.direccion_mac = @mac;

-- -------------------------------------------------------------------
-- LIMPIEZA (comentada). Antes del COMMIT basta con:  ROLLBACK;
-- Despues del COMMIT, en orden inverso a las llaves foraneas
-- (falla si la API ya guardo lecturas o eventos de este nodo):
-- -------------------------------------------------------------------
-- DELETE FROM mide     WHERE id_sensor IN (@s_movimiento, @s_luz);
-- DELETE FROM variable WHERE id_variable IN (@v_movimiento, @v_luz);
-- DELETE FROM actuador WHERE id_actuador = @a_led;
-- DELETE FROM sensor   WHERE id_sensor IN (@s_movimiento, @s_luz);
-- DELETE FROM nodo     WHERE id_nodo = @nodo;
