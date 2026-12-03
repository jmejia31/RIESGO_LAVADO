# Issue #60 — R1-E: recuperación autorizada de catálogos

**Agente:** COD  
**Rama:** `desarrollo`  
**Fecha local:** 2026-12-03, America/Tegucigalpa  
**Estado:** implementación parcial; Issue #60 permanece OPEN.  
**Aceptación del propietario:** PENDING.

## Procedencia y protección

```ini
BASE_SHA=6f5af9721605fcbef443cb07a90d6b252c6fb530
SOURCE_CODE_SHA=d23dd143a001c4769d5b410347ad00540b480107
EVIDENCE_COMMIT_SHA=63791e05e81f702f84e3115ed0b1b6968bc4ef7d
EVIDENCE_ATTESTATION_COMMIT_SHA=930b571a1e7446294e6ad66ab311e2bcabc609a6
QUALITY_GATE_RUN_ID=47168747609
QUALITY_GATE_SHA=d23dd143a001c4769d5b410347ad00540b480107
QUALITY_GATE_STATUS=SUCCESS
GITHUB_REMOTE_VERIFIED=SOURCE_SHA_AND_EVIDENCE_COMMIT_VERIFIED_AFTER_GITHUB_API_CHECK
GITHUB_EVIDENCE_INDEX_URL=https://github.com/jmejia31/RIESGO_LAVADO/blob/desarrollo/docs/certificaciones/INDEX.json
GITHUB_SIGNOFF_URL=https://github.com/jmejia31/RIESGO_LAVADO/issues/60
BACKUP_LOCAL_VERIFIED=NO_PRIVATE_BACKUP_FOUND
OWNER_ENVIRONMENT_VERIFIED=BLOCKED_NOT_ACCESSED_BY_ORDER
REVIEW_READY=YES_FOR_INDEPENDENT_REVIEW_WITH_LIMITATIONS
SECURITY_SCAN=QUALITY_GATE_NPM_AUDITS_PASS; NO_SEPARATE_SECURITY_SCAN
```

El checkout compartido `C:\RIESGO_LAVADO` estaba atrasado y contenía modificaciones/borrados locales ajenos. Se preservó intacto. El trabajo se realizó en el clon aislado `.codex-worktrees/issue60-r1e-verified`, inicialmente limpio y en el SHA remoto exacto. `codex-graph` no tenía índice utilizable en ese clon. Se buscaron copias privadas locales autorizadas en las rutas disponibles y no se encontró ninguna; el respaldo remoto R1-D anterior se dejó intacto y no se usó como base.

No se abrió ni modificó la sesión del propietario, no se accedió a `localhost:4200/5043`, no se reiniciaron servicios ni se leyó o escribió Oracle institucional. No se tocaron MP01 real, el Excel original, `main`, producción, fórmulas publicadas, históricos ni Issue #61. No hubo cambios frontend.

## Cambio de código

En el guardado de borradores, `VER_HASH` persistido se lee y valida contra `VER_JSON` antes de cualquier reconciliación. Una instantánea JSON antigua sin procedencia de alta no crea una fila global, no se hereda a otras versiones y no impide guardar el resto del borrador. La recuperación exige una auditoría de catálogo previa que coincida con código, evento permitido, versión de origen, hash de la definición de origen y hash exacto del snapshot. Una auditoría posterior `DELETE` bloquea la resurrección. El guardado de altas nuevas conserva la transacción que escribe encabezado, elementos, revisión/hash y auditoría.

Las acciones de auditoría nuevas usan `INSERT`/`UPDATE`, que están permitidas por `CK_RL_AUD_ACCION` en `database/01_create_tables.sql`; no se agregaron valores no admitidos como `CREATE` o `LEGACYREC`. Los códigos de evento de negocio se conservan en `AUD_DATOS_NVO`. No se añadió UI, modal, botón, flujo de aprobación ni paso de usuario.

Archivos del commit de código:

- `backend/RL.API/Features/MatricesRiesgos/Persistence/MatricesRiesgosRepository.cs`
- `backend/RL.API.Tests/Features/MatricesRiesgos/MatricesRiesgosRepositoryIntegrationTests.cs`
- `backend/RL.API.Tests/Features/MatricesRiesgos/MatricesRiesgosRepositorySqlContractTests.cs`

## Pruebas de esta intervención

| Comprobación | Resultado y límite |
|---|---|
| `dotnet restore RIESGO_LAVADO.sln --configfile NuGet.Config` | PASS en clon aislado. |
| Suite backend completa `dotnet test backend/RL.API.Tests/RL.API.Tests.csproj -c Release --no-restore` | `1438 PASS / 21 SKIP / 0 FAIL`. Los skips son integraciones que requieren infraestructura, incluido Oracle XE; este conteo no certifica esos escenarios. |
| Focal snapshot + contrato SQL + integración de biblioteca | `26 PASS / 1 SKIP / 0 FAIL`; el test de repositorio con recuperación física se compiló, pero fue omitido por no haber perfil LOCAL_XE. |
| Primer Quality Gate (`47166884155`, SHA `a2e11890…`) | FAIL: XE ejecutó 9 pruebas, y la prueba de crecimiento encontró una aserción desactualizada (`Expected 10`, `Actual 11`) porque el fixture ya tenía dos catálogos sintéticos elegibles. No fue fallo funcional del repositorio. |
| Corrección de regresión | Se actualizaron las cantidades esperadas a 11/12 y se agregaron aserciones para confirmar reutilización del segundo catálogo sintético. Contratos SQL focales local: `11 PASS / 0 FAIL`; integración física local quedó omitida por falta de `LOCAL_XE`. |
| Quality Gate definitivo | Run [`47168747609`](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/47168747609), SHA `d23dd143a001c4769d5b410347ad00540b480107`: `SUCCESS`, ambos jobs completados sin fallos. El paso XE de repositorio ejecutó `9/9 PASS`; `CatalogosBiblioteca_RecuperaInicialesPersisteNuevosYCreceEnVersionesYFamilias` pasó en 11 s. |
| Regresión del Gate definitivo | Backend coverage suite `1447 PASS / 11 SKIP / 0 FAIL`; frontend `1202 PASS` en 109 archivos; Chromium/Playwright `106 PASS`. El paso de exportaciones/cálculos reportó `2006` cálculos y 5 pares PDF/Excel; todos los pasos de la ejecución concluyeron SUCCESS. |
| Validación estructural | PASS; 118 rutas y 1,375 archivos rastreados revisados. |
| Validador de scripts de base | PASS; scripts versionados, sin ejecutar migraciones. |
| Validador de enlaces/documentación | PASS; 276 Markdown y 294 enlaces locales (ejecutado después de añadir el expediente). |
| `git diff --check` | PASS usando el tratamiento CRLF del checkout (`core.whitespace=cr-at-eol`). |
| Angular `npm ci` / lint / build / unit / Playwright local | NOT_EXECUTED localmente: el shim `npm` apunta a ruta inexistente y npm integrado no pudo descargar `zod` (`EACCES`). El Quality Gate remoto ejecutó las comprobaciones; frontend `1202 PASS`, Chromium/Playwright `106 PASS`. |
| Oracle XE local / Chromium autenticado en el equipo / API local / reinicio de API | NOT_EXECUTED; R1-E prohíbe tocar los procesos y sesión locales del propietario y este clon no tiene perfil `LOCAL_XE`. La suite XE/Chromium sintética se ejecutó en GitHub Actions descartable. |

Los nuevos escenarios XE cubren: conciliación con una auditoría de alta sintética exacta; idempotencia; encabezado y elementos coincidentes sin revisión; JSON/hash corrupto; rechazo de un snapshot JSON-only sin auditoría; y rechazo de resurrección después de `DELETE`. El job descartable de GitHub Actions ejecutó y aprobó la suite física de repositorio (`9/9`), incluida la prueba de crecimiento de catálogos. El test local no se ejecutó porque no existe perfil `LOCAL_XE` en el clon.

## Matriz R1-E

`TEST_EJECUTADO` indica lo reproducido en esta intervención; ningún resultado heredado se eleva a PASS fresco.

| ID | Estado | Entorno / prueba ejecutada | SHA verificado / evidencia primaria |
|---|---|---|---|
| CAT-R1-01 | BLOCKED | Origen físico autorizado 9/97 y retiro/reinicio no leídos ni mutados, conforme a la prohibición de acceder al entorno del propietario. | `d23dd143`; Oracle XE CI solo usa fixtures sintéticos. |
| CAT-R1-02 | PARTIAL | Fixture sintético de creación/versionado y conciliación de catálogo con auditoría exacta pasó en XE; no valida el origen institucional privado 9/97. | `d23dd143`; [run 47168747609](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/47168747609), job XE 9/9. |
| CAT-R1-03 | PARTIAL | Reutilización y crecimiento secuencial de catálogos sintéticos pasó en XE y en familia/versiones del fixture; el recorrido separado navegador/API completo no fue probado como flujo de usuario. | `d23dd143`; job XE de repositorio SUCCESS. |
| CAT-R1-04 | PARTIAL | Idempotencia, hashes/revisión/auditoría y escenarios de rechazo transaccional cubiertos por suites XE; concurrencia dedicada de recuperación no acreditada por este test. | `d23dd143`; suite XE y Gate PASS. |
| CAT-R1-05 | NOT_EXECUTED | Baja global y dependencias/históricos no probados; la prueba de DELETE solo impide resurrección. | `d23dd143`; sin CRUD global. |
| CAT-R1-06 | NOT_EXECUTED | Compatibilidad/roles/campo 14 no se probaron mediante API/navegador en el test de biblioteca. | `d23dd143`; ninguna UI modificada. |
| CAT-R1-07 | PASS_FOR_TESTED_GUARDS | Guardia de `VER_HASH`, procedencia exacta, rechazo JSON-only y DELETE posterior ejecutados con fixtures Oracle XE en GitHub Actions; los casos no reemplazan la procedencia física de datos reales. | `d23dd143`; suite XE de repositorio `9/9 PASS`. |
| CAT-R1-08 | PARTIAL | Chromium/Playwright pasó `106/106` en CI; comparación responsive autenticada específica 1280/390 no acreditada. | `d23dd143`; run `47168747609`. |
| C60-R1-09 | PARTIAL | El Gate valida inventario canónico y ejecuta la regresión; no se generó una matriz fila por fila de los 82 campos y 34 fórmulas en esta continuación. | `d23dd143`; validadores/Gate SUCCESS. |
| C60-R1-10 | BLOCKED | Falta evidencia física autorizada del catálogo/ID/revisión/hash del campo 25. | `d23dd143`; no se inventó identidad; la ejecución XE sintética no resuelve la fuente institucional. |
| C60-R1-11 | PARTIAL | El Gate aprobó escenarios sintéticos de bloques y exportaciones; no se acreditó una única evaluación integral B1–B6 exportada con el mismo fixture PDF/Excel. | `d23dd143`; run `47168747609`. |
| C60-R1-12 | PARTIAL | Quality Gate integral, backend, frontend, Chromium y matrices sintéticas aprobaron; quedan pendientes pruebas funcionales empresariales no representadas por el fixture, fuente física 9/97, campo 25 y aceptación independiente. | `d23dd143`; ver tabla de pruebas y run `47168747609`. |

## Criterios explícitos R1-E

| Criterio | Estado | Evidencia / límite |
|---|---|---|
| BASE_SHA | PASS | remoto y clon aislado partieron de `6f5af972...`. |
| BACKUP_LOCAL_VERIFIED | BLOCKED | no se encontró respaldo privado local; backup remoto anterior R1-D intacto. |
| SOURCE_CODE_SHA | PASS | `d23dd143a001c4769d5b410347ad00540b480107`, publicado en `origin/desarrollo`; run exacto asociado exitoso. |
| FINAL_SHA | PASS | código `d23dd143a001c4769d5b410347ad00540b480107`; expediente introducido en `63791e05` y atestación final publicada en `930b571a`. |
| LEGACY_AUTHORIZED_RECONCILIATION_IDENTICAL_SAVE | PASS_SYNTHETIC_XE | ejecutado en el job XE dedicado del run `47168747609`. |
| LEGACY_AUTHORIZED_EDIT | PASS_SYNTHETIC_XE | cambio de snapshot autorizado verificado dentro del test de integración. |
| HEADER_WITHOUT_REVISION_RECONCILIATION | PASS_SYNTHETIC_XE | encabezado y elementos se conciliaron con la auditoría/procedencia exacta; revisión/hash verificados. |
| NO_UNAUTHORIZED_LEGACY_PROMOTION | PASS_SYNTHETIC_XE | snapshot JSON-only sin auditoría fue rechazado como fuente global. |
| NO_RETIRED_REACTIVATION | PASS_SYNTHETIC_XE | un evento posterior `DELETE` impidió resucitar el catálogo. |
| PERSISTED_VER_HASH_CHECK | PASS_SYNTHETIC_XE | JSON con hash persistido corrupto rechazado antes de reconciliación. |
| DRAFT_AND_CATALOG_ATOMICITY | PARTIAL | transacción conservada y suite XE aprobada; la prueba de rollback inyectado específica no se declara acreditada por el test nombrado. |
| CONCURRENCY_AND_POSTCOMMIT_RETRY | NOT_EXECUTED | concurrencia dedicada de recuperación no ejecutada en XE. |
| REAL_SOURCE_9_97 | BLOCKED | acceso de lectura al entorno/datos del propietario prohibido por orden. |
| SCHEMA55_PREFLIGHT | NOT_EXECUTED | migración no ejecutada; preflight XE pendiente. |
| ROLLBACK56_EMPTY_AND_BLOCKED | NOT_EXECUTED | rollback no ejecutado; sin DDL local. |
| DYNAMIC_9_10_11_REAL_BROWSER_API_XE | PARTIAL | secuencia sintética de creación, persistencia y crecimiento se ejecutó en Oracle XE; prueba de browser/API dedicada para CRUD de catálogo no se declara cubierta. |
| SAME_FAMILY_AND_NEW_FAMILY | PASS_SYNTHETIC_XE | test de repositorio verifica versiones sucesivas y familia adicional con biblioteca creciente. |
| AFTER_RESTART_AND_ORIGIN_ABSENT | NOT_EXECUTED | no se reiniciaron los servicios del propietario; no se accedió a su sesión/servicios. |
| NO_GHOST_CATALOGS | NOT_EXECUTED | consulta física XE pendiente. |
| GLOBAL_DEPENDENCY_CHECK | NOT_EXECUTED | no se ejecutó el CRUD global. |
| ADMIN_DELETE_UNUSED_ONLY | NOT_EXECUTED | flujo y dependencias globales no certificados. |
| HISTORICAL_SNAPSHOT_EXACT_CLONE | NOT_EXECUTED | no repetido en esta intervención. |
| RECOVER_MISSING_DRAFT_CATALOGS | PASS_SYNTHETIC_XE_WITH_LIMITS | recuperación solo con auditoría íntegra y hashes ligada a versión; test XE aprobado. No se recuperó ni inspeccionó el borrador real del propietario. |
| AUTO_BINDING_ROLE_COMPATIBILITY | NOT_EXECUTED | no ejecutado contra API/navegador. |
| UI_UNCHANGED_1280_390 | PARTIAL | ningún archivo visual cambió y 106 E2E Chromium pasaron; comparación responsive autenticada 1280/390 no acreditada. |
| FIELD25_PHYSICAL_BINDING | BLOCKED | identidad física institucional no disponible/autorizada. |
| FIELD25_SYNTHETIC_CHAIN | NOT_EXECUTED | la suite XE de catálogos no cubre la cadena específica del campo 25. |
| GOVERNED_PUBLICATION_XE | PARTIAL | el Quality Gate aprobó publicación/cálculo sintético y pruebas XE, pero la publicación gobernada completa de las 34 fórmulas no está demostrada por esta intervención. |
| FULL_82_POSITIVE_NEGATIVE | NOT_EXECUTED | matriz completa no repetida. |
| FORMULA_BINDINGS_34_F10 | NOT_EXECUTED | no repetido contra XE en esta intervención. |
| JSON_FUS_PARITY | NOT_EXECUTED | no repetido contra XE. |
| SIX_BLOCK_SINGLE_EVALUATION | NOT_EXECUTED | no ejecutado. |
| TRACEABILITY_82_34 | NOT_EXECUTED | matriz funcional fila por fila no generada en este turno. |
| PDF_EXCEL_SAME_FIXTURE | NOT_EXECUTED | mismo fixture y oráculo no ejecutados. |
| REGRESSION_2006_5_PAIRS_H08_F61 | PASS_BY_QUALITY_GATE | la suite integral del run `47168747609` aprobó la certificación de 2,006 cálculos y 5 pares PDF/Excel; no se declara que corresponda a una misma evaluación de seis bloques. |
| NEW_TESTS_DISCOVERED_AND_EXECUTED | PASS_FOR_CODED_XE_CASES | suite XE dedicada `9/9 PASS`, incluidos los nuevos escenarios, en run `47168747609`; local quedó omitida sin `LOCAL_XE`. |
| SECURITY_AUDIT | PASS_BY_QUALITY_GATE | auditorías npm de producción y árbol completo pasaron en el Quality Gate; no hubo escaneo externo separado. |
| QUALITY_GATE_SHA/RUN_ID/STATUS | PASS | run `47168747609`, SHA exacto `d23dd143a001c4769d5b410347ad00540b480107`, `SUCCESS` (54/54 pasos completados, cero fallos). |
| GITHUB_EVIDENCE_INDEX_URL | PASS | índice y expediente recuperados por GitHub API desde `desarrollo`. |
| EVIDENCE_COMMIT_SHA | PASS | el expediente se introdujo por `63791e05e81f702f84e3115ed0b1b6968bc4ef7d`; atestación documental `930b571a1e7446294e6ad66ab311e2bcabc609a6`. |
| GITHUB_REMOTE_VERIFIED | PASS_FOR_PUBLISHED_EVIDENCE | GitHub API devolvió el expediente y el índice desde `desarrollo`, y confirmó los metadatos de los commits de evidencia. |
| OWNER_ENVIRONMENT_VERIFIED | BLOCKED | no acceso a sesión, servicios ni Oracle del propietario por prohibición expresa. |
| LOCAL_CHECKOUT_SYNC_STATUS | PARTIAL | raíz compartida atrasada/sucia preservada; clon aislado estaba sincronizado con base remota. |
| OWNER_ACCEPTANCE | PENDING | aceptación funcional exclusiva del propietario. |

## Pendientes y disposición

El entorno privado que contiene los nueve catálogos y sus elementos no fue inspeccionado y el backup privado local no apareció. Por eso esta intervención no certifica que el catálogo real del propietario se haya recuperado ni declara los 97 elementos verificados. Los snapshots antiguos sin auditoría específica quedan preservados en el borrador pero no se hacen globales automáticamente; la base de datos no ofrece evidencia inequívoca para autorizarlos. Esta conducta evita transformar clones/históricos en altas institucionales.

Se corrigió el fallo de aserción de crecimiento y el Quality Gate `47168747609` terminó SUCCESS para `d23dd143a001c4769d5b410347ad00540b480107`. El runner ejecutó el caso de recuperación/catálogo en Oracle XE y la regresión backend/frontend/Chromium. Permanecen pendientes los escenarios funcionales no cubiertos, la procedencia física autorizada de los nueve catálogos/97 elementos, el catálogo físico del campo 25, la evaluación única de los seis bloques y la aceptación independiente. No cerrar Issue #60.

```ini
MP01_REAL_MODIFIED=NO
ORACLE_INSTITUTIONAL_MODIFIED=NO
PRODUCTION_MODIFIED=NO
MAIN_MODIFIED=NO
CLIENT_WORKBOOK_MODIFIED=NO
FORMULAS_OR_PUBLISHED_CATALOGS_MODIFIED=NO
ISSUE61_MODIFIED=NO
OWNER_ACCEPTANCE=PENDING
```
