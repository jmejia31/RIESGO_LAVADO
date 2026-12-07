-- Issue #65 / publication of calculation resources. Read-only Oracle 11g precheck.
SET SERVEROUTPUT ON
SET DEFINE OFF
WHENEVER SQLERROR EXIT SQL.SQLCODE ROLLBACK
DECLARE
  v_missing NUMBER := 0;
BEGIN
  FOR x IN (
    SELECT 'RL_MR_FORMULA_VERSIONES' object_name FROM dual UNION ALL
    SELECT 'RL_MR_FUNCION_VERSIONES' FROM dual UNION ALL
    SELECT 'RL_MR_PARAMETRO_VERSIONES' FROM dual UNION ALL
    SELECT 'RL_MR_CATALOGOS_REVISIONES' FROM dual UNION ALL
    SELECT 'RL_USUARIOS' FROM dual
  ) LOOP
    SELECT COUNT(*) INTO v_missing FROM USER_TABLES WHERE TABLE_NAME=x.object_name;
    IF v_missing=0 THEN RAISE_APPLICATION_ERROR(-20650,'Required base object missing: '||x.object_name); END IF;
  END LOOP;
  DBMS_OUTPUT.PUT_LINE('PRECHECK=PASS base resource and catalog revision objects exist');
END;
/
