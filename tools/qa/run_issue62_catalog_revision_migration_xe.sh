#!/usr/bin/env bash
set -euo pipefail
export MSYS_NO_PATHCONV=1

image="${ORACLE_XE_IMAGE:-gvenzl/oracle-xe:11.2.0.2-faststart}"
if [[ -n "${ISSUE62_XE_CONTAINER_NAME:-}" ]]; then
  container_id="$(docker ps --filter "name=${ISSUE62_XE_CONTAINER_NAME}" --format '{{.ID}} {{.Names}}' | awk -v expected="${ISSUE62_XE_CONTAINER_NAME}" '$2 == expected { print $1; exit }')"
  if [[ -n "$container_id" && "$(docker inspect --format '{{.Config.Image}}' "$container_id")" != "$image" ]]; then
    echo "ISSUE62_XE_CONTAINER_IMAGE_MISMATCH name=${ISSUE62_XE_CONTAINER_NAME}" >&2
    exit 2
  fi
else
  container_id="$(docker ps --filter "ancestor=${image}" --format '{{.ID}}' | head -n 1)"
fi
if [[ -z "$container_id" ]]; then
  echo "ISSUE62_XE_CONTAINER_NOT_FOUND image=${image}" >&2
  docker ps --format '{{.ID}} {{.Image}} {{.Names}}' >&2
  exit 2
fi

remote_dir=/tmp/issue62-catalog-revision
docker exec "$container_id" mkdir -p "$remote_dir"
workspace_path="$GITHUB_WORKSPACE"
runner_temp_path="$RUNNER_TEMP"
if command -v cygpath >/dev/null 2>&1; then
  workspace_path="$(cygpath -m "$GITHUB_WORKSPACE")"
  runner_temp_path="$(cygpath -m "$RUNNER_TEMP")"
fi
for file in \
  tools/qa/issue62_catalog_revision_migration_xe.sql \
  database/19_matrices_riesgos/transicion/59_precheck_catalog_revision_history.sql \
  database/19_matrices_riesgos/transicion/59_apply_catalog_revision_history.sql \
  database/19_matrices_riesgos/transicion/61_postcheck_catalog_revision_history.sql \
  database/19_matrices_riesgos/transicion/56_rollback_catalogos_snapshots_persistentes.sql; do
  docker cp "$workspace_path/$file" "$container_id:$remote_dir/$(basename "$file")"
done

run_sql() {
  docker exec "$container_id" sqlplus -L -s "$1" "@$remote_dir/$2"
}
run_temp_sql() {
  docker cp "$runner_temp_path/$2" "$container_id:$remote_dir/$2"
  run_sql "$1" "$2"
}
test_schema_connection='COD_N2_MR/"N2_ChangeOnlyInCI_123!"@XE'

run_sql '/ as sysdba' issue62_catalog_revision_migration_xe.sql | tee "$RUNNER_TEMP/issue62-migration-setup.log"
grep -q 'N2_MIGRATION_BASELINE_AND_IDEMPOTENCE=PASS' "$RUNNER_TEMP/issue62-migration-setup.log"

cat > "$RUNNER_TEMP/issue62_assert_guard.sql" <<'SQL'
SET SERVEROUTPUT ON
WHENEVER SQLERROR EXIT SQL.SQLCODE ROLLBACK
CONNECT COD_N2_MR/"N2_ChangeOnlyInCI_123!"@XE
DECLARE v_rows NUMBER; v_count NUMBER; BEGIN
  SELECT COUNT(*) INTO v_count FROM USER_TABLES WHERE TABLE_NAME='RL_MR_CATALOGOS_REVISIONES';
  IF v_count<>1 THEN RAISE_APPLICATION_ERROR(-20670,'Guarded rollback changed the revision table.'); END IF;
  SELECT COUNT(*) INTO v_rows FROM RL_MR_CATALOGOS_REVISIONES;
  IF v_rows<>1 THEN RAISE_APPLICATION_ERROR(-20671,'Guarded rollback lost revision history.'); END IF;
  SELECT COUNT(*) INTO v_count FROM USER_SEQUENCES WHERE SEQUENCE_NAME='SEQ_RL_MR_CAT_REVISIONES';
  IF v_count<>1 THEN RAISE_APPLICATION_ERROR(-20672,'Guarded rollback removed the sequence.'); END IF;
  DBMS_OUTPUT.PUT_LINE('N2_ROLLBACK_WITH_ROWS_BLOCKED_AND_PRESERVED=PASS');
END;
/
SELECT 'N2_ROLLBACK_WITH_ROWS_BLOCKED_AND_PRESERVED=PASS' AS RESULT FROM DUAL;
EXIT 0
SQL

set +e
run_sql "$test_schema_connection" 56_rollback_catalogos_snapshots_persistentes.sql >"$RUNNER_TEMP/issue62-rollback-block.log" 2>&1
rollback_status=$?
set -e
if [[ $rollback_status -eq 0 ]] || ! grep -q 'Rollback blocked: catalog revisions exist' "$RUNNER_TEMP/issue62-rollback-block.log"; then
  cat "$RUNNER_TEMP/issue62-rollback-block.log" >&2
  echo 'N2_ROLLBACK_WITH_ROWS_BLOCKED=FAIL' >&2
  exit 1
fi
run_temp_sql '/ as sysdba' issue62_assert_guard.sql | tee "$RUNNER_TEMP/issue62-rollback-guard.log"
grep -q 'N2_ROLLBACK_WITH_ROWS_BLOCKED_AND_PRESERVED=PASS' "$RUNNER_TEMP/issue62-rollback-guard.log"

cat > "$RUNNER_TEMP/issue62_remove_synthetic_revision.sql" <<'SQL'
WHENEVER SQLERROR EXIT SQL.SQLCODE ROLLBACK
CONNECT COD_N2_MR/"N2_ChangeOnlyInCI_123!"@XE
DELETE FROM RL_MR_CATALOGOS_REVISIONES WHERE CREV_ID=1;
COMMIT;
EXIT 0
SQL
run_temp_sql '/ as sysdba' issue62_remove_synthetic_revision.sql >/dev/null
run_sql "$test_schema_connection" 56_rollback_catalogos_snapshots_persistentes.sql | tee "$RUNNER_TEMP/issue62-rollback-empty.log"

cat > "$RUNNER_TEMP/issue62_partial_install.sql" <<'SQL'
SET DEFINE OFF
WHENEVER SQLERROR EXIT SQL.SQLCODE ROLLBACK
CONNECT COD_N2_MR/"N2_ChangeOnlyInCI_123!"@XE
CREATE TABLE RL_MR_CATALOGOS_REVISIONES (
  CREV_ID NUMBER(15) NOT NULL,
  CREV_CATALOGO_ID NUMBER(15) NOT NULL,
  CREV_VERSION NUMBER(10) NOT NULL,
  CREV_HASH VARCHAR2(64 CHAR) NOT NULL,
  CREV_SNAPSHOT_JSON CLOB NOT NULL,
  CREV_USR_ID NUMBER(10) NOT NULL,
  CREV_FECHA DATE DEFAULT SYSDATE NOT NULL
);
INSERT INTO RL_MR_CATALOGOS_REVISIONES
  (CREV_ID,CREV_CATALOGO_ID,CREV_VERSION,CREV_HASH,CREV_SNAPSHOT_JSON,CREV_USR_ID)
VALUES (100,1,1,RPAD('B',64,'B'),TO_CLOB('{"synthetic":"partial"}'),1);
COMMIT;
EXIT 0
SQL
run_temp_sql '/ as sysdba' issue62_partial_install.sql >/dev/null
run_sql "$test_schema_connection" 59_apply_catalog_revision_history.sql | tee "$RUNNER_TEMP/issue62-partial-apply.log"
run_sql "$test_schema_connection" 61_postcheck_catalog_revision_history.sql | tee "$RUNNER_TEMP/issue62-partial-postcheck.log"
grep -q 'MR_CATALOG_REVISION_MIGRATION=APPLIED_OR_ALREADY_CURRENT' "$RUNNER_TEMP/issue62-partial-apply.log"
grep -q 'RL_MR_TABLES=26; SEQ_RL_MR_SEQUENCES=26' "$RUNNER_TEMP/issue62-partial-postcheck.log"

cat > "$RUNNER_TEMP/issue62_partial_sequence_assert.sql" <<'SQL'
SET SERVEROUTPUT ON
WHENEVER SQLERROR EXIT SQL.SQLCODE ROLLBACK
CONNECT COD_N2_MR/"N2_ChangeOnlyInCI_123!"@XE
DECLARE v_next NUMBER; v_rows NUMBER; BEGIN
  SELECT LAST_NUMBER INTO v_next FROM USER_SEQUENCES WHERE SEQUENCE_NAME='SEQ_RL_MR_CAT_REVISIONES';
  SELECT COUNT(*) INTO v_rows FROM RL_MR_CATALOGOS_REVISIONES WHERE CREV_ID=100;
  IF v_next<=100 OR v_rows<>1 THEN RAISE_APPLICATION_ERROR(-20673,'Partial recovery collided with or changed existing revision data.'); END IF;
  DBMS_OUTPUT.PUT_LINE('N2_PARTIAL_INSTALL_RECOVERY_WITH_DATA=PASS');
END;
/
SELECT 'N2_PARTIAL_INSTALL_RECOVERY_WITH_DATA=PASS' AS RESULT FROM DUAL;
EXIT 0
SQL
run_temp_sql '/ as sysdba' issue62_partial_sequence_assert.sql | tee "$RUNNER_TEMP/issue62-partial-assert.log"
grep -q 'N2_PARTIAL_INSTALL_RECOVERY_WITH_DATA=PASS' "$RUNNER_TEMP/issue62-partial-assert.log"

cat > "$RUNNER_TEMP/issue62_remove_partial_revision.sql" <<'SQL'
WHENEVER SQLERROR EXIT SQL.SQLCODE ROLLBACK
CONNECT COD_N2_MR/"N2_ChangeOnlyInCI_123!"@XE
DELETE FROM RL_MR_CATALOGOS_REVISIONES WHERE CREV_ID=100;
COMMIT;
EXIT 0
SQL
run_temp_sql '/ as sysdba' issue62_remove_partial_revision.sql >/dev/null
run_sql "$test_schema_connection" 56_rollback_catalogos_snapshots_persistentes.sql >/dev/null

cat > "$RUNNER_TEMP/issue62_incompatible_homonym.sql" <<'SQL'
WHENEVER SQLERROR EXIT SQL.SQLCODE ROLLBACK
CONNECT COD_N2_MR/"N2_ChangeOnlyInCI_123!"@XE
CREATE TABLE RL_MR_CATALOGOS_REVISIONES (WRONG_COLUMN VARCHAR2(8));
EXIT 0
SQL
run_temp_sql '/ as sysdba' issue62_incompatible_homonym.sql >/dev/null
set +e
run_sql "$test_schema_connection" 59_apply_catalog_revision_history.sql >"$RUNNER_TEMP/issue62-incompatible.log" 2>&1
incompatible_status=$?
set -e
if [[ $incompatible_status -eq 0 ]] || ! grep -q 'Precheck blocked: revision table has an unexpected column count' "$RUNNER_TEMP/issue62-incompatible.log"; then
  cat "$RUNNER_TEMP/issue62-incompatible.log" >&2
  echo 'N2_INCOMPATIBLE_HOMONYM_REJECTED=FAIL' >&2
  exit 1
fi
cat > "$RUNNER_TEMP/issue62_incompatible_assert.sql" <<'SQL'
SET SERVEROUTPUT ON
WHENEVER SQLERROR EXIT SQL.SQLCODE ROLLBACK
CONNECT COD_N2_MR/"N2_ChangeOnlyInCI_123!"@XE
DECLARE v_count NUMBER; v_type VARCHAR2(30); BEGIN
  SELECT COUNT(*),MAX(DATA_TYPE) INTO v_count,v_type FROM USER_TAB_COLUMNS
   WHERE TABLE_NAME='RL_MR_CATALOGOS_REVISIONES';
  IF v_count<>1 OR v_type<>'VARCHAR2' THEN RAISE_APPLICATION_ERROR(-20674,'Incompatible homonym was modified.'); END IF;
  DBMS_OUTPUT.PUT_LINE('N2_INCOMPATIBLE_HOMONYM_REJECTED_UNCHANGED=PASS');
END;
/
SELECT 'N2_INCOMPATIBLE_HOMONYM_REJECTED_UNCHANGED=PASS' AS RESULT FROM DUAL;
EXIT 0
SQL
run_temp_sql '/ as sysdba' issue62_incompatible_assert.sql | tee "$RUNNER_TEMP/issue62-incompatible-assert.log"
grep -q 'N2_INCOMPATIBLE_HOMONYM_REJECTED_UNCHANGED=PASS' "$RUNNER_TEMP/issue62-incompatible-assert.log"

echo 'ISSUE62_CATALOG_REVISION_XE=PASS'
echo 'N2_INITIAL_25_TABLES_25_SEQUENCES_TO_26_26=PASS'
echo 'N2_REAPPLY_IDEMPOTENCE=PASS'
echo 'N2_PARTIAL_INSTALL_RECOVERY=PASS'
echo 'N2_ROLLBACK_EMPTY=PASS'
echo 'N2_ROLLBACK_WITH_ROWS_BLOCKED=PASS'
echo 'N2_INCOMPATIBLE_HOMONYM_FAIL_CLOSED=PASS'
