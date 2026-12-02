-- ===================================================================
-- 06_tarjeta_doctor.sql  -  Cadena Frio IoT
-- Registra la tarjeta NFC/RFID del doctor (lector del nodo N4).
--
-- Como queda la autorizacion para abrir la caja:
--   La base no tiene una tabla de permisos. Una tarjeta puede abrir la caja
--   cuando se cumplen las tres condiciones:
--     1. tarjeta_rfid.estado = 'ACTIVA'
--     2. su usuario es el doctor del viaje (viaje.id_doctor)
--     3. ese viaje esta EN_CURSO y es de la caja del nodo
--   Este script asigna la tarjeta al doctor del viaje EN_CURSO y la deja ACTIVA.
--   La consulta del paso 6 es la misma revision que debe hacer quien lea la
--   tarjeta (la API todavia no tiene endpoint de acceso).
--
-- Se guarda el hash, no el UID:
--   uid_hash = SHA-256 del UID en hexadecimal, MAYUSCULAS y sin espacios ni ':'
--   ("79 24 32 A5" del lector MFRC522 -> '792432A5').
--   Quien lea la tarjeta debe calcular el hash igual para que coincida.
--
-- Requiere haber corrido 00_base.sql (viaje EN_CURSO con su doctor).
-- ===================================================================

USE iot_cadena_frio;

-- 1. UID de la tarjeta (se normaliza: mayusculas, sin espacios ni ':')
SET @uid = UPPER(REPLACE(REPLACE(TRIM('792432A5'), ' ', ''), ':', ''));
SET @uid_hash = SHA2(@uid, 256);
SELECT @uid AS uid, @uid_hash AS uid_hash;

-- 2. Doctor del viaje en curso.
--    Se reinicia antes porque SELECT ... INTO no cambia la variable si no hay filas.
--    Si sale NULL, el INSERT falla por id_usuario NOT NULL (es lo esperado).
SET @doctor = NULL;
SELECT vi.id_doctor INTO @doctor
FROM viaje vi
JOIN usuario u ON u.id_usuario = vi.id_doctor AND u.tipo_usuario = 'DOCTOR'
WHERE vi.estado_viaje = 'EN_CURSO'
LIMIT 1;
SELECT @doctor AS id_doctor;

-- 3. Verificaciones: las dos deben dar 0
SELECT COUNT(*) AS tarjeta_ya_registrada FROM tarjeta_rfid WHERE uid_hash = @uid_hash;
SELECT COUNT(*) AS doctor_ya_tiene_tarjeta FROM tarjeta_rfid WHERE id_usuario = @doctor;

-- Frenos: si la tarjeta ya existe, el doctor ya tiene una (maximo una por usuario)
-- o no hay doctor, la subconsulta devuelve 2 filas y MySQL detiene el script
-- (error 1242) antes de insertar.
SET @freno = (SELECT 1 FROM DUAL WHERE @doctor IS NULL
              OR EXISTS (SELECT 1 FROM tarjeta_rfid WHERE uid_hash = @uid_hash OR id_usuario = @doctor)
              UNION ALL SELECT 1);

-- 4. Tarjeta ACTIVA, asignada hoy al doctor
INSERT INTO tarjeta_rfid (uid_hash, estado, fecha_asignacion, id_usuario)
VALUES (@uid_hash, 'ACTIVA', CURDATE(), @doctor);
SET @tarjeta = LAST_INSERT_ID();

-- 5. Verificacion: la tarjeta y su doctor
SELECT t.id_tarjeta, t.estado, t.fecha_asignacion,
       u.id_usuario, u.nombre, u.apellido_pat, u.tipo_usuario
FROM tarjeta_rfid t
JOIN usuario u ON u.id_usuario = t.id_usuario
WHERE t.id_tarjeta = @tarjeta;

-- 6. Autorizacion: debe dar resultado = PERMITIDO
SELECT CASE WHEN COUNT(*) > 0 THEN 'PERMITIDO' ELSE 'DENEGADO' END AS resultado
FROM tarjeta_rfid t
JOIN viaje vi ON vi.id_doctor = t.id_usuario AND vi.estado_viaje = 'EN_CURSO'
WHERE t.uid_hash = SHA2('792432A5', 256)
  AND t.estado = 'ACTIVA';

-- -------------------------------------------------------------------
-- Quitar la autorizacion sin borrar la tarjeta (los accesos guardados la
-- siguen referenciando):
-- UPDATE tarjeta_rfid SET estado = 'BLOQUEADA' WHERE uid_hash = SHA2('792432A5', 256);
--
-- Borrar la tarjeta (solo si no tiene registros en registro_acceso):
-- DELETE FROM tarjeta_rfid WHERE uid_hash = SHA2('792432A5', 256);
-- -------------------------------------------------------------------
