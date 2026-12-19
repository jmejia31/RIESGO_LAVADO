# Issue #66 — P11 Seguridad multiusuario

**Responsable:** COD (Codex)

**Rama:** `desarrollo`

**Fecha local:** 2026-12-18 (America/Tegucigalpa)

**SOURCE_CODE_SHA:** 5c089ab0aa40bb37485833e464f0e6b32504054e

**EVIDENCE_COMMIT_SHA:** `746882b1a296de82e4f589fce2aa469ee0c1a449` (commit con el expediente R6 y evidencia del SHA fuente `5c089ab0aa40bb37485833e464f0e6b32504054e`)

**Orden vigente:** [#7853631460](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-7853631460)
**Política GTIC aprobada:** [#7854938316](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-7854938316)

## Dictamen

P11 queda preparado para revisión independiente y UAT del propietario. Quality Gates `50443510423` sobre el SHA `5c089ab0aa40bb37485833e464f0e6b32504054e` terminó SUCCESS. No se declara certificado: revisión CHAT y UAT funcional/visual de Javier siguen pendientes. No se ejecutaron pruebas ni builds locales por orden expresa. P01–P10 se preservan y no se reabren. `P12=NOT_AUTHORIZED`.

## Continuidad, respaldo y preservación

- Baseline local y remoto antes del cambio: rama `desarrollo`, `7cba8bc3c4766a31f32c55b2dd76b0476b3fb7d5`; `origin/desarrollo` coincidía en la lectura remota previa al commit.
- Handoff: P10 aceptado por CHAT; ANTIG en freeze/handoff y sin escritura concurrente.
- Respaldo previo existente: `database_custodia_local/Respaldos/Issue-66-Punto-11/issue66-p11-baseline-7cba8bc3.bundle`.
- SHA-256 verificado del respaldo: `AABEF1890961134FD48C43D290670AC0F08E184C24696368E0E7428761372037`.
- `git bundle verify` confirmó que contiene la historia completa y el ref de baseline. Recuperación: crear un checkout o ref desde el bundle; no aplicar reset/clean sobre el checkout de trabajo.
- El diff local ajeno `backend/RL.API/Features/MatricesRiesgos/MatricesRiesgosReportesController.cs` se mantuvo fuera del stage. Los artefactos no rastreados del propietario también permanecen sin stage. Sin cambios en ramas `main`, producción, formularios en borrador protegidos ni Oracle institucional.

## Política de autorización implementada

La política vinculante es la decisión GTIC #7854938316, aplicada junto con las decisiones y restricciones P02/P03 y la política de lectura de P05 #7779225353.

| Operación | Control efectivo | Resultado esperado |
|---|---|---|
| Acciones funcionales ordinarias del módulo Matrices | JWT autenticado, usuario activo y asignación actual del módulo 10; las operaciones de catálogo aceptan el módulo funcional 2 o 10 conforme a su contrato | El rol por sí solo no limita creación/edición ordinaria, revisión, versión, elementos, devolución, retiro y ciclo permitido por estado/integridad |
| Usuario sin el módulo requerido, incluso ADMINISTRADOR | `ModuloAuthorize` consulta la asignación actual en el almacenamiento de identidad en cada solicitud protegida | Denegado; un rol no sustituye la asignación de módulo |
| Aprobar/publicar fórmulas, funciones, parámetros, catálogos y formularios | ADMINISTRADOR más módulo efectivo; endpoints administrativos permanecen gobernados; `PublicationGate`, transiciones, dependencias y auditoría siguen aplicándose | Los demás roles no aprueban ni publican; no hay publicación directa por cambio de estado |
| Crear, revisar, aprobar o publicar recurso propio | Se conserva el flujo; no se exige que creador, revisor, aprobador y publicador sean actores distintos | Administrador puede completar el flujo sobre su recurso sin saltar estados; quedan auditoría y validaciones técnicas |
| Activar familia/recurso que expondría una versión publicada | La comprobación ocurre en backend/repository bajo bloqueo transaccional; restaurar una familia la deja inactiva | Un usuario no administrador no puede lograr publicación indirecta; activación solo es ordinaria si no hace disponible una versión publicada |
| Mis registros | `ModoRegistrador=PROPIOS`; el filtro de servidor reemplaza cualquier `registradorId` del cliente con `ClaimTypes.NameIdentifier` validado | Solo filas cuyo `EVA_USR_REGISTRO` corresponde al actor autenticado |
| Registrador específico | ID positivo obligatorio en modo `ESPECIFICO`; se aplica como filtro sobre el conjunto autorizado por módulo | El filtro no concede acceso fuera del alcance de lectura aprobado |
| Todos en alcance | Modo normalizado `TODOS_EN_ALCANCE`, bajo autorización viva del módulo 10 | Conjunto institucionalmente disponible definido en la decisión P05; nunca una ruta sin autenticación o módulo |

No se agregaron tablas ACL, permisos paralelos, módulos ni cambios de esquema. La política P05 aprobada autoriza lectura de todas las evaluaciones institucionalmente disponibles a usuarios activos con el módulo 10, independientemente del rol. Esto no concede administración ni acceso indiscriminado a evidencia sensible. El detalle/descarga de evidencia conserva sus rutas y controles existentes.

## Cambios verificados estáticamente

1. **Autorización viva:** controladores de matrices, familias, cálculo, proyección institucional, gestión, mitigación, monitoreo, reportes y formularios conservan `[Authorize]` y `[ModuloAuthorize(10)]` a nivel de controlador. `CatalogosController` exige autenticación y sus operaciones de catálogo exigen módulo 2 o 10. `ModuloAuthorize` comprueba usuario activo y asignaciones de módulos activos en el almacenamiento vigente por solicitud y falla cerrado ante error de lectura.
2. **Gobernanza:** se quitaron restricciones rígidas de rol en acciones ordinarias dentro del alcance aprobado. Permanecen los controles de ADMINISTRADOR para aprobación/publicación y recuperación legado protegida. Cambios de estado directos a `APPROVED`/`PUBLISHED` no permiten eludir el Publication Gate. La reactivación que expone recursos publicados se comprueba en transacción. Auditoría, concurrencia, precondiciones, hashes y dependencias existentes se conservaron.
3. **Identidad del registrador:** se añadió un filtro de acción acotado a los dos DTO de consulta. `PROPIOS` requiere sujeto JWT positivo y sobrescribe el ID presentado por el cliente; `ESPECIFICO` requiere ID positivo; entradas incompatibles o modos desconocidos responden 400; sujeto ausente para `PROPIOS` responde 401. La aplicación copia el modo a la consulta normalizada y la cláusula de repositorio filtra por `EVA_USR_REGISTRO` con bind `:registradorId` para lista/conteo de la consulta.
4. **Opciones del selector:** la proyección se limita a identificador y nombre; se retiraron correo y conteo de evaluaciones del DTO y de la consulta. No se incorporan atributos de AD ni secretos.
5. **Evidencias:** `EviRuta` queda excluida de serialización JSON y del tipo compartido de frontend; no se cambiaron los endpoints de descarga ni sus controles.
6. **Sesiones y respuestas tardías:** el componente de matrices asocia datos/solicitudes al actor y época de sesión, invalida selección, detalle, opciones y resultados cuando cambia la sesión o el servidor responde 401/403, y descarta respuestas tardías. El servicio conserva el contrato existente de sesión y expone la clave de época para escuchar cambios entre pestañas.
7. **Interfaz:** las acciones ordinarias se ofrecen a usuarios con módulo asignado; aprobación/publicación se muestra solo al administrador. No se reconstruyeron componentes ni se alteraron el diseño/iconos P06, los filtros, las exportaciones o los flujos P07/P08.

### Límites de revocación

La asignación de módulo y el estado activo del usuario se vuelven a consultar en cada petición protegida, por lo que su revocación/desactivación bloquea la siguiente petición con el JWT anterior. El rol se emite como claim del JWT y `[Authorize(Roles=...)]` evalúa esa fotografía hasta la renovación/expiración del token; P11 no cambió el protocolo de tokens ni introdujo una semántica transversal de revocación de rol. Por ello, una revocación del rol ADMINISTRADOR no se afirma como inmediata antes de la renovación/expiración. Este límite preexistente debe ser considerado por CHAT/Javier al revisar el alcance de la certificación; el acceso al módulo sí se valida en vivo.

## Contratos y riesgos de compatibilidad revisados

- Contratos aditivos para `ModoRegistrador` en `ConsultaEvaluacionPaginadaDto` y `ConsultaEvaluacionesConsolidadasDto`; los clientes anteriores se normalizan a los modos heredados sin convertir un ID inválido en una autorización.
- `ICalculoConfiguracionService`, `ICalculoConfiguracionRepository` y sus implementaciones mantienen firmas alineadas al transportar el indicador administrativo actual hacia las transiciones de estado; `IFamiliasFormularioLifecycleRepository` y sus llamadas mantienen la nueva decisión de activación protegida.
- Las opciones de registrador eliminan únicamente `email`/`totalEvaluaciones`; búsqueda y elementos del resultado no se reconstruyen. `EviRuta` se retira del contrato serializado para evitar exponer rutas de disco.
- La consulta Oracle usa binds nombrados no reservados (`registradorId`, `familiaId`, `versionId` y otros nombres existentes). No se introdujo DDL/DML. La lectura estática de cambios/fixtures y el `git diff --check` no reportaron espacios conflictivos; no se verificaron constraints ni ejecución Oracle por la prohibición de probar localmente.
- P10 y proyección histórica de ancestros EVA/evidencias permanecen como estaban. Las consultas directas de controles, mitigación, actividades y monitoreo conservan el control de módulo del controlador; no se extendió el alcance de exportaciones. El controlador de reportes modificado localmente por ANTIG quedó sin stage y sin commit.

## Matriz de verificación P11

| Escenario | Evidencia automatizada preparada/reutilizada | Criterio | Estado en esta intervención |
|---|---|---|---|
| Administrador, Supervisor y Analista con módulo funcional; sin módulo, incluido Administrador | `CatalogosAuthorizationIntegrationTests`, `CalculoConfiguracionAuthorizationIntegrationTests`, `MatricesRiesgosAuthorizationContractTests`, `MatricesRiesgosFamiliasControllerSecurityTests` | Acciones ordinarias con módulo; rechazo sin módulo; aprobación/publicación solo ADMINISTRADOR | Aserciones ajustadas; **CI pendiente**, no ejecutadas localmente |
| Admin puede completar revisión/aprobación de recursos propios; no admins no aprueban/publican | `CalculoConfiguracionPublicationOracleIntegrationTests`, `CalculoConfiguracionContractTests`, `CalculoConfiguracionAuthorizationIntegrationTests`, prueba de interfaz en `configuracion-calculo.component.spec.ts` | Se conserva flujo, auditoría y Publication Gate; rechazos no mutan estado | Preparadas/reutilizadas; **CI pendiente** |
| Revocación de módulo, usuario inactivo y módulos desactivados | `ModuloAuthorizeAttribute` y pruebas de autorización de identidad/matrices ya existentes | Petición siguiente falla cerrado (401/403/503 según caso); no se basa en claim obsoleto de módulo | Reutilizadas; **CI pendiente** |
| PROPIOS, ESPECIFICO, TODOS_EN_ALCANCE, IDs manipulados, sujeto ausente y modo inválido | Nueva `P11AuthenticatedRegistrarScopeTests` y pruebas de normalizador | Sujeto JWT prevalece; modos/IDs inválidos fallan antes de ejecutar acción | Añadidas; **CI pendiente** |
| Lista, conteo, paginación, opciones y selector sin correo/conteos | Pruebas P05 existentes, `MatricesRiesgosAuthorizationContractTests`, DTO y query revisados | Mismo conjunto autorizado por módulo; no exponer atributos de selector | Revisadas estáticamente; **CI pendiente** |
| Evidencia/download, identificadores homónimos, detalle/versiones, controles/mitigación/monitoreo | Suites de proyección/integridad P09/P10 y contratos existentes; rutas inspeccionadas | Ancestro y controles existentes; no rutas físicas ni expansión de scope | Sin repetición; **sin ejecución** por instrucción |
| Cambio de usuario/sesión, pestaña secundaria, respuesta tardía, cache/detalle | Specs de `MatricesRiesgosComponent`, servicio y `SessionScopeService` actualizadas | No retener ni renderizar respuesta de una sesión invalidada | Preparadas; **CI pendiente** |
| Exportaciones preexistentes | Controlador local de ANTIG preservado fuera del stage; controlador de reportes ya protegido por JWT+módulo 10 | Sin alteraciones de formato, endpoint ni permisos | No modificadas; no se ejecutaron exportaciones |
| Operaciones de formulario/catálogo/cálculo y estado histórico | Contratos de autorización, lifecycle y pruebas Oracle de publicación actualizadas | No saltar estados; no publicación indirecta; históricos/dependencias protegidos | Revisión de código; **Oracle/CI pendientes** |

**Pruebas/build/lint locales:** ninguno ejecutado por orden expresa de Javier.

**Checks locales permitidos:** `git diff --check`/`git diff --cached --check` sin errores; verificación del bundle.

**Oracle institucional:** sin conexión, DDL o DML.
**GitHub Actions, seguridad y regresión CI:** deben comprobarse sobre el SHA final tras el único push; todavía no se atribuye resultado.

## Archivos de código del commit fuente

El commit `bfb5252d` contiene los 52 archivos listados a continuación; ningún workflow, script SQL, migración o archivo de exportación se incluyó.

```text
backend/RL.API.Tests/Features/Catalogos/CatalogosAuthorizationIntegrationTests.cs
backend/RL.API.Tests/Features/Catalogos/CatalogosModuleTests.cs
backend/RL.API.Tests/Features/MatricesRiesgos/CalculoConfiguracionAuthorizationIntegrationTests.cs
backend/RL.API.Tests/Features/MatricesRiesgos/CalculoConfiguracionContractTests.cs
backend/RL.API.Tests/Features/MatricesRiesgos/CalculoConfiguracionPublicationOracleIntegrationTests.cs
backend/RL.API.Tests/Features/MatricesRiesgos/FamiliasFormularioLifecycleServiceAdditionalTests.cs
backend/RL.API.Tests/Features/MatricesRiesgos/MatricesRiesgosAuthorizationContractTests.cs
backend/RL.API.Tests/Features/MatricesRiesgos/MatricesRiesgosFamiliasControllerSecurityTests.cs
backend/RL.API.Tests/Features/MatricesRiesgos/MatricesRiesgosFamiliasEndpointAuditTests.cs
backend/RL.API.Tests/Features/MatricesRiesgos/MatricesRiesgosFamiliasF65Fam1Tests.cs
backend/RL.API.Tests/Features/MatricesRiesgos/P11AuthenticatedRegistrarScopeTests.cs
backend/RL.API/Core/Security/AuthenticatedRegistrarScopeActionFilter.cs
backend/RL.API/Features/Catalogos/CatalogosController.cs
backend/RL.API/Features/Catalogos/Persistence/CatalogoRepository.cs
backend/RL.API/Features/MatricesRiesgos/Application/CalculoConfiguracionService.cs
backend/RL.API/Features/MatricesRiesgos/Application/FamiliasFormularioLifecycleService.cs
backend/RL.API/Features/MatricesRiesgos/Application/ICalculoConfiguracionService.cs
backend/RL.API/Features/MatricesRiesgos/Application/MatricesRiesgosAppService.cs
backend/RL.API/Features/MatricesRiesgos/CalculoConfiguracionController.cs
backend/RL.API/Features/MatricesRiesgos/Contracts/Configuracion/CalculoConfiguracionDtos.cs
backend/RL.API/Features/MatricesRiesgos/Contracts/Evaluaciones/ConsultaEvaluacionPaginadaDto.cs
backend/RL.API/Features/MatricesRiesgos/Contracts/Evaluaciones/ConsultaEvaluacionesConsolidadasDto.cs
backend/RL.API/Features/MatricesRiesgos/Contracts/Evaluaciones/EvaluacionesConsolidadasPaginadasDto.cs
backend/RL.API/Features/MatricesRiesgos/Contracts/Evidencias/EvidenciaDtos.cs
backend/RL.API/Features/MatricesRiesgos/Domain/ConsultaEvaluacionesConsolidadasNormalizer.cs
backend/RL.API/Features/MatricesRiesgos/FamiliasFormularioLifecycleController.cs
backend/RL.API/Features/MatricesRiesgos/MatricesRiesgosController.cs
backend/RL.API/Features/MatricesRiesgos/Persistence/CalculoConfiguracionRepository.cs
backend/RL.API/Features/MatricesRiesgos/Persistence/FamiliasFormularioLifecycleRepository.cs
backend/RL.API/Features/MatricesRiesgos/Persistence/ICalculoConfiguracionRepository.cs
backend/RL.API/Features/MatricesRiesgos/Persistence/IFamiliasFormularioLifecycleRepository.cs
backend/RL.API/Features/MatricesRiesgos/Persistence/MatricesRiesgosRepository.cs
backend/RL.API/Program.cs
frontend/rl-app/src/app/core/auth/session-scope.service.ts
frontend/rl-app/src/app/features/admin/matrices-riesgos/components/familia-detalle-modal/familia-detalle-modal.component.html
frontend/rl-app/src/app/features/admin/matrices-riesgos/components/familia-detalle-modal/familia-detalle-modal.component.ts
frontend/rl-app/src/app/features/admin/matrices-riesgos/components/familia-editar-modal/familia-editar-modal.component.html
frontend/rl-app/src/app/features/admin/matrices-riesgos/components/familia-editar-modal/familia-editar-modal.component.spec.ts
frontend/rl-app/src/app/features/admin/matrices-riesgos/components/familia-editar-modal/familia-editar-modal.component.ts
frontend/rl-app/src/app/features/admin/matrices-riesgos/components/form-builder/form-builder.component.html
frontend/rl-app/src/app/features/admin/matrices-riesgos/components/form-builder/form-builder.component.ts
frontend/rl-app/src/app/features/admin/matrices-riesgos/data-access/matrices-riesgos.service.spec.ts
frontend/rl-app/src/app/features/admin/matrices-riesgos/data-access/matrices-riesgos.service.ts
frontend/rl-app/src/app/features/admin/matrices-riesgos/models/matrices-riesgos.models.ts
frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/configuracion-calculo/configuracion-calculo.component.html
frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/configuracion-calculo/configuracion-calculo.component.spec.ts
frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/configuracion-calculo/configuracion-calculo.component.ts
frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.evaluaciones-multifamilia.spec.ts
frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.html
frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.p06-consolidado.spec.ts
frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.ts
frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.ui-form5-lifecycle.spec.ts
```

## Registro de evidencia

```text
PROJECT=RIESGO_LAVADO
ISSUE=66
POINT=P11
BASE_SHA=6f18f8f9dd600a2769913187a0c41a41bfcca824
SOURCE_CODE_SHA=ca41f6e739aceb9d5adf3fa65ed7c223dceab930
EVIDENCE_COMMIT_SHA=PENDING_PUSH
EVIDENCE_SHA256=SEE_ADJACENT_SIDECAR
GITHUB_EVIDENCE_INDEX_URL=PENDING_SINGLE_PUSH
GITHUB_REMOTE_VERIFIED=PENDING_FINAL_PUSH_VERIFICATION
QUALITY_GATE=PENDING_CI_AFTER_VALIDATOR_REPAIR
SECURITY_SCAN=PENDING_CI
LOCAL_TESTS=NOT_RUN_BY_OWNER_ORDER
DATABASE_CHANGES=NONE
P11=READY_FOR_INDEPENDENT_REVIEW_AND_CI
OWNER_UAT=PENDING
CHAT_REVIEW=PENDING
P11_CERTIFIED=NO
P12=NOT_AUTHORIZED
```

## Addendum R2 — corrección del validador y ciclo de vigencia (2026-12-18)

### Continuidad y respaldo

- Rama `desarrollo`; HEAD local/remoto al iniciar esta continuación: `6f18f8f9dd600a2769913187a0c41a41bfcca824`. El código P11 anterior `bfb5252d295d52d53ec03092bbdc855454d9f025` es ancestro del SHA fuente actual.
- ANTIG permanece en freeze/handoff; no se observó actividad concurrente. El diff ajeno y los artefactos no rastreados permanecieron fuera del stage.
- El bundle completo de la línea base P11 se volvió a identificar por contenido: SHA-256 `AABEF1890961134FD48C43D290670AC0F08E184C24696368E0E7428761372037`; el archivo original ya había pasado `git bundle verify`. No se modificó ni sustituyó.

### Causa y corrección

- El Gate previo [50422090980](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50422090980) falló únicamente en `Validate dynamic matrices, authorization and Phase 13 UAT contract`; el job de alcance terminó SUCCESS. El validador esperaba el conteo anterior de 12 atributos administrativos, aunque el código tenía tres. La expectativa estática era obsoleta respecto a la política aprobada #7854938316.
- El cambio actual actualiza la matriz de autorización y el validador para exigir rol administrativo solo en la recuperación legacy protegida y en publicación de formularios, y para conservar autorización/auditoría de las acciones ordinarias. La suite de transición cubre Analista, Supervisor y Administrador con módulo 10 para estados ordinarios y deniega a no administradores aprobación/publicación directa.
- Durante la revisión se confirmó una brecha funcional real distinta del fallo del Gate: el atributo ADMINISTRADOR envolvía tanto la desactivación como la reactivación de una versión publicada. Ahora la ruta permite retirar vigencia al usuario autorizado por módulo, pero deniega `vigente=true` a no administradores. Se mantienen `[Authorize]`, `[ModuloAuthorize(10)]`, `[AuditRequired]`, validación `PUBLISHED`, hash, dependencias, restricciones de familia predeterminada y bloqueo transaccional. No se añadió una ruta de publicación alternativa.
- La interfaz muestra y permite al usuario del módulo retirar vigencia. Reactivar una versión histórica queda disponible solo al administrador. La prueba de interfaz cubre ambos sentidos.

### Archivos del delta R2

```text
backend/RL.API/Features/MatricesRiesgos/MatricesRiesgosController.cs
backend/RL.API.Tests/Features/MatricesRiesgos/CalculoConfiguracionAuthorizationIntegrationTests.cs
backend/RL.API.Tests/Features/MatricesRiesgos/FamiliaPredeterminadaCoreTests.cs
backend/RL.API.Tests/Features/MatricesRiesgos/MatricesRiesgosAuthorizationContractTests.cs
backend/RL.API.Tests/Features/MatricesRiesgos/MatricesRiesgosControllersContractTests.cs
backend/RL.API.Tests/Features/MatricesRiesgos/MatricesRiesgosFamiliasEndpointAuditTests.cs
backend/RL.API.Tests/Features/MatricesRiesgos/MatricesRiesgosFamiliasExistingEndpointsSecurityTests.cs
backend/RL.API.Tests/Features/MatricesRiesgos/MatricesRiesgosPhase07BackendCoverageTests.cs
backend/RL.API.Tests/Features/MatricesRiesgos/MatricesRiesgosPhase13UatContractTests.cs
frontend/rl-app/src/app/features/admin/matrices-riesgos/components/familia-detalle-modal/familia-detalle-modal.component.html
frontend/rl-app/src/app/features/admin/matrices-riesgos/components/familia-detalle-modal/familia-detalle-modal.component.spec.ts
frontend/rl-app/src/app/features/admin/matrices-riesgos/components/familia-detalle-modal/familia-detalle-modal.component.ts
frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.ts
frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.ui-form5-lifecycle.spec.ts
scripts/validation/validate_matrices_authorization_contract.ps1
```

### Verificación y límites

- `git diff --check` y `git diff --cached --check`: PASS. Revisión estática focal de ruta, atributos, identidad, contratos de prueba y diff: completada.
- **No ejecutado localmente:** pruebas, compilación, lint, Docker, Oracle XE, Playwright, solicitudes HTTP institucionales o modificaciones de base de datos, por orden expresa.
- Las pruebas añadidas son cobertura preparada para CI, no resultados ejecutados. Los datos de `CatalogosAuthorizationIntegrationTests` son stubs. El endpoint `GET /api/catalogos/matrices/biblioteca/administracion` se verificó en código con `[Authorize]` y `[ModuloAuthorize(2,10)]`; el frontend trata 403/errores de disponibilidad como fallo y solo hace fallback de lectura para el conflicto explícito `BasePersisted`. **La disponibilidad y respuesta física de la biblioteca en el entorno UAT quedan NO VERIFICADAS** sin una ejecución autorizada contra ese entorno; no se afirma que su aviso desapareció ni se propuso DDL.
- La revocación efectiva de usuario/módulo continúa comprobándose en cada solicitud protegida. No se cambió el protocolo JWT ni se amplió la revocación de roles de una sesión ya emitida.
- SHA de código: `6a8fa72432a1f8ce0d255baa753f30e6a5c37a03`. Gate del SHA corregido, resultado del escaneo y revisión independiente CHAT pendientes de verificación remota; pruebas visuales/funcionales y aceptación de Javier pendientes.
- `P11=READY_FOR_INDEPENDENT_REVIEW`; `P11_CERTIFIED=NO`; `P12=NOT_AUTHORIZED`.

## Cierre técnico R2 — antes de CI (2026-12-18, America/Tegucigalpa)

- **Fuente candidata:** `6a8fa72432a1f8ce0d255baa753f30e6a5c37a03`; delta limitado a 15 rutas P11 sobre base remota `6f18f8f9dd600a2769913187a0c41a41bfcca824`.
- **Inspección estática completada:** cambio del controller y guardas UI; atributos de autenticación/módulo/auditoría; métodos/DTO usados por tests; diferencias de contratos y de validador; diff completo del commit. `git show --check HEAD` PASS. Ningún DDL, SQL, workflow, migración ni archivo de exportación forma parte del commit.
- **Tests afectados añadidos/ajustados:** transición de estado de fórmula/función/parámetro con actores de módulo, retiro/reactivación de vigencia, contratos de autorización/auditoría y visibilidad UI. Los tests están pendientes de ejecución por GitHub Actions. No se cambió la infraestructura de CI ni se eliminaron aserciones funcionales.
- **No ejecutado:** cualquier test, build, lint, instalación, Docker, Oracle XE, Playwright o solicitud a la API/Oracle institucional, conforme a la orden P11. Tampoco hubo escrituras de base de datos.
- **Estado remoto previo al push:** `origin/desarrollo=6f18f8f9dd600a2769913187a0c41a41bfcca824`; los commits P11 candidatos aún no estaban publicados al crear esta nota. Gate y escaneo de seguridad del SHA candidato: PENDIENTES.
- **Límite:** disponibilidad material de la biblioteca de catálogos en UAT, revisión independiente de CHAT y aceptación funcional de Javier continúan pendientes. Este expediente no cierra P11 ni autoriza P12.

## Addendum R3 — referencia de contrato P13 alineada (2026-12-18)

- Gate examinado: [Quality Gates 50427368874](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50427368874), tip 1a8eca436e548922e3a81c09e7b789fcc90359bc, terminó FAILURE. Detect CI scope and validate control files fue SUCCESS; el job integral falló en Validate dynamic matrices, authorization and Phase 13 UAT contract.
- Causa exacta del único paso fallido: validate_matrices_phase13_uat_contract.ps1 todavía requería el token Plantillas_SiguenRestringidasAlAdministradorInstitucional, que fue sustituido al actualizar correctamente el contrato a Plantillas_OperacionesOrdinariasUsanAutorizacionDelModulo más Plantillas_PublicacionSigueRestringidaAlAdministradorInstitucional. El log de CI identifica literalmente el nombre faltante; ambos nombres nuevos existen en la suite.
- Corrección mínima: solo se cambió scripts/validation/validate_matrices_phase13_uat_contract.ps1 para validar ambas pruebas, conservando el chequeo de gestión ordinaria por módulo y la protección de publicación por ADMINISTRADOR. No se cambiaron tests, producto, aserciones, seguridad ni workflows.
- Verificación local permitida: revisión estática de nombres entre validador y pruebas, y git diff --check PASS. No se ejecutó el validador ni pruebas/build localmente por orden expresa.
- Nuevo SHA candidato: ca41f6e739aceb9d5adf3fa65ed7c223dceab930. Requiere publicación y CI nuevo; no se reintentó el SHA rojo 1a8eca43.
- Estado: el Gate del candidato corregido sigue pendiente. P11 no certificado; UAT Javier, revisión CHAT y disponibilidad física de la biblioteca en UAT siguen pendientes. P12=NOT_AUTHORIZED.

## Addendum R4 — contrato del test de dependencias alineado a la autorización por módulo (2026-12-18)

- **Gate revisado:** [Quality Gates 50428104371](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50428104371), tip `d9df40072f010c2ec96dc0e3351ee5c4c928c1a4`, terminó FAILURE. El job de detección/validación de alcance fue SUCCESS. El único fallo reportado por el job integral fue `EndToEndLevel5GovernancePublicationRetryTransitiveAndRollbackOnDisposableXe`, línea 200 del test: `Expected Forbidden; Actual OK`. No hubo evidencia de una falla ORA en ese test.
- **Causa confirmada en el fixture y el endpoint:** `Issue65CurrentAuthorizationStore.GetCurrentAsync` entrega al conjunto de usuarios sintéticos `1001–1005` un snapshot activo con módulo 10. El usuario `1005` usa rol `Analista`. `GET /recursos/dependencias-publicables` hereda `[Authorize]` y `[ModuloAuthorize(10)]`, sin requisito de rol; por ello `200 OK` es el contrato. La ruta `POST /recursos/{tipo}/{versionId}/publicar` conserva `[Authorize(Roles = ADMINISTRADOR)]` y auditoría. La expectativa 403 para GET era obsoleta y contradecía el permiso efectivo por módulo.
- **Corrección mínima:** commit de prueba `62b7745eaef8254091935c859724e07e329c9dd6`. Solo se actualizó `CalculoConfiguracionPublicationOracleIntegrationTests.cs`: el Analista ahora debe obtener 200 y una proyección idéntica a la del Administrador (tipo, código, ID/versión, hash, revisión de catálogo y runtime hash); un intento HTTP directo de publicación debe devolver 403. No se modificó código de producto, recursos, datos, consultas, workflows o controles.
- **Verificación de esta intervención:** fixture, atributos de autorización, DTO, diff y salida del Gate inspeccionados; `git diff --check` PASS. No se ejecutaron tests/build/lint ni entornos locales por orden del propietario. La nueva aserción de integración Oracle XE queda pendiente de CI.
- **SHA fuente y expediente:** `62b7745eaef8254091935c859724e07e329c9dd6`. El commit de evidencia y el índice GitHub se completan tras el push documental final. Gate y Security Scan del nuevo SHA aún pendientes.
- **Estado:** P11 no certificado; revisión independiente CHAT y UAT/aceptación Javier pendientes. P12=NOT_AUTHORIZED.

## Addendum R5 — expectativa de publicación sin separación de actores (2026-12-18)

- **Gate revisado:** [Quality Gates 50429696799](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50429696799), tip `fd1b1afb417893a4f4d6b522017bd9c0fdd07b61`, terminó FAILURE en la misma prueba Oracle XE, línea 342: esperaba `400 BadRequest` al publicar IF con el administrador `1003` que la aprobó y obtuvo `200 OK`.
- **Causa confirmada:** la evidencia R4 pasó los checks añadidos para lectura por módulo (Analista `1005` obtiene la misma proyección autorizada que Administrador) y denegación de publicación directa al Analista (`403`). El fallo siguiente corresponde a una expectativa previa contraria a la decisión GTIC aprobada y a la matriz de este expediente: el administrador aprobador `1003` sí puede publicar el recurso por el flujo normal; no se exige separación de actores.
- **Corrección mínima:** commit de prueba `3d74abc3387edca26b848bb583118972a16fa355`, misma suite Oracle XE. Se afirma `200` para la publicación gobernada por el aprobador y `409` cuando otro administrador intenta reclamarla con actor/motivo distinto, preservando el contrato de reintento idempotente. No se cambió la implementación de publicación, `PublicationGate`, workflow, autorización, recursos, SQL, esquema ni datos.
- **Revisión estática:** el barrido de expectativas de separación/autopublicación en tests backend no encontró otro caso contradictorio; `git diff --check` PASS. No se ejecutaron tests/build localmente por orden expresa. Integración Oracle XE y Gate del SHA actualizado pendientes de CI.
- **Estado:** P11 no certificado. P12=NOT_AUTHORIZED; UAT de Javier y revisión independiente de CHAT pendientes.

## Addendum R6 — fixtures de ciclo de vida y contexto de tabla alineados a P11 (2026-12-18)

### Resultado del Gate del SHA final

- **SOURCE_CODE_SHA:** `5c089ab0aa40bb37485833e464f0e6b32504054e`, publicado en `origin/desarrollo`.
- **Quality Gates:** [run 50443510423](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50443510423), run 2972, conclusión **SUCCESS** en el SHA fuente. El push del expediente [run 50446075093](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50446075093), run 2973, también terminó **SUCCESS** en el commit de evidencia `746882b1a296de82e4f589fce2aa469ee0c1a449`; ambos jobs integrales de validadores, analizadores, build, pruebas, cobertura, E2E y contenedores pasaron.
- **Resultados registrados:** en ambas ejecuciones: backend `1690 passed, 19 skipped, 0 failed, 1709 total`; Angular/Vitest `1323 passed, 114 archivos, 0 failed`; `SECURITY_AUDIT=PASS_FULL_TREE`. En los logs del run 2973, la prueba de navegador Block 7/9 en Oracle XE descartable pasó (1 de 1 y 5 de 5 en el selector, además de la ejecución real de 1 prueba). Los pasos de integración Oracle XE, proyección/paridad física y publicación/cálculo del workflow concluyeron dentro de jobs exitosos. Es evidencia de CI desechable, no de ejecución local ni de Oracle institucional.
- **Historial correctivo:** el Gate `50436043676` identificó expectativas E2E incompatibles con la autorización ordinaria por módulo. `50439023569` pasó E2E pero detectó cinco fixtures unitarios obsoletos. `50441573909` dejó un fallo de UI porque la prueba buscaba la tabla principal sin haber renderizado esa vista (1322/1323 Angular). Se ajustaron fixtures y contexto de vista sin reducir aserciones de seguridad ni cambiar producto.

### Delta final revisado

- `5169b54ec878f4d79ec72a6eb51b25d4aacca7b2`: fixtures E2E acordes a acceso ordinario por módulo y precondiciones de transición de ciclo de vida.
- `3ec8e5dff53413ba41e8d15ecc510b76fd180e18`: datos de prueba acordes a las reglas de activación/desactivación de familias y a la autorización modular.
- `5c089ab0aa40bb37485833e464f0e6b32504054e`: el spec cambia explícitamente a la vista principal antes de consultar sus filas y valida que ambas filas estén renderizadas. La causa era contexto de renderizado incompleto del test, no regresión productiva.
- Archivos de prueba de los commits correctivos: `frontend/rl-app/e2e/matrices-authorization.spec.ts`, `frontend/rl-app/e2e/matrices-familias-detalle.spec.ts`, `frontend/rl-app/src/app/features/admin/matrices-riesgos/components/familia-detalle-modal/familia-detalle-modal.component.spec.ts`, `frontend/rl-app/src/app/features/admin/matrices-riesgos/components/familia-editar-modal/familia-editar-modal.component.spec.ts` y `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.familias.spec.ts`. No se modificaron controladores, API, JWT, autorización productiva, SQL, tablas, datos, workflows o exportaciones.

### Preservación, pruebas y límites

- El bundle de respaldo P11 sigue preservado y verificado: `database_custodia_local/Respaldos/Issue-66-Punto-11/issue66-p11-baseline-7cba8bc3.bundle`; SHA-256 `AABEF1890961134FD48C43D290670AC0F08E184C24696368E0E7428761372037`.
- No se ejecutaron tests, compilación, lint, instalaciones, Docker, Playwright ni Oracle XE localmente, conforme a la orden. CI usó entornos desechables; no se realizaron escrituras en Oracle institucional.
- Los archivos no rastreados del propietario permanecieron fuera del stage. No se modificó `main`, producción, formularios en borrador, históricos, recursos de cálculo ni P01–P10.
- Evidencia primaria: conclusiones/logs de los runs enlazados; el commit documental `746882b1a296de82e4f589fce2aa469ee0c1a449` fue publicado y `git ls-remote origin refs/heads/desarrollo` coincidió con ese SHA. URL inmutable del expediente: https://github.com/jmejia31/RIESGO_LAVADO/blob/746882b1a296de82e4f589fce2aa469ee0c1a449/docs/certificaciones/ISSUE-66-P11-SEGURIDAD-MULTIUSUARIO-2026-12-18.md. El commit siguiente actualiza este índice y su sidecar.
- `GITHUB_EVIDENCE_INDEX_URL=https://github.com/jmejia31/RIESGO_LAVADO/blob/746882b1a296de82e4f589fce2aa469ee0c1a449/docs/certificaciones/ISSUE-66-P11-SEGURIDAD-MULTIUSUARIO-2026-12-18.md`; `GITHUB_REMOTE_VERIFIED=YES (git ls-remote coincidió con EVIDENCE_COMMIT_SHA)`; `SECURITY_SCAN=PASS_FULL_TREE (auditoría npm completa reportada por Quality Gates)`; `REVIEW_READY=YES_FOR_CHAT_AND_OWNER_UAT`; `P11=READY_FOR_INDEPENDENT_REVIEW_AND_OWNER_UAT`; `P11_CERTIFIED=NO`; `P12=NOT_AUTHORIZED`.

## Addendum R7 — envío de borradores de catálogo por autorización de módulo

**Fecha:** 2026-12-18 23:36 -06:00. **Orden vigente:** [decisión GTIC #7854938316](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-7854938316). **Intervención:** P11 exclusivamente.

### Causa raíz y cambios

- `git blame` identifica `46ed9bb4d6cf450f2d778be0c5b2ebb0a2da19c3` (`fix(matrices): restore governed catalog snapshots`, 2026-12-03) como origen del filtro `CAT_CREADOR_ID` en `CatalogoRepository.EnviarARevisionAsync`. Además de la autorización vigente `[ModuloAuthorize(2, 10)]` del endpoint, el repositorio rechazaba el envío a revisión si el actor no era el creador del borrador. Ese veto de propiedad era incoherente con la gestión compartida del catálogo por módulo y no era un control de aprobación/publicación.
- `6f5c4887200893f4e8b9f7b2119741a84c67a059` elimina únicamente esa condición. El flujo conserva la lectura `FOR UPDATE`, disponibilidad del esquema gobernado, estado `DRAFT`, requisito de opciones activas, transacción y auditoría del actor que envía. El permiso continúa viniendo del controlador autenticado y su lectura actual de módulos; no se agregó una vía directa al repositorio ni un permiso paralelo.
- Se añadió `ReviewSubmission_UsesLockedStateAndModuleAuthorizationWithoutCreatorOnlyGate` a `CatalogApprovalRevisionContractTests.cs`. Además, `CalculoConfiguracionPublicationOracleIntegrationTests.EndToEndLevel5GovernancePublicationRetryTransitiveAndRollbackOnDisposableXe` ahora envía la v2 de un catálogo creado por el usuario sintético 1001 a revisión con ANALISTA 1005, cuyo snapshot de prueba tiene módulo 10 activo; verifica HTTP 200, estado `IN_REVIEW` y que `CAT_CREADOR_ID` sigue en 1001 antes de aprobarlo como ADMINISTRADOR. El flujo previo de v1 conserva creación, revisión y aprobación por una misma administradora. Es cobertura Oracle XE desechable para GitHub Actions; no se ejecutó localmente.

### Interpretación de los 403 reportados en configuración de cálculo

- `CalculoConfiguracionController` lleva `[Authorize]` y `[ModuloAuthorize(10)]`. Para las tres rutas `*-versiones/{id}/estado`, la regla de rol niega a no administradores solamente los estados `APPROVED` y `PUBLISHED`; el envío a `IN_REVIEW` y la devolución a `DRAFT` pasan al servicio. La publicación directa sigue bloqueada por `PublicationGate`.
- `ModuloAuthorize` consulta el usuario activo y sus módulos activos actuales en cada solicitud. La denegación por falta de módulo no se sustituye por una excepción de rol.
- La prueba HTTP `VersionTransitions_UseModuleForOrdinaryStatesAndReserveApprovalAndPublicationForAdmin` cubre los tres endpoints: `IN_REVIEW`/`DRAFT` responden 200 para los tres roles con módulo 10; aprobación/publicación directa responden 403 para ANALISTA/SUPERVISOR y no se publica por ruta directa. Esta cobertura ya estaba incluida en el Gate exitoso de la entrega R6; no se repitió localmente.
- El reporte UAT no contiene el body del PATCH ni una captura de la asignación efectiva vigente de esos usuarios. Por ello, el branch exacto de los 403 históricos queda **NO VERIFICADO**: con payload de aprobación la denegación es intencional; para `IN_REVIEW` con módulo 10 efectivamente asignado el código no aplica un veto por rol y la denegación sería por la autorización viva de módulo u otra respuesta del entorno. No se cambió la política ni se afirmó reproducir esas solicitudes.

### Catálogos: activación y disponibilidad

- `POST /api/catalogos/matrices/{id}/activar` permanece reservado a ADMINISTRADOR porque el repositorio solo permite reactivar catálogos `APPROVED`/`LEGACY_REVIEW` y el cambio de `CAT_ACTIVO` vuelve disponible un recurso ya aprobado; permitirlo como operación ordinaria sería una ruta indirecta de publicación. Retiro, desactivación, edición de borradores, elementos, versionado, envío y devolución mantienen las reglas por módulo, estado, integridad y dependencias.
- La disponibilidad física del workflow de biblioteca en el Oracle del entorno UAT sigue **NO VERIFICADA**. El endpoint calcula las capacidades a partir del esquema observado; los cambios de gobernanza fallan cerrados si el esquema requerido no está disponible. No se ejecutó DDL/DML ni se infirió disponibilidad institucional a partir de CI/Oracle XE.

### Validación, evidencia y estado

- **SOURCE_CODE_SHA:** `a311b8cbea3541eb660d081e427bc105d0317a80` (corrección y regresiones).
- **Cambios de código/pruebas:** `backend/RL.API/Features/Catalogos/Persistence/CatalogoRepository.cs`; `backend/RL.API.Tests/Features/Catalogos/CatalogApprovalRevisionContractTests.cs`; `backend/RL.API.Tests/Features/MatricesRiesgos/CalculoConfiguracionPublicationOracleIntegrationTests.cs`.
- **Validación de esta intervención:** diff revisado y `git diff --check` PASS. No se ejecutaron pruebas, builds, Oracle XE local, Docker ni Playwright, conforme a la orden.
- Quality Gates [50452050802](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50452050802) terminó **SUCCESS** para `2e54112017e2be213e7128f0beaeacde4b235d52`. El método `EndToEndLevel5GovernancePublicationRetryTransitiveAndRollbackOnDisposableXe`, que incluye la regresión ANALISTA 1005 con módulo 10, pasó en Oracle XE descartable en 43 s. Los jobs de validación, análisis, build, pruebas, cobertura, contenedores, seguridad y Oracle XE terminaron SUCCESS; `SECURITY_AUDIT=PASS_FULL_TREE`. El run anterior `50448354971` sobre `3e2d25ef` no se contabiliza para R7.
- El bundle de continuidad P11 existente mantiene el SHA-256 `AABEF1890961134FD48C43D290670AC0F08E184C24696368E0E7428761372037`; su verificación de integridad y recuperabilidad fue ejecutada en la intervención inicial P11, no repetida ahora.
- **Estado:** `P11=READY_FOR_INDEPENDENT_REVIEW_AND_OWNER_UAT`; `P11_CERTIFIED=NO`; revisión CHAT y UAT funcional/visual de Javier pendientes; `P12=NOT_AUTHORIZED`.
