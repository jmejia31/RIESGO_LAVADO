-- Issue #62 / punto 11. Read-only precheck. Oracle 11g compatible.
-- Run from the target schema; no credentials or institution-specific values.
SET SERVEROUTPUT ON SIZE UNLIMITED
SET DEFINE OFF
WHENEVER SQLERROR EXIT SQL.SQLCODE ROLLBACK

PROMPT === MR catalog revision history precheck (READ ONLY) ===
DECLARE
  v_session VARCHAR2(128) := SYS_CONTEXT('USERENV','SESSION_USER');
  v_schema  VARCHAR2(128) := SYS_CONTEXT('USERENV','CURRENT_SCHEMA');
  v_count   NUMBER;
  v_precision NUMBER;
  v_scale NUMBER;
  v_length NUMBER;
  v_type VARCHAR2(30);
  v_nullable VARCHAR2(1);
  v_data_type VARCHAR2(128);
  v_char_used VARCHAR2(1);
  v_default VARCHAR2(32767);
  v_default_cursor INTEGER := NULL;
  v_default_result INTEGER;
  v_default_length INTEGER;
BEGIN
  IF v_session <> v_schema THEN
    RAISE_APPLICATION_ERROR(-20601,'Precheck blocked: SESSION_USER and CURRENT_SCHEMA differ.');
  END IF;

  SELECT COUNT(*) INTO v_count FROM USER_TABLES WHERE TABLE_NAME='RL_MR_CATALOGOS';
  IF v_count <> 1 THEN
    RAISE_APPLICATION_ERROR(-20602,'Precheck blocked: RL_MR_CATALOGOS is missing from the current schema.');
  END IF;

  SELECT DATA_TYPE, DATA_PRECISION, DATA_SCALE, NULLABLE
    INTO v_data_type, v_precision, v_scale, v_nullable
    FROM USER_TAB_COLUMNS WHERE TABLE_NAME='RL_MR_CATALOGOS' AND COLUMN_NAME='CAT_ID';
  IF v_data_type <> 'NUMBER' OR v_precision <> 15 OR NVL(v_scale,0) <> 0 OR v_nullable <> 'N' THEN
    RAISE_APPLICATION_ERROR(-20603,'Precheck blocked: RL_MR_CATALOGOS.CAT_ID does not match NUMBER(15) NOT NULL.');
  END IF;

  SELECT COUNT(*) INTO v_count
    FROM USER_CONSTRAINTS c
    JOIN USER_CONS_COLUMNS cc ON cc.CONSTRAINT_NAME=c.CONSTRAINT_NAME
   WHERE c.TABLE_NAME='RL_MR_CATALOGOS' AND c.CONSTRAINT_TYPE='P'
     AND c.STATUS='ENABLED' AND c.VALIDATED='VALIDATED'
     AND cc.COLUMN_NAME='CAT_ID' AND cc.POSITION=1
     AND (SELECT COUNT(*) FROM USER_CONS_COLUMNS allcc WHERE allcc.CONSTRAINT_NAME=c.CONSTRAINT_NAME)=1;
  IF v_count <> 1 THEN
    RAISE_APPLICATION_ERROR(-20604,'Precheck blocked: CAT_ID must be the validated single-column primary key.');
  END IF;

  SELECT COUNT(*) INTO v_count FROM USER_OBJECTS
   WHERE OBJECT_NAME='RL_MR_CATALOGOS_REVISIONES' AND OBJECT_TYPE='TABLE';
  IF v_count=1 THEN
    SELECT COUNT(*) INTO v_count FROM USER_TAB_COLUMNS
     WHERE TABLE_NAME='RL_MR_CATALOGOS_REVISIONES';
    IF v_count<>7 THEN
      RAISE_APPLICATION_ERROR(-20605,'Precheck blocked: revision table has an unexpected column count.');
    END IF;
    FOR c IN (
      SELECT 'CREV_ID' n,'NUMBER' t,15 p,0 l,'N' nullable FROM DUAL UNION ALL
      SELECT 'CREV_CATALOGO_ID','NUMBER',15,0,'N' FROM DUAL UNION ALL
      SELECT 'CREV_VERSION','NUMBER',10,0,'N' FROM DUAL UNION ALL
      SELECT 'CREV_HASH','VARCHAR2',NULL,64,'N' FROM DUAL UNION ALL
      SELECT 'CREV_SNAPSHOT_JSON','CLOB',NULL,NULL,'N' FROM DUAL UNION ALL
      SELECT 'CREV_USR_ID','NUMBER',10,0,'N' FROM DUAL UNION ALL
      SELECT 'CREV_FECHA','DATE',NULL,NULL,'N' FROM DUAL
    ) LOOP
      BEGIN
        SELECT DATA_TYPE, DATA_PRECISION, DATA_SCALE, CHAR_LENGTH, NULLABLE, CHAR_USED
          INTO v_data_type, v_precision, v_scale, v_length, v_nullable, v_char_used
          FROM USER_TAB_COLUMNS
         WHERE TABLE_NAME='RL_MR_CATALOGOS_REVISIONES' AND COLUMN_NAME=c.n;
      EXCEPTION WHEN NO_DATA_FOUND THEN
        RAISE_APPLICATION_ERROR(-20606,'Precheck blocked: missing revision column '||c.n||'.');
      END;
      IF v_data_type<>c.t OR v_nullable<>c.nullable
         OR (c.t='NUMBER' AND (v_precision<>c.p OR NVL(v_scale,0)<>c.l))
         OR (c.t='VARCHAR2' AND (v_length<>c.l OR v_char_used<>'C')) THEN
        RAISE_APPLICATION_ERROR(-20607,'Precheck blocked: incompatible revision column '||c.n||'.');
      END IF;
    END LOOP;

    v_default_cursor:=DBMS_SQL.OPEN_CURSOR;
    DBMS_SQL.PARSE(v_default_cursor,
      'SELECT DATA_DEFAULT FROM USER_TAB_COLUMNS WHERE TABLE_NAME=:table_name AND COLUMN_NAME=:column_name',
      DBMS_SQL.NATIVE);
    DBMS_SQL.BIND_VARIABLE(v_default_cursor,':table_name','RL_MR_CATALOGOS_REVISIONES');
    DBMS_SQL.BIND_VARIABLE(v_default_cursor,':column_name','CREV_FECHA');
    DBMS_SQL.DEFINE_COLUMN_LONG(v_default_cursor,1);
    v_default_result:=DBMS_SQL.EXECUTE(v_default_cursor);
    IF DBMS_SQL.FETCH_ROWS(v_default_cursor)>0 THEN
      DBMS_SQL.COLUMN_VALUE_LONG(v_default_cursor,1,32767,0,v_default,v_default_length);
    END IF;
    DBMS_SQL.CLOSE_CURSOR(v_default_cursor);
    IF UPPER(REGEXP_REPLACE(v_default,'[[:space:]()]',''))<>'SYSDATE' THEN
      RAISE_APPLICATION_ERROR(-20609,'Precheck blocked: CREV_FECHA must default to SYSDATE.');
    END IF;
  ELSE
    SELECT COUNT(*) INTO v_count FROM USER_OBJECTS
     WHERE OBJECT_NAME='RL_MR_CATALOGOS_REVISIONES';
    IF v_count>0 THEN
      RAISE_APPLICATION_ERROR(-20608,'Precheck blocked: incompatible homonymous object RL_MR_CATALOGOS_REVISIONES exists.');
    END IF;
  END IF;

  DBMS_OUTPUT.PUT_LINE('MR_CATALOG_REVISION_PRECHECK=PASS');
  DBMS_OUTPUT.PUT_LINE('SESSION_USER='||v_session||'; CURRENT_SCHEMA='||v_schema);
EXCEPTION WHEN OTHERS THEN
  IF v_default_cursor IS NOT NULL AND DBMS_SQL.IS_OPEN(v_default_cursor) THEN DBMS_SQL.CLOSE_CURSOR(v_default_cursor); END IF;
  RAISE;
END;
/

SELECT COUNT(*) AS CATALOG_HEADER_ROWS FROM RL_MR_CATALOGOS;
SELECT COUNT(*) AS REVISION_ROWS FROM USER_TABLES t
 WHERE t.TABLE_NAME='RL_MR_CATALOGOS_REVISIONES';
