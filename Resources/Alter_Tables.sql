-- ===================================================================
-- Alter_Tables.sql
-- Base de datos: iot_cadena_frio (MySQL 8.0)
--
-- Ajustes sobre la estructura existente:
--   Paso 2. UNIQUE en tarjeta_rfid.uid_hash
--   Paso 3. lectura.fecha_hora la asigna el servidor (DEFAULT CURRENT_TIMESTAMP)
--   Paso 4. registro_acceso.id_viaje acepta NULL (accesos fuera de un viaje)
--   Paso 5. UNIQUE en correo, placas, direccion_mac y lote
--   Paso 6. FK compuesta lectura(id_sensor, id_variable) -> mide
--   Paso 7. Validaciones CHECK (estados, temperaturas, fechas, cantidades)
--
-- IMPORTANTE:
--   * Ejecutar UNA sola vez. MySQL 8.0 no soporta "ADD CONSTRAINT IF NOT EXISTS",
--     así que si se corre dos veces fallará con "Duplicate key name" o similar.
--   * Si la base ya tiene datos, primero ejecutar la SECCIÓN 0. Cada consulta
--     debe devolver 0 filas; si alguna devuelve filas, hay que corregir esos
--     datos antes, o el ALTER correspondiente fallará.
--   * Revisar las listas de valores permitidos del Paso 7 con el equipo
--     antes de ejecutarlo.
-- ===================================================================

USE iot_cadena_frio;


-- ===================================================================
-- SECCIÓN 0. VERIFICACIÓN PREVIA (solo lectura, no modifica nada)
-- ===================================================================

-- Paso 2: hashes de tarjeta repetidos
SELECT uid_hash, COUNT(*) AS veces FROM tarjeta_rfid GROUP BY uid_hash HAVING COUNT(*) > 1;

-- Paso 5: correos, placas, MAC y lotes repetidos
SELECT correo, COUNT(*) AS veces FROM usuario WHERE correo IS NOT NULL GROUP BY correo HAVING COUNT(*) > 1;
SELECT placas, COUNT(*) AS veces FROM vehiculo GROUP BY placas HAVING COUNT(*) > 1;
SELECT direccion_mac, COUNT(*) AS veces FROM nodo WHERE direccion_mac IS NOT NULL GROUP BY direccion_mac HAVING COUNT(*) > 1;
SELECT id_viaje, id_vacuna, numero_lote, COUNT(*) AS veces FROM lote GROUP BY id_viaje, id_vacuna, numero_lote HAVING COUNT(*) > 1;

-- Paso 6: lecturas cuya combinación sensor/variable no existe en mide
SELECT l.id_lectura, l.id_sensor, l.id_variable
FROM lectura l
LEFT JOIN mide m ON m.id_sensor = l.id_sensor AND m.id_variable = l.id_variable
WHERE m.id_sensor IS NULL;

-- Paso 7: temperaturas o fechas invertidas
SELECT id_vacuna, temp_min, temp_max FROM vacuna WHERE temp_min > temp_max;
SELECT id_lote, fecha_fabricacion, fecha_caducidad FROM lote WHERE fecha_caducidad < fecha_fabricacion;
SELECT id_viaje, fecha_salida, fecha_llegada FROM viaje WHERE fecha_llegada < fecha_salida;


-- ===================================================================
-- PASO 2. tarjeta_rfid.uid_hash único
-- Cada vez que se pasa una tarjeta se busca por este hash: el índice
-- UNIQUE hace la búsqueda rápida e impide registrar la misma tarjeta dos veces.
-- ===================================================================

ALTER TABLE tarjeta_rfid
    ADD CONSTRAINT uq_tarjeta_uid_hash UNIQUE (uid_hash);


-- ===================================================================
-- PASO 3. lectura.fecha_hora con valor por defecto del servidor
-- El NodeMCU no tiene reloj de tiempo real: si no envía la hora,
-- MySQL usa la hora del servidor al insertar.
-- ===================================================================

ALTER TABLE lectura
    MODIFY fecha_hora DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP;


-- ===================================================================
-- PASO 4. registro_acceso.id_viaje acepta NULL
-- Permite guardar intentos de acceso cuando no hay un viaje activo.
-- Se elimina la FK, se cambia la columna y se vuelve a crear la FK.
-- ===================================================================

ALTER TABLE registro_acceso
    DROP FOREIGN KEY registro_acceso_ibfk_1;

ALTER TABLE registro_acceso
    MODIFY id_viaje INT NULL;

ALTER TABLE registro_acceso
    ADD CONSTRAINT registro_acceso_ibfk_1
        FOREIGN KEY (id_viaje) REFERENCES viaje (id_viaje);


-- ===================================================================
-- PASO 5. Restricciones UNIQUE
-- En MySQL, UNIQUE permite varios NULL: un usuario sin correo o un nodo
-- sin MAC registrada no generan conflicto.
-- ===================================================================

ALTER TABLE usuario
    ADD CONSTRAINT uq_usuario_correo UNIQUE (correo);

ALTER TABLE vehiculo
    ADD CONSTRAINT uq_vehiculo_placas UNIQUE (placas);

ALTER TABLE nodo
    ADD CONSTRAINT uq_nodo_direccion_mac UNIQUE (direccion_mac);

-- Un mismo número de lote puede repartirse en varios viajes (cada registro de
-- lote es "ese lote en ese viaje"), por eso la unicidad es por viaje + vacuna + lote:
-- evita capturar dos veces el mismo lote en el mismo viaje.
ALTER TABLE lote
    ADD CONSTRAINT uq_lote_viaje_vacuna_numero UNIQUE (id_viaje, id_vacuna, numero_lote);


-- ===================================================================
-- PASO 6. lectura ligada a mide (FK compuesta)
-- Garantiza que solo se guarden lecturas de una variable que ese sensor
-- realmente mide (por ejemplo: el PIR solo puede registrar "movimiento").
-- Las FK individuales a sensor y variable se conservan.
-- ===================================================================

ALTER TABLE lectura
    ADD INDEX idx_lectura_sensor_variable (id_sensor, id_variable),
    ADD CONSTRAINT fk_lectura_mide
        FOREIGN KEY (id_sensor, id_variable) REFERENCES mide (id_sensor, id_variable);


-- ===================================================================
-- PASO 7. Validaciones CHECK
-- MySQL 8.0.16+ sí aplica los CHECK. Las comparaciones no distinguen
-- mayúsculas/minúsculas (collation *_ci): 'activa' y 'ACTIVA' son válidos.
-- Una columna en NULL siempre pasa el CHECK.
-- >>> Ajustar las listas de valores a lo que acuerde el equipo. <<<
-- ===================================================================

-- usuario
ALTER TABLE usuario
    ADD CONSTRAINT chk_usuario_tipo
        CHECK (tipo_usuario IN ('ADMIN', 'LABORATORISTA', 'TRANSPORTISTA', 'DOCTOR'));

-- tarjeta_rfid
ALTER TABLE tarjeta_rfid
    ADD CONSTRAINT chk_tarjeta_estado
        CHECK (estado IN ('ACTIVA', 'INACTIVA', 'BLOQUEADA'));

-- vacuna: el rango de temperatura no puede estar invertido
ALTER TABLE vacuna
    ADD CONSTRAINT chk_vacuna_rango_temp
        CHECK (temp_min IS NULL OR temp_max IS NULL OR temp_min <= temp_max);

-- lote
ALTER TABLE lote
    ADD CONSTRAINT chk_lote_cantidad
        CHECK (cantidad IS NULL OR cantidad > 0),
    ADD CONSTRAINT chk_lote_fechas
        CHECK (fecha_fabricacion IS NULL OR fecha_caducidad IS NULL OR fecha_caducidad >= fecha_fabricacion);

-- caja
ALTER TABLE caja
    ADD CONSTRAINT chk_caja_capacidad
        CHECK (capacidad IS NULL OR capacidad > 0),
    ADD CONSTRAINT chk_caja_estado
        CHECK (estado_caja IN ('DISPONIBLE', 'EN_USO', 'MANTENIMIENTO', 'BAJA'));

-- viaje
ALTER TABLE viaje
    ADD CONSTRAINT chk_viaje_estado
        CHECK (estado_viaje IN ('PROGRAMADO', 'EN_CURSO', 'FINALIZADO', 'CANCELADO')),
    ADD CONSTRAINT chk_viaje_fechas
        CHECK (fecha_salida IS NULL OR fecha_llegada IS NULL OR fecha_llegada >= fecha_salida);

-- nodo
ALTER TABLE nodo
    ADD CONSTRAINT chk_nodo_estado
        CHECK (estado_nodo IN ('ACTIVO', 'INACTIVO', 'FALLA'));

-- sensor
ALTER TABLE sensor
    ADD CONSTRAINT chk_sensor_estado
        CHECK (estado_sensor IN ('ACTIVO', 'INACTIVO', 'FALLA'));

-- actuador (LED, buzzer): estado actual del dispositivo
ALTER TABLE actuador
    ADD CONSTRAINT chk_actuador_estado
        CHECK (estado_actual IN ('ENCENDIDO', 'APAGADO', 'FALLA'));

-- lectura
ALTER TABLE lectura
    ADD CONSTRAINT chk_lectura_estado
        CHECK (estado_lectura IN ('NORMAL', 'ALERTA', 'ERROR'));

-- registro_acceso
ALTER TABLE registro_acceso
    ADD CONSTRAINT chk_acceso_resultado
        CHECK (resultado IN ('PERMITIDO', 'DENEGADO'));


-- ===================================================================
-- VERIFICACIÓN FINAL: lista las restricciones creadas por este script
-- ===================================================================

SELECT TABLE_NAME, CONSTRAINT_NAME, CONSTRAINT_TYPE
FROM information_schema.TABLE_CONSTRAINTS
WHERE TABLE_SCHEMA = 'iot_cadena_frio'
  AND (CONSTRAINT_NAME LIKE 'uq\_%' OR CONSTRAINT_NAME LIKE 'chk\_%'
       OR CONSTRAINT_NAME IN ('fk_lectura_mide', 'registro_acceso_ibfk_1'))
ORDER BY TABLE_NAME, CONSTRAINT_NAME;
