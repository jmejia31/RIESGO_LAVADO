$ErrorActionPreference = 'Stop'
$auditorPath = Join-Path $PSScriptRoot 'audit_issue63_mp01_source_readonly.ps1'
$auditor = [IO.File]::ReadAllText($auditorPath)
if ($auditor -notmatch '\$items\s*=\s*@\(if\s*\(\$catalog\.ContainsKey\(''elementos''\)\)') {
    throw 'The production auditor is missing the singleton-safe array wrapper.'
}

function Get-ItemsWithCurrentParser($catalog) {
    # This is the parser expression used by audit_issue63_mp01_source_readonly.ps1.
    return ,@(if ($catalog.ContainsKey('elementos')) { $catalog['elementos'] } else { $catalog['elementosRespaldo'] })
}

$singleElement = [ordered]@{ codigo = 'ONE'; valor = 'Elemento único'; orden = 1 }
$singleCatalog = @{ elementos = $singleElement }
$oldResult = if ($singleCatalog.ContainsKey('elementos')) { @($singleCatalog['elementos']) } else { @() }
$fixedResult = Get-ItemsWithCurrentParser $singleCatalog
if ($oldResult.Count -ne 3) { throw "La regresión sintética no se reprodujo; se esperaba 3 propiedades y se obtuvo $($oldResult.Count)." }
if ($fixedResult.Count -ne 1 -or $fixedResult[0].codigo -ne 'ONE') { throw 'El parser corregido no conservó exactamente el elemento hashtable unitario.' }

$empty = Get-ItemsWithCurrentParser @{ elementos = @() }
$multiple = Get-ItemsWithCurrentParser @{ elementos = @(
    [ordered]@{ codigo = 'ONE'; valor = 'Uno'; orden = 1 }
    [ordered]@{ codigo = 'TWO'; valor = 'Dos'; orden = 2 }
) }
$fallback = Get-ItemsWithCurrentParser @{ elementosRespaldo = $singleElement }
if ($empty.Count -ne 0) { throw "El arreglo vacío cambió su cardinalidad: $($empty.Count)." }
if ($multiple.Count -ne 2) { throw "El arreglo de dos elementos cambió su cardinalidad: $($multiple.Count)." }
if ($fallback.Count -ne 1 -or $fallback[0].codigo -ne 'ONE') { throw 'El fallback elementosRespaldo no conservó un elemento hashtable unitario.' }

Write-Output 'SINGLETON_HASHTABLE_REGRESSION=REPRODUCED_3_PROPERTIES'
Write-Output 'FIXED_SINGLETON_COUNT=1'
Write-Output 'EMPTY_ARRAY_COUNT=0'
Write-Output 'MULTI_ARRAY_COUNT=2'
Write-Output 'SINGLETON_FALLBACK_COUNT=1'
Write-Output 'ISSUE63_COUNT_TEST=PASS'
