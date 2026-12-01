-- ===================================================================
-- alter_lectura_estado_esperando_carga.sql  -  Cadena Frio IoT
-- Base de datos: iot_cadena_frio (MySQL 8.0)
--
-- Agrega el estado ESPERANDO_CARGA a lectura.estado_lectura.
-- Lo envia el nodo N3 en el campo "estado" de la lectura de PESO mientras
-- la caja todavia no se ha cargado (el peso no ha llegado a 75 g):
--   { "mac": "...", "tipoSensor": "PESO", "valor": 0, "estado": "ESPERANDO_CARGA" }
--
-- Estados que acepta la columna despues de este script:
--   NORMAL, ALERTA, ADVERTENCIA, CRITICO, ESPERANDO_CARGA, ERROR
-- (incluye los de alter_lectura_estado_peso.sql: no hace falta correr ese antes)
--
-- Correr ANTES de levantar la version de la API que acepta "estado".
-- Sin este cambio, MySQL rechaza la lectura (CHECK chk_lectura_estado) y
-- la API responde 400 cuando N3 envia ESPERANDO_CARGA.
--
-- Se puede correr mas de una vez: el CHECK se vuelve a crear igual.
-- No modifica ni borra lecturas guardadas.
-- ===================================================================

USE iot_cadena_frio;

-- -------------------------------------------------------------------
-- 1. Ampliar el CHECK. Se quita y se vuelve a crear en un solo ALTER.
--    'ESPERANDO_CARGA' tiene 15 caracteres: cabe en VARCHAR(20).
--    Si MySQL dice que chk_lectura_estado no existe, revisar el nombre
--    del constraint con: SHOW CREATE TABLE lectura;
-- -------------------------------------------------------------------
ALTER TABLE lectura
  DROP CHECK chk_lectura_estado,
  ADD CONSTRAINT chk_lectura_estado
      CHECK (estado_lectura IN ('NORMAL', 'ALERTA', 'ADVERTENCIA', 'CRITICO',
                                'ESPERANDO_CARGA', 'ERROR'));

-- -------------------------------------------------------------------
-- 2. Verificacion: la regla debe incluir ESPERANDO_CARGA
-- -------------------------------------------------------------------
SELECT CONSTRAINT_NAME, CHECK_CLAUSE
FROM information_schema.CHECK_CONSTRAINTS
WHERE CONSTRAINT_SCHEMA = 'iot_cadena_frio'
  AND CONSTRAINT_NAME = 'chk_lectura_estado';
