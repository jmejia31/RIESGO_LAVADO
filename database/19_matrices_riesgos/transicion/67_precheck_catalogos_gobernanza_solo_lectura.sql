-- ============================================================================
-- PROPUESTA DBA (SOLO LECTURA) - PRECHECK GOBERNANZA DE CATALOGOS (ORACLE 11g)
-- Issue #65 - Nivel 5 (N5-CAT-GESTOR)
-- Requiere autorizacion expresa del propietario y DBA antes de su ejecucion.
-- NO modifica datos ni estructura. Falla cerrado mediante RAISE_APPLICATION_ERROR.
-- ============================================================================
SET SERVEROUTPUT ON
WHENEVER SQLERROR EXIT SQL.SQLCODE

DECLARE
    v_base_cols       NUMBER := 0;
    v_rev_cols        NUMBER := 0;
    v_gov_cols        NUMBER := 0;
    v_dup_activos     NUMBER := 0;
    v_sin_revision    NUMBER := 0;
    v_total_maestros  NUMBER := 0;
    v_activos         NUMBER := 0;
    v_inactivos       NUMBER := 0;
BEGIN
    SELECT COUNT(DISTINCT COLUMN_NAME)
      INTO v_base_cols
      FROM USER_TAB_COLUMNS
     WHERE TABLE_NAME = 'RL_MR_CATALOGOS'
       AND COLUMN_NAME IN ('CAT_ID', 'CAT_CODIGO', 'CAT_NOMBRE', 'CAT_ACTIVO');

    IF v_base_cols <> 4 THEN
        RAISE_APPLICATION_ERROR(-20701, 'PRECHECK BLOQUEADO: RL_MR_CATALOGOS no posee las 4 columnas base requeridas.');
    END IF;

    SELECT COUNT(DISTINCT COLUMN_NAME)
      INTO v_rev_cols
      FROM USER_TAB_COLUMNS
     WHERE TABLE_NAME = 'RL_MR_CATALOGOS_REVISIONES'
       AND COLUMN_NAME IN ('CREV_ID', 'CREV_CATALOGO_ID', 'CREV_VERSION', 'CREV_HASH', 'CREV_SNAPSHOT_JSON', 'CREV_USR_ID');

    IF v_rev_cols <> 6 THEN
        RAISE_APPLICATION_ERROR(-20702, 'PRECHECK BLOQUEADO: RL_MR_CATALOGOS_REVISIONES no esta completa (6 columnas requeridas).');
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
        RAISE_APPLICATION_ERROR(-20703, 'PRECHECK BLOQUEADO: Esquema parcial inconsistente en RL_MR_CATALOGOS (' || v_gov_cols || ' de 8 columnas de gobernanza).');
    END IF;

    SELECT COUNT(*)
      INTO v_dup_activos
      FROM (
          SELECT UPPER(TRIM(CAT_CODIGO)) AS CODIGO_CANONICO
            FROM RL_MR_CATALOGOS
           WHERE CAT_ACTIVO = 1
           GROUP BY UPPER(TRIM(CAT_CODIGO))
          HAVING COUNT(*) > 1
      );

    IF v_dup_activos > 0 THEN
        RAISE_APPLICATION_ERROR(-20704, 'PRECHECK BLOQUEADO: Existen ' || v_dup_activos || ' codigos canonicos activos duplicados en RL_MR_CATALOGOS.');
    END IF;

    SELECT COUNT(*)
      INTO v_sin_revision
      FROM RL_MR_CATALOGOS c
      LEFT JOIN RL_MR_CATALOGOS_REVISIONES r ON r.CREV_CATALOGO_ID = c.CAT_ID
     WHERE c.CAT_ACTIVO = 1
       AND r.CREV_ID IS NULL;

    IF v_sin_revision > 0 THEN
        RAISE_APPLICATION_ERROR(-20705, 'PRECHECK BLOQUEADO: Hay ' || v_sin_revision || ' catalogos activos sin revision persistida en RL_MR_CATALOGOS_REVISIONES.');
    END IF;

    SELECT COUNT(*),
           NVL(SUM(CASE WHEN CAT_ACTIVO = 1 THEN 1 ELSE 0 END), 0),
           NVL(SUM(CASE WHEN CAT_ACTIVO = 0 THEN 1 ELSE 0 END), 0)
      INTO v_total_maestros, v_activos, v_inactivos
      FROM RL_MR_CATALOGOS;

    DBMS_OUTPUT.PUT_LINE('PRECHECK_CATALOGOS_GOBERNANZA=PASS');
    DBMS_OUTPUT.PUT_LINE('ESTADO_ESQUEMA_ACTUAL=' || CASE WHEN v_gov_cols = 8 THEN 'Governed' ELSE 'BasePersisted' END);
    DBMS_OUTPUT.PUT_LINE('TOTAL_MAESTROS=' || v_total_maestros || ' ACTIVOS=' || v_activos || ' INACTIVOS=' || v_inactivos);
END;
/
