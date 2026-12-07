param(
  [Parameter(Mandatory = $true)][string]$SnapshotPath,
  [Parameter(Mandatory = $true)][string]$OutputPath,
  [string]$ExpectedSnapshotSha256 = 'FA590178E1F28EB208021D4F6E9BF69148F750F80EA07E2EBD10D351AA0672BC',
  [string]$ExpectedManifestSha256 = '1019C321C41875910EC99D55F6AF48C4E5AE39CF485EBFF29EEE18E635371DC7',
  [string]$ExpectedSessionUser = 'RIESGO_LAVADO',
  [string]$ExpectedCurrentSchema = 'RIESGO_LAVADO',
  [string]$ExpectedServiceName = 'hpprod1',
  [string]$ExpectedInstanceName = 'hpprod1',
  [string]$BaseSqlPath,
  [switch]$DataOnly
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
if ([string]::IsNullOrWhiteSpace($BaseSqlPath)) { $BaseSqlPath = Join-Path $PSScriptRoot '..\..\database\19_matrices_riesgos\transicion\62_readonly_level2_delta_integrity.sql' }

function Get-PropertyValue($InputObject, [string]$Name) {
  if ($InputObject -is [System.Collections.IDictionary]) { return $InputObject[$Name] }
  $property = $InputObject.PSObject.Properties[$Name]
  if ($null -eq $property) { return $null }
  return $property.Value
}

function ConvertTo-CanonicalAscii([AllowNull()][string]$Value) {
  if ($null -eq $Value) { return $null }
  $builder = [Text.StringBuilder]::new()
  foreach ($character in $Value.ToCharArray()) {
    $code = [int]$character
    if ($code -eq 92) { [void]$builder.Append('\005C') }
    elseif ($code -gt 127) { [void]$builder.Append('\').Append($code.ToString('X4',[Globalization.CultureInfo]::InvariantCulture)) }
    else { [void]$builder.Append($character) }
  }
  return $builder.ToString()
}

function ConvertTo-SqlString([AllowNull()][string]$Value) {
  if ($null -eq $Value) { return 'CAST(NULL AS VARCHAR2(4000))' }
  $parts = [Collections.Generic.List[string]]::new()
  $literal = [Text.StringBuilder]::new()
  foreach ($character in $Value.ToCharArray()) {
    $code = [int]$character
    if ($code -lt 32 -or $code -eq 127) {
      if ($literal.Length -gt 0) { $parts.Add("'" + $literal.ToString().Replace("'","''") + "'"); [void]$literal.Clear() }
      $parts.Add("CHR($code)")
    } else { [void]$literal.Append($character) }
  }
  if ($literal.Length -gt 0) { $parts.Add("'" + $literal.ToString().Replace("'","''") + "'") }
  if ($parts.Count -eq 0) { return "''" }
  return '(' + ($parts -join '||') + ')'
}

function Assert-Identifier([string]$Name) {
  if ($Name -notmatch '^[A-Z][A-Z0-9_$#]{0,29}$') { throw 'SNAPSHOT_CONTAINS_UNSAFE_ORACLE_IDENTIFIER' }
}

function ConvertTo-SqlValue($Value, [string]$DataType, [switch]$CanonicalText) {
  if ($null -eq $Value) {
    switch -Regex ($DataType) {
      '^NUMBER' { return 'CAST(NULL AS NUMBER)' }
      '^DATE$|^TIMESTAMP' { return 'CAST(NULL AS DATE)' }
      '^VARCHAR2$|^CHAR$|^NVARCHAR2$|^NCHAR$' { return 'CAST(NULL AS VARCHAR2(4000))' }
      default { throw 'SNAPSHOT_HAS_UNSUPPORTED_NULL_TYPE' }
    }
  }
  switch -Regex ($DataType) {
    '^NUMBER' {
      $number = [decimal]::Parse([string]$Value,[Globalization.NumberStyles]::Float,[Globalization.CultureInfo]::InvariantCulture)
      return $number.ToString('G29',[Globalization.CultureInfo]::InvariantCulture)
    }
    '^DATE$|^TIMESTAMP' {
      $date = [DateTime]::Parse([string]$Value,[Globalization.CultureInfo]::InvariantCulture,[Globalization.DateTimeStyles]::RoundtripKind)
      return "TO_DATE('$($date.ToString('yyyy-MM-dd HH:mm:ss',[Globalization.CultureInfo]::InvariantCulture))','YYYY-MM-DD HH24:MI:SS')"
    }
    '^VARCHAR2$|^CHAR$|^NVARCHAR2$|^NCHAR$' {
      $text = [string]$Value
      if ($CanonicalText) { $text = ConvertTo-CanonicalAscii $text }
      return 'CAST(' + (ConvertTo-SqlString $text) + ' AS VARCHAR2(4000))'
    }
    '^CLOB$' { throw 'CLOB_VALUES_ARE_EMITTED_ONLY_AS_LOCAL_PRIVATE_CHUNKS' }
    default { throw 'SNAPSHOT_HAS_UNSUPPORTED_ORACLE_TYPE' }
  }
}

function Get-KeyPredicate($Row, $KeyColumns, $ColumnMap) {
  $terms = [Collections.Generic.List[string]]::new()
  foreach ($keyColumn in $KeyColumns) {
    $type = [string](Get-PropertyValue $ColumnMap[$keyColumn] 'DATA_TYPE')
    $value = Get-PropertyValue $Row $keyColumn
    if ($null -eq $value) { throw 'NULL_PRIMARY_KEY_IN_BASELINE' }
    $terms.Add('a.' + $keyColumn + '=' + (ConvertTo-SqlValue $value $type))
  }
  return ($terms -join ' AND ')
}

function Get-ExpectedChunk([string]$Value, [int]$Offset, [int]$Length) {
  $take = [Math]::Min($Length, $Value.Length - $Offset)
  if ($take -le 0) { return '' }
  if ($Offset + $take -lt $Value.Length -and $take -gt 0 -and [char]::IsHighSurrogate($Value[$Offset + $take - 1]) -and [char]::IsLowSurrogate($Value[$Offset + $take])) { $take-- }
  return $Value.Substring($Offset,$take)
}

$resolvedSnapshot = (Resolve-Path -LiteralPath $SnapshotPath).Path
$actualSnapshotHash = (Get-FileHash -LiteralPath $resolvedSnapshot -Algorithm SHA256).Hash.ToUpperInvariant()
if ($actualSnapshotHash -cne $ExpectedSnapshotSha256.ToUpperInvariant()) { throw 'SNAPSHOT_SHA256_MISMATCH' }
$manifestPath = "$resolvedSnapshot.manifest.json"
if (-not (Test-Path -LiteralPath $manifestPath)) { throw 'SNAPSHOT_MANIFEST_MISSING' }
$manifestHash = (Get-FileHash -LiteralPath $manifestPath -Algorithm SHA256).Hash.ToUpperInvariant()
if ($manifestHash -cne $ExpectedManifestSha256.ToUpperInvariant()) { throw 'SNAPSHOT_MANIFEST_SHA256_MISMATCH' }
$manifest = [IO.File]::ReadAllText($manifestPath,[Text.Encoding]::UTF8) | ConvertFrom-Json
if (([string]$manifest.sha256).ToUpperInvariant() -cne $actualSnapshotHash -or [int64]$manifest.bytes -ne (Get-Item -LiteralPath $resolvedSnapshot).Length) { throw 'SNAPSHOT_MANIFEST_BINDING_MISMATCH' }
$snapshot = [IO.File]::ReadAllText($resolvedSnapshot,[Text.Encoding]::UTF8) | ConvertFrom-Json
if ([int]$snapshot.format_version -ne 2 -or [string]$snapshot.scope -cne 'USER_OBJECTS_RL_MR_ONLY') { throw 'UNSUPPORTED_SNAPSHOT_CONTRACT' }

$tables = @($snapshot.objects.tables | Sort-Object)
if (-not $DataOnly -and $tables.Count -ne 25) { throw 'BASELINE_TABLE_COUNT_MISMATCH' }
$rowTotal = [int]((@($snapshot.row_counts.PSObject.Properties | ForEach-Object Value) | Measure-Object -Sum).Sum)
if (-not $DataOnly -and $rowTotal -ne 506) { throw 'BASELINE_ROW_COUNT_MISMATCH' }
$columnsByTable = @{}
foreach ($table in $tables) {
  Assert-Identifier ([string]$table)
  $columnsByTable[$table] = @($snapshot.objects.columns | Where-Object TABLE_NAME -eq $table | Sort-Object { [int]$_.COLUMN_ID })
  if (-not $columnsByTable[$table].Count) { throw 'BASELINE_TABLE_HAS_NO_COLUMNS' }
}
$primaryKeysByTable = @{}
foreach ($table in $tables) {
  $keys = @($snapshot.objects.primary_keys | Where-Object TABLE_NAME -eq $table | Sort-Object { [int]$_.POSITION } | ForEach-Object COLUMN_NAME)
  if (-not $keys.Count) { throw 'BASELINE_TABLE_WITHOUT_PRIMARY_KEY_UNSUPPORTED' }
  foreach ($key in $keys) { Assert-Identifier ([string]$key) }
  $primaryKeysByTable[$table] = $keys
}

$sql = [Text.StringBuilder]::new()
[void]$sql.AppendLine('-- PRIVATE READ-ONLY CONTENT COMPARATOR. Contains baseline values: keep this generated file in local custody; never commit or upload it.')
[void]$sql.AppendLine("-- SOURCE_SNAPSHOT_SHA256=$actualSnapshotHash")
[void]$sql.AppendLine("-- SOURCE_MANIFEST_SHA256=$manifestHash")
[void]$sql.AppendLine('-- Output contains only identity, schema metadata, counts, and mismatch markers; no row values are selected.')
[void]$sql.AppendLine('SET TRANSACTION READ ONLY;')
[void]$sql.AppendLine('DECLARE')
[void]$sql.AppendLine('  v_session_user VARCHAR2(128); v_schema VARCHAR2(128); v_service VARCHAR2(128); v_instance VARCHAR2(128);')
[void]$sql.AppendLine('BEGIN')
[void]$sql.AppendLine("  v_session_user := SYS_CONTEXT('USERENV','SESSION_USER');")
[void]$sql.AppendLine("  v_schema := SYS_CONTEXT('USERENV','CURRENT_SCHEMA');")
[void]$sql.AppendLine("  v_service := SYS_CONTEXT('USERENV','SERVICE_NAME');")
[void]$sql.AppendLine("  v_instance := SYS_CONTEXT('USERENV','INSTANCE_NAME');")
[void]$sql.AppendLine("  IF UPPER(v_session_user) <> '$( $ExpectedSessionUser.ToUpperInvariant() )' OR UPPER(v_schema) <> '$( $ExpectedCurrentSchema.ToUpperInvariant() )' OR LOWER(v_service) <> '$( $ExpectedServiceName.ToLowerInvariant() )' OR LOWER(v_instance) <> '$( $ExpectedInstanceName.ToLowerInvariant() )' THEN")
[void]$sql.AppendLine("    RAISE_APPLICATION_ERROR(-20061,'I62_WRONG_DATABASE_IDENTITY; no content query was executed');")
[void]$sql.AppendLine('  END IF;')
[void]$sql.AppendLine("  DBMS_OUTPUT.PUT_LINE('I62_IDENTITY=PASS');")
[void]$sql.AppendLine('END;')
[void]$sql.AppendLine('/')

if (-not $DataOnly) {
  if (-not (Test-Path -LiteralPath $BaseSqlPath)) { throw 'VERSIONED_BASE_SCRIPT_MISSING' }
  $base = [IO.File]::ReadAllText((Resolve-Path -LiteralPath $BaseSqlPath).Path,[Text.Encoding]::UTF8)
  $base = $base -replace '(?m)^SET TRANSACTION READ ONLY;\s*\r?\n',''
  [void]$sql.AppendLine('-- Existing structural, relationship, sequence and revision checks (26 tables / 26 sequences expected after additive Level 2 migration).')
  [void]$sql.AppendLine($base)
}

[void]$sql.AppendLine('-- Baseline is the 25-table pre-migration snapshot. The new revision table/sequence are the authorized Level 2 delta.')
[void]$sql.AppendLine('-- Scalar comparison includes every primary-key and non-LOB value. Text is escaped reversibly before comparison; NULL remains SQL NULL.')
$batchSize = 12
foreach ($table in $tables) {
  $tableRows = @(Get-PropertyValue $snapshot.data $table)
  $columns = @($columnsByTable[$table])
  $keyColumns = @($primaryKeysByTable[$table])
  $columnMap = @{}; foreach ($column in $columns) { $columnMap[[string]$column.COLUMN_NAME] = $column; Assert-Identifier ([string]$column.COLUMN_NAME) }
  $scalarColumns = @($columns | Where-Object { $_.DATA_TYPE -notin @('CLOB','NCLOB','BLOB','BFILE') })
  $quotedScalarNames = @($scalarColumns | ForEach-Object { '"' + $_.COLUMN_NAME + '"' })
  $actualScalar = [Collections.Generic.List[string]]::new()
  foreach ($column in $scalarColumns) {
    $name = [string]$column.COLUMN_NAME; $type = [string]$column.DATA_TYPE
    if ($type -in @('VARCHAR2','CHAR','NVARCHAR2','NCHAR')) { $actualScalar.Add('CAST(ASCIISTR(a."' + $name + '") AS VARCHAR2(4000)) AS "' + $name + '"') }
    else { $actualScalar.Add('a."' + $name + '" AS "' + $name + '"') }
  }
  $actualTableCount = [int](Get-PropertyValue $snapshot.row_counts $table)
  $keyGroup = ($keyColumns | ForEach-Object { '"' + $_ + '"' }) -join ','
  [void]$sql.AppendLine("SELECT 'ROW_COUNT|$table|EXPECTED=$($tableRows.Count)' marker, (SELECT COUNT(*) FROM $table) actual_rows, (SELECT COUNT(*) FROM (SELECT $keyGroup FROM $table GROUP BY $keyGroup HAVING COUNT(*)>1)) duplicate_primary_keys FROM DUAL;")
  for ($offset = 0; $offset -lt $tableRows.Count; $offset += $batchSize) {
    $end = [Math]::Min($offset + $batchSize, $tableRows.Count)
    $chunkRows = @($tableRows[$offset..($end - 1)])
    $expectedSelects = [Collections.Generic.List[string]]::new()
    foreach ($row in $chunkRows) {
      $selects = [Collections.Generic.List[string]]::new()
      foreach ($column in $scalarColumns) {
        $name = [string]$column.COLUMN_NAME; $value = Get-PropertyValue $row $name; $type = [string]$column.DATA_TYPE
        $selects.Add((ConvertTo-SqlValue $value $type -CanonicalText) + ' AS "' + $name + '"')
      }
      $expectedSelects.Add('SELECT ' + ($selects -join ',') + ' FROM DUAL')
    }
    $actualProjection = ($actualScalar -join ',')
    $batchLabel = [int]([Math]::Floor($offset / $batchSize) + 1)
    $query = @"
WITH expected_rows AS (
  $($expectedSelects -join "`n  UNION ALL`n  ")
), actual_rows AS (
  SELECT $actualProjection FROM $table a
   WHERE EXISTS (SELECT 1 FROM expected_rows e WHERE $(($keyColumns | ForEach-Object { 'e."' + $_ + '"=a."' + $_ + '"' }) -join ' AND '))
), differences AS (
  SELECT * FROM (SELECT $($quotedScalarNames -join ',') FROM expected_rows MINUS SELECT $($quotedScalarNames -join ',') FROM actual_rows)
  UNION ALL
  SELECT * FROM (SELECT $($quotedScalarNames -join ',') FROM actual_rows MINUS SELECT $($quotedScalarNames -join ',') FROM expected_rows)
)
SELECT 'DATA_CONTENT_DELTA|$table|BATCH=$batchLabel' marker, COUNT(*) mismatch_rows FROM differences;
"@
    [void]$sql.AppendLine($query.TrimEnd())
  }
}

[void]$sql.AppendLine('-- CLOB/NCLOB comparison is full length and chunked. It detects NULL vs empty CLOB and NULL vs the text literal <NULL>. Keys are embedded locally but never selected in output.')
$lobChunkChars = 100
$lobBatchLimit = 24000
$lobComparisons = [Collections.Generic.List[object]]::new()
foreach ($table in $tables) {
  $columns = @($columnsByTable[$table]); $keyColumns = @($primaryKeysByTable[$table]); $columnMap = @{}; foreach ($column in $columns) { $columnMap[[string]$column.COLUMN_NAME] = $column }
  foreach ($column in @($columns | Where-Object DATA_TYPE -in @('CLOB','NCLOB'))) {
    $name = [string]$column.COLUMN_NAME
    foreach ($row in @(Get-PropertyValue $snapshot.data $table)) {
      $value = Get-PropertyValue $row $name
      $keyPredicate = Get-KeyPredicate $row $keyColumns $columnMap
      if ($null -eq $value) {
        $branch = "SELECT CASE WHEN a.`"$name`" IS NULL THEN 0 ELSE 1 END mismatch FROM $table a WHERE $keyPredicate"
        $lobComparisons.Add([pscustomobject]@{ Table=$table; Column=$name; Row=$row; Branch=$branch })
        continue
      }
      $text = [string]$value
      if ($text.Length -eq 0) {
        $branch = "SELECT CASE WHEN a.`"$name`" IS NOT NULL AND DBMS_LOB.GETLENGTH(a.`"$name`")=0 THEN 0 ELSE 1 END mismatch FROM $table a WHERE $keyPredicate"
        $lobComparisons.Add([pscustomobject]@{ Table=$table; Column=$name; Row=$row; Branch=$branch })
        continue
      }
      $chunks = [Collections.Generic.List[object]]::new()
      $offset = 0
      while ($offset -lt $text.Length) {
        $rawChunk = Get-ExpectedChunk $text $offset $lobChunkChars
        if ($rawChunk.Length -eq 0) { throw 'INVALID_CLOB_CHUNK_BOUNDARY' }
        $canonicalChunk = ConvertTo-CanonicalAscii $rawChunk
        $expression = ConvertTo-SqlString $canonicalChunk
        if ($expression.Length -gt 3900) { throw 'CLOB_CHUNK_EXCEEDS_ORACLE_LITERAL_BOUND' }
        $position = $offset + 1
        $expectedLength = $text.Length
        $branch = "SELECT CASE WHEN a.`"$name`" IS NOT NULL AND DBMS_LOB.GETLENGTH(a.`"$name`")=$expectedLength AND ASCIISTR(DBMS_LOB.SUBSTR(a.`"$name`",$($rawChunk.Length),$position))=$expression THEN 0 ELSE 1 END mismatch FROM $table a WHERE $keyPredicate"
        $chunks.Add([pscustomobject]@{ Table=$table; Column=$name; Row=$row; Branch=$branch })
        $offset += $rawChunk.Length
      }
      foreach ($chunk in $chunks) { $lobComparisons.Add($chunk) }
    }
  }
}
$lobBatches = [Collections.Generic.List[object]]::new()
$currentBatch = [Collections.Generic.List[string]]::new()
$currentBatchLength = 0
foreach ($comparison in $lobComparisons) {
  $branch = 'SELECT NVL((SELECT mismatch FROM (' + $comparison.Branch + ')),1) mismatch FROM DUAL'
  $additionLength = $branch.Length + 16
  if ($currentBatch.Count -gt 0 -and $currentBatchLength + $additionLength -gt $lobBatchLimit) {
    $lobBatches.Add($currentBatch.ToArray())
    $currentBatch = [Collections.Generic.List[string]]::new()
    $currentBatchLength = 0
  }
  if ($additionLength -gt $lobBatchLimit) { throw 'SINGLE_CLOB_CHECK_EXCEEDS_SQL_BATCH_LIMIT' }
  $currentBatch.Add($branch)
  $currentBatchLength += $additionLength
}
if ($currentBatch.Count -gt 0) { $lobBatches.Add($currentBatch.ToArray()) }
for ($index = 0; $index -lt $lobBatches.Count; $index++) {
  $branches = @($lobBatches[$index])
  $batch = $index + 1
  [void]$sql.AppendLine("SELECT 'CLOB_CONTENT_DELTA|BATCH=$batch' marker, SUM(mismatch) mismatch_chunks FROM (`n  $($branches -join "`n  UNION ALL`n  ")`n);")
}

[void]$sql.AppendLine("SELECT 'I62_READONLY_DELTA_COMPLETE|BASELINE=$actualSnapshotHash|TABLES=$($tables.Count)|ROWS=$rowTotal|CLOB_CELLS=$($lobComparisons.Count)' terminal_marker FROM DUAL;")
$resolvedOutput = [IO.Path]::GetFullPath($OutputPath)
$outputDirectory = Split-Path -Parent $resolvedOutput
if (-not (Test-Path -LiteralPath $outputDirectory)) { New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null }
[IO.File]::WriteAllText($resolvedOutput,$sql.ToString(),[Text.UTF8Encoding]::new($false))
$outputHash = (Get-FileHash -LiteralPath $resolvedOutput -Algorithm SHA256).Hash.ToUpperInvariant()
Write-Output "COMPARATOR_GENERATED=YES"
Write-Output "SNAPSHOT_SHA256=$actualSnapshotHash"
Write-Output "MANIFEST_SHA256=$manifestHash"
Write-Output "TABLES=$($tables.Count) ROWS=$rowTotal CLOB_COMPARISON_CHUNKS=$($lobComparisons.Count)"
Write-Output "PRIVATE_SQL_PATH=$resolvedOutput"
Write-Output "PRIVATE_SQL_BYTES=$((Get-Item -LiteralPath $resolvedOutput).Length)"
Write-Output "PRIVATE_SQL_SHA256=$outputHash"
