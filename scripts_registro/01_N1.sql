-- ===================================================================
-- 01_N1.sql  -  Cadena Frio IoT
-- Nodo N1: punto A de la caja.
--   Sensores  : DHT11 -> TEMPERATURA, HUMEDAD;  INA219 -> VOLTAJE, CORRIENTE
--   Actuadores: Ventilador -> VENTILADOR,  LED RGB -> LED
--   El ventilador se controla con latch + MOSFET; en la base solo es un actuador.
--
-- Requiere haber corrido 00_base.sql (viaje EN_CURSO).
-- Orden por llaves foraneas: nodo -> sensor y actuador -> variable -> mide
-- ===================================================================

USE iot_cadena_frio;

-- 1. MAC del nodo (mayusculas con ':' , como la imprime WiFi.macAddress())
SET @mac = UPPER(TRIM('PENDIENTE'));   -- PENDIENTE: poner la MAC real de N1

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
VALUES ('N1', 'NodeMCU ESP8266', @mac, 'Punto A de la caja', 'ACTIVO', @caja);
SET @nodo = LAST_INSERT_ID();              -- id del nodo N1

-- 5. Sensores (uno por tipo_sensor; la API busca el sensor por tipo_sensor)
INSERT INTO sensor (nombre_sensor, modelo_sensor, tipo_sensor, estado_sensor, id_nodo)
VALUES ('DHT11 temperatura', 'DHT11', 'TEMPERATURA', 'ACTIVO', @nodo);
SET @s_temperatura = LAST_INSERT_ID();  -- id del DHT11 (temperatura)

INSERT INTO sensor (nombre_sensor, modelo_sensor, tipo_sensor, estado_sensor, id_nodo)
VALUES ('DHT11 humedad', 'DHT11', 'HUMEDAD', 'ACTIVO', @nodo);
SET @s_humedad = LAST_INSERT_ID();      -- id del DHT11 (humedad)

INSERT INTO sensor (nombre_sensor, modelo_sensor, tipo_sensor, estado_sensor, id_nodo)
VALUES ('INA219 voltaje', 'INA219', 'VOLTAJE', 'ACTIVO', @nodo);
SET @s_voltaje = LAST_INSERT_ID();      -- id del INA219 (voltaje)

INSERT INTO sensor (nombre_sensor, modelo_sensor, tipo_sensor, estado_sensor, id_nodo)
VALUES ('INA219 corriente', 'INA219', 'CORRIENTE', 'ACTIVO', @nodo);
SET @s_corriente = LAST_INSERT_ID();    -- id del INA219 (corriente)

-- 6. Actuadores
INSERT INTO actuador (nombre_actuador, tipo_actuador, modelo_act, estado_actual, id_nodo)
VALUES ('LED', 'LED', 'LED RGB', 'APAGADO', @nodo);
SET @a_led = LAST_INSERT_ID();             -- id del LED RGB

INSERT INTO actuador (nombre_actuador, tipo_actuador, modelo_act, estado_actual, id_nodo)
VALUES ('Ventilador', 'VENTILADOR', 'Ventilador 5 V', 'APAGADO', @nodo);
SET @a_ventilador = LAST_INSERT_ID();   -- id del ventilador

-- 7. Variables (una por magnitud, con el nombre del nodo)
INSERT INTO variable (nombre_variable, unidad_medida) VALUES ('Temperatura N1', '°C');
SET @v_temperatura = LAST_INSERT_ID();  -- id de Temperatura N1
INSERT INTO variable (nombre_variable, unidad_medida) VALUES ('Humedad N1', '%');
SET @v_humedad = LAST_INSERT_ID();      -- id de Humedad N1
INSERT INTO variable (nombre_variable, unidad_medida) VALUES ('Voltaje N1', 'V');
SET @v_voltaje = LAST_INSERT_ID();      -- id de Voltaje N1
INSERT INTO variable (nombre_variable, unidad_medida) VALUES ('Corriente N1', 'mA');
SET @v_corriente = LAST_INSERT_ID();    -- id de Corriente N1

-- 8. Mide: una fila por sensor (la API exige exactamente una)
INSERT INTO mide (id_sensor, id_variable) VALUES (@s_temperatura, @v_temperatura);
INSERT INTO mide (id_sensor, id_variable) VALUES (@s_humedad,     @v_humedad);
INSERT INTO mide (id_sensor, id_variable) VALUES (@s_voltaje,     @v_voltaje);
INSERT INTO mide (id_sensor, id_variable) VALUES (@s_corriente,   @v_corriente);

COMMIT;

-- 9. Verificacion: debe devolver 4 filas (temperatura, humedad, voltaje y corriente).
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

-- Actuadores: debe devolver 2 filas (LED y VENTILADOR).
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
-- DELETE FROM variable WHERE nombre_variable LIKE '% N1';
-- DELETE FROM actuador WHERE id_nodo = @nodo;
-- DELETE FROM sensor   WHERE id_nodo = @nodo;
-- DELETE FROM nodo     WHERE id_nodo = @nodo;
