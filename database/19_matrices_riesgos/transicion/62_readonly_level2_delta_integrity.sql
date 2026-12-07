-- Issue #62, puntos 09-10: delta estructural e integridad (SOLO LECTURA).
-- Oracle 11g compatible. Ejecutar en DBeaver como SQL Script con DBMS Output habilitado.
-- Esta versión versionada es la plantilla estructural. Para el cotejo exacto de contenido,
-- generar el artefacto privado con tools/phase2/generate_issue62_readonly_delta.ps1.
-- El artefacto privado contiene valores del respaldo y jamás se debe versionar/publicar.
-- No ejecuta DDL, DML, COMMIT, secuencias NEXTVAL ni cambios de esquema.
SET TRANSACTION READ ONLY;

DECLARE
  v_session_user VARCHAR2(128);
  v_current_schema VARCHAR2(128);
  v_service_name VARCHAR2(128);
  v_instance_name VARCHAR2(128);
BEGIN
  v_session_user := SYS_CONTEXT('USERENV','SESSION_USER');
  v_current_schema := SYS_CONTEXT('USERENV','CURRENT_SCHEMA');
  v_service_name := SYS_CONTEXT('USERENV','SERVICE_NAME');
  v_instance_name := SYS_CONTEXT('USERENV','INSTANCE_NAME');
  IF UPPER(v_session_user) <> 'RIESGO_LAVADO'
     OR UPPER(v_current_schema) <> 'RIESGO_LAVADO'
     OR LOWER(v_service_name) <> 'hpprod1'
     OR LOWER(v_instance_name) <> 'hpprod1' THEN
    RAISE_APPLICATION_ERROR(-20061,'I62_WRONG_DATABASE_IDENTITY; no content query was executed');
  END IF;
  DBMS_OUTPUT.PUT_LINE('I62_IDENTITY=PASS');
END;
/

SELECT SYS_CONTEXT('USERENV','SESSION_USER') session_user,
       SYS_CONTEXT('USERENV','CURRENT_SCHEMA') current_schema,
       SYS_CONTEXT('USERENV','SERVICE_NAME') service_name,
       SYS_CONTEXT('USERENV','INSTANCE_NAME') instance_name
  FROM DUAL;

WITH expected AS (
  SELECT 'RL_MR_FAMILIAS_FORMULARIO' object_name FROM DUAL
  UNION ALL
  SELECT 'RL_MR_VERSIONES_FORMULARIO' object_name FROM DUAL
  UNION ALL
  SELECT 'RL_MR_CATALOGOS' object_name FROM DUAL
  UNION ALL
  SELECT 'RL_MR_ELEMENTOS_CATALOGO' object_name FROM DUAL
  UNION ALL
  SELECT 'RL_MR_CATALOGOS_REVISIONES' object_name FROM DUAL
  UNION ALL
  SELECT 'RL_MR_REGLAS_CALCULO' object_name FROM DUAL
  UNION ALL
  SELECT 'RL_MR_RIESGOS' object_name FROM DUAL
  UNION ALL
  SELECT 'RL_MR_EVALUACIONES_RIESGO' object_name FROM DUAL
  UNION ALL
  SELECT 'RL_MR_PROYECCIONES_EVALUACION' object_name FROM DUAL
  UNION ALL
  SELECT 'RL_MR_FLUJOS_EVALUACION' object_name FROM DUAL
  UNION ALL
  SELECT 'RL_MR_CONTROLES_RIESGO' object_name FROM DUAL
  UNION ALL
  SELECT 'RL_MR_EVALUACIONES_CONTROL' object_name FROM DUAL
  UNION ALL
  SELECT 'RL_MR_PLANES' object_name FROM DUAL
  UNION ALL
  SELECT 'RL_MR_ACTIVIDADES' object_name FROM DUAL
  UNION ALL
  SELECT 'RL_MR_EVIDENCIAS' object_name FROM DUAL
  UNION ALL
  SELECT 'RL_MR_EVIDENCIAS_VINCULOS' object_name FROM DUAL
  UNION ALL
  SELECT 'RL_MR_SENALES_ALERTA' object_name FROM DUAL
  UNION ALL
  SELECT 'RL_MR_AUTOMONITOREO' object_name FROM DUAL
  UNION ALL
  SELECT 'RL_MR_FORMULAS' object_name FROM DUAL
  UNION ALL
  SELECT 'RL_MR_FORMULA_VERSIONES' object_name FROM DUAL
  UNION ALL
  SELECT 'RL_MR_FORMULA_USOS' object_name FROM DUAL
  UNION ALL
  SELECT 'RL_MR_FUNCIONES' object_name FROM DUAL
  UNION ALL
  SELECT 'RL_MR_FUNCION_VERSIONES' object_name FROM DUAL
  UNION ALL
  SELECT 'RL_MR_FUNCION_ARGUMENTOS' object_name FROM DUAL
  UNION ALL
  SELECT 'RL_MR_PARAMETROS_CALCULO' object_name FROM DUAL
  UNION ALL
  SELECT 'RL_MR_PARAMETRO_VERSIONES' object_name FROM DUAL
)
SELECT 'TABLE' object_type, e.object_name,
       CASE WHEN o.table_name IS NULL THEN 'MISSING' ELSE 'PRESENT' END object_status
  FROM expected e LEFT JOIN USER_TABLES o ON o.table_name=e.object_name
 ORDER BY e.object_name;

WITH expected AS (
  SELECT 'SEQ_RL_MR_FAMILIAS' object_name FROM DUAL
  UNION ALL
  SELECT 'SEQ_RL_MR_VERSIONES' object_name FROM DUAL
  UNION ALL
  SELECT 'SEQ_RL_MR_CATALOGOS' object_name FROM DUAL
  UNION ALL
  SELECT 'SEQ_RL_MR_CAT_REVISIONES' object_name FROM DUAL
  UNION ALL
  SELECT 'SEQ_RL_MR_ELEMENTOS' object_name FROM DUAL
  UNION ALL
  SELECT 'SEQ_RL_MR_REGLAS' object_name FROM DUAL
  UNION ALL
  SELECT 'SEQ_RL_MR_RIESGOS' object_name FROM DUAL
  UNION ALL
  SELECT 'SEQ_RL_MR_EVALUACIONES' object_name FROM DUAL
  UNION ALL
  SELECT 'SEQ_RL_MR_PROYECCIONES' object_name FROM DUAL
  UNION ALL
  SELECT 'SEQ_RL_MR_FLUJOS' object_name FROM DUAL
  UNION ALL
  SELECT 'SEQ_RL_MR_CONTROLES' object_name FROM DUAL
  UNION ALL
  SELECT 'SEQ_RL_MR_EVAL_CONTROLES' object_name FROM DUAL
  UNION ALL
  SELECT 'SEQ_RL_MR_PLANES' object_name FROM DUAL
  UNION ALL
  SELECT 'SEQ_RL_MR_ACTIVIDADES' object_name FROM DUAL
  UNION ALL
  SELECT 'SEQ_RL_MR_EVIDENCIAS' object_name FROM DUAL
  UNION ALL
  SELECT 'SEQ_RL_MR_EVI_VINCULOS' object_name FROM DUAL
  UNION ALL
  SELECT 'SEQ_RL_MR_SENALES' object_name FROM DUAL
  UNION ALL
  SELECT 'SEQ_RL_MR_AUTOMONITOREO' object_name FROM DUAL
  UNION ALL
  SELECT 'SEQ_RL_MR_FORMULAS' object_name FROM DUAL
  UNION ALL
  SELECT 'SEQ_RL_MR_FORMULA_VERSIONES' object_name FROM DUAL
  UNION ALL
  SELECT 'SEQ_RL_MR_FORMULA_USOS' object_name FROM DUAL
  UNION ALL
  SELECT 'SEQ_RL_MR_FUNCIONES' object_name FROM DUAL
  UNION ALL
  SELECT 'SEQ_RL_MR_FUNCION_VERSIONES' object_name FROM DUAL
  UNION ALL
  SELECT 'SEQ_RL_MR_FUNCION_ARGUMENTOS' object_name FROM DUAL
  UNION ALL
  SELECT 'SEQ_RL_MR_PARAMETROS' object_name FROM DUAL
  UNION ALL
  SELECT 'SEQ_RL_MR_PARAMETRO_VERSIONES' object_name FROM DUAL
)
SELECT 'SEQUENCE' object_type, e.object_name,
       CASE WHEN o.sequence_name IS NULL THEN 'MISSING' ELSE 'PRESENT' END object_status
  FROM expected e LEFT JOIN USER_SEQUENCES o ON o.sequence_name=e.object_name
 ORDER BY e.object_name;

SELECT 'RL_MR_TABLES' object_type, 26 expected_count, COUNT(*) actual_count
  FROM USER_TABLES WHERE table_name LIKE 'RL_MR\_%' ESCAPE '\';
SELECT 'SEQ_RL_MR_SEQUENCES' object_type, 26 expected_count, COUNT(*) actual_count
  FROM USER_SEQUENCES WHERE sequence_name LIKE 'SEQ_RL_MR\_%' ESCAPE '\';
SELECT table_name extra_table FROM USER_TABLES
 WHERE table_name LIKE 'RL_MR\_%' ESCAPE '\'
   AND table_name NOT IN ('RL_MR_FAMILIAS_FORMULARIO','RL_MR_VERSIONES_FORMULARIO','RL_MR_CATALOGOS','RL_MR_ELEMENTOS_CATALOGO','RL_MR_CATALOGOS_REVISIONES','RL_MR_REGLAS_CALCULO','RL_MR_RIESGOS','RL_MR_EVALUACIONES_RIESGO','RL_MR_PROYECCIONES_EVALUACION','RL_MR_FLUJOS_EVALUACION','RL_MR_CONTROLES_RIESGO','RL_MR_EVALUACIONES_CONTROL','RL_MR_PLANES','RL_MR_ACTIVIDADES','RL_MR_EVIDENCIAS','RL_MR_EVIDENCIAS_VINCULOS','RL_MR_SENALES_ALERTA','RL_MR_AUTOMONITOREO','RL_MR_FORMULAS','RL_MR_FORMULA_VERSIONES','RL_MR_FORMULA_USOS','RL_MR_FUNCIONES','RL_MR_FUNCION_VERSIONES','RL_MR_FUNCION_ARGUMENTOS','RL_MR_PARAMETROS_CALCULO','RL_MR_PARAMETRO_VERSIONES')
 ORDER BY table_name;
SELECT sequence_name extra_sequence FROM USER_SEQUENCES
 WHERE sequence_name LIKE 'SEQ_RL_MR\_%' ESCAPE '\'
   AND sequence_name NOT IN ('SEQ_RL_MR_FAMILIAS','SEQ_RL_MR_VERSIONES','SEQ_RL_MR_CATALOGOS','SEQ_RL_MR_CAT_REVISIONES','SEQ_RL_MR_ELEMENTOS','SEQ_RL_MR_REGLAS','SEQ_RL_MR_RIESGOS','SEQ_RL_MR_EVALUACIONES','SEQ_RL_MR_PROYECCIONES','SEQ_RL_MR_FLUJOS','SEQ_RL_MR_CONTROLES','SEQ_RL_MR_EVAL_CONTROLES','SEQ_RL_MR_PLANES','SEQ_RL_MR_ACTIVIDADES','SEQ_RL_MR_EVIDENCIAS','SEQ_RL_MR_EVI_VINCULOS','SEQ_RL_MR_SENALES','SEQ_RL_MR_AUTOMONITOREO','SEQ_RL_MR_FORMULAS','SEQ_RL_MR_FORMULA_VERSIONES','SEQ_RL_MR_FORMULA_USOS','SEQ_RL_MR_FUNCIONES','SEQ_RL_MR_FUNCION_VERSIONES','SEQ_RL_MR_FUNCION_ARGUMENTOS','SEQ_RL_MR_PARAMETROS','SEQ_RL_MR_PARAMETRO_VERSIONES')
 ORDER BY sequence_name;

SELECT table_name, column_id, column_name, data_type, data_length,
       data_precision, data_scale, char_length, char_used, nullable, data_default
  FROM USER_TAB_COLUMNS
 WHERE table_name IN ('RL_MR_FAMILIAS_FORMULARIO','RL_MR_VERSIONES_FORMULARIO','RL_MR_CATALOGOS','RL_MR_ELEMENTOS_CATALOGO','RL_MR_CATALOGOS_REVISIONES','RL_MR_REGLAS_CALCULO','RL_MR_RIESGOS','RL_MR_EVALUACIONES_RIESGO','RL_MR_PROYECCIONES_EVALUACION','RL_MR_FLUJOS_EVALUACION','RL_MR_CONTROLES_RIESGO','RL_MR_EVALUACIONES_CONTROL','RL_MR_PLANES','RL_MR_ACTIVIDADES','RL_MR_EVIDENCIAS','RL_MR_EVIDENCIAS_VINCULOS','RL_MR_SENALES_ALERTA','RL_MR_AUTOMONITOREO','RL_MR_FORMULAS','RL_MR_FORMULA_VERSIONES','RL_MR_FORMULA_USOS','RL_MR_FUNCIONES','RL_MR_FUNCION_VERSIONES','RL_MR_FUNCION_ARGUMENTOS','RL_MR_PARAMETROS_CALCULO','RL_MR_PARAMETRO_VERSIONES')
 ORDER BY table_name, column_id;

WITH expected AS (
  SELECT 'PK_RL_MR_CAT_REV' constraint_name FROM DUAL UNION ALL
  SELECT 'FK_RL_MR_CAT_REV_CAT' FROM DUAL UNION ALL
  SELECT 'UQ_RL_MR_CAT_REV_VER' FROM DUAL UNION ALL
  SELECT 'CK_RL_MR_CAT_REV_VER' FROM DUAL UNION ALL
  SELECT 'CK_RL_MR_CAT_REV_HASH' FROM DUAL
)
SELECT e.constraint_name,
       NVL(c.constraint_type,'MISSING') constraint_type,
       NVL(c.status,'MISSING') status,
       NVL(c.validated,'MISSING') validated,
       c.table_name, c.r_constraint_name, cc.column_name, cc.position
  FROM expected e LEFT JOIN USER_CONSTRAINTS c ON c.constraint_name=e.constraint_name
  LEFT JOIN USER_CONS_COLUMNS cc ON cc.constraint_name=c.constraint_name
 ORDER BY e.constraint_name, cc.position;

SELECT constraint_name, table_name, constraint_type, status, validated,
       r_constraint_name, delete_rule
  FROM USER_CONSTRAINTS
 WHERE table_name LIKE 'RL_MR\_%' ESCAPE '\'
 ORDER BY table_name, constraint_name;
SELECT constraint_name, table_name, column_name, position
  FROM USER_CONS_COLUMNS
 WHERE table_name LIKE 'RL_MR\_%' ESCAPE '\'
 ORDER BY table_name, constraint_name, position;

SELECT i.index_name, i.table_name, i.status, i.uniqueness,
       c.column_position, c.column_name, c.descend
  FROM USER_INDEXES i LEFT JOIN USER_IND_COLUMNS c ON c.index_name=i.index_name
 WHERE i.index_name='IDX_RL_MR_CAT_REV_LATEST'
 ORDER BY c.column_position;
SELECT i.index_name, i.table_name, i.status, i.uniqueness,
       c.column_position, c.column_name, c.descend
  FROM USER_INDEXES i LEFT JOIN USER_IND_COLUMNS c ON c.index_name=i.index_name
 WHERE i.table_name LIKE 'RL_MR\_%' ESCAPE '\'
 ORDER BY i.table_name, i.index_name, c.column_position;

SELECT object_type, object_name, status
  FROM USER_OBJECTS
 WHERE (object_name LIKE 'RL_MR\_%' ESCAPE '\'
        OR object_name LIKE 'SEQ_RL_MR\_%' ESCAPE '\'
        OR object_name='IDX_RL_MR_CAT_REV_LATEST')
   AND status <> 'VALID'
 ORDER BY object_type, object_name;

-- Oracle 11g reports descending keys through USER_IND_COLUMNS.DESCEND.
SELECT i.index_name, i.table_name, ic.column_position, ic.column_name, ic.descend
  FROM USER_INDEXES i
  JOIN USER_IND_COLUMNS ic ON ic.index_name=i.index_name AND ic.table_name=i.table_name
 WHERE i.index_name='IDX_RL_MR_CAT_REV_LATEST'
 ORDER BY ic.column_position;

SELECT sequence_name, min_value, max_value, increment_by, cycle_flag,
       order_flag, cache_size, last_number
  FROM USER_SEQUENCES
 WHERE sequence_name LIKE 'SEQ_RL_MR\_%' ESCAPE '\'
 ORDER BY sequence_name;

-- Conteo actual por tabla RL_MR sin leer ni mostrar valores institucionales.
DECLARE
  v_rows NUMBER;
  v_table_count NUMBER;
  v_bad NUMBER;
  v_parent_table VARCHAR2(128);
  v_parent_column VARCHAR2(128);
  v_child_column VARCHAR2(128);
  v_predicate VARCHAR2(16000);
  v_nonnull VARCHAR2(8000);
  v_sql VARCHAR2(32767);
BEGIN
  FOR t IN (SELECT table_name FROM USER_TABLES
             WHERE table_name LIKE 'RL_MR\_%' ESCAPE '\'
             ORDER BY table_name) LOOP
    EXECUTE IMMEDIATE 'SELECT COUNT(*) FROM '||DBMS_ASSERT.SIMPLE_SQL_NAME(t.table_name) INTO v_rows;
    DBMS_OUTPUT.PUT_LINE('RL_MR_ROW_COUNT|'||t.table_name||'|'||TO_CHAR(v_rows));
  END LOOP;

  FOR fk IN (SELECT constraint_name, r_constraint_name, table_name
               FROM USER_CONSTRAINTS
              WHERE constraint_type='R' AND table_name LIKE 'RL_MR\_%' ESCAPE '\'
              ORDER BY table_name, constraint_name) LOOP
    SELECT table_name INTO v_parent_table FROM USER_CONSTRAINTS
     WHERE constraint_name=fk.r_constraint_name AND constraint_type IN ('P','U');
    v_predicate := '';
    v_nonnull := '';
    FOR child_col IN (SELECT column_name, position FROM USER_CONS_COLUMNS
                       WHERE constraint_name=fk.constraint_name ORDER BY position) LOOP
      SELECT column_name INTO v_parent_column FROM USER_CONS_COLUMNS
       WHERE constraint_name=fk.r_constraint_name AND position=child_col.position;
      v_child_column := child_col.column_name;
      IF v_predicate IS NOT NULL AND LENGTH(v_predicate)>0 THEN
        v_predicate := v_predicate||' AND ';
        v_nonnull := v_nonnull||' AND ';
      END IF;
      v_predicate := v_predicate||'p.'||DBMS_ASSERT.SIMPLE_SQL_NAME(v_parent_column)||'=c.'||DBMS_ASSERT.SIMPLE_SQL_NAME(v_child_column);
      v_nonnull := v_nonnull||'c.'||DBMS_ASSERT.SIMPLE_SQL_NAME(v_child_column)||' IS NOT NULL';
    END LOOP;
    v_sql := 'SELECT COUNT(*) FROM '||DBMS_ASSERT.SIMPLE_SQL_NAME(fk.table_name)||' c WHERE '||v_nonnull||
             ' AND NOT EXISTS (SELECT 1 FROM '||DBMS_ASSERT.SIMPLE_SQL_NAME(v_parent_table)||' p WHERE '||v_predicate||')';
    EXECUTE IMMEDIATE v_sql INTO v_bad;
    DBMS_OUTPUT.PUT_LINE('FOREIGN_KEY_ORPHANS|'||fk.constraint_name||'|'||TO_CHAR(v_bad));
  END LOOP;

  SELECT COUNT(*) INTO v_table_count FROM USER_TABLES
   WHERE table_name='RL_MR_CATALOGOS_REVISIONES';
  IF v_table_count=1 THEN
    EXECUTE IMMEDIATE 'SELECT COUNT(*) FROM RL_MR_CATALOGOS_REVISIONES WHERE CREV_ID IS NULL OR CREV_CATALOGO_ID IS NULL OR CREV_VERSION<1 OR CREV_HASH IS NULL OR LENGTH(CREV_HASH)<>64 OR CREV_SNAPSHOT_JSON IS NULL OR CREV_USR_ID IS NULL OR CREV_FECHA IS NULL' INTO v_bad;
    DBMS_OUTPUT.PUT_LINE('INVALID_REVISION_ROWS|'||TO_CHAR(v_bad));
    EXECUTE IMMEDIATE 'SELECT COUNT(*) FROM (SELECT CREV_ID FROM RL_MR_CATALOGOS_REVISIONES GROUP BY CREV_ID HAVING COUNT(*)>1)' INTO v_bad;
    DBMS_OUTPUT.PUT_LINE('DUPLICATE_REVISION_IDS|'||TO_CHAR(v_bad));
    EXECUTE IMMEDIATE 'SELECT COUNT(*) FROM (SELECT CREV_CATALOGO_ID, CREV_VERSION FROM RL_MR_CATALOGOS_REVISIONES GROUP BY CREV_CATALOGO_ID, CREV_VERSION HAVING COUNT(*)>1)' INTO v_bad;
    DBMS_OUTPUT.PUT_LINE('DUPLICATE_CATALOG_VERSIONS|'||TO_CHAR(v_bad));
    EXECUTE IMMEDIATE 'SELECT COUNT(*) FROM RL_MR_CATALOGOS_REVISIONES r WHERE NOT EXISTS (SELECT 1 FROM RL_MR_CATALOGOS c WHERE c.CAT_ID=r.CREV_CATALOGO_ID)' INTO v_bad;
    DBMS_OUTPUT.PUT_LINE('ORPHAN_CATALOG_REVISIONS|'||TO_CHAR(v_bad));
  ELSE
    DBMS_OUTPUT.PUT_LINE('REVISION_TABLE_STATUS|MISSING');
  END IF;
END;
/
