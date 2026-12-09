-- Issue #65 (Nivel 5 - P28): Propuesta de materializacion controlada de los 4 catalogos
-- canonicos de calculo (CAT_NIVEL_RIESGO, CAT_EFECTIVIDAD_ESCALA, CAT_EFECTIVIDAD_NIVEL,
-- CAT_EFECTIVIDAD_PORCENTAJE; 27 elementos totales) en esquema institucional BasePersisted.
--
-- USO RESERVADO EXCLUSIVAMENTE A JAVIER / DBA AUTORIZADO PREVIA APROBACION DE CHAT.
-- NUNCA incluido por maestros de instalacion. NO agrega las 8 columnas de gobernanza.
-- NO modifica MP01 ni los 11 catalogos de captura existentes.
-- La elegibilidad funcional como dependencias de calculo se certifica exclusivamente
-- mediante los contratos del backend (CalculoConfiguracionController/Service/Repository).
--
-- Ejecucion sugerida (SQL*Plus bajo esquema RIESGO_LAVADO):
--   @66_materializar_catalogos_calculo_p28_basepersisted.sql <USR_ID_AUTORIZADO>
WHENEVER SQLERROR EXIT SQL.SQLCODE ROLLBACK
WHENEVER OSERROR EXIT FAILURE
SET ECHO OFF
SET VERIFY OFF
SET DEFINE ON
SET SERVEROUTPUT ON SIZE UNLIMITED

DEFINE p_actor_usr_id = '&1'

DECLARE
  v_actor_id        NUMBER := TO_NUMBER(TRIM('&p_actor_usr_id'));
  v_actor_email     VARCHAR2(255);
  v_actor_active    NUMBER := 0;
  v_actor_role      VARCHAR2(100);
  v_role_active     NUMBER := 0;
  v_actor_mod_ok    NUMBER := 0;

  v_base_cols       NUMBER := 0;
  v_rev_cols        NUMBER := 0;
  v_gov_cols        NUMBER := 0;
  v_ele_cols        NUMBER := 0;
  v_aud_cols        NUMBER := 0;
  v_usr_cols        NUMBER := 0;
  v_rol_cols        NUMBER := 0;
  v_mod_cols        NUMBER := 0;
  v_usm_cols        NUMBER := 0;
  v_seq_count       NUMBER := 0;

  v_pk_cat          NUMBER := 0;
  v_pk_ele          NUMBER := 0;
  v_fk_ele_cat      NUMBER := 0;
  v_pk_rev          NUMBER := 0;
  v_fk_rev_cat      NUMBER := 0;
  v_uq_rev_ver      NUMBER := 0;
  v_pk_aud          NUMBER := 0;
  v_ck_aud_accion   NUMBER := 0;

  v_dup_active      NUMBER := 0;
  v_missing_rev     NUMBER := 0;
  v_total_cat_ok    NUMBER := 0;
  v_total_ele_ok    NUMBER := 0;
  v_total_ele_inact NUMBER := 0;
  v_total_rev_ok    NUMBER := 0;
  v_aud_ok          NUMBER := 0;
  v_aud_reg_id      VARCHAR2(100);
  v_created_count   PLS_INTEGER := 0;

  TYPE t_num_tab IS TABLE OF NUMBER INDEX BY PLS_INTEGER;
  v_created_ids     t_num_tab;

  TYPE t_item_rec IS RECORD (
    codigo VARCHAR2(80),
    valor  VARCHAR2(200),
    orden  NUMBER
  );
  TYPE t_item_tab IS TABLE OF t_item_rec INDEX BY PLS_INTEGER;

  TYPE t_expected_cat_rec IS RECORD (
    codigo        VARCHAR2(80),
    nombre        VARCHAR2(200),
    snapshot_json CLOB,
    expected_hash VARCHAR2(64),
    item_count    NUMBER
  );
  TYPE t_expected_cat_tab IS TABLE OF t_expected_cat_rec INDEX BY PLS_INTEGER;
  v_expected_cats   t_expected_cat_tab;

  PROCEDURE register_expected_catalog(
    p_idx           PLS_INTEGER,
    p_code          VARCHAR2,
    p_name          VARCHAR2,
    p_snapshot_json CLOB,
    p_expected_hash VARCHAR2,
    p_item_count    NUMBER
  ) IS
  BEGIN
    v_expected_cats(p_idx).codigo        := p_code;
    v_expected_cats(p_idx).nombre        := p_name;
    v_expected_cats(p_idx).snapshot_json := p_snapshot_json;
    v_expected_cats(p_idx).expected_hash := LOWER(p_expected_hash);
    v_expected_cats(p_idx).item_count    := p_item_count;
  END;

  PROCEDURE ensure_calc_catalog(
    p_code          VARCHAR2,
    p_name          VARCHAR2,
    p_snapshot_json CLOB,
    p_expected_hash VARCHAR2,
    p_items         t_item_tab
  ) IS
    v_total_rows    NUMBER := 0;
    v_active_rows   NUMBER := 0;
    v_cat_id        NUMBER;
    v_existing_code VARCHAR2(80);
    v_existing_name VARCHAR2(200);
    v_rev_id        NUMBER;
    v_rev_version   NUMBER;
    v_rev_hash      VARCHAR2(64);
    v_rev_snapshot  CLOB;
    v_ele_count     NUMBER := 0;
    v_ele_inactive  NUMBER := 0;
    v_ele_mismatch  NUMBER := 0;
    v_ele_id        NUMBER;
    v_item_count    NUMBER := p_items.COUNT;
    v_item_code     VARCHAR2(80);
    v_item_val      VARCHAR2(200);
    v_item_ord      NUMBER;
    v_audit_payload CLOB;
  BEGIN
    SELECT COUNT(*), NVL(SUM(CASE WHEN CAT_ACTIVO = 1 THEN 1 ELSE 0 END), 0)
      INTO v_total_rows, v_active_rows
      FROM RL_MR_CATALOGOS
     WHERE UPPER(TRIM(CAT_CODIGO)) = UPPER(TRIM(p_code));

    IF v_active_rows > 1 THEN
      RAISE_APPLICATION_ERROR(-20681, 'Colision canonica activa detectada para ' || p_code || '; abortado sin modificar.');
    END IF;

    IF v_total_rows > 0 AND v_active_rows = 0 THEN
      RAISE_APPLICATION_ERROR(-20682, 'El codigo canonico ' || p_code || ' existe inactivo/retirado; no se reactiva ni duplica.');
    END IF;

    IF v_active_rows = 1 THEN
      SELECT CAT_ID, CAT_CODIGO, CAT_NOMBRE
        INTO v_cat_id, v_existing_code, v_existing_name
        FROM RL_MR_CATALOGOS
       WHERE UPPER(TRIM(CAT_CODIGO)) = UPPER(TRIM(p_code))
         AND CAT_ACTIVO = 1;

      IF v_existing_code IS NULL OR v_existing_code <> p_code THEN
        RAISE_APPLICATION_ERROR(-20687, 'Identidad fisica divergente en catalogo existente (' || NVL(v_existing_code, '<NULL>') || ' vs ' || p_code || '); no se sobrescribe.');
      END IF;

      IF v_existing_name IS NULL OR v_existing_name <> p_name THEN
        RAISE_APPLICATION_ERROR(-20687, 'Nombre fisico divergente en catalogo existente ' || p_code || ' (' || NVL(v_existing_name, '<NULL>') || ' vs ' || p_name || '); no se sobrescribe.');
      END IF;

      SELECT NVL(SUM(CASE WHEN ELE_ACTIVO = 1 THEN 1 ELSE 0 END), 0),
             NVL(SUM(CASE WHEN ELE_ACTIVO <> 1 THEN 1 ELSE 0 END), 0)
        INTO v_ele_count, v_ele_inactive
        FROM RL_MR_ELEMENTOS_CATALOGO
       WHERE ELE_CATALOGO_ID = v_cat_id;

      IF v_ele_count <> v_item_count OR v_ele_inactive <> 0 THEN
        RAISE_APPLICATION_ERROR(-20683, 'Catalogo existente ' || p_code || ' difiere en elementos (activos=' || v_ele_count || '/' || v_item_count || ', inactivos=' || v_ele_inactive || '); no se sobrescribe.');
      END IF;

      FOR i IN 1 .. v_item_count LOOP
        v_item_code := p_items(i).codigo;
        v_item_val  := p_items(i).valor;
        v_item_ord  := p_items(i).orden;
        SELECT COUNT(*) INTO v_ele_mismatch
          FROM RL_MR_ELEMENTOS_CATALOGO
         WHERE ELE_CATALOGO_ID = v_cat_id
           AND ELE_ACTIVO = 1
           AND ELE_CODIGO = v_item_code
           AND ELE_VALOR = v_item_val
           AND ELE_ORDEN = v_item_ord;
        IF v_ele_mismatch <> 1 THEN
          RAISE_APPLICATION_ERROR(-20684, 'Elemento divergente en catalogo existente ' || p_code || ' (' || v_item_code || '); no se sobrescribe.');
        END IF;
      END LOOP;

      BEGIN
        SELECT r.CREV_ID, r.CREV_VERSION, r.CREV_HASH, r.CREV_SNAPSHOT_JSON
          INTO v_rev_id, v_rev_version, v_rev_hash, v_rev_snapshot
          FROM RL_MR_CATALOGOS_REVISIONES r
         WHERE r.CREV_CATALOGO_ID = v_cat_id
           AND r.CREV_VERSION = (
             SELECT MAX(r2.CREV_VERSION)
               FROM RL_MR_CATALOGOS_REVISIONES r2
              WHERE r2.CREV_CATALOGO_ID = v_cat_id
           );
      EXCEPTION
        WHEN NO_DATA_FOUND THEN
          RAISE_APPLICATION_ERROR(-20685, 'Catalogo existente ' || p_code || ' carece de revision persistida; requiere reconciliacion controlada.');
        WHEN TOO_MANY_ROWS THEN
          RAISE_APPLICATION_ERROR(-20685, 'Catalogo existente ' || p_code || ' presenta multiples ultimas revisiones; integridad comprometida.');
      END;

      IF v_rev_hash IS NULL OR LOWER(v_rev_hash) <> LOWER(p_expected_hash) THEN
        RAISE_APPLICATION_ERROR(-20686, 'Hash de ultima revision para ' || p_code || ' difiere del contrato canonico; no se sobrescribe.');
      END IF;

      IF NVL(DBMS_LOB.COMPARE(v_rev_snapshot, p_snapshot_json), -1) <> 0 THEN
        RAISE_APPLICATION_ERROR(-20688, 'Snapshot CLOB de ultima revision para ' || p_code || ' difiere del contrato canonico; no se sobrescribe.');
      END IF;

      DBMS_OUTPUT.PUT_LINE('ALREADY_APPLIED_CATALOG=' || p_code || ' CAT_ID=' || v_cat_id || ' REV_ID=' || v_rev_id || ' REV_VER=' || v_rev_version || ' ELEMENTS=' || v_ele_count || ' HASH=' || LOWER(v_rev_hash));
      RETURN;
    END IF;

    -- Creacion atomica en esquema BasePersisted (4 columnas base + elementos + revision + auditoria)
    SELECT SEQ_RL_MR_CATALOGOS.NEXTVAL INTO v_cat_id FROM DUAL;
    INSERT INTO RL_MR_CATALOGOS (CAT_ID, CAT_CODIGO, CAT_NOMBRE, CAT_ACTIVO)
    VALUES (v_cat_id, p_code, p_name, 1);

    FOR i IN 1 .. v_item_count LOOP
      v_item_code := p_items(i).codigo;
      v_item_val  := p_items(i).valor;
      v_item_ord  := p_items(i).orden;
      SELECT SEQ_RL_MR_ELEMENTOS.NEXTVAL INTO v_ele_id FROM DUAL;
      INSERT INTO RL_MR_ELEMENTOS_CATALOGO (ELE_ID, ELE_CATALOGO_ID, ELE_CODIGO, ELE_VALOR, ELE_ORDEN, ELE_ACTIVO)
      VALUES (v_ele_id, v_cat_id, v_item_code, v_item_val, v_item_ord, 1);
    END LOOP;

    SELECT SEQ_RL_MR_CAT_REVISIONES.NEXTVAL INTO v_rev_id FROM DUAL;
    INSERT INTO RL_MR_CATALOGOS_REVISIONES (CREV_ID, CREV_CATALOGO_ID, CREV_VERSION, CREV_HASH, CREV_SNAPSHOT_JSON, CREV_USR_ID)
    VALUES (v_rev_id, v_cat_id, 1, LOWER(p_expected_hash), p_snapshot_json, v_actor_id);

    v_audit_payload := TO_CLOB(
      '{"accionNegocio":"MATERIALIZAR_CATALOGO_CALCULO_P28","codigo":"' || p_code
      || '","catId":' || v_cat_id
      || ',"revisionId":' || v_rev_id
      || ',"version":1,"elementos":' || v_item_count
      || ',"hash":"' || LOWER(p_expected_hash) || '"}'
    );

    INSERT INTO RL_AUDITORIA (
      AUD_ID, AUD_TABLA, AUD_REGISTRO_ID, AUD_ACCION,
      AUD_DATOS_ANT, AUD_DATOS_NVO, AUD_USR_ID, AUD_USR_EMAIL,
      AUD_IP, AUD_FECHA, AUD_MODULO
    ) VALUES (
      SEQ_RL_AUDITORIA.NEXTVAL,
      'RL_MR_CATALOGOS',
      TO_CHAR(v_cat_id),
      'INSERT',
      NULL,
      v_audit_payload,
      v_actor_id,
      v_actor_email,
      'DBA_SCRIPT_66',
      SYSDATE,
      'MATRICES_RIESGOS'
    );

    v_created_count := v_created_count + 1;
    v_created_ids(v_created_count) := v_cat_id;

    DBMS_OUTPUT.PUT_LINE('MATERIALIZED_CATALOG=' || p_code || ' CAT_ID=' || v_cat_id || ' REV_ID=' || v_rev_id || ' ELEMENTS=' || v_item_count || ' HASH=' || LOWER(p_expected_hash));
  END;

  PROCEDURE run_materialization IS
    v_items t_item_tab;
    c_snap_nivel_riesgo CONSTANT CLOB := TO_CLOB('{"codigo":"CAT_NIVEL_RIESGO","nombre":"Nivel de Riesgo Canonico (1-9)","activo":true,"elementos":[{"codigo":"1","valor":"Riesgo no significativo","orden":1,"activo":true},{"codigo":"2","valor":"Riesgo no significativo","orden":2,"activo":true},{"codigo":"3","valor":"Riesgo bajo","orden":3,"activo":true},{"codigo":"4","valor":"Riesgo bajo","orden":4,"activo":true},{"codigo":"5","valor":"Riesgo Medio","orden":5,"activo":true},{"codigo":"6","valor":"Riesgo Alto","orden":6,"activo":true},{"codigo":"7","valor":"Riesgo Alto","orden":7,"activo":true},{"codigo":"8","valor":"Riesgo Intolerable","orden":8,"activo":true},{"codigo":"9","valor":"Riesgo Intolerable","orden":9,"activo":true}],"metadatosOriginales":{"rolSemantico":"CALCULO"}}');
    c_snap_efec_escala  CONSTANT CLOB := TO_CLOB('{"codigo":"CAT_EFECTIVIDAD_ESCALA","nombre":"Escala de Efectividad de Controles","activo":true,"elementos":[{"codigo":"Inexistente","valor":"Inexistente","orden":1,"activo":true},{"codigo":"Inefectivo","valor":"Inefectivo","orden":2,"activo":true},{"codigo":"Razonable","valor":"Razonable","orden":3,"activo":true},{"codigo":"Parcialmente Efectivo","valor":"Parcialmente Efectivo","orden":4,"activo":true},{"codigo":"Moderado","valor":"Moderado","orden":5,"activo":true},{"codigo":"Alta Efectividad","valor":"Alta Efectividad","orden":6,"activo":true}],"metadatosOriginales":{"rolSemantico":"CALCULO"}}');
    c_snap_efec_nivel   CONSTANT CLOB := TO_CLOB('{"codigo":"CAT_EFECTIVIDAD_NIVEL","nombre":"Nivel Numerico de Efectividad","activo":true,"elementos":[{"codigo":"Inexistente","valor":"0","orden":1,"activo":true},{"codigo":"Inefectivo","valor":"1","orden":2,"activo":true},{"codigo":"Razonable","valor":"2","orden":3,"activo":true},{"codigo":"Parcialmente Efectivo","valor":"3","orden":4,"activo":true},{"codigo":"Moderado","valor":"4","orden":5,"activo":true},{"codigo":"Alta Efectividad","valor":"5","orden":6,"activo":true}],"metadatosOriginales":{"rolSemantico":"CALCULO"}}');
    c_snap_efec_pct     CONSTANT CLOB := TO_CLOB('{"codigo":"CAT_EFECTIVIDAD_PORCENTAJE","nombre":"Porcentaje de Efectividad","activo":true,"elementos":[{"codigo":"Inexistente","valor":"0","orden":1,"activo":true},{"codigo":"Inefectivo","valor":"0","orden":2,"activo":true},{"codigo":"Razonable","valor":"0.3","orden":3,"activo":true},{"codigo":"Parcialmente Efectivo","valor":"0.5","orden":4,"activo":true},{"codigo":"Moderado","valor":"0.85","orden":5,"activo":true},{"codigo":"Alta Efectividad","valor":"0.9","orden":6,"activo":true}],"metadatosOriginales":{"rolSemantico":"CALCULO"}}');
  BEGIN
    -- 1. CAT_NIVEL_RIESGO (9 elementos)
    v_items.DELETE;
    v_items(1).codigo := '1'; v_items(1).valor := 'Riesgo no significativo'; v_items(1).orden := 1;
    v_items(2).codigo := '2'; v_items(2).valor := 'Riesgo no significativo'; v_items(2).orden := 2;
    v_items(3).codigo := '3'; v_items(3).valor := 'Riesgo bajo';             v_items(3).orden := 3;
    v_items(4).codigo := '4'; v_items(4).valor := 'Riesgo bajo';             v_items(4).orden := 4;
    v_items(5).codigo := '5'; v_items(5).valor := 'Riesgo Medio';            v_items(5).orden := 5;
    v_items(6).codigo := '6'; v_items(6).valor := 'Riesgo Alto';             v_items(6).orden := 6;
    v_items(7).codigo := '7'; v_items(7).valor := 'Riesgo Alto';             v_items(7).orden := 7;
    v_items(8).codigo := '8'; v_items(8).valor := 'Riesgo Intolerable';      v_items(8).orden := 8;
    v_items(9).codigo := '9'; v_items(9).valor := 'Riesgo Intolerable';      v_items(9).orden := 9;
    register_expected_catalog(1, 'CAT_NIVEL_RIESGO', 'Nivel de Riesgo Canonico (1-9)', c_snap_nivel_riesgo, '53e16a7f057fe9de26a7847dfce552c87920a3b08407f13d576634d1990d7797', 9);
    ensure_calc_catalog('CAT_NIVEL_RIESGO', 'Nivel de Riesgo Canonico (1-9)', c_snap_nivel_riesgo, '53e16a7f057fe9de26a7847dfce552c87920a3b08407f13d576634d1990d7797', v_items);

    -- 2. CAT_EFECTIVIDAD_ESCALA (6 elementos)
    v_items.DELETE;
    v_items(1).codigo := 'Inexistente';           v_items(1).valor := 'Inexistente';           v_items(1).orden := 1;
    v_items(2).codigo := 'Inefectivo';            v_items(2).valor := 'Inefectivo';            v_items(2).orden := 2;
    v_items(3).codigo := 'Razonable';             v_items(3).valor := 'Razonable';             v_items(3).orden := 3;
    v_items(4).codigo := 'Parcialmente Efectivo'; v_items(4).valor := 'Parcialmente Efectivo'; v_items(4).orden := 4;
    v_items(5).codigo := 'Moderado';              v_items(5).valor := 'Moderado';              v_items(5).orden := 5;
    v_items(6).codigo := 'Alta Efectividad';      v_items(6).valor := 'Alta Efectividad';      v_items(6).orden := 6;
    register_expected_catalog(2, 'CAT_EFECTIVIDAD_ESCALA', 'Escala de Efectividad de Controles', c_snap_efec_escala, 'f81b09a9d8cd9166233fb6e3e6aac40213800c81da94cc16f6cf6505496ede16', 6);
    ensure_calc_catalog('CAT_EFECTIVIDAD_ESCALA', 'Escala de Efectividad de Controles', c_snap_efec_escala, 'f81b09a9d8cd9166233fb6e3e6aac40213800c81da94cc16f6cf6505496ede16', v_items);

    -- 3. CAT_EFECTIVIDAD_NIVEL (6 elementos)
    v_items.DELETE;
    v_items(1).codigo := 'Inexistente';           v_items(1).valor := '0'; v_items(1).orden := 1;
    v_items(2).codigo := 'Inefectivo';            v_items(2).valor := '1'; v_items(2).orden := 2;
    v_items(3).codigo := 'Razonable';             v_items(3).valor := '2'; v_items(3).orden := 3;
    v_items(4).codigo := 'Parcialmente Efectivo'; v_items(4).valor := '3'; v_items(4).orden := 4;
    v_items(5).codigo := 'Moderado';              v_items(5).valor := '4'; v_items(5).orden := 5;
    v_items(6).codigo := 'Alta Efectividad';      v_items(6).valor := '5'; v_items(6).orden := 6;
    register_expected_catalog(3, 'CAT_EFECTIVIDAD_NIVEL', 'Nivel Numerico de Efectividad', c_snap_efec_nivel, '00e41e8ddbc92f50094ef0f289d6bf89038525dddfe3d75f579925ccbf392d95', 6);
    ensure_calc_catalog('CAT_EFECTIVIDAD_NIVEL', 'Nivel Numerico de Efectividad', c_snap_efec_nivel, '00e41e8ddbc92f50094ef0f289d6bf89038525dddfe3d75f579925ccbf392d95', v_items);

    -- 4. CAT_EFECTIVIDAD_PORCENTAJE (6 elementos)
    v_items.DELETE;
    v_items(1).codigo := 'Inexistente';           v_items(1).valor := '0';    v_items(1).orden := 1;
    v_items(2).codigo := 'Inefectivo';            v_items(2).valor := '0';    v_items(2).orden := 2;
    v_items(3).codigo := 'Razonable';             v_items(3).valor := '0.3';  v_items(3).orden := 3;
    v_items(4).codigo := 'Parcialmente Efectivo'; v_items(4).valor := '0.5';  v_items(4).orden := 4;
    v_items(5).codigo := 'Moderado';              v_items(5).valor := '0.85'; v_items(5).orden := 5;
    v_items(6).codigo := 'Alta Efectividad';      v_items(6).valor := '0.9';  v_items(6).orden := 6;
    register_expected_catalog(4, 'CAT_EFECTIVIDAD_PORCENTAJE', 'Porcentaje de Efectividad', c_snap_efec_pct, 'be7eea7c0db562c7e6b710222e1cdf7ec822ecb4674e7f3f72c3088a7adcc921', 6);
    ensure_calc_catalog('CAT_EFECTIVIDAD_PORCENTAJE', 'Porcentaje de Efectividad', c_snap_efec_pct, 'be7eea7c0db562c7e6b710222e1cdf7ec822ecb4674e7f3f72c3088a7adcc921', v_items);
  END;
BEGIN
  -- [PRECHECK 1] Estructura fisica exacta BasePersisted + columnas de auditoria e identidad/autorizacion + secuencias
  SELECT COUNT(DISTINCT COLUMN_NAME) INTO v_base_cols
    FROM USER_TAB_COLUMNS
   WHERE TABLE_NAME = 'RL_MR_CATALOGOS'
     AND COLUMN_NAME IN ('CAT_ID','CAT_CODIGO','CAT_NOMBRE','CAT_ACTIVO');

  SELECT COUNT(DISTINCT COLUMN_NAME) INTO v_rev_cols
    FROM USER_TAB_COLUMNS
   WHERE TABLE_NAME = 'RL_MR_CATALOGOS_REVISIONES'
     AND COLUMN_NAME IN ('CREV_ID','CREV_CATALOGO_ID','CREV_VERSION','CREV_HASH','CREV_SNAPSHOT_JSON','CREV_USR_ID');

  SELECT COUNT(DISTINCT COLUMN_NAME) INTO v_gov_cols
    FROM USER_TAB_COLUMNS
   WHERE TABLE_NAME = 'RL_MR_CATALOGOS'
     AND COLUMN_NAME IN (
       'CAT_VERSION','CAT_ESTADO','CAT_HASH','CAT_ROL_SEMANTICO',
       'CAT_CREADOR_ID','CAT_APROBADOR_ID','CAT_FECHA_APROBACION','CAT_COMENTARIO_APROBACION');

  SELECT COUNT(DISTINCT COLUMN_NAME) INTO v_ele_cols
    FROM USER_TAB_COLUMNS
   WHERE TABLE_NAME = 'RL_MR_ELEMENTOS_CATALOGO'
     AND COLUMN_NAME IN ('ELE_ID','ELE_CATALOGO_ID','ELE_CODIGO','ELE_VALOR','ELE_ORDEN','ELE_ACTIVO');

  SELECT COUNT(DISTINCT COLUMN_NAME) INTO v_aud_cols
    FROM USER_TAB_COLUMNS
   WHERE TABLE_NAME = 'RL_AUDITORIA'
     AND COLUMN_NAME IN ('AUD_ID','AUD_TABLA','AUD_REGISTRO_ID','AUD_ACCION','AUD_DATOS_ANT','AUD_DATOS_NVO','AUD_USR_ID','AUD_USR_EMAIL','AUD_IP','AUD_FECHA','AUD_MODULO');

  SELECT COUNT(DISTINCT COLUMN_NAME) INTO v_usr_cols
    FROM USER_TAB_COLUMNS
   WHERE TABLE_NAME = 'RL_USUARIOS'
     AND COLUMN_NAME IN ('USR_ID','USR_EMAIL','USR_ROL_ID','USR_ACTIVO');

  SELECT COUNT(DISTINCT COLUMN_NAME) INTO v_rol_cols
    FROM USER_TAB_COLUMNS
   WHERE TABLE_NAME = 'RL_ROLES'
     AND COLUMN_NAME IN ('ROL_ID','ROL_NOMBRE','ROL_ACTIVO');

  SELECT COUNT(DISTINCT COLUMN_NAME) INTO v_mod_cols
    FROM USER_TAB_COLUMNS
   WHERE TABLE_NAME = 'RL_MODULOS'
     AND COLUMN_NAME IN ('MOD_ID','MOD_ACTIVO');

  SELECT COUNT(DISTINCT COLUMN_NAME) INTO v_usm_cols
    FROM USER_TAB_COLUMNS
   WHERE TABLE_NAME = 'RL_USUARIO_MODULOS'
     AND COLUMN_NAME IN ('USM_USR_ID','USM_MOD_ID');

  SELECT COUNT(*) INTO v_seq_count
    FROM USER_SEQUENCES
   WHERE SEQUENCE_NAME IN ('SEQ_RL_MR_CATALOGOS','SEQ_RL_MR_ELEMENTOS','SEQ_RL_MR_CAT_REVISIONES','SEQ_RL_AUDITORIA');

  IF v_base_cols <> 4 OR v_rev_cols <> 6 OR v_gov_cols <> 0 OR v_ele_cols <> 6
     OR v_aud_cols <> 11 OR v_usr_cols <> 4 OR v_rol_cols <> 3 OR v_mod_cols <> 2 OR v_usm_cols <> 2
     OR v_seq_count <> 4 THEN
    RAISE_APPLICATION_ERROR(-20671,
      'Precheck columnas/secuencias BasePersisted fallido: base=' || v_base_cols || '/4 rev=' || v_rev_cols || '/6 gov=' || v_gov_cols || '/0 ele=' || v_ele_cols || '/6 aud=' || v_aud_cols || '/11 usr=' || v_usr_cols || '/4 rol=' || v_rol_cols || '/3 mod=' || v_mod_cols || '/2 usm=' || v_usm_cols || '/2 seq=' || v_seq_count || '/4.');
  END IF;

  -- [PRECHECK 2] Restricciones fisicas habilitadas y validadas (PK, FK, UNIQUE de revision y contrato CHECK de auditoria)
  SELECT COUNT(*) INTO v_pk_cat
    FROM USER_CONSTRAINTS c
    JOIN USER_CONS_COLUMNS cc ON cc.CONSTRAINT_NAME = c.CONSTRAINT_NAME AND cc.TABLE_NAME = c.TABLE_NAME
   WHERE c.TABLE_NAME = 'RL_MR_CATALOGOS' AND c.CONSTRAINT_TYPE = 'P' AND c.STATUS = 'ENABLED' AND c.VALIDATED = 'VALIDATED'
     AND cc.COLUMN_NAME = 'CAT_ID';

  SELECT COUNT(*) INTO v_pk_ele
    FROM USER_CONSTRAINTS c
    JOIN USER_CONS_COLUMNS cc ON cc.CONSTRAINT_NAME = c.CONSTRAINT_NAME AND cc.TABLE_NAME = c.TABLE_NAME
   WHERE c.TABLE_NAME = 'RL_MR_ELEMENTOS_CATALOGO' AND c.CONSTRAINT_TYPE = 'P' AND c.STATUS = 'ENABLED' AND c.VALIDATED = 'VALIDATED'
     AND cc.COLUMN_NAME = 'ELE_ID';

  SELECT COUNT(*) INTO v_fk_ele_cat
    FROM USER_CONSTRAINTS c
    JOIN USER_CONS_COLUMNS cc ON cc.CONSTRAINT_NAME = c.CONSTRAINT_NAME AND cc.TABLE_NAME = c.TABLE_NAME
    JOIN USER_CONSTRAINTS rc ON rc.CONSTRAINT_NAME = c.R_CONSTRAINT_NAME
   WHERE c.TABLE_NAME = 'RL_MR_ELEMENTOS_CATALOGO' AND c.CONSTRAINT_TYPE = 'R' AND c.STATUS = 'ENABLED' AND c.VALIDATED = 'VALIDATED'
     AND cc.COLUMN_NAME = 'ELE_CATALOGO_ID' AND rc.TABLE_NAME = 'RL_MR_CATALOGOS';

  SELECT COUNT(*) INTO v_pk_rev
    FROM USER_CONSTRAINTS c
    JOIN USER_CONS_COLUMNS cc ON cc.CONSTRAINT_NAME = c.CONSTRAINT_NAME AND cc.TABLE_NAME = c.TABLE_NAME
   WHERE c.TABLE_NAME = 'RL_MR_CATALOGOS_REVISIONES' AND c.CONSTRAINT_TYPE = 'P' AND c.STATUS = 'ENABLED' AND c.VALIDATED = 'VALIDATED'
     AND cc.COLUMN_NAME = 'CREV_ID';

  SELECT COUNT(*) INTO v_fk_rev_cat
    FROM USER_CONSTRAINTS c
    JOIN USER_CONS_COLUMNS cc ON cc.CONSTRAINT_NAME = c.CONSTRAINT_NAME AND cc.TABLE_NAME = c.TABLE_NAME
    JOIN USER_CONSTRAINTS rc ON rc.CONSTRAINT_NAME = c.R_CONSTRAINT_NAME
   WHERE c.TABLE_NAME = 'RL_MR_CATALOGOS_REVISIONES' AND c.CONSTRAINT_TYPE = 'R' AND c.STATUS = 'ENABLED' AND c.VALIDATED = 'VALIDATED'
     AND cc.COLUMN_NAME = 'CREV_CATALOGO_ID' AND rc.TABLE_NAME = 'RL_MR_CATALOGOS';

  SELECT COUNT(*) INTO v_uq_rev_ver
    FROM (
      SELECT c.CONSTRAINT_NAME
        FROM USER_CONSTRAINTS c
        JOIN USER_CONS_COLUMNS cc ON cc.CONSTRAINT_NAME = c.CONSTRAINT_NAME AND cc.TABLE_NAME = c.TABLE_NAME
       WHERE c.TABLE_NAME = 'RL_MR_CATALOGOS_REVISIONES'
         AND c.CONSTRAINT_TYPE = 'U'
         AND c.STATUS = 'ENABLED'
         AND c.VALIDATED = 'VALIDATED'
         AND cc.COLUMN_NAME IN ('CREV_CATALOGO_ID','CREV_VERSION')
       GROUP BY c.CONSTRAINT_NAME
      HAVING COUNT(DISTINCT cc.COLUMN_NAME) = 2
    );

  SELECT COUNT(*) INTO v_pk_aud
    FROM USER_CONSTRAINTS c
    JOIN USER_CONS_COLUMNS cc ON cc.CONSTRAINT_NAME = c.CONSTRAINT_NAME AND cc.TABLE_NAME = c.TABLE_NAME
   WHERE c.TABLE_NAME = 'RL_AUDITORIA' AND c.CONSTRAINT_TYPE = 'P' AND c.STATUS = 'ENABLED' AND c.VALIDATED = 'VALIDATED'
     AND cc.COLUMN_NAME = 'AUD_ID';

  SELECT COUNT(*) INTO v_ck_aud_accion
    FROM USER_CONSTRAINTS c
    JOIN USER_CONS_COLUMNS cc ON cc.CONSTRAINT_NAME = c.CONSTRAINT_NAME AND cc.TABLE_NAME = c.TABLE_NAME
   WHERE c.TABLE_NAME = 'RL_AUDITORIA' AND c.CONSTRAINT_TYPE = 'C' AND c.STATUS = 'ENABLED' AND c.VALIDATED = 'VALIDATED'
     AND cc.COLUMN_NAME = 'AUD_ACCION'
     AND (c.CONSTRAINT_NAME = 'CK_RL_AUD_ACCION' OR c.GENERATED = 'USER NAME');

  IF v_pk_cat < 1 OR v_pk_ele < 1 OR v_fk_ele_cat < 1 OR v_pk_rev < 1 OR v_fk_rev_cat < 1
     OR v_uq_rev_ver < 1 OR v_pk_aud < 1 OR v_ck_aud_accion < 1 THEN
    RAISE_APPLICATION_ERROR(-20672,
      'Precheck restricciones fisicas fallido: pk_cat=' || v_pk_cat || ' pk_ele=' || v_pk_ele || ' fk_ele=' || v_fk_ele_cat || ' pk_rev=' || v_pk_rev || ' fk_rev=' || v_fk_rev_cat || ' uq_rev=' || v_uq_rev_ver || ' pk_aud=' || v_pk_aud || ' ck_aud=' || v_ck_aud_accion || '.');
  END IF;

  -- [PRECHECK 3] Identidad y autorizacion efectiva del actor segun modelo institucional vigente
  -- (RL_USUARIOS activo + RL_ROLES ADMINISTRADOR activo + RL_USUARIO_MODULOS modulo 10 activo)
  BEGIN
    SELECT TRIM(u.USR_EMAIL), u.USR_ACTIVO, UPPER(TRIM(r.ROL_NOMBRE)), r.ROL_ACTIVO
      INTO v_actor_email, v_actor_active, v_actor_role, v_role_active
      FROM RL_USUARIOS u
      JOIN RL_ROLES r ON r.ROL_ID = u.USR_ROL_ID
     WHERE u.USR_ID = v_actor_id;
  EXCEPTION
    WHEN NO_DATA_FOUND THEN
      RAISE_APPLICATION_ERROR(-20670, 'El USR_ID de actor autorizado (' || v_actor_id || ') no existe en RL_USUARIOS/RL_ROLES.');
  END;

  SELECT COUNT(*) INTO v_actor_mod_ok
    FROM RL_USUARIO_MODULOS um
    JOIN RL_MODULOS m ON m.MOD_ID = um.USM_MOD_ID
   WHERE um.USM_USR_ID = v_actor_id
     AND um.USM_MOD_ID = 10
     AND m.MOD_ACTIVO = 1;

  IF v_actor_active <> 1 OR v_role_active <> 1 OR v_actor_role <> 'ADMINISTRADOR'
     OR v_actor_email IS NULL OR v_actor_mod_ok <> 1 THEN
    RAISE_APPLICATION_ERROR(-20670,
      'Actor (' || v_actor_id || ') sin autorizacion efectiva institucional (activo=' || v_actor_active || ', rol=' || NVL(v_actor_role, '<NULL>') || ', rol_activo=' || v_role_active || ', mod10=' || v_actor_mod_ok || ').');
  END IF;

  -- [PRECHECK 4] Proteccion de concurrencia (mismo bloqueo exclusivo que CatalogWorkflowSchema.LockCatalogIdentityWritesAsync)
  SAVEPOINT sp_p28_materializacion;
  LOCK TABLE RL_MR_CATALOGOS IN EXCLUSIVE MODE WAIT 30;

  -- [MATERIALIZACION ATOMICA] 4 catalogos canonicos de calculo + 27 elementos + 4 revisiones + auditoria
  run_materialization;

  -- [POSTCHECK FISICO INTEGRAL DENTRO DE LA MISMA TRANSACCION ANTES DE COMMIT]
  -- Verifica cabeceras, elementos activos/inactivos y ULTIMAS revisiones efectivas (hash + CLOB completo)
  FOR i IN 1 .. v_expected_cats.COUNT LOOP
    DECLARE
      v_exp_code     VARCHAR2(80)  := v_expected_cats(i).codigo;
      v_exp_name     VARCHAR2(200) := v_expected_cats(i).nombre;
      v_exp_hash     VARCHAR2(64)  := v_expected_cats(i).expected_hash;
      v_exp_snap     CLOB          := v_expected_cats(i).snapshot_json;
      v_exp_cnt      NUMBER        := v_expected_cats(i).item_count;
      v_chk_cat_id   NUMBER;
      v_chk_ele_act  NUMBER := 0;
      v_chk_ele_ina  NUMBER := 0;
      v_chk_rev_hash VARCHAR2(64);
      v_chk_rev_snap CLOB;
    BEGIN
      SELECT c.CAT_ID, r.CREV_HASH, r.CREV_SNAPSHOT_JSON
        INTO v_chk_cat_id, v_chk_rev_hash, v_chk_rev_snap
        FROM RL_MR_CATALOGOS c
        JOIN (
          SELECT CREV_CATALOGO_ID, MAX(CREV_VERSION) AS MAX_VER
            FROM RL_MR_CATALOGOS_REVISIONES
           GROUP BY CREV_CATALOGO_ID
        ) mv ON mv.CREV_CATALOGO_ID = c.CAT_ID
        JOIN RL_MR_CATALOGOS_REVISIONES r
          ON r.CREV_CATALOGO_ID = mv.CREV_CATALOGO_ID
         AND r.CREV_VERSION = mv.MAX_VER
       WHERE c.CAT_ACTIVO = 1
         AND c.CAT_CODIGO = v_exp_code
         AND c.CAT_NOMBRE = v_exp_name;

      IF LOWER(v_chk_rev_hash) <> v_exp_hash
         OR NVL(DBMS_LOB.COMPARE(v_chk_rev_snap, v_exp_snap), -1) <> 0 THEN
        ROLLBACK TO sp_p28_materializacion;
        RAISE_APPLICATION_ERROR(-20689, 'Postcheck de ultima revision fallido para ' || v_exp_code || ' (hash o snapshot CLOB divergente).');
      END IF;

      SELECT NVL(SUM(CASE WHEN ELE_ACTIVO = 1 THEN 1 ELSE 0 END), 0),
             NVL(SUM(CASE WHEN ELE_ACTIVO <> 1 THEN 1 ELSE 0 END), 0)
        INTO v_chk_ele_act, v_chk_ele_ina
        FROM RL_MR_ELEMENTOS_CATALOGO
       WHERE ELE_CATALOGO_ID = v_chk_cat_id;

      IF v_chk_ele_act <> v_exp_cnt OR v_chk_ele_ina <> 0 THEN
        ROLLBACK TO sp_p28_materializacion;
        RAISE_APPLICATION_ERROR(-20689, 'Postcheck de elementos fallido para ' || v_exp_code || ' (activos=' || v_chk_ele_act || '/' || v_exp_cnt || ', inactivos=' || v_chk_ele_ina || ').');
      END IF;

      v_total_cat_ok    := v_total_cat_ok + 1;
      v_total_rev_ok    := v_total_rev_ok + 1;
      v_total_ele_ok    := v_total_ele_ok + v_chk_ele_act;
      v_total_ele_inact := v_total_ele_inact + v_chk_ele_ina;
    EXCEPTION
      WHEN NO_DATA_FOUND OR TOO_MANY_ROWS THEN
        ROLLBACK TO sp_p28_materializacion;
        RAISE_APPLICATION_ERROR(-20689, 'Postcheck fisico fallido para catalogo ' || v_exp_code || ' (cabecera o ultima revision inconsistente).');
    END;
  END LOOP;

  -- Coherencia fisica de auditoria para todos los catalogos creados en esta transaccion
  FOR i IN 1 .. v_created_count LOOP
    v_aud_reg_id := TO_CHAR(v_created_ids(i));
    SELECT COUNT(*) INTO v_aud_ok
      FROM RL_AUDITORIA
     WHERE AUD_TABLA = 'RL_MR_CATALOGOS'
       AND AUD_REGISTRO_ID = v_aud_reg_id
       AND AUD_ACCION = 'INSERT'
       AND AUD_USR_ID = v_actor_id
       AND AUD_USR_EMAIL = v_actor_email
       AND AUD_MODULO = 'MATRICES_RIESGOS';
    IF v_aud_ok < 1 THEN
      ROLLBACK TO sp_p28_materializacion;
      RAISE_APPLICATION_ERROR(-20689, 'Postcheck de auditoria fallido para CAT_ID=' || v_aud_reg_id || '.');
    END IF;
  END LOOP;

  SELECT COUNT(*) INTO v_dup_active FROM (
    SELECT UPPER(TRIM(CAT_CODIGO))
      FROM RL_MR_CATALOGOS
     WHERE CAT_ACTIVO = 1
     GROUP BY UPPER(TRIM(CAT_CODIGO))
    HAVING COUNT(*) > 1
  );

  SELECT COUNT(*) INTO v_missing_rev
    FROM RL_MR_CATALOGOS c
    LEFT JOIN (
      SELECT CREV_CATALOGO_ID, MAX(CREV_VERSION) AS MAX_VER
        FROM RL_MR_CATALOGOS_REVISIONES
       GROUP BY CREV_CATALOGO_ID
    ) mv ON mv.CREV_CATALOGO_ID = c.CAT_ID
   WHERE c.CAT_ACTIVO = 1
     AND mv.CREV_CATALOGO_ID IS NULL;

  IF v_total_cat_ok <> 4 OR v_total_ele_ok <> 27 OR v_total_ele_inact <> 0
     OR v_total_rev_ok <> 4 OR v_dup_active <> 0 OR v_missing_rev <> 0 THEN
    ROLLBACK TO sp_p28_materializacion;
    RAISE_APPLICATION_ERROR(-20689,
      'Postcheck P28 fallido: cat=' || v_total_cat_ok || '/4 ele=' || v_total_ele_ok || '/27 inact=' || v_total_ele_inact || ' rev=' || v_total_rev_ok || '/4 dup=' || v_dup_active || ' missing_rev=' || v_missing_rev);
  END IF;

  COMMIT;
  DBMS_OUTPUT.PUT_LINE('P28_MATERIALIZACION_CATALOGOS_FISICO=PASS (4/4 catalogos, 27/27 elementos, 4/4 ultimas revisiones hash+CLOB, creados=' || v_created_count || ', dup=0, missing_rev=0; elegibilidad funcional sujeta a contrato backend)');
EXCEPTION
  WHEN OTHERS THEN
    ROLLBACK;
    RAISE;
END;
/

PROMPT MATERIALIZACION_CATALOGOS_CALCULO_P28_COMPLETADA
