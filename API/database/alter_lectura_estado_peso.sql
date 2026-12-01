-- ===================================================================
-- alter_lectura_estado_peso.sql  -  Cadena Frio IoT
-- Base de datos: iot_cadena_frio (MySQL 8.0)
--
-- Agrega los estados ADVERTENCIA y CRITICO a lectura.estado_lectura,
-- que la API usa para las lecturas de PESO del nodo N3:
--   >= 75 g        NORMAL
--   10 a 75 g      ADVERTENCIA   (10 <= peso < 75)
--   menos de 10 g  CRITICO
-- Los demas sensores siguen usando NORMAL / ALERTA.
--
-- Correr ANTES de levantar la version de la API con estos limites.
-- Sin este cambio, MySQL rechaza la lectura (CHECK chk_lectura_estado) y
-- la API responde 400 a las lecturas de peso menores de 75 g.
--
-- Se puede correr mas de una vez: el CHECK se vuelve a crear igual y el
-- UPDATE recalcula el mismo estado. No borra datos.
-- ===================================================================

USE iot_cadena_frio;

-- -------------------------------------------------------------------
-- 1. Ampliar el CHECK. Se quita y se vuelve a crear en un solo ALTER.
--    Si MySQL dice que chk_lectura_estado no existe, revisar el nombre
--    del constraint con: SHOW CREATE TABLE lectura;
-- -------------------------------------------------------------------
ALTER TABLE lectura
  DROP CHECK chk_lectura_estado,
  ADD CONSTRAINT chk_lectura_estado
      CHECK (estado_lectura IN ('NORMAL', 'ALERTA', 'ADVERTENCIA', 'CRITICO', 'ERROR'));

-- -------------------------------------------------------------------
-- 2. Reclasificar las lecturas de PESO que ya estan guardadas
--    (antes todas se guardaban como NORMAL).
--    Los limites deben coincidir con PesoNormalMinimo y PesoAdvertenciaMinimo
--    de "ReglasNegocio" en appsettings.json.
-- -------------------------------------------------------------------
UPDATE lectura l
JOIN sensor s ON s.id_sensor = l.id_sensor
SET l.estado_lectura = CASE
        WHEN l.valor >= 75 THEN 'NORMAL'
        WHEN l.valor >= 10 THEN 'ADVERTENCIA'
        ELSE 'CRITICO'
    END
WHERE s.tipo_sensor = 'PESO';

-- -------------------------------------------------------------------
-- 3. Verificacion: lecturas de peso por estado
-- -------------------------------------------------------------------
SELECT l.estado_lectura, COUNT(*) AS lecturas,
       MIN(l.valor) AS peso_minimo, MAX(l.valor) AS peso_maximo
FROM lectura l
JOIN sensor s ON s.id_sensor = l.id_sensor
WHERE s.tipo_sensor = 'PESO'
GROUP BY l.estado_lectura;
