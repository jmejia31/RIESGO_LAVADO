-- ============================================================================
-- PROPUESTA DBA - ROLLBACK SEGURO (FAIL-CLOSED) GOBERNANZA DE CATALOGOS
-- Issue #65 - Nivel 5 (N5-CAT-GESTOR)
-- Falla cerrado si ya existen borradores, revisiones en flujo, aprobados o
-- multiples versiones fisicas para impedir perdida silenciosa de datos.
-- NOTA ORACLE 11g: Cada DDL (DROP INDEX / ALTER TABLE) ejecuta COMMIT implicito;
-- respaldar (RMAN/DataPump) antes de ejecutar este script.
-- ============================================================================
SET SERVEROUTPUT ON
WHENEVER SQLERROR EXIT SQL.SQLCODE ROLLBACK

DECLARE
    v_gov_cols        NUMBER := 0;
    v_en_flujo        NUMBER := 0;
    v_multiversion    NUMBER := 0;
    v_ux_activo       NUMBER := 0;
    v_uq_cod          NUMBER := 0;
BEGIN
    SELECT COUNT(DISTINCT COLUMN_NAME)
      INTO v_gov_cols
      FROM USER_TAB_COLUMNS
     WHERE TABLE_NAME = 'RL_MR_CATALOGOS'
       AND COLUMN_NAME IN (
           'CAT_VERSION', 'CAT_ESTADO', 'CAT_HASH', 'CAT_ROL_SEMANTICO',
           'CAT_CREADOR_ID', 'CAT_APROBADOR_ID', 'CAT_FECHA_APROBACION', 'CAT_COMENTARIO_APROBACION'
       );

    IF v_gov_cols = 0 THEN
        DBMS_OUTPUT.PUT_LINE('ROLLBACK_CATALOGOS_GOBERNANZA=NOOP_BASEPERSISTED');
        RETURN;
    END IF;

    IF v_gov_cols <> 8 THEN
        RAISE_APPLICATION_ERROR(-20740, 'ROLLBACK BLOQUEADO: Esquema parcial inconsistente (' || v_gov_cols || ' de 8 columnas).');
    END IF;

    EXECUTE IMMEDIATE 'SELECT COUNT(*) FROM RL_MR_CATALOGOS WHERE CAT_ESTADO IN (''DRAFT'',''IN_REVIEW'',''APPROVED'',''REJECTED'') OR CAT_CREADOR_ID IS NOT NULL OR CAT_APROBADOR_ID IS NOT NULL'
       INTO v_en_flujo;

    IF v_en_flujo > 0 THEN
        RAISE_APPLICATION_ERROR(-20741, 'ROLLBACK BLOQUEADO: Existen ' || v_en_flujo || ' catalogos en flujo gobernado. Respalde o migre antes de revertir.');
    END IF;

    SELECT COUNT(*)
      INTO v_multiversion
      FROM (
          SELECT CAT_CODIGO
            FROM RL_MR_CATALOGOS
           GROUP BY CAT_CODIGO
          HAVING COUNT(*) > 1
      );

    IF v_multiversion > 0 THEN
        RAISE_APPLICATION_ERROR(-20742, 'ROLLBACK BLOQUEADO: Existen codigos fisicos CAT_CODIGO con multiples filas; no se puede restaurar UQ_RL_MR_CAT_COD sin perdida de historial.');
    END IF;

    SELECT COUNT(*)
      INTO v_ux_activo
      FROM USER_INDEXES
     WHERE TABLE_NAME = 'RL_MR_CATALOGOS'
       AND INDEX_NAME = 'UX_RL_MR_CAT_COD_ACTIVO';

    IF v_ux_activo = 1 THEN
        EXECUTE IMMEDIATE 'DROP INDEX UX_RL_MR_CAT_COD_ACTIVO';
    END IF;

    FOR con_rec IN (
        SELECT CONSTRAINT_NAME
          FROM USER_CONSTRAINTS
         WHERE TABLE_NAME = 'RL_MR_CATALOGOS'
           AND CONSTRAINT_NAME IN ('UQ_RL_MR_CAT_COD_VER', 'CK_RL_MR_CAT_VER', 'CK_RL_MR_CAT_ESTADO')
    ) LOOP
        EXECUTE IMMEDIATE 'ALTER TABLE RL_MR_CATALOGOS DROP CONSTRAINT ' || con_rec.CONSTRAINT_NAME;
    END LOOP;

    EXECUTE IMMEDIATE 'ALTER TABLE RL_MR_CATALOGOS DROP (
        CAT_VERSION, CAT_ESTADO, CAT_HASH, CAT_ROL_SEMANTICO,
        CAT_CREADOR_ID, CAT_APROBADOR_ID, CAT_FECHA_APROBACION, CAT_COMENTARIO_APROBACION
    )';

    SELECT COUNT(*)
      INTO v_uq_cod
      FROM USER_CONSTRAINTS
     WHERE TABLE_NAME = 'RL_MR_CATALOGOS'
       AND CONSTRAINT_NAME = 'UQ_RL_MR_CAT_COD';

    IF v_uq_cod = 0 THEN
        EXECUTE IMMEDIATE 'ALTER TABLE RL_MR_CATALOGOS ADD CONSTRAINT UQ_RL_MR_CAT_COD UNIQUE (CAT_CODIGO)';
    END IF;

    DBMS_OUTPUT.PUT_LINE('ROLLBACK_CATALOGOS_GOBERNANZA=COMPLETED');
END;
/
