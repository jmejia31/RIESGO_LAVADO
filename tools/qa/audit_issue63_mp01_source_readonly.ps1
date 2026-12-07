param(
    [string]$ProjectPath = (Join-Path $PSScriptRoot '../../backend/RL.API/RL.API.csproj'),
    [string]$OracleAssemblyPath = (Join-Path $PSScriptRoot '../../backend/RL.API/bin/Release/net10.0/Oracle.ManagedDataAccess.dll')
)

$ErrorActionPreference = 'Stop'
$expected = [ordered]@{
    MR_AREA_PRINCIPAL = 22
    MR_AREA_RESPONSABLE = 35
    MR_AREA_CONSOLIDADA = 1
    MR_TIPO_RIESGO = 12
    MR_FRECUENCIA_1_5 = 5
    MR_IMPACTO_1_5 = 5
    MR_REGIMEN_AFECTADO = 7
    MR_EFECTIVIDAD_CONTROLES = 6
    MR_RESPUESTA_RIESGO = 4
    MON_ESTADO_RIESGO = 3
    MON_ESTADO_CONTROL = 3
}

function Get-TextProperty($Object, [string[]]$Names) {
    foreach ($name in $Names) {
        if ($Object -is [System.Collections.IDictionary]) {
            if ($Object.Contains($name) -and $null -ne $Object[$name]) { return [string]$Object[$name] }
            continue
        }
        $property = $Object.PSObject.Properties[$name]
        if ($null -ne $property -and $null -ne $property.Value) {
            return [string]$property.Value
        }
    }
    return $null
}

$secretLines = @(dotnet user-secrets list --project $ProjectPath 2>$null)
$secretLine = $secretLines | Where-Object { $_ -match '^ConnectionStrings:OracleDB_Production\s*=' } | Select-Object -First 1
if (-not $secretLine) { throw 'The configured Oracle production connection-string key was not found.' }

$connectionString = ($secretLine -split ' = ', 2)[1]
if (-not (Test-Path -LiteralPath $OracleAssemblyPath)) { throw 'Oracle.ManagedDataAccess.dll is missing; build the API first.' }
Add-Type -Path $OracleAssemblyPath
$builder = [Oracle.ManagedDataAccess.Client.OracleConnectionStringBuilder]::new($connectionString)
$builder.Pooling = $false
$connection = [Oracle.ManagedDataAccess.Client.OracleConnection]::new($builder.ConnectionString)

try {
    $connection.Open()
    $command = $connection.CreateCommand()
    $command.CommandText = 'SET TRANSACTION READ ONLY'
    [void]$command.ExecuteNonQuery()

    $command.CommandText = "SELECT SYS_CONTEXT('USERENV','DB_NAME') || '|' || SYS_CONTEXT('USERENV','SERVICE_NAME') || '|' || SYS_CONTEXT('USERENV','CURRENT_SCHEMA') FROM DUAL"
    $identity = [string]$command.ExecuteScalar()

    $command.CommandText = @'
        SELECT v.VER_ID, v.VER_JSON, v.VER_HASH
          FROM RL_MR_VERSIONES_FORMULARIO v
          JOIN RL_MR_FAMILIAS_FORMULARIO f ON f.FAM_ID = v.VER_FAMILIA_ID
         WHERE f.FAM_CODIGO = 'MP01' AND v.VER_VERSION = 1
         ORDER BY v.VER_ID
'@
    $reader = $command.ExecuteReader()
    $sources = [System.Collections.Generic.List[object]]::new()
    while ($reader.Read()) {
        $sources.Add([pscustomobject]@{
            Id = [long]$reader.GetValue(0)
            Json = [string]$reader.GetValue(1)
            Hash = [string]$reader.GetValue(2)
        })
    }
    $reader.Close()
    if ($sources.Count -ne 1) {
        throw "Expected one MP01 v1 source candidate; found $($sources.Count). No source was selected."
    }

    $source = $sources[0]
    $sourceHash = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($source.Json))).ToLowerInvariant()
    $root = ConvertFrom-Json -InputObject $source.Json -AsHashtable -Depth 100
    $definition = if ($root.ContainsKey('definicionFormulario')) { $root['definicionFormulario'] } else { $root }
    $catalogNode = if ($definition.ContainsKey('catalogos')) { $definition['catalogos'] } else { $definition['catálogos'] }
    if ($catalogNode -is [System.Collections.IDictionary]) { $sourceCatalogs = @($catalogNode.Values) } else { $sourceCatalogs = @($catalogNode) }
    $sourceByCode = @{}
    foreach ($catalog in $sourceCatalogs) {
        $code = Get-TextProperty $catalog @('codigo', 'code')
        if ([string]::IsNullOrWhiteSpace($code) -or $sourceByCode.ContainsKey($code)) { throw 'MP01 v1 has an empty or duplicate catalog code.' }
        # Keep the conditional's output inside the array subexpression. Without
        # this outer wrapper PowerShell enumerates a singleton hashtable and
        # .Count reports its property count instead of one catalog element.
        $items = @(if ($catalog.ContainsKey('elementos')) { $catalog['elementos'] } else { $catalog['elementosRespaldo'] })
        $sourceByCode[$code] = [pscustomobject]@{ Snapshot = $catalog; Items = $items }
    }
    foreach ($code in $expected.Keys) {
        if (-not $sourceByCode.ContainsKey($code)) { throw "MP01 v1 is missing required catalog $code." }
    }
    foreach ($code in $sourceByCode.Keys) {
        $entry = $sourceByCode[$code]
        if ([string]::IsNullOrWhiteSpace((Get-TextProperty $entry.Snapshot @('nombre', 'name')))) { throw "MP01 v1 catalog $code has no descriptive name." }
        if ($entry.Items.Count -eq 0) { throw "MP01 v1 catalog $code has no elements." }
        $seenItemCodes = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
        foreach ($item in $entry.Items) {
            $itemCode = Get-TextProperty $item @('codigo', 'code', 'clave', 'id')
            $itemValue = Get-TextProperty $item @('valor', 'value', 'etiqueta', 'label', 'nombre')
            $orderValue = $item['orden']
            if ([string]::IsNullOrWhiteSpace($itemCode) -or [string]::IsNullOrWhiteSpace($itemValue) -or -not $seenItemCodes.Add($itemCode)) {
                throw "MP01 v1 catalog $code has a blank or duplicated element identity/value."
            }
            if ($orderValue -isnot [byte] -and $orderValue -isnot [int16] -and $orderValue -isnot [int32] -and $orderValue -isnot [int64]) {
                throw "MP01 v1 catalog $code contains an element without an integer order."
            }
        }
    }

    $command.CommandText = 'SELECT CAT_ID, CAT_CODIGO, CAT_NOMBRE, CAT_ACTIVO FROM RL_MR_CATALOGOS ORDER BY CAT_CODIGO'
    $reader = $command.ExecuteReader()
    $physical = @{}
    while ($reader.Read()) {
        $code = [string]$reader.GetValue(1)
        $physical[$code] = [ordered]@{ Id = [long]$reader.GetValue(0); Name = [string]$reader.GetValue(2); Active = [int]$reader.GetValue(3); Items = @() }
    }
    $reader.Close()

    $command.CommandText = @'
        SELECT c.CAT_CODIGO, e.ELE_CODIGO, e.ELE_VALOR, e.ELE_ORDEN, e.ELE_ACTIVO
          FROM RL_MR_ELEMENTOS_CATALOGO e
          JOIN RL_MR_CATALOGOS c ON c.CAT_ID = e.ELE_CATALOGO_ID
         ORDER BY c.CAT_CODIGO, e.ELE_ORDEN, e.ELE_CODIGO
'@
    $reader = $command.ExecuteReader()
    while ($reader.Read()) {
        $code = [string]$reader.GetValue(0)
        if ($physical.ContainsKey($code)) {
            $physical[$code].Items += ,[pscustomobject]@{
                Code = [string]$reader.GetValue(1)
                Value = [string]$reader.GetValue(2)
                Order = [int]$reader.GetValue(3)
                Active = [int]$reader.GetValue(4)
            }
        }
    }
    $reader.Close()

    $command.CommandText = "SELECT CASE WHEN COUNT(*)=1 THEN 'YES' ELSE 'NO' END FROM USER_TABLES WHERE TABLE_NAME='RL_MR_CATALOGOS_REVISIONES'"
    $revisionTablePresent = [string]$command.ExecuteScalar()
    $command.CommandText = "SELECT CASE WHEN COUNT(*)=1 THEN 'YES' ELSE 'NO' END FROM USER_SEQUENCES WHERE SEQUENCE_NAME='SEQ_RL_MR_CAT_REVISIONES'"
    $revisionSequencePresent = [string]$command.ExecuteScalar()

    $sourceTotal = 0
    $exactCount = 0
    Write-Output "ORACLE_IDENTITY=$identity"
    Write-Output "MP01_V1_ID=$($source.Id)"
    Write-Output "MP01_V1_HASH_VALID=$($source.Hash -eq $sourceHash)"
    Write-Output "MP01_V1_HASH=$sourceHash"
    Write-Output "MP01_V1_CATALOG_COUNT=$($sourceCatalogs.Count)"
    Write-Output 'MP01_V1_REQUIRED_CODES_AND_ITEMS_VALID=PASS'
    foreach ($code in $expected.Keys) {
        $sourceEntry = $sourceByCode[$code]
        $itemCount = if ($sourceEntry) { $sourceEntry.Items.Count } else { 0 }
        $sourceTotal += $itemCount

        $physicalEntry = $physical[$code]
        $exact = $false
        if ($sourceEntry -and $physicalEntry -and $physicalEntry.Active -eq 1 -and $physicalEntry.Items.Count -eq $itemCount) {
            $sourceName = Get-TextProperty $sourceEntry.Snapshot @('nombre', 'name', 'etiqueta')
            $exact = $physicalEntry.Name -ceq $sourceName
            foreach ($item in $sourceEntry.Items) {
                $itemCode = Get-TextProperty $item @('codigo', 'code', 'clave', 'id')
                $itemValue = Get-TextProperty $item @('valor', 'value', 'etiqueta', 'label', 'nombre')
                $itemOrder = [int]$item['orden']
                $itemActive = if ($null -eq $item['activo'] -or [bool]$item['activo']) { 1 } else { 0 }
                $physicalItem = $physicalEntry.Items | Where-Object { $_.Code -ceq $itemCode } | Select-Object -First 1
                if (-not $physicalItem -or $physicalItem.Value -cne $itemValue -or $physicalItem.Order -ne $itemOrder -or $physicalItem.Active -ne $itemActive) { $exact = $false; break }
            }
        }
        if ($exact) { $exactCount++ }
        $physicalCount = if ($physicalEntry) { $physicalEntry.Items.Count } else { 'MISSING' }
        $physicalId = if ($physicalEntry) { $physicalEntry.Id } else { 'MISSING' }
        Write-Output ("CATALOG={0}|REFERENCE_ITEMS={1}|SOURCE_ITEMS={2}|PHYSICAL_ITEMS={3}|EXACT={4}|PHYSICAL_ID={5}" -f $code, $expected[$code], $itemCount, $physicalCount, $exact, $physicalId)
    }

    Write-Output "MP01_V1_REQUIRED_ITEMS_TOTAL=$sourceTotal"
    Write-Output "PHYSICAL_HEADER_COUNT=$($physical.Count)"
    Write-Output "PHYSICAL_ITEM_COUNT=$(($physical.Values | ForEach-Object { $_.Items.Count } | Measure-Object -Sum).Sum)"
    Write-Output "REQUIRED_CATALOGS_EXACT_MATCHES=$exactCount"
    Write-Output "REVISION_TABLE_PRESENT=$revisionTablePresent"
    Write-Output "REVISION_SEQUENCE_PRESENT=$revisionSequencePresent"
    foreach ($code in $physical.Keys) {
        if (-not $expected.Contains($code)) {
            Write-Output ("PRESERVED_EXTRA={0}|ID={1}|ITEMS={2}|ACTIVE={3}" -f $code, $physical[$code].Id, $physical[$code].Items.Count, $physical[$code].Active)
        }
    }
    Write-Output 'INSTITUTIONAL_DDL_DML=0'
} finally {
    if ($null -ne $connection) { $connection.Dispose() }
    $connectionString = $null
    $builder = $null
    $secretLine = $null
    $secretLines = $null
}
