# Issue #60 — R1-F: persistencia y recuperación previa a materialización

**Autor:** COD · **Rama:** `desarrollo` · **Fecha local:** 2026-12-03 (America/Tegucigalpa)
**Estado:** corrección de código y pruebas locales listas; integración Oracle XE y remanentes funcionales siguen pendientes.
**Issue:** [#60](https://github.com/jmejia31/RIESGO_LAVADO/issues/60) · **Aceptación del propietario:** PENDING.

## Continuidad, respaldo y límites

```ini
CHECKOUT_OFFICIAL=C:\RIESGO_LAVADO
LOCAL_HEAD_BEFORE=882c93a47845fc2c512c5191438dcb6fb00f819e
REMOTE_HEAD_BEFORE=8509d0b810c725a2ce1df33d7797f63957f11f8f
LOCAL_DIVERGENCE=0_AHEAD_38_BEHIND
ISOLATED_WORKTREE=C:\RIESGO_LAVADO\.codex-worktrees\issue60-r1f-8509d0b8
ISOLATED_BASE_SHA=8509d0b810c725a2ce1df33d7797f63957f11f8f
BACKUP_LOCAL_VERIFIED=YES_PRIVATE_BUNDLE_PATCH_UNTRACKED_AND_LOCAL_CONFIGS
BACKUP_LOCAL_BUNDLE_SHA256=15c9cbc16d763558abad0674103c76ccc09f9e760b186236b7bf164051d1e813
BACKUP_LOCAL_PATCH_SHA256=ecf999620e2c347f144b81bb806ad61367d6be07282e37c4024bda8301b23c8c
BACKUP_LOCAL_RECOVERY_TEST=PASS
BACKUP_REMOTE_VERIFIED=YES_72ae048401d1abfd3a5b2df08d8cae17e1afef27
LOCAL_CHECKOUT_SYNC=BLOCKED_DIRTY_375_ENTRIES_AND_38_COMMITS_BEHIND; PRESERVED
OWNER_ENVIRONMENT_VERIFIED=BLOCKED_SERVED_BUILD_AND_DB_PROFILE_NOT_READ
SERVED_FRONTEND_SHA=UNKNOWN_PORT_4200_NOT_LISTENING_AT_READ_ONLY_CHECK
SERVED_BACKEND_SHA=UNKNOWN_PORT_5043_PROCESS_PRESENT_BUT_BUILD_AND_DB_PROFILE_UNVERIFIED
```

Respaldo privado, con ACL restringida al usuario de esta sesión: `C:\Users\francisco.perez\AppData\Local\Temp\RIESGO_LAVADO-R1F-private-20261203-133105`. Incluye refs Git, parche de cambios rastreados, borrados preexistentes, archivos no rastreados/trabajos aislados y configuraciones locales en archivo privado. Se verificó el bundle con `git bundle verify` y la recuperación de una muestra del ZIP. No se publicó configuración, secretos ni datos institucionales. El respaldo remoto previo se verificó y quedó intacto; no se usó como base.

El checkout compartido no se limpió ni sincronizó por tener cambios locales y estar 38 commits atrasado. Se trabajó en el worktree limpio del SHA remoto confirmado. `codex-graph` no encontró índice en ese worktree; no se atribuyen resultados de su índice contaminado del checkout compartido.

No se consultó ni modificó el navegador/sesión, API, MP01, Oracle institucional, Excel original, `main`, producción ni Issue #61. No se reiniciaron servicios. Docker local está denegado y no existe listener Oracle en `1521`; por eso las pruebas físicas locales no se ejecutaron. No se toma como evidencia el build Git frente al runtime del propietario.

## Defecto y cambio

En `PersistirCambiosCatalogoAsync`, el flujo de recuperación de un catálogo ausente físicamente tenía dos errores comprobables por inspección:

1. `ExisteAltaCatalogoAutorizadaAsync` exigía que el snapshot anterior auditado fuera idéntico al snapshot nuevo editado. Esto mezclaba la procedencia del dato anterior con la validación de su cambio actual y descartaba ediciones legítimas.
2. También comparaba el hash histórico de toda la definición con la definición actual; una edición legítima posterior de otro campo cambiaba ese hash aunque el snapshot anterior del catálogo siguiera acreditado por auditoría.
3. Ante falta de auditoría, un cambio al catálogo podía caer en `continue` y permitir que el guardado general confirmara JSON actualizado sin persistencia institucional del catálogo.

Se cambió la autorización para basarse en la evidencia inmutable del catálogo anterior: código, evento permitido, versión origen, hash SHA-256 válido de definición registrado y hash exacto del snapshot previo. Para mapas cuya clave aporta el código, la verificación normaliza solo esa identidad antes de comparar el hash canónico auditado. La edición se aplica al snapshot nuevo dentro de la misma transacción que actualiza catálogo, elementos, revisión, hash, auditoría y borrador. Un catálogo sin procedencia puede permanecer sin cambios mientras se guardan otros campos; si se intenta cambiarlo como dato institucional, la operación ahora lanza error y revierte toda la transacción. Se conserva el bloqueo ante `DELETE`, históricos no autorizados y datos sin hash íntegro.

**Límite:** el caso de producción del propietario no se reprodujo en Chromium/API/XE antes del cambio; por lo tanto `ROOT_CAUSE_REPRODUCED=NO`. Los defectos anteriores son diagnóstico estático del flujo y las regresiones agregadas están preparadas para ejecutarse en Oracle XE descartable.

## Pruebas y validaciones ejecutadas en esta intervención

| Comprobación | Resultado | Alcance |
|---|---|---|
| `dotnet test ... --filter FullyQualifiedName~MatricesRiesgosRepositoryIntegrationTests.CatalogosBiblioteca_RecuperaInicialesPersisteNuevosYCreceEnVersionesYFamilias` | `1 SKIP` | El test compila; requiere `RL_ORACLE_INTEGRATION_REQUIRED=true` y Oracle XE descartable. No es PASS físico. |
| Backend Release completo | `1438 PASS / 21 SKIP / 0 FAIL` | Ejecución fresca después del cambio. Integraciones que dependen de Oracle XE permanecen omitidas. |
| Angular unitarias | `1202 PASS` en 109 archivos | Ejecución fresca en el worktree aislado. |
| Angular lint | PASS | `npm run lint`. |
| Angular build | PASS | Warnings existentes de presupuesto SCSS y CommonJS `exceljs`; sin errores. |
| Validador de estructura | PASS | 118 rutas y 1,377 archivos rastreados en la verificación final de documentación. |
| Validador de scripts de BD | PASS | Contratos/inventario; no ejecutó DDL. |
| Validador de enlaces | PASS | 277 Markdown / 294 enlaces; ejecutado después del expediente y las actualizaciones de handoff. |
| Agent Skills validator | PASS | El hook pre-push validó las 14 skills compartidas; ninguna skill fue modificada. |
| NPM audit en el Gate `47195272733` | FAIL en `acedf3138596b0b4b5089841625748805208004c` | El log primario reportó `GHSA-qm7q-q8h9-jg8q` por `dompurify 3.4.17` arrastrado por `jspdf`. Se elevó el override y el lockfile a `3.4.18`, versión correctiva reportada por el advisory. El SHA del arreglo requiere un Gate nuevo; el run fallido no se presenta como PASS. |
| P06 QA package en el Gate `47198159316` | FAIL: `PACKAGE_HASH_MISMATCH` | El log primario identificó una huella de paquete no sincronizada. La inspección local aisló 4 entradas: `p06-safe-reporter.ts`, `package-lock.json`, `package.json` y `p06-diagnostic.ps1`; dos pertenecían a commits anteriores del remoto. Se recalcularon los hashes de los 13 archivos y el digest, conservando el validador fail-closed. |
| P06 paquete tras resincronización de huellas | PASS_PREFLIGHT | `P06_PACKAGE_INTEGRITY=PASS`, `P06_PLAYWRIGHT_DISCOVERY=6`, `P06_PREFLIGHT=PASS`, `P06_REAL_CERTIFICATION=NOT_EXECUTED`. Versión `P06-QA-REAL-2026-12-03-01`, digest `aea5476d8257d6178ecda7f54438a2005321f72a460fabad019aa93b972d4ed1`. La certificación autenticada no se ejecuta ni se declara; exige nuevas attestaciones externas, independientes y firmadas que se vinculen a este digest. |
| Auditoría local de npm posterior | PARCIAL | Al regenerar el lockfile, npm informó `516 packages audited, 0 vulnerabilities`; la repetición directa de `npm audit` en esta continuación no alcanzó el endpoint de advisories. El veredicto de seguridad queda pendiente del Gate remoto actualizado. |
| Angular lint / unitarias / build tras `dompurify 3.4.18` | PASS | Reejecución fresca: lint PASS; 109 archivos, 1,202 pruebas PASS; build PASS con warnings de presupuesto SCSS y CommonJS `exceljs` ya existentes. |
| Oracle XE integración de biblioteca | NOT_EXECUTED_LOCAL | Docker daemon denegó acceso y no hay listener XE local. Requiere paso dedicado del workflow remoto. |
| Chromium autenticado y API | NOT_EXECUTED | La instancia/sesión local del propietario se preservó. |
| `git diff --check` | PASS | Se repetirá después de completar esta actualización documental y antes del commit. |

### Seguimiento de bloqueo del Quality Gate

El workflow `47195272733` falló en auditoría para `acedf3138596b0b4b5089841625748805208004c`; el override de `dompurify` y lockfile se actualizaron a `3.4.18`. El run siguiente, `47198159316`, alcanzó `P06_STATUS=BLOCKED / P06_BLOCK_REASON=PACKAGE_HASH_MISMATCH` debido a entradas de manifiesto obsoletas, y por la condición fail-closed omitió npm audit y los pasos posteriores. Se sincronizó la huella de los 13 archivos contra su contenido actual y el digest quedó `aea5476d8257d6178ecda7f54438a2005321f72a460fabad019aa93b972d4ed1`; la verificación local terminó `P06_PACKAGE_INTEGRITY=PASS`, descubrimiento de seis escenarios y `P06_PREFLIGHT=PASS`. No se cambió la lógica de P06 ni se fabricaron attestaciones; el uso real autenticado requiere que el responsable independiente reemita las firmas externas para la nueva huella. El Gate remoto nuevo aún debe confirmar esta preparación y ejecutar auditoría npm.

Las regresiones añadidas al test de repositorio XE cubren: (a) edición del catálogo después del audit de origen; (b) una edición ajena al catálogo que cambia el hash de definición antes de la recuperación; (c) identidad aportada por clave de mapa con `codigo` ausente del valor y hash auditado canónico; (d) verificación Oracle de nombre, tres elementos, etiqueta, hash y auditoría recuperados; (e) guardado idempotente; (f) borrador sin procedencia puede guardar cambios no relacionados; (g) un cambio al catálogo sin procedencia falla y conserva exactamente el JSON anterior y cero filas globales. Estas aserciones aún están **pendientes de ejecución física** en XE.

## Matriz R1-F: 12 remanentes

| ID | Estado en esta intervención | Evidencia primaria / pendiente concreto |
|---|---|---|
| CAT-R1-01 | BLOCKED | No hubo lectura autorizada de filas/identidades institucionales 9/97 ni del rollback 55/56. Los tests CI anteriores usan fixtures sintéticos y no acreditan fuente real. |
| CAT-R1-02 | PARTIAL | Cambio + regresiones de legado agregadas; ejecución en XE pendiente. No se reejecutó reactivación/retirement completa. |
| CAT-R1-03 | PARTIAL | Backend actual `1438/21/0`; test físico focal omitido. Evidencia anterior R1-E no sustituye la ejecución exacta del SHA nuevo. |
| CAT-R1-04 | PARTIAL | Negativo de falta de procedencia y rollback añadido al test XE. Concurrencia, cancelación, fallo precommit/postcommit y pérdida de respuesta no se ejecutaron en XE en esta intervención. |
| CAT-R1-05 | NOT_EXECUTED | Baja global segura y matriz de dependencias no se probaron; no se añadió UI ni se alteró H08. |
| CAT-R1-06 | PARTIAL | Compatibilidad permanece en código existente; validación funcional de API/navegador para todos los campos requeridos no se repitió. |
| CAT-R1-07 | PARTIAL | Se amplió el test de edición/reapertura de catálogo legado; Oracle XE pendiente. Clones e históricos reales no se tocaron. |
| CAT-R1-08 | BLOCKED | No se usó la sesión del propietario y el frontend 4200 no escuchaba en la inspección. E2E Chromium responsive autenticado de este fixture no ejecutado. |
| C60-R1-09 | PARTIAL | Suite backend PASS, Angular `1202 PASS`; trazabilidad positiva/negativa completa 82 campos/34 fórmulas y publicación gobernada XE no repetidas. |
| C60-R1-10 | BLOCKED | No se dispone de fuente física autorizada del catálogo/ID/revisión/hash de campo 25. No se inventa ni se enlaza AREA; cadena sintética 25→F05→26 tampoco ejecutada aquí. |
| C60-R1-11 | NOT_EXECUTED | No se ejecutó evaluación única B1–B6 ni par PDF/Excel del mismo fixture. |
| C60-R1-12 | PARTIAL | Pruebas locales y validadores enumerados; falta Oracle XE de este SHA, navegador/API, regresión integral final, remoto y Gate exacto. Issue abierta. |

## Entrega provisional

```ini
SOURCE_CODE_SHA=1005f5e89f999625b1dd8d43c3ff8136802668e6
FINAL_SHA=PENDING_AFTER_P06_MANIFEST_SYNC
ROOT_CAUSE_REPRODUCED=NO_STATIC_CAUSE_IDENTIFIED; XE_PRE_FIX_REPRODUCTION_NOT_EXECUTED
DRAFT_SAVE_GLOBAL_HEADER_ELEMENTS_REVISION_HASH_AUDIT=REGRESSION_ADDED; XE_PENDING
LEGACY_AUTHORIZED_EDIT_BEFORE_RECOVERY=REGRESSION_ADDED; XE_PENDING
NO_UNAUTHORIZED_LEGACY_PROMOTION=REGRESSION_ADDED; XE_PENDING
NO_GHOSTS_ROLLBACK_CONCURRENCY=PARTIAL_ROLLBACK_ASSERTION_ADDED; XE_CONCURRENCY_PENDING
REAL_SOURCE_9_97=BLOCKED_SOURCE_NOT_READ
REAL_TWO_CATALOGS_RECOVERY=BLOCKED_OWNER_DATA_NOT_READ
TRACEABILITY_82_34=PARTIAL_EXISTING_GATES_NOT_RERUN_AS_FUNCTIONAL_MATRIX
FIELD25_PHYSICAL_BINDING=BLOCKED_CONTRACT
SINGLE_EVALUATION_B1_B6_SAME_PDF_EXCEL=NOT_EXECUTED
QUALITY_GATE_PREVIOUS_RUN=47200363644
QUALITY_GATE_PREVIOUS_SHA=71eabe26bb2ec64080af24ac718489f8cafee973
QUALITY_GATE_PREVIOUS_STATUS=FAIL_P06_PACKAGE_HASH_MISMATCH_WINDOWS_EOL; NPM_AUDIT_SKIPPED
DOMPURIFY_OVERRIDE=3.4.18
P06_PACKAGE_VERSION=P06-QA-REAL-2026-12-03-01
P06_PACKAGE_SHA256=aea5476d8257d6178ecda7f54438a2005321f72a460fabad019aa93b972d4ed1
QUALITY_GATE_FAILURE_CHAIN=47195272733_NPM_AUDIT;47198159316_AND_47200363644_P06_PACKAGE_HASH_MISMATCH
QUALITY_GATE_FINAL_RUN=PENDING_AFTER_CROSS_PLATFORM_EOL_FIX
QUALITY_GATE_FINAL_STATUS=PENDING
GITHUB_EVIDENCE_INDEX_URL=https://github.com/jmejia31/RIESGO_LAVADO/blob/desarrollo/docs/certificaciones/INDEX.json
MP01_REAL_MUTATIONS=0
ORACLE_INSTITUTIONAL_WRITES=0
MAIN_PRODUCTION_MODIFIED=NO
OWNER_ACCEPTANCE=PENDING
ISSUE60=OPEN
```

El Gate anterior R1-E no certifica esta modificación. El caso nuevo solo podrá acreditarse después de que el runner descartable ejecute el test Oracle XE focal y pase el Quality Gate del SHA final exacto. No declarar cierre ni aprobación funcional.

### Verificación cruzada de P06 después del run 47200363644

La revisión del segundo `PACKAGE_HASH_MISMATCH` confirmó que `core.autocrlf=true` convertía dos scripts P06 de LF a CRLF en este checkout, mientras el runner Linux calcula hashes sobre LF. `.gitattributes` fija ambos archivos con `text eol=lf`; se verificó igualdad de bytes entre worktree y blobs Git. El preflight local volvió a terminar `P06_PACKAGE_INTEGRITY=PASS`, `P06_PLAYWRIGHT_DISCOVERY=6`, `P06_PREFLIGHT=PASS` y `P06_REAL_CERTIFICATION=NOT_EXECUTED`, digest `aea5476d8257d6178ecda7f54438a2005321f72a460fabad019aa93b972d4ed1`. Falta Gate remoto que pruebe esta corrección.
