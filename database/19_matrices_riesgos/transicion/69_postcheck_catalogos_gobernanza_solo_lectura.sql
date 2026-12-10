-- ============================================================================
-- PROPUESTA DBA (SOLO LECTURA) - POSTCHECK GOBERNANZA DE CATALOGOS (ORACLE 11g)
-- Issue #65 - Nivel 5 (N5-CAT-GESTOR)
-- NO modifica datos ni estructura. Falla cerrado mediante RAISE_APPLICATION_ERROR.
-- ============================================================================
SET SERVEROUTPUT ON
WHENEVER SQLERROR EXIT SQL.SQLCODE

DECLARE
    v_gov_cols       NUMBER := 0;
    v_uq_cols        NUMBER := 0;
    v_ck_count       NUMBER := 0;
    v_ux_activo      NUMBER := 0;
    v_ux_expr        NUMBER := 0;
    v_ux_expr_text   VARCHAR2(4000);
    v_ux_norm        VARCHAR2(4000);
    v_ck_ver_cond    VARCHAR2(4000);
    v_ck_est_cond    VARCHAR2(4000);
    v_ck_ver_norm    VARCHAR2(4000);
    v_ck_est_norm    VARCHAR2(4000);
    v_invalid_state  NUMBER := 0;
    v_dup_activos    NUMBER := 0;
    v_sin_revision   NUMBER := 0;
    v_mismatch_ver   NUMBER := 0;
    v_mismatch_hash  NUMBER := 0;
    v_mismatch_cod   NUMBER := 0;
    v_mismatch_nom   NUMBER := 0;
    v_mismatch_rol   NUMBER := 0;
    v_total_activos  NUMBER := 0;
    v_json_text      VARCHAR2(32767);
    v_pos            PLS_INTEGER;
    v_end            PLS_INTEGER;
    v_nom_snap       VARCHAR2(400);
    v_rol_snap       VARCHAR2(80);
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

    -- Validar UQ_RL_MR_CAT_COD_VER por definicion (tipo U, habilitada, columnas exactas CAT_CODIGO + CAT_VERSION)
    SELECT COUNT(*)
      INTO v_uq_cols
      FROM USER_CONSTRAINTS c
      JOIN USER_CONS_COLUMNS cc ON cc.CONSTRAINT_NAME = c.CONSTRAINT_NAME AND cc.TABLE_NAME = c.TABLE_NAME
     WHERE c.TABLE_NAME = 'RL_MR_CATALOGOS'
       AND c.CONSTRAINT_NAME = 'UQ_RL_MR_CAT_COD_VER'
       AND c.CONSTRAINT_TYPE = 'U'
       AND c.STATUS = 'ENABLED'
       AND ((cc.POSITION = 1 AND cc.COLUMN_NAME = 'CAT_CODIGO')
         OR (cc.POSITION = 2 AND cc.COLUMN_NAME = 'CAT_VERSION'));

    SELECT COUNT(*)
      INTO v_ck_count
      FROM USER_CONSTRAINTS
     WHERE TABLE_NAME = 'RL_MR_CATALOGOS'
       AND CONSTRAINT_NAME IN ('CK_RL_MR_CAT_VER', 'CK_RL_MR_CAT_ESTADO')
       AND CONSTRAINT_TYPE = 'C'
       AND STATUS = 'ENABLED';

    IF v_uq_cols <> 2 OR v_ck_count <> 2 THEN
        RAISE_APPLICATION_ERROR(-20721, 'POSTCHECK FALLIDO: Restricciones de gobernanza incompletas por definicion (UQ cols=' || v_uq_cols || '/2, CK=' || v_ck_count || '/2).');
    END IF;

    -- Validar contenido real de SEARCH_CONDITION en CK_RL_MR_CAT_VER y CK_RL_MR_CAT_ESTADO
    SELECT SEARCH_CONDITION
      INTO v_ck_ver_cond
      FROM USER_CONSTRAINTS
     WHERE TABLE_NAME = 'RL_MR_CATALOGOS'
       AND CONSTRAINT_NAME = 'CK_RL_MR_CAT_VER'
       AND CONSTRAINT_TYPE = 'C'
       AND STATUS = 'ENABLED';

    SELECT SEARCH_CONDITION
      INTO v_ck_est_cond
      FROM USER_CONSTRAINTS
     WHERE TABLE_NAME = 'RL_MR_CATALOGOS'
       AND CONSTRAINT_NAME = 'CK_RL_MR_CAT_ESTADO'
       AND CONSTRAINT_TYPE = 'C'
       AND STATUS = 'ENABLED';

    v_ck_ver_norm := REGEXP_REPLACE(UPPER(REPLACE(v_ck_ver_cond, '"', '')), '\s+', '');
    v_ck_est_norm := REGEXP_REPLACE(UPPER(REPLACE(v_ck_est_cond, '"', '')), '\s+', '');

    IF INSTR(v_ck_ver_norm, 'CAT_VERSION>0') = 0 AND INSTR(v_ck_ver_norm, 'CAT_VERSION>=1') = 0 THEN
        RAISE_APPLICATION_ERROR(-20721, 'POSTCHECK FALLIDO: CK_RL_MR_CAT_VER no valida CAT_VERSION > 0.');
    END IF;

    IF INSTR(v_ck_est_norm, 'CAT_ESTADO') = 0
       OR INSTR(v_ck_est_norm, '''DRAFT''') = 0
       OR INSTR(v_ck_est_norm, '''IN_REVIEW''') = 0
       OR INSTR(v_ck_est_norm, '''APPROVED''') = 0
       OR INSTR(v_ck_est_norm, '''REJECTED''') = 0
       OR INSTR(v_ck_est_norm, '''RETIRED''') = 0
       OR INSTR(v_ck_est_norm, '''LEGACY_REVIEW''') = 0 THEN
        RAISE_APPLICATION_ERROR(-20721, 'POSTCHECK FALLIDO: CK_RL_MR_CAT_ESTADO no contiene el conjunto exacto de 6 estados gobernados.');
    END IF;

    -- Validar indice unico funcional UX_RL_MR_CAT_COD_ACTIVO por unicidad y expresion real
    SELECT COUNT(*)
      INTO v_ux_activo
      FROM USER_INDEXES
     WHERE TABLE_NAME = 'RL_MR_CATALOGOS'
       AND INDEX_NAME = 'UX_RL_MR_CAT_COD_ACTIVO'
       AND UNIQUENESS = 'UNIQUE'
       AND STATUS = 'VALID';

    SELECT COUNT(*)
      INTO v_ux_expr
      FROM USER_IND_EXPRESSIONS
     WHERE TABLE_NAME = 'RL_MR_CATALOGOS'
       AND INDEX_NAME = 'UX_RL_MR_CAT_COD_ACTIVO';

    IF v_ux_activo <> 1 OR v_ux_expr <> 1 THEN
        RAISE_APPLICATION_ERROR(-20722, 'POSTCHECK FALLIDO: Indice unico funcional UX_RL_MR_CAT_COD_ACTIVO ausente, no unico o invalido.');
    END IF;

    SELECT COLUMN_EXPRESSION
      INTO v_ux_expr_text
      FROM USER_IND_EXPRESSIONS
     WHERE TABLE_NAME = 'RL_MR_CATALOGOS'
       AND INDEX_NAME = 'UX_RL_MR_CAT_COD_ACTIVO'
       AND COLUMN_POSITION = 1;

    v_ux_norm := REGEXP_REPLACE(UPPER(REPLACE(v_ux_expr_text, '"', '')), '\s+', '');
    IF INSTR(v_ux_norm, 'CASEWHENCAT_ACTIVO=1THENUPPER(TRIM(CAT_CODIGO))') = 0 THEN
        RAISE_APPLICATION_ERROR(-20722, 'POSTCHECK FALLIDO: La expresion funcional de UX_RL_MR_CAT_COD_ACTIVO no corresponde al contrato canonico.');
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

    -- Concordancia integral maestro <-> ultima revision persistida (version, hash, nombre y rol)
    FOR rec IN (
        SELECT c.CAT_ID,
               c.CAT_CODIGO,
               c.CAT_NOMBRE,
               c.CAT_VERSION,
               c.CAT_HASH,
               c.CAT_ROL_SEMANTICO,
               r.CREV_VERSION,
               r.CREV_HASH,
               r.CREV_SNAPSHOT_JSON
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
        v_json_text := DBMS_LOB.SUBSTR(rec.CREV_SNAPSHOT_JSON, 32767, 1);
        IF INSTR(UPPER(v_json_text), '"CODIGO":"' || UPPER(TRIM(rec.CAT_CODIGO)) || '"') = 0 THEN
            v_mismatch_cod := v_mismatch_cod + 1;
        END IF;

        v_nom_snap := NULL;
        v_pos := INSTR(v_json_text, '"nombre":"');
        IF v_pos > 0 THEN
            v_pos := v_pos + LENGTH('"nombre":"');
            v_end := INSTR(v_json_text, '"', v_pos);
            IF v_end > v_pos THEN
                v_nom_snap := SUBSTR(v_json_text, v_pos, v_end - v_pos);
            END IF;
        END IF;
        IF v_nom_snap IS NULL OR (INSTR(v_nom_snap, '\u') = 0 AND v_nom_snap <> rec.CAT_NOMBRE) THEN
            v_mismatch_nom := v_mismatch_nom + 1;
        END IF;

        v_rol_snap := NULL;
        v_pos := INSTR(v_json_text, '"rolSemantico":"');
        IF v_pos > 0 THEN
            v_pos := v_pos + LENGTH('"rolSemantico":"');
            v_end := INSTR(v_json_text, '"', v_pos);
            IF v_end > v_pos THEN
                v_rol_snap := UPPER(TRIM(SUBSTR(v_json_text, v_pos, v_end - v_pos)));
            END IF;
        END IF;
        IF v_rol_snap IS NOT NULL AND (rec.CAT_ROL_SEMANTICO IS NULL OR UPPER(TRIM(rec.CAT_ROL_SEMANTICO)) <> v_rol_snap) THEN
            v_mismatch_rol := v_mismatch_rol + 1;
        END IF;
    END LOOP;

    IF v_mismatch_ver > 0 OR v_mismatch_hash > 0 OR v_mismatch_cod > 0 OR v_mismatch_nom > 0 OR v_mismatch_rol > 0 THEN
        RAISE_APPLICATION_ERROR(
            -20726,
            'POSTCHECK FALLIDO: Divergencia maestro/revision (version=' || v_mismatch_ver
            || ', hash=' || v_mismatch_hash
            || ', codigo=' || v_mismatch_cod
            || ', nombre=' || v_mismatch_nom
            || ', rol=' || v_mismatch_rol || ').'
        );
    END IF;

    SELECT COUNT(*)
      INTO v_total_activos
      FROM RL_MR_CATALOGOS
     WHERE CAT_ACTIVO = 1;

    DBMS_OUTPUT.PUT_LINE('POSTCHECK_CATALOGOS_GOBERNANZA=PASS');
    DBMS_OUTPUT.PUT_LINE('CATALOGOS_ACTIVOS_VERIFICADOS=' || v_total_activos);
END;
/
