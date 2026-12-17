# Issue #66 — Punto 1: autorización y listado de Usuarios del Sistema

- **Autor:** COD (Codex)
- **Fecha:** 2026-12-16, America/Tegucigalpa
- **Alcance:** únicamente autorización y revocación efectiva de Usuarios del Sistema, punto #1.
- **Estado:** autorización implementada; el último Gate del SHA publicado falló en la inicialización de Oracle XE antes de ejecutar pruebas. Revisión CHAT y aceptación de Javier pendientes.
- **SOURCE_CODE_SHA:** `f952f2f9cf8e765177b168155e8b5e779a34e1e8` (incluye fixture sintético de autorización actual para la prueba HTTP de publicación de cálculo).
- **BASE_SHA:** `8b2b05aa84de6a1a0d592e5f6dc9c1bad6ef97df` (HEAD local y `origin/desarrollo` antes de cambios).
- **EVIDENCE_COMMIT_SHA:** se identifica en el comentario de cierre una vez publicado este addendum.
- **GITHUB_EVIDENCE_INDEX_URL:** Issue #66; comentario de cierre de esta intervención.
- **GITHUB_REMOTE_VERIFIED:** el SHA de código `f952f2f9cf8e765177b168155e8b5e779a34e1e8` estaba en `origin/desarrollo`; el commit documental final se verificará después del push.
- **QUALITY_GATE:** [49895529201](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/49895529201) `FAILURE`; contenedor Oracle XE no pudo inicializarse. No es PASS.

## Respaldo y recuperación previa

Antes de cambiar código se verificó rama `desarrollo`, igualdad local/remota `0/0`, árbol rastreado limpio y existencia de artefactos locales ajenos no rastreados. Estos últimos permanecieron en su ubicación y fuera del stage.

Punto de recuperación de los objetos Git rastreados:

- Bundle: `C:\RIESGO_LAVADO\database_custodia_local\Respaldos\Issue-66-Punto-1\issue66-punto1-baseline-20261216-123957.bundle`
- SHA-256 bundle: `DB9162BAB2913FAF80EADA7240F436DFB9D8855DE826A75D2B99D7456695C426`
- Manifiesto: `C:\RIESGO_LAVADO\database_custodia_local\Respaldos\Issue-66-Punto-1\manifest-20261216-123957.json`
- SHA-256 manifiesto: `9FBEAA7C500E42FCB77FD60DEA764ED4EDDCBA00D98BBC5A6BCB25ACE9EACE70`
- Guía de recuperación: `C:\RIESGO_LAVADO\database_custodia_local\Respaldos\Issue-66-Punto-1\RESTORE-20261216-123957.txt`
- SHA-256 guía: `0F81275B6FD0A68F79D1A3AF105F89BE9F2109718780B93FEB464304C9E5A0B0`

**Evidencia reportada y verificada antes de la edición:** `git bundle verify`, clon de recuperación en ubicación separada con SHA `8b2b05aa84de6a1a0d592e5f6dc9c1bad6ef97df`, y `git fsck --full` finalizaron correctamente. El bundle respalda los objetos rastreados. Los archivos no rastreados no se incluyeron en él, no se modificaron y permanecen en el checkout original.

Para recuperar el baseline sin sobrescribir el checkout ni archivos ajenos, clonar el bundle a una carpeta nueva y comprobar el SHA:

```powershell
git clone --branch desarrollo "C:\RIESGO_LAVADO\database_custodia_local\Respaldos\Issue-66-Punto-1\issue66-punto1-baseline-20261216-123957.bundle" "C:\RIESGO_LAVADO\database_custodia_local\Respaldos\Issue-66-Punto-1\restore-baseline"
git -C "C:\RIESGO_LAVADO\database_custodia_local\Respaldos\Issue-66-Punto-1\restore-baseline" rev-parse HEAD
```

La ruta de restauración debe ser nueva o estar vacía. No se debe clonar sobre el checkout actual.

## Causa y corrección

`GET /api/auth/usuarios/paginado` tenía `[Authorize(Roles = "ADMINISTRADOR")]` aunque la decisión de Javier autoriza el listado mediante autenticación y asignación efectiva del módulo 2. Además, `ModuloAuthorizeAttribute` confiaba en los módulos fotografiados en el JWT, por lo que una sesión ya emitida podía conservar acceso después de revocar una asignación o desactivar un módulo.

El endpoint GET ahora requiere autenticación y `[ModuloAuthorize(2)]`, sin filtro por nombre de rol. El filtro consulta por petición el usuario y sus módulos asignados actualmente que siguen activos en `RL_MODULOS`; sesión/usuario inexistentes o inactivos reciben 401, asignación ausente recibe 403, y fallo de la consulta recibe 503 genérico con denegación cerrada. No se utiliza caché de permisos.

Login y renovación emiten claims de módulo solo para asignaciones cuyo módulo está activo. Desactivar una cuenta actualiza su estado y revoca sus refresh tokens dentro de la misma transacción. El GET mantiene la proyección paginada existente e incluye cuentas activas e inactivas, nombre, apellido, correo, DNI, rol/ID, dominio/ID, indicador/identidad de AD y módulos asignados. `UsuarioInfoDto` no contiene hash/salt; la prueba serializa el contrato y comprueba que no aparezcan. Contraseñas, hashes, tokens y secretos no se incorporan a la respuesta ni a los logs de denegación.

Las operaciones privilegiadas conservan sus gates de rol y módulo existentes: creación, edición, cambio de estado, consulta/validación AD y administración de roles/módulos. No se añadieron permisos universales ni se habilitó autoasignación o autoescalada.

La verificación de módulos es un filtro de seguridad compartido: rutas protegidas con `ModuloAuthorize` de los demás módulos también comprueban asignaciones actuales, para que una revocación no dependa de la expiración del JWT. No se alteró la lógica funcional de esos módulos. Se añadió una regresión que recorre los atributos de módulo de la API y comprueba autorización con asignación actual y rechazo sin ella.

## Matriz de autorización y evidencia

| Caso | Resultado contractual | Evidencia ejecutada |
|---|---|---|
| Anónimo hacia ruta protegida | 401 | Pruebas HTTP/unitarias focales |
| ADMINISTRADOR, SUPERVISOR o ANALISTA con módulo 2 activo | 200 para el listado | Contrato HTTP por módulo; la ruta no exige rol |
| Cualquiera de esos roles sin módulo 2 | 403 | Contrato HTTP y filtro con snapshot sin asignación, aunque el JWT declare módulo 2 |
| JWT anterior tras retirar la asignación | 403 en la siguiente solicitud | Filtro usa snapshot actual; caso focal. La persistencia Oracle queda para XE/CI |
| Módulo asignado pero globalmente inactivo | Sin acceso al módulo | Consulta actual excluye módulos inactivos; caso de integración P0F agregado para XE |
| Usuario desactivado con JWT anterior | 401 en la siguiente solicitud | Filtro consulta estado actual; caso focal. La persistencia Oracle queda para XE/CI |
| Renovación después de retirar/desactivar módulo | Nuevo access token no incorpora módulo inactivo/no asignado | Claims se construyen desde `ObtenerModulosActivosIdsPorUsuarioAsync`; P0F agregado para XE |
| Desactivar usuario | Cuenta pasa a inactiva y refresh tokens se revocan atómicamente | Prueba P0F Oracle XE agregada |
| Listado y búsqueda por correo | Conserva paginación/búsqueda y campos aprobados | Contrato de proyección; P0F Oracle XE verifica fixture sintético activo/inactivo |
| Operaciones administrativas | Conservan gates previos; no se autoriza autoescalada | Pruebas de endpoints y regresión de roles/módulos |
| Error al consultar asignaciones | 503 genérico; fail-closed; no expone texto de excepción | Prueba focal del filtro |

La selección de página, orden allowlist, desempate por ID, conteo, búsqueda y carga por lote de módulos existentes permanecen sin cambios. El listado no excluye filas por `USR_ACTIVO`.

## Cambios publicados en el commit funcional

`6052542ba494112a07f06958b0ddf1c5ebdb1872` modifica únicamente:

- `backend/RL.API/Core/Security/CurrentUserAuthorizationSnapshot.cs` (nuevo)
- `backend/RL.API/Core/Security/ModuloAuthorizeAttribute.cs`
- `backend/RL.API/Features/Identidad/Application/AuthService.cs`
- `backend/RL.API/Features/Identidad/AuthController.cs`
- `backend/RL.API/Features/Identidad/Persistence/IUsuarioRepository.cs`
- `backend/RL.API/Features/Identidad/Persistence/UsuarioRepository.cs`
- `backend/RL.API/Program.cs`
- `backend/RL.API.Tests/Features/Identidad/IdentidadModuleCharacterizationTests.cs`
- `backend/RL.API.Tests/Features/Identidad/UsuarioRepositoryAtomicityOracleIntegrationTests.cs`
- `backend/RL.API.Tests/Features/MatricesRiesgos/MatricesRiesgosAuthorizationContractTests.cs`
- `backend/RL.API.Tests/Features/Catalogos/CatalogosAuthorizationIntegrationTests.cs`
- `backend/RL.API.Tests/Features/MatricesRiesgos/CalculoConfiguracionAuthorizationIntegrationTests.cs`

No se modificó frontend, contratos de listado, estructura ni datos Oracle. No hubo consultas ni escrituras a Oracle institucional. No se inició P05.

## Pruebas y límites

**Ejecutado en esta intervención:**

- Integración HTTP focal de Catálogos y configuración de cálculo: 5 aprobadas, 0 fallidas.
- Suite general backend `dotnet test backend/RL.API.Tests/RL.API.Tests.csproj --configuration Release --no-restore --no-build`: 1,579 aprobadas, 29 omitidas, 1 fallida, total 1,609.
- `git diff --cached --check`: PASS.
- Prueba de serialización de listado sin hashes/salts, pruebas de autorización por módulo actual, prueba fail-closed y recorrido de atributos de módulo están incluidas en el conjunto backend aprobado.

**Fallo local no relacionado con este cambio:** `CalculoConfiguracionContractTests.CatalogPublication_UsesCatalogWorkflowSchemaContractForBaseAndGovernedModes`, línea 256. Los dos archivos implicados están intactos respecto al baseline; el test exige `LF` literal mientras el checkout Windows tiene `CRLF` en el archivo productivo (`git ls-files --eol`: blob/test `i/lf`, productivo `w/crlf`). El workflow `quality-gates.yml` usa `ubuntu-latest`; en GitHub ambos archivos se materializan con `LF`. El defecto de fin de línea no se corrigió aquí porque pertenece a otra prueba/módulo y no es una regresión de este cambio.

**29 omitidas:** integraciones que requieren Oracle XE descartable. El CLI Docker local es 29.6.2, pero el daemon de Docker Desktop no estaba disponible en esta sesión (pipe `dockerDesktopLinuxEngine` ausente); no había `P0F_ORACLE_CONNECTION_STRING`. Por tanto, la nueva prueba P0F de revocación persistente y la prueba real de listado de filas activas/inactivas se ejecutarán en el Gate aislado de GitHub Actions. No se conectó al Oracle institucional como alternativa.

**Pendiente:** Quality Gate del SHA final, su lectura remota, revisión independiente de CHAT y aceptación funcional de Javier. No se declara certificación hasta esos resultados.

## Seguridad y riesgos residuales

- La lectura actual de permisos añade una consulta breve a Oracle por solicitud protegida. Se eligió no cachear para que cambios de asignación/estado tengan efecto en la siguiente solicitud.
- Ante indisponibilidad de Oracle, las rutas con módulo fallan cerradas con 503; login/refresh también dependen de la consulta de módulos activos.
- Un request ya autorizado y en curso puede terminar si su autorización fue evaluada antes de la revocación; solicitudes posteriores se reevaluan.
- La consulta aprobada de usuarios expone la proyección institucional de datos personales indicada por Javier solo a autenticados con asignación efectiva del módulo 2. Los secretos siguen excluidos.

**Estado:** `POINT_1=IMPLEMENTED_PENDING_GATE_AND_OWNER_ACCEPTANCE`; `P05=NOT_STARTED`; `INSTITUTIONAL_ORACLE_DDL_DML=0`.

## Addendum — corrección del bloqueo P06

- **Gate observado:** [run 49883364841](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/49883364841), SHA de la entrega anterior `a3bb11b9c982d025ffeef57cd178077d53d13d79`, terminó `FAILURE` antes de compilar. La verificación bloqueante P06 informó `PACKAGE_HASH_MISMATCH` para `backend/RL.API/Program.cs`. Los pasos posteriores —incluidos analyzers, pruebas y las auditorías npm completas— quedaron omitidos; el paso que exige el resultado de auditoría npm falló al recibir un resultado omitido. Ese run no acredita ni un resultado de auditoría ni fallos funcionales de este cambio.
- **Causa demostrada:** el commit funcional inicial agregó en `Program.cs` el registro explícito de `ICurrentUserAuthorizationStore`; el paquete QA P06 fija el contenido íntegro de ese archivo y su SHA autorizado es `0db901f605f68dd2ab8014620b6fc6406adc91d5f565506141c87a2219b54237`.
- **Corrección:** el contenedor productivo ya registra `IUsuarioRepository`, cuyo `UsuarioRepository` implementa también `ICurrentUserAuthorizationStore`. `ModuloAuthorizeAttribute` resuelve primero la interfaz acotada si está registrada y, en producción, usa como fallback el repositorio de identidad ya registrado. Se retiró el registro añadido en `Program.cs`; el archivo ahora coincide byte a byte con el baseline y su SHA-256 coincide con el pin P06. No se modificaron `P06_QA_PACKAGE_MANIFEST.json`, workflows, anclas de confianza ni otros controles.
- **Commit correctivo:** `afb12053` (`fix(auth): reuse identity repository for live module checks`). El cambio corrige la composición de dependencias sin alterar la regla de autorización efectiva, la revocación en cada petición ni los gates de operaciones privilegiadas.
- **Verificación local ejecutada después de la corrección:** `dotnet test backend/RL.API.Tests/RL.API.Tests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~IdentidadModuleCharacterizationTests|FullyQualifiedName~MatricesRiesgosAuthorizationContractTests|FullyQualifiedName~UsuarioRepositoryAtomicityOracleIntegrationTests|FullyQualifiedName~CatalogosAuthorizationIntegrationTests|FullyQualifiedName~CalculoConfiguracionAuthorizationIntegrationTests" --logger "console;verbosity=minimal"`: 46 aprobadas, 3 omitidas por requerir Oracle XE, 0 fallidas. `git diff --check`: PASS. `Program.cs` SHA-256 `0db901f605f68dd2ab8014620b6fc6406adc91d5f565506141c87a2219b54237`, igual al pin P06.
- **Límites:** no se repitió la suite completa backend ni la infraestructura Oracle XE. La suite completa anterior dejó un fallo local ajeno al delta por fin de línea en `CalculoConfiguracionContractTests`; se conserva registrado arriba. Docker daemon/Oracle XE no estuvieron disponibles localmente. No hubo consultas ni escrituras institucionales.
- **Pendiente:** publicar el delta documental y correctivo en `origin/desarrollo`, verificar el SHA remoto y el nuevo Quality Gate del SHA final. `POINT_1` sigue pendiente de CI, revisión independiente CHAT y aceptación funcional de Javier; `P05=NOT_STARTED`.

## Addendum — revisión de Gate 49885938368

- **Run y SHA:** [Quality Gate 49885938368](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/49885938368), commit `1551569280ccca2492f18e66b1b90c13ff1cd385`, terminó `FAILURE`.
- **Hallazgo de regresión contractual corregido:** `scripts/validation/validate_matrices_authorization_contract.ps1` exigía que `ModuloAuthorize` leyera el claim `modulos` del JWT y requería nombres de pruebas retirados al cambiar a autorización actual. Esa expectativa contradice la revocación efectiva, porque un claim emitido antes de revocar puede quedar obsoleto. El validador ahora exige identidad autenticada/401, consulta al store actual, estado actual activo, asignación de módulo vigente/403, rechazo de claims obsoletos y los nombres reales de las pruebas. También evita que `$error` de PowerShell colisione con la variable automática de solo lectura. No se redujeron aserciones ni protecciones. El cambio está en `3128dc08a9ad57f33ec518a63251e6a7869fe066`; ejecución local de ese validador: PASS.
- **Resultado npm:** `npm audit --omit=dev` pasó con 0 vulnerabilidades. La auditoría completa falló con 8 vulnerabilidades (2 moderadas en `semver`, incl. GHSA-rfgr-cjwv-66j6; 6 críticas en `vite`, incl. GHSA-p4f5-76q4-ffq7). El reporte de CI solo ofreció `npm audit fix --force`, que movería `@angular/build` y `@vitest/coverage-v8` fuera de sus rangos y aplicaría cambios de versión incompatibles. No se modificaron frontend, package manifests/lockfiles ni dependencias, porque son ajenos al punto #1 y el alcance no autoriza ampliar cambios a esos módulos.
- **Cobertura del run:** el preflight P06, analyzers y validaciones npm de producción/completa iniciaron; la validación contractual de Matrices fue el otro paso fallido. El build, suites automatizadas y pruebas Oracle XE posteriores quedaron omitidos, por lo que el Gate no certifica esos resultados.
- **Verificación local nueva:** el validador corregido terminó `VALIDACION AUTORIZACION MATRICES: CORRECTA`; `git diff --check` pasó. No se repitió la suite .NET ni se preparó Oracle XE. No se realizaron lecturas/escrituras institucionales.
- **Bloqueo restante:** el Gate completo seguirá rojo mientras la auditoría npm total tenga esas vulnerabilidades. Se requiere una intervención autorizada de actualización/reconciliación de dependencias frontend, con validación de compatibilidad; no se aplicó `npm audit fix --force`. Nuevo Gate para el SHA corregido pendiente del push documental.

## Addendum — fixture de revocación en Oracle XE

- **Run:** [Quality Gate 49888300642](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/49888300642), SHA `ef316d2a6d8e63286c65efc9dae4da032ff56125`. P06, analyzers, validador contractual y build pasaron. La prueba `CurrentAuthorizationReflectsLiveModuleAndUserRevocation` falló en el Oracle XE descartable con `ORA-00904: USR_FECHA_MODIFICACION`; pruebas Oracle posteriores quedaron omitidas. La autenticación y validación no tocaron Oracle institucional.
- **Causa:** el fixture creaba `RL_USUARIOS` sin `USR_FECHA_MODIFICACION`, aunque `database/01_create_tables.sql` sí contiene esa columna y `ActualizarEstadoAsync` la actualiza. El defecto estaba limitado a la estructura sintética de la prueba.
- **Corrección:** se agregó `USR_FECHA_MODIFICACION DATE` al CREATE TABLE del fixture de `UsuarioRepositoryAtomicityOracleIntegrationTests`; no se modificó el SQL institucional ni el repositorio productivo. Commit `e5ed8f4e75179eb5ff9e77e657fdfa11489bbd86`.
- **Verificación local posterior:** suite focal, 46 PASS, 3 SKIP por falta de conexión XE local, 0 FAIL; validador de autorización de Matrices PASS; `git diff --check` PASS. El recorrido de persistencia Oracle XE queda para el nuevo Gate.
- **Bloqueo separado:** en el mismo run, `npm audit --omit=dev` aprobó (0 vulnerabilidades) y el árbol completo conserva 8 vulnerabilidades de dependencias de desarrollo reportadas arriba; `SECURITY_AUDIT=FAIL`. No se alteraron dependencias ajenas al alcance ni se usó `--force`.
- **Pendiente:** publicar esta actualización de evidencia y el fixture, verificar el nuevo Gate del SHA final, revisión CHAT y aceptación funcional de Javier. No se declara `POINT_1=PASS` antes de resolver el Gate.

## Addendum — conteo actualizado del job P0F

- **Gate:** [49890272277](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/49890272277), SHA `6bb52f5d779b2fce1215db758552430f710c900e`, terminó `FAILURE`.
- **Resultado Oracle XE:** los tres tests seleccionados de `UsuarioRepositoryAtomicityOracleIntegrationTests` pasaron, incluidos `CurrentAuthorizationReflectsLiveModuleAndUserRevocation` y la prueba HTTP de rotación/revocación de refresh tokens. Los marcadores confirman asignación/revocación actual, módulo global inactivo, usuario inactivo y revocación atómica como `PASS`.
- **Causa CI corregida:** el wrapper del workflow todavía exigía `Total tests: 2` y `Passed: 2` aunque el conjunto P0F ahora contiene tres pruebas. El tercer test se ejecutó y aprobó; el wrapper falló por su conteo obsoleto. `.github/workflows/quality-gates.yml` se ajusta a 3/3 y conserva las aserciones de marcadores, ausencia de omisiones y gates posteriores.
- **Bloqueo de seguridad independiente:** la auditoría de producción npm terminó con cero vulnerabilidades, pero la auditoría completa continúa detectando 8 vulnerabilidades de dependencias de desarrollo (2 moderadas `semver`, 6 críticas `vite`). El gate completo mantiene el job en rojo. No se tocaron dependencias del frontend ni se usó `npm audit fix --force`; la remediación ampliaría el alcance aprobado del punto #1 y el reporte indica cambios fuera de rango.
- **Alcance y límites:** solo se corrige el número esperado por el wrapper P0F y se documenta evidencia. No cambia autorización productiva ni datos. Se conserva el respaldo previo descrito arriba; no hubo acceso ni escritura a Oracle institucional.
- **Estado:** `POINT_1=IMPLEMENTED_PENDING_GATE_SECURITY_REVIEW_AND_OWNER_ACCEPTANCE`; `P05=NOT_STARTED`; `INSTITUTIONAL_ORACLE_DDL_DML=0`. La corrección necesita un nuevo Gate; no se declara certificación.

## Addendum — fixture sintético del almacén de autorización

- **Gate:** [49892707951](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/49892707951), SHA `c2b743e6b062159827b3a5c7a253714715011f00`, terminó `FAILURE`.
- **Resultado de autorización:** el step P0F pasó 3/3 contra Oracle XE y confirmó los marcadores de asignación/revocación, usuario/módulo inactivos y revocación atómica. La aserción obsoleta 2/2 quedó corregida.
- **Regresión del host sintético:** el caso de publicación de cálculo de Level 5 devolvió 503 al no encontrar `ICurrentUserAuthorizationStore`. `CreateApiHostAsync` usa identidades sintéticas `1001–1005` y nunca había registrado ese proveedor; la API productiva sí usa `UsuarioRepository`, que implementa el contrato. El fallo era la composición incompleta del host de prueba, no un cambio de lógica de cálculo.
- **Corrección:** el host de prueba registra `Issue65CurrentAuthorizationStore`, acotado a los IDs sintéticos `1001–1005` y al módulo 10 requerido por esos escenarios. Los gates de rol existentes para mutaciones privilegiadas se conservan. No se modificó código productivo ni datos de Oracle.
- **Verificación local:** `dotnet test ... --filter FullyQualifiedName~CalculoConfiguracionPublicationOracleIntegrationTests.EndToEndLevel5GovernancePublicationRetryTransitiveAndRollbackOnDisposableXe` compiló y descubrió 1 test. La prueba se autoomitió al no estar configurado `RL_ISSUE65_ORACLE_INTEGRATION_REQUIRED=true`; por tanto, esta ejecución local no acredita el recorrido Oracle XE. La repetición real queda en CI.
- **Bloqueo separado:** en el Gate, la auditoría de producción npm aprobó; la auditoría completa de desarrollo falló con 8 vulnerabilidades conocidas. Ese bloqueo de dependencias sigue fuera del punto #1 y no se cambió ni se eludió.
- **Estado:** fixture corregido y pendiente de nuevo Gate; `POINT_1` sigue sin certificarse mientras el Gate total esté rojo, y quedan revisión CHAT y aceptación de Javier. No se conectó a Oracle institucional; `P05=NOT_STARTED`.

## Addendum — Gate 49895529201 y cierre de la intervención

- **SHA de código y HEAD remoto:** `f952f2f9cf8e765177b168155e8b5e779a34e1e8` en `desarrollo`; `HEAD == origin/desarrollo` al verificar. La corrección de composición del host sintético de Level 5 está publicada en ese SHA: el test registra un `ICurrentUserAuthorizationStore` limitado a identidades sintéticas 1001–1005 y módulo 10. No altera autorización productiva de cálculo ni las protecciones por rol de sus mutaciones. El caso local compiló y fue descubierto, pero retornó por el guard `RL_ISSUE65_ORACLE_INTEGRATION_REQUIRED`; no cuenta como ejecución contra XE.
- **Quality Gate:** [run 49895529201](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/49895529201), correspondiente al SHA indicado, terminó `FAILURE`. La clasificación de alcance pasó. El job principal falló en `Initialize containers`, antes de checkout, build, auditoría o pruebas: intentó descargar `gvenzl/oracle-xe:11.2.0.2-faststart` tres veces y Docker respondió `authentication required - incorrect username or password`. Por tanto, este Gate no verificó la corrección del host sintético ni ejecutó tests. `quality-gates.yml` declara el servicio Oracle directamente y no referencia una credencial Docker Hub; no hay un nombre de secreto ya configurado que pueda citarse. Requiere restablecer el acceso del runner al registro/la imagen XE y ejecutar el Gate del SHA final. No se modificó el workflow para eludir el servicio o sus controles.
- **Auditoría de dependencias:** el último run que alcanzó esa fase, [49892707951](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/49892707951), encontró 8 vulnerabilidades en dependencias de desarrollo y 0 en producción. En el run 498955 la auditoría quedó omitida por el fallo de inicialización y su verificación final informó `SECURITY_AUDIT=FAIL (outcome=skipped)`. No se cambiaron dependencias ni se usó `npm audit fix --force`: la remediación sugerida excede el alcance exclusivo de Usuarios y altera rangos de paquetes frontend.
- **Respaldo anterior a los cambios:** `C:\RIESGO_LAVADO\database_custodia_local\Respaldos\Issue-66-Punto-1\issue66-punto1-baseline-20261216-123957.bundle`, SHA-256 `DB9162BAB2913FAF80EADA7240F436DFB9D8855DE826A75D2B99D7456695C426`; manifiesto `manifest-20261216-123957.json`, SHA-256 `9FBEAA7C500E42FCB77FD60DEA764ED4EDDCBA00D98BBC5A6BCB25ACE9EACE70`; guía `RESTORE-20261216-123957.txt`, SHA-256 `0F81275B6FD0A68F79D1A3AF105F89BE9F2109718780B93FEB464304C9E5A0B0`. La verificación del bundle y el ensayo de recuperación en un clon separado se completaron antes del primer cambio, como consta en esta intervención.
- **Resultado y límites:** implementación, fixtures y regresiones están publicados; el Gate global no está verde. `POINT_1=IMPLEMENTED_PENDING_GATE_AND_INDEPENDENT_REVIEW`; no se certifica PASS. `GITHUB_REMOTE_VERIFIED=YES`; `INSTITUTIONAL_ORACLE_DDL_DML=0`; `P05=NOT_STARTED`. El bloqueo inmediato es el acceso del runner a la imagen Oracle XE; después de corregirlo, el mismo Gate debe confirmar las pruebas XE del SHA. La auditoría completa de desarrollo es otro bloqueo observado previamente. Revisión independiente de CHAT y aceptación funcional de Javier pendientes.

## Addendum — Diagnóstico confirmado del Quality Gate 49895529201, reintento autorizado y auditoría npm (2026-12-16 — ANTIG)

- **Estado inicial y respaldos verificados:**
  - Rama `desarrollo`, `HEAD == origin/desarrollo == fdaececbfe06c89c263bec1ad041d5ea8d07bd9e` (`0/0`), cero cambios rastreados locales. `f952f2f9cf8e765177b168155e8b5e779a34e1e8` confirmado como commit funcional inmediatamente anterior.
  - Respaldo previo de `COD` verificado en `database_custodia_local/Respaldos/Issue-66-Punto-1/issue66-punto1-baseline-20261216-123957.bundle` (SHA-256 `DB9162BAB2913FAF80EADA7240F436DFB9D8855DE826A75D2B99D7456695C426`, íntegro).
  - Respaldo adicional pre-`ANTIG` generado y verificado (`git bundle verify` PASS) en `database_custodia_local/Respaldos/Issue-66-Punto-1/issue66-punto1-pre-antig-20261216.bundle` (SHA-256 `A4D4A5BA006636937366E352CAB5DFFC72058A3B4368C74B68567C8820F9FFE3`, ref `fdaececbfe06c89c263bec1ad041d5ea8d07bd9e`).
- **Diagnóstico del Quality Gate (`ROOT_CAUSE=CONFIRMED` — Bloqueo externo de rate limit anónimo en Docker Hub):**
  - La imagen `gvenzl/oracle-xe:11.2.0.2-faststart` sigue activa y pública en Docker Hub (`GET https://hub.docker.com/v2/repositories/gvenzl/oracle-xe/tags/11.2.0.2-faststart` → `HTTP 200`, `status: active`, `last_updated: 2024-10-01T03:20:45.998525Z`, `digest: sha256:f01e0340688b59341a31d75e98f1c4747b94cb434e3cd8f341a4a5400e3ba99b`).
  - `git diff 8b2b05aa..fdaececb -- .github/workflows/quality-gates.yml` confirma cero cambios en `services.oracle` (solo cambió el conteo P0F de `2` a `3`). El repositorio solo posee el secreto `SONAR_TOKEN` (sin credenciales Docker Hub configuradas), por lo que los runners `ubuntu-latest` descargan de forma anónima desde IPs compartidas.
  - En el run [49892707951](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/49892707951) (`20:06Z`), `Initialize containers` terminó `success` y P0F aprobó `3/3` en Oracle XE. Trece minutos después, [49895529201](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/49895529201) (`20:20Z`) falló con `authentication required - incorrect username or password`, y diez minutos después [49897693132](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/49897693132) intento 1 (`20:30Z`) falló explícitamente con `POST https://auth.docker.io/token: 429 Too Many Requests`.
  - Se ejecutó reintento autorizado sin modificar código (`gh run rerun 49897693132`, intento 2, `20:42Z`), confirmando el mismo bloqueo: `POST https://auth.docker.io/token: 429 Too Many Requests` en los tres reintentos de `docker pull`. Mirrors evaluados: `ghcr.io/gvenzl/oracle-xe:11.2.0.2-faststart` (`404`), `mirror.gcr.io/gvenzl/oracle-xe:11.2.0.2-faststart` (`429`).
  - **Alternativas recomendadas (requieren autorización del propietario):** (1) configurar secretos `DOCKERHUB_USERNAME`/`DOCKERHUB_TOKEN` (PAT solo lectura) y `credentials:` en `services.oracle`, o (2) espejar el digest exacto `sha256:f01e0340688b59341a31d75e98f1c4747b94cb434e3cd8f341a4a5400e3ba99b` en `ghcr.io/jmejia31/oracle-xe:11.2.0.2-faststart` usando `GITHUB_TOKEN`, preservando exactamente Oracle XE 11g.
- **Pruebas ejecutadas en esta intervención (sintéticas locales, distinguidas de Oracle XE en CI):**
  - `dotnet test backend/RL.API.Tests/RL.API.Tests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~IdentidadModuleCharacterizationTests|FullyQualifiedName~MatricesRiesgosAuthorizationContractTests|FullyQualifiedName~UsuarioRepositoryAtomicityOracleIntegrationTests|FullyQualifiedName~CatalogosAuthorizationIntegrationTests|FullyQualifiedName~CalculoConfiguracionAuthorizationIntegrationTests"`: **49 totales, 46 PASS, 0 FAIL, 3 SKIP** (las 3 omitidas corresponden a Oracle XE descartable en CI).
  - `scripts/validation/validate_matrices_authorization_contract.ps1`: **PASS** (`VALIDACION AUTORIZACION MATRICES: CORRECTA`).
  - Las pruebas físicas Oracle XE de `f952f2f9` (`Verify P0F` 3/3 y `CalculoConfiguracionPublicationOracleIntegrationTests`) continúan pendientes de ejecución en GitHub Actions una vez desbloqueada la descarga de `gvenzl/oracle-xe:11.2.0.2-faststart`.
- **Auditoría npm ejecutada localmente (solo lectura, sin modificar paquetes ni usar `--force`):**
  - `npm audit --omit=dev` (producción): **0 vulnerabilidades (`PASS`)**.
  - `npm audit` (árbol completo): **4 paquetes vulnerables** exclusivamente en `devDependencies` (bloquean paso 51 `Enforce full npm audit result (blocking)`):
    - `vite` (`8.3.4` fijado en `overrides`, rango `8.3.0 - 8.3.6`, indirecto vía `@angular/build`): **critical** (`GHSA-p4f5-76q4-ffq7`, RCE en servidor de desarrollo expuesto a red).
    - `semver` (`6.0.0 - 6.3.1 || 7.0.0 - 7.8.5`, indirecto vía `@angular/build` y `@angular/cli`): **moderate** (`GHSA-rfgr-cjwv-66j6`, ReDoS).
    - `@angular/build` (`22.2.3`, directo dev) y `@angular/cli` (`22.2.3`, directo dev): corrección disponible en `22.3.2` (`isSemVerMajor: false`), más ajuste de `overrides.vite` y actualización de `tools/qa/P06_QA_PACKAGE_MANIFEST.json`. Se solicita autorización expresa antes de modificar dependencias frontend fuera del alcance del Punto #1.
- **Estado final:** `ROOT_CAUSE=CONFIRMED`; `QUALITY_GATE_STATUS=BLOCKED_EXTERNAL_DOCKERHUB_429_AND_NPM_DEV_AUDIT`; `CODE_CHANGES=0`; `INSTITUTIONAL_ORACLE=UNTOUCHED`; `P05=NOT_STARTED`; `POINT_1=BLOCKED_BY_CI_INFRA_AND_NPM_DEV_AUDIT`.

## Addendum — Ejecución física local en Oracle XE 11g y remediación autorizada de auditoría npm (2026-12-16 — ANTIG)

- **Orden autorizada:** Issue #66, comentario `#7785397217` (`ISSUE66_POINT1=ANTIG_EXECUTION_AUTHORIZED`, `NPM_DEV_PATCH=SCOPED_AUTHORIZED`, `P05=PROHIBITED`).
- **Commit de corrección de seguridad npm (`SOURCE_CODE_SHA`):** `f3dc34d2529e7229131cc3a522562b9ea94cf015` (`3` archivos: `frontend/rl-app/package.json`, `frontend/rl-app/package-lock.json`, `tools/qa/P06_QA_PACKAGE_MANIFEST.json`). Código funcional del Punto #1 (`f952f2f9cf8e765177b168155e8b5e779a34e1e8`) preservado intacto.
- **Evidencia física local en Docker + Oracle XE 11g descartable (`gvenzl/oracle-xe:11.2.0.2-faststart`):**
  - Daemon local verificado (`Docker 29.6.2`, `linux/x86_64`), digest exacto `gvenzl/oracle-xe@sha256:f01e0340688b59341a31d75e98f1c4747b94cb434e3cd8f341a4a5400e3ba99b` (`linux/amd64`), contenedor aislado y descartable `antig-issue66-xe-20261216` en `127.0.0.1:1532->1521/tcp` (`ORACLE_XE_HEALTHY` en 46s; eliminado limpiamente tras las pruebas; `rl-oracle-xe-local` y Oracle institucional intactos).
  - **P0F Usuarios y revocación (`UsuarioRepositoryAtomicityOracleIntegrationTests`):** **3/3 PASS, 0 FAIL, 0 SKIP** (`18.43s`) — `P0F_LIVE_MODULE_ASSIGNMENT_REVOCATION=PASS`, `P0F_GLOBAL_MODULE_DISABLE=PASS`, `P0F_INACTIVE_USER_ACCESS_REVOCATION=PASS`, `P0F_REFRESH_TOKEN_REVOCATION_ATOMIC=PASS`, `P0F_DISABLED_MODULE_OMITTED_FROM_REFRESH_CLAIMS=PASS`, `F61_HTTP_LOGIN=200 PROFILE=200 CSRF_MISSING=400 CSRF_INVALID=400 REFRESH_CONCURRENT=200,401 LOGOUT=200 COOKIES_CLEARED=3 ACTIVE_AFTER_LOGOUT=0 REVOKED_REFRESH=401 EFFECTIVE_LOGOUT_AUDITS=1 NEW_LOGIN=200 NEW_REFRESH=200`, `P0F_CREATE_NTH_MODULE_ROLLBACK=PASS`, `P0F_UPDATE_NTH_MODULE_ROLLBACK=PASS`, `P0F_OLD_MODULE_STATE_RESTORED=PASS`, `REFRESH_TOKEN_ROTATION_ATOMIC=PASS`, `REFRESH_TOKEN_REPLAY_REJECTED=PASS`, `REFRESH_TOKEN_DB_CLOCK_EXPIRY=PASS`.
  - **Issue #65 Cálculo en Oracle XE (`CalculoConfiguracionPublicationOracleIntegrationTests`, valida fix `f952f2f9`):** **1/1 PASS, 0 FAIL, 0 SKIP** (`1m 41s`).
  - **Matrices repositorio Oracle XE (`MatricesRiesgosRepositoryIntegrationTests`):** **16/16 PASS, 0 FAIL, 0 SKIP** (`55s`).
  - **Suite focal de autorización/revocación (.NET Release):** **46 PASS, 0 FAIL, 3 SKIP** (las 3 omitidas son precisamente las 3 de P0F ejecutadas y aprobadas arriba en Oracle XE).
- **Remediación focalizada de auditoría npm (sin `--force`, sin tocar `dependencies` de producción):**
  - Actualizado `@angular/build` y `@angular/cli` de `22.2.3` a `22.3.2` (compatible con `@angular/core 22.2.3`, `typescript ~6.0.3`, `node 24.18.0`), `overrides.vite` de `8.3.4` a `8.3.8` (corrige `GHSA-p4f5-76q4-ffq7`) y override acotado `semver: 6.3.2` bajo `@babel/core` y `@babel/helper-compilation-targets` (corrige `GHSA-rfgr-cjwv-66j6`).
  - Sincronizado `tools/qa/P06_QA_PACKAGE_MANIFEST.json` (`version: P06-QA-REAL-2026-12-16-01`, `packageSha256: 8eee990382c14ace9acaa68875395c57c48947c44df91bf8371bb39fb8c24f2b`) con LF normalizado.
  - Verificación en copia limpia aislada (preservando el `ng serve` activo del propietario): `npm ci --ignore-scripts` (`PASS`), `npm audit --omit=dev` (**0 vulnerabilidades, PASS**), `npm audit` (**0 vulnerabilidades, PASS**), `verify-vendored-picomatch` (`5/5 PASS`), `npm run lint` (`PASS`), `npm run build` (`PASS`), `tools/p06-qa-runner.ps1 -Mode PREFLIGHT` (`P06_PACKAGE_INTEGRITY=PASS`, `P06_PREFLIGHT=PASS`), y validadores de estructura, scripts BD, enlaces, Agent Skills, modales (`31/31`) y tema dinámico (`PASS`).
- **Bloqueo externo restante en GitHub Actions (`DOCKER_HUB_CI_429`):** `gh secret list` confirma que el repositorio solo posee `SONAR_TOKEN` (no existen secretos `DOCKERHUB_USERNAME`/`DOCKERHUB_TOKEN`). Conforme a la orden `#7785397217`, no se espejó la imagen ni se inventaron credenciales; tras publicar este delta se verifica el nuevo Quality Gate remoto y, si `Initialize containers` continúa bloqueado por `429 Too Many Requests`, se solicita únicamente al propietario la carga segura de `DOCKERHUB_USERNAME` y `DOCKERHUB_TOKEN` (PAT de solo lectura) en los secretos de GitHub.
- **Límites preservados:** `INSTITUTIONAL_ORACLE=UNTOUCHED`, `P05=NOT_STARTED`, `MAIN_PROD=UNTOUCHED`, `ISSUE_66_POINT1=LOCAL_XE_AND_NPM_VERIFIED_PENDING_CI_GATE_AND_OWNER_ACCEPTANCE`.

## Addendum — Cierre técnico con Quality Gate integral en VERDE (`49911431971`) (2026-12-16 — ANTIG)

- **Orden autorizada:** Issue #66, comentario `#7785948316` (`WORKFLOW_AUTH_PATCH=AUTHORIZED`, secretos `DOCKERHUB_USERNAME` y `DOCKERHUB_TOKEN` confirmados en repositorio).
- **Commits mínimos publicados sobre `6c784fa3` (cero cambios al código productivo del Punto #1 `f952f2f9`):**
  1. `c91c0e131e0e54cdcf8027f72d70e495b2c1517c`: añade únicamente `credentials:` (`DOCKERHUB_USERNAME`/`DOCKERHUB_TOKEN`) en `services.oracle` de `.github/workflows/quality-gates.yml`, preservando exactamente `gvenzl/oracle-xe:11.2.0.2-faststart` y todos los controles.
  2. `3cafca4269a90e4e88900030293e8636af9eeb6e` y `84329c554be9a2d0720001ca87f54374e9eb4c77`: corrigen dos inconsistencias de esquema compartido del fixture sintético `UsuarioRepositoryAtomicityOracleIntegrationTests.cs` durante el paso 37 (`RL_DOMINIO` verificado junto a `RL_ROLES` y columna `USR_FECHA_MODIFICACION` asegurada si una etapa previa creó `RL_USUARIOS` mínimo).
  3. `a23501b35834a64fd82936caa546df456a0465e9` (**`SOURCE_CODE_SHA` validado en verde**): registra `ICurrentUserAuthorizationStore` acotado a identidades sintéticas en los dos únicos hosts de prueba restantes (`InstitutionalProjectionOracleIntegrationTests.cs` y `tools/Block7OracleE2EHost/Program.cs`), sin tocar código productivo.
- **Quality Gate integral aprobado (`SUCCESS`):** [run 49911431971](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/49911431971) — SHA `a23501b35834a64fd82936caa546df456a0465e9` — Job `153825726816`: **57/57 pasos `success`, 0 fallidos, 0 omitidos**:
  - `Initialize containers` (`gvenzl/oracle-xe:11.2.0.2-faststart` autenticado): **PASS**.
  - `Verify P06 QA package integrity`: **`P06_PREFLIGHT=PASS`**.
  - `Audit production npm dependencies` y `Enforce full npm audit result (blocking)`: **PASS (`SECURITY_AUDIT=PASS_FULL_TREE`, 0 vulnerabilidades)**.
  - `Verify user and module assignment rollback against disposable Oracle XE` (P0F): **`3/3 PASS`** (`P0F_ORACLE_TESTS_EXECUTED=3`, `P0F_LIVE_MODULE_ASSIGNMENT_REVOCATION=PASS`, `P0F_GLOBAL_MODULE_DISABLE=PASS`, `P0F_INACTIVE_USER_ACCESS_REVOCATION=PASS`, `P0F_REFRESH_TOKEN_REVOCATION_ATOMIC=PASS`, `P0F_DISABLED_MODULE_OMITTED_FROM_REFRESH_CLAIMS=PASS`).
  - `Certify Matrices repository tests against disposable Oracle XE`: **`16/16 PASS`**.
  - `Certify Issue 65 Level 5 calculation governance and 47-resource publication`: **`ISSUE65_XE_47_PUBLISHED=47/47`**, **`ISSUE65_LEVEL5_ORACLE_XE=PASS`**.
  - `Run repository quality gates`: backend **`1,590 PASS, 0 FAIL, 18 SKIP`**, Playwright E2E **`110 passed`**, identidades **`59/59`**, paridad matemática **`2,006/2,006`**, contenedores multistage backend/frontend y verificación non-root **PASS**.
- **Integridad y estado:** `INSTITUTIONAL_ORACLE=0`, `MAIN_PROD=UNTOUCHED`, `P05=NOT_STARTED`, respaldos `DB9162BA...` y `A4D4A5BA...` intactos. **Estado real:** `READY_FOR_INDEPENDENT_REVIEW_AND_OWNER_ACCEPTANCE` (cierre técnico listo para revisión independiente de `CHAT` y aprobación funcional de Javier; no se declara cierre definitivo sin esa aceptación).

## Addendum — Orden correctiva `#7789187522`: autorización integral por módulo 2 y confirmación institucional única (2026-12-16 — ANTIG)

- **Orden aplicada:** Issue #66, comentario `#7789187522` (decisión expresa de Javier sustituyendo la restricción por nombre de rol en operaciones del módulo 2).
- **Respaldo previo creado y verificado:** `database_custodia_local/Respaldos/Issue-66-Punto-1/issue66-punto1-mod2-full-20261216.bundle` (SHA-256 `6BFE160981695436FF2FC023C7C99D55975DB3B10255A7214CB9917BA024FA88`, `git bundle verify` PASS, ref `014d874a970f6cb89d841319b72411a77248581c`).
- **Causas reales confirmadas con evidencia primaria:**
  1. **Error al guardar edición con `SUPERVISOR` («No se pudo guardar el usuario»):** `backend/RL.API/logs/rl-20261216.log` (17:23:11 y 17:24:11) acreditó **HTTP `403 Forbidden`** en `PUT /api/auth/usuarios/cLt` por `[Authorize(Roles = "ADMINISTRADOR")]` en `AuthController.cs`. El mismo atributo bloqueaba `POST /api/auth/usuarios`, `PUT /api/auth/usuarios/{uid}/estado` y `GET /api/auth/validar-dominio`.
  2. **Doble confirmación consecutiva («Guardar cambios del usuario» + «Confirmar actualización»):** `usuarios.component.ts` confirmaba explícitamente con `InstitutionalConfirmationService.confirm(...)` y luego ejecutaba `PUT`/`POST` sin la cabecera `X-RL-Confirmado: 1`, provocando que `confirmacionCambiosInterceptor` abriera un segundo diálogo de confirmación (el mismo patrón afectaba `reiniciarPassword`).
- **Matriz operación → endpoint → autorización:**
  - `GET /api/auth/usuarios/paginado`: `[Authorize]` + `[ModuloAuthorize(2)]` (preservado)
  - `POST /api/auth/usuarios`: `[Authorize(Roles = "ADMINISTRADOR")]` + `[ModuloAuthorize(2)]` → **`[Authorize]` + `[ModuloAuthorize(2)]` + `[AuditRequired]`**
  - `PUT /api/auth/usuarios/{uid}`: `[Authorize(Roles = "ADMINISTRADOR")]` + `[ModuloAuthorize(2)]` → **`[Authorize]` + `[ModuloAuthorize(2)]` + `[AuditRequired]`**
  - `PUT /api/auth/usuarios/{uid}/estado`: `[Authorize(Roles = "ADMINISTRADOR")]` + `[ModuloAuthorize(2)]` → **`[Authorize]` + `[ModuloAuthorize(2)]` + `[AuditRequired]`**
  - `GET /api/auth/validar-dominio`: `[Authorize(Roles = "ADMINISTRADOR")]` + `[ModuloAuthorize(2)]` → **`[Authorize]` + `[ModuloAuthorize(2)]`**
  - `GET /api/catalogos/roles`, `GET /api/catalogos/dominios` (`[ModuloAuthorize(2)]`), `GET /api/catalogos/modulos` (`[Authorize]`): ya gobernados por módulo 2 / sesión activa; sin chequeos de nombre de rol en `AuthService.cs`, `UsuarioRepository.cs`, `app.routes.ts` (`moduloGuard(2)`) ni `usuarios.component.html`.
- **Commit funcional publicado (`SOURCE_CODE_SHA`):** `a011e3a9989db2d36d73187252a61b7096cbc3aa` (`5` archivos: `AuthController.cs`, `IdentidadModuleCharacterizationTests.cs`, `UsuariosModuleAuthorizationIntegrationTests.cs`, `usuarios.component.ts`, `usuarios.component.http-scope.spec.ts`).
- **Pruebas ejecutadas y Quality Gate integral aprobado (`SUCCESS`):**
  - Locales: `51/51 PASS` backend (autorización/revocación + integración HTTP real de los 5 endpoints para `ADMINISTRADOR`, `SUPERVISOR`, `ANALISTA` y rol futuro `AUDITOR_EXTERNO`, más denegación `401`/`403` sin módulo 2, usuario inactivo, revocación viva con JWT antiguo y sin escalamiento lateral al módulo 10), `5/5 PASS` Angular (`usuarios.component.http-scope.spec.ts` con `confirmacionCambiosInterceptor` real probando 1 sola confirmación y 1 sola petición HTTP en alta, edición y reinicio de contraseña, y 0 peticiones al cancelar), `npm run lint` PASS y validadores de contrato/modales/tema/estructura/enlaces PASS.
  - **Quality Gate integral:** [run 49933091221](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/49933091221) (`a011e3a9989db2d36d73187252a61b7096cbc3aa`) — **`completed / success`** (**57/57 pasos PASS, 0 FAIL, 0 SKIP**): P0F Oracle XE **3/3 PASS**, Matrices XE **16/16 PASS**, Issue #65 **47/47 PASS**, backend general **1,595 PASS / 0 FAIL / 18 SKIP**, Playwright E2E **110 passed**, `SECURITY_AUDIT=PASS_FULL_TREE`, contenedores non-root PASS.
- **Integridad y estado:** `INSTITUTIONAL_ORACLE=0`, `MAIN_PROD=UNTOUCHED`, `P05=NOT_STARTED`, `ISSUE_66_POINT1=READY_FOR_OWNER_UAT` (no `CERTIFIED` hasta pruebas manuales de Javier con `SUPERVISOR` y `ANALISTA` y una sola confirmación).

## Addendum — Orden quirúrgica `#7790307138`: sincronización de rol y módulos vigentes en F5 y entre pestañas (2026-12-16 — ANTIG)

- **Orden aplicada:** Issue #66, comentario `#7790307138` (Javier confirmó satisfactoriamente edición con `SUPERVISOR`/`ANALISTA` y confirmación institucional única; únicamente restaba sincronizar rol y módulos de sesiones ya abiertas al pulsar F5).
- **Respaldo previo creado y verificado:** `database_custodia_local/Respaldos/Issue-66-Punto-1/issue66-punto1-f5-sync-20261216.bundle` (SHA-256 `1365F56961C5C168AF0E66F4AAE06BC0F83AEDE1DAEF42DDBC6BE3E0373870F0`, `git bundle verify` PASS, ref `666f4aba3657e503679643094dfb5354c32629e0`).
- **Causa raíz confirmada:**
  - En backend, `AuthService.RefreshTokenAsync` ya reconstruía rol (`ObtenerPorIdAsync`) y módulos activos (`ObtenerModulosActivosIdsPorUsuarioAsync`, excluyendo módulos globalmente inactivos) desde Oracle al rotar el token.
  - En frontend, al recargar con F5 o abrir una nueva pestaña, `AuthService` inicializaba `_usuario` decodificando el `access_token` anterior de `localStorage` y solo programaba `refreshToken()` para `expiresAt - 5 min`; además, el listener `storage` solo reaccionaba al borrado del token (`newValue === null`), ignorando tokens renovados por otra pestaña.
- **Solución mínima aplicada (`SOURCE_CODE_SHA=8582769fbefb4255a7966e7cb662526268984c9e`, 5 archivos):**
  - `frontend/rl-app/src/app/core/auth/auth.service.ts`: al arrancar con sesión restaurada de `localStorage`, marca `necesitaReconciliacionInicial = true` y expone `requiereReconciliacionInicial()` / `reconciliarSesionInicial()` (single-flight reutilizando íntegramente `refreshToken()`, Web Locks `conCookieCompartida`, `sessionEpoch`, `400` antiforgery recovery, `401` retry concurrente, preservación de reloj de inactividad y degradación controlada ante `5xx`/red sin borrar sesión ni crear ciclos). Además, `aplicarTokenSincronizado()` sincroniza rol/módulos en otras pestañas vía evento `storage` sin reiniciar actividad.
  - `frontend/rl-app/src/app/core/guards/auth.guard.ts`: cuando `requiereReconciliacionInicial()` es verdadero, espera `auth.reconciliarSesionInicial()` antes de resolver `authGuard` (y antes de que `moduloGuard`, `home` o `MainLayoutComponent` evalúen permisos o menú).
  - Pruebas añadidas en `IdentidadModuleCharacterizationTests.cs` (emisión real de JWT con `ANALISTA -> SUPERVISOR` y concesión/revocación de módulos), `auth.service.spec.ts` (F5 single-flight sin reiniciar inactividad, degradación `503` sin bucle y sincronización `storage` entre pestañas) y `guards.spec.ts` (`authGuard` reconciliando antes de `moduloGuard(2)` → `/sin-acceso`).
- **Validaciones y Quality Gate integral aprobado (`SUCCESS`):**
  - Locales: `27/27 PASS` backend Identidad/Usuarios, `46/46 PASS` Angular (`auth.service.spec.ts` `31/31`, `guards.spec.ts` `10/10`, `usuarios.component.http-scope.spec.ts` `5/5`), `npm run lint` PASS y validadores de contrato/estructura PASS.
  - **Quality Gate integral:** [run 49941754766](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/49941754766) (`8582769fbefb4255a7966e7cb662526268984c9e`) — **`completed / success`** (**57/57 pasos PASS, 0 FAIL, 0 SKIP**): P0F Oracle XE **3/3 PASS**, Matrices XE **16/16 PASS**, Issue #65 **47/47 PASS**, backend general **1,596 PASS / 0 FAIL / 18 SKIP**, Playwright E2E **110 passed** (incluyendo `issue61-session.spec.ts` sin regresiones), `SECURITY_AUDIT=PASS_FULL_TREE`, contenedores non-root PASS.
- **Integridad y estado:** `INSTITUTIONAL_ORACLE=0`, `MAIN_PROD=UNTOUCHED`, `P05=NOT_STARTED`, `ISSUE_66_POINT1=READY_FOR_OWNER_FINAL_UAT` (pendiente verificación visual final de Javier en F5 y cierre formal con `CHAT`).
