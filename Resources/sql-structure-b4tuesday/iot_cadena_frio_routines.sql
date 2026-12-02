CREATE DATABASE  IF NOT EXISTS `iot_cadena_frio` /*!40100 DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci */ /*!80016 DEFAULT ENCRYPTION='N' */;
USE `iot_cadena_frio`;
-- MySQL dump 10.13  Distrib 8.0.46, for Win64 (x86_64)
--
-- Host: localhost    Database: iot_cadena_frio
-- ------------------------------------------------------
-- Server version	8.0.46

/*!40101 SET @OLD_CHARACTER_SET_CLIENT=@@CHARACTER_SET_CLIENT */;
/*!40101 SET @OLD_CHARACTER_SET_RESULTS=@@CHARACTER_SET_RESULTS */;
/*!40101 SET @OLD_COLLATION_CONNECTION=@@COLLATION_CONNECTION */;
/*!50503 SET NAMES utf8 */;
/*!40103 SET @OLD_TIME_ZONE=@@TIME_ZONE */;
/*!40103 SET TIME_ZONE='+00:00' */;
/*!40014 SET @OLD_UNIQUE_CHECKS=@@UNIQUE_CHECKS, UNIQUE_CHECKS=0 */;
/*!40014 SET @OLD_FOREIGN_KEY_CHECKS=@@FOREIGN_KEY_CHECKS, FOREIGN_KEY_CHECKS=0 */;
/*!40101 SET @OLD_SQL_MODE=@@SQL_MODE, SQL_MODE='NO_AUTO_VALUE_ON_ZERO' */;
/*!40111 SET @OLD_SQL_NOTES=@@SQL_NOTES, SQL_NOTES=0 */;

--
-- Dumping routines for database 'iot_cadena_frio'
--
/*!50003 DROP PROCEDURE IF EXISTS `sp_access_register` */;
/*!50003 SET @saved_cs_client      = @@character_set_client */ ;
/*!50003 SET @saved_cs_results     = @@character_set_results */ ;
/*!50003 SET @saved_col_connection = @@collation_connection */ ;
/*!50003 SET character_set_client  = utf8mb4 */ ;
/*!50003 SET character_set_results = utf8mb4 */ ;
/*!50003 SET collation_connection  = utf8mb4_0900_ai_ci */ ;
/*!50003 SET @saved_sql_mode       = @@sql_mode */ ;
/*!50003 SET sql_mode              = 'ONLY_FULL_GROUP_BY,STRICT_TRANS_TABLES,NO_ZERO_IN_DATE,NO_ZERO_DATE,ERROR_FOR_DIVISION_BY_ZERO,NO_ENGINE_SUBSTITUTION' */ ;
DELIMITER ;;
CREATE DEFINER=`root`@`localhost` PROCEDURE `sp_access_register`(
    IN p_trip_id INT,
    IN p_uid     VARCHAR(64)
)
BEGIN
    DECLARE v_card_id     INT DEFAULT NULL;
    DECLARE v_card_status VARCHAR(20) DEFAULT NULL;
    DECLARE v_card_user   INT DEFAULT NULL;
    DECLARE v_doctor_id   INT DEFAULT NULL;
    DECLARE v_result      VARCHAR(20);
    DECLARE v_reason      VARCHAR(100);
    DECLARE v_access_id   INT;

    -- Card (0 rows leaves the variables in NULL)
    SELECT id_tarjeta, estado, id_usuario
      INTO v_card_id, v_card_status, v_card_user
    FROM tarjeta_rfid
    WHERE uid_hash IN (p_uid, SHA2(p_uid, 256))
    LIMIT 1;

    -- Doctor of the trip
    SELECT id_doctor INTO v_doctor_id
    FROM viaje
    WHERE id_viaje = p_trip_id;

    IF v_card_id IS NULL THEN
        SET v_result = 'DENEGADO', v_reason = 'Tarjeta no registrada';
    ELSEIF v_card_status <> 'ACTIVA' THEN
        SET v_result = 'DENEGADO', v_reason = CONCAT('Tarjeta ', v_card_status);
    ELSEIF v_doctor_id IS NULL OR v_card_user <> v_doctor_id THEN
        SET v_result = 'DENEGADO', v_reason = 'La tarjeta no es del doctor del viaje';
    ELSE
        SET v_result = 'PERMITIDO', v_reason = 'Tarjeta del doctor del viaje';
    END IF;

    INSERT INTO registro_acceso (uid_detectado_hash, fecha_hora, resultado, motivo, id_viaje, id_tarjeta)
    VALUES (p_uid, NOW(), v_result, v_reason, p_trip_id, v_card_id);
    SET v_access_id = LAST_INSERT_ID();

    SELECT r.id_acceso, r.uid_detectado_hash, r.fecha_hora, r.resultado, r.motivo,
           r.id_viaje, r.id_tarjeta,
           u.id_usuario, NULLIF(CONCAT_WS(' ', u.nombre, u.apellido_pat), '') AS nombre_usuario, u.tipo_usuario
    FROM registro_acceso r
    LEFT JOIN tarjeta_rfid t ON t.id_tarjeta = r.id_tarjeta
    LEFT JOIN usuario u      ON u.id_usuario = t.id_usuario
    WHERE r.id_acceso = v_access_id;
END ;;
DELIMITER ;
/*!50003 SET sql_mode              = @saved_sql_mode */ ;
/*!50003 SET character_set_client  = @saved_cs_client */ ;
/*!50003 SET character_set_results = @saved_cs_results */ ;
/*!50003 SET collation_connection  = @saved_col_connection */ ;
/*!50003 DROP PROCEDURE IF EXISTS `sp_access_status_by_trip` */;
/*!50003 SET @saved_cs_client      = @@character_set_client */ ;
/*!50003 SET @saved_cs_results     = @@character_set_results */ ;
/*!50003 SET @saved_col_connection = @@collation_connection */ ;
/*!50003 SET character_set_client  = utf8mb4 */ ;
/*!50003 SET character_set_results = utf8mb4 */ ;
/*!50003 SET collation_connection  = utf8mb4_0900_ai_ci */ ;
/*!50003 SET @saved_sql_mode       = @@sql_mode */ ;
/*!50003 SET sql_mode              = 'ONLY_FULL_GROUP_BY,STRICT_TRANS_TABLES,NO_ZERO_IN_DATE,NO_ZERO_DATE,ERROR_FOR_DIVISION_BY_ZERO,NO_ENGINE_SUBSTITUTION' */ ;
DELIMITER ;;
CREATE DEFINER=`root`@`localhost` PROCEDURE `sp_access_status_by_trip`(
    IN p_trip_id       INT,
    IN p_valid_seconds INT
)
BEGIN
    SELECT p_trip_id AS id_viaje,
           CASE WHEN a.id_acceso IS NULL THEN 0 ELSE 1 END AS is_authorized,
           COALESCE(GREATEST(0, p_valid_seconds - TIMESTAMPDIFF(SECOND, a.fecha_hora, NOW())), 0)
               AS segundos_restantes,
           a.id_acceso, a.fecha_hora,
           NULLIF(CONCAT_WS(' ', u.nombre, u.apellido_pat), '') AS nombre_usuario
    FROM (SELECT 1 AS una_fila) x
    LEFT JOIN (
        SELECT id_acceso, fecha_hora, id_tarjeta
        FROM registro_acceso
        WHERE id_viaje = p_trip_id
          AND resultado = 'PERMITIDO'
          AND fecha_hora >= NOW() - INTERVAL p_valid_seconds SECOND
        ORDER BY fecha_hora DESC, id_acceso DESC
        LIMIT 1
    ) a ON TRUE
    LEFT JOIN tarjeta_rfid t ON t.id_tarjeta = a.id_tarjeta
    LEFT JOIN usuario u      ON u.id_usuario = t.id_usuario;
END ;;
DELIMITER ;
/*!50003 SET sql_mode              = @saved_sql_mode */ ;
/*!50003 SET character_set_client  = @saved_cs_client */ ;
/*!50003 SET character_set_results = @saved_cs_results */ ;
/*!50003 SET collation_connection  = @saved_col_connection */ ;
/*!50003 DROP PROCEDURE IF EXISTS `sp_actuator_get_by_id` */;
/*!50003 SET @saved_cs_client      = @@character_set_client */ ;
/*!50003 SET @saved_cs_results     = @@character_set_results */ ;
/*!50003 SET @saved_col_connection = @@collation_connection */ ;
/*!50003 SET character_set_client  = utf8mb4 */ ;
/*!50003 SET character_set_results = utf8mb4 */ ;
/*!50003 SET collation_connection  = utf8mb4_0900_ai_ci */ ;
/*!50003 SET @saved_sql_mode       = @@sql_mode */ ;
/*!50003 SET sql_mode              = 'ONLY_FULL_GROUP_BY,STRICT_TRANS_TABLES,NO_ZERO_IN_DATE,NO_ZERO_DATE,ERROR_FOR_DIVISION_BY_ZERO,NO_ENGINE_SUBSTITUTION' */ ;
DELIMITER ;;
CREATE DEFINER=`root`@`localhost` PROCEDURE `sp_actuator_get_by_id`(
    IN p_actuator_id INT
)
BEGIN
    SELECT id_actuador, nombre_actuador, tipo_actuador, modelo_act,
           estado_actual, id_nodo
    FROM actuador
    WHERE id_actuador = p_actuator_id;
END ;;
DELIMITER ;
/*!50003 SET sql_mode              = @saved_sql_mode */ ;
/*!50003 SET character_set_client  = @saved_cs_client */ ;
/*!50003 SET character_set_results = @saved_cs_results */ ;
/*!50003 SET collation_connection  = @saved_col_connection */ ;
/*!50003 DROP PROCEDURE IF EXISTS `sp_actuator_list_by_node` */;
/*!50003 SET @saved_cs_client      = @@character_set_client */ ;
/*!50003 SET @saved_cs_results     = @@character_set_results */ ;
/*!50003 SET @saved_col_connection = @@collation_connection */ ;
/*!50003 SET character_set_client  = utf8mb4 */ ;
/*!50003 SET character_set_results = utf8mb4 */ ;
/*!50003 SET collation_connection  = utf8mb4_0900_ai_ci */ ;
/*!50003 SET @saved_sql_mode       = @@sql_mode */ ;
/*!50003 SET sql_mode              = 'ONLY_FULL_GROUP_BY,STRICT_TRANS_TABLES,NO_ZERO_IN_DATE,NO_ZERO_DATE,ERROR_FOR_DIVISION_BY_ZERO,NO_ENGINE_SUBSTITUTION' */ ;
DELIMITER ;;
CREATE DEFINER=`root`@`localhost` PROCEDURE `sp_actuator_list_by_node`(
    IN p_node_id INT
)
BEGIN
    SELECT id_actuador, nombre_actuador, tipo_actuador, modelo_act,
           estado_actual, id_nodo
    FROM actuador
    WHERE id_nodo = p_node_id
    ORDER BY id_actuador;
END ;;
DELIMITER ;
/*!50003 SET sql_mode              = @saved_sql_mode */ ;
/*!50003 SET character_set_client  = @saved_cs_client */ ;
/*!50003 SET character_set_results = @saved_cs_results */ ;
/*!50003 SET collation_connection  = @saved_col_connection */ ;
/*!50003 DROP PROCEDURE IF EXISTS `sp_actuator_update_status` */;
/*!50003 SET @saved_cs_client      = @@character_set_client */ ;
/*!50003 SET @saved_cs_results     = @@character_set_results */ ;
/*!50003 SET @saved_col_connection = @@collation_connection */ ;
/*!50003 SET character_set_client  = utf8mb4 */ ;
/*!50003 SET character_set_results = utf8mb4 */ ;
/*!50003 SET collation_connection  = utf8mb4_0900_ai_ci */ ;
/*!50003 SET @saved_sql_mode       = @@sql_mode */ ;
/*!50003 SET sql_mode              = 'ONLY_FULL_GROUP_BY,STRICT_TRANS_TABLES,NO_ZERO_IN_DATE,NO_ZERO_DATE,ERROR_FOR_DIVISION_BY_ZERO,NO_ENGINE_SUBSTITUTION' */ ;
DELIMITER ;;
CREATE DEFINER=`root`@`localhost` PROCEDURE `sp_actuator_update_status`(
    IN p_actuator_id INT,
    IN p_status      VARCHAR(20)
)
BEGIN
    UPDATE actuador
    SET estado_actual = p_status
    WHERE id_actuador = p_actuator_id;

    SELECT ROW_COUNT() AS affected_rows;
END ;;
DELIMITER ;
/*!50003 SET sql_mode              = @saved_sql_mode */ ;
/*!50003 SET character_set_client  = @saved_cs_client */ ;
/*!50003 SET character_set_results = @saved_cs_results */ ;
/*!50003 SET collation_connection  = @saved_col_connection */ ;
/*!50003 DROP PROCEDURE IF EXISTS `sp_event_get_by_id` */;
/*!50003 SET @saved_cs_client      = @@character_set_client */ ;
/*!50003 SET @saved_cs_results     = @@character_set_results */ ;
/*!50003 SET @saved_col_connection = @@collation_connection */ ;
/*!50003 SET character_set_client  = utf8mb4 */ ;
/*!50003 SET character_set_results = utf8mb4 */ ;
/*!50003 SET collation_connection  = utf8mb4_0900_ai_ci */ ;
/*!50003 SET @saved_sql_mode       = @@sql_mode */ ;
/*!50003 SET sql_mode              = 'ONLY_FULL_GROUP_BY,STRICT_TRANS_TABLES,NO_ZERO_IN_DATE,NO_ZERO_DATE,ERROR_FOR_DIVISION_BY_ZERO,NO_ENGINE_SUBSTITUTION' */ ;
DELIMITER ;;
CREATE DEFINER=`root`@`localhost` PROCEDURE `sp_event_get_by_id`(
    IN p_event_id INT
)
BEGIN
    SELECT id_evento, tipo_evento, fecha_hora_evento, desc_evento, accion,
           motivo, id_viaje, id_nodo, id_actuador
    FROM evento
    WHERE id_evento = p_event_id;
END ;;
DELIMITER ;
/*!50003 SET sql_mode              = @saved_sql_mode */ ;
/*!50003 SET character_set_client  = @saved_cs_client */ ;
/*!50003 SET character_set_results = @saved_cs_results */ ;
/*!50003 SET collation_connection  = @saved_col_connection */ ;
/*!50003 DROP PROCEDURE IF EXISTS `sp_event_insert` */;
/*!50003 SET @saved_cs_client      = @@character_set_client */ ;
/*!50003 SET @saved_cs_results     = @@character_set_results */ ;
/*!50003 SET @saved_col_connection = @@collation_connection */ ;
/*!50003 SET character_set_client  = utf8mb4 */ ;
/*!50003 SET character_set_results = utf8mb4 */ ;
/*!50003 SET collation_connection  = utf8mb4_0900_ai_ci */ ;
/*!50003 SET @saved_sql_mode       = @@sql_mode */ ;
/*!50003 SET sql_mode              = 'ONLY_FULL_GROUP_BY,STRICT_TRANS_TABLES,NO_ZERO_IN_DATE,NO_ZERO_DATE,ERROR_FOR_DIVISION_BY_ZERO,NO_ENGINE_SUBSTITUTION' */ ;
DELIMITER ;;
CREATE DEFINER=`root`@`localhost` PROCEDURE `sp_event_insert`(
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
END ;;
DELIMITER ;
/*!50003 SET sql_mode              = @saved_sql_mode */ ;
/*!50003 SET character_set_client  = @saved_cs_client */ ;
/*!50003 SET character_set_results = @saved_cs_results */ ;
/*!50003 SET collation_connection  = @saved_col_connection */ ;
/*!50003 DROP PROCEDURE IF EXISTS `sp_event_list_by_trip` */;
/*!50003 SET @saved_cs_client      = @@character_set_client */ ;
/*!50003 SET @saved_cs_results     = @@character_set_results */ ;
/*!50003 SET @saved_col_connection = @@collation_connection */ ;
/*!50003 SET character_set_client  = utf8mb4 */ ;
/*!50003 SET character_set_results = utf8mb4 */ ;
/*!50003 SET collation_connection  = utf8mb4_0900_ai_ci */ ;
/*!50003 SET @saved_sql_mode       = @@sql_mode */ ;
/*!50003 SET sql_mode              = 'ONLY_FULL_GROUP_BY,STRICT_TRANS_TABLES,NO_ZERO_IN_DATE,NO_ZERO_DATE,ERROR_FOR_DIVISION_BY_ZERO,NO_ENGINE_SUBSTITUTION' */ ;
DELIMITER ;;
CREATE DEFINER=`root`@`localhost` PROCEDURE `sp_event_list_by_trip`(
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
END ;;
DELIMITER ;
/*!50003 SET sql_mode              = @saved_sql_mode */ ;
/*!50003 SET character_set_client  = @saved_cs_client */ ;
/*!50003 SET character_set_results = @saved_cs_results */ ;
/*!50003 SET collation_connection  = @saved_col_connection */ ;
/*!50003 DROP PROCEDURE IF EXISTS `sp_node_get_by_mac` */;
/*!50003 SET @saved_cs_client      = @@character_set_client */ ;
/*!50003 SET @saved_cs_results     = @@character_set_results */ ;
/*!50003 SET @saved_col_connection = @@collation_connection */ ;
/*!50003 SET character_set_client  = utf8mb4 */ ;
/*!50003 SET character_set_results = utf8mb4 */ ;
/*!50003 SET collation_connection  = utf8mb4_0900_ai_ci */ ;
/*!50003 SET @saved_sql_mode       = @@sql_mode */ ;
/*!50003 SET sql_mode              = 'ONLY_FULL_GROUP_BY,STRICT_TRANS_TABLES,NO_ZERO_IN_DATE,NO_ZERO_DATE,ERROR_FOR_DIVISION_BY_ZERO,NO_ENGINE_SUBSTITUTION' */ ;
DELIMITER ;;
CREATE DEFINER=`root`@`localhost` PROCEDURE `sp_node_get_by_mac`(
    IN p_mac_address VARCHAR(17)
)
BEGIN
    SELECT id_nodo, nombre_nodo, modelo_microcontrolador, direccion_mac,
           ubicacion, estado_nodo, id_caja
    FROM nodo
    WHERE direccion_mac = p_mac_address;
END ;;
DELIMITER ;
/*!50003 SET sql_mode              = @saved_sql_mode */ ;
/*!50003 SET character_set_client  = @saved_cs_client */ ;
/*!50003 SET character_set_results = @saved_cs_results */ ;
/*!50003 SET collation_connection  = @saved_col_connection */ ;
/*!50003 DROP PROCEDURE IF EXISTS `sp_reading_get_by_id` */;
/*!50003 SET @saved_cs_client      = @@character_set_client */ ;
/*!50003 SET @saved_cs_results     = @@character_set_results */ ;
/*!50003 SET @saved_col_connection = @@collation_connection */ ;
/*!50003 SET character_set_client  = utf8mb4 */ ;
/*!50003 SET character_set_results = utf8mb4 */ ;
/*!50003 SET collation_connection  = utf8mb4_0900_ai_ci */ ;
/*!50003 SET @saved_sql_mode       = @@sql_mode */ ;
/*!50003 SET sql_mode              = 'ONLY_FULL_GROUP_BY,STRICT_TRANS_TABLES,NO_ZERO_IN_DATE,NO_ZERO_DATE,ERROR_FOR_DIVISION_BY_ZERO,NO_ENGINE_SUBSTITUTION' */ ;
DELIMITER ;;
CREATE DEFINER=`root`@`localhost` PROCEDURE `sp_reading_get_by_id`(
    IN p_reading_id INT
)
BEGIN
    SELECT id_lectura, valor, fecha_hora, estado_lectura,
           id_sensor, id_variable, id_viaje
    FROM lectura
    WHERE id_lectura = p_reading_id;
END ;;
DELIMITER ;
/*!50003 SET sql_mode              = @saved_sql_mode */ ;
/*!50003 SET character_set_client  = @saved_cs_client */ ;
/*!50003 SET character_set_results = @saved_cs_results */ ;
/*!50003 SET collation_connection  = @saved_col_connection */ ;
/*!50003 DROP PROCEDURE IF EXISTS `sp_reading_insert` */;
/*!50003 SET @saved_cs_client      = @@character_set_client */ ;
/*!50003 SET @saved_cs_results     = @@character_set_results */ ;
/*!50003 SET @saved_col_connection = @@collation_connection */ ;
/*!50003 SET character_set_client  = utf8mb4 */ ;
/*!50003 SET character_set_results = utf8mb4 */ ;
/*!50003 SET collation_connection  = utf8mb4_0900_ai_ci */ ;
/*!50003 SET @saved_sql_mode       = @@sql_mode */ ;
/*!50003 SET sql_mode              = 'ONLY_FULL_GROUP_BY,STRICT_TRANS_TABLES,NO_ZERO_IN_DATE,NO_ZERO_DATE,ERROR_FOR_DIVISION_BY_ZERO,NO_ENGINE_SUBSTITUTION' */ ;
DELIMITER ;;
CREATE DEFINER=`root`@`localhost` PROCEDURE `sp_reading_insert`(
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
END ;;
DELIMITER ;
/*!50003 SET sql_mode              = @saved_sql_mode */ ;
/*!50003 SET character_set_client  = @saved_cs_client */ ;
/*!50003 SET character_set_results = @saved_cs_results */ ;
/*!50003 SET collation_connection  = @saved_col_connection */ ;
/*!50003 DROP PROCEDURE IF EXISTS `sp_reading_list_by_trip` */;
/*!50003 SET @saved_cs_client      = @@character_set_client */ ;
/*!50003 SET @saved_cs_results     = @@character_set_results */ ;
/*!50003 SET @saved_col_connection = @@collation_connection */ ;
/*!50003 SET character_set_client  = utf8mb4 */ ;
/*!50003 SET character_set_results = utf8mb4 */ ;
/*!50003 SET collation_connection  = utf8mb4_0900_ai_ci */ ;
/*!50003 SET @saved_sql_mode       = @@sql_mode */ ;
/*!50003 SET sql_mode              = 'ONLY_FULL_GROUP_BY,STRICT_TRANS_TABLES,NO_ZERO_IN_DATE,NO_ZERO_DATE,ERROR_FOR_DIVISION_BY_ZERO,NO_ENGINE_SUBSTITUTION' */ ;
DELIMITER ;;
CREATE DEFINER=`root`@`localhost` PROCEDURE `sp_reading_list_by_trip`(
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
END ;;
DELIMITER ;
/*!50003 SET sql_mode              = @saved_sql_mode */ ;
/*!50003 SET character_set_client  = @saved_cs_client */ ;
/*!50003 SET character_set_results = @saved_cs_results */ ;
/*!50003 SET collation_connection  = @saved_col_connection */ ;
/*!50003 DROP PROCEDURE IF EXISTS `sp_sensor_list_by_node` */;
/*!50003 SET @saved_cs_client      = @@character_set_client */ ;
/*!50003 SET @saved_cs_results     = @@character_set_results */ ;
/*!50003 SET @saved_col_connection = @@collation_connection */ ;
/*!50003 SET character_set_client  = utf8mb4 */ ;
/*!50003 SET character_set_results = utf8mb4 */ ;
/*!50003 SET collation_connection  = utf8mb4_0900_ai_ci */ ;
/*!50003 SET @saved_sql_mode       = @@sql_mode */ ;
/*!50003 SET sql_mode              = 'ONLY_FULL_GROUP_BY,STRICT_TRANS_TABLES,NO_ZERO_IN_DATE,NO_ZERO_DATE,ERROR_FOR_DIVISION_BY_ZERO,NO_ENGINE_SUBSTITUTION' */ ;
DELIMITER ;;
CREATE DEFINER=`root`@`localhost` PROCEDURE `sp_sensor_list_by_node`(
    IN p_node_id INT
)
BEGIN
    SELECT id_sensor, nombre_sensor, modelo_sensor, tipo_sensor,
           estado_sensor, id_nodo
    FROM sensor
    WHERE id_nodo = p_node_id
    ORDER BY id_sensor;
END ;;
DELIMITER ;
/*!50003 SET sql_mode              = @saved_sql_mode */ ;
/*!50003 SET character_set_client  = @saved_cs_client */ ;
/*!50003 SET character_set_results = @saved_cs_results */ ;
/*!50003 SET collation_connection  = @saved_col_connection */ ;
/*!50003 DROP PROCEDURE IF EXISTS `sp_sensor_variable_list_by_node` */;
/*!50003 SET @saved_cs_client      = @@character_set_client */ ;
/*!50003 SET @saved_cs_results     = @@character_set_results */ ;
/*!50003 SET @saved_col_connection = @@collation_connection */ ;
/*!50003 SET character_set_client  = utf8mb4 */ ;
/*!50003 SET character_set_results = utf8mb4 */ ;
/*!50003 SET collation_connection  = utf8mb4_0900_ai_ci */ ;
/*!50003 SET @saved_sql_mode       = @@sql_mode */ ;
/*!50003 SET sql_mode              = 'ONLY_FULL_GROUP_BY,STRICT_TRANS_TABLES,NO_ZERO_IN_DATE,NO_ZERO_DATE,ERROR_FOR_DIVISION_BY_ZERO,NO_ENGINE_SUBSTITUTION' */ ;
DELIMITER ;;
CREATE DEFINER=`root`@`localhost` PROCEDURE `sp_sensor_variable_list_by_node`(
    IN p_node_id INT
)
BEGIN
    SELECT m.id_sensor, m.id_variable
    FROM mide m
    INNER JOIN sensor s ON s.id_sensor = m.id_sensor
    WHERE s.id_nodo = p_node_id
    ORDER BY m.id_sensor, m.id_variable;
END ;;
DELIMITER ;
/*!50003 SET sql_mode              = @saved_sql_mode */ ;
/*!50003 SET character_set_client  = @saved_cs_client */ ;
/*!50003 SET character_set_results = @saved_cs_results */ ;
/*!50003 SET collation_connection  = @saved_col_connection */ ;
/*!50003 DROP PROCEDURE IF EXISTS `sp_temperature_status_by_trip` */;
/*!50003 SET @saved_cs_client      = @@character_set_client */ ;
/*!50003 SET @saved_cs_results     = @@character_set_results */ ;
/*!50003 SET @saved_col_connection = @@collation_connection */ ;
/*!50003 SET character_set_client  = utf8mb4 */ ;
/*!50003 SET character_set_results = utf8mb4 */ ;
/*!50003 SET collation_connection  = utf8mb4_0900_ai_ci */ ;
/*!50003 SET @saved_sql_mode       = @@sql_mode */ ;
/*!50003 SET sql_mode              = 'ONLY_FULL_GROUP_BY,STRICT_TRANS_TABLES,NO_ZERO_IN_DATE,NO_ZERO_DATE,ERROR_FOR_DIVISION_BY_ZERO,NO_ENGINE_SUBSTITUTION' */ ;
DELIMITER ;;
CREATE DEFINER=`root`@`localhost` PROCEDURE `sp_temperature_status_by_trip`(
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
END ;;
DELIMITER ;
/*!50003 SET sql_mode              = @saved_sql_mode */ ;
/*!50003 SET character_set_client  = @saved_cs_client */ ;
/*!50003 SET character_set_results = @saved_cs_results */ ;
/*!50003 SET collation_connection  = @saved_col_connection */ ;
/*!50003 DROP PROCEDURE IF EXISTS `sp_trip_get_active_by_node` */;
/*!50003 SET @saved_cs_client      = @@character_set_client */ ;
/*!50003 SET @saved_cs_results     = @@character_set_results */ ;
/*!50003 SET @saved_col_connection = @@collation_connection */ ;
/*!50003 SET character_set_client  = utf8mb4 */ ;
/*!50003 SET character_set_results = utf8mb4 */ ;
/*!50003 SET collation_connection  = utf8mb4_0900_ai_ci */ ;
/*!50003 SET @saved_sql_mode       = @@sql_mode */ ;
/*!50003 SET sql_mode              = 'ONLY_FULL_GROUP_BY,STRICT_TRANS_TABLES,NO_ZERO_IN_DATE,NO_ZERO_DATE,ERROR_FOR_DIVISION_BY_ZERO,NO_ENGINE_SUBSTITUTION' */ ;
DELIMITER ;;
CREATE DEFINER=`root`@`localhost` PROCEDURE `sp_trip_get_active_by_node`(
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
END ;;
DELIMITER ;
/*!50003 SET sql_mode              = @saved_sql_mode */ ;
/*!50003 SET character_set_client  = @saved_cs_client */ ;
/*!50003 SET character_set_results = @saved_cs_results */ ;
/*!50003 SET collation_connection  = @saved_col_connection */ ;
/*!50003 DROP PROCEDURE IF EXISTS `tmp_add_photoresistor` */;
/*!50003 SET @saved_cs_client      = @@character_set_client */ ;
/*!50003 SET @saved_cs_results     = @@character_set_results */ ;
/*!50003 SET @saved_col_connection = @@collation_connection */ ;
/*!50003 SET character_set_client  = utf8mb4 */ ;
/*!50003 SET character_set_results = utf8mb4 */ ;
/*!50003 SET collation_connection  = utf8mb4_0900_ai_ci */ ;
/*!50003 SET @saved_sql_mode       = @@sql_mode */ ;
/*!50003 SET sql_mode              = 'ONLY_FULL_GROUP_BY,STRICT_TRANS_TABLES,NO_ZERO_IN_DATE,NO_ZERO_DATE,ERROR_FOR_DIVISION_BY_ZERO,NO_ENGINE_SUBSTITUTION' */ ;
DELIMITER ;;
CREATE DEFINER=`root`@`localhost` PROCEDURE `tmp_add_photoresistor`()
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
END ;;
DELIMITER ;
/*!50003 SET sql_mode              = @saved_sql_mode */ ;
/*!50003 SET character_set_client  = @saved_cs_client */ ;
/*!50003 SET character_set_results = @saved_cs_results */ ;
/*!50003 SET collation_connection  = @saved_col_connection */ ;
/*!40103 SET TIME_ZONE=@OLD_TIME_ZONE */;

/*!40101 SET SQL_MODE=@OLD_SQL_MODE */;
/*!40014 SET FOREIGN_KEY_CHECKS=@OLD_FOREIGN_KEY_CHECKS */;
/*!40014 SET UNIQUE_CHECKS=@OLD_UNIQUE_CHECKS */;
/*!40101 SET CHARACTER_SET_CLIENT=@OLD_CHARACTER_SET_CLIENT */;
/*!40101 SET CHARACTER_SET_RESULTS=@OLD_CHARACTER_SET_RESULTS */;
/*!40101 SET COLLATION_CONNECTION=@OLD_COLLATION_CONNECTION */;
/*!40111 SET SQL_NOTES=@OLD_SQL_NOTES */;

-- Dump completed on 2026-12-01 21:25:35
