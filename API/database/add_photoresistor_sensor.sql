-- ===================================================================
-- add_photoresistor_sensor.sql
-- Database: iot_cadena_frio (MySQL 8.0)
--
-- Registers a photoresistor (LDR) on an existing node.
-- No table structure changes are needed: sensor, variable and mide are
-- generic, so a new kind of sensor is just new rows:
--
--   1. variable : 'Luz'  (what is measured and its unit)
--   2. sensor   : the photoresistor, attached to the node
--   3. mide     : links the photoresistor to the 'Luz' variable, so
--                 lectura accepts light readings only from this sensor
--                 (FK fk_lectura_mide)
--
-- BEFORE RUNNING
--   * The node must already exist in the "nodo" table.
--   * Set @node_mac below to the MAC address of your NodeMCU, written
--     exactly as it is stored in nodo.direccion_mac.
--   * Adjust the sensor model and unit if needed.
--
-- Safe to run more than once: it never inserts duplicates.
-- If the node is not found, it stops with an error and changes nothing.
-- ===================================================================

USE iot_cadena_frio;

-- ---------------- CONFIGURATION (edit these values) ----------------
SET @node_mac        = 'AA:BB:CC:DD:EE:FF';   -- MAC of the NodeMCU
SET @sensor_name     = 'Fotorresistencia';
SET @sensor_model    = 'LDR GL5528';
SET @sensor_type     = 'LUZ';
SET @variable_name   = 'Luz';
SET @variable_unit   = 'ADC';                 -- raw 0-1024 from pin A0 (ESP8266 analogRead); use '%' if converted
-- -------------------------------------------------------------------

DELIMITER $$

-- Temporary procedure: it is only used to run the steps with validation
-- and a transaction, and it is dropped at the end of this script.
DROP PROCEDURE IF EXISTS tmp_add_photoresistor $$
CREATE PROCEDURE tmp_add_photoresistor()
BEGIN
    DECLARE v_node_id     INT DEFAULT NULL;
    DECLARE v_variable_id INT DEFAULT NULL;
    DECLARE v_sensor_id   INT DEFAULT NULL;

    -- If anything fails, undo every change made by this procedure.
    DECLARE EXIT HANDLER FOR SQLEXCEPTION
    BEGIN
        ROLLBACK;
        RESIGNAL;
    END;

    -- 0. Find the node by its MAC address
    SELECT id_nodo INTO v_node_id
    FROM nodo
    WHERE direccion_mac = @node_mac;

    IF v_node_id IS NULL THEN
        SIGNAL SQLSTATE '45000'
            SET MESSAGE_TEXT = 'Node not found: check @node_mac against nodo.direccion_mac';
    END IF;

    START TRANSACTION;

    -- 1. Variable 'Luz' (reuse it if it already exists)
    SELECT id_variable INTO v_variable_id
    FROM variable
    WHERE nombre_variable = @variable_name
    ORDER BY id_variable
    LIMIT 1;

    IF v_variable_id IS NULL THEN
        INSERT INTO variable (nombre_variable, unidad_medida)
        VALUES (@variable_name, @variable_unit);
        SET v_variable_id = LAST_INSERT_ID();
    END IF;

    -- 2. Photoresistor on this node (reuse it if the node already has one)
    SELECT id_sensor INTO v_sensor_id
    FROM sensor
    WHERE id_nodo = v_node_id
      AND tipo_sensor = @sensor_type
    ORDER BY id_sensor
    LIMIT 1;

    IF v_sensor_id IS NULL THEN
        INSERT INTO sensor (nombre_sensor, modelo_sensor, tipo_sensor, estado_sensor, id_nodo)
        VALUES (@sensor_name, @sensor_model, @sensor_type, 'ACTIVO', v_node_id);
        SET v_sensor_id = LAST_INSERT_ID();
    END IF;

    -- 3. Link sensor -> variable in mide (skip if the link already exists)
    IF NOT EXISTS (SELECT 1 FROM mide
                   WHERE id_sensor = v_sensor_id AND id_variable = v_variable_id) THEN
        INSERT INTO mide (id_sensor, id_variable)
        VALUES (v_sensor_id, v_variable_id);
    END IF;

    COMMIT;

    -- Show what was registered
    SELECT v_node_id     AS id_nodo,
           v_sensor_id   AS id_sensor,
           v_variable_id AS id_variable;
END $$

DELIMITER ;

CALL tmp_add_photoresistor();
DROP PROCEDURE IF EXISTS tmp_add_photoresistor;


-- ===================================================================
-- CHECK: every sensor of the node and the variable it measures
-- ===================================================================
SELECT s.id_sensor, s.nombre_sensor, s.tipo_sensor, s.estado_sensor,
       v.id_variable, v.nombre_variable, v.unidad_medida
FROM sensor s
INNER JOIN nodo n      ON n.id_nodo = s.id_nodo
LEFT JOIN  mide m      ON m.id_sensor = s.id_sensor
LEFT JOIN  variable v  ON v.id_variable = m.id_variable
WHERE n.direccion_mac = @node_mac
ORDER BY s.id_sensor;
