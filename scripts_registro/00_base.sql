-- ===================================================================
-- 00_base.sql  -  Cadena Frio IoT
-- Base de datos: iot_cadena_frio (MySQL 8.0)
--
-- Registra lo que comparten los 5 nodos. SE CORRE UNA SOLA VEZ:
--   caja (1), usuario (3), vehiculo (1), viaje EN_CURSO (1),
--   vacuna antirrabica (1) y su lote ligado al viaje.
--
-- Orden por llaves foraneas:
--   caja, usuario, vehiculo  ->  viaje  ->  vacuna  ->  lote
-- ===================================================================

USE iot_cadena_frio;

-- -------------------------------------------------------------------
-- OPCIONAL: reiniciar los ids para que empiecen en 1.
-- ADVERTENCIA: solo si todas las tablas estan vacias.
-- (Si hay filas con ids mas altos, MySQL ignora el valor; no borra nada.)
-- -------------------------------------------------------------------
-- ALTER TABLE caja      AUTO_INCREMENT = 1;
-- ALTER TABLE usuario   AUTO_INCREMENT = 1;
-- ALTER TABLE vehiculo  AUTO_INCREMENT = 1;
-- ALTER TABLE viaje     AUTO_INCREMENT = 1;
-- ALTER TABLE vacuna    AUTO_INCREMENT = 1;
-- ALTER TABLE lote      AUTO_INCREMENT = 1;
-- ALTER TABLE nodo      AUTO_INCREMENT = 1;
-- ALTER TABLE sensor    AUTO_INCREMENT = 1;
-- ALTER TABLE variable  AUTO_INCREMENT = 1;
-- ALTER TABLE actuador  AUTO_INCREMENT = 1;

-- -------------------------------------------------------------------
-- 1. Verificacion: no debe existir un viaje EN_CURSO.
--    La API toma el viaje EN_CURSO mas reciente de la caja del nodo;
--    dos viajes activos mezclarian lecturas.
-- -------------------------------------------------------------------
SELECT COUNT(*) AS viajes_en_curso   -- debe dar 0
FROM viaje
WHERE estado_viaje = 'EN_CURSO';

-- Freno: si el conteo anterior no es 0, la subconsulta devuelve mas de
-- una fila, MySQL lanza el error 1242 y Workbench detiene el script
-- antes de insertar nada.
SET @freno = (SELECT 1 FROM viaje WHERE estado_viaje = 'EN_CURSO'
              UNION ALL SELECT 1);

START TRANSACTION;

-- 2. Caja
INSERT INTO caja (descripcion, capacidad, estado_caja)
VALUES ('Caja de transporte de vacunas antirrabicas', 20, 'EN_USO');
SET @caja = LAST_INSERT_ID();          -- id de la caja

-- 3. Usuarios (correo en NULL: la columna es UNIQUE pero acepta varios NULL)
INSERT INTO usuario (nombre, apellido_pat, apellido_mat, telefono, correo, tipo_usuario)
VALUES ('Laura', 'Prueba', NULL, NULL, NULL, 'LABORATORISTA');
SET @u_laboratorista = LAST_INSERT_ID();   -- id del laboratorista

INSERT INTO usuario (nombre, apellido_pat, apellido_mat, telefono, correo, tipo_usuario)
VALUES ('Tomas', 'Prueba', NULL, NULL, NULL, 'TRANSPORTISTA');
SET @u_transportista = LAST_INSERT_ID();   -- id del transportista

INSERT INTO usuario (nombre, apellido_pat, apellido_mat, telefono, correo, tipo_usuario)
VALUES ('Diana', 'Prueba', NULL, NULL, NULL, 'DOCTOR');
SET @u_doctor = LAST_INSERT_ID();          -- id del doctor

-- 4. Vehiculo
INSERT INTO vehiculo (placas, marca, modelo)
VALUES ('PRUEBA-001', 'Nissan', 'NV200');  -- PENDIENTE: placas reales
SET @vehiculo = LAST_INSERT_ID();          -- id del vehiculo

-- 5. Viaje EN_CURSO (usa caja, usuarios y vehiculo)
INSERT INTO viaje (origen, destino, fecha_salida, hora_salida, estado_viaje,
                   id_laboratorista, id_transportista, id_doctor, id_vehiculo, id_caja)
VALUES ('Laboratorio central', 'Hospital general', CURDATE(), CURTIME(), 'EN_CURSO',
        @u_laboratorista, @u_transportista, @u_doctor, @vehiculo, @caja);
SET @viaje = LAST_INSERT_ID();             -- id del viaje en curso

-- 6. Vacuna antirrabica (rango de cadena de frio 2-8 C)
INSERT INTO vacuna (nombre_vacuna, fabricante, temp_min, temp_max)
VALUES ('Vacuna antirrabica', 'Fabricante por confirmar', 2.00, 8.00);  -- PENDIENTE: fabricante
SET @vacuna = LAST_INSERT_ID();            -- id de la vacuna

-- 7. Lote (usa vacuna y viaje)
INSERT INTO lote (numero_lote, cantidad, fecha_fabricacion, fecha_caducidad, id_vacuna, id_viaje)
VALUES ('LOTE-PRUEBA-001', 20, CURDATE(), DATE_ADD(CURDATE(), INTERVAL 1 YEAR),
        @vacuna, @viaje);                  -- PENDIENTE: numero, cantidad y fechas reales
SET @lote = LAST_INSERT_ID();              -- id del lote

COMMIT;

-- 8. Verificacion: debe devolver 1 fila.
SELECT v.id_viaje, v.estado_viaje, v.id_caja, c.descripcion AS caja,
       ul.nombre AS laboratorista, ut.nombre AS transportista, ud.nombre AS doctor,
       ve.placas, va.nombre_vacuna, va.temp_min, va.temp_max, l.numero_lote
FROM viaje v
JOIN caja     c  ON c.id_caja      = v.id_caja
JOIN usuario  ul ON ul.id_usuario  = v.id_laboratorista
JOIN usuario  ut ON ut.id_usuario  = v.id_transportista
JOIN usuario  ud ON ud.id_usuario  = v.id_doctor
JOIN vehiculo ve ON ve.id_vehiculo = v.id_vehiculo
JOIN lote     l  ON l.id_viaje     = v.id_viaje
JOIN vacuna   va ON va.id_vacuna   = l.id_vacuna
WHERE v.estado_viaje = 'EN_CURSO';

-- -------------------------------------------------------------------
-- LIMPIEZA (comentada). Antes del COMMIT basta con:  ROLLBACK;
-- Despues del COMMIT, en orden inverso a las llaves foraneas
-- (primero hay que correr la limpieza de los scripts 01-05):
-- -------------------------------------------------------------------
-- DELETE FROM lote     WHERE id_lote     = @lote;
-- DELETE FROM vacuna   WHERE id_vacuna   = @vacuna;
-- DELETE FROM viaje    WHERE id_viaje    = @viaje;
-- DELETE FROM vehiculo WHERE id_vehiculo = @vehiculo;
-- DELETE FROM usuario  WHERE id_usuario IN (@u_laboratorista, @u_transportista, @u_doctor);
-- DELETE FROM caja     WHERE id_caja     = @caja;
