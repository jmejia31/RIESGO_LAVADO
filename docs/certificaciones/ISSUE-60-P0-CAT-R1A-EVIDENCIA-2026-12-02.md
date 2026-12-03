# Issue #60 — Persistencia de la biblioteca institucional de catálogos

**Autor:** COD (CODEX)
**Fecha local:** 2026-12-02 23:40 -06:00
**Rama objetivo:** `desarrollo`
**Base:** `d6c4240fe3737211e5110ac782dc83c4b42e2be8`
**SOURCE_CODE_SHA:** `b26e4d5d62098fccf0de37e9680a981eec8ce242` (commit de código actual)
**EVIDENCE_COMMIT_SHA:** `84ff32b6f6159626f53b59fb40be833e9cfc8bb4` (commit que incorpora el expediente; atestación complementaria publicada después)
**Issue:** #60 permanece abierta; aceptación del propietario y dictamen independiente pendientes.

## Implementación

- Se añadió un registro persistente, versionado e independiente de `VER_JSON` para los snapshots institucionales. MP01 v1 se consulta solo como fuente de recuperación inicial mientras falte uno de los nueve snapshots canónicos. Las creaciones posteriores leen la biblioteca persistida.
- La primera recuperación exige la fuente MP01 v1 íntegra y no ambigua. Antes de incorporar un snapshot, contrasta el encabezado y la proyección física existente; si hay conflicto, la transacción se revierte sin sobrescribirlo.
- Guardar el borrador persiste `VER_JSON`, `VER_HASH`, cambios de catálogos, elementos, revisión SHA-256 y auditoría con la misma conexión y transacción Oracle. Se preservan las identidades físicas de elementos cuyo código no cambió; los elementos retirados se inactivan, no se borran.
- La combinación es idempotente y no sobrescribe snapshots diferentes. Versiones antiguas mantienen sus propios snapshots; clonar conserva el snapshot de origen; omitir un catálogo del JSON no lo elimina de la biblioteca institucional.
- Las asociaciones automáticas usan los códigos aprobados para campos 03, 04, 05, 10, 11, 15, 21, 25, 29 y 39. El campo 14 permanece texto. La ruta de actualización está protegida por autorización de administrador existente; colisiones concurrentes de código se informan como conflicto.
- Se agregó la migración aditiva `55_ddl_catalogos_snapshots_persistentes.sql` y su rollback, que se niega a eliminar revisiones cuando ya existen. No se ejecutó ninguna migración contra una base de datos en esta intervención.
- No se cambió frontend ni el diseño aprobado. No se introdujo panel, botón, selector, procedimiento de aprobación ni modal.

## Evidencia ejecutada en esta intervención

| Verificación | Resultado | Entorno y límite |
| --- | --- | --- |
| Backend completo | **1,425 PASS / 0 FAIL / 21 SKIP** | Release local; 21 pruebas que exigen Oracle XE quedaron explícitamente omitidas. |
| Backend focalizado | **79/79 PASS** | Contratos canónicos, snapshots lossless, persistencia transaccional y respuesta 409. |
| Build Release con analizadores y errores de compilador bloqueantes | **PASS** | Sin errores; el repositorio reporta advertencias de análisis existentes. |
| Angular | **1,202/1,202 PASS** | 109 suites. |
| ESLint frontend | **PASS** | `npm run lint`, npm local del runtime Node 24.18.0. |
| Build Angular | **PASS** | Avisos conocidos de presupuesto SCSS y CommonJS `exceljs`. |
| Validadores SQL, estructura e inventario | **PASS** | Inventario actual: 18 tablas y 18 secuencias; pruebas del inventario 9/9. |
| Enlaces de documentación | **PASS** | 273 Markdown / 293 enlaces locales después de añadir este expediente. |
| Graph local | **NO DISPONIBLE** | `codex-graph query` informó que falta `.codex-graph/graph.json`; no se inventó salida de grafo. |
| Oracle XE | **NOT EXECUTED** | Docker local devolvió acceso denegado. La prueba nueva fue descubierta por xUnit y quedó SKIP con la variable de integración desactivada. |
| API y navegador Chromium reales | **NOT EXECUTED** | Dependen del runner XE desechable y del host de API del workflow. |
| Quality Gate exacto | **PENDING** | Workflow actualizado a 9 pruebas de repositorio Oracle; requiere publicación del SHA funcional. |

El test Oracle añadido `CatalogosBiblioteca_RecuperaInicialesPersisteNuevosYCreceEnVersionesYFamilias` cubre fixture sintético 9/97, asociación del campo 03, conservación textual del 14, crecimiento 9→10→11, reutilización en nuevas familias y reintento idempotente. Su código y descubrimiento están presentes, pero **no se atribuye PASS físico hasta que el runner XE termine**.

## Estado de los criterios de la orden R1-A

| Criterio | Resultado honesto en esta entrega |
| --- | --- |
| CAT-R1-01 biblioteca persistente independiente | `IMPLEMENTED; ORACLE_XE_PENDING` |
| CAT-R1-02 recuperación exacta de 9 catálogos / 97 elementos | `BOOTSTRAP_AND_FIXTURE_IMPLEMENTED; PHYSICAL_XE_PENDING` |
| CAT-R1-03 crecimiento 9→10→11 y reutilización en familia/versión | `IMPLEMENTED_TEST_DISCOVERED; ORACLE_XE_PENDING` |
| CAT-R1-04 atomicidad con JSON, hash, catálogo, elementos, revisiones y auditoría | `IMPLEMENTED_AND_UNIT_CONTRACT_TESTED; XE_FAILURE_INJECTION_PENDING` |
| CAT-R1-05 idempotencia, concurrencia e historia | `IDEMPOTENT_RETRY_IMPLEMENTED; CONCURRENT_XE_AND_REOPEN_PENDING` |
| CAT-R1-06 vínculos canónicos de campos 03–39 | `UNIT_TESTED; PHYSICAL_XE_PENDING` |
| CAT-R1-07 ausencia de borrado institucional implícito | `IMPLEMENTED_FAIL_SAFE; CROSS_MODULE_REFERENCE_AUDIT_PENDING` |
| CAT-R1-08 diseño aprobado congelado | `NO_FRONTEND_FILES_CHANGED; VERIFIED_BY_DIFF` |
| C60-R1-09 publicación gobernada de funciones, parámetros y fórmulas | `NOT_EXECUTED_IN_THIS_INTERVENTION` |
| C60-R1-10 una evaluación sintética coherente por los seis bloques | `NOT_EXECUTED` |
| C60-R1-11 trazabilidad funcional 82 campos / 34 fórmulas | `REUSED_EVIDENCE_NOT_RECERTIFIED_HERE` |
| C60-R1-12 PDF/Excel de esa misma evaluación | `NOT EXECUTED` |

## Límites y protección

`MP01_REAL=NOT_MODIFIED`; `ORACLE_INSTITUTIONAL=NOT_MODIFIED`; `MAIN=NOT_MODIFIED`; `PRODUCTION=NOT_MODIFIED`; `EXCEL_ORIGINAL=NOT_MODIFIED`; `FORMULAS=NOT_MODIFIED`; `PUBLISHED_CATALOGS=NOT_MODIFIED`; `ISSUE61=NOT_MODIFIED`.

La migración 55 es necesaria en el esquema de desarrollo que use esta versión del backend. Se conserva como transición explícita y no se autoejecuta. Se debe aplicar y probar solo en el esquema de desarrollo/Oracle XE autorizado; esta intervención no abrió ni modificó Oracle institucional. La aceptación funcional, la prueba Oracle, el navegador real y la certificación integral siguen pendientes.

```ini
PROJECT=RIESGO_LAVADO
AGENT=COD
ISSUE=60
BRANCH=desarrollo
BASE_SHA=d6c4240fe3737211e5110ac782dc83c4b42e2be8
SOURCE_CODE_SHA=d99e8d0c
EVIDENCE_COMMIT_SHA=PENDING
BACKUP_LOCAL_VERIFIED=REPORTED_PRIOR_INTERVENTION_NOT_RECHECKED
UI_LAYOUT_UNCHANGED=YES_NO_FRONTEND_FILES_CHANGED
QUALITY_GATE_RUN_ID=PENDING_PUSH
QUALITY_GATE_STATUS=PENDING
GITHUB_EVIDENCE_INDEX_URL=https://github.com/jmejia31/RIESGO_LAVADO/blob/desarrollo/docs/certificaciones/INDEX.json
GITHUB_SIGNOFF_URL=PENDING_INDEPENDENT_REVIEW
GITHUB_REMOTE_VERIFIED=PENDING_PUSH
SECURITY_SCAN=PENDING_EXACT_SHA_GATE
REVIEW_READY=NO_ORACLE_BROWSER_AND_C60_REMAINDERS_PENDING
OWNER_ACCEPTANCE=PENDING
```

## Hallazgos de Quality Gate y correcciones

1. Run [47044840379](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/47044840379), SHA `d45548f44caa5bfe29d5272fbba1782d1815bc37`, terminó `FAILURE`: prueba Oracle XE `CatalogosBiblioteca_RecuperaInicialesPersisteNuevosYCreceEnVersionesYFamilias` reportó `ORA-00907` en `LeerCatalogosBibliotecaAsync`. Causa: sintaxis `FETCH FIRST` no soportada por Oracle XE 11.2.
2. Run [47045963087](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/47045963087), SHA `ad937aaaac004eb4247dc9f2df8eb4b1786b78e7`, terminó `FAILURE`: el mismo escenario reportó `ORA-00904: "C"."CAT_ID": invalid identifier`. Oracle 11 no permite esa correlación desde la vista derivada usada en el primer arreglo.

El código más reciente reemplaza ambas consultas. El listado de biblioteca usa una unión a una subconsulta con `ROW_NUMBER() OVER (PARTITION BY ... ORDER BY CREV_VERSION DESC)`; la lectura individual utiliza `MAX(CREV_VERSION)` correlacionado por catálogo. Se agregó prueba contractual que bloquea `FETCH FIRST` y revisa ambas formas. La prueba local `MatricesRiesgosRepositorySqlContractTests` pasó `10/10`; esto no sustituye la prueba física Oracle XE.

`SOURCE_CODE_SHA=b26e4d5d62098fccf0de37e9680a981eec8ce242`; commit de código aún no publicado al registrar esta actualización. El Quality Gate que ejecuta el cambio actual sigue pendiente. Los dos runs fallidos anteriores no se consideran certificación.