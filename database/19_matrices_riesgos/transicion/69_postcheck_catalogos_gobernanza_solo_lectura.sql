-- ============================================================================
-- PROPUESTA DBA (SOLO LECTURA) - POSTCHECK ESTRUCTURAL GOBERNANZA (ORACLE 11g)
-- Issue #65 - Nivel 5 (N5-CAT-GESTOR)
-- NO altera datos ni estructura. Falla cerrado mediante RAISE_APPLICATION_ERROR.
-- NOTA: Este script verifica el contrato estructural SQL (columnas, tipos,
-- restricciones, indice funcional y concordancia de cabecera/revision). Debe
-- ejecutarse conjuntamente con CatalogGovernancePostcheckValidator.VerifyAsync
-- para validacion autoritativa de JSON/CLOB completo, Unicode, SHA-256 y
-- elementos activos.
-- ============================================================================
SET SERVEROUTPUT ON
WHENEVER SQLERROR EXIT SQL.SQLCODE

DECLARE
    v_gov_cols       NUMBER := 0;
    v_uq_old         NUMBER := 0;
    v_uq_total_cols  NUMBER := 0;
    v_uq_match_cols  NUMBER := 0;
    v_ck_count       NUMBER := 0;
    v_ux_activo      NUMBER := 0;
    v_ux_cols        NUMBER := 0;
    v_ux_expr        NUMBER := 0;
    v_ux_expr_text   VARCHAR2(4000);
    v_ux_norm        VARCHAR2(4000);
    v_ux_valid       BOOLEAN := FALSE;
    v_ck_ver_cond    VARCHAR2(4000);
    v_ck_est_cond    VARCHAR2(4000);
    v_ck_ver_norm    VARCHAR2(4000);
    v_ck_est_norm    VARCHAR2(4000);
    v_ck_est_body    VARCHAR2(4000);
    v_ck_est_rem     VARCHAR2(4000);
    v_comma_count    PLS_INTEGER := 0;
    v_invalid_state  NUMBER := 0;
    v_dup_activos    NUMBER := 0;
    v_sin_revision   NUMBER := 0;
    v_mismatch_ver   NUMBER := 0;
    v_mismatch_hash  NUMBER := 0;
    v_empty_snap     NUMBER := 0;
    v_total_activos  NUMBER := 0;
BEGIN
    -- 1. Validar 8 columnas de gobernanza con tipos compatibles
    SELECT COUNT(DISTINCT COLUMN_NAME)
      INTO v_gov_cols
      FROM USER_TAB_COLUMNS
     WHERE TABLE_NAME = 'RL_MR_CATALOGOS'
       AND (
           (COLUMN_NAME = 'CAT_VERSION' AND DATA_TYPE = 'NUMBER')
        OR (COLUMN_NAME = 'CAT_ESTADO' AND DATA_TYPE = 'VARCHAR2')
        OR (COLUMN_NAME = 'CAT_HASH' AND DATA_TYPE = 'VARCHAR2')
        OR (COLUMN_NAME = 'CAT_ROL_SEMANTICO' AND DATA_TYPE = 'VARCHAR2')
        OR (COLUMN_NAME = 'CAT_CREADOR_ID' AND DATA_TYPE = 'NUMBER')
        OR (COLUMN_NAME = 'CAT_APROBADOR_ID' AND DATA_TYPE = 'NUMBER')
        OR (COLUMN_NAME = 'CAT_FECHA_APROBACION' AND (DATA_TYPE = 'DATE' OR DATA_TYPE LIKE 'TIMESTAMP%'))
        OR (COLUMN_NAME = 'CAT_COMENTARIO_APROBACION' AND DATA_TYPE = 'VARCHAR2')
       );

    IF v_gov_cols <> 8 THEN
        RAISE_APPLICATION_ERROR(-20720, 'POSTCHECK FALLIDO: Se esperaban 8 columnas de gobernanza con tipo compatible y se encontraron ' || v_gov_cols || '.');
    END IF;

    -- 2. Validar sustitucion de UQ_RL_MR_CAT_COD y definicion exacta de UQ_RL_MR_CAT_COD_VER (solo 2 columnas)
    SELECT COUNT(*)
      INTO v_uq_old
      FROM USER_CONSTRAINTS
     WHERE TABLE_NAME = 'RL_MR_CATALOGOS'
       AND CONSTRAINT_NAME = 'UQ_RL_MR_CAT_COD';

    IF v_uq_old <> 0 THEN
        RAISE_APPLICATION_ERROR(-20721, 'POSTCHECK FALLIDO: La restriccion previa UQ_RL_MR_CAT_COD no fue sustituida.');
    END IF;

    SELECT COUNT(*)
      INTO v_uq_total_cols
      FROM USER_CONSTRAINTS c
      JOIN USER_CONS_COLUMNS cc ON cc.CONSTRAINT_NAME = c.CONSTRAINT_NAME AND cc.TABLE_NAME = c.TABLE_NAME
     WHERE c.TABLE_NAME = 'RL_MR_CATALOGOS'
       AND c.CONSTRAINT_NAME = 'UQ_RL_MR_CAT_COD_VER'
       AND c.CONSTRAINT_TYPE = 'U'
       AND c.STATUS = 'ENABLED'
       AND c.VALIDATED = 'VALIDATED';

    SELECT COUNT(*)
      INTO v_uq_match_cols
      FROM USER_CONSTRAINTS c
      JOIN USER_CONS_COLUMNS cc ON cc.CONSTRAINT_NAME = c.CONSTRAINT_NAME AND cc.TABLE_NAME = c.TABLE_NAME
     WHERE c.TABLE_NAME = 'RL_MR_CATALOGOS'
       AND c.CONSTRAINT_NAME = 'UQ_RL_MR_CAT_COD_VER'
       AND c.CONSTRAINT_TYPE = 'U'
       AND c.STATUS = 'ENABLED'
       AND c.VALIDATED = 'VALIDATED'
       AND ((cc.POSITION = 1 AND cc.COLUMN_NAME = 'CAT_CODIGO')
         OR (cc.POSITION = 2 AND cc.COLUMN_NAME = 'CAT_VERSION'));

    SELECT COUNT(*)
      INTO v_ck_count
      FROM USER_CONSTRAINTS
     WHERE TABLE_NAME = 'RL_MR_CATALOGOS'
       AND CONSTRAINT_NAME IN ('CK_RL_MR_CAT_VER', 'CK_RL_MR_CAT_ESTADO')
       AND CONSTRAINT_TYPE = 'C'
       AND STATUS = 'ENABLED'
       AND VALIDATED = 'VALIDATED';

    IF v_uq_total_cols <> 2 OR v_uq_match_cols <> 2 OR v_ck_count <> 2 THEN
        RAISE_APPLICATION_ERROR(-20721, 'POSTCHECK FALLIDO: Restricciones de gobernanza incompletas o con columnas extra (UQ total=' || v_uq_total_cols || ', match=' || v_uq_match_cols || '/2, CK=' || v_ck_count || '/2).');
    END IF;

    -- 3. Validar contenido exacto de SEARCH_CONDITION (prohibir condiciones permisivas o estados extra)
    SELECT SEARCH_CONDITION
      INTO v_ck_ver_cond
      FROM USER_CONSTRAINTS
     WHERE TABLE_NAME = 'RL_MR_CATALOGOS'
       AND CONSTRAINT_NAME = 'CK_RL_MR_CAT_VER'
       AND CONSTRAINT_TYPE = 'C'
       AND STATUS = 'ENABLED'
       AND VALIDATED = 'VALIDATED';

    SELECT SEARCH_CONDITION
      INTO v_ck_est_cond
      FROM USER_CONSTRAINTS
     WHERE TABLE_NAME = 'RL_MR_CATALOGOS'
       AND CONSTRAINT_NAME = 'CK_RL_MR_CAT_ESTADO'
       AND CONSTRAINT_TYPE = 'C'
       AND STATUS = 'ENABLED'
       AND VALIDATED = 'VALIDATED';

    v_ck_ver_norm := REGEXP_REPLACE(UPPER(REPLACE(v_ck_ver_cond, '"', '')), '\s+', '');
    IF v_ck_ver_norm NOT IN ('CAT_VERSION>0', '(CAT_VERSION>0)', 'CAT_VERSION>=1', '(CAT_VERSION>=1)') THEN
        RAISE_APPLICATION_ERROR(-20721, 'POSTCHECK FALLIDO: CK_RL_MR_CAT_VER no corresponde al dominio estricto CAT_VERSION > 0 (' || v_ck_ver_cond || ').');
    END IF;

    v_ck_est_norm := REGEXP_REPLACE(UPPER(REPLACE(v_ck_est_cond, '"', '')), '\s+', '');
    IF SUBSTR(v_ck_est_norm, 1, 1) = '(' AND SUBSTR(v_ck_est_norm, LENGTH(v_ck_est_norm), 1) = ')' THEN
        v_ck_est_norm := SUBSTR(v_ck_est_norm, 2, LENGTH(v_ck_est_norm) - 2);
    END IF;
    IF SUBSTR(v_ck_est_norm, 1, LENGTH('CAT_ESTADOIN(')) <> 'CAT_ESTADOIN('
       OR SUBSTR(v_ck_est_norm, LENGTH(v_ck_est_norm), 1) <> ')' THEN
        RAISE_APPLICATION_ERROR(-20721, 'POSTCHECK FALLIDO: CK_RL_MR_CAT_ESTADO contiene condiciones adicionales o forma no canonica (' || v_ck_est_cond || ').');
    END IF;
    v_ck_est_body := SUBSTR(v_ck_est_norm, LENGTH('CAT_ESTADOIN(') + 1, LENGTH(v_ck_est_norm) - LENGTH('CAT_ESTADOIN(') - 1);
    v_comma_count := NVL(LENGTH(v_ck_est_body) - LENGTH(REPLACE(v_ck_est_body, ',', '')), 0);
    v_ck_est_rem := ',' || v_ck_est_body || ',';
    v_ck_est_rem := REGEXP_REPLACE(v_ck_est_rem, ',''DRAFT'',', ',', 1, 1);
    v_ck_est_rem := REGEXP_REPLACE(v_ck_est_rem, ',''IN_REVIEW'',', ',', 1, 1);
    v_ck_est_rem := REGEXP_REPLACE(v_ck_est_rem, ',''APPROVED'',', ',', 1, 1);
    v_ck_est_rem := REGEXP_REPLACE(v_ck_est_rem, ',''REJECTED'',', ',', 1, 1);
    v_ck_est_rem := REGEXP_REPLACE(v_ck_est_rem, ',''RETIRED'',', ',', 1, 1);
    v_ck_est_rem := REGEXP_REPLACE(v_ck_est_rem, ',''LEGACY_REVIEW'',', ',', 1, 1);
    IF INSTR(v_ck_est_body, '(') > 0
       OR INSTR(v_ck_est_body, ')') > 0
       OR v_comma_count <> 5
       OR v_ck_est_rem <> ',' THEN
        RAISE_APPLICATION_ERROR(-20721, 'POSTCHECK FALLIDO: CK_RL_MR_CAT_ESTADO no corresponde al conjunto exacto de 6 estados gobernados (' || v_ck_est_cond || ').');
    END IF;

    -- 4. Validar indice unico funcional UX_RL_MR_CAT_COD_ACTIVO (1 componente, UNIQUE, VALID, expresion canonica estricta)
    SELECT COUNT(*)
      INTO v_ux_activo
      FROM USER_INDEXES
     WHERE TABLE_NAME = 'RL_MR_CATALOGOS'
       AND INDEX_NAME = 'UX_RL_MR_CAT_COD_ACTIVO'
       AND UNIQUENESS = 'UNIQUE'
       AND STATUS = 'VALID'
       AND INDEX_TYPE = 'FUNCTION-BASED NORMAL';

    SELECT COUNT(*)
      INTO v_ux_cols
      FROM USER_IND_COLUMNS
     WHERE TABLE_NAME = 'RL_MR_CATALOGOS'
       AND INDEX_NAME = 'UX_RL_MR_CAT_COD_ACTIVO';

    SELECT COUNT(*)
      INTO v_ux_expr
      FROM USER_IND_EXPRESSIONS
     WHERE TABLE_NAME = 'RL_MR_CATALOGOS'
       AND INDEX_NAME = 'UX_RL_MR_CAT_COD_ACTIVO';

    IF v_ux_activo <> 1 OR v_ux_cols <> 1 OR v_ux_expr <> 1 THEN
        RAISE_APPLICATION_ERROR(-20722, 'POSTCHECK FALLIDO: Indice unico funcional UX_RL_MR_CAT_COD_ACTIVO ausente, no unico, invalido o con componentes extra (idx=' || v_ux_activo || ', cols=' || v_ux_cols || ', expr=' || v_ux_expr || ').');
    END IF;

    SELECT COLUMN_EXPRESSION
      INTO v_ux_expr_text
      FROM USER_IND_EXPRESSIONS
     WHERE TABLE_NAME = 'RL_MR_CATALOGOS'
       AND INDEX_NAME = 'UX_RL_MR_CAT_COD_ACTIVO'
       AND COLUMN_POSITION = 1;

    DBMS_OUTPUT.PUT_LINE('UX_EXPRESION_FISICA=' || v_ux_expr_text);

    -- Normalizacion sintactica estricta: comillas de identificador, mayusculas y espacios alrededor de delimitadores
    v_ux_norm := TRIM(REGEXP_REPLACE(UPPER(REPLACE(v_ux_expr_text, '"', '')), '\s+', ' '));
    v_ux_norm := REGEXP_REPLACE(v_ux_norm, '\s*=\s*', '=');
    v_ux_norm := REGEXP_REPLACE(v_ux_norm, '\(\s+', '(');
    v_ux_norm := REGEXP_REPLACE(v_ux_norm, '\s+\)', ')');
    -- Aceptar solo las formas canonicas equivalentes que Oracle genera para
    -- CASE WHEN CAT_ACTIVO = 1 THEN UPPER(TRIM(CAT_CODIGO)) ELSE NULL END
    v_ux_norm := REPLACE(v_ux_norm, 'TRIM(BOTH '' '' FROM CAT_CODIGO)', 'TRIM(CAT_CODIGO)');
    v_ux_norm := REPLACE(v_ux_norm, 'TRIM(BOTH FROM CAT_CODIGO)', 'TRIM(CAT_CODIGO)');
    v_ux_norm := REPLACE(v_ux_norm, 'WHEN (CAT_ACTIVO=1) THEN', 'WHEN CAT_ACTIVO=1 THEN');
    IF SUBSTR(v_ux_norm, 1, 1) = '(' AND SUBSTR(v_ux_norm, LENGTH(v_ux_norm), 1) = ')' THEN
        v_ux_norm := SUBSTR(v_ux_norm, 2, LENGTH(v_ux_norm) - 2);
    END IF;

    IF v_ux_norm IN (
        'CASE WHEN CAT_ACTIVO=1 THEN UPPER(TRIM(CAT_CODIGO)) ELSE NULL END',
        'CASE WHEN CAT_ACTIVO=1 THEN UPPER(TRIM(CAT_CODIGO)) END',
        'CASE CAT_ACTIVO WHEN 1 THEN UPPER(TRIM(CAT_CODIGO)) ELSE NULL END',
        'CASE CAT_ACTIVO WHEN 1 THEN UPPER(TRIM(CAT_CODIGO)) END'
    ) THEN
        v_ux_valid := TRUE;
    END IF;

    IF NOT v_ux_valid THEN
        RAISE_APPLICATION_ERROR(-20722, 'POSTCHECK FALLIDO: La expresion funcional de UX_RL_MR_CAT_COD_ACTIVO no corresponde al contrato canonico. Expresion fisica=[' || v_ux_expr_text || '].');
    END IF;

    -- 5. Invariantes de datos y concordancia estructural maestro <-> ultima revision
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

    FOR rec IN (
        SELECT c.CAT_VERSION,
               c.CAT_HASH,
               r.CREV_VERSION,
               r.CREV_HASH,
               DBMS_LOB.GETLENGTH(r.CREV_SNAPSHOT_JSON) AS SNAP_LEN
          FROM RL_MR_CATALOGOS c
          JOIN (
              SELECT CREV_CATALOGO_ID,
                     CREV_VERSION,
                     CREV_HASH,
                     CREV_SNAPSHOT_JSON,
                     ROW_NUMBER() OVER (PARTITION BY CREV_CATALOGO_ID ORDER BY CREV_VERSION DESC) AS RN
                FROM RL_MR_CATALOGOS_REVISIONES
          ) r ON r.CREV_CATALOGO_ID = c.CAT_ID AND r.RN = 1
         WHERE c.CAT_ACTIVO = 1
    ) LOOP
        IF rec.CAT_VERSION <> rec.CREV_VERSION THEN
            v_mismatch_ver := v_mismatch_ver + 1;
        END IF;
        IF rec.CAT_HASH IS NULL OR LOWER(TRIM(rec.CAT_HASH)) <> LOWER(TRIM(rec.CREV_HASH)) THEN
            v_mismatch_hash := v_mismatch_hash + 1;
        END IF;
        IF rec.SNAP_LEN IS NULL OR rec.SNAP_LEN < 2 THEN
            v_empty_snap := v_empty_snap + 1;
        END IF;
    END LOOP;

    IF v_mismatch_ver > 0 OR v_mismatch_hash > 0 OR v_empty_snap > 0 THEN
        RAISE_APPLICATION_ERROR(
            -20726,
            'POSTCHECK FALLIDO: Divergencia estructural maestro/revision (version=' || v_mismatch_ver
            || ', hash=' || v_mismatch_hash
            || ', snapshot_vacio=' || v_empty_snap || ').'
        );
    END IF;

    SELECT COUNT(*)
      INTO v_total_activos
      FROM RL_MR_CATALOGOS
     WHERE CAT_ACTIVO = 1;

    DBMS_OUTPUT.PUT_LINE('POSTCHECK_ESTRUCTURAL_SQL_69=PASS');
    DBMS_OUTPUT.PUT_LINE('REQUIERE_VALIDADOR_AUTORITATIVO_JSON_SHA256=dotnet run --project tools/MatricesRiesgosMigrator -- --verify-catalog-governance-postcheck');
    DBMS_OUTPUT.PUT_LINE('CATALOGOS_ACTIVOS_VERIFICADOS=' || v_total_activos);
END;
/
