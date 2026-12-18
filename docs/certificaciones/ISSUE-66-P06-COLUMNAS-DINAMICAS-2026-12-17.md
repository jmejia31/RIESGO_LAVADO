# Issue #66 — P06: columnas dinámicas de Evaluaciones

**Fecha:** 2026-12-17, America/Tegucigalpa
**Responsable:** COD
**Punto:** corrección focal de la pestaña **Evaluaciones**
**Estado:** `READY_FOR_OWNER_UAT`
**P06:** permanece abierto; no se certifica ni cierra.

## Identidad de la entrega

- `BRANCH=desarrollo`
- `BASE_SHA=8c7f68ba80c03127130e7c98e947727981ab3713`
- `SOURCE_CODE_SHA=7d3513bc18b41a647cfcab240d800f4d7cddd399`
- `EVIDENCE_COMMIT_SHA=decd62e2418e777606659d95876d5e7348382fe5` (primer commit que publica este expediente)
- `GITHUB_EVIDENCE_INDEX_URL=https://github.com/jmejia31/RIESGO_LAVADO/blob/decd62e2418e777606659d95876d5e7348382fe5/docs/certificaciones/ISSUE-66-P06-COLUMNAS-DINAMICAS-2026-12-17.md`
- `REMOTE_PUSH=pendiente al generar este expediente`
- `QUALITY_GATE=pendiente para el SHA publicado`

## Causa y corrección

La tabla operativa renderizaba VRI, VRR y nivel residual sin comprobar el contrato de la versión. Además, el encabezado y el cuerpo de una tabla vacía permanecían visibles.

El backend ahora incluye en las opciones de cada versión un indicador aditivo derivado de su `VER_JSON`, de las vinculaciones gobernadas de esa versión y del clasificador existente `EvaluationCalculationContractClassifier`. No se infiere por nombre de familia. La UI muestra los tres indicadores solo para una versión exacta cuyo contrato se clasifica como `InstitucionalLegacy`; en alcance de familia requiere que todas las versiones que tienen evaluaciones compartan esa clasificación. Las consultas multifamilia, versiones incompatibles y contratos ausentes usan columnas comunes. No se generan columnas desde los campos del formulario.

La tabla y la paginación aparecen solo con filas. La ausencia de formulario publicado se muestra únicamente después de cargar opciones autorizadas y constatar que la familia no tiene versión publicada ni evaluaciones históricas; una versión publicada sin filas usa el estado vacío normal. Carga y error no muestran encabezados ni el mensaje de vacío. El ordenamiento por VRI/VRR/nivel residual se ignora cuando dichas columnas no están disponibles y un orden residual obsoleto vuelve a `id` antes de consultar.

Se conservaron filas, estados y acciones Ver/Editar/Seguimiento según sus condiciones existentes. No se modificaron filtros multifamilia, exportaciones, permisos, colores, temas, iconos ni configuraciones visuales. El cambio preexistente de iconos de Consultar/Restablecer del consolidado en el mismo HTML quedó fuera del commit y permanece local.

## Archivos incluidos en `SOURCE_CODE_SHA`

- `backend/RL.API/Features/MatricesRiesgos/Contracts/Evaluaciones/EvaluacionesConsolidadasPaginadasDto.cs:57`
- `backend/RL.API/Features/MatricesRiesgos/Persistence/MatricesRiesgosRepository.cs:3198,3322`
- `backend/RL.API.Tests/Features/MatricesRiesgos/MatricesRiesgosRepositorySqlContractTests.cs:10`
- `frontend/rl-app/src/app/features/admin/matrices-riesgos/models/matrices-riesgos.models.ts:432`
- `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.ts:309,331,2087,2101`
- `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.html:278,328,376`
- `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.evaluaciones-tabla.spec.ts:315,345,366,437,494`

## Pruebas ejecutadas en esta intervención

| Prueba | Resultado |
|---|---|
| Angular focal `npx ng test --watch=false --include=src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.evaluaciones-tabla.spec.ts` | PASS — 1 archivo, 23 pruebas, 0 fallos. Incluye Prueba v2, Matriz LA/FT v1, versiones incompatibles, mezcla de familias, acciones y estados vacíos/error/carga. Los datos de esta suite son sintéticos. |
| .NET `dotnet test backend/RL.API.Tests/RL.API.Tests.csproj --no-restore --configuration Issue66Verification --filter FullyQualifiedName~MatricesRiesgosRepositorySqlContractTests --verbosity quiet` | PASS — 20 pruebas, 0 fallos. Verifica contratos estáticos de SQL/código; no es una ejecución Oracle. |
| `git -c core.whitespace=cr-at-eol diff --cached --check` | PASS — stage revisado con normalización CRLF de Windows. |
| 	ools/validate_documentation_links.ps1 | PASS — 295 Markdown, 370 enlaces locales. |

## Evidencia no ejecutada / límites

- `REAL_ORACLE_XE_DATA=NOT_VERIFIED`: no se consultó la base activa. No se pudo acreditar que el perfil de base de datos del proceso local/API apuntara inequívocamente al XE descartable; por seguridad no se enviaron solicitudes ni se reinició ningún servicio.
- `BROWSER_API_INTEGRATION=NOT_VERIFIED`: sin recorrido autenticado en navegador contra datos reales. No se adjuntan capturas posteriores ni se presentan las capturas de Javier como resultado de esta intervención.
- `FULL_REGRESSION=NOT_RUN`: se ejecutaron únicamente las suites focales indicadas; no se repitió la suite general ni el Quality Gate.
- Permanecen pendientes la comprobación física de las evaluaciones #113/#114 en Prueba v2, los registros reales de Matriz LA/FT v1, la mezcla real de familias y la familia sin registros, además de CI del SHA publicado y UAT de Javier.

## Respaldo y preservación

Punto de recuperación privado: `C:\RIESGO_LAVADO\database_custodia_local\Respaldos\Issue-66-Evaluaciones-Columnas\20261217-175925228`. Sus ocho copias fueron verificadas por SHA-256. `MANIFEST.json` SHA-256: `8E0D93E8DE70B81FB5ED74B20391E0E524033444045F30F61FB1BEAD56740450`. Restauración: copiar desde ese directorio únicamente el archivo que se necesite revertir, tras revisar el diff correspondiente; no se requiere restaurar Oracle ni servicios.

No hubo DDL/DML, acceso a Oracle institucional, cambios de datos, reinicios de servicios, modificaciones de `main`/producción ni alteraciones a P05/P06/P07/P13 o exportaciones.

`GITHUB_REMOTE_VERIFIED=TO_BE_VERIFIED_AFTER_SINGLE_PUSH`; `SECURITY_SCAN=NOT_RUN` (el cambio no altera autenticación ni permisos); `REVIEW_READY=FOCAL_CODE_REVIEW_READY_WITH_REAL_DATA_UAT_PENDING`. No se declara Quality Gate exitoso ni certificación independiente.