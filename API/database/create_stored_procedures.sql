-- ===================================================================
-- create_stored_procedures.sql
-- Database: iot_cadena_frio (MySQL 8.0)
--
-- Stored procedures used by the API for the current delivery:
-- one NodeMCU node with a PIR sensor, an LED and a buzzer.
--
-- Naming conventions
--   * Procedures: sp_<entity>_<action>, lowercase snake_case, in English.
--     (The "sp_" prefix is safe in MySQL; the SQL Server warning about it
--     does not apply here.)
--   * Parameters: p_<name>. The prefix keeps parameters from colliding with
--     column names (WHERE id_nodo = p_node_id, never WHERE id_nodo = id_nodo).
--   * Result sets keep the ORIGINAL column names (id_lectura, valor, ...)
--     because the C# mappers in WebApiNCapas.Data/Mappers read them by name.
--     Do not rename columns with AS.
--   * Inserts return the new id; updates return the affected row count.
--
-- This script is safe to run more than once: every procedure is dropped
-- and created again.
--
-- Contents
--   NODE / HARDWARE
--     1. sp_node_get_by_mac
--     2. sp_sensor_list_by_node
--     3. sp_sensor_variable_list_by_node
--     4. sp_actuator_list_by_node
--     5. sp_actuator_get_by_id
--     6. sp_actuator_update_status
--   TRIP
--     7. sp_trip_get_active_by_node
--   READINGS
--     8. sp_reading_insert
--     9. sp_reading_get_by_id
--    10. sp_reading_list_by_trip
--   EVENTS
--    11. sp_event_insert
--    12. sp_event_get_by_id
--    13. sp_event_list_by_trip
--   TEMPERATURE
--    14. sp_temperature_status_by_trip
-- ===================================================================

USE iot_cadena_frio;

-- DELIMITER changes the statement terminator to $$ so the ; inside each
-- procedure body does not end the CREATE PROCEDURE statement early.
-- (DELIMITER is a MySQL client / Workbench command, not SQL.)
DELIMITER $$


-- ===================================================================
-- NODE / HARDWARE
-- ===================================================================

-- 1. Find a node by its MAC address.
--    The NodeMCU identifies itself with its MAC, so it never needs to know
--    database ids. Returns 0 rows if the MAC is not registered.
DROP PROCEDURE IF EXISTS sp_node_get_by_mac $$
CREATE PROCEDURE sp_node_get_by_mac(
    IN p_mac_address VARCHAR(17)
)
BEGIN
    SELECT id_nodo, nombre_nodo, modelo_microcontrolador, direccion_mac,
           ubicacion, estado_nodo, id_caja
    FROM nodo
    WHERE direccion_mac = p_mac_address;
END $$


-- 2. List the sensors installed on a node.
DROP PROCEDURE IF EXISTS sp_sensor_list_by_node $$
CREATE PROCEDURE sp_sensor_list_by_node(
    IN p_node_id INT
)
BEGIN
    SELECT id_sensor, nombre_sensor, modelo_sensor, tipo_sensor,
           estado_sensor, id_nodo
    FROM sensor
    WHERE id_nodo = p_node_id
    ORDER BY id_sensor;
END $$


-- 3. List which variable each sensor of a node measures (rows of "mide").
--    Used to find the id_variable to store with a reading, e.g. PIR -> movement.
DROP PROCEDURE IF EXISTS sp_sensor_variable_list_by_node $$
CREATE PROCEDURE sp_sensor_variable_list_by_node(
    IN p_node_id INT
)
BEGIN
    SELECT m.id_sensor, m.id_variable
    FROM mide m
    INNER JOIN sensor s ON s.id_sensor = m.id_sensor
    WHERE s.id_nodo = p_node_id
    ORDER BY m.id_sensor, m.id_variable;
END $$


-- 4. List the actuators installed on a node (LED, buzzer).
DROP PROCEDURE IF EXISTS sp_actuator_list_by_node $$
CREATE PROCEDURE sp_actuator_list_by_node(
    IN p_node_id INT
)
BEGIN
    SELECT id_actuador, nombre_actuador, tipo_actuador, modelo_act,
           estado_actual, id_nodo
    FROM actuador
    WHERE id_nodo = p_node_id
    ORDER BY id_actuador;
END $$


-- 5. Get one actuator by id. Returns 0 rows if it does not exist.
DROP PROCEDURE IF EXISTS sp_actuator_get_by_id $$
CREATE PROCEDURE sp_actuator_get_by_id(
    IN p_actuator_id INT
)
BEGIN
    SELECT id_actuador, nombre_actuador, tipo_actuador, modelo_act,
           estado_actual, id_nodo
    FROM actuador
    WHERE id_actuador = p_actuator_id;
END $$


-- 6. Update the current status of an actuator.
--    Allowed values (CHECK chk_actuador_estado): 'ENCENDIDO', 'APAGADO', 'FALLA'.
--    Any other value raises MySQL error 3819.
--    Returns affected_rows: 1 = actuator found, 0 = it does not exist.
--    (MySqlConnector counts rows MATCHED, so updating to the same status
--     still returns 1 as long as UseAffectedRows is not enabled.)
DROP PROCEDURE IF EXISTS sp_actuator_update_status $$
CREATE PROCEDURE sp_actuator_update_status(
    IN p_actuator_id INT,
    IN p_status      VARCHAR(20)
)
BEGIN
    UPDATE actuador
    SET estado_actual = p_status
    WHERE id_actuador = p_actuator_id;

    SELECT ROW_COUNT() AS affected_rows;
END $$


-- ===================================================================
-- TRIP
-- ===================================================================

-- 7. Get the trip currently in progress for the box where a node is installed
--    (node -> box -> trip with status 'EN_CURSO').
--    Readings and events require an id_viaje, and the node does not know it.
--    Returns 0 rows if there is no active trip. If several are active by
--    mistake, returns the most recent one.
DROP PROCEDURE IF EXISTS sp_trip_get_active_by_node $$
CREATE PROCEDURE sp_trip_get_active_by_node(
    IN p_node_id INT
)
BEGIN
    SELECT v.id_viaje, v.origen, v.destino, v.fecha_salida, v.hora_salida,
           v.fecha_llegada, v.hora_llegada, v.estado_viaje, v.id_laboratorista,
           v.id_transportista, v.id_doctor, v.id_vehiculo, v.id_caja
    FROM viaje v
    INNER JOIN nodo n ON n.id_caja = v.id_caja
    WHERE n.id_nodo = p_node_id
      AND v.estado_viaje = 'EN_CURSO'
    ORDER BY v.id_viaje DESC
    LIMIT 1;
END $$


-- ===================================================================
-- READINGS
-- ===================================================================

-- 8. Insert a sensor reading. Returns the new id as id_lectura.
--    * p_reading_datetime may be NULL: the server time is used instead
--      (the NodeMCU has no real-time clock).
--    * The (p_sensor_id, p_variable_id) pair must exist in "mide"
--      (FK fk_lectura_mide), otherwise MySQL raises error 1452.
--    * p_reading_status may be NULL, or 'NORMAL', 'ALERTA', 'ADVERTENCIA',
--      'CRITICO', 'ESPERANDO_CARGA' (weight readings) or 'ERROR'. Requires
--      alter_lectura_estado_peso.sql (ADVERTENCIA, CRITICO) and
--      alter_lectura_estado_esperando_carga.sql (ESPERANDO_CARGA).
DROP PROCEDURE IF EXISTS sp_reading_insert $$
CREATE PROCEDURE sp_reading_insert(
    IN p_value            DECIMAL(10,2),
    IN p_reading_datetime DATETIME,
    IN p_reading_status   VARCHAR(20),
    IN p_sensor_id        INT,
    IN p_variable_id      INT,
    IN p_trip_id          INT
)
BEGIN
    INSERT INTO lectura (valor, fecha_hora, estado_lectura, id_sensor, id_variable, id_viaje)
    VALUES (p_value,
            COALESCE(p_reading_datetime, CURRENT_TIMESTAMP),
            p_reading_status,
            p_sensor_id,
            p_variable_id,
            p_trip_id);

    SELECT LAST_INSERT_ID() AS id_lectura;
END $$


-- 9. Get one reading by id. Returns 0 rows if it does not exist.
DROP PROCEDURE IF EXISTS sp_reading_get_by_id $$
CREATE PROCEDURE sp_reading_get_by_id(
    IN p_reading_id INT
)
BEGIN
    SELECT id_lectura, valor, fecha_hora, estado_lectura,
           id_sensor, id_variable, id_viaje
    FROM lectura
    WHERE id_lectura = p_reading_id;
END $$


-- 10. List the readings of a trip, newest first.
--     p_limit caps how many rows are returned (e.g. 100); NULL returns all.
DROP PROCEDURE IF EXISTS sp_reading_list_by_trip $$
CREATE PROCEDURE sp_reading_list_by_trip(
    IN p_trip_id INT,
    IN p_limit   INT
)
BEGIN
    -- LIMIT does not accept NULL, so NULL is turned into the largest INT.
    DECLARE v_limit INT DEFAULT COALESCE(p_limit, 2147483647);

    SELECT id_lectura, valor, fecha_hora, estado_lectura,
           id_sensor, id_variable, id_viaje
    FROM lectura
    WHERE id_viaje = p_trip_id
    ORDER BY fecha_hora DESC, id_lectura DESC
    LIMIT v_limit;
END $$


-- ===================================================================
-- EVENTS
-- ===================================================================

-- 11. Insert an event (e.g. motion detected and LED/buzzer turned on).
--     Returns the new id as id_evento.
--     * p_event_datetime may be NULL: the server time is used instead.
--     * p_actuator_id may be NULL when no actuator was involved.
DROP PROCEDURE IF EXISTS sp_event_insert $$
CREATE PROCEDURE sp_event_insert(
    IN p_event_type     VARCHAR(30),
    IN p_event_datetime DATETIME,
    IN p_description    VARCHAR(200),
    IN p_action         VARCHAR(100),
    IN p_reason         VARCHAR(100),
    IN p_trip_id        INT,
    IN p_node_id        INT,
    IN p_actuator_id    INT
)
BEGIN
    INSERT INTO evento (tipo_evento, fecha_hora_evento, desc_evento, accion,
                        motivo, id_viaje, id_nodo, id_actuador)
    VALUES (p_event_type,
            COALESCE(p_event_datetime, CURRENT_TIMESTAMP),
            p_description,
            p_action,
            p_reason,
            p_trip_id,
            p_node_id,
            p_actuator_id);

    SELECT LAST_INSERT_ID() AS id_evento;
END $$


-- 12. Get one event by id. Returns 0 rows if it does not exist.
DROP PROCEDURE IF EXISTS sp_event_get_by_id $$
CREATE PROCEDURE sp_event_get_by_id(
    IN p_event_id INT
)
BEGIN
    SELECT id_evento, tipo_evento, fecha_hora_evento, desc_evento, accion,
           motivo, id_viaje, id_nodo, id_actuador
    FROM evento
    WHERE id_evento = p_event_id;
END $$


-- 13. List the events of a trip, newest first.
--     p_limit caps how many rows are returned; NULL returns all.
DROP PROCEDURE IF EXISTS sp_event_list_by_trip $$
CREATE PROCEDURE sp_event_list_by_trip(
    IN p_trip_id INT,
    IN p_limit   INT
)
BEGIN
    DECLARE v_limit INT DEFAULT COALESCE(p_limit, 2147483647);

    SELECT id_evento, tipo_evento, fecha_hora_evento, desc_evento, accion,
           motivo, id_viaje, id_nodo, id_actuador
    FROM evento
    WHERE id_viaje = p_trip_id
    ORDER BY fecha_hora_evento DESC, id_evento DESC
    LIMIT v_limit;
END $$


-- ===================================================================
-- TEMPERATURE
-- ===================================================================

-- 14. Temperature problem of the box of a trip, combining ALL its
--     temperature sensors (for example N1 and N2).
--     * Takes the latest reading of each ACTIVE TEMPERATURA sensor in the
--       trip, ignoring readings older than p_max_age_minutes.
--     * The allowed range comes from the vaccines of the trip (lote ->
--       vacuna). With several vaccines it uses the strictest range
--       (highest temp_min, lowest temp_max). If the trip has no vaccine
--       range, it uses p_default_min / p_default_max.
--     * problema: ALTA      some sensor is above the maximum
--                 BAJA      some sensor is below the minimum
--                 NORMAL    every sensor is inside the range
--                 SIN_DATOS no recent readings
--       ALTA wins over BAJA: it is the one the fan can fix.
--     Always returns exactly one row.
DROP PROCEDURE IF EXISTS sp_temperature_status_by_trip $$
CREATE PROCEDURE sp_temperature_status_by_trip(
    IN p_trip_id          INT,
    IN p_default_min      DECIMAL(5,2),
    IN p_default_max      DECIMAL(5,2),
    IN p_max_age_minutes  INT
)
BEGIN
    DECLARE v_vaccine_min DECIMAL(5,2) DEFAULT NULL;
    DECLARE v_vaccine_max DECIMAL(5,2) DEFAULT NULL;
    DECLARE v_min         DECIMAL(5,2);
    DECLARE v_max         DECIMAL(5,2);

    -- Strictest vaccine range of the trip (NULL if it has no lots)
    SELECT MAX(va.temp_min), MIN(va.temp_max)
    INTO v_vaccine_min, v_vaccine_max
    FROM lote l
    INNER JOIN vacuna va ON va.id_vacuna = l.id_vacuna
    WHERE l.id_viaje = p_trip_id;

    SET v_min = COALESCE(v_vaccine_min, p_default_min);
    SET v_max = COALESCE(v_vaccine_max, p_default_max);

    WITH latest AS (
        SELECT l.valor, l.fecha_hora, n.nombre_nodo,
               ROW_NUMBER() OVER (PARTITION BY l.id_sensor
                                  ORDER BY l.fecha_hora DESC, l.id_lectura DESC) AS rn
        FROM lectura l
        INNER JOIN sensor s ON s.id_sensor = l.id_sensor
        INNER JOIN nodo   n ON n.id_nodo   = s.id_nodo
        WHERE l.id_viaje = p_trip_id
          AND s.tipo_sensor = 'TEMPERATURA'
          AND s.estado_sensor = 'ACTIVO'
          AND l.fecha_hora >= NOW() - INTERVAL p_max_age_minutes MINUTE
    )
    SELECT
        CASE
            WHEN COUNT(*) = 0     THEN 'SIN_DATOS'
            WHEN MAX(valor) > v_max THEN 'ALTA'
            WHEN MIN(valor) < v_min THEN 'BAJA'
            ELSE 'NORMAL'
        END                                   AS problema,
        MAX(valor)                            AS temperatura_maxima,
        MIN(valor)                            AS temperatura_minima,
        ROUND(AVG(valor), 2)                  AS temperatura_promedio,
        COUNT(*)                              AS sensores_con_datos,
        GROUP_CONCAT(CONCAT(nombre_nodo, '=', valor)
                     ORDER BY nombre_nodo SEPARATOR ', ') AS detalle,
        MIN(fecha_hora)                       AS lectura_mas_antigua,
        v_min                                 AS rango_minimo,
        v_max                                 AS rango_maximo,
        IF(v_vaccine_min IS NULL AND v_vaccine_max IS NULL, 'CONFIGURACION', 'VACUNA') AS origen_rango,
        p_trip_id                             AS id_viaje
    FROM latest
    WHERE rn = 1;
END $$

DELIMITER ;


-- ===================================================================
-- CHECK: list the procedures that now exist in the database
-- ===================================================================
SELECT ROUTINE_NAME
FROM information_schema.ROUTINES
WHERE ROUTINE_SCHEMA = 'iot_cadena_frio'
  AND ROUTINE_TYPE = 'PROCEDURE'
ORDER BY ROUTINE_NAME;
