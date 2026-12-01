-- ===================================================================
-- 02_N2.sql  -  Cadena Frio IoT
-- Nodo N2: punto B, opuesto a N1.
--   Sensores  : DHT11 -> TEMPERATURA, HUMEDAD;  HW-013 -> ACELERACION
--   Actuadores: LED RGB -> LED
--
-- Requiere haber corrido 00_base.sql (viaje EN_CURSO).
-- Orden por llaves foraneas: nodo -> sensor y actuador -> variable -> mide
-- ===================================================================

USE iot_cadena_frio;

-- 1. MAC del nodo (mayusculas con ':' , como la imprime WiFi.macAddress())
SET @mac = UPPER(TRIM('PENDIENTE'));   -- PENDIENTE: poner la MAC real de N2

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
-- (Con 'PENDIENTE' el script se detiene aqui a proposito.)
SET @freno = (SELECT 1 FROM nodo WHERE direccion_mac = @mac UNION ALL SELECT 1);
SET @freno = (SELECT 1 FROM DUAL WHERE NOT (@mac REGEXP '^([0-9A-F]{2}:){5}[0-9A-F]{2}$')
              UNION ALL SELECT 1);

START TRANSACTION;

-- 4. Nodo
INSERT INTO nodo (nombre_nodo, modelo_microcontrolador, direccion_mac, ubicacion, estado_nodo, id_caja)
VALUES ('N2', 'NodeMCU ESP8266', @mac, 'Punto B, opuesto a N1', 'ACTIVO', @caja);
SET @nodo = LAST_INSERT_ID();              -- id del nodo N2

-- 5. Sensores (uno por tipo_sensor; la API busca el sensor por tipo_sensor)
INSERT INTO sensor (nombre_sensor, modelo_sensor, tipo_sensor, estado_sensor, id_nodo)
VALUES ('DHT11 temperatura', 'DHT11', 'TEMPERATURA', 'ACTIVO', @nodo);
SET @s_temperatura = LAST_INSERT_ID();  -- id del DHT11 (temperatura)

INSERT INTO sensor (nombre_sensor, modelo_sensor, tipo_sensor, estado_sensor, id_nodo)
VALUES ('DHT11 humedad', 'DHT11', 'HUMEDAD', 'ACTIVO', @nodo);
SET @s_humedad = LAST_INSERT_ID();      -- id del DHT11 (humedad)

INSERT INTO sensor (nombre_sensor, modelo_sensor, tipo_sensor, estado_sensor, id_nodo)
VALUES ('HW-013 aceleracion', 'HW-013', 'ACELERACION', 'ACTIVO', @nodo);
SET @s_aceleracion = LAST_INSERT_ID();  -- id del acelerometro HW-013

-- 6. Actuadores
INSERT INTO actuador (nombre_actuador, tipo_actuador, modelo_act, estado_actual, id_nodo)
VALUES ('LED', 'LED', 'LED RGB', 'APAGADO', @nodo);
SET @a_led = LAST_INSERT_ID();             -- id del LED RGB

-- 7. Variables (una por magnitud, con el nombre del nodo)
INSERT INTO variable (nombre_variable, unidad_medida) VALUES ('Temperatura N2', '°C');
SET @v_temperatura = LAST_INSERT_ID();  -- id de Temperatura N2
INSERT INTO variable (nombre_variable, unidad_medida) VALUES ('Humedad N2', '%');
SET @v_humedad = LAST_INSERT_ID();      -- id de Humedad N2
INSERT INTO variable (nombre_variable, unidad_medida) VALUES ('Aceleracion N2', 'g');
SET @v_aceleracion = LAST_INSERT_ID();  -- id de Aceleracion N2

-- 8. Mide: una fila por sensor (la API exige exactamente una)
INSERT INTO mide (id_sensor, id_variable) VALUES (@s_temperatura, @v_temperatura);
INSERT INTO mide (id_sensor, id_variable) VALUES (@s_humedad,     @v_humedad);
INSERT INTO mide (id_sensor, id_variable) VALUES (@s_aceleracion, @v_aceleracion);

COMMIT;

-- 9. Verificacion: debe devolver 3 filas (temperatura, humedad y aceleracion).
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
-- DELETE FROM mide     WHERE id_sensor IN (SELECT id_sensor FROM sensor WHERE id_nodo = @nodo);
-- DELETE FROM variable WHERE nombre_variable LIKE '% N2';
-- DELETE FROM actuador WHERE id_nodo = @nodo;
-- DELETE FROM sensor   WHERE id_nodo = @nodo;
-- DELETE FROM nodo     WHERE id_nodo = @nodo;
