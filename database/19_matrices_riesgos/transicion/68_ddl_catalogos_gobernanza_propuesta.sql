-- ============================================================================
-- PROPUESTA DBA - INSTALACION DE GOBERNANZA DE CATALOGOS (ORACLE 11g)
-- Issue #65 - Nivel 5 (N5-CAT-GESTOR)
-- ADVERTENCIA: Propuesta pendiente de autorizacion expresa del propietario y DBA.
-- NO ejecutar contra Oracle institucional sin aprobacion formal y respaldo previo.
--
-- NOTA CRITICA ORACLE 11g (COMMITS IMPLICITOS EN DDL):
--   Cada sentencia EXECUTE IMMEDIATE con DDL (ALTER TABLE / CREATE INDEX)
--   ejecuta COMMIT implicito en Oracle 11g; WHENEVER SQLERROR NO revierte DDL
--   ya confirmado. Precondiciones obligatorias:
--   1. Respaldo fisico/logico verificado (RMAN o DataPump) previo a la ventana.
--   2. Ejecutar 67_precheck_catalogos_gobernanza_solo_lectura.sql en PASS.
--   3. Puntos de no retorno: (a) ADD de las 8 columnas; (b) reemplazo de
--      UQ_RL_MR_CAT_COD por UQ_RL_MR_CAT_COD_VER; (c) CREATE UNIQUE INDEX
--      UX_RL_MR_CAT_COD_ACTIVO. Ante fallo parcial, corregir la causa y
--      re-ejecutar 68 (idempotente sin sobrescribir metadatos gobernados) o
--      restaurar desde respaldo DBA / ejecutar 70 si no hubo altas gobernadas.
--   4. Verificar con 69_postcheck_catalogos_gobernanza_solo_lectura.sql.
-- ============================================================================
SET SERVEROUTPUT ON
WHENEVER SQLERROR EXIT SQL.SQLCODE ROLLBACK

DECLARE
    v_base_cols       NUMBER := 0;
    v_rev_cols        NUMBER := 0;
    v_gov_cols        NUMBER := 0;
    v_dup_activos     NUMBER := 0;
    v_sin_revision    NUMBER := 0;
    v_uq_cod_ver      NUMBER := 0;
    v_ck_ver          NUMBER := 0;
    v_ck_estado       NUMBER := 0;
    v_ux_activo       NUMBER := 0;
    v_rol_snapshot    VARCHAR2(80);
    v_json_text       VARCHAR2(32767);
    v_pos             PLS_INTEGER;
    v_end             PLS_INTEGER;
BEGIN
    SELECT COUNT(DISTINCT COLUMN_NAME)
      INTO v_base_cols
      FROM USER_TAB_COLUMNS
     WHERE TABLE_NAME = 'RL_MR_CATALOGOS'
       AND COLUMN_NAME IN ('CAT_ID', 'CAT_CODIGO', 'CAT_NOMBRE', 'CAT_ACTIVO');

    IF v_base_cols <> 4 THEN
        RAISE_APPLICATION_ERROR(-20710, 'DDL BLOQUEADO: RL_MR_CATALOGOS no posee las 4 columnas base.');
    END IF;

    SELECT COUNT(DISTINCT COLUMN_NAME)
      INTO v_rev_cols
      FROM USER_TAB_COLUMNS
     WHERE TABLE_NAME = 'RL_MR_CATALOGOS_REVISIONES'
       AND COLUMN_NAME IN ('CREV_ID', 'CREV_CATALOGO_ID', 'CREV_VERSION', 'CREV_HASH', 'CREV_SNAPSHOT_JSON', 'CREV_USR_ID');

    IF v_rev_cols <> 6 THEN
        RAISE_APPLICATION_ERROR(-20711, 'DDL BLOQUEADO: RL_MR_CATALOGOS_REVISIONES incompleta.');
    END IF;

    SELECT COUNT(DISTINCT COLUMN_NAME)
      INTO v_gov_cols
      FROM USER_TAB_COLUMNS
     WHERE TABLE_NAME = 'RL_MR_CATALOGOS'
       AND COLUMN_NAME IN (
           'CAT_VERSION', 'CAT_ESTADO', 'CAT_HASH', 'CAT_ROL_SEMANTICO',
           'CAT_CREADOR_ID', 'CAT_APROBADOR_ID', 'CAT_FECHA_APROBACION', 'CAT_COMENTARIO_APROBACION'
       );

    IF v_gov_cols NOT IN (0, 8) THEN
        RAISE_APPLICATION_ERROR(-20712, 'DDL BLOQUEADO: Esquema parcial inconsistente (' || v_gov_cols || ' de 8 columnas).');
    END IF;

    SELECT COUNT(*)
      INTO v_dup_activos
      FROM (
          SELECT UPPER(TRIM(CAT_CODIGO))
            FROM RL_MR_CATALOGOS
           WHERE CAT_ACTIVO = 1
           GROUP BY UPPER(TRIM(CAT_CODIGO))
          HAVING COUNT(*) > 1
      );

    IF v_dup_activos > 0 THEN
        RAISE_APPLICATION_ERROR(-20713, 'DDL BLOQUEADO: Existen codigos canonicos activos duplicados.');
    END IF;

    SELECT COUNT(*)
      INTO v_sin_revision
      FROM RL_MR_CATALOGOS c
      LEFT JOIN RL_MR_CATALOGOS_REVISIONES r ON r.CREV_CATALOGO_ID = c.CAT_ID
     WHERE c.CAT_ACTIVO = 1
       AND r.CREV_ID IS NULL;

    IF v_sin_revision > 0 THEN
        RAISE_APPLICATION_ERROR(-20714, 'DDL BLOQUEADO: Hay catalogos activos sin revision persistida.');
    END IF;

    IF v_gov_cols = 0 THEN
        EXECUTE IMMEDIATE 'ALTER TABLE RL_MR_CATALOGOS ADD (
            CAT_VERSION NUMBER(5) DEFAULT 1 NOT NULL,
            CAT_ESTADO VARCHAR2(20) DEFAULT ''LEGACY_REVIEW'' NOT NULL,
            CAT_HASH VARCHAR2(64),
            CAT_ROL_SEMANTICO VARCHAR2(80),
            CAT_CREADOR_ID NUMBER(10),
            CAT_APROBADOR_ID NUMBER(10),
            CAT_FECHA_APROBACION TIMESTAMP,
            CAT_COMENTARIO_APROBACION VARCHAR2(500)
        )';
    END IF;

    FOR uq_rec IN (
        SELECT c.CONSTRAINT_NAME
          FROM USER_CONSTRAINTS c
         WHERE c.TABLE_NAME = 'RL_MR_CATALOGOS'
           AND c.CONSTRAINT_TYPE = 'U'
           AND (
               SELECT COUNT(*)
                 FROM USER_CONS_COLUMNS cc
                WHERE cc.CONSTRAINT_NAME = c.CONSTRAINT_NAME
           ) = 1
           AND EXISTS (
               SELECT 1
                 FROM USER_CONS_COLUMNS cc
                WHERE cc.CONSTRAINT_NAME = c.CONSTRAINT_NAME
                  AND cc.COLUMN_NAME = 'CAT_CODIGO'
           )
    ) LOOP
        EXECUTE IMMEDIATE 'ALTER TABLE RL_MR_CATALOGOS DROP CONSTRAINT ' || uq_rec.CONSTRAINT_NAME;
    END LOOP;

    SELECT COUNT(*)
      INTO v_uq_cod_ver
      FROM USER_CONSTRAINTS
     WHERE TABLE_NAME = 'RL_MR_CATALOGOS'
       AND CONSTRAINT_NAME = 'UQ_RL_MR_CAT_COD_VER';

    IF v_uq_cod_ver = 0 THEN
        EXECUTE IMMEDIATE 'ALTER TABLE RL_MR_CATALOGOS ADD CONSTRAINT UQ_RL_MR_CAT_COD_VER UNIQUE (CAT_CODIGO, CAT_VERSION)';
    END IF;

    SELECT COUNT(*)
      INTO v_ck_ver
      FROM USER_CONSTRAINTS
     WHERE TABLE_NAME = 'RL_MR_CATALOGOS'
       AND CONSTRAINT_NAME = 'CK_RL_MR_CAT_VER';

    IF v_ck_ver = 0 THEN
        EXECUTE IMMEDIATE 'ALTER TABLE RL_MR_CATALOGOS ADD CONSTRAINT CK_RL_MR_CAT_VER CHECK (CAT_VERSION > 0)';
    END IF;

    SELECT COUNT(*)
      INTO v_ck_estado
      FROM USER_CONSTRAINTS
     WHERE TABLE_NAME = 'RL_MR_CATALOGOS'
       AND CONSTRAINT_NAME = 'CK_RL_MR_CAT_ESTADO';

    IF v_ck_estado = 0 THEN
        EXECUTE IMMEDIATE 'ALTER TABLE RL_MR_CATALOGOS ADD CONSTRAINT CK_RL_MR_CAT_ESTADO CHECK (CAT_ESTADO IN (''DRAFT'',''IN_REVIEW'',''APPROVED'',''REJECTED'',''RETIRED'',''LEGACY_REVIEW''))';
    END IF;

    SELECT COUNT(*)
      INTO v_ux_activo
      FROM USER_INDEXES
     WHERE TABLE_NAME = 'RL_MR_CATALOGOS'
       AND INDEX_NAME = 'UX_RL_MR_CAT_COD_ACTIVO';

    IF v_ux_activo = 0 THEN
        EXECUTE IMMEDIATE 'CREATE UNIQUE INDEX UX_RL_MR_CAT_COD_ACTIVO ON RL_MR_CATALOGOS (CASE WHEN CAT_ACTIVO = 1 THEN UPPER(TRIM(CAT_CODIGO)) ELSE NULL END)';
    END IF;

    -- Backfill seguro desde la ultima revision persistida sin modificar RL_MR_CATALOGOS_REVISIONES
    FOR rev_rec IN (
        SELECT CAT_ID, CAT_ACTIVO, CREV_VERSION, CREV_HASH, CREV_SNAPSHOT_JSON
          FROM (
              SELECT c.CAT_ID,
                     c.CAT_ACTIVO,
                     r.CREV_VERSION,
                     r.CREV_HASH,
                     r.CREV_SNAPSHOT_JSON,
                     ROW_NUMBER() OVER (PARTITION BY c.CAT_ID ORDER BY r.CREV_VERSION DESC) AS RN
                FROM RL_MR_CATALOGOS c
                LEFT JOIN RL_MR_CATALOGOS_REVISIONES r ON r.CREV_CATALOGO_ID = c.CAT_ID
          )
         WHERE RN = 1
    ) LOOP
        v_rol_snapshot := NULL;
        IF rev_rec.CREV_SNAPSHOT_JSON IS NOT NULL THEN
            -- Oracle 11g has no JSON_VALUE/JSON_TABLE. Locate the complete
            -- CLOB token, never a 32K prefix; the authoritative .NET
            -- postcheck subsequently validates the complete JSON, aliases,
            -- types, conflicts, hash and identity before acceptance.
            v_pos := DBMS_LOB.INSTR(rev_rec.CREV_SNAPSHOT_JSON, '"rolSemantico"', 1, 1);
            IF v_pos > 0 THEN
                v_json_text := DBMS_LOB.SUBSTR(rev_rec.CREV_SNAPSHOT_JSON, 4000, v_pos);
                v_pos := INSTR(v_json_text, ':', 1);
                IF v_pos > 0 THEN
                    v_pos := INSTR(v_json_text, '"', v_pos + 1);
                    IF v_pos > 0 THEN
                        v_end := INSTR(v_json_text, '"', v_pos + 1);
                        IF v_end > v_pos THEN
                            v_rol_snapshot := UPPER(TRIM(SUBSTR(v_json_text, v_pos + 1, v_end - v_pos - 1)));
                        END IF;
                    END IF;
                END IF;
            END IF;
        END IF;

        IF rev_rec.CAT_ACTIVO = 1 THEN
            EXECUTE IMMEDIATE
                'UPDATE RL_MR_CATALOGOS
                    SET CAT_VERSION = NVL(:ver, CAT_VERSION),
                        CAT_HASH = NVL(:hash_val, CAT_HASH),
                        CAT_ROL_SEMANTICO = NVL(CAT_ROL_SEMANTICO, :rol_val)
                  WHERE CAT_ID = :id
                    AND CAT_ESTADO = ''LEGACY_REVIEW'''
                USING rev_rec.CREV_VERSION, rev_rec.CREV_HASH, v_rol_snapshot, rev_rec.CAT_ID;
        ELSE
            EXECUTE IMMEDIATE
                'UPDATE RL_MR_CATALOGOS
                    SET CAT_ESTADO = ''RETIRED'',
                        CAT_HASH = NVL(CAT_HASH, :hash_val),
                        CAT_ROL_SEMANTICO = NVL(CAT_ROL_SEMANTICO, :rol_val)
                  WHERE CAT_ID = :id
                    AND CAT_ESTADO = ''LEGACY_REVIEW'''
                USING rev_rec.CREV_HASH, v_rol_snapshot, rev_rec.CAT_ID;
        END IF;
    END LOOP;

    COMMIT;
    DBMS_OUTPUT.PUT_LINE('DDL_CATALOGOS_GOBERNANZA_PROPUESTA=APPLIED');
END;
/
