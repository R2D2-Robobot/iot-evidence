-- ===================================================================
-- 04_N4.sql  -  Cadena Frio IoT
-- Nodo N4: tapa de la caja.
--   Por ahora solo se registra el NODO (sin sensores, variables, mide ni actuadores).
--   Abajo quedan plantillas comentadas (PENDIENTE) para agregarlos despues.
--
-- Nota RFID: si N4 lleva lector RFID, NO es un sensor. Las lecturas de tarjeta
-- van a tarjeta_rfid / registro_acceso, que no tienen id_nodo ni id_sensor.
--
-- Requiere haber corrido 00_base.sql (viaje EN_CURSO).
-- ===================================================================

USE iot_cadena_frio;

-- 1. MAC del nodo (mayusculas con ':' , como la imprime WiFi.macAddress())
SET @mac = UPPER(TRIM('PENDIENTE'));   -- PENDIENTE: poner la MAC real de N4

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
VALUES ('N4', 'NodeMCU ESP8266', @mac, 'Tapa de la caja', 'ACTIVO', @caja);
SET @nodo = LAST_INSERT_ID();              -- id del nodo N4

-- 5-8. PENDIENTE: plantillas para cuando N4 tenga hardware.
--      Si se corren en otra sesion, primero:
--      SET @nodo = (SELECT id_nodo FROM nodo WHERE nombre_nodo = 'N4');
--
-- Sensor (tipo_sensor debe tener regla en Business/Reglas/ReglasSensores.cs)
-- INSERT INTO sensor (nombre_sensor, modelo_sensor, tipo_sensor, estado_sensor, id_nodo)
-- VALUES ('<Modelo> <magnitud>', '<Modelo>', '<TIPO_SENSOR>', 'ACTIVO', @nodo);
-- SET @s_<tipo> = LAST_INSERT_ID();       -- id del sensor
--
-- LED
-- INSERT INTO actuador (nombre_actuador, tipo_actuador, modelo_act, estado_actual, id_nodo)
-- VALUES ('LED', 'LED', 'LED RGB', 'APAGADO', @nodo);
-- SET @a_led = LAST_INSERT_ID();          -- id del LED RGB
--
-- Variable
-- INSERT INTO variable (nombre_variable, unidad_medida) VALUES ('<Magnitud> N4', '<unidad>');
-- SET @v_<magnitud> = LAST_INSERT_ID();   -- id de la variable
--
-- Mide
-- INSERT INTO mide (id_sensor, id_variable) VALUES (@s_<tipo>, @v_<magnitud>);

COMMIT;

-- 9. Verificacion: debe devolver 1 fila (el nodo, con columnas de sensor en NULL).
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

-- -------------------------------------------------------------------
-- LIMPIEZA (comentada). Antes del COMMIT basta con:  ROLLBACK;
-- Despues del COMMIT (falla si la API ya guardo eventos de este nodo):
-- -------------------------------------------------------------------
-- DELETE FROM nodo WHERE id_nodo = @nodo;
