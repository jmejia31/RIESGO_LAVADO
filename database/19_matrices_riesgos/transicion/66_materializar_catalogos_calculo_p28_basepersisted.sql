-- Issue #65 (Nivel 5 - P28): Propuesta de materializacion controlada de los 4 catalogos
-- canonicos de calculo (CAT_NIVEL_RIESGO, CAT_EFECTIVIDAD_ESCALA, CAT_EFECTIVIDAD_NIVEL,
-- CAT_EFECTIVIDAD_PORCENTAJE; 27 elementos totales) en esquema institucional BasePersisted.
--
-- USO RESERVADO EXCLUSIVAMENTE A JAVIER / DBA AUTORIZADO PREVIA APROBACION DE CHAT.
-- NUNCA incluido por maestros de instalacion. NO agrega las 8 columnas de gobernanza.
-- NO modifica MP01 ni los 11 catalogos de captura existentes.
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
  v_actor_id       NUMBER := TO_NUMBER(TRIM('&p_actor_usr_id'));
  v_actor_exists   NUMBER := 0;
  v_base_cols      NUMBER := 0;
  v_rev_cols       NUMBER := 0;
  v_gov_cols       NUMBER := 0;
  v_ele_cols       NUMBER := 0;
  v_seq_count      NUMBER := 0;
  v_aud_exists     NUMBER := 0;
  v_dup_active     NUMBER := 0;
  v_missing_rev    NUMBER := 0;
  v_total_cat_ok   NUMBER := 0;
  v_total_ele_ok   NUMBER := 0;
  v_total_rev_ok   NUMBER := 0;

  TYPE t_item_rec IS RECORD (
    codigo VARCHAR2(80),
    valor  VARCHAR2(200),
    orden  NUMBER
  );
  TYPE t_item_tab IS TABLE OF t_item_rec INDEX BY PLS_INTEGER;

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
    v_existing_name VARCHAR2(200);
    v_rev_hash      VARCHAR2(64);
    v_ele_count     NUMBER := 0;
    v_ele_mismatch  NUMBER := 0;
    v_rev_id        NUMBER;
    v_ele_id        NUMBER;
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
      SELECT CAT_ID, CAT_NOMBRE
        INTO v_cat_id, v_existing_name
        FROM RL_MR_CATALOGOS
       WHERE UPPER(TRIM(CAT_CODIGO)) = UPPER(TRIM(p_code))
         AND CAT_ACTIVO = 1;

      SELECT COUNT(*) INTO v_ele_count
        FROM RL_MR_ELEMENTOS_CATALOGO
       WHERE ELE_CATALOGO_ID = v_cat_id
         AND ELE_ACTIVO = 1;

      IF v_ele_count <> p_items.COUNT THEN
        RAISE_APPLICATION_ERROR(-20683, 'Catalogo existente ' || p_code || ' difiere en cantidad de elementos activos (' || v_ele_count || ' vs ' || p_items.COUNT || '); no se sobrescribe.');
      END IF;

      FOR i IN 1 .. p_items.COUNT LOOP
        SELECT COUNT(*) INTO v_ele_mismatch
          FROM RL_MR_ELEMENTOS_CATALOGO
         WHERE ELE_CATALOGO_ID = v_cat_id
           AND ELE_ACTIVO = 1
           AND ELE_CODIGO = p_items(i).codigo
           AND ELE_VALOR = p_items(i).valor
           AND ELE_ORDEN = p_items(i).orden;
        IF v_ele_mismatch <> 1 THEN
          RAISE_APPLICATION_ERROR(-20684, 'Elemento divergente en catalogo existente ' || p_code || ' (' || p_items(i).codigo || '); no se sobrescribe.');
        END IF;
      END LOOP;

      BEGIN
        SELECT r.CREV_HASH INTO v_rev_hash
          FROM RL_MR_CATALOGOS_REVISIONES r
         WHERE r.CREV_CATALOGO_ID = v_cat_id
           AND r.CREV_VERSION = (SELECT MAX(r2.CREV_VERSION) FROM RL_MR_CATALOGOS_REVISIONES r2 WHERE r2.CREV_CATALOGO_ID = v_cat_id);
      EXCEPTION
        WHEN NO_DATA_FOUND THEN
          RAISE_APPLICATION_ERROR(-20685, 'Catalogo existente ' || p_code || ' carece de revision persistida; requiere reconciliacion controlada.');
      END;

      IF LOWER(v_rev_hash) <> LOWER(p_expected_hash) THEN
        RAISE_APPLICATION_ERROR(-20686, 'Hash de revision existente para ' || p_code || ' difiere del contrato canonico; no se sobrescribe.');
      END IF;

      DBMS_OUTPUT.PUT_LINE('ALREADY_APPLIED_CATALOG=' || p_code || ' CAT_ID=' || v_cat_id || ' ELEMENTS=' || v_ele_count || ' HASH=' || v_rev_hash);
      RETURN;
    END IF;

    -- Creacion atomica en esquema BasePersisted (4 columnas base + elementos + revision + auditoria)
    SELECT SEQ_RL_MR_CATALOGOS.NEXTVAL INTO v_cat_id FROM DUAL;
    INSERT INTO RL_MR_CATALOGOS (CAT_ID, CAT_CODIGO, CAT_NOMBRE, CAT_ACTIVO)
    VALUES (v_cat_id, p_code, p_name, 1);

    FOR i IN 1 .. p_items.COUNT LOOP
      SELECT SEQ_RL_MR_ELEMENTOS.NEXTVAL INTO v_ele_id FROM DUAL;
      INSERT INTO RL_MR_ELEMENTOS_CATALOGO (ELE_ID, ELE_CATALOGO_ID, ELE_CODIGO, ELE_VALOR, ELE_ORDEN, ELE_ACTIVO)
      VALUES (v_ele_id, v_cat_id, p_items(i).codigo, p_items(i).valor, p_items(i).orden, 1);
    END LOOP;

    SELECT SEQ_RL_MR_CAT_REVISIONES.NEXTVAL INTO v_rev_id FROM DUAL;
    INSERT INTO RL_MR_CATALOGOS_REVISIONES (CREV_ID, CREV_CATALOGO_ID, CREV_VERSION, CREV_HASH, CREV_SNAPSHOT_JSON, CREV_USR_ID)
    VALUES (v_rev_id, v_cat_id, 1, LOWER(p_expected_hash), p_snapshot_json, v_actor_id);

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
      TO_CLOB('{"accionNegocio":"MATERIALIZAR_CATALOGO_CALCULO_P28","codigo":"' || p_code || '","catId":' || v_cat_id || ',"revisionId":' || v_rev_id || ',"version":1,"elementos":' || p_items.COUNT || ',"hash":"' || LOWER(p_expected_hash) || '"}'),
      v_actor_id,
      (SELECT USR_EMAIL FROM RL_USUARIOS WHERE USR_ID = v_actor_id),
      'DBA_SCRIPT_66',
      SYSDATE,
      'MATRICES_RIESGOS'
    );

    DBMS_OUTPUT.PUT_LINE('MATERIALIZED_CATALOG=' || p_code || ' CAT_ID=' || v_cat_id || ' REV_ID=' || v_rev_id || ' ELEMENTS=' || p_items.COUNT || ' HASH=' || LOWER(p_expected_hash));
  END;

  PROCEDURE run_materialization IS
    v_items t_item_tab;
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
    ensure_calc_catalog(
      'CAT_NIVEL_RIESGO',
      'Nivel de Riesgo Canonico (1-9)',
      TO_CLOB('{"codigo":"CAT_NIVEL_RIESGO","nombre":"Nivel de Riesgo Canonico (1-9)","activo":true,"elementos":[{"codigo":"1","valor":"Riesgo no significativo","orden":1,"activo":true},{"codigo":"2","valor":"Riesgo no significativo","orden":2,"activo":true},{"codigo":"3","valor":"Riesgo bajo","orden":3,"activo":true},{"codigo":"4","valor":"Riesgo bajo","orden":4,"activo":true},{"codigo":"5","valor":"Riesgo Medio","orden":5,"activo":true},{"codigo":"6","valor":"Riesgo Alto","orden":6,"activo":true},{"codigo":"7","valor":"Riesgo Alto","orden":7,"activo":true},{"codigo":"8","valor":"Riesgo Intolerable","orden":8,"activo":true},{"codigo":"9","valor":"Riesgo Intolerable","orden":9,"activo":true}],"metadatosOriginales":{"rolSemantico":"CALCULO"}}'),
      '53e16a7f057fe9de26a7847dfce552c87920a3b08407f13d576634d1990d7797',
      v_items
    );

    -- 2. CAT_EFECTIVIDAD_ESCALA (6 elementos)
    v_items.DELETE;
    v_items(1).codigo := 'Inexistente';           v_items(1).valor := 'Inexistente';           v_items(1).orden := 1;
    v_items(2).codigo := 'Inefectivo';            v_items(2).valor := 'Inefectivo';            v_items(2).orden := 2;
    v_items(3).codigo := 'Razonable';             v_items(3).valor := 'Razonable';             v_items(3).orden := 3;
    v_items(4).codigo := 'Parcialmente Efectivo'; v_items(4).valor := 'Parcialmente Efectivo'; v_items(4).orden := 4;
    v_items(5).codigo := 'Moderado';              v_items(5).valor := 'Moderado';              v_items(5).orden := 5;
    v_items(6).codigo := 'Alta Efectividad';      v_items(6).valor := 'Alta Efectividad';      v_items(6).orden := 6;
    ensure_calc_catalog(
      'CAT_EFECTIVIDAD_ESCALA',
      'Escala de Efectividad de Controles',
      TO_CLOB('{"codigo":"CAT_EFECTIVIDAD_ESCALA","nombre":"Escala de Efectividad de Controles","activo":true,"elementos":[{"codigo":"Inexistente","valor":"Inexistente","orden":1,"activo":true},{"codigo":"Inefectivo","valor":"Inefectivo","orden":2,"activo":true},{"codigo":"Razonable","valor":"Razonable","orden":3,"activo":true},{"codigo":"Parcialmente Efectivo","valor":"Parcialmente Efectivo","orden":4,"activo":true},{"codigo":"Moderado","valor":"Moderado","orden":5,"activo":true},{"codigo":"Alta Efectividad","valor":"Alta Efectividad","orden":6,"activo":true}],"metadatosOriginales":{"rolSemantico":"CALCULO"}}'),
      'f81b09a9d8cd9166233fb6e3e6aac40213800c81da94cc16f6cf6505496ede16',
      v_items
    );

    -- 3. CAT_EFECTIVIDAD_NIVEL (6 elementos)
    v_items.DELETE;
    v_items(1).codigo := 'Inexistente';           v_items(1).valor := '0'; v_items(1).orden := 1;
    v_items(2).codigo := 'Inefectivo';            v_items(2).valor := '1'; v_items(2).orden := 2;
    v_items(3).codigo := 'Razonable';             v_items(3).valor := '2'; v_items(3).orden := 3;
    v_items(4).codigo := 'Parcialmente Efectivo'; v_items(4).valor := '3'; v_items(4).orden := 4;
    v_items(5).codigo := 'Moderado';              v_items(5).valor := '4'; v_items(5).orden := 5;
    v_items(6).codigo := 'Alta Efectividad';      v_items(6).valor := '5'; v_items(6).orden := 6;
    ensure_calc_catalog(
      'CAT_EFECTIVIDAD_NIVEL',
      'Nivel Numerico de Efectividad',
      TO_CLOB('{"codigo":"CAT_EFECTIVIDAD_NIVEL","nombre":"Nivel Numerico de Efectividad","activo":true,"elementos":[{"codigo":"Inexistente","valor":"0","orden":1,"activo":true},{"codigo":"Inefectivo","valor":"1","orden":2,"activo":true},{"codigo":"Razonable","valor":"2","orden":3,"activo":true},{"codigo":"Parcialmente Efectivo","valor":"3","orden":4,"activo":true},{"codigo":"Moderado","valor":"4","orden":5,"activo":true},{"codigo":"Alta Efectividad","valor":"5","orden":6,"activo":true}],"metadatosOriginales":{"rolSemantico":"CALCULO"}}'),
      '00e41e8ddbc92f50094ef0f289d6bf89038525dddfe3d75f579925ccbf392d95',
      v_items
    );

    -- 4. CAT_EFECTIVIDAD_PORCENTAJE (6 elementos)
    v_items.DELETE;
    v_items(1).codigo := 'Inexistente';           v_items(1).valor := '0';    v_items(1).orden := 1;
    v_items(2).codigo := 'Inefectivo';            v_items(2).valor := '0';    v_items(2).orden := 2;
    v_items(3).codigo := 'Razonable';             v_items(3).valor := '0.3';  v_items(3).orden := 3;
    v_items(4).codigo := 'Parcialmente Efectivo'; v_items(4).valor := '0.5';  v_items(4).orden := 4;
    v_items(5).codigo := 'Moderado';              v_items(5).valor := '0.85'; v_items(5).orden := 5;
    v_items(6).codigo := 'Alta Efectividad';      v_items(6).valor := '0.9';  v_items(6).orden := 6;
    ensure_calc_catalog(
      'CAT_EFECTIVIDAD_PORCENTAJE',
      'Porcentaje de Efectividad',
      TO_CLOB('{"codigo":"CAT_EFECTIVIDAD_PORCENTAJE","nombre":"Porcentaje de Efectividad","activo":true,"elementos":[{"codigo":"Inexistente","valor":"0","orden":1,"activo":true},{"codigo":"Inefectivo","valor":"0","orden":2,"activo":true},{"codigo":"Razonable","valor":"0.3","orden":3,"activo":true},{"codigo":"Parcialmente Efectivo","valor":"0.5","orden":4,"activo":true},{"codigo":"Moderado","valor":"0.85","orden":5,"activo":true},{"codigo":"Alta Efectividad","valor":"0.9","orden":6,"activo":true}],"metadatosOriginales":{"rolSemantico":"CALCULO"}}'),
      'be7eea7c0db562c7e6b710222e1cdf7ec822ecb4674e7f3f72c3088a7adcc921',
      v_items
    );
  END;
BEGIN
  -- [PRECHECK 1] Actor autorizado real en RL_USUARIOS
  SELECT COUNT(*) INTO v_actor_exists FROM RL_USUARIOS WHERE USR_ID = v_actor_id;
  IF v_actor_exists <> 1 THEN
    RAISE_APPLICATION_ERROR(-20670, 'El USR_ID de actor autorizado (' || v_actor_id || ') no existe en RL_USUARIOS.');
  END IF;

  -- [PRECHECK 2] Estructura exacta BasePersisted (4 base + 6 revision + 0 gobernanza) + elementos + secuencias + auditoria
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

  SELECT COUNT(*) INTO v_seq_count
    FROM USER_SEQUENCES
   WHERE SEQUENCE_NAME IN ('SEQ_RL_MR_CATALOGOS','SEQ_RL_MR_ELEMENTOS','SEQ_RL_MR_CAT_REVISIONES','SEQ_RL_AUDITORIA');

  SELECT COUNT(*) INTO v_aud_exists
    FROM USER_TABLES
   WHERE TABLE_NAME = 'RL_AUDITORIA';

  IF v_base_cols <> 4 OR v_rev_cols <> 6 OR v_gov_cols <> 0 OR v_ele_cols <> 6 OR v_seq_count <> 4 OR v_aud_exists <> 1 THEN
    RAISE_APPLICATION_ERROR(-20671,
      'Precheck BasePersisted fallido: base=' || v_base_cols || '/4 rev=' || v_rev_cols || '/6 gov=' || v_gov_cols || '/0 ele=' || v_ele_cols || '/6 seq=' || v_seq_count || '/4 aud=' || v_aud_exists || '/1.');
  END IF;

  -- [PRECHECK 3] Proteccion de concurrencia (mismo bloqueo exclusivo que CatalogWorkflowSchema.LockCatalogIdentityWritesAsync)
  SAVEPOINT sp_p28_materializacion;
  LOCK TABLE RL_MR_CATALOGOS IN EXCLUSIVE MODE WAIT 30;

  -- [MATERIALIZACION ATOMICA] 4 catalogos canonicos de calculo + 27 elementos + 4 revisiones + auditoria
  run_materialization;

  -- [POSTCHECK FISICO DENTRO DE LA MISMA TRANSACCION ANTES DE COMMIT]
  SELECT COUNT(*) INTO v_total_cat_ok
    FROM RL_MR_CATALOGOS
   WHERE CAT_ACTIVO = 1
     AND CAT_CODIGO IN ('CAT_NIVEL_RIESGO','CAT_EFECTIVIDAD_ESCALA','CAT_EFECTIVIDAD_NIVEL','CAT_EFECTIVIDAD_PORCENTAJE');

  SELECT COUNT(*) INTO v_total_ele_ok
    FROM RL_MR_ELEMENTOS_CATALOGO e
    JOIN RL_MR_CATALOGOS c ON c.CAT_ID = e.ELE_CATALOGO_ID
   WHERE c.CAT_ACTIVO = 1
     AND e.ELE_ACTIVO = 1
     AND c.CAT_CODIGO IN ('CAT_NIVEL_RIESGO','CAT_EFECTIVIDAD_ESCALA','CAT_EFECTIVIDAD_NIVEL','CAT_EFECTIVIDAD_PORCENTAJE');

  SELECT COUNT(*) INTO v_total_rev_ok
    FROM RL_MR_CATALOGOS_REVISIONES r
    JOIN RL_MR_CATALOGOS c ON c.CAT_ID = r.CREV_CATALOGO_ID
   WHERE c.CAT_ACTIVO = 1
     AND c.CAT_CODIGO IN ('CAT_NIVEL_RIESGO','CAT_EFECTIVIDAD_ESCALA','CAT_EFECTIVIDAD_NIVEL','CAT_EFECTIVIDAD_PORCENTAJE')
     AND r.CREV_VERSION = 1;

  SELECT COUNT(*) INTO v_dup_active FROM (
    SELECT UPPER(TRIM(CAT_CODIGO))
      FROM RL_MR_CATALOGOS
     WHERE CAT_ACTIVO = 1
     GROUP BY UPPER(TRIM(CAT_CODIGO))
    HAVING COUNT(*) > 1
  );

  SELECT COUNT(*) INTO v_missing_rev
    FROM RL_MR_CATALOGOS c
    LEFT JOIN RL_MR_CATALOGOS_REVISIONES r ON r.CREV_CATALOGO_ID = c.CAT_ID
   WHERE c.CAT_ACTIVO = 1
     AND r.CREV_ID IS NULL;

  IF v_total_cat_ok <> 4 OR v_total_ele_ok <> 27 OR v_total_rev_ok <> 4 OR v_dup_active <> 0 OR v_missing_rev <> 0 THEN
    ROLLBACK TO sp_p28_materializacion;
    RAISE_APPLICATION_ERROR(-20689,
      'Postcheck P28 fallido: cat=' || v_total_cat_ok || '/4 ele=' || v_total_ele_ok || '/27 rev=' || v_total_rev_ok || '/4 dup=' || v_dup_active || ' missing_rev=' || v_missing_rev);
  END IF;

  COMMIT;
  DBMS_OUTPUT.PUT_LINE('P28_MATERIALIZACION_CATALOGOS=PASS (4/4 catalogos, 27/27 elementos, 4/4 revisiones, dup=0, missing_rev=0)');
EXCEPTION
  WHEN OTHERS THEN
    ROLLBACK;
    RAISE;
END;
/

PROMPT MATERIALIZACION_CATALOGOS_CALCULO_P28_COMPLETADA
