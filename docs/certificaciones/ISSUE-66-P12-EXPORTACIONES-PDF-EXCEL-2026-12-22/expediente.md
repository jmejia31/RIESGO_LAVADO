# Issue #66 — P12 Exportaciones PDF y Excel

> **Adenda de estado posterior — COD, P14, 2026-12-22:** La corrección de prueba y el Gate [51115818562](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/51115818562) sobre `2f81ac1a14a0547b551d4d83441941f97a48b000` supersedieron los Gate rojos anteriores. El Gate terminó `SUCCESS` (58/58 pasos); Block 6 Oracle XE registró 9 PASS, 0 FAIL y 1 skip esperado, y `P10_HistoricalVersionAndLinkedRowsRemainBoundToTheirEvaluationAndTypedAncestor` pasó con sus tokens de relaciones/histórico. Javier registró la aceptación funcional de P12 en la orden #7962200609. Estado reconciliado: `P12_GATE=SUCCESS`; `P12_OWNER_FUNCTIONAL_ACCEPTANCE=ACCEPTED`; `P12_CLOSED=NO` hasta revisión independiente de CHAT, que no se atribuye en esta adenda. Los estados históricos más abajo describen cada intervención al momento en que se escribió; esta nota aclara cuál es la evidencia técnica vigente. No se reejecutó ninguna suite para P14.

**Autor:** COD (implementación P12) / ANTIG (resolución correctiva Gate `51108453860` → Gate VERDE `51115818562`, `#7959483088`)
**Fecha local:** 2026-12-22 (America/Tegucigalpa; UTC-06:00)
**Rama:** `desarrollo`
**Estado de este expediente:** `READY_FOR_INDEPENDENT_REVIEW; READY_FOR_OWNER_UAT; P12_CLOSED=NO`
**P13:** `NOT_AUTHORIZED`

## Diagnóstico forense UAT `EVA-115` (`#7961238743`, 22/12/2026 11:45 — ANTIG · `NO_CHANGE`)

- **Orden atendida:** [Issue #66, comentario #7961238743](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-7961238743).
- **Respaldo reversible previo:** `database_custodia_local/Respaldos/Issue-66-Punto-12/issue66-p12-uat-fix-20261222.bundle` (`git bundle verify` PASS, ref `892b1ad969acd4e8c196811633d232fd468ffc69`, SHA-256 `E936576B73554ED44792FFCEADABB63C2DCC57D5B3E97A5F3E029C512B864CD8`).
- **Causa raíz demostrada (despliegue local obsoleto — `CODE_CHANGE=NO_CHANGE`):**
  1. **Proceso API activo en `localhost:5043`:** `PID 59440` (`dotnet run`, iniciado `21/12/2026 21:36:02`) → `PID 27472` (`dotnet exec C:\RIESGO_LAVADO\backend\RL.API\bin\Debug\net10.0\RL.API.dll`, iniciado `21/12/2026 21:36:25`).
  2. **Binario cargado en memoria:** `C:\RIESGO_LAVADO\backend\RL.API\bin\Debug\net10.0\RL.API.dll` con fecha de compilación **`21/12/2026 21:36:22`** (`4,017,664` bytes) — **11 horas ANTES** del primer commit de P12 (`65574735`, `22/12/2026 08:31:38`).
  3. **Comportamiento del código compilado el `21/12/2026` (`89c22a42`):** en esa revisión previa a P12, `MatricesRiesgosReportesController.ExportarEvaluacionesConsolidadasAsync` aún llamaba al exportador heredado de 82 campos (`CrearExcelMatrizCompletaAsync` / `CrearPdfMatrizCompletaAsync`), produciendo exactamente la hoja `"Matriz Consolidada"` de 82 columnas y el PDF institucional de 3 páginas observados por Javier a las `11:39`. Mientras tanto, el modal **Ver** ya mostraba las 3 secciones y 9 campos de `EVA-115` porque P07/P08 sí estaba compilado en el binario del `21/12/2026`.
  4. **Proceso frontend en `localhost:4200`:** `PID 58856` (`ng serve -o`, iniciado `21/12/2026 21:36:08`).
- **Auditoría de trazabilidad del código vigente en `desarrollo` (`2f81ac1a` / Gate [51115818562](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/51115818562) `58/58 PASS`):**
  - Botones `descargarConsolidado('excel'|'pdf')` (`matrices-riesgos.component.html:385–390`, `matrices-riesgos.component.ts:2677–2726`) invocan `GET /api/matrices-riesgos/reportes/evaluaciones-consolidadas.xlsx/.pdf` con el snapshot exacto de filtros aplicados (`consultaConsolidadoAplicada`, `incluirOpciones: false`).
  - `MatricesRiesgosReportesController.ExportarEvaluacionesConsolidadasAsync` (L118–270) usa `ListarEvaluacionesConsolidadasParaExportacionAsync`, `_proyeccionesDinamicas.GetManyAsync` (misma proyección P07 que **Ver**) y `_relaciones.ReadManyAsync`; `DynamicEvaluationProjectionMapper.EsContratoInstitucional82Acreditado` exige anclajes canónicos `10` + `11` y `>= 4` campos canónicos, devolviendo `false` para un formulario genérico de 3 secciones / 9 campos, por lo que `MatricesRiesgosReportExportService.CrearExcelEvaluacionesConsolidadasAsync` / `CrearPdfEvaluacionesConsolidadasAsync` exportan exclusivamente sus 3 secciones y 9 campos sin fallback a 82.
- **Acción tomada conforme a `#7961238743`:** cero cambios innecesarios de código, cero relanzamientos innecesarios de CI y cero reinicios forzados sobre la instancia local activa del propietario. Javier debe detener y reiniciar `dotnet run` (recompilando `RL.API.dll` desde `desarrollo` vigente) y recargar/reiniciar `ng serve`, y repetir UAT sobre `EVA-115`. `P12_CLOSED=NO` hasta nueva UAT expresa de Javier; `P13=NOT_AUTHORIZED`.

## Resultado vigente — resolución correctiva P12 y Quality Gate VERDE `51115818562` (ANTIG)

- **Orden atendida:** [Issue #66, comentario #7959483088](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-7959483088).
- **HEAD base recibido / SHA efectivo:** recibido `05d0890ab7e7bc0dfbf3031a18209f33f516d035` (`Gate 51108453860 FAILURE`); **`SOURCE_CODE_SHA=2f81ac1a14a0547b551d4d83441941f97a48b000`** (único archivo: `backend/RL.API.Tests/Features/MatricesRiesgos/InstitutionalProjectionOracleIntegrationTests.cs`).
- **Diagnóstico demostrado (sin defecto productivo en PDF):**
  - En `MatricesRiesgosReportExportService.CrearPdfEvaluacionesConsolidadasCore` (líneas 509–511), la tabla de relaciones vinculadas (`AUTOMONITOREO`, etc.) renderiza `"Entidad ID"` en una columna de peso `1.1 / 10.9` en horizontal a `7.5 pt` (~13–14 caracteres por línea).
  - `InstitutionalPdfDocument.AddTable` (líneas 206–214) envuelve valores largos mediante `Wrap(...)` y emite cada línea en operadores `(...) Tj` consecutivos con `/Encoding /WinAnsiEncoding`, **sin truncar ni omitir ningún dígito** del ID de 15 dígitos (`monitorA`, p. ej. `883406877252287`).
  - La línea 1815 del test leía bytes crudos con `Encoding.Latin1.GetString(...)` buscando subcadenas literales sin extraer ni reensamblar operadores `Tj`, por lo que `monitorA` (15 dígitos envueltos en dos líneas `Tj`) fallaba en línea 1828 aunque los datos físicos estuvieran íntegros en el PDF.
- **Corrección mínima aplicada (`2f81ac1a`, cero cambios productivos):**
  - Se reutilizaron los helpers aprobados del mismo archivo (`WinAnsiEncoding`, `ReadPdfTextItems`, `CompactPdfText`, empleados también en la paridad física de 2,006 fórmulas) conservando la validación de cabecera `%PDF-1.4` y pie `%%EOF`, extrayendo todos los ítems `Tj` físicos y verificando íntegramente `Estado V1`, `Estados nuevos`, `Activo V1`, `En revisión V2, Cerrado V2`, `evaluationA`, `evaluationB`, `Control A`, `Plan A`, `Actividad A1`, `ALERTA_A`, `p10-a1.pdf`, `monitorA`, `monitorB`, `Orden de exportación` y la ausencia de `EVI_RUTA`, `EVI_HASH` y `BLOCK12-FIXTURE`.
- **Quality Gate integral certificado:** [51115818562](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/51115818562) sobre `2f81ac1a14a0547b551d4d83441941f97a48b000` — **`completed / success`**:
  - `Detect CI scope and validate control files`: `completed / success` (`6/6 PASS, 2 SKIP`).
  - `Validator, analyzers, build, tests, coverage, E2E and containers`: `completed / success` (**`58/58 PASS, 0 FAIL, 0 SKIP`**).
  - `Run Block 6 canonical projection against disposable Oracle XE`: **`Total tests: 10, Passed: 9, Failed: 0, Skipped: 1`** (1 skip esperado de `WorkflowAllowsAndAuditsAllThirtyDirectedStateChangesOnLocalXe`, ejecutado en su propio paso Block 12); `Passed P10_HistoricalVersionAndLinkedRowsRemainBoundToTheirEvaluationAndTypedAncestor [969 ms]`, `P10_XE_HISTORY_EXACT_VERSION_AND_CATALOG_PINS=PASS`, `P10_XE_RELATIONS_EVALUATION_CONTROL_PLAN_ACTIVITY_MONITOR_EVIDENCE=PASS`, `P10_XE_READS_PRESERVE_JSON_HASH_AND_RELATION_COUNTS=PASS`, `P10_XE_SYNTHETIC_ORPHAN_FIXTURE_CONSTRAINTS_RESTORED=PASS`.
  - `BLOCK12_ORACLE_59_IDENTITY_DB_API_CONSOLIDATED=59/59`, paridad física de 5 pares PDF/Excel, pruebas backend/Angular, Playwright E2E, `SECURITY_SCAN=PASS` y contenedores no-root PASS.
- **Límite del workflow CI y no repetición local:** `quality-gates.yml` ejecuta el job obligatorio completo ante cada push a `desarrollo`; no se ejecutaron builds, lint, tests, Docker, Oracle XE ni Playwright locales.

## Resultado previo — corrección de nombres de hojas (COD)

Esta sección reemplaza los estados de prueba anteriores de este expediente.

- **HEAD de código publicado:** `c998c3b2008afc02650936d874314b7b14ef216e`; rama local y remota `desarrollo` coinciden.
- **Causa raíz demostrada:** el nombre de hoja de cada colección P10 pasaba por `CrearNombreHoja`, que lo trataba como una familia versionada y reservaba caracteres para un sufijo que no correspondía. Para `ACTIVIDAD`, el límite de 31 caracteres de Excel recortaba la última letra; la aserción del fixture detectó una pérdida real de identidad legible.
- **Corrección mínima:** `MatricesRiesgosReportExportService` usa ahora `CrearNombreHojaRelacion`, que conserva completo el tipo de entidad para los tipos P10 existentes, limita el nombre a 31 caracteres y agrega un índice determinista con resolución de colisión. La aserción `Relaciones_ACTIVIDAD_` sigue intacta. Commit: `c998c3b2008afc02650936d874314b7b14ef216e`.
- **Respaldo previo al delta:** bundle local recuperable del HEAD `7f18067dad35c2f073c470a382661858a478c74b`; `git bundle verify` confirmó historial completo y ref recuperable. SHA-256 `75284492504EFA218208C49DA6B2C908B4B2AFE100DCE0A09008F72499841E00`. El respaldo remoto inicial se conserva en `respaldo/issue-66-p12-20261222` (`89c22a42957429a08e6374bd99d4282d0d60383e`).

| Ejecución | SHA | Resultado verificable |
|---|---|---|
| [51098635266](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/51098635266) | `7f18067dad35c2f073c470a382661858a478c74b` | `FAILURE`: suite general backend 1706 PASS/19 SKIP/0 FAIL; el control Oracle XE Block 6 falló en `InstitutionalProjectionOracleIntegrationTests.cs:1783` porque el nombre de hoja de ACTIVIDAD se truncó. |
| [51104356831](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/51104356831) | `c998c3b2008afc02650936d874314b7b14ef216e` | `FAILURE` ajeno a P12: suite general backend 1706 PASS/19 SKIP/0 FAIL; E2E H08 excedió 30 s y terminó con `apiRequestContext.get: Target page, context or browser has been closed`. Por ello, el paso posterior del control Oracle XE Block 6 quedó **SKIPPED**. Auditoría npm completa aprobó. |

- El Gate 51104356831 **no verifica** la corrección de nombre en Oracle XE porque omitió ese paso tras el timeout H08. No se declara P12 aprobado ni se atribuye PASS a la exportación física corregida en ese escenario.
- No se inició otra ejecución ni se reintentó el job: `quality-gates.yml` no expone un modo focalizado para ese control y su job único volvería a ejecutar suites aprobadas. Por la instrucción de no repetir trabajo ya aprobado, la verificación focal queda pendiente hasta que exista una ejecución focal autorizada que no repita esas suites.
- No se ejecutaron pruebas, build, lint, Oracle XE, Docker, HTTP ni Playwright localmente. La publicación de código sí activó los dos Gate automáticos consignados arriba; no hubo ejecuciones manuales adicionales.
- Solo cambió `backend/RL.API/Features/MatricesRiesgos/Application/MatricesRiesgosReportExportService.cs` en el delta correctivo. `git diff --check` pasó. Sin cambios en Oracle institucional, API, permisos, motor, datos, frontend, `main` o producción.
- **Cierre:** corrección de código publicada; `P12=NOT_CERTIFIED`, verificación XE focal pendiente, UAT Javier y revisión independiente CHAT pendientes, `P13=NOT_AUTHORIZED`.

## Identidad, respaldo y límites

- Orden ejecutada: [Issue #66, comentario 7953060901](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-7953060901).
- SHA base local y remoto confirmado: `89c22a42957429a08e6374bd99d4282d0d60383e`.
- Quality Gate base: [50974603597](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50974603597), `SUCCESS` para la base anterior. No se atribuye ese resultado al código P12.
- Ref de respaldo remoto verificada por `git ls-remote`: `respaldo/issue-66-p12-20261222` → `89c22a42957429a08e6374bd99d4282d0d60383e`.
- Bundle local completo: `git bundle verify` confirmó que contiene `refs/heads/desarrollo` en el SHA base y el historial completo. SHA-256: `056511ED2750C9BAFE331DDA618EC0E6DD69D96CA689F6AF792970CBFD968B87`. Para recuperación, verificar el bundle y clonar su ref `desarrollo` en un directorio vacío; conservar el checkout actual y no usar `reset --hard`.
- El checkout siguió en `desarrollo`, sin divergencia con `origin/desarrollo` al comenzar. Los archivos locales no relacionados permanecieron fuera del stage.
- **Cambios prohibidos realizados:** ninguno en Oracle institucional, DDL/DML, `main`, producción, formularios, recursos de cálculo, permisos o motor matemático.

## Diseño e implementación original P12 (registro de la fase inicial)

Las descargas de Evaluaciones Consolidadas ya tenían una consulta de exportación sin paginación, con los filtros de la consulta aplicada. Sin embargo, los endpoints del controlador enviaban todas las filas al contrato institucional fijo de 82 campos. Ese contrato no describe formularios dinámicos como Prueba v2 ni conserva sus definiciones históricas exactas. P07 ya disponía de la proyección dinámica versionada, pero P06 no la consumía al exportar.

El commit de código `655747358e9884158d88bbaf544b338eb91d4bf2` incorpora la proyección P07 exacta para cada `EVA_ID`; conserva P08 de 82 campos únicamente cuando la definición acredita ese contrato y carga las relaciones P10 por lote para esas mismas evaluaciones. Los archivos se agrupan por `(FAM_ID, VER_ID)`, cada grupo usa solo su esquema y la generación falla cerrada ante una identidad, versión, esquema o relación incompleta o inconsistente. Los datos matemáticos se leen de los cálculos persistidos; no se recalculan.

## Mapa técnico y evidencias de código

| Componente | Símbolos/rutas | Papel en P12 |
|---|---|---|
| Frontend existente, sin cambios | `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.ts:2701-2705`; `data-access/matrices-riesgos.service.ts:627-640` | Descarga PDF/XLSX desde el snapshot aplicado de la pestaña consolidada; serializa los filtros sin opciones accesorias. |
| Consulta de exportación | `MatricesRiesgosAppService.ListarEvaluacionesConsolidadasParaExportacionAsync` (`backend/RL.API/Features/MatricesRiesgos/Application/MatricesRiesgosAppService.cs:644-646`); `MatricesRiesgosRepository.ListarEvaluacionesConsolidadasParaExportacionAsync` (`.../Persistence/MatricesRiesgosRepository.cs:2912-2924`) | Mantiene criterios y orden del filtro y omite la paginación visual. El controlador exige `Items.Count == TotalEvaluaciones`. |
| Protección HTTP | `MatricesRiesgosReportesController` (`backend/RL.API/Features/MatricesRiesgos/MatricesRiesgosReportesController.cs:12-17, 89-108`) | Conserva autenticación, módulo 10, alcance de registrador y auditoría en rutas PDF/XLSX. |
| Preparación por evaluación | `ExportarEvaluacionesConsolidadasAsync` (`.../MatricesRiesgosReportesController.cs:106-254`) | Usa la identidad de sesión, `IDynamicEvaluationProjectionService.GetManyAsync` y `IInstitutionalProjectionReadRepository.ReadManyAsync`; verifica el conjunto exacto de IDs y que riesgo/ancestro coincidan. La resolución dinámica usa el `OracleDbContext` y logger existentes en el controlador, siguiendo el patrón de `InstitutionalProjectionController`; no cambia el registro P06 protegido en `Program.cs`. Solo envía al lector P08 los IDs que acreditan el contrato institucional 82. |
| Exportador existente | `CrearExcelEvaluacionesConsolidadasAsync`, `CrearPdfEvaluacionesConsolidadasAsync`, `CrearGrupos`, `CrearRegistrosRelacionados`, `EnsureExcelLimits`, `EnsureExcelSheetText` (`backend/RL.API/Features/MatricesRiesgos/Application/MatricesRiesgosReportExportService.cs:145-190, 191-519, 521-721, 922-986`) | Mantiene el exportador institucional y añade el formato dinámico consolidado, agrupamiento, validaciones físicas, protección de XML e integridad de relaciones. Las rutas legacy `consolidado.xlsx/.pdf` permanecen intactas. |
| P08/P10 en lote | `InstitutionalProjectionReadRepository.ReadManyAsync` y `ReadMonitoringBatchAsync` (`backend/RL.API/Features/MatricesRiesgos/Persistence/InstitutionalProjectionReadRepository.cs:37-94, 218-302`) | Conserva la lectura acotada por lote/IDs y expone el historial de automonitoreo en la proyección interna. No consulta ni modifica datos fuera de los IDs de exportación. |
| Resolución de proyección | `InstitutionalProjectionController` y `MatricesRiesgosReportesController` | Reutiliza el `OracleDbContext` registrado y el fallback dinámico que ya emplea P07; `Program.cs` se conserva con el hash protegido del paquete QA P06. |

## Matriz de requisitos y estado de evidencia

| Requisito | Implementación y prueba prevista | Evidencia al preparar el push |
|---|---|---|
| Exportar todas las filas autorizadas, mismo orden e IDs | Consulta sin paginar, control total/filas y resumen con referencia de hoja/fila. | Código revisado; pruebas nuevas `FifteenFilteredEvaluations_ArePresentInTheExportNotOnlyTheVisiblePage` y escenarios Excel/PDF pendientes de CI. |
| Aislar familia y versión, incluida versión histórica | Hojas/secciones por FAM_ID+VER_ID; verificación exacta de metadatos, firma del esquema e IDs. | Pruebas físicas mixed-family/historical y el fixture Oracle XE sintético P10 están agregados; **no ejecutados localmente**. |
| Mantener contrato institucional de 82 campos | Solo se usa P08 cuando P07 marca `EsContratoInstitucional82`; orden validado contra el catálogo acreditado. | Prueba `InstitutionalContract_UsesOnlyTheAccreditedOrdered82FieldProjection` y extracción Oracle XE sintética pendientes de CI. |
| Formularios genéricos con distintos tamaños | Los campos se extraen por sección/orden; los estados de campo se presentan aparte del valor tipado. | Teoría física para 10, 15, 25 y 150 campos pendiente de CI. |
| Colecciones P10 completas y vinculadas | Controles, planes, actividades, automonitoreos, alertas, controles de monitoreo y evidencias se exportan con EVA_ID, entidad, padre/ordinal, campos, estado y procedencia. Las evidencias incluyen nombre y fecha, no contenido binario, ruta física ni hash. | El test Oracle XE sintético crea relaciones para dos evaluaciones, genera PDF/XLSX físicos y coteja asociaciones y contenido; pendiente de CI. |
| Tipos, Unicode, null/vacío/cero/false/no aplica e injection | Valor tipado + presentación + estado; texto de usuario en celdas inline string; se valida límite/Unicode XML y se falla sin truncar. | Pruebas físicas, fórmula como literal, caracteres XML inválidos y límite Excel pendientes de CI. |
| PDF legible y paginado | Usa el documento institucional, separa versiones, conserva EVA_ID en tablas y divide valores largos en filas continuadas. | Extracción de PDF multipágina con 150 campos y fixture Oracle XE, pendientes de CI. Aceptación visual manual de Javier, pendiente. |
| Multiusuario/BOLA/privacidad | Las autorizaciones y el alcance P11 permanecen en el controlador/consulta; las proyecciones y relaciones reciben el user ID efectivo y los IDs de resultados autorizados. No se incluyen rutas, hashes ni archivos privados. | Suites de regresión P11 y batch existentes más los tests de exportación se delegan a GHA; aún no ejecutados para este SHA. |
| Paridad institucional previa | Los cinco pares institucionales, exportadores legacy y pruebas de paridad existente no se alteran. | Control `Certify 5 institutional PDF/Excel report pairs physical parity` del workflow aplicable; pendiente de GHA. |

## Pruebas y controles

**Ejecutado en esta intervención:** inspección del código y diffs; `git diff --check` aprobó sin errores (Git informó solo conversión LF/CRLF); verificación del HEAD local/remoto, respaldo remoto, `git bundle verify` y SHA-256.

**No ejecutado localmente por orden:** pruebas, compilaciones, restore, lint, Docker, Oracle XE, Playwright y llamadas HTTP. No se afirma integración o aprobación local.

**Resultado del primer Quality Gate:** [51084112577](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/51084112577), SHA `1c5aa663bac9126fcac763100dd7e216c3010591`, terminó `FAILURE` antes de ejecutar las suites. `tools/p06-qa-runner.ps1 -Mode PREFLIGHT` encontró `PACKAGE_HASH_MISMATCH` en el hash protegido de `backend/RL.API/Program.cs`, porque el primer delta había añadido allí tres registros de DI. El paso de auditoría npm completa quedó `skipped` como consecuencia del preflight fallido; este Gate no reporta una vulnerabilidad npm ni un resultado de auditoría completa. El baseline anterior `50974603597` sí había aprobado su propio SHA.

**Resultado del segundo Quality Gate:** [51085456711](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/51085456711), SHA `c0aa5c208a6f163a52fff7cd8865c32df22d4127`, terminó `FAILURE` por `CS1061` en `MatricesRiesgosReportExportService.cs`: `fields` es `List<IReadOnlyList<string>>` y el código consultaba `.Length`. El paso de hash P06 y las auditorías npm de producción y árbol completo aprobaron en esta corrida. La compilación se detuvo antes de las pruebas y Oracle XE sintético; no se informan conteos de tests ni extracción física aprobada.

**Correcciones de causa raíz:** commit `56ef7edc15eae895bfc4601ad3e66d960984facb` elimina los cambios de DI en `Program.cs` y resuelve la proyección desde `MatricesRiesgosReportesController` usando el mismo mecanismo de fallback ya presente en `InstitutionalProjectionController`. El manifiesto protegido P06 no se modificó. El segundo fallo real se corrigió en `b62c4024687fa22df66520462140bf46125d79fb`, cambiando `fields.Length` por `fields.Count`. El nuevo Gate de ambos correctivos está pendiente; no se atribuyen pruebas de integración ni aprobación a las dos corridas previas.

**Suites requeridas en el Gate correctivo:** `MatricesRiesgosPhase11ReportExportTests`, `MatricesRiesgosBatchExportTests`, `MatricesReportParityPhysicalExtractionTests`, `InstitutionalProjectionBatchServiceTests`, nuevas pruebas P12 e `InstitutionalProjectionOracleIntegrationTests` contra Oracle XE sintético aislado. Conteos, resultado de seguridad, extracción física de artefactos y URL exacta se consignarán en el comentario final de Issue #66.

## Límites, riesgos y UAT

- No se verificó aquí un formulario institucional de 82 campos contra Oracle institucional; el Gate usa únicamente fixtures sintéticos de XE y preserva el contrato previamente acreditado.
- Los historiales se consumen por ID de versión persistido. No se reconstruyen evaluaciones, campos ni cálculos históricos ausentes.
- Las hojas Excel respetan límites físicos y no truncan textos: una entrada que exceda un límite produce fallo cerrado, nunca un archivo anunciado como completo.
- Pendiente de Javier: descargar PDF y Excel desde la pestaña Consolidada con una evaluación Prueba v2 y una versión LA/FT histórica autorizadas; comparar filtros, EVA_ID, orden, columnas/campos y valores, totales, legibilidad/paginación y ausencia de datos técnicos privados. No crear ni publicar datos institucionales.
- Pendiente de CHAT: revisión independiente de CI y expediente. No se declara aceptación ni cierre de P12.

## Continuidad

`SOURCE_CODE_SHA=2f81ac1a14a0547b551d4d83441941f97a48b000`
`EVIDENCE_COMMIT_SHA=RECORDED_IN_FINAL_ISSUE_HANDOFF`
`GITHUB_REMOTE_VERIFIED=TRUE`
`QUALITY_GATE=51115818562_SUCCESS_58_OF_58_PASS (previos historicos: 51084112577, 51085456711, 51087579215, 51089777719, 51092702368, 51098635266, 51104356831, 51108453860)`
`SECURITY_SCAN=PASS_ON_51115818562`
`REVIEW_READY=READY_FOR_INDEPENDENT_REVIEW; READY_FOR_OWNER_UAT`
`P12=READY_FOR_INDEPENDENT_REVIEW; P12_CLOSED=NO; OWNER_UAT_PENDING; CHAT_REVIEW_PENDING`
`P13=NOT_AUTHORIZED`
