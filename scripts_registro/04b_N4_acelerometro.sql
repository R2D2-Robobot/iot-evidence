-- ===================================================================
-- 04b_N4_acelerometro.sql  -  Cadena Frio IoT
-- Agrega al nodo N4 (ya registrado con 04_N4.sql) el acelerometro HW-013,
-- que el firmware lee por el multiplexor SN74HC4852 y manda como ACELERACION
-- (cambio maximo en g de los ultimos 10 s, de 0 a 16).
--
-- N4 no lleva actuadores en la base: su LED verde es un indicador local.
-- Las lecturas de tarjeta van a registro_acceso (POST /api/accesos), no a sensor.
--
-- Requiere haber corrido 04_N4.sql.
-- ===================================================================

USE iot_cadena_frio;

-- 1. Nodo N4 (por su MAC)
SET @mac = '48:3F:DA:0D:F1:37';
SET @nodo = NULL;
SELECT id_nodo INTO @nodo FROM nodo WHERE direccion_mac = @mac;
SELECT @nodo AS id_nodo;

-- 2. Verificacion: N4 no debe tener ya un sensor ACELERACION (debe dar 0)
SELECT COUNT(*) AS acelerometro_registrado
FROM sensor
WHERE id_nodo = @nodo AND tipo_sensor = 'ACELERACION';

-- Freno: si N4 no existe o ya tiene el acelerometro, la subconsulta devuelve
-- 2 filas y MySQL detiene el script (error 1242) antes de insertar.
SET @freno = (SELECT 1 FROM DUAL WHERE @nodo IS NULL
              OR EXISTS (SELECT 1 FROM sensor WHERE id_nodo = @nodo AND tipo_sensor = 'ACELERACION')
              UNION ALL SELECT 1);

START TRANSACTION;

-- 3. Sensor
INSERT INTO sensor (nombre_sensor, modelo_sensor, tipo_sensor, estado_sensor, id_nodo)
VALUES ('HW-013 aceleracion', 'HW-013', 'ACELERACION', 'ACTIVO', @nodo);
SET @s_acel = LAST_INSERT_ID();

-- 4. Variable
INSERT INTO variable (nombre_variable, unidad_medida) VALUES ('Aceleracion N4', 'g');
SET @v_acel = LAST_INSERT_ID();

-- 5. Mide
INSERT INTO mide (id_sensor, id_variable) VALUES (@s_acel, @v_acel);

COMMIT;

-- 6. Verificacion: debe devolver 1 fila
SELECT n.nombre_nodo, s.id_sensor, s.nombre_sensor, s.tipo_sensor,
       va.nombre_variable, va.unidad_medida
FROM nodo n
JOIN sensor   s  ON s.id_nodo      = n.id_nodo
JOIN mide     m  ON m.id_sensor    = s.id_sensor
JOIN variable va ON va.id_variable = m.id_variable
WHERE n.direccion_mac = @mac;
