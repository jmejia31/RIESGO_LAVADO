# Issue #60 — Persistencia de la biblioteca institucional de catálogos

**Autor:** COD (CODEX)
**Fecha local:** 2026-12-02 23:40 -06:00
**Rama objetivo:** `desarrollo`
**Base:** `d6c4240fe3737211e5110ac782dc83c4b42e2be8`
**SOURCE_CODE_SHA:** `845563ae46aa469a0bc7416e96b5a4ae939c6a72` (código y expectativa de prueba actual)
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
SOURCE_CODE_SHA=613af48deedeccc568da7809470de58b78f04410
EVIDENCE_COMMIT_SHA=4ac7179ac169bc7f97dfdba566e8fee99ed436a7
BACKUP_LOCAL_VERIFIED=REPORTED_PRIOR_INTERVENTION_NOT_RECHECKED
UI_LAYOUT_UNCHANGED=YES_NO_FRONTEND_FILES_CHANGED
QUALITY_GATE_RUN_ID=47050550982
QUALITY_GATE_STATUS=SUCCESS_FOR_SOURCE_CODE_SHA; MATRICES_XE=9_OF_9_PASS
GITHUB_EVIDENCE_INDEX_URL=https://github.com/jmejia31/RIESGO_LAVADO/blob/desarrollo/docs/certificaciones/INDEX.json
GITHUB_SIGNOFF_URL=PENDING_INDEPENDENT_REVIEW
GITHUB_REMOTE_VERIFIED=YES; ORIGIN_DESARROLLO_AT_59f77845db01c4202a622f6e8a1632722bc6befb
SECURITY_SCAN=QUALITY_GATE_DEPENDENCY_AUDIT_PASS; NO_SEPARATE_SCAN
REVIEW_READY=NO_ORACLE_BROWSER_AND_C60_REMAINDERS_PENDING
OWNER_ACCEPTANCE=PENDING
```

## Hallazgos de Quality Gate y correcciones

1. Run [47044840379](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/47044840379), SHA `d45548f44caa5bfe29d5272fbba1782d1815bc37`, terminó `FAILURE`: prueba Oracle XE reportó `ORA-00907` en `LeerCatalogosBibliotecaAsync`; la sintaxis `FETCH FIRST` no es compatible con Oracle XE 11.2.
2. Run [47045963087](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/47045963087), SHA `ad937aaaac004eb4247dc9f2df8eb4b1786b78e7`, terminó `FAILURE`: el mismo escenario reportó `ORA-00904: "C"."CAT_ID": invalid identifier`; Oracle 11 no acepta esa correlación desde la vista derivada.
3. Run [47046917238](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/47046917238), SHA `1eb47836ee1e07662573d5f25131a9c0f2ba5ccc`, superó ambas consultas SQL y falló en la expectativa de inmutabilidad: esperaba el catálogo 10 dentro de la versión creada antes de aprobar ese catálogo (1 esperado, 0 real). La biblioteca mantuvo correctamente congelado el snapshot histórico; se corrigió la expectativa a cero y se explicó la cronología en la prueba.

El código más reciente lee la revisión vigente con una unión analítica `ROW_NUMBER()` y usa `MAX(CREV_VERSION)` para consulta individual. La prueba SQL bloquea `FETCH FIRST`. Validación local post-fix: 10 contratos PASS; el test Oracle XE está descubierto, pero quedó SKIP por falta de XE local. Este resultado no sustituye la ejecución física en CI.
`SOURCE_CODE_SHA=845563ae46aa469a0bc7416e96b5a4ae939c6a72`; la aserción histórica ahora espera cero y documenta el motivo. Prueba local: 10 contratos PASS y el test XE se descubre pero queda SKIP sin Oracle local. Nuevo Quality Gate aún pendiente; los tres runs anteriores no se consideran certificación.
## Adenda de continuación — 2026-12-03

**SOURCE_CODE_SHA:** `613af48deedeccc568da7809470de58b78f04410`
**Commits de código:** `9991d2d5027c4777dee2e47b8213ad8eddfb0bf8`, `613af48deedeccc568da7809470de58b78f04410`
**Quality Gate:** [47050550982](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/47050550982), SHA exacto `613af48deedeccc568da7809470de58b78f04410`; GitHub API confirmó `completed/success`, ambos jobs completados correctamente.

### Ajuste ejecutado y prueba local

El guardado de borrador compara snapshots viejos/nuevos. Persiste únicamente adiciones o modificaciones reales; omitir un snapshot del JSON sigue sin interpretarse como borrado global. La recuperación de MP01 v1 solo se consulta cuando cambia o se agrega un catálogo canónico y sigue funcionando como recuperación inicial. Un cambio de texto/sección o un catálogo personalizado no activa el bootstrap heredado. Se mantiene la validación de asociaciones canónicas y las operaciones de catálogos siguen en la transacción de guardado.

Prueba focal después de este ajuste: `MatricesRiesgosRepositorySqlContractTests`, Release, `10 PASS / 0 FAIL / 0 SKIP`. `git diff --check`, validador documental (274 Markdown/293 enlaces), validador de estructura (118 rutas/1,374 archivos) y hook de skills (14 PASS) pasaron localmente. No se ejecutó XE local.

El run `47050550982` terminó `SUCCESS` para los dos jobs. La suite general registra `SKIP` para integraciones sin entorno XE; después, el paso dedicado `Certify Matrices repository tests against disposable Oracle XE` estableció `RL_ORACLE_INTEGRATION_REQUIRED=true` y ejecutó esa clase: `9/9 PASS / 0 SKIP`, incluyendo `CatalogosBiblioteca_RecuperaInicialesPersisteNuevosYCreceEnVersionesYFamilias`. Esto acredita el fixture XE sintético de biblioteca y crecimiento, no la recuperación de los catálogos manuales reales ni un escenario de navegador/API. El gate también pasó pruebas independientes de otros bloques y cálculos workbook de 34 fórmulas/2,006 proyecciones, que no sustituyen una evaluación única de seis bloques ni sus exportaciones.

### Estado de aceptación

| Criterio | Evidencia en esta continuación | Estado |
| --- | --- | --- |
| CAT-R1-01 biblioteca independiente | Implementación previa en el SHA base publicada; no re-ejecutada aquí | `IMPLEMENTED; INTEGRAL_XE_PENDING` |
| CAT-R1-02 fixture sintético 9/97 | Run 47050550982, paso XE dedicado: suite Matrices `9/9 PASS`, incluye recuperación del fixture sintético | `PASS_SYNTHETIC_XE; REAL_SOURCE_RECONCILIATION_PENDING` |
| CAT-R1-03 crecimiento/reutilización | Prueba de repositorio XE pasó dentro de `9/9`; navegador/API aún no verificado | `PASS_SYNTHETIC_XE; BROWSER_PENDING` |
| CAT-R1-04 transacción/rollback | Guardas y contrato local; inyección XE del SHA actual no confirmada | `PENDING_GATE` |
| CAT-R1-05 idempotencia/concurrencia/historia | Reintento e historia cubiertos por test existente; concurrencia/fallo físico pendientes | `PARTIAL; XE_PENDING` |
| CAT-R1-06 asociaciones canónicas | Validación en guardado y pruebas previas heredadas; campo 25 físico no verificado | `PARTIAL; FIELD25_PENDING` |
| CAT-R1-07 borrado implícito | La omisión de JSON no activa persistencia ni borrado global | `IMPLEMENTED; CROSS_REFERENCE_AUDIT_PENDING` |
| CAT-R1-08 interfaz congelada | Ningún archivo frontend ni estilo/modales cambiado | `PASS_BY_DIFF` |
| C60-R1-09 a R1-12 | No ejecutados en esta continuación | `PENDING` |

No se declara aceptación funcional integral ni se cierra Issue #60. Sin navegador/API autenticados en esta continuación; no se atribuye al propietario trabajo técnico manual. Los criterios restantes requieren completar evidencia por CI/entorno sintético antes de elevar el estado.
### Fuente Excel del cliente (solo lectura)

Se abrió `C:\RIESGO_LAVADO\docs\0. Documentación del Cliente\Matrices de Riesgos.xlsx` como libro de solo lectura. SHA-256 observado: `5c3fc00864947afe1e34d3d6ffdfc6da008eaa3c8f1c6c764161014d5ef9a385`, coincidente con la huella registrada en la intervención previa. Hojas presentes: `Instructivo` (160×5), `Matriz Consolidada` (64×82), `Checklist Proveedores` (169×1), `Otras Tablas` (32×5), `Listas` (54×9), `Listas Automonitoreo` (7×4). La inspección confirmó tablas de áreas/nombres cortos, tipos de riesgo, respuesta, escalas de frecuencia/impacto, efectividad y regímenes. Algunas cadenas originales contienen el carácter de reemplazo U+FFFD (ejemplo celda `Listas!H2`), por lo que el Excel no permite recuperar fielmente esos caracteres para reemplazar los snapshots manuales. El libro original no se modificó. Esta inspección no acredita los 97 elementos completos ni el pin físico del campo 25.

### Verificación final del Quality Gate del código — 2026-12-03

La API de GitHub devolvió `head_branch=desarrollo`, `head_sha=613af48deedeccc568da7809470de58b78f04410`, `status=completed` y `conclusion=success` para run `47050550982`. Ambos jobs concluyeron `success`. El paso dedicado `Certify Matrices repository tests against disposable Oracle XE` pasó `9/9` pruebas bajo `RL_ORACLE_INTEGRATION_REQUIRED=true`; el caso `CatalogosBiblioteca_RecuperaInicialesPersisteNuevosYCreceEnVersionesYFamilias` pasó. El `SKIP` de ese mismo caso en la suite general fue complementado por esta ejecución dedicada. La auditoría npm pasó; no se ejecutó un escaneo independiente.

**Pendientes concretos:** navegador/API para recuperación, persistencia, reapertura y reutilización; pruebas de concurrencia/failure injection más allá de los casos cubiertos por la suite; reconciliación física del campo 25; publicación gobernada de funciones/parámetros/fórmulas; y evaluación sintética única de seis bloques con trazabilidad y exportaciones PDF/Excel. Issue #60 permanece `OPEN`, aceptación del propietario `PENDING`.
## Addendum COD — 2026-12-03 — elegibilidad de snapshots revisados

- Cambio publicado: MatricesRiesgosRepository ahora solo incorpora a nuevas definiciones catálogos activos con al menos un elemento activo y una revisión persistida. Un catálogo físicamente activo pero sin revisión no se trata como snapshot institucional reutilizable. No modifica elementos ni registros.
- Prueba de regresión local: MatricesRiesgosRepositorySqlContractTests Release, 10/10 PASS. git diff --check CRLF-aware: PASS. Hook post-commit de Agent Skills: 14 PASS.
- Quality Gate del código: https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/47058721842, COMPLETED/SUCCESS para c9d5795c10129913d4fb639c2d3356733bbd5fdc. El paso dedicado ejecutó Matrices contra Oracle XE descartable: 9/9 PASS, incluyendo CatalogosBiblioteca_RecuperaInicialesPersisteNuevosYCreceEnVersionesYFamilias; la prueba sintética de purga fue 1/1 PASS. npm audit bloqueante PASS.
- Alcance probado: fixture sintético, aislamiento Oracle XE, recuperación inicial desde MP01 sintético, 97 elementos sintéticos, crecimiento 9→10→11, reutilización en familias nuevas, asociaciones 03/14, idempotencia de reintento y preservación de snapshot histórico. No acredita IDs/contenidos físicos del MP01 real ni interacción autenticada del usuario.
- Brechas restantes de Issue #60: aprobación/versionado explícito de catálogos nuevos aún no está modelado por el esquema/CRUD (solo hay activo/inactivo y revisiones); por ello CAT-07 no está completo ni se declara que «revisión» equivalga a aprobación. Navegador real/API para crear/guardar/cerrar/reabrir, reconciliación exacta de la fuente real 9/97, bindings físicos de 25, publicación gobernada de funciones/parámetros/fórmulas, evaluación única de seis bloques con PDF/Excel y trazabilidad runtime 82/34 siguen sin evidencia aquí. La Issue continúa abierta.
- Protecciones: sin cambio frontend/UI ni datos institucionales; MP01 real, Oracle institucional, producción, main, workbook original, fórmulas, históricos e Issue #61 intactos. Los refs locales no contienen el respaldo privado local mencionado; respaldos remotos protegidos no fueron modificados.
- SOURCE_CODE_SHA=c9d5795c10129913d4fb639c2d3356733bbd5fdc; QUALITY_GATE_RUN_ID=47058721842; QUALITY_GATE_STATUS=SUCCESS; OWNER_ACCEPTANCE=PENDING; ISSUE60=OPEN.
