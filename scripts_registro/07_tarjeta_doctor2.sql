-- ===================================================================
-- 07_tarjeta_doctor2.sql  -  Cadena Frio IoT
-- Registra a un segundo doctor (Doctor2) y su tarjeta NFC/RFID (lector de N4).
--
-- ANTES: volver a correr API/database/create_stored_procedures.sql.
--   sp_access_register ahora permite la tarjeta ACTIVA de CUALQUIER usuario
--   DOCTOR (antes solo la del doctor del viaje, viaje.id_doctor).
--   Motivo guardado en registro_acceso:
--     'Tarjeta del doctor del viaje'  (Diana, 792432A5)
--     'Tarjeta de otro doctor'        (Doctor2)
--
-- Se crea un usuario nuevo porque tarjeta_rfid permite UNA tarjeta por usuario.
-- uid_hash = SHA-256 del UID en MAYUSCULAS, sin espacios ni ':'
--   ("79 24 32 A5" del monitor serie de N4 -> '792432A5').
--
-- Re-ejecutable con freno: si Doctor2 o la tarjeta ya existen se detiene
-- con ERROR 1242 sin insertar (esperado al repetirlo).
-- ===================================================================

USE iot_cadena_frio;

-- 1. UID de la tarjeta de Doctor2 (como lo imprime N4)
SET @uid = UPPER(REPLACE(REPLACE(TRIM('47 7C 3D 27'), ' ', ''), ':', ''));
SET @uid_hash = SHA2(@uid, 256);
SELECT @uid AS uid, @uid_hash AS uid_hash;

-- 2. Verificaciones: las tres deben dar 0
SELECT COUNT(*) AS uid_sin_reemplazar    FROM DUAL WHERE @uid = 'XXXXXXXX' OR @uid NOT REGEXP '^[0-9A-F]+$';
SELECT COUNT(*) AS tarjeta_ya_registrada FROM tarjeta_rfid WHERE uid_hash IN (@uid, @uid_hash);
SELECT COUNT(*) AS doctor2_ya_existe     FROM usuario WHERE nombre = 'Doctor2' AND tipo_usuario = 'DOCTOR';

-- Freno: UID sin reemplazar, tarjeta ya registrada o Doctor2 ya existe
SET @freno = (SELECT 1 FROM DUAL
              WHERE @uid = 'XXXXXXXX' OR @uid NOT REGEXP '^[0-9A-F]+$'
                 OR EXISTS (SELECT 1 FROM tarjeta_rfid WHERE uid_hash IN (@uid, @uid_hash))
                 OR EXISTS (SELECT 1 FROM usuario WHERE nombre = 'Doctor2' AND tipo_usuario = 'DOCTOR')
              UNION ALL SELECT 1);

-- 3. Usuario Doctor2 (correo NULL: es UNIQUE pero admite varios NULL)
INSERT INTO usuario (nombre, apellido_pat, apellido_mat, telefono, correo, tipo_usuario)
VALUES ('Doctor2', 'Prueba', NULL, NULL, NULL, 'DOCTOR');
SET @doctor2 = LAST_INSERT_ID();

-- 4. Tarjeta ACTIVA, asignada hoy a Doctor2
INSERT INTO tarjeta_rfid (uid_hash, estado, fecha_asignacion, id_usuario)
VALUES (@uid_hash, 'ACTIVA', CURDATE(), @doctor2);
SET @tarjeta = LAST_INSERT_ID();

-- 5. Verificacion: la tarjeta y su doctor
SELECT t.id_tarjeta, t.estado, t.fecha_asignacion,
       u.id_usuario, u.nombre, u.apellido_pat, u.tipo_usuario
FROM tarjeta_rfid t
JOIN usuario u ON u.id_usuario = t.id_usuario
WHERE t.id_tarjeta = @tarjeta;

-- 6. Autorizacion (misma regla que sp_access_register): debe dar PERMITIDO
SELECT CASE WHEN COUNT(*) > 0 THEN 'PERMITIDO' ELSE 'DENEGADO' END AS resultado
FROM tarjeta_rfid t
JOIN usuario u ON u.id_usuario = t.id_usuario AND u.tipo_usuario = 'DOCTOR'
WHERE t.uid_hash = @uid_hash
  AND t.estado = 'ACTIVA';

-- -------------------------------------------------------------------
-- Quitar la autorizacion sin borrar la tarjeta:
-- UPDATE tarjeta_rfid SET estado = 'BLOQUEADA' WHERE id_usuario = (SELECT id_usuario FROM usuario WHERE nombre = 'Doctor2');
-- (Workbench en modo seguro: SELECT id_tarjeta INTO @t ...; UPDATE ... WHERE id_tarjeta = @t;)
-- -------------------------------------------------------------------
