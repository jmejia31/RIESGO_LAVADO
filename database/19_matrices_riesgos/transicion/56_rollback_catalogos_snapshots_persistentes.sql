-- Rollback for transition 55. Refuse to discard institutional history.
DECLARE
  v_rows NUMBER;
BEGIN
  SELECT COUNT(*) INTO v_rows FROM RL_MR_CATALOGOS_REVISIONES;
  IF v_rows <> 0 THEN
    RAISE_APPLICATION_ERROR(-20255, 'Rollback blocked: catalog revisions exist; preserve history and migrate forward.');
  END IF;
END;
/

DROP TABLE RL_MR_CATALOGOS_REVISIONES CASCADE CONSTRAINTS PURGE;
DROP SEQUENCE SEQ_RL_MR_CAT_REVISIONES;
