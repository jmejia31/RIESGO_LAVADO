#!/usr/bin/env bash
set -euo pipefail
export MSYS_NO_PATHCONV=1
image="${ORACLE_XE_IMAGE:-gvenzl/oracle-xe:11.2.0.2-faststart}"
if [[ -n "${ISSUE62_XE_CONTAINER_NAME:-}" ]]; then
  container_id="$(docker ps --filter "name=${ISSUE62_XE_CONTAINER_NAME}" --format '{{.ID}} {{.Names}}' |
    awk -v expected="${ISSUE62_XE_CONTAINER_NAME}" '$2 == expected { print $1; exit }')"
else
  container_id="$(docker ps --filter "ancestor=${image}" --format '{{.ID}}' | head -n 1)"
fi
if [[ -z "$container_id" ]]; then
  echo "ISSUE62_FAIL_CLOSED_XE_CONTAINER_NOT_FOUND image=$image" >&2
  exit 2
fi
if [[ "$(docker inspect --format '{{.Config.Image}}' "$container_id")" != "$image" ]]; then
  echo 'ISSUE62_FAIL_CLOSED_XE_IMAGE_MISMATCH' >&2
  exit 2
fi

remote_dir=/tmp/issue62-fail-closed
runner_temp="${RUNNER_TEMP:-/tmp}"
readonly_fixture_sql="$runner_temp/issue62-readonly-xe.sql"
readonly_fixture_with_output="$runner_temp/issue62-readonly-xe-with-output.sql"
sed \
  -e "s/UPPER(v_session_user) <> 'RIESGO_LAVADO'/UPPER(v_session_user) <> 'CODEX62_GOOD'/" \
  -e "s/UPPER(v_current_schema) <> 'RIESGO_LAVADO'/UPPER(v_current_schema) <> 'CODEX62_GOOD'/" \
  -e "s/LOWER(v_service_name) <> 'hpprod1'/LOWER(v_service_name) <> 'xe'/" \
  -e "s/LOWER(v_instance_name) <> 'hpprod1'/LOWER(v_instance_name) <> 'xe'/" \
  database/19_matrices_riesgos/transicion/62_readonly_level2_delta_integrity.sql >"$readonly_fixture_sql"
{
  printf 'SET SERVEROUTPUT ON SIZE UNLIMITED\n'
  cat "$readonly_fixture_sql"
} >"$readonly_fixture_with_output"
docker exec "$container_id" mkdir -p "$remote_dir"
docker cp tools/qa/issue62_fail_closed_stdin_setup.sql "$container_id:$remote_dir/setup.sql"
docker cp tools/qa/issue62_fail_closed_assert_invalid.sql "$container_id:$remote_dir/assert-invalid.sql"
docker cp tools/qa/issue62_fail_closed_assert_valid.sql "$container_id:$remote_dir/assert-valid.sql"
docker cp "$readonly_fixture_with_output" \
  "$container_id:$remote_dir/62_readonly_level2_delta_integrity.sql"
docker cp database/19_matrices_riesgos/transicion/59_apply_catalog_revision_history.sql \
  "$container_id:$remote_dir/59_apply_catalog_revision_history.sql"
docker exec "$container_id" sqlplus -L -s '/ as sysdba' "@$remote_dir/setup.sql" \
  | tee /tmp/issue62-fail-closed-setup.log

# Pipe through stdin to reproduce the DBeaver/SQL*Plus execution mode.
set +e
docker exec "$container_id" sh -c \
  "cat '$remote_dir/59_apply_catalog_revision_history.sql' | sqlplus -L -s CODEX62_BAD/I62Synthetic2026@XE" \
  >/tmp/issue62-fail-closed-invalid.log 2>&1
invalid_status=$?
set -e
if [[ $invalid_status -eq 0 ]] ||
   ! grep -q 'ORA-20603: Precheck blocked: RL_MR_CATALOGOS.CAT_ID' /tmp/issue62-fail-closed-invalid.log ||
   grep -q 'SP2-0310' /tmp/issue62-fail-closed-invalid.log; then
  cat /tmp/issue62-fail-closed-invalid.log >&2
  echo 'N2_SP2_0310_STDIN_PRECHECK_FAIL_CLOSED=FAIL' >&2
  exit 1
fi
docker exec "$container_id" sqlplus -L -s CODEX62_BAD/I62Synthetic2026@XE \
  "@$remote_dir/assert-invalid.sql" | tee /tmp/issue62-fail-closed-invalid-assert.log
grep -q 'N2_SP2_0310_STDIN_PRECHECK_FAIL_CLOSED=PASS' /tmp/issue62-fail-closed-invalid-assert.log

docker exec "$container_id" sh -c \
  "cat '$remote_dir/59_apply_catalog_revision_history.sql' | sqlplus -L -s CODEX62_GOOD/I62Synthetic2026@XE" \
  | tee /tmp/issue62-fail-closed-valid.log
grep -q 'MR_CATALOG_REVISION_PRECHECK=PASS' /tmp/issue62-fail-closed-valid.log
grep -q 'MR_CATALOG_REVISION_MIGRATION=APPLIED_OR_ALREADY_CURRENT' /tmp/issue62-fail-closed-valid.log
docker exec "$container_id" sqlplus -L -s CODEX62_GOOD/I62Synthetic2026@XE \
  "@$remote_dir/assert-valid.sql" | tee /tmp/issue62-fail-closed-valid-assert.log
grep -q 'N2_VALID_STDIN_APPLY_PRESERVES_FIXTURE=PASS' /tmp/issue62-fail-closed-valid-assert.log
# Oracle 11g stores DDL timing at one-second precision. Start the read-only
# transaction after that timestamp advances, or its consistent snapshot can
# raise ORA-01466 immediately after the migration even from a fresh session.
sleep 2
docker exec "$container_id" sqlplus -L -s CODEX62_GOOD/I62Synthetic2026@XE \
  "@$remote_dir/62_readonly_level2_delta_integrity.sql" \
  | tee /tmp/issue62-readonly-delta.log
if grep -Eq '^(ORA-|SP2-)' /tmp/issue62-readonly-delta.log; then
  cat /tmp/issue62-readonly-delta.log >&2
  echo 'ISSUE62_READONLY_DELTA_SCRIPT_XE=FAIL' >&2
  exit 1
fi
grep -q 'RL_MR_ROW_COUNT|RL_MR_CATALOGOS|1' /tmp/issue62-readonly-delta.log
grep -q 'INVALID_REVISION_ROWS|0' /tmp/issue62-readonly-delta.log
grep -q 'ORPHAN_CATALOG_REVISIONS|0' /tmp/issue62-readonly-delta.log
grep -q 'FOREIGN_KEY_ORPHANS|FK_RL_MR_CAT_REV_CAT|0' /tmp/issue62-readonly-delta.log
echo 'ISSUE62_READONLY_DELTA_SCRIPT_XE=PASS'
echo 'ISSUE62_FAIL_CLOSED_STDIN_XE=PASS'
