-- Issue #62 / puntos 06-11. Additive, idempotent Oracle 11g migration.
-- Manual package only. Never include from automatic installation masters.
-- DDL auto-commits in Oracle; recover by re-running only after the precheck passes.
SET SERVEROUTPUT ON SIZE UNLIMITED
SET DEFINE OFF
WHENEVER SQLERROR EXIT SQL.SQLCODE ROLLBACK
-- Inline the database precheck: SQL*Plus SP2 errors from @@ are not SQLERROR and can be ignored by clients feeding stdin.
-- Keep this block synchronized with 59_precheck_catalog_revision_history.sql.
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

PROMPT === Apply catalog revision history (additive / fail-closed) ===
DECLARE
  v_table_count NUMBER;
BEGIN
  SELECT COUNT(*) INTO v_table_count FROM USER_TABLES WHERE TABLE_NAME='RL_MR_CATALOGOS_REVISIONES';
  IF v_table_count=0 THEN
    EXECUTE IMMEDIATE q'[
      CREATE TABLE RL_MR_CATALOGOS_REVISIONES (
        CREV_ID NUMBER(15) NOT NULL,
        CREV_CATALOGO_ID NUMBER(15) NOT NULL,
        CREV_VERSION NUMBER(10) NOT NULL,
        CREV_HASH VARCHAR2(64 CHAR) NOT NULL,
        CREV_SNAPSHOT_JSON CLOB NOT NULL,
        CREV_USR_ID NUMBER(10) NOT NULL,
        CREV_FECHA DATE DEFAULT SYSDATE NOT NULL
      )]';
  END IF;
END;
/

DECLARE
  v_count NUMBER;
  v_max_id NUMBER;
  v_start NUMBER;
  v_increment NUMBER;
  v_min NUMBER;
  v_cycle VARCHAR2(1);
  v_order VARCHAR2(1);
  v_cache NUMBER;
  v_last NUMBER;
  v_duplicate NUMBER;
  v_invalid NUMBER;
  v_orphans NUMBER;
  v_rows NUMBER;

  FUNCTION check_text(p_name VARCHAR2) RETURN VARCHAR2 IS
    v_cursor INTEGER := NULL;
    v_result INTEGER;
    v_text VARCHAR2(32767);
    v_length INTEGER;
  BEGIN
    v_cursor := DBMS_SQL.OPEN_CURSOR;
    DBMS_SQL.PARSE(v_cursor,
      'SELECT SEARCH_CONDITION FROM USER_CONSTRAINTS WHERE CONSTRAINT_NAME=:constraint_name',
      DBMS_SQL.NATIVE);
    DBMS_SQL.BIND_VARIABLE(v_cursor, ':constraint_name', p_name);
    DBMS_SQL.DEFINE_COLUMN_LONG(v_cursor, 1);
    v_result := DBMS_SQL.EXECUTE(v_cursor);
    IF DBMS_SQL.FETCH_ROWS(v_cursor)>0 THEN
      DBMS_SQL.COLUMN_VALUE_LONG(v_cursor,1,32767,0,v_text,v_length);
    END IF;
    DBMS_SQL.CLOSE_CURSOR(v_cursor);
    RETURN UPPER(REGEXP_REPLACE(v_text,'["[:space:]()]',''));
  EXCEPTION WHEN OTHERS THEN
    IF v_cursor IS NOT NULL AND DBMS_SQL.IS_OPEN(v_cursor) THEN DBMS_SQL.CLOSE_CURSOR(v_cursor); END IF;
    RAISE;
  END;

  FUNCTION descending_index_expression(p_name VARCHAR2, p_position NUMBER) RETURN VARCHAR2 IS
    v_cursor INTEGER := NULL;
    v_result INTEGER;
    v_text VARCHAR2(32767);
    v_length INTEGER;
  BEGIN
    v_cursor := DBMS_SQL.OPEN_CURSOR;
    DBMS_SQL.PARSE(v_cursor,
      'SELECT COLUMN_EXPRESSION FROM USER_IND_EXPRESSIONS WHERE INDEX_NAME=:index_name AND COLUMN_POSITION=:column_position',
      DBMS_SQL.NATIVE);
    DBMS_SQL.BIND_VARIABLE(v_cursor, ':index_name', p_name);
    DBMS_SQL.BIND_VARIABLE(v_cursor, ':column_position', p_position);
    DBMS_SQL.DEFINE_COLUMN_LONG(v_cursor, 1);
    v_result := DBMS_SQL.EXECUTE(v_cursor);
    IF DBMS_SQL.FETCH_ROWS(v_cursor)>0 THEN
      DBMS_SQL.COLUMN_VALUE_LONG(v_cursor,1,32767,0,v_text,v_length);
    END IF;
    DBMS_SQL.CLOSE_CURSOR(v_cursor);
    RETURN UPPER(REGEXP_REPLACE(v_text,'["[:space:]()]',''));
  EXCEPTION WHEN OTHERS THEN
    IF v_cursor IS NOT NULL AND DBMS_SQL.IS_OPEN(v_cursor) THEN DBMS_SQL.CLOSE_CURSOR(v_cursor); END IF;
    RAISE;
  END;

  PROCEDURE ensure_constraint(
    p_name VARCHAR2, p_type CHAR, p_columns VARCHAR2, p_ddl VARCHAR2,
    p_check_text VARCHAR2 DEFAULT NULL, p_parent_table VARCHAR2 DEFAULT NULL
  ) IS
    v_count NUMBER;
    v_type CHAR(1);
    v_status VARCHAR2(8);
    v_validated VARCHAR2(13);
    v_parent VARCHAR2(128);
    v_parent_constraint VARCHAR2(128);
    v_parent_columns VARCHAR2(4000) := '';
    v_columns VARCHAR2(4000) := '';
  BEGIN
    SELECT COUNT(*) INTO v_count FROM USER_CONSTRAINTS WHERE CONSTRAINT_NAME=p_name;
    IF v_count=0 THEN
      EXECUTE IMMEDIATE p_ddl;
      RETURN;
    END IF;

    SELECT CONSTRAINT_TYPE, STATUS, VALIDATED, R_CONSTRAINT_NAME
      INTO v_type, v_status, v_validated, v_parent_constraint
      FROM USER_CONSTRAINTS
     WHERE CONSTRAINT_NAME=p_name AND TABLE_NAME='RL_MR_CATALOGOS_REVISIONES';
    IF v_type<>p_type OR v_status<>'ENABLED' OR v_validated<>'VALIDATED' THEN
      RAISE_APPLICATION_ERROR(-20620,'Incompatible or unvalidated constraint: '||p_name||'.');
    END IF;

    FOR c IN (SELECT COLUMN_NAME FROM USER_CONS_COLUMNS
               WHERE CONSTRAINT_NAME=p_name ORDER BY POSITION) LOOP
      IF v_columns IS NOT NULL AND LENGTH(v_columns)>0 THEN v_columns:=v_columns||','; END IF;
      v_columns:=v_columns||c.COLUMN_NAME;
    END LOOP;
    IF v_columns<>p_columns THEN
      RAISE_APPLICATION_ERROR(-20621,'Constraint columns differ: '||p_name||'.');
    END IF;
    IF p_parent_table IS NOT NULL THEN
      SELECT TABLE_NAME INTO v_parent
        FROM USER_CONSTRAINTS
       WHERE CONSTRAINT_NAME=v_parent_constraint AND CONSTRAINT_TYPE='P';
      FOR c IN (SELECT COLUMN_NAME FROM USER_CONS_COLUMNS
                 WHERE CONSTRAINT_NAME=v_parent_constraint ORDER BY POSITION) LOOP
        IF LENGTH(v_parent_columns)>0 THEN v_parent_columns:=v_parent_columns||','; END IF;
        v_parent_columns:=v_parent_columns||c.COLUMN_NAME;
      END LOOP;
      IF v_parent<>p_parent_table OR v_parent_columns<>'CAT_ID' THEN
        RAISE_APPLICATION_ERROR(-20622,'Foreign key must reference the catalog CAT_ID primary key: '||p_name||'.');
      END IF;
    END IF;
    IF p_check_text IS NOT NULL AND check_text(p_name)<>p_check_text THEN
      RAISE_APPLICATION_ERROR(-20623,'Check constraint expression differs: '||p_name||'.');
    END IF;
  END;

  PROCEDURE ensure_revision_index IS
    v_count NUMBER;
    v_table VARCHAR2(128);
    v_status VARCHAR2(8);
    v_unique VARCHAR2(9);
    v_columns VARCHAR2(4000) := '';
  BEGIN
    SELECT COUNT(*) INTO v_count FROM USER_INDEXES WHERE INDEX_NAME='IDX_RL_MR_CAT_REV_LATEST';
    IF v_count=0 THEN
      EXECUTE IMMEDIATE 'CREATE INDEX IDX_RL_MR_CAT_REV_LATEST ON RL_MR_CATALOGOS_REVISIONES (CREV_CATALOGO_ID, CREV_VERSION DESC)';
      RETURN;
    END IF;
    SELECT TABLE_NAME, STATUS, UNIQUENESS INTO v_table, v_status, v_unique
      FROM USER_INDEXES WHERE INDEX_NAME='IDX_RL_MR_CAT_REV_LATEST';
    FOR c IN (SELECT COLUMN_NAME, DESCEND, COLUMN_POSITION FROM USER_IND_COLUMNS
               WHERE INDEX_NAME='IDX_RL_MR_CAT_REV_LATEST' ORDER BY COLUMN_POSITION) LOOP
      IF LENGTH(v_columns)>0 THEN v_columns:=v_columns||','; END IF;
      IF c.DESCEND='ASC' THEN
        v_columns:=v_columns||c.COLUMN_NAME||':ASC';
      ELSE
        v_columns:=v_columns||descending_index_expression('IDX_RL_MR_CAT_REV_LATEST',c.COLUMN_POSITION)||':DESC';
      END IF;
    END LOOP;
    IF v_table<>'RL_MR_CATALOGOS_REVISIONES' OR v_status<>'VALID' OR v_unique<>'NONUNIQUE'
       OR v_columns<>'CREV_CATALOGO_ID:ASC,CREV_VERSION:DESC' THEN
      RAISE_APPLICATION_ERROR(-20624,'Incompatible homonymous index IDX_RL_MR_CAT_REV_LATEST: table='||v_table||'; status='||v_status||'; uniqueness='||v_unique||'; columns='||v_columns||'.');
    END IF;
  END;

BEGIN
  -- Validate existing rows before adding constraints. No row is updated or deleted.
  SELECT COUNT(*) INTO v_invalid FROM RL_MR_CATALOGOS_REVISIONES
   WHERE CREV_ID IS NULL OR CREV_CATALOGO_ID IS NULL OR CREV_VERSION IS NULL
      OR CREV_VERSION<1 OR CREV_HASH IS NULL OR LENGTH(CREV_HASH)<>64
      OR CREV_SNAPSHOT_JSON IS NULL OR CREV_USR_ID IS NULL OR CREV_FECHA IS NULL;
  IF v_invalid>0 THEN RAISE_APPLICATION_ERROR(-20625,'Revision rows violate the target not-null/hash/version contract.'); END IF;
  SELECT COUNT(*) INTO v_duplicate FROM (SELECT CREV_ID FROM RL_MR_CATALOGOS_REVISIONES GROUP BY CREV_ID HAVING COUNT(*)>1);
  IF v_duplicate>0 THEN RAISE_APPLICATION_ERROR(-20626,'Duplicate CREV_ID values block the migration.'); END IF;
  SELECT COUNT(*) INTO v_duplicate FROM (SELECT CREV_CATALOGO_ID,CREV_VERSION FROM RL_MR_CATALOGOS_REVISIONES GROUP BY CREV_CATALOGO_ID,CREV_VERSION HAVING COUNT(*)>1);
  IF v_duplicate>0 THEN RAISE_APPLICATION_ERROR(-20627,'Duplicate catalog revision numbers block the migration.'); END IF;
  SELECT COUNT(*) INTO v_orphans FROM RL_MR_CATALOGOS_REVISIONES r
   WHERE NOT EXISTS (SELECT 1 FROM RL_MR_CATALOGOS c WHERE c.CAT_ID=r.CREV_CATALOGO_ID);
  IF v_orphans>0 THEN RAISE_APPLICATION_ERROR(-20628,'Orphan catalog revisions block the migration.'); END IF;

  ensure_constraint('PK_RL_MR_CAT_REV','P','CREV_ID',
    'ALTER TABLE RL_MR_CATALOGOS_REVISIONES ADD CONSTRAINT PK_RL_MR_CAT_REV PRIMARY KEY (CREV_ID) ENABLE VALIDATE');
  ensure_constraint('FK_RL_MR_CAT_REV_CAT','R','CREV_CATALOGO_ID',
    'ALTER TABLE RL_MR_CATALOGOS_REVISIONES ADD CONSTRAINT FK_RL_MR_CAT_REV_CAT FOREIGN KEY (CREV_CATALOGO_ID) REFERENCES RL_MR_CATALOGOS (CAT_ID) ENABLE VALIDATE',NULL,'RL_MR_CATALOGOS');
  ensure_constraint('UQ_RL_MR_CAT_REV_VER','U','CREV_CATALOGO_ID,CREV_VERSION',
    'ALTER TABLE RL_MR_CATALOGOS_REVISIONES ADD CONSTRAINT UQ_RL_MR_CAT_REV_VER UNIQUE (CREV_CATALOGO_ID,CREV_VERSION) ENABLE VALIDATE');
  ensure_constraint('CK_RL_MR_CAT_REV_VER','C','CREV_VERSION',
    'ALTER TABLE RL_MR_CATALOGOS_REVISIONES ADD CONSTRAINT CK_RL_MR_CAT_REV_VER CHECK (CREV_VERSION >= 1) ENABLE VALIDATE','CREV_VERSION>=1');
  ensure_constraint('CK_RL_MR_CAT_REV_HASH','C','CREV_HASH',
    'ALTER TABLE RL_MR_CATALOGOS_REVISIONES ADD CONSTRAINT CK_RL_MR_CAT_REV_HASH CHECK (LENGTH(CREV_HASH) = 64) ENABLE VALIDATE','LENGTHCREV_HASH=64');

  ensure_revision_index;

  SELECT COUNT(*) INTO v_count FROM USER_SEQUENCES WHERE SEQUENCE_NAME='SEQ_RL_MR_CAT_REVISIONES';
  SELECT NVL(MAX(CREV_ID),0) INTO v_max_id FROM RL_MR_CATALOGOS_REVISIONES;
  IF v_count=0 THEN
    IF v_max_id>=999999999999999 THEN
      RAISE_APPLICATION_ERROR(-20629,'CREV_ID range exhausted; sequence was not created.');
    END IF;
    v_start:=v_max_id+1;
    EXECUTE IMMEDIATE 'CREATE SEQUENCE SEQ_RL_MR_CAT_REVISIONES START WITH '||
      TO_CHAR(v_start,'FM9999999999999990','NLS_NUMERIC_CHARACTERS=''.,''')||
      ' INCREMENT BY 1 MINVALUE 1 NOCYCLE NOCACHE NOORDER';
  ELSE
    SELECT INCREMENT_BY, MIN_VALUE, CYCLE_FLAG, ORDER_FLAG, CACHE_SIZE, LAST_NUMBER
      INTO v_increment, v_min, v_cycle, v_order, v_cache, v_last
      FROM USER_SEQUENCES WHERE SEQUENCE_NAME='SEQ_RL_MR_CAT_REVISIONES';
    IF v_increment<>1 OR v_min<>1 OR v_cycle<>'N' OR v_order<>'N' OR v_cache<>0 OR v_last<=v_max_id THEN
      RAISE_APPLICATION_ERROR(-20630,'Existing revision sequence is incompatible or may collide; do not restart it.');
    END IF;
  END IF;

  DBMS_OUTPUT.PUT_LINE('MR_CATALOG_REVISION_MIGRATION=APPLIED_OR_ALREADY_CURRENT');
  SELECT COUNT(*) INTO v_rows FROM RL_MR_CATALOGOS_REVISIONES;
  DBMS_OUTPUT.PUT_LINE('REVISION_ROWS_PRESERVED='||TO_CHAR(v_rows));
END;
/
