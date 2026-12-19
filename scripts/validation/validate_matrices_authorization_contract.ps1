$ErrorActionPreference = 'Stop'

$root = Resolve-Path (Join-Path $PSScriptRoot '../..')
$errors = [System.Collections.Generic.List[string]]::new()

function Read-Required([string]$relative) {
    $path = Join-Path $root $relative
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        $errors.Add("Falta archivo obligatorio: $relative")
        return ''
    }
    return [System.IO.File]::ReadAllText($path)
}

function Require([string]$content, [string]$token, [string]$message) {
    if (-not $content.Contains($token)) { $errors.Add($message) }
}

function Forbid([string]$content, [string]$token, [string]$message) {
    if ($content.Contains($token)) { $errors.Add($message) }
}

$seed = Read-Required 'database/02_seed_data.sql'
$roles = Read-Required 'backend/RL.API/Core/Security/SystemRoles.cs'
$authService = Read-Required 'backend/RL.API/Features/Identidad/Application/AuthService.cs'
$moduleAuthorize = Read-Required 'backend/RL.API/Core/Security/ModuloAuthorizeAttribute.cs'
$controller = Read-Required 'backend/RL.API/Features/MatricesRiesgos/MatricesRiesgosController.cs'
$gestion = Read-Required 'backend/RL.API/Features/MatricesRiesgos/MatricesRiesgosGestionController.cs'
$mitigacion = Read-Required 'backend/RL.API/Features/MatricesRiesgos/MatricesRiesgosMitigacionController.cs'
$monitoreo = Read-Required 'backend/RL.API/Features/MatricesRiesgos/MatricesRiesgosMonitoreoController.cs'
$reportes = Read-Required 'backend/RL.API/Features/MatricesRiesgos/MatricesRiesgosReportesController.cs'
$tests = Read-Required 'backend/RL.API.Tests/Features/MatricesRiesgos/MatricesRiesgosAuthorizationContractTests.cs'

foreach ($role in @('ADMINISTRADOR','SUPERVISOR','ANALISTA')) {
    Require $seed "'$role'" "database/02_seed_data.sql no contiene el rol institucional '$role'."
    Require $roles "= `"$role`";" "SystemRoles.cs no contiene el nombre canónico '$role'."
}

Require $authService 'new Claim(ClaimTypes.Role, usuario.Rol.RolNombre)' 'AuthService no emite el rol institucional real en ClaimTypes.Role.'
Require $authService 'new Claim("modulos", string.Join(",", usuario.ModulosIds ?? new List<int>()))' 'AuthService no emite el claim modulos desde los módulos reales del usuario.'

Require $moduleAuthorize 'StatusCodes.Status403Forbidden' 'ModuloAuthorize no conserva respuesta 403.'
Require $moduleAuthorize 'context.Result = CrearUnauthorized();' 'ModuloAuthorize no devuelve 401 cuando la sesión no es válida.'
Require $moduleAuthorize 'GetCurrentAsync(userId, context.HttpContext.RequestAborted)' 'ModuloAuthorize no consulta la asignación actual del usuario en cada solicitud.'
Require $moduleAuthorize 'snapshot.UserIsActive' 'ModuloAuthorize no rechaza usuarios desactivados según el estado actual.'
Require $moduleAuthorize 'snapshot.ActiveModuleIds.Contains' 'ModuloAuthorize no valida módulos activos asignados actualmente.'
Forbid $moduleAuthorize 'FindFirst("modulos")' 'ModuloAuthorize no debe confiar en el claim modulos obsoleto del JWT como fuente de autorización.'

foreach ($entry in @(
    @{ Name = 'MatricesRiesgosController'; Content = $controller },
    @{ Name = 'MatricesRiesgosGestionController'; Content = $gestion },
    @{ Name = 'MatricesRiesgosMitigacionController'; Content = $mitigacion },
    @{ Name = 'MatricesRiesgosMonitoreoController'; Content = $monitoreo },
    @{ Name = 'MatricesRiesgosReportesController'; Content = $reportes }
)) {
    Require $entry.Content '[Authorize]' "$($entry.Name) perdió [Authorize]."
    if ($entry.Content -notmatch '\[ModuloAuthorize\((?:10|ModuloId)\)\]') { $errors.Add("$($entry.Name) no conserva autorización del módulo 10.") }
    Forbid $entry.Content '[AllowAnonymous]' "$($entry.Name) no puede introducir [AllowAnonymous]."
}

$adminAttribute = '[Authorize(Roles = SystemRoles.Administrador)]'
$adminAttributeCount = ([regex]::Matches($controller, [regex]::Escape($adminAttribute))).Count
$adminMethods = @(
    'RecuperarCatalogosLegadosMp01V1',
    'PublicarVersionFormulario'
)
# La política institucional P11 reserva aprobación/publicación y recuperación
# legado protegida al administrador. La autorización del módulo se valida arriba
# y sigue siendo obligatoria para cada una de estas operaciones.
foreach ($method in $adminMethods) {
    $adminMethodPattern = "(?s)\[Authorize\(Roles = SystemRoles\.Administrador\)\]\s*\[AuditRequired\([^\]]*\)\]\s*public\s+async\s+Task<IActionResult>\s+$([regex]::Escape($method))\b"
    if ($controller -notmatch $adminMethodPattern) { $errors.Add("La operación $method debe tener autorización de administrador y auditoría asociadas a su método.") }
}
if ($adminAttributeCount -ne $adminMethods.Count) {
    $errors.Add("MatricesRiesgosController debe limitar las protecciones por rol a aprobación/publicación y recuperación legado; actual=$adminAttributeCount, acciones privilegiadas=$($adminMethods.Count).")
}

$ordinaryMethods = @(
    'CrearBorradorFormulario',
    'ClonarVersionFormulario',
    'ActualizarBorradorFormulario',
    'RecuperarCatalogosAprobados',
    'EliminarVersionFormulario',
    'CrearFamiliaFormulario',
    'ActualizarFamiliaFormulario',
    'DesactivarFamiliaFormulario',
    'EstablecerFamiliaPredeterminada',
    'CambiarEstadoVigenciaFormulario'
)
foreach ($method in $ordinaryMethods) {
    $ordinaryMethodPattern = "(?m)(?<attributes>(?:^[ \t]*\[[^\r\n]*\][ \t]*\r?\n)+)^[ \t]*public\s+async\s+Task<IActionResult>\s+$([regex]::Escape($method))\b"
    $match = [regex]::Match($controller, $ordinaryMethodPattern)
    if (-not $match.Success) {
        $errors.Add("No se pudo verificar el contrato ordinario auditado de $method.")
        continue
    }
    $methodAttributes = $match.Groups['attributes'].Value
    if ($methodAttributes.Contains($adminAttribute)) {
        $errors.Add("La operación ordinaria $method no debe imponer ADMINISTRADOR; el acceso depende de autenticación y módulo efectivo.")
    }
    if ($methodAttributes -notmatch '\[AuditRequired\(') {
        $errors.Add("La operación ordinaria $method debe conservar auditoría.")
    }
}
if ($controller -notmatch '(?s)public\s+async\s+Task<IActionResult>\s+CambiarEstadoVigenciaFormulario\b.*?if\s*\(vigente\s*&&\s*!User\.IsInRole\(SystemRoles\.Administrador\)\)\s*return\s+Forbid\(\);') {
    $errors.Add('CambiarEstadoVigenciaFormulario debe permitir la retirada ordinaria de vigencia y reservar la reactivación al administrador.')
}
foreach ($legacy in @('ADMIN, DBA, RIESGOS_ADMIN','RIESGOS_ADMIN')) {
    Forbid $controller $legacy "MatricesRiesgosController conserva rol heredado/inexistente '$legacy'."
}

foreach ($token in @(
    'ModuloMatrices_NoAutenticado_Devuelve401',
    'ModuloMatrices_SinAsignacionActual_Devuelve403',
    'ModuloMatrices_ClaimObsoletoNoConservaModulo10',
    'ModuloMatrices_AdministradorConAsignacionActual10_PasaFiltroDeModulo',
    'ModuloMatrices_LecturaActualNoDependeDelNombreDeRol',
    'PublicacionYRecuperacionLegada_ExigenAdministradorCanonico',
    'RolesAliasesHeredados_NoFormanParteDelContratoDePlantillas'
)) { Require $tests $token "La suite de autorización no contiene '$token'." }

if ($errors.Count -gt 0) {
    Write-Host "VALIDACION AUTORIZACION MATRICES: INCORRECTA ($($errors.Count) hallazgos)" -ForegroundColor Red
    foreach ($validationError in $errors) { Write-Host " - $validationError" -ForegroundColor Red }
    exit 1
}

Write-Host 'VALIDACION AUTORIZACION MATRICES: CORRECTA' -ForegroundColor Green
Write-Host 'Contrato: no autenticado=401; usuario inactivo=401; sin asignación activa actual=403; la asignación actual habilita acciones ordinarias sin rol; ADMINISTRADOR conserva aprobación/publicación y recuperación legado protegida.' -ForegroundColor Green
