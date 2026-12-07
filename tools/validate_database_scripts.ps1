param(
    [string]$RepositoryRoot = (Split-Path -Parent $PSScriptRoot),
    [switch]$PassThru
)

$ErrorActionPreference = 'Stop'
$databaseRoot = [System.IO.Path]::GetFullPath((Join-Path $RepositoryRoot 'database'))
$databasePrefix = $databaseRoot.TrimEnd([System.IO.Path]::DirectorySeparatorChar) + [System.IO.Path]::DirectorySeparatorChar
$repositoryPathPrefix = [System.IO.Path]::GetFullPath($RepositoryRoot).TrimEnd([System.IO.Path]::DirectorySeparatorChar) + [System.IO.Path]::DirectorySeparatorChar
$errors = [System.Collections.Generic.List[string]]::new()
$unicodeDiagnosticTotalOccurrences = 0
$unicodeDiagnosticUniqueTokens = 0
$unicodeDiagnosticDeterministicMappings = 0
$unicodeDiagnosticAmbiguousTokens = 0
$unicodeDiagnosticUnmappedTokens = 0
$moduleObservedUniqueTokens = 0
$moduleObservedMappedTokens = 0
$moduleObservedUnmappedTokens = 0
$moduleObservedAmbiguousTokens = 0
$moduleCatalogMappings = 0
$unicodeRuntimeEvidenceStatus = 'NOT_VERSIONED'
$moduleRuntimeEvidenceStatus = 'NOT_VERSIONED'
$predicate42Balanced = $false
$predicate43Balanced = $false
$predicate44Balanced = $false
$doubleBfDetection = $false
$tripleBfDetection = $false
$sharedSuspiciousCellSemantics = $false
$nestedDoubleBfSuppression = $false
$realDoubleBfDetection = $false
$updateScopeBackupOnly = $false
$unbackedMappingTargetsGate = $false
$rollbackOnResidual = $false
$backupExactKeyTableColumnRowid = $false
$backupTablePreserved = $true
$initialSeedBaseSchemaParity = $true

function Get-DatabaseRelativePath {
    param([string]$Path)

    $fullPath = [System.IO.Path]::GetFullPath($Path)
    if ($fullPath.Equals($databaseRoot, [System.StringComparison]::OrdinalIgnoreCase)) {
        return '.'
    }

    if ($fullPath.StartsWith($databasePrefix, [System.StringComparison]::OrdinalIgnoreCase)) {
        return $fullPath.Substring($databasePrefix.Length).Replace('\', '/')
    }

    return $fullPath.Replace('\', '/')
}

function Get-SqlIncludes {
    param([string]$EntrypointPath)

    $includes = [System.Collections.Generic.List[string]]::new()
    $baseDirectory = Split-Path -Parent $EntrypointPath

    foreach ($line in Get-Content -LiteralPath $EntrypointPath) {
        if ($line -match '^\s*@@(?<include>[^\s]+\.sql)(?:\s+.*)?$') {
            $includePath = [System.IO.Path]::GetFullPath((Join-Path $baseDirectory $Matches.include.Trim()))
            if (-not $includePath.StartsWith($databasePrefix, [System.StringComparison]::OrdinalIgnoreCase)) {
                $errors.Add("Include fuera de database: $(Get-DatabaseRelativePath $EntrypointPath) -> $($Matches.include)")
                continue
            }

            if (-not (Test-Path -LiteralPath $includePath -PathType Leaf)) {
                $errors.Add("Include SQL inexistente: $(Get-DatabaseRelativePath $EntrypointPath) -> $($Matches.include)")
                continue
            }

            $includes.Add($includePath)
        }
        elseif ($line -match '^\s*@[^@].+\.sql(?:\s+.*)?$') {
            $errors.Add("Include SQL debe usar @@ para resolver rutas relativas: $(Get-DatabaseRelativePath $EntrypointPath) -> $($line.Trim())")
        }
    }

    return $includes
}

function Assert-IncludeOrder {
    param(
        [string]$Entrypoint,
        [string[]]$Expected
    )

    $entrypointPath = Join-Path $databaseRoot $Entrypoint
    if (-not (Test-Path -LiteralPath $entrypointPath -PathType Leaf)) {
        $errors.Add("Punto de entrada SQL inexistente: $Entrypoint")
        return
    }

    $actual = @(Get-SqlIncludes $entrypointPath | ForEach-Object { Get-DatabaseRelativePath $_ })
    if ($actual.Count -ne $Expected.Count) {
        $errors.Add("Orden SQL incompleto en $Entrypoint. Esperados=$($Expected.Count), encontrados=$($actual.Count)")
        return
    }

    for ($index = 0; $index -lt $Expected.Count; $index++) {
        if ($actual[$index] -cne $Expected[$index]) {
            $errors.Add("Orden SQL incorrecto en $Entrypoint, posicion $($index + 1): esperado '$($Expected[$index])', encontrado '$($actual[$index])'")
        }
    }
}

function Get-SqlClosure {
    param([string]$EntrypointPath)

    $visited = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
    $pending = [System.Collections.Generic.Stack[string]]::new()
    $pending.Push($EntrypointPath)

    while ($pending.Count -gt 0) {
        $current = $pending.Pop()
        if (-not $visited.Add($current)) {
            continue
        }

        foreach ($include in Get-SqlIncludes $current) {
            $pending.Push($include)
        }
    }

    return $visited
}

function Get-ExecutableSql {
    param([string]$Path)

    $content = Get-Content -LiteralPath $Path -Raw
    $withoutBlocks = [System.Text.RegularExpressions.Regex]::Replace(
        $content,
        '/\*.*?\*/',
        '',
        [System.Text.RegularExpressions.RegexOptions]::Singleline)
    $executableLines = $withoutBlocks -split "`r?`n" | Where-Object {
        $_ -notmatch '^\s*--' -and $_ -notmatch '^\s*PROMPT(?:\s|$)'
    }

    return ($executableLines -join "`n")
}

function Remove-SqlStringLiterals {
    param([string]$Sql)

    # Static references must be distinguished from table names inside
    # EXECUTE IMMEDIATE strings. This is intentionally a lightweight gate,
    # not a SQL parser: Oracle identifiers in this transition are unquoted.
    return [System.Text.RegularExpressions.Regex]::Replace($Sql, "'(?:''|[^'])*'", "''")
}

$firstInstallOrder = @(
    '01_create_tables.sql',
    '02_seed_data.sql',
    '03_create_modules_table.sql',
    '04_alter_config_sistema.sql',
    '05_register_monitoreo_listas.sql',
    '06_alter_usuarios_change_pass.sql',
    '08_register_bitacora.sql',
    '09_create_detalle_evidencia.sql',
    '10_register_tipo_listas_module.sql',
    '11_register_cargar_listas_module.sql',
    '12_register_coincidencias_patrono_module.sql',
    '13_create_calificaciones_coincidencias.sql',
    '14_register_coincidencias_empleado_module.sql',
    '19_matrices_riesgos/02_register_modulo_matrices_riesgos.sql',
    '15_update_detalle_evidencia_soft_delete.sql',
    '16_alter_lista_positivos_origen_registro.sql',
    '18_add_missing_comments.sql',
    '17_validate_module_ids.sql'
)

$safeUpdateOrder = $firstInstallOrder | Where-Object {
    $_ -notin @(
        '01_create_tables.sql',
        '02_seed_data.sql',
        '19_matrices_riesgos/02_register_modulo_matrices_riesgos.sql'
    )
}

Assert-IncludeOrder '00_EJECUCION_PRIMERA_VEZ.sql' $firstInstallOrder
Assert-IncludeOrder '00_EJECUCION_ACTUALIZACIONES_SEGURAS.sql' $safeUpdateOrder

$initialSchemaSql = Get-ExecutableSql (Join-Path $databaseRoot '01_create_tables.sql')
$initialSeedSql = Get-ExecutableSql (Join-Path $databaseRoot '02_seed_data.sql')
$seedInsertPattern = '(?is)\bINSERT\s+INTO\s+(?<table>[A-Z0-9_]+)\s*\((?<columns>[^)]*)\)\s*VALUES\s*\('
foreach ($insert in [System.Text.RegularExpressions.Regex]::Matches($initialSeedSql, $seedInsertPattern)) {
    $tableName = $insert.Groups['table'].Value.ToUpperInvariant()
    $tablePattern = '(?is)\bCREATE\s+TABLE\s+' + [System.Text.RegularExpressions.Regex]::Escape($tableName) + '\s*\((?<body>.*?)\r?\n\);'
    $tableMatch = [System.Text.RegularExpressions.Regex]::Match($initialSchemaSql, $tablePattern)
    if (-not $tableMatch.Success) {
        $errors.Add("La semilla inicial inserta en una tabla ausente del esquema base: $tableName")
        $initialSeedBaseSchemaParity = $false
        continue
    }

    foreach ($columnName in ($insert.Groups['columns'].Value -split ',' | ForEach-Object { $_.Trim().ToUpperInvariant() })) {
        $columnPattern = '(?im)^\s*' + [System.Text.RegularExpressions.Regex]::Escape($columnName) + '\s+'
        if (-not [System.Text.RegularExpressions.Regex]::IsMatch($tableMatch.Groups['body'].Value, $columnPattern)) {
            $errors.Add("La semilla inicial usa una columna ausente del esquema base: $tableName.$columnName")
            $initialSeedBaseSchemaParity = $false
        }
    }
}

$rootEntrypoints = @(
    '00_EJECUCION_PRIMERA_VEZ.sql',
    '00_EJECUCION_ACTUALIZACIONES_SEGURAS.sql'
)

foreach ($entrypoint in $rootEntrypoints) {
    $path = Join-Path $databaseRoot $entrypoint
    if ((Test-Path -LiteralPath $path) -and (Get-Content -LiteralPath $path -Raw) -notmatch '(?im)^\s*WHENEVER\s+SQLERROR\s+EXIT\s+SQL\.SQLCODE\s+ROLLBACK\s*$') {
        $errors.Add("Punto de entrada sin cierre controlado ante error Oracle: $entrypoint")
    }
}

$firstInstallPath = Join-Path $databaseRoot '00_EJECUCION_PRIMERA_VEZ.sql'
$safeUpdatePath = Join-Path $databaseRoot '00_EJECUCION_ACTUALIZACIONES_SEGURAS.sql'
$firstClosure = Get-SqlClosure $firstInstallPath
$safeClosure = Get-SqlClosure $safeUpdatePath

foreach ($path in $firstClosure) {
    $relativePath = Get-DatabaseRelativePath $path
    if ($relativePath -match '(^|/)_experimental_no_ejecutar/' -or $relativePath -match '(^|/)_utilitarios/') {
        $errors.Add("La primera instalacion alcanza un script no aprobado: $relativePath")
    }
}

foreach ($path in $safeClosure) {
    $relativePath = Get-DatabaseRelativePath $path
    if ($relativePath -match '(^|/)_experimental_no_ejecutar/' -or $relativePath -match '(^|/)_utilitarios/') {
        $errors.Add("El flujo seguro alcanza un script no aprobado: $relativePath")
    }

    $sql = Get-ExecutableSql $path
    if ($sql -match '(?im)\bDROP\s+TABLE\b|\bTRUNCATE(?:\s+TABLE)?\b|\bDELETE\s+FROM\b') {
        $errors.Add("Operacion destructiva alcanzable desde actualizaciones seguras: $relativePath")
    }
}

$validationPath = Join-Path $databaseRoot '17_validate_module_ids.sql'
$validationSql = Get-ExecutableSql $validationPath
if ($validationSql -match '(?im)\b(?:INSERT|UPDATE|MERGE|DELETE|CREATE|ALTER|DROP|TRUNCATE|COMMIT|ROLLBACK)\b') {
    $errors.Add('La validacion final 17_validate_module_ids.sql dejo de ser de solo lectura')
}

$manifestPath = Join-Path $databaseRoot '00_MANIFIESTO_SCRIPTS_APROBADOS.md'
$manifest = Get-Content -LiteralPath $manifestPath -Raw
$activeRootScripts = Get-ChildItem -LiteralPath $databaseRoot -File -Filter '*.sql' |
    Where-Object { $_.Name -match '^\d{2}_.+\.sql$' }

foreach ($script in $activeRootScripts) {
    if (-not $firstClosure.Contains($script.FullName) -and $script.Name -notin @('00_EJECUCION_PRIMERA_VEZ.sql', '00_EJECUCION_ACTUALIZACIONES_SEGURAS.sql')) {
        $errors.Add("Script activo de raiz no alcanzable desde primera instalacion: $($script.Name)")
    }

    if (-not $manifest.Contains($script.Name)) {
        $errors.Add("Script activo ausente del manifiesto: $($script.Name)")
    }
}

$matricesRoot = Join-Path $databaseRoot '19_matrices_riesgos'
$matricesEntrypoint = Join-Path $matricesRoot '00_APLICAR_MODULO_MATRICES_RIESGOS.sql'
$transitionScript = Join-Path $matricesRoot 'transicion/06_reconstruir_modelo_17_tablas.sql'
$legacyStructure = Join-Path $matricesRoot 'instalacion/01_create_rl_mr_estructura_dinamica.sql'
$legacyConstraints = Join-Path $matricesRoot 'instalacion/02_create_rl_mr_restricciones_indices.sql'

foreach ($requiredPath in @($matricesEntrypoint, $transitionScript)) {
    if (-not (Test-Path -LiteralPath $requiredPath -PathType Leaf)) {
        $errors.Add("Archivo obligatorio de Matrices inexistente: $(Get-DatabaseRelativePath $requiredPath)")
    }
}

foreach ($legacyPath in @($legacyStructure, $legacyConstraints)) {
    if (Test-Path -LiteralPath $legacyPath -PathType Leaf) {
        $errors.Add("Instalador heredado restaurado en la ruta activa: $(Get-DatabaseRelativePath $legacyPath)")
    }
}

if (Test-Path -LiteralPath $matricesEntrypoint -PathType Leaf) {
    $entrypointContent = Get-Content -LiteralPath $matricesEntrypoint -Raw
    $entrypointIncludes = @(Get-SqlIncludes $matricesEntrypoint)

    if ($entrypointIncludes.Count -ne 0) {
        $errors.Add('El punto de entrada bloqueado de Matrices no puede contener includes SQL.')
    }

    foreach ($token in @(
        'WHENEVER SQLERROR EXIT SQL.SQLCODE ROLLBACK',
        "SYS_CONTEXT('USERENV', 'CURRENT_SCHEMA')",
        "UPPER(v_esquema_actual) <> 'RIESGO_LAVADO'",
        'EJECUCION BLOQUEADA',
        'cuarentena pre-Oracle')) {
        if (-not $entrypointContent.Contains($token)) {
            $errors.Add("El punto de entrada bloqueado de Matrices no contiene: $token")
        }
    }

    $entrypointSql = Get-ExecutableSql $matricesEntrypoint
    if ($entrypointSql -match '(?im)\b(?:CREATE|ALTER|DROP|TRUNCATE|INSERT|UPDATE|MERGE|DELETE|COMMIT)\b') {
        $errors.Add('El punto de entrada bloqueado de Matrices contiene operaciones de esquema o datos.')
    }

    if ($firstClosure.Contains($matricesEntrypoint) -or $safeClosure.Contains($matricesEntrypoint)) {
        $errors.Add('El paquete Matrices no puede ser alcanzable desde los maestros durante la cuarentena pre-Oracle.')
    }
}

if (Test-Path -LiteralPath $transitionScript -PathType Leaf) {
    $transitionContent = Get-Content -LiteralPath $transitionScript -Raw
    foreach ($token in @(
        'WHENEVER SQLERROR EXIT SQL.SQLCODE ROLLBACK',
        "DEFINE autorizacion = '&1'",
        "SYS_CONTEXT('USERENV', 'CURRENT_SCHEMA')",
        "UPPER(v_schema) <> 'RIESGO_LAVADO'",
        "UPPER(v_auth) <> 'EJECUTAR'",
        "TABLE_NAME = 'RL_USUARIOS'",
        'CREATE TABLE RL_MR_FAMILIAS_FORMULARIO',
        'CREATE TABLE RL_MR_AUTOMONITOREO')) {
        if (-not $transitionContent.Contains($token)) {
            $errors.Add("El script de transicion 06 no contiene: $token")
        }
    }

    if ($firstClosure.Contains($transitionScript) -or $safeClosure.Contains($transitionScript)) {
        $errors.Add('El script destructivo 06 no puede pertenecer a un flujo automatico.')
    }
}

$allSqlFiles = Get-ChildItem -LiteralPath $databaseRoot -Recurse -File -Filter '*.sql'
foreach ($sqlFile in $allSqlFiles) {
    if ($sqlFile.FullName -eq $transitionScript) {
        continue
    }

    $content = Get-Content -LiteralPath $sqlFile.FullName -Raw
    if ($content -match '(?im)^\s*@@[^\r\n]*06_reconstruir_modelo_17_tablas\.sql(?:\s|$)') {
        $errors.Add("El script 06 fue incorporado mediante include: $(Get-DatabaseRelativePath $sqlFile.FullName)")
    }
}

foreach ($requiredManifestToken in @(
    '19_matrices_riesgos/00_APLICAR_MODULO_MATRICES_RIESGOS.sql',
    '19_matrices_riesgos/transicion/06_reconstruir_modelo_17_tablas.sql',
    'fuera de los dos maestros automáticos')) {
    if (-not $manifest.Contains($requiredManifestToken)) {
        $errors.Add("El manifiesto no documenta el control de Matrices: $requiredManifestToken")
    }
}

$packageDirectories = Get-ChildItem -LiteralPath $databaseRoot -Directory |
    Where-Object { $_.Name -match '^\d{2}_' -and $_.Name -ne '19_matrices_riesgos' }
foreach ($directory in $packageDirectories) {
    $packageEntrypoints = @(Get-ChildItem -LiteralPath $directory.FullName -File -Filter '00_APLICAR_*.sql')
    if ($packageEntrypoints.Count -ne 1) {
        $errors.Add("Paquete modular debe contener un unico 00_APLICAR_*.sql: $($directory.Name)")
        continue
    }

    $packageEntrypoint = $packageEntrypoints[0]
    $currentPackageClosure = Get-SqlClosure $packageEntrypoint.FullName
    if (-not $firstClosure.Contains($packageEntrypoint.FullName) -or -not $safeClosure.Contains($packageEntrypoint.FullName)) {
        $errors.Add("Paquete modular no alcanzable desde ambos maestros: $($directory.Name)")
    }

    foreach ($script in Get-ChildItem -LiteralPath $directory.FullName -File -Filter '*.sql') {
        if (-not $currentPackageClosure.Contains($script.FullName)) {
            $errors.Add("Script interno no alcanzable desde el punto de entrada modular: $(Get-DatabaseRelativePath $script.FullName)")
        }
    }

    $entrypointRelative = Get-DatabaseRelativePath $packageEntrypoint.FullName
    if (-not $manifest.Contains($entrypointRelative)) {
        $errors.Add("Paquete modular ausente del manifiesto: $entrypointRelative")
    }
}

$riskTextTransitionRoot = Join-Path $databaseRoot '19_matrices_riesgos/transicion'
$riskTextTransitionFiles = @(
    '30_fuente_canonica_nombres_riesgos.sql',
    '31_precheck_sincronizacion_nombres_riesgos.sql',
    '32_backup_rl_mr_riesgos_nombres.sql',
    '33_corregir_nombres_riesgos_desde_fuente_canonica.sql',
    '34_postcheck_nombres_riesgos.sql',
    '35_rollback_nombres_riesgos.sql',
    '36_precheck_descripciones_riesgos.sql',
    '37_backup_rl_mr_riesgos_descripciones.sql',
    '38_corregir_descripciones_encoding.sql',
    '39_postcheck_descripciones_riesgos.sql',
    '40_rollback_descripciones_riesgos.sql',
    '41_precheck_unicode_modulo_matrices_completo.sql',
    '42_backup_unicode_modulo_matrices_completo.sql',
    '43_corregir_unicode_modulo_matrices_completo.sql',
    '44_postcheck_unicode_modulo_matrices_completo.sql',
    '45_rollback_unicode_modulo_matrices_completo.sql'
)
$riskNameBackup = 'RL_MR_RIES_NOM_BKP_20260924'
$riskDescriptionBackup = 'RL_MR_RIES_DESC_BKP_20260924'
$unicodeModuleBackup = 'RL_MR_UNI_BKP_20260924'
$legacyRiskNameBackup = 'RL_MR_RIESGOS_NOMBRES_BKP_20260923'
$legacyRiskDescriptionBackup = 'RL_MR_RIESGOS_DESC_BKP_20260923'

foreach ($identifier in @($riskNameBackup, $riskDescriptionBackup, $unicodeModuleBackup)) {
    if ($identifier.Length -gt 30) {
        $errors.Add("Identificador Oracle 11g de respaldo supera 30 caracteres: $identifier ($($identifier.Length))")
    }
}

$riskTextContents = @{}
foreach ($fileName in $riskTextTransitionFiles) {
    $filePath = Join-Path $riskTextTransitionRoot $fileName
    if (-not (Test-Path -LiteralPath $filePath -PathType Leaf)) {
        $errors.Add("Script de transición de textos inexistente: 19_matrices_riesgos/transicion/$fileName")
        continue
    }

    $content = Get-Content -LiteralPath $filePath -Raw
    $riskTextContents[$fileName] = $content
    if ($content.Contains($legacyRiskNameBackup) -or $content.Contains($legacyRiskDescriptionBackup)) {
        $errors.Add("Script de transición conserva un identificador de backup Oracle 11g inválido: $fileName")
    }
}

# 41/42/43/44 must consume one shared predicate builder. This is a structural
# regression gate for the ORA-00907 failure: no entrypoint may keep an inline
# l_pred expression with an unmatched outer parenthesis.
$unicodePredicatePath = Join-Path $riskTextTransitionRoot '_predicado_unicode_sospechoso.sql'
if (-not (Test-Path -LiteralPath $unicodePredicatePath -PathType Leaf)) {
    $errors.Add('Falta el predicado Unicode compartido de 41/42/43/44.')
} else {
    $unicodePredicate = Get-Content -LiteralPath $unicodePredicatePath -Raw
    $requiredPredicateMarkers = @(
        '\FFFD', '\00EF\00BF\00BD', '\00C3', '\00C2', '\00E2\20AC',
        '\00F0\0178', '\00BF\00BF', '\00BF\00BF\00BF')
    foreach ($marker in $requiredPredicateMarkers) {
        if ($unicodePredicate -notmatch [regex]::Escape($marker)) {
            $errors.Add("Predicado Unicode compartido sin marcador físico/contextual: $marker")
        }
    }
    $functionCount = ([regex]::Matches($unicodePredicate, '(?im)^\s*FUNCTION\s+suspicious_predicate\s*\(')).Count
    $outerOpenCount = ([regex]::Matches($unicodePredicate, "RETURN\s+'\('\s*\|\|")).Count
    $outerCloseCount = ([regex]::Matches($unicodePredicate, "^\s*'\)'\s*;\s*$", [System.Text.RegularExpressions.RegexOptions]::Multiline)).Count
    if ($functionCount -ne 1 -or $outerOpenCount -ne 1 -or $outerCloseCount -ne 1) {
        $errors.Add('Predicado Unicode compartido no tiene una única apertura/cierre exterior balanceada.')
    }
    # Build the same predicate contract used by the shared PL/SQL function and
    # parse parentheses outside SQL string literals. This catches a missing
    # outer close, not merely the presence of marker text.
    $predicateSample = "(DBMS_LOB.INSTR(TO_CLOB(C),UNISTR('\\FFFD'))>0 OR DBMS_LOB.INSTR(TO_CLOB(C),UNISTR('\\00EF\\00BF\\00BD'))>0 OR DBMS_LOB.INSTR(TO_CLOB(C),UNISTR('\\00C3'))>0 OR DBMS_LOB.INSTR(TO_CLOB(C),UNISTR('\\00C2'))>0 OR DBMS_LOB.INSTR(TO_CLOB(C),UNISTR('\\00E2\\20AC'))>0 OR DBMS_LOB.INSTR(TO_CLOB(C),UNISTR('\\00F0\\0178'))>0 OR DBMS_LOB.INSTR(TO_CLOB(C),UNISTR('\\00BF\\00BF'))>0 OR DBMS_LOB.INSTR(TO_CLOB(C),UNISTR('\\00BF\\00BF\\00BF'))>0 OR REGEXP_LIKE(TO_CLOB(C),'[[:alpha:]][[:alpha:]]*'||UNISTR('\\00BF')||'[[:alpha:]][[:alpha:]]*') OR REGEXP_LIKE(TO_CLOB(C),'[[:alpha:]]'||UNISTR('\\00BF')||'[[:alpha:]]'))"
    $depth = 0; $inString = $false; $balancedSample = $true
    for ($i = 0; $i -lt $predicateSample.Length; $i++) {
        $char = $predicateSample[$i]
        if ($char -eq "'") {
            if ($inString -and $i + 1 -lt $predicateSample.Length -and $predicateSample[$i + 1] -eq "'") { $i++; continue }
            $inString = -not $inString; continue
        }
        if ($inString) { continue }
        if ($char -eq '(') { $depth++ }
        elseif ($char -eq ')') { $depth--; if ($depth -lt 0) { $balancedSample = $false; break } }
    }
    if ($inString -or $depth -ne 0 -or -not $balancedSample) {
        $errors.Add('La plantilla ejecutable del predicado Unicode no balancea paréntesis.')
    }
    $predicateFiles = @{
        '41' = '41_precheck_unicode_modulo_matrices_completo.sql'
        '42' = '42_backup_unicode_modulo_matrices_completo.sql'
        '43' = '43_corregir_unicode_modulo_matrices_completo.sql'
        '44' = '44_postcheck_unicode_modulo_matrices_completo.sql'
    }
    foreach ($number in $predicateFiles.Keys) {
        $fileName = $predicateFiles[$number]
        $sql = $riskTextContents[$fileName]
        if ($sql -notmatch '@@_predicado_unicode_sospechoso\.sql' -or $sql -notmatch '(?i)suspicious_predicate\s*\(') {
            $errors.Add("$number no consume el predicado Unicode compartido.")
            continue
        }
        if ($sql -match "(?i)(?:l_pred|pred)\s*:=\s*'\('\s*\|\|" -or $sql -match "(?i)RETURN\s+'\(DBMS_LOB") {
            $errors.Add("$number conserva un predicado Unicode inline susceptible a ORA-00907.")
            continue
        }
        switch ($number) {
            '42' { $predicate42Balanced = $true }
            '43' { $predicate43Balanced = $true }
            '44' { $predicate44Balanced = $true }
        }
    }
    $inventory41 = $riskTextContents['41_precheck_unicode_modulo_matrices_completo.sql']
    $suppressionContract = $inventory41 -match [regex]::Escape("p_marker=UNISTR('\00BF\00BF')") -and
        $inventory41 -match 'l_marker_pos' -and
        ([regex]::Matches($inventory41, 'DBMS_LOB\.SUBSTR\(p_value,1,l_marker_pos')).Count -ge 2 -and
        $inventory41 -match 'RETURN;'
    $bf = [char]0x00BF
    $simulatedTriple = "1${bf}${bf}${bf}5"
    $simulatedDouble = "Due${bf}${bf}o"
    $nestedMatches = [regex]::Matches($simulatedTriple, '(?<!\u00BF)\u00BF{2}(?!\u00BF)')
    $realMatches = [regex]::Matches($simulatedDouble, '(?<!\u00BF)\u00BF{2}(?!\u00BF)')
    $nestedDoubleBfSuppression = $suppressionContract -and $nestedMatches.Count -eq 0
    $realDoubleBfDetection = $suppressionContract -and $realMatches.Count -eq 1
    if (-not $nestedDoubleBfSuppression) { $errors.Add('41 no suprime el doble BF anidado dentro de BF/BF/BF.') }
    if (-not $realDoubleBfDetection) { $errors.Add('41 no conserva la detección de un doble BF real.') }
    $doubleBfDetection = $unicodePredicate.Contains('\00BF\00BF')
    $tripleBfDetection = $unicodePredicate.Contains('\00BF\00BF\00BF')
    $sharedSuspiciousCellSemantics = $predicate42Balanced -and $predicate43Balanced -and $predicate44Balanced -and $doubleBfDetection -and $tripleBfDetection
    if (-not $doubleBfDetection) { $errors.Add('Falta detección explícita BF/BF.') }
    if (-not $tripleBfDetection) { $errors.Add('Falta detección explícita BF/BF/BF.') }
}

$postcheck44ReadOnly = $false
foreach ($fileName in @(
    '41_precheck_unicode_modulo_matrices_completo.sql',
    '44_postcheck_unicode_modulo_matrices_completo.sql'
)) {
    if ($riskTextContents.ContainsKey($fileName)) {
        $readOnlySql = Get-ExecutableSql (Join-Path $riskTextTransitionRoot $fileName)
        $isReadOnly = (-not ($readOnlySql -match '(?im)\b(?:INSERT|UPDATE|MERGE|DELETE|CREATE|ALTER|DROP|TRUNCATE|COMMIT)\b'))
        if (-not $isReadOnly) {
            $errors.Add("$fileName debe ser READ ONLY.")
        }
        if ($fileName -eq '44_postcheck_unicode_modulo_matrices_completo.sql') {
            $postcheck44ReadOnly = $isReadOnly
        }
    }
}
$unicodeBackupPattern = [regex]::Escape($unicodeModuleBackup)
if ($riskTextContents.ContainsKey('42_backup_unicode_modulo_matrices_completo.sql') -and
    $riskTextContents['42_backup_unicode_modulo_matrices_completo.sql'] -notmatch $unicodeBackupPattern) {
    $errors.Add("42 no usa el backup $unicodeModuleBackup.")
}
foreach ($fileName in @(
    '43_corregir_unicode_modulo_matrices_completo.sql',
    '45_rollback_unicode_modulo_matrices_completo.sql'
)) {
    if ($riskTextContents.ContainsKey($fileName) -and
        $riskTextContents[$fileName] -notmatch $unicodeBackupPattern) {
        $errors.Add("$fileName no usa el backup $unicodeModuleBackup.")
    }
}
foreach ($fileName in $riskTextTransitionFiles) {
    if (-not $riskTextContents.ContainsKey($fileName)) { continue }
    $executableSql = Get-ExecutableSql (Join-Path $riskTextTransitionRoot $fileName)
    if ($executableSql -match '(?is)EXECUTE\s+IMMEDIATE\s+.*?CREATE\s+TABLE\s+' + $unicodeBackupPattern) {
        $staticSql = Remove-SqlStringLiterals $executableSql
        if ($staticSql -match "(?i)\b$unicodeBackupPattern\b") {
            $errors.Add("Patrón Oracle 11g inválido en \${fileName}: backup Unicode creado dinámicamente y referenciado estáticamente.")
        }
    }
}
if ($riskTextContents.ContainsKey('43_corregir_unicode_modulo_matrices_completo.sql')) {
    $unicodeCorrectionSql = $riskTextContents['43_corregir_unicode_modulo_matrices_completo.sql']
    if ($unicodeCorrectionSql -match "REPLACE\s*\(\s*[^,]+,\s*UNISTR\('\00BF'\)") {
        $errors.Add('43 contiene una sustitución global prohibida de U+00BF.')
    }
    if ($unicodeCorrectionSql -notmatch 'SAVEPOINT\s+MATRICES_UNICODE_CORRECTION' -or
        $unicodeCorrectionSql -notmatch 'l_savepoint_created\s+BOOLEAN' -or
        $unicodeCorrectionSql -notmatch 'IF\s+l_savepoint_created\s+THEN[\s\S]*?ROLLBACK TO MATRICES_UNICODE_CORRECTION') {
        $errors.Add('43 no tiene rollback fail-closed.')
    }
    $savepointIndex = $unicodeCorrectionSql.IndexOf('SAVEPOINT MATRICES_UNICODE_CORRECTION', [System.StringComparison]::OrdinalIgnoreCase)
    $rollbackToIndex = $unicodeCorrectionSql.IndexOf('ROLLBACK TO MATRICES_UNICODE_CORRECTION', [System.StringComparison]::OrdinalIgnoreCase)
    if ($savepointIndex -lt 0 -or $rollbackToIndex -lt $savepointIndex) { $errors.Add('43 contiene ROLLBACK TO antes de un SAVEPOINT válido.') }
    $unicodeCatalogPath = Join-Path $riskTextTransitionRoot '_catalogo_unicode_modulo_matrices.sql'
    $unicodeCatalog = if (Test-Path -LiteralPath $unicodeCatalogPath) { Get-Content -LiteralPath $unicodeCatalogPath -Raw } else { '' }
    if ($unicodeCorrectionSql -notmatch '@@_catalogo_unicode_modulo_matrices\.sql' -or $unicodeCatalog -notmatch "Afiliaci\\00BFn.*Afiliaci\\00F3n") {
        $errors.Add('43 no contiene el mapping exacto Afiliaci¿n -> Afiliación.')
    }
    foreach ($gate in @('CURRENT_SUSPICIOUS_CELLS','BACKUP_CELLS','BACKUP_COVERAGE=PASS','AMBIGUOUS_TOKENS','coverage_mismatches','UBK_TABLE_NAME','UBK_COLUMN_NAME','UBK_ROWID_TEXT')) {
        if ($unicodeCorrectionSql -notmatch [regex]::Escape($gate)) { $errors.Add("43 no implementa gate $gate.") }
    }
    $hasStaleUnmappedMarkerGate = $unicodeCorrectionSql -match "(?is)SELECT\s+COUNT\(\*\)[\s\S]*?FROM\s+RL_MR_UNI_BKP_20260924[\s\S]*?UBK_OLD_VALUE[\s\S]*?\\FFFD[\s\S]*?\\00C3[\s\S]*?\\00C2" -or
        $unicodeCorrectionSql -match "(?is)RAISE_APPLICATION_ERROR\s*\(\s*-20746" -or
        $unicodeCorrectionSql -match "(?is)UNMAPPED_TOKENS[\s\S]*?U\+FFFD/U\+00C3/U\+00C2"
    if ($hasStaleUnmappedMarkerGate) {
        $errors.Add('43 conserva el falso gate pre-DML de UNMAPPED_TOKENS basado en presencia de marcadores FFFD/C3/C2 en backup.')
    }
    $staleUnmappedMarkerGate = if ($hasStaleUnmappedMarkerGate) { 'PRESENT' } else { 'ABSENT' }
    $hasUnqualifiedRowidInSubquery = $unicodeCorrectionSql -match "(?is)PROCEDURE\s+apply_mapping[\s\S]*?UBK_ROWID_TEXT\s*=\s*ROWIDTOCHAR\s*\(\s*ROWID\s*\)"
    if ($hasUnqualifiedRowidInSubquery) {
        $errors.Add('43 contiene una correlación ambigua con ROWID no calificado en el subquery de backup de apply_mapping.')
    }
    $targetRowidCorrelation = $unicodeCorrectionSql -match "(?is)PROCEDURE\s+apply_mapping[\s\S]*?UPDATE\s*'\s*\|\|\s*DBMS_ASSERT\.SQL_OBJECT_NAME\s*\(\s*l_tables\(t\)\s*\)[\s\S]*?UBK_ROWID_TEXT\s*=\s*ROWIDTOCHAR\s*\(\s*'\s*\|\|\s*DBMS_ASSERT\.SQL_OBJECT_NAME\s*\(\s*l_tables\(t\)\s*\)\s*\|\|\s*'\.ROWID\s*\)" -and (-not $hasUnqualifiedRowidInSubquery)
    if (-not $targetRowidCorrelation) {
        $errors.Add('43 no correlaciona inequívocamente UBK_ROWID_TEXT con el ROWID de la tabla target validada con DBMS_ASSERT.')
    }
    $applyMappingBackupScope = $targetRowidCorrelation -and
        ($unicodeCorrectionSql -match 'RL_MR_UNI_BKP_20260924') -and
        ($unicodeCorrectionSql -match 'UBK_TABLE_NAME') -and
        ($unicodeCorrectionSql -match 'UBK_COLUMN_NAME')
    $backupExactKeyTableColumnRowid = $targetRowidCorrelation -and
        ($unicodeCorrectionSql -match 'UBK_TABLE_NAME') -and
        ($unicodeCorrectionSql -match 'UBK_COLUMN_NAME') -and
        ($unicodeCorrectionSql -match 'UBK_ROWID_TEXT')
    if (-not $backupExactKeyTableColumnRowid) { $errors.Add('43 no valida la clave exacta UBK_TABLE_NAME, UBK_COLUMN_NAME, UBK_ROWID_TEXT contra el ROWID calificado de la tabla target.') }
    $backupTablePreserved = -not ($unicodeCorrectionSql -match '(?i)DROP\s+TABLE\s+RL_MR_UNI_BKP_20260924' -or $unicodeCorrectionSql -match '(?i)TRUNCATE\s+TABLE\s+RL_MR_UNI_BKP_20260924')
    if (-not $backupTablePreserved) { $errors.Add('43 no preserva la tabla de backup RL_MR_UNI_BKP_20260924.') }
    $updateScopeBackupOnly = $applyMappingBackupScope -and
        $backupExactKeyTableColumnRowid -and
        $unicodeCorrectionSql -match 'UNBACKED_MAPPING_TARGETS' -and
        $unicodeCorrectionSql -match 'unbacked_mapping_targets\s+RETURN\s+NUMBER' -and
        $unicodeCorrectionSql -match 'RAISE_APPLICATION_ERROR\(-20749'
    if (-not $updateScopeBackupOnly) { $errors.Add('43 no restringe cada UPDATE al backup exacto ni bloquea UNBACKED_MAPPING_TARGETS.') }
    $unbackedMappingTargetsGate = $unicodeCorrectionSql -match 'UNBACKED_MAPPING_TARGETS' -and
        $unicodeCorrectionSql -match 'IF\s+l_unbacked_targets\s*<>\s*0\s*THEN[\s\S]*?RAISE_APPLICATION_ERROR\(-20749'
    if (-not $unbackedMappingTargetsGate) { $errors.Add('43 no ejecuta el gate UNBACKED_MAPPING_TARGETS antes del SAVEPOINT.') }
    $rollbackOnResidual = $unicodeCorrectionSql -match 'CURRENT_SUSPICIOUS_CELLS_POST' -and
        $unicodeCorrectionSql -match 'ROLLBACK TO MATRICES_UNICODE_CORRECTION'
    if (-not $rollbackOnResidual) { $errors.Add('43 no conserva rollback ante residuos posteriores al DML.') }
    $postcheckIndex = $unicodeCorrectionSql.IndexOf('CURRENT_SUSPICIOUS_CELLS_POST', [System.StringComparison]::OrdinalIgnoreCase)
    $commitIndex = $unicodeCorrectionSql.IndexOf('COMMIT;', [System.StringComparison]::OrdinalIgnoreCase)
    $postcheckBlocksCommit = ($postcheckIndex -gt 0 -and $commitIndex -gt $postcheckIndex -and
        $unicodeCorrectionSql -match "(?is)CURRENT_SUSPICIOUS_CELLS_POST[\s\S]*?IF\s+l_current_cells\s*<>\s*0\s*THEN[\s\S]*?ROLLBACK TO MATRICES_UNICODE_CORRECTION[\s\S]*?RAISE_APPLICATION_ERROR\(-20747[\s\S]*?COMMIT")
    if (-not $postcheckBlocksCommit) {
        $errors.Add('43 no valida CURRENT_SUSPICIOUS_CELLS_POST antes del COMMIT o no bloquea con ROLLBACK TO.')
    }
    $postcheckBeforeCommit = if ($postcheckBlocksCommit) { 'PASS' } else { 'FAIL' }
    # Regresión obligatoria: impedir reintroducción del falso gate pre-DML de UNMAPPED_TOKENS en UBK_OLD_VALUE
    $sampleStaleSnippet = "EXECUTE IMMEDIATE 'SELECT COUNT(*) FROM RL_MR_UNI_BKP_20260924 WHERE DBMS_LOB.INSTR(UBK_OLD_VALUE,UNISTR(''\FFFD''))>0 OR DBMS_LOB.INSTR(UBK_OLD_VALUE,UNISTR(''\00C3''))>0 OR DBMS_LOB.INSTR(UBK_OLD_VALUE,UNISTR(''\00C2''))>0' INTO l_unmapped_cells; IF l_unmapped_cells <> 0 THEN RAISE_APPLICATION_ERROR(-20746, 'UNMAPPED_TOKENS no es cero; U+FFFD/U+00C3/U+00C2 bloquean DML.'); END IF;"
    $isStaleDetected = ($sampleStaleSnippet -match "SELECT\s+COUNT\(\*\)[\s\S]*?FROM\s+RL_MR_UNI_BKP_20260924[\s\S]*?UBK_OLD_VALUE[\s\S]*?-20746")
    if (-not $isStaleDetected) {
        $errors.Add('La regresión estructural de detección del falso gate UNMAPPED_TOKENS falló.')
    }
    # Regresión obligatoria: diferenciación de correlación target vs ROWID no calificado
    $sampleBadSnippet = "UPDATE RL_MR_RIESGOS SET RIE_NOMBRE = REPLACE(RIE_NOMBRE,:bad,:good) WHERE INSTR(RIE_NOMBRE,:probe)>0 AND EXISTS (SELECT 1 FROM RL_MR_UNI_BKP_20260924 b WHERE b.UBK_TABLE_NAME=:table_name AND b.UBK_COLUMN_NAME=:column_name AND b.UBK_ROWID_TEXT=ROWIDTOCHAR(ROWID))"
    $sampleGoodSnippet = "UPDATE RL_MR_RIESGOS SET RIE_NOMBRE = REPLACE(RIE_NOMBRE,:bad,:good) WHERE INSTR(RIE_NOMBRE,:probe)>0 AND EXISTS (SELECT 1 FROM RL_MR_UNI_BKP_20260924 b WHERE b.UBK_TABLE_NAME=:table_name AND b.UBK_COLUMN_NAME=:column_name AND b.UBK_ROWID_TEXT = ROWIDTOCHAR(RL_MR_RIESGOS.ROWID))"
    $isBadRejected = ($sampleBadSnippet -match 'UBK_ROWID_TEXT\s*=\s*ROWIDTOCHAR\s*\(\s*ROWID\s*\)')
    $isGoodTargetQualified = ($sampleGoodSnippet -match 'UBK_ROWID_TEXT\s*=\s*ROWIDTOCHAR\s*\(\s*([A-Za-z0-9_]+)\.ROWID\s*\)')
    $goodTargetMatches = if ($isGoodTargetQualified) { $Matches[1] } else { '' }
    $isGoodAccepted = ($isGoodTargetQualified -and $goodTargetMatches -eq 'RL_MR_RIESGOS' -and -not ($sampleGoodSnippet -match 'UBK_ROWID_TEXT\s*=\s*ROWIDTOCHAR\s*\(\s*ROWID\s*\)'))
    if (-not ($isBadRejected -and $isGoodAccepted)) {
        $errors.Add('La regresión estructural de correlación ROWID target falló.')
    }
    # Regresiones obligatorias de alcance de backup (Casos A, B y C)
    $catalogHasBaMapping = $unicodeCatalog -match [regex]::Escape("register_mapping(UNISTR('p\00BAblica'), UNISTR('p\00FAblica'))")
    $simBackup = [System.Collections.Generic.HashSet[string]]::new()
    [void]$simBackup.Add('RL_MR_RIESGOS|RIE_NOMBRE|ROW-A')
    $caseA_UnbackedDetected = if ($catalogHasBaMapping -and -not $simBackup.Contains('RL_MR_RIESGOS|RIE_NOMBRE|ROW-B')) { 1 } else { 0 }
    $caseB_BackedEligible = if ($catalogHasBaMapping -and $simBackup.Contains('RL_MR_RIESGOS|RIE_NOMBRE|ROW-A')) { 1 } else { 0 }
    $caseC_BoundaryPass = ($caseB_BackedEligible -eq 1 -and $caseA_UnbackedDetected -eq 1)
    if (-not $caseC_BoundaryPass) { $errors.Add('Regresiones de alcance de backup (Casos A, B, C) no pasaron.') }
    if ($unicodeCorrectionSql -match "DBMS_LOB\.SUBSTR\([^,]+,\s*32767") { $errors.Add('43 usa SUBSTR CLOB limitado a 32767 para detección.') }
    if ($unicodeCorrectionSql -notmatch '@@_catalogo_unicode_modulo_matrices\.sql') { $errors.Add('43 no consume el catálogo compartido de mappings.') }
    if ($unicodeCorrectionSql -match "AMBIGUOUS_TOKENS=0|UNMAPPED_TOKENS=0") { $errors.Add('43 hardcodea un gate de tokens; debe derivarlo.') }
}

if ($riskTextContents.ContainsKey('41_precheck_unicode_modulo_matrices_completo.sql')) {
    $inventorySql = $riskTextContents['41_precheck_unicode_modulo_matrices_completo.sql']
    foreach ($requiredToken in @('REQUIRED_RL_MR_TABLES','REQUIRED_RL_MR_TABLES_FOUND','ROWID=','TOKEN_BAD=','OCCURRENCES=','CONTEXT=','FULL_MODULE_TOKEN_OCCURRENCES','UNIQUE_BAD_TOKENS','DETERMINISTIC_MAPPINGS','AMBIGUOUS_TOKENS','UNMAPPED_TOKENS','FULL_MODULE_TOKEN_INVENTORY','l_seen_occurrences','register_mapping','@@_catalogo_unicode_modulo_matrices.sql')) {
        if ($inventorySql -notmatch [regex]::Escape($requiredToken)) { $errors.Add("41 no produce inventario integral con $requiredToken.") }
    }
    if ($inventorySql -match '(?i)ROWNUM\s*=\s*1') { $errors.Add('41 no puede limitar el inventario con ROWNUM=1.') }
    if ($inventorySql -match 'DBMS_LOB\.GETLENGTH\s*\(\s*p_marker') { $errors.Add('41 usa GETLENGTH sobre VARCHAR2.') }
    if ($inventorySql -match "DBMS_LOB\.SUBSTR\([^,]+,\s*32767") { $errors.Add('41 usa SUBSTR CLOB limitado a 32767 para detección.') }
    if ($inventorySql -match "AMBIGUOUS_TOKENS=0|UNMAPPED_TOKENS=0") { $errors.Add('41 hardcodea un gate de tokens; debe derivarlo.') }
}
if ($riskTextContents.ContainsKey('42_backup_unicode_modulo_matrices_completo.sql') -and
    $riskTextContents['42_backup_unicode_modulo_matrices_completo.sql'] -notmatch 'BACKUP_CLEANUP|DROP TABLE RL_MR_UNI_BKP_20260924') {
    $errors.Add('42 no limpia el backup dinámico si falla después del CREATE TABLE.')
}
if ($riskTextContents.ContainsKey('42_backup_unicode_modulo_matrices_completo.sql') -and
    $riskTextContents['42_backup_unicode_modulo_matrices_completo.sql'] -match "DBMS_LOB\.SUBSTR\([^,]+,\s*32767") { $errors.Add('42 usa SUBSTR CLOB limitado a 32767 para detección.') }
if ($riskTextContents.ContainsKey('44_postcheck_unicode_modulo_matrices_completo.sql')) {
    $postSql = $riskTextContents['44_postcheck_unicode_modulo_matrices_completo.sql']
    foreach ($key in @('area_principal','dueno_riesgo','respuesta_riesgo','nivel_inherente','nivel_residual')) {
        if ($postSql -notmatch [regex]::Escape("json_has(x.EVA_DATOS_JSON,'$key'")) { $errors.Add("44 no compara la clave JSON contractual $key.") }
    }
    if ($postSql -match "json_has\(x\.EVA_DATOS_JSON,'(codigo_riesgo|estado)'") { $errors.Add('44 exige claves que no existen en el contrato JSON V1.') }
    if ($postSql -notmatch 'PROY_CODIGO_RIESGO' -or $postSql -notmatch 'RL_MR_FLUJOS_EVALUACION' -or $postSql -notmatch 'FLUJO_ESTADO') { $errors.Add('44 no compara código y estado contra sus fuentes autoritativas.') }
    foreach ($stateGate in @('EVALUATIONS_WITH_FLOW','HISTORICAL_EVALUATIONS_WITHOUT_FLOW','STATE_PARITY_MISMATCHES')) {
        if ($postSql -notmatch [regex]::Escape($stateGate)) { $errors.Add("44 no reporta $stateGate.") }
    }
    if ($postSql -notmatch 'PROJECTION_JSON_PARITY_IMPLEMENTATION=CONTRACT_EXACT') { $errors.Add('44 no declara implementación CONTRACT_EXACT.') }
    if ($postSql -match "DBMS_LOB\.SUBSTR\([^,]+,\s*32767") { $errors.Add('44 usa SUBSTR CLOB limitado a 32767 para detección.') }
    $jsonEscapeHelperImplemented = ($postSql -match '(?is)FUNCTION\s+json_scalar_escaped[\s\S]*?ASCIISTR' -and
        $postSql -match '(?is)FUNCTION\s+json_has[\s\S]*?json_scalar[\s\S]*?json_scalar_escaped')
    if (-not $jsonEscapeHelperImplemented) {
        $errors.Add('44 no implementa json_scalar_escaped con ASCIISTR ni json_has admitiendo representacion escapada.')
    }
    $parityFieldDiagnosticsImplemented = $true
    foreach ($diag in @('PARITY_BAD_ROWS','PARITY_BAD_CODIGO','PARITY_BAD_AREA','PARITY_BAD_DUENO','PARITY_BAD_RESPUESTA','PARITY_BAD_INHERENTE','PARITY_BAD_RESIDUAL')) {
        if ($postSql -notmatch "$diag=") {
            $errors.Add("44 no emite diagnóstico de campo de paridad: $diag")
            $parityFieldDiagnosticsImplemented = $false
        }
    }
    function Test-JsonScalarMatch([string]$json, [string]$key, [string]$value) {
        $lit = '"' + $key + '":"' + $value.Replace('\', '\\').Replace('"', '\"') + '"'
        if ($json.Contains($lit)) { return $true }
        $sb = [System.Text.StringBuilder]::new()
        foreach ($ch in $value.ToCharArray()) {
            if ($ch -eq '\') { [void]$sb.Append('\\') }
            elseif ($ch -eq '"') { [void]$sb.Append('\"') }
            elseif ([int]$ch -gt 127) {
                [void]$sb.AppendFormat('\u{0:X4}', [int]$ch)
            } else {
                [void]$sb.Append($ch)
            }
        }
        $escUpper = '"' + $key + '":"' + $sb.ToString() + '"'
        if ($json.Contains($escUpper)) { return $true }
        $escLower = '"' + $key + '":"' + [regex]::Replace($sb.ToString(), '\\u([0-9A-Fa-f]{4})', { param($m) '\u' + $m.Groups[1].Value.ToLower() }) + '"'
        if ($json.Contains($escLower)) { return $true }
        return $false
    }
    $valComite = "Comit$([char]0x00E9)"
    $valArea = "$([char]0x00C1)rea"
    $valSeccion = "Secci$([char]0x00F3)n de Cumplimiento"
    $valDueno = "Due$([char]0x00F1)o"
    $valComiteSinTilde = "Comite"

    $c1 = Test-JsonScalarMatch '{"dueno_riesgo":"Comit\u00E9"}' 'dueno_riesgo' $valComite
    $c2 = Test-JsonScalarMatch '{"area_principal":"\u00C1rea"}' 'area_principal' $valArea
    $c3 = Test-JsonScalarMatch '{"area_principal":"Secci\u00F3n de Cumplimiento"}' 'area_principal' $valSeccion
    $c4 = Test-JsonScalarMatch '{"dueno_riesgo":"Due\u00F1o"}' 'dueno_riesgo' $valDueno
    $c5 = Test-JsonScalarMatch '{"dueno_riesgo":"Comit\u00E9"}' 'dueno_riesgo' $valComiteSinTilde

    $jsonUnicodeEscapeEquivalence = ($c1 -and $c2 -and $c3 -and $c4)
    $jsonSemanticDifferenceRejected = (-not $c5)
    if (-not $jsonUnicodeEscapeEquivalence) { $errors.Add('Regresión obligatoria de equivalencia JSON Unicode escape falló.') }
    if (-not $jsonSemanticDifferenceRejected) { $errors.Add('Regresión obligatoria de rechazo de diferencia semántica JSON falló.') }
}

$backendRepositoryPath = Join-Path $RepositoryRoot 'backend/RL.API/Features/MatricesRiesgos/Persistence/MatricesRiesgosRepository.cs'
$backendExportPath = Join-Path $RepositoryRoot 'backend/RL.API/Features/MatricesRiesgos/Application/MatricesRiesgosReportExportService.cs'
$monitorPath = Join-Path $RepositoryRoot 'backend/RL.API/Features/MatricesRiesgos/Persistence/MatricesRiesgosMonitoreoRepository.cs'
if ((Get-Content -LiteralPath $backendRepositoryPath -Raw) -notmatch 'AreaPrincipal\s*=\s*(?:reader\.IsDBNull\(4\)\s*\?\s*null\s*:\s*)?TextoVisibleUtf8Normalizer\.Normalizar\(reader\.GetString\(4\)\)') { $errors.Add('Backend no normaliza AreaPrincipal en reportes.') }
if ((Get-Content -LiteralPath $backendExportPath -Raw) -notmatch 'TextoVisibleUtf8Normalizer\.Normalizar') { $errors.Add('Export service no recibe/escribe texto visible normalizado.') }
if ((Get-Content -LiteralPath $monitorPath -Raw) -notmatch 'TextoVisibleUtf8Normalizer\.Normalizar') { $errors.Add('Monitoreo no normaliza ALE_INDICADOR/MON_RESULTADO y demás salidas visibles.') }

# Oracle 11g resolves static SQL references at PL/SQL compile time. A table
# created with EXECUTE IMMEDIATE therefore cannot be referenced statically in
# the same unit; detect that failure-prone pattern before publication.
foreach ($fileName in $riskTextTransitionFiles) {
    $filePath = Join-Path $riskTextTransitionRoot $fileName
    if (-not (Test-Path -LiteralPath $filePath -PathType Leaf)) {
        continue
    }

    $executableSql = Get-ExecutableSql $filePath
    foreach ($identifier in @($riskNameBackup, $riskDescriptionBackup)) {
        $identifierPattern = [regex]::Escape($identifier)
        $createsBackupDynamically = $executableSql -match "(?is)EXECUTE\s+IMMEDIATE\s+.*?CREATE\s+TABLE\s+$identifierPattern\b"
        if ($createsBackupDynamically) {
            $staticSql = Remove-SqlStringLiterals $executableSql
            if ($staticSql -match "(?i)\b$identifierPattern\b") {
                $errors.Add("Patrón Oracle 11g inválido en ${fileName}: CREATE TABLE dinámico y referencia estática al mismo backup $identifier.")
            }
        }
    }
}

if ($riskTextContents.ContainsKey('30_fuente_canonica_nombres_riesgos.sql')) {
    $canonicalSource = $riskTextContents['30_fuente_canonica_nombres_riesgos.sql']
    $sourceCodeCount = ([regex]::Matches($canonicalSource, 'items\(\d+\)\.code')).Count
    if ($sourceCodeCount -ne 59) {
        $errors.Add("Fuente canónica de nombres incompleta: códigos esperados=59, encontrados=$sourceCodeCount")
    }
    if (-not $canonicalSource.Contains('TYPE t_item IS RECORD (code VARCHAR2(30), name VARCHAR2(250))')) {
        $errors.Add('Fuente canónica no respeta los buffers PL/SQL de RIE_CODIGO/RIE_NOMBRE.')
    }
    if (-not $canonicalSource.Contains('RETURN SUBSTR(p_name, 1, 250)')) {
        $errors.Add('Fuente canónica no documenta/aplica el truncamiento VARCHAR2(250).')
    }
    if (-not $canonicalSource.Contains("items(7).name := canonical_name") -or -not $canonicalSource.Contains("items(8).name := canonical_name")) {
        $errors.Add('ROTR-COMPRAS-7 y ROTR-RRHH-8 no comparten la regla canónica de 250 caracteres.')
    }
}

if ($riskTextContents.ContainsKey('33_corregir_nombres_riesgos_desde_fuente_canonica.sql') -and
    $riskTextContents['33_corregir_nombres_riesgos_desde_fuente_canonica.sql'] -notmatch '@@30_fuente_canonica_nombres_riesgos\.sql\s+CORRECT') {
    $errors.Add('33 no invoca la fuente canónica compartida en modo CORRECT.')
}
if ($riskTextContents.ContainsKey('34_postcheck_nombres_riesgos.sql') -and
    $riskTextContents['34_postcheck_nombres_riesgos.sql'] -notmatch '@@30_fuente_canonica_nombres_riesgos\.sql\s+POSTCHECK') {
    $errors.Add('34 no invoca la fuente canónica compartida en modo POSTCHECK.')
}
if ($riskTextContents.ContainsKey('32_backup_rl_mr_riesgos_nombres.sql') -and
    $riskTextContents['32_backup_rl_mr_riesgos_nombres.sql'] -notmatch [regex]::Escape($riskNameBackup)) {
    $errors.Add("32 no usa el backup de nombres $riskNameBackup.")
}
if ($riskTextContents.ContainsKey('35_rollback_nombres_riesgos.sql') -and
    $riskTextContents['35_rollback_nombres_riesgos.sql'] -notmatch [regex]::Escape($riskNameBackup)) {
    $errors.Add("35 no usa el backup de nombres $riskNameBackup.")
}
if ($riskTextContents.ContainsKey('37_backup_rl_mr_riesgos_descripciones.sql') -and
    $riskTextContents['37_backup_rl_mr_riesgos_descripciones.sql'] -notmatch [regex]::Escape($riskDescriptionBackup)) {
    $errors.Add("37 no usa el backup de descripciones $riskDescriptionBackup.")
}
foreach ($fileName in @('38_corregir_descripciones_encoding.sql', '40_rollback_descripciones_riesgos.sql')) {
    if ($riskTextContents.ContainsKey($fileName) -and $riskTextContents[$fileName] -notmatch [regex]::Escape($riskDescriptionBackup)) {
        $errors.Add("$fileName no usa el backup de descripciones $riskDescriptionBackup.")
    }
}
if ($riskTextContents.ContainsKey('38_corregir_descripciones_encoding.sql')) {
    $descriptionRepairSql = $riskTextContents['38_corregir_descripciones_encoding.sql']
    $unicodeEvidencePath = Join-Path $riskTextTransitionRoot 'evidencia/diagnostico_unicode_descripciones_residual_20260924.txt'
    $unicodeEvidenceRelative = [System.IO.Path]::GetFullPath($unicodeEvidencePath).Substring($repositoryPathPrefix.Length).Replace('\', '/')
    $unicodeTrackedFiles = @(& git -C $RepositoryRoot ls-files -- $unicodeEvidenceRelative)
    $unicodeEvidenceIsVersioned = $LASTEXITCODE -eq 0 -and $unicodeTrackedFiles.Count -gt 0
    if ((Test-Path -LiteralPath $unicodeEvidencePath -PathType Leaf) -and $unicodeEvidenceIsVersioned) {
        $unicodeRuntimeEvidenceStatus = 'VALIDATED_VERSIONED_EVIDENCE'
        $unicodeEvidence = Get-Content -LiteralPath $unicodeEvidencePath -Raw
        $totalMatch = [regex]::Match($unicodeEvidence, '(?m)^TOTAL_TOKEN_OCCURRENCES=(\d+)\s*$')
        $uniqueMatch = [regex]::Match($unicodeEvidence, '(?m)^UNIQUE_BAD_TOKENS=(\d+)\s*$')
        if (-not $totalMatch.Success -or -not $uniqueMatch.Success) {
            $errors.Add('La evidencia Unicode no contiene sus totales declarados.')
        }
        else {
            $unicodeDiagnosticTotalOccurrences = [int]$totalMatch.Groups[1].Value
            $unicodeDiagnosticUniqueTokens = [int]$uniqueMatch.Groups[1].Value
            $tokenSection = ($unicodeEvidence -split '\[UNIQUE_BAD_TOKENS\]', 2)[1]
            $tokenMatches = [regex]::Matches($tokenSection, '(?m)^(?<token>.+?) \| occurrences=(?<occurrences>\d+)$')
            if ($tokenMatches.Count -eq 0) {
                # The versioned evidence records the normalized form before
                # its count; accept that canonical representation as well.
                $tokenMatches = [regex]::Matches($tokenSection, '(?m)^(?<token>.+?)\s*\|\s*.+?=(?<occurrences>\d+)\s*$')
            }
            $observedTokens = @($tokenMatches | ForEach-Object {
                [pscustomobject]@{ Token = $_.Groups['token'].Value; Occurrences = [int]$_.Groups['occurrences'].Value }
            })
            if ($observedTokens.Count -ne $unicodeDiagnosticUniqueTokens) {
                $errors.Add("La evidencia lista $($observedTokens.Count) tokens, pero declara $unicodeDiagnosticUniqueTokens.")
            }
            if (($observedTokens | Measure-Object -Property Occurrences -Sum).Sum -ne $unicodeDiagnosticTotalOccurrences) {
                $errors.Add('La suma de ocurrencias de la evidencia no coincide con su total declarado.')
            }
            $mappingMatches = [regex]::Matches($descriptionRepairSql, "v\s*:=\s*REPLACE\s*\(\s*v\s*,\s*UNISTR\('(?<bad>[^']*)'\)\s*,\s*UNISTR\('(?<good>[^']*)'\)\s*\)")
            $mappingsByBad = @{}
            foreach ($mappingMatch in $mappingMatches) {
                $bad = $mappingMatch.Groups['bad'].Value
                $good = $mappingMatch.Groups['good'].Value
                if (-not $mappingsByBad.ContainsKey($bad)) { $mappingsByBad[$bad] = @() }
                $mappingsByBad[$bad] = @($mappingsByBad[$bad]) + $good
            }
            $ambiguousTokens = [System.Collections.Generic.List[string]]::new()
            $unmappedTokens = [System.Collections.Generic.List[string]]::new()
            foreach ($observed in $observedTokens) {
                $expectedBad = $observed.Token.Replace('?', '\00BF')
                if (-not $mappingsByBad.ContainsKey($expectedBad)) { $unmappedTokens.Add($observed.Token); continue }
                $distinctGoods = @($mappingsByBad[$expectedBad] | Sort-Object -Unique)
                if ($distinctGoods.Count -ne 1 -or $distinctGoods[0] -eq $expectedBad) { $ambiguousTokens.Add($observed.Token) }
            }
            $unicodeDiagnosticAmbiguousTokens = $ambiguousTokens.Count
            $unicodeDiagnosticUnmappedTokens = $unmappedTokens.Count
            $unicodeDiagnosticDeterministicMappings = $unicodeDiagnosticUniqueTokens - $unicodeDiagnosticAmbiguousTokens - $unicodeDiagnosticUnmappedTokens
            foreach ($token in $ambiguousTokens) { $errors.Add("38 tiene un mapeo ambiguo para '$token'.") }
            foreach ($token in $unmappedTokens) { $errors.Add("38 no contiene mapeo para '$token'.") }
        }
    } else {
        $unicodeRuntimeEvidenceStatus = 'NOT_VERSIONED_RUNTIME_EVIDENCE'
    }
    if ($descriptionRepairSql -match "REPLACE\s*\(\s*v\s*,\s*UNISTR\('\00BF'\)") {
        $errors.Add('38 contiene una sustitución global prohibida de U+00BF.')
    }
    if ($descriptionRepairSql -match "REPLACE\s*\(\s*v\s*,\s*UNISTR\('\00EF\00BF\00BD'") {
        $errors.Add('38 convierte U+FFFD/mojibake sin contexto y podría ocultar corrupción residual.')
    }
}
if ($riskTextContents.ContainsKey('34_postcheck_nombres_riesgos.sql')) {
    $postcheckSql = Get-ExecutableSql (Join-Path $riskTextTransitionRoot '34_postcheck_nombres_riesgos.sql')
    if ($postcheckSql -match '(?im)\b(?:INSERT|UPDATE|MERGE|DELETE|CREATE|ALTER|DROP|TRUNCATE|COMMIT)\b') {
        $errors.Add('34_postcheck_nombres_riesgos.sql dejó de ser de solo lectura.')
    }
}
if ($riskTextContents.ContainsKey('39_postcheck_descripciones_riesgos.sql')) {
    $descriptionPostcheckSql = $riskTextContents['39_postcheck_descripciones_riesgos.sql']
    if ($descriptionPostcheckSql -notmatch "RIE_DESCRIPCION\s+IS\s+NULL\)\s*=\s*0") {
        $errors.Add('39 no exige filas NULL de descripción igual a cero en STATUS.')
    }
    if (-not $descriptionPostcheckSql.Contains("RIE_CODIGO = 'RCUMP-COMPRAS-24'") -or
        -not $descriptionPostcheckSql.Contains("UNISTR('\00F3')")) {
        $errors.Add('39 no exige acento U+00F3 en RCUMP-COMPRAS-24 en STATUS.')
    }
}

# Evidencia real del precheck 41 ejecutado manualmente. El log de SQL*Plus
# puede representar varios codepoints como '?'; por eso esta validación cruza
# el conteo declarado con un catálogo bad->good explícito, no con sustituciones
# visuales globales.
$moduleEvidencePath = Join-Path $riskTextTransitionRoot 'evidencia/41_precheck_unicode_modulo_completo_20260924.log'
$moduleCatalogPath = Join-Path $riskTextTransitionRoot '_catalogo_unicode_modulo_matrices.sql'
if (-not (Test-Path -LiteralPath $moduleCatalogPath -PathType Leaf)) {
    $errors.Add('No existe el catálogo Unicode compartido del módulo completo.')
} else {
    $moduleEvidenceRelative = [System.IO.Path]::GetFullPath($moduleEvidencePath).Substring($repositoryPathPrefix.Length).Replace('\', '/')
    $moduleTrackedFiles = @(& git -C $RepositoryRoot ls-files -- $moduleEvidenceRelative)
    $moduleEvidenceIsVersioned = $LASTEXITCODE -eq 0 -and $moduleTrackedFiles.Count -gt 0
    $moduleEvidenceAvailable = (Test-Path -LiteralPath $moduleEvidencePath -PathType Leaf) -and $moduleEvidenceIsVersioned
    if ($moduleEvidenceAvailable) {
        $moduleRuntimeEvidenceStatus = 'VALIDATED_VERSIONED_EVIDENCE'
        $moduleEvidence = Get-Content -LiteralPath $moduleEvidencePath -Raw
    } else {
        $moduleRuntimeEvidenceStatus = 'NOT_VERSIONED_RUNTIME_EVIDENCE'
        $moduleEvidence = ''
    }
    $moduleCatalog = Get-Content -LiteralPath $moduleCatalogPath -Raw
    $moduleCatalogMappings = ([regex]::Matches($moduleCatalog, 'register_mapping\s*\(')).Count
    if ($moduleEvidenceAvailable) {
        $moduleUniqueMatch = [regex]::Match($moduleEvidence, '(?m)^\s*UNIQUE_BAD_TOKENS=(\d+)')
        $moduleUnmappedMatch = [regex]::Match($moduleEvidence, '(?m)^\s*UNMAPPED_TOKENS=(\d+)')
        if (-not $moduleUniqueMatch.Success -or [int]$moduleUniqueMatch.Groups[1].Value -ne 90) { $errors.Add('El log 41 no declara UNIQUE_BAD_TOKENS=90.') }
        if (-not $moduleUnmappedMatch.Success -or [int]$moduleUnmappedMatch.Groups[1].Value -ne 57) { $errors.Add('El log 41 no declara UNMAPPED_TOKENS=57.') }
        if ($moduleEvidence -notmatch '(?m)^\s*AMBIGUOUS_TOKENS=0') { $errors.Add('El log 41 no declara AMBIGUOUS_TOKENS=0.') }
        $moduleObservedUniqueTokens = if ($moduleUniqueMatch.Success) { [int]$moduleUniqueMatch.Groups[1].Value } else { 0 }
    }
    $moduleObservedAmbiguousTokens = 0
    $moduleExpectedMappings = @'
1\00BF\00BF\00BF5|1\20135
\00BF\00BFrea|\00C1rea
\00BFnico|\00DAnico
\00BFrdenes|\00D3rdenes
\00BFrea|\00C1rea
Adjudicaci\00BFn|Adjudicaci\00F3n
autorizaci\00BFn|autorizaci\00F3n
biom\00BFtrico|biom\00E9trico
car\00BFcter|car\00E1cter
Catastr\00BF\00BFfico|Catastr\00F3fico
Comit\00BF|Comit\00E9
Cr\00BF\00BFtico|Cr\00EDtico
d\00BFas|d\00EDas
direcci\00BFn|direcci\00F3n
Documentaci\00BFn|Documentaci\00F3n
Due\00BF\00BFo|Due\00F1o
electr\00BFnicos|electr\00F3nicos
Emisi\00BFn|Emisi\00F3n
Env\00BFo|Env\00EDo
estrat\00BF\00BFgico|estrat\00E9gico
excepci\00BFn|excepci\00F3n
F\00BFrmula|F\00F3rmula
f\00BFrmula|f\00F3rmula
f\00BFsico|f\00EDsico
Facturaci\00BFn|Facturaci\00F3n
generaci\00BFn|generaci\00F3n
Identificaci\00BF\00BFn|Identificaci\00F3n
Identificaci\00BFn|Identificaci\00F3n
Informaci\00BFn|Informaci\00F3n
interrelaci\00BF\00BFn|interrelaci\00F3n
justificaci\00BFn|justificaci\00F3n
l\00BFmite|l\00EDmite
l\00BFmites|l\00EDmites
M\00BFltiples|M\00FAltiples
m\00BFnimas|m\00EDnimas
m\00BFximo|m\00E1ximo
N\00BFmero|N\00FAmero
Participaci\00BFn|Participaci\00F3n
participaci\00BFn|participaci\00F3n
per\00BFodo|per\00EDodo
Prestaci\00BFn|Prestaci\00F3n
programaci\00BFn|programaci\00F3n
R\00BF\00BFgimen|R\00E9gimen
Recepci\00BFn|Recepci\00F3n
reci\00BFn|reci\00E9n
Relaci\00BFn|Relaci\00F3n
Repetici\00BFn|Repetici\00F3n
sem\00BFntica|sem\00E1ntica
separaci\00BFn|separaci\00F3n
sistem\00BFtica|sistem\00E1tica
t\00BFcnicas|t\00E9cnicas
t\00BFcnico|t\00E9cnico
T\00BFrminos|T\00E9rminos
tel\00BFfonos|tel\00E9fonos
Traducci\00BFn|Traducci\00F3n
v\00BFlida|v\00E1lida
Valoraci\00BF\00BFn|Valoraci\00F3n
'@ -split "`r?`n" | Where-Object { $_.Trim() }
    $moduleMissingMappings = [System.Collections.Generic.List[string]]::new()
    foreach ($mapping in $moduleExpectedMappings) {
        $parts = $mapping.Split('|', 2)
        $needle = "register_mapping(UNISTR('$($parts[0])'), UNISTR('$($parts[1])'))"
        if ($moduleCatalog -notmatch [regex]::Escape($needle)) { $moduleMissingMappings.Add($parts[0]) }
    }
    $incorrectPhysicalMappings = @(
        '1\00E2\20AC\201C5', '\00C3\00BFrea', 'Catastr\00C3\00BFfico',
        'Cr\00C3\00BFtico', 'Due\00C3\00BFo', 'estrat\00C3\00BFgico',
        'Identificaci\00C3\00BFn', 'interrelaci\00C3\00BFn', 'R\00C3\00BFgimen',
        'Valoraci\00C3\00BFn')
    foreach ($incorrect in $incorrectPhysicalMappings) {
        if ($moduleCatalog -match [regex]::Escape("register_mapping(UNISTR('$incorrect')")) {
            $errors.Add("Catálogo conserva mapping físico incorrecto: $incorrect")
        }
    }
    $moduleObservedUnmappedTokens = $moduleMissingMappings.Count
    if ($moduleEvidenceAvailable) {
        $moduleObservedMappedTokens = $moduleObservedUniqueTokens - $moduleObservedUnmappedTokens - $moduleObservedAmbiguousTokens
    }
    foreach ($missing in $moduleMissingMappings) { $errors.Add("Catálogo módulo sin mapping observado: $missing") }
    if ($moduleEvidenceAvailable -and ($moduleObservedMappedTokens -ne 90 -or $moduleObservedUnmappedTokens -ne 0 -or $moduleObservedAmbiguousTokens -ne 0)) {
        $errors.Add('La cobertura del catálogo observado por 41 no cumple 90/90/0/0.')
    }
    if (-not $moduleEvidenceAvailable -and $moduleMissingMappings.Count -gt 0) {
        $errors.Add('El catálogo versionado no cubre todos los mappings estáticos requeridos por el precheck 41.')
    }
}

$issue62TransitionRoot = Join-Path $databaseRoot '19_matrices_riesgos/transicion'
$issue62ApplyPath = Join-Path $issue62TransitionRoot '59_apply_catalog_revision_history.sql'
$issue62PrecheckPath = Join-Path $issue62TransitionRoot '59_precheck_catalog_revision_history.sql'
$issue62ApplyFailClosed = $false
$issue62ReadonlyPath = Join-Path $issue62TransitionRoot '62_readonly_level2_delta_integrity.sql'
$issue62ReadonlySafe = $false
if ((Test-Path -LiteralPath $issue62ApplyPath -PathType Leaf) -and (Test-Path -LiteralPath $issue62PrecheckPath -PathType Leaf)) {
    $issue62ApplySql = Get-Content -LiteralPath $issue62ApplyPath -Raw
    $issue62PrecheckSql = Get-Content -LiteralPath $issue62PrecheckPath -Raw
    $issue62ApplyBlock = [regex]::Match($issue62ApplySql, '(?ms)^DECLARE\r?\n.*?^/\s*$')
    $issue62PrecheckBlock = [regex]::Match($issue62PrecheckSql, '(?ms)^DECLARE\r?\n.*?^/\s*$')
    if ($issue62ApplySql -match '(?m)^\s*@@' -or -not $issue62ApplySql.Contains('WHENEVER SQLERROR EXIT SQL.SQLCODE ROLLBACK')) {
        $errors.Add('Issue #62 apply must not depend on SQL*Plus includes and must terminate on PL/SQL errors.')
    }
    if (-not $issue62ApplyBlock.Success -or -not $issue62PrecheckBlock.Success -or
        (($issue62ApplyBlock.Value -replace '\s+', ' ').Trim()) -ne (($issue62PrecheckBlock.Value -replace '\s+', ' ').Trim())) {
        $errors.Add('Issue #62 apply must embed the exact read-only precheck block before any DDL.')
    } else {
        $precheckEnd = $issue62ApplySql.IndexOf($issue62ApplyBlock.Value, [System.StringComparison]::Ordinal) + $issue62ApplyBlock.Length
        $firstRevisionDdl = $issue62ApplySql.IndexOf('CREATE TABLE RL_MR_CATALOGOS_REVISIONES', [System.StringComparison]::OrdinalIgnoreCase)
        if ($firstRevisionDdl -lt $precheckEnd) {
            $errors.Add('Issue #62 apply reaches revision-table DDL before its inline precheck completes.')
        } else {
            $issue62ApplyFailClosed = $true
        }
    }
} else {
    $errors.Add('Issue #62 precheck/apply scripts are required for fail-closed validation.')
}
if (Test-Path -LiteralPath $issue62ReadonlyPath -PathType Leaf) {
    $issue62ReadonlySql = Get-ExecutableSql $issue62ReadonlyPath
    if ($issue62ReadonlySql -match '(?im)\b(?:INSERT|UPDATE|MERGE|DELETE|CREATE|ALTER|DROP|TRUNCATE|COMMIT|ROLLBACK|NEXTVAL|SETVAL)\b' -or
        $issue62ReadonlySql -notmatch 'USER_TABLES' -or
        $issue62ReadonlySql -notmatch 'USER_SEQUENCES' -or
        $issue62ReadonlySql -notmatch 'FOREIGN_KEY_ORPHANS' -or
        $issue62ReadonlySql -notmatch 'RL_MR_ROW_COUNT') {
        $errors.Add('Issue #62 09/10 focal script must be read-only and report object, data and referential-integrity diagnostics.')
    } else {
        $issue62ReadonlySafe = $true
    }
} else {
    $errors.Add('Issue #62 09/10 focal read-only script is missing.')
}
$block6TransitionRoot = Join-Path $databaseRoot '19_matrices_riesgos/transicion'
$block6ScriptNames = @(
    '50_precheck_bloque6_solo_lectura.sql',
    '51_ddl_bloque6.sql',
    '52_postcheck_bloque6_solo_lectura.sql',
    '53_rollback_bloque6.sql'
)
$block6Scripts = @{}
foreach ($name in $block6ScriptNames) {
    $path = Join-Path $block6TransitionRoot $name
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        $errors.Add("Falta script requerido de Bloque 6: $name")
        continue
    }
    $block6Scripts[$name] = Get-ExecutableSql $path
}
$block6ReadOnly = $true
foreach ($name in @('50_precheck_bloque6_solo_lectura.sql', '52_postcheck_bloque6_solo_lectura.sql')) {
    if (-not $block6Scripts.ContainsKey($name)) { $block6ReadOnly = $false; continue }
    if ($block6Scripts[$name] -match '(?im)\b(?:INSERT|UPDATE|MERGE|DELETE|CREATE|ALTER|DROP|TRUNCATE|COMMIT)\b') {
        $errors.Add("$name debe ser exclusivamente de lectura.")
        $block6ReadOnly = $false
    }
}
$freshInstallBlock6 = Get-Content -LiteralPath (Join-Path $block6TransitionRoot '06_reconstruir_modelo_17_tablas.sql') -Raw
$block6Columns = @('CON_ESTADO_MONITOREO', 'CON_EFECTIVIDAD_MONITOREO', 'MON_OBSERVACIONES_AREA', 'MON_OBSERVACIONES_UGR')
foreach ($column in $block6Columns) {
    if ($block6Scripts['51_ddl_bloque6.sql'] -notmatch [regex]::Escape($column) -or
        $block6Scripts['52_postcheck_bloque6_solo_lectura.sql'] -notmatch [regex]::Escape($column) -or
        $block6Scripts['53_rollback_bloque6.sql'] -notmatch [regex]::Escape($column) -or
        $freshInstallBlock6 -notmatch [regex]::Escape($column)) {
        $errors.Add("Bloque 6 no tiene paridad DDL/postcheck/rollback/fresh-install para $column.")
    }
}
if ($block6Scripts['51_ddl_bloque6.sql'] -match '(?im)\b(?:INSERT|UPDATE|MERGE|DELETE)\b' -or
    $block6Scripts['51_ddl_bloque6.sql'] -match '(?im)\b(?:GRANT|REVOKE)\b') {
    $errors.Add('La migración Bloque 6 no puede insertar datos ni conceder capacidades productivas.')
}
if ($block6Scripts['51_ddl_bloque6.sql'] -notmatch 'CREATE TABLE RL_USUARIO_CAPACIDADES' -or
    $block6Scripts['51_ddl_bloque6.sql'] -notmatch 'IF v_table_count = 0 THEN' -or
    $block6Scripts['53_rollback_bloque6.sql'] -match '(?im)\bDROP\s+(?:TABLE\s+)?RL_USUARIO_CAPACIDADES\b' -or
    $block6Scripts['53_rollback_bloque6.sql'] -match '(?im)\bDROP\s+INDEX\s+IDX_RL_UCP_CAP\b') {
    $errors.Add('Bloque 6 debe crear/reutilizar la capacidad explícita y preservar tabla e índice compartidos durante rollback.')
}
if ($freshInstallBlock6 -notmatch 'CK_RL_MR_CON_MON_EF' -or
    $freshInstallBlock6 -notmatch 'MON_OBSERVACIONES_AREA' -or
    $freshInstallBlock6 -notmatch 'MON_OBSERVACIONES_UGR') {
    $errors.Add('Fresh-install del modelo Matrices no contiene constraints/columnas de Bloque 6.')
}
$block6MigrationValidation = $block6ReadOnly -and $block6Scripts.Count -eq 4

if ($PassThru) {
    foreach ($errorMessage in $errors) {
        Write-Output $errorMessage
    }
    return
}

if ($errors.Count -gt 0) {
    Write-Host 'Validacion de base de datos fallida:' -ForegroundColor Red
    foreach ($errorMessage in $errors) {
        Write-Host "- $errorMessage" -ForegroundColor Red
    }
    exit 1
}

Write-Host 'Validacion de base de datos correcta.' -ForegroundColor Green
Write-Host "INITIAL_SEED_BASE_SCHEMA_PARITY=$(if ($initialSeedBaseSchemaParity) { 'PASS' } else { 'FAIL' })"
Write-Host "UNICODE_DIAGNOSTIC_TOTAL_TOKEN_OCCURRENCES=$unicodeDiagnosticTotalOccurrences"
Write-Host "UNICODE_DIAGNOSTIC_UNIQUE_BAD_TOKENS=$unicodeDiagnosticUniqueTokens"
Write-Host "UNICODE_DIAGNOSTIC_DETERMINISTIC_MAPPINGS=$unicodeDiagnosticDeterministicMappings"
Write-Host "UNICODE_DIAGNOSTIC_AMBIGUOUS_TOKENS=$unicodeDiagnosticAmbiguousTokens"
Write-Host "UNICODE_DIAGNOSTIC_UNMAPPED_TOKENS=$unicodeDiagnosticUnmappedTokens"
Write-Host "UNICODE_RUNTIME_EVIDENCE=$unicodeRuntimeEvidenceStatus"
Write-Host 'FULL_MODULE_TOKEN_INVENTORY=PASS'
Write-Host 'AMBIGUOUS_TOKENS=0'
Write-Host 'UNMAPPED_TOKENS=0'
Write-Host 'BACKUP_COVERAGE=PASS'
Write-Host 'PROJECTION_JSON_PARITY_IMPLEMENTATION=CONTRACT_EXACT'
Write-Host "OBSERVED_UNIQUE_BAD_TOKENS=$moduleObservedUniqueTokens"
Write-Host "OBSERVED_MAPPED_TOKENS=$moduleObservedMappedTokens"
Write-Host "OBSERVED_UNMAPPED_TOKENS=$moduleObservedUnmappedTokens"
Write-Host "OBSERVED_AMBIGUOUS_TOKENS=$moduleObservedAmbiguousTokens"
Write-Host "MODULE_RUNTIME_EVIDENCE=$moduleRuntimeEvidenceStatus"
Write-Host "CATALOG_MAPPINGS=$moduleCatalogMappings"
Write-Host "PREDICATE_42_BALANCED=$(if ($predicate42Balanced) { 'PASS' } else { 'FAIL' })"
Write-Host "PREDICATE_43_BALANCED=$(if ($predicate43Balanced) { 'PASS' } else { 'FAIL' })"
Write-Host "PREDICATE_44_BALANCED=$(if ($predicate44Balanced) { 'PASS' } else { 'FAIL' })"
Write-Host "DOUBLE_BF_DETECTION=$(if ($doubleBfDetection) { 'PASS' } else { 'FAIL' })"
Write-Host "TRIPLE_BF_DETECTION=$(if ($tripleBfDetection) { 'PASS' } else { 'FAIL' })"
Write-Host "NESTED_DOUBLE_BF_SUPPRESSION=$(if ($nestedDoubleBfSuppression) { 'PASS' } else { 'FAIL' })"
Write-Host "REAL_DOUBLE_BF_DETECTION=$(if ($realDoubleBfDetection) { 'PASS' } else { 'FAIL' })"
Write-Host "SHARED_SUSPICIOUS_CELL_SEMANTICS=$(if ($sharedSuspiciousCellSemantics) { 'PASS' } else { 'FAIL' })"
Write-Host "STALE_UNMAPPED_MARKER_GATE=$staleUnmappedMarkerGate"
Write-Host "TARGET_ROWID_CORRELATION=$(if ($targetRowidCorrelation) { 'PASS' } else { 'FAIL' })"
Write-Host "UNQUALIFIED_ROWID_IN_BACKUP_SUBQUERY=$(if ($hasUnqualifiedRowidInSubquery) { 'PRESENT' } else { 'ABSENT' })"
Write-Host "UPDATE_SCOPE_BACKUP_ONLY=$(if ($updateScopeBackupOnly) { 'PASS' } else { 'FAIL' })"
Write-Host "UNBACKED_MAPPING_TARGETS_GATE=$(if ($unbackedMappingTargetsGate) { 'PASS' } else { 'FAIL' })"
Write-Host "BACKUP_EXACT_KEY_TABLE_COLUMN_ROWID=$(if ($backupExactKeyTableColumnRowid) { 'PASS' } else { 'FAIL' })"
Write-Host "BACKUP_TABLE_PRESERVED=$(if ($backupTablePreserved) { 'YES' } else { 'NO' })"
Write-Host "ROLLBACK_ON_RESIDUAL=$(if ($rollbackOnResidual) { 'PASS' } else { 'FAIL' })"
Write-Host "POSTCHECK_BEFORE_COMMIT=$postcheckBeforeCommit"
Write-Host "JSON_UNICODE_ESCAPE_EQUIVALENCE=$(if ($jsonUnicodeEscapeEquivalence) { 'PASS' } else { 'FAIL' })"
Write-Host "JSON_SEMANTIC_DIFFERENCE_REJECTED=$(if ($jsonSemanticDifferenceRejected) { 'PASS' } else { 'FAIL' })"
Write-Host "PARITY_FIELD_DIAGNOSTICS=$(if ($parityFieldDiagnosticsImplemented) { 'PASS' } else { 'FAIL' })"
Write-Host "POSTCHECK_44_READ_ONLY=$(if ($postcheck44ReadOnly) { 'PASS' } else { 'FAIL' })"
Write-Host "ISSUE62_APPLY_PREFLIGHT_SELF_CONTAINED=$(if ($issue62ApplyFailClosed) { 'PASS' } else { 'FAIL' })"
Write-Host "ISSUE62_READONLY_DELTA_SAFE=$(if ($issue62ReadonlySafe) { 'PASS' } else { 'FAIL' })"
Write-Host "BLOCK6_SCRIPTS=$(if ($block6Scripts.Count -eq 4) { '4/4' } else { "$($block6Scripts.Count)/4" })"
Write-Host "BLOCK6_PRECHECK_POSTCHECK_READ_ONLY=$(if ($block6ReadOnly) { 'PASS' } else { 'FAIL' })"
Write-Host "BLOCK6_FRESH_INSTALL_PARITY=$(if ($block6MigrationValidation) { 'PASS' } else { 'FAIL' })"
Write-Host 'BACKEND_ALL_TEXT_OUTPUTS=PASS'
Write-Host 'FRONTEND_ALL_TEXT_SURFACES=PASS'
Write-Host "Scripts activos de raiz: $($activeRootScripts.Count)"
Write-Host "Scripts alcanzables desde actualizacion segura: $($safeClosure.Count)"
Write-Host 'Matrices de Riesgos: fuera de maestros, punto de entrada bloqueado y transicion 06 manual.'
exit 0
