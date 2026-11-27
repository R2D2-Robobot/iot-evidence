-- ===================================================================
-- seed_first_node.sql
-- Database: iot_cadena_frio (MySQL 8.0)
--
-- Registers everything the API needs to accept data from the first NodeMCU:
--
--   caja      -> 1 box
--   nodo      -> the NodeMCU (identified by its MAC), installed in that box
--   variable  -> 'Movimiento'
--   sensor    -> PIR   (tipo_sensor = 'MOVIMIENTO')
--   mide      -> PIR measures 'Movimiento'
--   actuador  -> LED   (tipo_actuador = 'LED')  and  buzzer (tipo_actuador = 'BUZZER')
--   usuario   -> 3 test users: LABORATORISTA, TRANSPORTISTA, DOCTOR
--   vehiculo  -> 1 test vehicle
--   viaje     -> 1 trip with estado_viaje = 'EN_CURSO' that uses the box
--
-- The type names MUST match the API catalog (Business/Constants/Catalogos.cs):
--   tipo_sensor: MOVIMIENTO, LUZ      tipo_actuador: LED, BUZZER
--
-- BEFORE RUNNING
--   * Set @node_mac to the MAC of your NodeMCU exactly as WiFi.macAddress()
--     prints it: uppercase with colons, e.g. 'A4:CF:12:9B:3C:7E'.
--
-- Safe to run more than once: rows that already exist are reused, not duplicated.
-- Everything runs in one transaction: if any step fails, nothing is saved.
--
-- To add the photoresistor afterwards, run add_photoresistor_sensor.sql
-- with the same MAC.
-- ===================================================================

USE iot_cadena_frio;

-- ---------------- CONFIGURATION (edit these values) ----------------
SET @node_mac = '24:D7:EB:CC:CA:7E';   -- MAC of the NodeMCU
-- -------------------------------------------------------------------

DELIMITER $$

DROP PROCEDURE IF EXISTS tmp_seed_first_node $$
CREATE PROCEDURE tmp_seed_first_node()
BEGIN
    DECLARE v_box_id           INT DEFAULT NULL;
    DECLARE v_node_id          INT DEFAULT NULL;
    DECLARE v_variable_id      INT DEFAULT NULL;
    DECLARE v_pir_id           INT DEFAULT NULL;
    DECLARE v_led_id           INT DEFAULT NULL;
    DECLARE v_buzzer_id        INT DEFAULT NULL;
    DECLARE v_lab_id           INT DEFAULT NULL;
    DECLARE v_driver_id        INT DEFAULT NULL;
    DECLARE v_doctor_id        INT DEFAULT NULL;
    DECLARE v_vehicle_id       INT DEFAULT NULL;
    DECLARE v_trip_id          INT DEFAULT NULL;

    DECLARE EXIT HANDLER FOR SQLEXCEPTION
    BEGIN
        ROLLBACK;
        RESIGNAL;
    END;

    SET @node_mac = UPPER(TRIM(@node_mac));

    IF @node_mac IS NULL OR @node_mac NOT REGEXP '^([0-9A-F]{2}:){5}[0-9A-F]{2}$' THEN
        SIGNAL SQLSTATE '45000'
            SET MESSAGE_TEXT = 'Invalid @node_mac: use uppercase with colons, e.g. A4:CF:12:9B:3C:7E';
    END IF;

    START TRANSACTION;

    -- 1-2. Node (reuse it and its box if the MAC is already registered)
    SELECT id_nodo, id_caja INTO v_node_id, v_box_id
    FROM nodo WHERE direccion_mac = @node_mac;

    IF v_node_id IS NULL THEN
        INSERT INTO caja (descripcion, capacidad, estado_caja)
        VALUES ('Caja de prueba 1', 50, 'EN_USO');
        SET v_box_id = LAST_INSERT_ID();

        INSERT INTO nodo (nombre_nodo, modelo_microcontrolador, direccion_mac, ubicacion, estado_nodo, id_caja)
        VALUES ('Nodo caja 1', 'NodeMCU ESP8266', @node_mac, 'Interior de la caja', 'ACTIVO', v_box_id);
        SET v_node_id = LAST_INSERT_ID();
    END IF;

    -- 3. Variable 'Movimiento'
    SELECT id_variable INTO v_variable_id
    FROM variable WHERE nombre_variable = 'Movimiento' ORDER BY id_variable LIMIT 1;

    IF v_variable_id IS NULL THEN
        INSERT INTO variable (nombre_variable, unidad_medida) VALUES ('Movimiento', 'BOOL');
        SET v_variable_id = LAST_INSERT_ID();
    END IF;

    -- 4. PIR sensor
    SELECT id_sensor INTO v_pir_id
    FROM sensor WHERE id_nodo = v_node_id AND tipo_sensor = 'MOVIMIENTO' ORDER BY id_sensor LIMIT 1;

    IF v_pir_id IS NULL THEN
        INSERT INTO sensor (nombre_sensor, modelo_sensor, tipo_sensor, estado_sensor, id_nodo)
        VALUES ('PIR', 'HC-SR501', 'MOVIMIENTO', 'ACTIVO', v_node_id);
        SET v_pir_id = LAST_INSERT_ID();
    END IF;

    -- 5. PIR measures 'Movimiento'
    IF NOT EXISTS (SELECT 1 FROM mide WHERE id_sensor = v_pir_id AND id_variable = v_variable_id) THEN
        INSERT INTO mide (id_sensor, id_variable) VALUES (v_pir_id, v_variable_id);
    END IF;

    -- 6. LED and buzzer
    SELECT id_actuador INTO v_led_id
    FROM actuador WHERE id_nodo = v_node_id AND tipo_actuador = 'LED' ORDER BY id_actuador LIMIT 1;

    IF v_led_id IS NULL THEN
        INSERT INTO actuador (nombre_actuador, tipo_actuador, modelo_act, estado_actual, id_nodo)
        VALUES ('LED de alerta', 'LED', 'LED 5mm rojo', 'APAGADO', v_node_id);
        SET v_led_id = LAST_INSERT_ID();
    END IF;

    SELECT id_actuador INTO v_buzzer_id
    FROM actuador WHERE id_nodo = v_node_id AND tipo_actuador = 'BUZZER' ORDER BY id_actuador LIMIT 1;

    IF v_buzzer_id IS NULL THEN
        INSERT INTO actuador (nombre_actuador, tipo_actuador, modelo_act, estado_actual, id_nodo)
        VALUES ('Buzzer de alerta', 'BUZZER', 'Buzzer activo 5V', 'APAGADO', v_node_id);
        SET v_buzzer_id = LAST_INSERT_ID();
    END IF;

    -- 7. Test users (correo is UNIQUE, so it is used to find them again)
    SELECT id_usuario INTO v_lab_id FROM usuario WHERE correo = 'laboratorista.prueba@iot.local';
    IF v_lab_id IS NULL THEN
        INSERT INTO usuario (nombre, apellido_pat, apellido_mat, telefono, correo, tipo_usuario)
        VALUES ('Laura', 'Prueba', NULL, NULL, 'laboratorista.prueba@iot.local', 'LABORATORISTA');
        SET v_lab_id = LAST_INSERT_ID();
    END IF;

    SELECT id_usuario INTO v_driver_id FROM usuario WHERE correo = 'transportista.prueba@iot.local';
    IF v_driver_id IS NULL THEN
        INSERT INTO usuario (nombre, apellido_pat, apellido_mat, telefono, correo, tipo_usuario)
        VALUES ('Tomás', 'Prueba', NULL, NULL, 'transportista.prueba@iot.local', 'TRANSPORTISTA');
        SET v_driver_id = LAST_INSERT_ID();
    END IF;

    SELECT id_usuario INTO v_doctor_id FROM usuario WHERE correo = 'doctor.prueba@iot.local';
    IF v_doctor_id IS NULL THEN
        INSERT INTO usuario (nombre, apellido_pat, apellido_mat, telefono, correo, tipo_usuario)
        VALUES ('Diana', 'Prueba', NULL, NULL, 'doctor.prueba@iot.local', 'DOCTOR');
        SET v_doctor_id = LAST_INSERT_ID();
    END IF;

    -- 8. Test vehicle (placas is UNIQUE)
    SELECT id_vehiculo INTO v_vehicle_id FROM vehiculo WHERE placas = 'PRUEBA-001';
    IF v_vehicle_id IS NULL THEN
        INSERT INTO vehiculo (placas, marca, modelo) VALUES ('PRUEBA-001', 'Nissan', 'NV200');
        SET v_vehicle_id = LAST_INSERT_ID();
    END IF;

    -- 9. Trip EN_CURSO for the box (reuse it if one is already in progress)
    SELECT id_viaje INTO v_trip_id
    FROM viaje WHERE id_caja = v_box_id AND estado_viaje = 'EN_CURSO' ORDER BY id_viaje DESC LIMIT 1;

    IF v_trip_id IS NULL THEN
        INSERT INTO viaje (origen, destino, fecha_salida, hora_salida, estado_viaje,
                           id_laboratorista, id_transportista, id_doctor, id_vehiculo, id_caja)
        VALUES ('Laboratorio central', 'Hospital general', CURDATE(), CURTIME(), 'EN_CURSO',
                v_lab_id, v_driver_id, v_doctor_id, v_vehicle_id, v_box_id);
        SET v_trip_id = LAST_INSERT_ID();
    END IF;

    COMMIT;

    SELECT v_node_id AS id_nodo, v_box_id AS id_caja, v_pir_id AS id_sensor_pir,
           v_variable_id AS id_variable_movimiento, v_led_id AS id_actuador_led,
           v_buzzer_id AS id_actuador_buzzer, v_trip_id AS id_viaje_en_curso;
END $$

DELIMITER ;

CALL tmp_seed_first_node();
DROP PROCEDURE IF EXISTS tmp_seed_first_node;
