$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$transitionRoot = Join-Path $repositoryRoot 'database/19_matrices_riesgos/transicion'
$precheckPath = Join-Path $transitionRoot '59_precheck_catalog_revision_history.sql'
$applyPath = Join-Path $transitionRoot '59_apply_catalog_revision_history.sql'
$postcheckPath = Join-Path $transitionRoot '61_postcheck_catalog_revision_history.sql'
$rollbackPath = Join-Path $transitionRoot '56_rollback_catalogos_snapshots_persistentes.sql'
$fixturePath = Join-Path $repositoryRoot 'tools/qa/issue62_catalog_revision_migration_xe.sql'
$runnerPath = Join-Path $repositoryRoot 'tools/qa/run_issue62_catalog_revision_migration_xe.sh'
$manifestPath = Join-Path $repositoryRoot 'database/00_MANIFIESTO_SCRIPTS_APROBADOS.md'
$files = @($precheckPath,$applyPath,$postcheckPath,$rollbackPath,$fixturePath,$runnerPath,$manifestPath)
foreach($path in $files){ if(-not(Test-Path -LiteralPath $path -PathType Leaf)){throw "Missing Issue #62 package file: $path"} }

$precheck = Get-Content -LiteralPath $precheckPath -Raw
$apply = Get-Content -LiteralPath $applyPath -Raw
$postcheck = Get-Content -LiteralPath $postcheckPath -Raw
$rollback = Get-Content -LiteralPath $rollbackPath -Raw
$fixture = Get-Content -LiteralPath $fixturePath -Raw
$runner = Get-Content -LiteralPath $runnerPath -Raw
$manifest = Get-Content -LiteralPath $manifestPath -Raw
$errors = [System.Collections.Generic.List[string]]::new()

foreach($name in @('RL_MR_CATALOGOS_REVISIONES','SEQ_RL_MR_CAT_REVISIONES','IDX_RL_MR_CAT_REV_LATEST',
    'PK_RL_MR_CAT_REV','FK_RL_MR_CAT_REV_CAT','UQ_RL_MR_CAT_REV_VER','CK_RL_MR_CAT_REV_VER','CK_RL_MR_CAT_REV_HASH')){
    if(-not($precheck.Contains($name) -or $apply.Contains($name) -or $postcheck.Contains($name))){$errors.Add("Package omits required object $name")}
    if($name.Length -gt 30){$errors.Add("Oracle 11g identifier exceeds 30 bytes: $name")}
}

foreach($sql in @(@{name='precheck';text=$precheck},@{name='apply';text=$apply},@{name='postcheck';text=$postcheck})){
    if($sql.text -notmatch '(?im)^WHENEVER\s+SQLERROR\s+EXIT\s+SQL\.SQLCODE\s+ROLLBACK\s*$'){$errors.Add("$($sql.name) is not fail-closed on SQL errors")}
    if($sql.text -match '(?im)\b(DROP|TRUNCATE|DELETE\s+FROM)\b'){$errors.Add("Destructive SQL is forbidden in $($sql.name)")}
}
$applyPrecheck = [regex]::Match($apply, '(?ms)^DECLARE\r?\n.*?^/\s*$')
$standalonePrecheck = [regex]::Match($precheck, '(?ms)^DECLARE\r?\n.*?^/\s*$')
if($apply -match '(?im)^\s*@@' -or -not $applyPrecheck.Success -or -not $standalonePrecheck.Success -or
   (($applyPrecheck.Value -replace '\s+', ' ').Trim()) -ne (($standalonePrecheck.Value -replace '\s+', ' ').Trim())){
    $errors.Add('Apply script must embed the exact database precheck and must not rely on SQL*Plus includes')
} else {
    $precheckEnd = $apply.IndexOf($applyPrecheck.Value, [System.StringComparison]::Ordinal) + $applyPrecheck.Length
    $firstRevisionDdl = $apply.IndexOf('CREATE TABLE RL_MR_CATALOGOS_REVISIONES', [System.StringComparison]::OrdinalIgnoreCase)
    if($firstRevisionDdl -lt $precheckEnd){$errors.Add('Apply script reaches revision-table DDL before the inline precheck completes')}
}
if($apply -match '(?i)STANDARD_HASH|JSON_(VALUE|TABLE|QUERY)|GENERATED\s+ALWAYS\s+AS\s+IDENTITY|FETCH\s+FIRST'){$errors.Add('Apply script uses syntax incompatible with the Oracle 11g target')}
if($apply -notmatch 'DBMS_SQL\.DEFINE_COLUMN_LONG' -or $apply -notmatch 'ENABLE VALIDATE'){$errors.Add('Existing constraint definitions must be checked and new constraints validated')}
if($rollback.IndexOf('IF v_rows <> 0',[System.StringComparison]::OrdinalIgnoreCase) -lt 0 -or
   $rollback.IndexOf('IF v_rows <> 0',[System.StringComparison]::OrdinalIgnoreCase) -gt $rollback.IndexOf('DROP TABLE',[System.StringComparison]::OrdinalIgnoreCase)){
    $errors.Add('Rollback must block on existing revision rows before any DROP')
}
if($rollback -notmatch '(?im)^WHENEVER\s+SQLERROR\s+EXIT\s+SQL\.SQLCODE\s+ROLLBACK\s*$'){$errors.Add('Rollback must terminate on guard errors')}
if($fixture -notmatch '25 THEN' -or $fixture -notmatch '18 THEN' -or $postcheck -notmatch 'v_count<>26'){$errors.Add('XE fixture must prove 25-to-26 objects and preserve 18 synthetic elements')}
if($runner -notmatch '56_rollback_catalogos_snapshots_persistentes\.sql' -or $runner -notmatch 'ISSUE62_CATALOG_REVISION_XE=PASS'){$errors.Add('XE runner is missing rollback or final evidence assertion')}
if($manifest -notmatch '59_apply_catalog_revision_history\.sql' -or $manifest -notmatch '61_postcheck_catalog_revision_history\.sql'){$errors.Add('Approved scripts manifest does not document this manual package')}

$masterFiles = @('database/00_EJECUCION_PRIMERA_VEZ.sql','database/00_EJECUCION_ACTUALIZACIONES_SEGURAS.sql')
foreach($relative in $masterFiles){
    $master = Get-Content -LiteralPath (Join-Path $repositoryRoot $relative) -Raw
    if($master -match '59_(precheck|apply|postcheck)_catalog_revision_history|56_rollback_catalogos_snapshots_persistentes'){
        $errors.Add("Manual package must remain outside automatic master $relative")
    }
}

if($errors.Count -gt 0){$errors | ForEach-Object {Write-Error $_}; exit 1}
Write-Output 'ISSUE62_CATALOG_REVISION_PACKAGE_STATIC_VALIDATION=PASS'
Write-Output 'INLINE_PRECHECK_BEFORE_DDL=PASS'
Write-Output 'ORACLE_11G_IDENTIFIERS_AND_FAIL_CLOSED=PASS'
Write-Output 'AUTOMATIC_MASTERS_EXCLUDED=PASS'
