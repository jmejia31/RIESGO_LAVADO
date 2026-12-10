#!/usr/bin/env bash
set -euo pipefail

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
prefx_sha="3325778c81dee92853044036945ae16ba0942311"
prefx_harness_sha="fc775fc6f5b2aedb14fd743dc88fccad8ef81f25"
temp_root="${RUNNER_TEMP:-/tmp}"
prefx_root="$temp_root/block12-prefx-$GITHUB_RUN_ID"
api_log="$temp_root/block12-prefx-api-$GITHUB_RUN_ID.log"
prefx_user_id=$((9900000000 + GITHUB_RUN_ID % 99999998))

if [[ -z "${BLOCK12_PREFX_ORACLE_CONNECTION_STRING:-}" ]]; then
  echo 'BLOCK12_PREFX_ORACLE_CONNECTION_STRING is required.' >&2
  exit 1
fi

api_pid=''
cleanup() {
  cd "$repo_root"
  if [[ -n "$api_pid" ]]; then
    kill "$api_pid" 2>/dev/null || true
    wait "$api_pid" 2>/dev/null || true
  fi
  if git -C "$repo_root" worktree list --porcelain | grep -Fq "worktree $prefx_root"; then
    git -C "$repo_root" worktree remove --force "$prefx_root"
  fi
}
trap cleanup EXIT

git -C "$repo_root" fetch --no-tags --depth=1 origin "$prefx_sha"
git -C "$repo_root" fetch --no-tags --depth=1 origin "$prefx_harness_sha"
git -C "$repo_root" worktree add --detach "$prefx_root" "$prefx_sha"

# Use the last harness that actually reproduced the defect with the detached
# historical application. The newer full-chain fixture contains all 82 fields,
# so its correct response is 200 and it cannot reproduce the old 409 defect.
# Keep application source at prefx_sha and test harness source at the proven
# diagnostic commit; do not mix the current evolving E2E contract into it.
git -C "$repo_root" show "$prefx_harness_sha:frontend/rl-app/e2e/block7-oracle-real.spec.ts" \
  > "$prefx_root/frontend/rl-app/e2e/block7-oracle-real.spec.ts"
# The normal E2E host uses a fixed user id and leaves that row in the shared XE schema.
# Give this isolated historical run a run-scoped user id in both its host and browser token.
sed -i "s/987654/$prefx_user_id/g" \
  "$prefx_root/tools/Block7OracleE2EHost/Program.cs" \
  "$prefx_root/frontend/rl-app/e2e/block7-oracle-real.spec.ts"
ln -s "$repo_root/frontend/rl-app/node_modules" "$prefx_root/frontend/rl-app/node_modules"

# N5-CI-PREFX-SEC: Keep NuGetAudit/NU1903 strictly blocking while patching ONLY the
# vulnerable Microsoft.AspNetCore.Mvc.NewtonsoftJson 10.0.9 -> 10.0.16 reference
# inside the disposable RUNNER_TEMP historical worktree before dotnet build.
prefx_api_csproj="$prefx_root/backend/RL.API/RL.API.csproj"
python3 - "$prefx_api_csproj" "$prefx_sha" <<'PY'
import pathlib, sys

csproj_path = pathlib.Path(sys.argv[1])
historical_sha = sys.argv[2]
old_ref = '<PackageReference Include="Microsoft.AspNetCore.Mvc.NewtonsoftJson" Version="10.0.9" />'
new_ref = '<PackageReference Include="Microsoft.AspNetCore.Mvc.NewtonsoftJson" Version="10.0.16" />'

if not csproj_path.is_file():
    raise SystemExit(f"ERROR: historical csproj not found: {csproj_path}")

content = csproj_path.read_text(encoding="utf-8")
old_count = content.count(old_ref)
if old_count != 1:
    raise SystemExit(
        f"ERROR: expected exactly 1 occurrence of vulnerable NewtonsoftJson 10.0.9 in {csproj_path} "
        f"(SHA {historical_sha}), found {old_count}."
    )

updated = content.replace(old_ref, new_ref, 1)
csproj_path.write_text(updated, encoding="utf-8")

verified = csproj_path.read_text(encoding="utf-8")
if verified.count(old_ref) != 0 or verified.count(new_ref) != 1:
    raise SystemExit(f"ERROR: post-check failed for temporary NewtonsoftJson security overlay in {csproj_path}.")
PY

changed_files="$(git -C "$prefx_root" diff --name-only | sort | tr '\n' ',')"
expected_files='backend/RL.API/RL.API.csproj,frontend/rl-app/e2e/block7-oracle-real.spec.ts,tools/Block7OracleE2EHost/Program.cs,'
if [[ "$changed_files" != "$expected_files" ]]; then
  echo "ERROR: unexpected files modified in historical worktree: $changed_files" >&2
  exit 1
fi
echo "BLOCK12_PREFX_TEMP_SECURITY_OVERLAY=APPLIED;HISTORICAL_SHA=$prefx_sha;PACKAGE=Microsoft.AspNetCore.Mvc.NewtonsoftJson;FROM=10.0.9;TO=10.0.16;SCOPE=RUNNER_TEMP_WORKTREE_ONLY"

export Database__Profile=LOCAL_XE
export ConnectionStrings__OracleDB_LocalXE="$BLOCK12_PREFX_ORACLE_CONNECTION_STRING"
export BLOCK7_ORACLE_CONNECTION_STRING="$BLOCK12_PREFX_ORACLE_CONNECTION_STRING"
export RL_BLOCK7_ORACLE_INTEGRATION_REQUIRED=true
export RL_BLOCK7_REAL_E2E_REQUIRED=true
export RL_BLOCK9_REAL_E2E_REQUIRED=true
export RL_BLOCK12_RISKS_UI_ORACLE_REQUIRED=true
export RL_BLOCK12_FULL_CHAIN_UI_REQUIRED=true
export ASPNETCORE_ENVIRONMENT=E2E
export BLOCK12_EXPECT_PREFX_REPRODUCTION=true

host_project="$prefx_root/tools/Block7OracleE2EHost/Block7OracleE2EHost.csproj"
dotnet build "$host_project" --configuration Release
api_dll="$prefx_root/tools/Block7OracleE2EHost/bin/Release/net10.0/Block7OracleE2EHost.dll"
dotnet "$api_dll" >"$api_log" 2>&1 &
api_pid=$!

ready=false
for attempt in $(seq 1 60); do
  if curl --silent --show-error --fail http://127.0.0.1:5043/__e2e/readyz >/dev/null; then
    ready=true
    break
  fi
  if ! kill -0 "$api_pid" 2>/dev/null; then
    sed -E 's/(Password|User Id)=([^; ]+)/\1=[REDACTED]/Ig' "$api_log" | tail -n 120 >&2
    exit 1
  fi
  sleep 2
done
if [[ "$ready" != true ]]; then
  sed -E 's/(Password|User Id)=([^; ]+)/\1=[REDACTED]/Ig' "$api_log" | tail -n 120 >&2
  exit 1
fi
echo 'BLOCK12_PREFX_ORACLE_API_READY=PASS'

pushd "$prefx_root/frontend/rl-app" >/dev/null
export CI=true
browser_output="$(npm run e2e -- e2e/block7-oracle-real.spec.ts --grep 'Block 7/9 real browser certifies draft' 2>&1 | tee /dev/stderr)"
popd >/dev/null

if grep -Fq 'Datos incompatibles para proyección institucional' "$api_log"; then
  echo 'BLOCK12_PREFX_API_PROJECTION_EXCEPTION_BEGIN'
  grep -F 'Datos incompatibles para proyección institucional' "$api_log" \
    | sed -E 's/EvaluationId=[0-9]+/EvaluationId=[fixture]/g' \
    | tail -n 2
  echo 'BLOCK12_PREFX_API_PROJECTION_EXCEPTION_END'
fi

# Playwright runs this historical reproduction with one CI retry.  The first
# attempt can fail on the old activity-projection assertion before the retry
# reaches the intended 409 diagnostic; when the retry succeeds Playwright
# reports the test as "flaky" (and exits successfully).  Treat that state as
# valid only after the diagnostic marker and its contractual fields below have
# been verified.  A generic failure, or a flaky run without the old defect,
# remains blocking.
if grep -Fq '1 passed' <<<"$browser_output"; then
  echo 'BLOCK12_PREFX_BROWSER_RESULT=PASS'
elif grep -Fq '1 flaky' <<<"$browser_output"; then
  echo 'BLOCK12_PREFX_BROWSER_RESULT=RETRY_PASS_WITH_INITIAL_FLAKE'
else
  echo 'BLOCK12_PREFX_BROWSER_RESULT=UNEXPECTED' >&2
  exit 1
fi

grep -Fq 'BLOCK12_PRE_FIX_CONSOLIDATED_MATRIX_DEFECT_REPRODUCED=YES' <<<"$browser_output"
grep -Fq '"projectionHttpStatus":409' <<<"$browser_output"
grep -Fq '"monitoringHttpStatus":200' <<<"$browser_output"
grep -Fq '"businessDataPreserved":true' <<<"$browser_output"
grep -Fq '"renderedFieldCount":0' <<<"$browser_output"
grep -Fq '"falseConcurrencyWarningVisible":true' <<<"$browser_output"
echo 'BLOCK12_PREFX_DISPOSABLE_XE_BROWSER_API_REPRODUCTION=PASS'
