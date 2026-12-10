-- ============================================================================
-- PROPUESTA DBA (SOLO LECTURA) - POSTCHECK GOBERNANZA DE CATALOGOS (ORACLE 11g)
-- Issue #65 - Nivel 5 (N5-CAT-GESTOR)
-- NO modifica datos ni estructura. Falla cerrado mediante RAISE_APPLICATION_ERROR.
-- ============================================================================
SET SERVEROUTPUT ON
WHENEVER SQLERROR EXIT SQL.SQLCODE

DECLARE
    v_gov_cols       NUMBER := 0;
    v_constraints    NUMBER := 0;
    v_ux_activo      NUMBER := 0;
    v_invalid_state  NUMBER := 0;
    v_dup_activos    NUMBER := 0;
    v_sin_revision   NUMBER := 0;
    v_total_activos  NUMBER := 0;
BEGIN
    SELECT COUNT(DISTINCT COLUMN_NAME)
      INTO v_gov_cols
      FROM USER_TAB_COLUMNS
     WHERE TABLE_NAME = 'RL_MR_CATALOGOS'
       AND COLUMN_NAME IN (
           'CAT_VERSION', 'CAT_ESTADO', 'CAT_HASH', 'CAT_ROL_SEMANTICO',
           'CAT_CREADOR_ID', 'CAT_APROBADOR_ID', 'CAT_FECHA_APROBACION', 'CAT_COMENTARIO_APROBACION'
       );

    IF v_gov_cols <> 8 THEN
        RAISE_APPLICATION_ERROR(-20720, 'POSTCHECK FALLIDO: Se esperaban 8 columnas de gobernanza y se encontraron ' || v_gov_cols || '.');
    END IF;

    SELECT COUNT(*)
      INTO v_constraints
      FROM USER_CONSTRAINTS
     WHERE TABLE_NAME = 'RL_MR_CATALOGOS'
       AND CONSTRAINT_NAME IN ('UQ_RL_MR_CAT_COD_VER', 'CK_RL_MR_CAT_VER', 'CK_RL_MR_CAT_ESTADO')
       AND STATUS = 'ENABLED';

    IF v_constraints <> 3 THEN
        RAISE_APPLICATION_ERROR(-20721, 'POSTCHECK FALLIDO: Restricciones de gobernanza habilitadas incompletas (' || v_constraints || ' de 3).');
    END IF;

    SELECT COUNT(*)
      INTO v_ux_activo
      FROM USER_INDEXES
     WHERE TABLE_NAME = 'RL_MR_CATALOGOS'
       AND INDEX_NAME = 'UX_RL_MR_CAT_COD_ACTIVO'
       AND STATUS = 'VALID';

    IF v_ux_activo <> 1 THEN
        RAISE_APPLICATION_ERROR(-20722, 'POSTCHECK FALLIDO: Indice UX_RL_MR_CAT_COD_ACTIVO ausente o invalido.');
    END IF;

    SELECT COUNT(*)
      INTO v_invalid_state
      FROM RL_MR_CATALOGOS
     WHERE CAT_VERSION IS NULL
        OR CAT_VERSION < 1
        OR CAT_ESTADO IS NULL
        OR CAT_ESTADO NOT IN ('DRAFT', 'IN_REVIEW', 'APPROVED', 'REJECTED', 'RETIRED', 'LEGACY_REVIEW');

    IF v_invalid_state > 0 THEN
        RAISE_APPLICATION_ERROR(-20723, 'POSTCHECK FALLIDO: Existen ' || v_invalid_state || ' filas con version o estado invalido.');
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
        RAISE_APPLICATION_ERROR(-20724, 'POSTCHECK FALLIDO: Existen codigos canonicos activos duplicados.');
    END IF;

    SELECT COUNT(*)
      INTO v_sin_revision
      FROM RL_MR_CATALOGOS c
      LEFT JOIN RL_MR_CATALOGOS_REVISIONES r ON r.CREV_CATALOGO_ID = c.CAT_ID
     WHERE c.CAT_ACTIVO = 1
       AND r.CREV_ID IS NULL;

    IF v_sin_revision > 0 THEN
        RAISE_APPLICATION_ERROR(-20725, 'POSTCHECK FALLIDO: Hay catalogos activos sin revision persistida.');
    END IF;

    SELECT COUNT(*)
      INTO v_total_activos
      FROM RL_MR_CATALOGOS
     WHERE CAT_ACTIVO = 1;

    DBMS_OUTPUT.PUT_LINE('POSTCHECK_CATALOGOS_GOBERNANZA=PASS');
    DBMS_OUTPUT.PUT_LINE('CATALOGOS_ACTIVOS_VERIFICADOS=' || v_total_activos);
END;
/
