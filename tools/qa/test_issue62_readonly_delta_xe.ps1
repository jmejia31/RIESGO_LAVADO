param(
  [string]$DockerPath = 'C:\Program Files\Docker\Docker\resources\bin\docker.exe',
  [string]$Image = 'gvenzl/oracle-xe:11.2.0.2-faststart'
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$generator = Join-Path $repoRoot 'tools\phase2\generate_issue62_readonly_delta.ps1'
$tempRoot = Join-Path ([IO.Path]::GetTempPath()) ('issue62-readonly-' + [Guid]::NewGuid().ToString('N'))
$container = 'codex-issue62-delta-' + [Guid]::NewGuid().ToString('N').Substring(0,12)
$password = 'I62Synthetic-' + [Guid]::NewGuid().ToString('N').Substring(0,12)
$testUser = 'TEST_I62'
$port = 0
$containerCreated = $false
$testPassed = $false

function Invoke-Docker([string[]]$Arguments, [switch]$AllowFailure) {
  $result = @(& $script:DockerPath @Arguments 2>&1)
  if ($LASTEXITCODE -ne 0 -and -not $AllowFailure) { throw 'DOCKER_TEST_COMMAND_FAILED' }
  return ($result -join "`n")
}

function Invoke-XeSql([string]$Sql, [switch]$AllowFailure) {
  $inputSql = "SET HEADING OFF`nSET FEEDBACK OFF`nSET PAGESIZE 0`nSET VERIFY OFF`nSET ECHO OFF`nWHENEVER SQLERROR EXIT SQL.SQLCODE`n$Sql`nEXIT`n"
  $output = @($inputSql | & $script:DockerPath exec -i $script:container /u01/app/oracle/product/11.2.0/xe/bin/sqlplus -s "TEST_I62/$script:password@//localhost:1521/XE" 2>&1)
  $code = $LASTEXITCODE
  $text = $output -join "`n"
  if ($code -ne 0 -and -not $AllowFailure) { throw "XE_SQL_FAILED|$($text -replace '[^A-Za-z0-9_=:| -]','')" }
  return $text
}

try {
  if (-not (Test-Path -LiteralPath $DockerPath)) { throw 'DOCKER_CLI_NOT_FOUND' }
  New-Item -ItemType Directory -Path $tempRoot -Force | Out-Null
  $null = Invoke-Docker @('run','--detach','--name',$container,'-e',"ORACLE_PASSWORD=$password",'-p','127.0.0.1::1521',$Image)
  $containerCreated = $true
  $deadline = [DateTime]::UtcNow.AddMinutes(4)
  do {
    Start-Sleep -Seconds 3
    $logs = Invoke-Docker @('logs',$container) -AllowFailure
    if ($logs -match 'DATABASE IS READY TO USE') { break }
    if ([DateTime]::UtcNow -gt $deadline) { throw 'XE_STARTUP_TIMEOUT' }
  } while ($true)

  $setup = @"
WHENEVER SQLERROR EXIT SQL.SQLCODE
CREATE USER TEST_I62 IDENTIFIED BY "$password" DEFAULT TABLESPACE USERS TEMPORARY TABLESPACE TEMP;
GRANT CREATE SESSION, CREATE TABLE TO TEST_I62;
ALTER USER TEST_I62 QUOTA UNLIMITED ON USERS;
CONNECT TEST_I62/$password@//localhost:1521/XE
CREATE TABLE RL_MR_TEST (ID NUMBER(15) NOT NULL PRIMARY KEY, TEXT_VALUE VARCHAR2(4000), NULL_VALUE VARCHAR2(100), CLOB_VALUE CLOB);
INSERT INTO RL_MR_TEST (ID,TEXT_VALUE,NULL_VALUE,CLOB_VALUE) VALUES (1,UNISTR('literal \005C and <NULL> caf\00E9'),NULL,EMPTY_CLOB());
INSERT INTO RL_MR_TEST (ID,TEXT_VALUE,NULL_VALUE,CLOB_VALUE) VALUES (2,NULL,'<NULL>',NULL);
DECLARE
  v_lob CLOB;
  v_piece VARCHAR2(40) := UNISTR('A\00E9\005C<NULL>|');
BEGIN
  SELECT CLOB_VALUE INTO v_lob FROM RL_MR_TEST WHERE ID=1 FOR UPDATE;
  FOR i IN 1..450 LOOP DBMS_LOB.WRITEAPPEND(v_lob,LENGTH(v_piece),v_piece); END LOOP;
  COMMIT;
END;
/
EXIT
"@
  $setupOutput = @($setup | & $DockerPath exec -i $container /u01/app/oracle/product/11.2.0/xe/bin/sqlplus -s '/ as sysdba' 2>&1)
  if ($LASTEXITCODE -ne 0 -or ($setupOutput -join "`n") -match 'ORA-|SP2-') {
    $diagnostics = @($setupOutput | Where-Object { [string]$_ -match 'ORA-|SP2-' } | ForEach-Object { ([string]$_) -replace '[^A-Za-z0-9_=:| -]','' }) -join ' '
    throw "XE_FIXTURE_SETUP_FAILED|EXIT=$LASTEXITCODE|$diagnostics"
  }
  $clob = ('A' + [char]0x00E9 + '\<NULL>|') * 450
  $fixture = [ordered]@{
    format_version = 2
    scope = 'USER_OBJECTS_RL_MR_ONLY'
    objects = [ordered]@{
      tables = @('RL_MR_TEST')
      columns = @(
        [ordered]@{ TABLE_NAME='RL_MR_TEST'; COLUMN_NAME='ID'; COLUMN_ID=1; DATA_TYPE='NUMBER' },
        [ordered]@{ TABLE_NAME='RL_MR_TEST'; COLUMN_NAME='TEXT_VALUE'; COLUMN_ID=2; DATA_TYPE='VARCHAR2' },
        [ordered]@{ TABLE_NAME='RL_MR_TEST'; COLUMN_NAME='NULL_VALUE'; COLUMN_ID=3; DATA_TYPE='VARCHAR2' },
        [ordered]@{ TABLE_NAME='RL_MR_TEST'; COLUMN_NAME='CLOB_VALUE'; COLUMN_ID=4; DATA_TYPE='CLOB' }
      )
      primary_keys = @([ordered]@{ TABLE_NAME='RL_MR_TEST'; COLUMN_NAME='ID'; POSITION=1 })
    }
    row_counts = [ordered]@{ RL_MR_TEST=2 }
    data = [ordered]@{
      RL_MR_TEST = @(
        [ordered]@{ ID=1; TEXT_VALUE=('literal ' + [char]0x005C + ' and <NULL> caf' + [char]0x00E9); NULL_VALUE=$null; CLOB_VALUE=$clob },
        [ordered]@{ ID=2; TEXT_VALUE=$null; NULL_VALUE='<NULL>'; CLOB_VALUE=$null }
      )
    }
  }
  $snapshotPath = Join-Path $tempRoot 'synthetic-snapshot.json'
  $snapshotJson = ConvertTo-Json -InputObject $fixture -Depth 30 -Compress
  [IO.File]::WriteAllText($snapshotPath,$snapshotJson,[Text.UTF8Encoding]::new($false))
  $snapshotHash = (Get-FileHash -LiteralPath $snapshotPath -Algorithm SHA256).Hash.ToUpperInvariant()
  $manifestPath = "$snapshotPath.manifest.json"
  $manifestJson = ConvertTo-Json -InputObject ([ordered]@{ sha256=$snapshotHash; bytes=(Get-Item $snapshotPath).Length }) -Compress
  [IO.File]::WriteAllText($manifestPath,$manifestJson,[Text.UTF8Encoding]::new($false))
  $manifestHash = (Get-FileHash -LiteralPath $manifestPath -Algorithm SHA256).Hash.ToUpperInvariant()
  $generatedPath = Join-Path $tempRoot 'synthetic-compare.sql'
  & powershell -NoProfile -ExecutionPolicy Bypass -File $generator -SnapshotPath $snapshotPath -OutputPath $generatedPath -ExpectedSnapshotSha256 $snapshotHash -ExpectedManifestSha256 $manifestHash -ExpectedSessionUser $testUser -ExpectedCurrentSchema $testUser -ExpectedServiceName 'XE' -ExpectedInstanceName 'XE' -DataOnly
  if ($LASTEXITCODE -ne 0) { throw 'SYNTHETIC_SQL_GENERATION_FAILED' }
  $compareSql = Get-Content -Raw -LiteralPath $generatedPath
  if ($compareSql -match '(?im)^\s*(INSERT|UPDATE|DELETE|MERGE|CREATE|ALTER|DROP|TRUNCATE)\b') { throw 'COMPARATOR_CONTAINS_MUTATION' }

  function Assert-Comparison([string]$Output, [int]$ExpectedScalar, [int]$ExpectedLob, [string]$Label) {
    if ($Output -match 'ORA-|SP2-') { throw "$Label|SQL_ERROR" }
    if ($Output -notmatch 'I62_READONLY_DELTA_COMPLETE\|BASELINE=') { throw "$Label|TERMINAL_MARKER_MISSING" }
    if ($Output -notmatch "DATA_CONTENT_DELTA\|RL_MR_TEST\|BATCH=\d+\s+$ExpectedScalar\b") {
      $markers = @($Output -split "`r?`n" | Where-Object { $_ -match 'DATA_CONTENT_DELTA|CLOB_CONTENT_DELTA|I62_READONLY_DELTA_COMPLETE|ORA-|SP2-' }) -join ';'
      throw "$Label|SCALAR_DELTA_EXPECTATION_FAILED|$markers"
    }
    $lobTotal = 0
    foreach ($match in [regex]::Matches($Output,'CLOB_CONTENT_DELTA\|BATCH=\d+\s+(\d+)')) { $lobTotal += [int]$match.Groups[1].Value }
    if ($lobTotal -ne $ExpectedLob) { throw "$Label|CLOB_DELTA_EXPECTATION_FAILED|$lobTotal" }
  }

  $baseOutput = Invoke-XeSql $compareSql
  Assert-Comparison $baseOutput 0 0 'BASELINE_EQUALITY'
  Write-Output 'SYNTHETIC_EQUAL_BASELINE=PASS'

  $nullChange = "UPDATE RL_MR_TEST SET NULL_VALUE='<NULL>' WHERE ID=1;
COMMIT;"
  $nullOut = Invoke-XeSql $nullChange
  $nullTest = Invoke-XeSql $compareSql
  if ($nullTest -notmatch 'DATA_CONTENT_DELTA\|RL_MR_TEST\|BATCH=\d+\s+[1-9]\d*') { throw 'NULL_VS_LITERAL_NOT_DETECTED' }
  Write-Output 'SYNTHETIC_NULL_VS_LITERAL=PASS'
  $nullRestore = 'UPDATE RL_MR_TEST SET NULL_VALUE=NULL WHERE ID=1;
COMMIT;'
  $nullOut = Invoke-XeSql $nullRestore

  $scalarChange = "UPDATE RL_MR_TEST SET TEXT_VALUE='changed-value' WHERE ID=1;
COMMIT;"
  $scalarOut = Invoke-XeSql $scalarChange
  $scalarTest = Invoke-XeSql $compareSql
  if ($scalarTest -notmatch 'DATA_CONTENT_DELTA\|RL_MR_TEST\|BATCH=\d+\s+[1-9]\d*') { throw 'SAME_COUNT_SCALAR_CHANGE_NOT_DETECTED' }
  Write-Output 'SYNTHETIC_SAME_COUNT_SCALAR_CHANGE=PASS'
  $scalarRestore = "UPDATE RL_MR_TEST SET TEXT_VALUE=UNISTR('literal \005C and <NULL> caf\00E9') WHERE ID=1;
COMMIT;"
  $scalarOut = Invoke-XeSql $scalarRestore

  $lobChange = @'
DECLARE v_lob CLOB; BEGIN SELECT CLOB_VALUE INTO v_lob FROM RL_MR_TEST WHERE ID=1 FOR UPDATE; DBMS_LOB.WRITE(v_lob,1,1,'Z');
COMMIT; END;
/
'@
  $lobOut = Invoke-XeSql $lobChange
  $lobTest = Invoke-XeSql $compareSql
  $lobTotal = 0
  foreach ($match in [regex]::Matches($lobTest,'CLOB_CONTENT_DELTA\|BATCH=\d+\s+(\d+)')) { $lobTotal += [int]$match.Groups[1].Value }
  if ($lobTotal -eq 0 -or $lobTest -match 'ORA-|SP2-') { throw 'SAME_COUNT_CLOB_CHANGE_NOT_DETECTED' }
  Write-Output 'SYNTHETIC_SAME_COUNT_CLOB_CHANGE=PASS'

  & powershell -NoProfile -ExecutionPolicy Bypass -File $generator -SnapshotPath $snapshotPath -OutputPath $generatedPath -ExpectedSnapshotSha256 $snapshotHash -ExpectedManifestSha256 $manifestHash -ExpectedSessionUser $testUser -ExpectedCurrentSchema $testUser -ExpectedServiceName 'WRONG' -ExpectedInstanceName 'XE' -DataOnly | Out-Null
  if ($LASTEXITCODE -ne 0) { throw 'WRONG_IDENTITY_SQL_GENERATION_FAILED' }
  $wrongIdentity = Invoke-XeSql (Get-Content -Raw -LiteralPath $generatedPath) -AllowFailure
  if ($wrongIdentity -notmatch 'ORA-20061' -or $wrongIdentity -match 'DATA_CONTENT_DELTA|I62_READONLY_DELTA_COMPLETE') { throw 'WRONG_IDENTITY_DID_NOT_FAIL_CLOSED' }
  Write-Output 'SYNTHETIC_WRONG_IDENTITY_FAIL_CLOSED=PASS'
  Write-Output 'ISSUE62_READONLY_CONTENT_DELTA_XE=PASS'
  $testPassed = $true
}
finally {
  if ($containerCreated) { $null = Invoke-Docker @('rm','--force',$container) -AllowFailure }
  if (Test-Path -LiteralPath $tempRoot) {
    $resolvedTemp = (Resolve-Path -LiteralPath $tempRoot).Path
    $resolvedTempRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath())
    if ($resolvedTemp.StartsWith($resolvedTempRoot,[StringComparison]::OrdinalIgnoreCase) -and (Split-Path -Leaf $resolvedTemp).StartsWith('issue62-readonly-',[StringComparison]::OrdinalIgnoreCase) -and $testPassed) {
      Remove-Item -LiteralPath $resolvedTemp -Recurse -Force
    } elseif (-not $resolvedTemp.StartsWith($resolvedTempRoot,[StringComparison]::OrdinalIgnoreCase) -or -not (Split-Path -Leaf $resolvedTemp).StartsWith('issue62-readonly-',[StringComparison]::OrdinalIgnoreCase)) { throw 'UNSAFE_TEST_TEMP_CLEANUP_TARGET' }
    else { Write-Output "SYNTHETIC_TEST_ARTIFACT_PRESERVED=$resolvedTemp" }
  }
}
