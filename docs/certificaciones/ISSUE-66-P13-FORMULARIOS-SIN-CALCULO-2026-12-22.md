# Expediente Técnico — Issue #66 · Punto P13: Formularios Sin Cálculos (2026-12-22)

> **Adenda de estado posterior — COD, 2026-12-22:** La orden expresa del propietario en [Issue #66, comentario #7979648128](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-7979648128) confirma aprobación funcional y visual de P13 y ordena registrar su cierre sin repetir UAT. Estado vigente: `P13_CLOSED=YES_BY_OWNER_ORDER`; evidencia de código y CI permanece en los SHAs y Gates históricos descritos abajo, incluido P13-R2 `bbd1d3af3742bf25742523713942d216b9f30442` / [51180274962](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/51180274962). Esta adenda no modifica ni sustituye la secuencia histórica de pruebas y no afirma revisión integral de CHAT. Las frases de “pendiente” que siguen documentan el estado al momento de cada intervención, no el estado vigente tras la orden del propietario.

## 1. Identificación y trazabilidad

| Campo | Valor |
|---|---|
| **Colaborador** | `ANTIG` |
| **Orden atendida** | [Issue #66 · comentario #7962200609](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-7962200609) |
| **Rama** | `desarrollo` (`main`, `PROD`, `DNP_IHSS` y Oracle institucional intactos) |
| **Baseline de partida** | `4fb2b2b4ae3d547e70855187cb640eda4216b4da` (P12 sobre `2f81ac1a`, Gate [51115818562](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/51115818562) `completed / success`) |
| **SOURCE_CODE_SHA** | `70df6ec1ac49162ff8b2d6401d8d38bac29ccf1d` (secuencia `393e17af` → `fdc43577` → `70df6ec1`, 1 archivo de pruebas Oracle XE; **0 cambios productivos y `DDL=NO`**) |
| **Quality Gates intermedios** | [51133822682](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/51133822682) (`393e17af`, `failure`: el catálogo sintético `CAT_P13_SEDE` no estaba registrado en `RL_MR_CATALOGOS`); [51139354589](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/51139354589) (`fdc43577`, `failure`: encabezado de sección PDF en mayúsculas por `AddSection`) |
| **Quality Gate final certificado** | [51144898004](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/51144898004) (`70df6ec1`) — **`completed / success`** (`Detect CI scope`: `6/6 PASS, 2 SKIP`; `Validator, analyzers, build, tests, coverage, E2E and containers`: **`58/58 PASS, 0 FAIL, 0 SKIP`**) |
| **Respaldo reversible local (custodia)** | `database_custodia_local/Respaldos/Issue-66-Punto-13/issue66-p13-baseline-20261222.bundle` (`git bundle verify` PASS, SHA-256 `D550A8BF49D8860C93E74FE57B969F3AB46DBA9254EA795299F74C8A7403C5AB`) |
| **DDL requerido** | **`DDL=NO`** (cero tablas, columnas, secuencias, vistas o migraciones nuevas) |
| **SECURITY_SCAN** | `PASS` (GitHub Actions `51144898004`) |
| **Estado** | **`READY_FOR_INDEPENDENT_REVIEW` / `READY_FOR_OWNER_UAT`** (`P13_CLOSED=NO` hasta revisión de `CHAT` y UAT de Javier; `P14=NOT_AUTHORIZED`) |

---

## 2. Auditoría de dependencias y contrato P13

La auditoría integral del código vigente confirmó que el contrato completo de **P13 — Formularios sin cálculos** ya opera sin defectos productivos:

1. **Clasificación explícita fail-closed ([`EvaluationCalculationContract.cs`](../../backend/RL.API/Features/MatricesRiesgos/Domain/EvaluationCalculationContract.cs)):** distingue `SinCalculo`, `Gobernado`, `InlineDsl`, `InstitucionalLegacy` e `Inconsistente` a partir de `VER_JSON` y vinculaciones reales, sin inferir por nombre de familia ni degradar declaraciones incompletas/rotas a `SinCalculo`.
2. **Publicación con cero recursos de cálculo ([`MatricesRiesgosAppService.cs`](../../backend/RL.API/Features/MatricesRiesgos/Application/MatricesRiesgosAppService.cs)):** `CrearFamiliaFormularioAsync`, `CrearBorradorFormularioAsync`, `PublicarVersionFormularioAsync` validan el contrato real (`FormularioValidador.ValidarDefinicionPublicableAsync`), aceptan catálogos de captura (`CAT_ROL_SEMANTICO='CAPTURA'`) con revisión `CREV` verificada y publican con `VER_HASH = SHA256(VER_JSON)` sin exigir fórmulas, funciones, parámetros, reglas, `FUS` ni pins.
3. **Ciclo completo de evaluación y persistencia ([`MatricesRiesgosAppService.cs`](../../backend/RL.API/Features/MatricesRiesgos/Application/MatricesRiesgosAppService.cs), [`MatricesRiesgosRepository.cs`](../../backend/RL.API/Features/MatricesRiesgos/Persistence/MatricesRiesgosRepository.cs)):**
   - `ValidarYCalcularEvaluacionAsync`: para `SinCalculo`, fija `EVA_CALCULOS_JSON = "{}"` y `EvaVri = EvaVrr = EvaEtp = null`, preservando el valor numérico `0` en `EVA_DATOS_JSON` sin confundirlo con `null`/no aplica.
   - `ResolverReglaVersionFormularioAsync`: retorna `null` para `SinCalculo` (no exige `RL_MR_REGLAS_CALCULO`).
   - `IntentarConstruirProyeccion`: retorna `null` cuando no hay cálculos, garantizando **cero** filas ficticias en `RL_MR_PROYECCIONES_EVALUACION`.
   - `TransicionarEstadoEvaluacionAsync`: permite `BORRADOR → EN_REVISION → APROBADA` con `0` filas en `RL_MR_PROYECCIONES_EVALUACION` registrando trazabilidad completa en `RL_MR_FLUJOS_EVALUACION`.
   - Concurrencia optimista: `ActualizarBorradorEvaluacionAsync` rechaza `EVA_VERSION_ROW` obsoleto con `HTTP 409`.
4. **Brecha cerrada en esta intervención:** se añadió certificación física real de extremo a extremo sobre Oracle XE descartable en CI en [`InstitutionalProjectionOracleIntegrationTests.cs`](../../backend/RL.API.Tests/Features/MatricesRiesgos/InstitutionalProjectionOracleIntegrationTests.cs) (`P13_ManualFormWithoutCalculationFullLifecycleAndPhysicalExportsOnLocalXe`), ejecutando el flujo real completo sin insertar fixtures sustitutivos.

---

## 3. Evidencia física verificada en Oracle XE 11.2.0.2 CI — Quality Gate [51144898004](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/51144898004)

| Criterio / Escenario | Evidencia verificada en CI (`51144898004`, `70df6ec1`) | Estado |
|---|---|---|
| **CP10 — Alta, borrador y publicación manual con 0 recursos + catálogo de captura** | `CrearFamiliaFormularioAsync` → `CrearBorradorFormularioAsync` (3 secciones, 9 campos, catálogo `CAT_P13_SEDE_*` rol `CAPTURA` con revisión `CREV` verificada) → `PublicarVersionFormularioAsync`: `VER_ESTADO='PUBLISHED'`, `VER_VIGENTE=1`, `0` filas en `RL_MR_FORMULA_USOS`, `0` pins | `PASS` |
| **Ciclo real de evaluación sin cálculo** | `CrearRiesgoAsync` → `GuardarBorradorEvaluacionAsync` (con `0` numérico explícito y código de catálogo `"TGU"`) → `ActualizarBorradorEvaluacionAsync` (`"SPS"`, `EVA_VERSION_ROW` `1 → 2`) → `PrevisualizarCalculoEvaluacionAsync` (`Listo=true`, `"{}"`, `VRI/VRR=null`) → `TransicionarEstadoEvaluacionAsync` (`BORRADOR → EN_REVISION → APROBADA`); **`0` filas en `RL_MR_PROYECCIONES_EVALUACION`**, `EVA_CALCULOS_JSON="{}"`, flujos y auditoría registrados | `PASS` |
| **Consulta consolidada, proyección dinámica y exportación física PDF/XLSX P12** | `ListarEvaluacionesConsolidadasAsync` (`TieneProyeccion=false`, `Vri/Vrr=null`), `DynamicEvaluationProjectionService.GetAsync` (`EsContratoInstitucional82=false`, `3` secciones, `9` campos, `0` preservado como `"0"`, catálogo `"San Pedro Sula"`), `.xlsx` sin hoja `"Matriz Consolidada"` con los 9 campos y `EVA_ID`, `.pdf` `%PDF-1.4`..`%%EOF` sin `"Matriz completa 82 campos"` con las 3 secciones y los valores exactos | `PASS` |
| **Negativos fail-closed, concurrencia y rollback** | Concurrencia optimista `EVA_VERSION_ROW=99` → `409 Conflict`; creación con versión `DRAFT` no vigente → `400`; borrador con campo `tipo:"formula"` sin expresión → `400` sin degradar a `SinCalculo`; `0` filas creadas en `RL_MR_EVALUACIONES_RIESGO` | `PASS` |
| **Tokens de certificación XE** | `P13_XE_MANUAL_FORM_PUBLISH_LIFECYCLE_EXPORT_NO_PROY=PASS`, `P13_XE_NEGATIVE_FAIL_CLOSED_CONCURRENCY_ROLLBACK=PASS`, `Run Block 6`: `10 PASS / 0 FAIL / 1 SKIP` esperado | `PASS` |
| **Preservación institucional y suites P01–P12** | `BLOCK12_ORACLE_59=59/59`, `34/34` fórmulas, `2,006/2,006` cálculos, `30/30` transiciones, `5/5` paridad PDF/Excel, `P10_XE_*` 4/4, `DynamicEvaluationWithoutCalculationTests`, `SECURITY_SCAN=PASS`, contenedores no-root (`58/58 PASS`) | `PASS` |
| **Pruebas locales / Oracle institucional** | Omitidas localmente por mandato expreso de `#7962200609`; cero consultas/escrituras a Oracle institucional ni cambios en `DNP_IHSS` | `OMITTED_BY_ORDER` |

---

## 4. Guion breve de UAT para Javier
1. Crear o reutilizar una familia manual sin fórmulas (con o sin catálogo de captura), publicar una versión vigente y registrar una evaluación incluyendo un campo numérico con valor `0`.
2. Guardar borrador, editarlo, transicionarlo (`EN_REVISION` / `APROBADA`), consultarlo en **Evaluaciones Consolidadas** y en **Ver**, y exportar **Excel** y **PDF**: confirmar ausencia de métricas institucionales ficticias (`VRI`/`VRR`) y presencia exacta de las secciones, campos y valor `0`.
3. Confirmar que un formulario institucional de 82 campos y sus exportaciones permanecen intactos.

---

## 5. Cierre residual de presentación UAT (`#7965819722`, 2026-12-22)

Tras aprobar Javier las 15 pruebas funcionales manuales de P13 y reportar dos observaciones residuales de presentación en `EVA-116` (`CERTIFICACION v1`, `FAM_ID 49`, `VER_ID 173`, 6 campos, `APROBADA`), se ejecutó la intervención correctiva quirúrgica exclusivamente sobre la capa compartida de proyección y presentación:

| Campo | Valor |
|---|---|
| **Orden atendida** | [Issue #66 · comentario #7965819722](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-7965819722) |
| **Baseline previo** | `cddffa082478968dc07f133c53adcfc2582c9944` (`0/0` con `origin/desarrollo`) |
| **Respaldo reversible local (custodia)** | `database_custodia_local/Respaldos/Issue-66-Punto-13/issue66-p13-r1-closing-20261222.bundle` (`git bundle verify` PASS, SHA-256 `51A70CCCA0E9C7480638D2BB5025954D61387188201B5477843FD7D8907D1449`) |
| **SOURCE_CODE_SHA (P13-R1)** | `196a2ec2b87133c48e29f02889fa963035c132af` |
| **Quality Gate certificado** | [51158949575](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/51158949575) — **`completed / success`** (`Detect CI scope`: `6/6 PASS, 2 SKIP`; `Validator, analyzers, build, tests, coverage, E2E and containers`: **`58/58 PASS, 0 FAIL, 0 SKIP`**) |
| **SECURITY_SCAN** | `PASS` (GitHub Actions `51158949575`) |
| **Estado** | **`READY_FOR_INDEPENDENT_REVIEW` / `READY_FOR_OWNER_UAT`** (`P13_CLOSED=NO` hasta UAT residual de Javier y revisión de `CHAT`; `P14=NOT_AUTHORIZED`) |

### 5.1 Causas raíz demostradas y corrección quirúrgica

1. **Resolución de etiquetas de opciones locales y catálogos históricos (`OPCION_B` → `Opción B`) en [`DynamicEvaluationProjectionMapper.cs`](../../backend/RL.API/Features/MatricesRiesgos/Application/DynamicEvaluationProjectionMapper.cs):**
   - El Constructor de Formularios serializa el enlace del campo como `codigoCatalogo` (además de `catalogoCodigo`/`catalogo`), los catálogos como arreglo o mapa (`catalogos` en raíz o en `definicionFormulario`) y cada elemento con `{ codigo: "OPCION_B", valor: "Opción B" }`.
   - Anteriormente `DynamicEvaluationProjectionMapper` solo leía `catalogoCodigo`/`catalogo`, rechazaba `catalogos` en formato mapa o en raíz y no aceptaba `valor` como etiqueta cuando `codigo` estaba presente; por eso los códigos locales caían sin resolver.
   - Se corrigió la lectura exclusivamente desde la definición histórica exacta (`VER_JSON`), soportando `codigoCatalogo`, `catalogos` (arreglo/mapa, raíz/definición) y opciones inline `opciones`/`elementos`. Nunca se consulta el catálogo vivo actual ni se fabrican etiquetas: ante un código sin correspondencia verificable en la definición histórica, se conserva el código en `Valor` y se indica de forma controlada en `ValorVisible` (`"<código> (código sin etiqueta en definición histórica)"`).
2. **Formato de fechas de captura (`2026-12-22` → `22/12/2026`) y paridad XLSX/PDF/Ver:**
   - [`DynamicEvaluationProjectionMapper.cs`](../../backend/RL.API/Features/MatricesRiesgos/Application/DynamicEvaluationProjectionMapper.cs): para campos de captura `fecha`/`date`, parsea la fecha pura mediante `DateOnly` (`TryParseCaptureDateOnly`, sin conversión de zona horaria ni desfase de día) y proyecta `ValorVisible = "dd/MM/yyyy"` preservando intacto el valor persistido en `Valor`.
   - [`InstitutionalXlsxWorkbook.cs`](../../backend/RL.API/Infrastructure/Reporting/InstitutionalXlsxWorkbook.cs) y [`MatricesRiesgosReportExportService.cs`](../../backend/RL.API/Features/MatricesRiesgos/Application/MatricesRiesgosReportExportService.cs): añadido `numFmtId="166"` (`formatCode="dd/mm/yyyy"`) y estilo `InstitutionalXlsxCellStyle.DateOnly` (`s="14"`) para preservar tipo de fecha nativo en XLSX con formato visible `dd/mm/yyyy` sin sufijo `00:00` ni desfase, manteniendo `Presentación` y PDF en `22/12/2026` y el contrato de `DateTime` (`dd/mm/yyyy hh:mm`) para marcas de tiempo como `FechaRegistro`.
3. **Pruebas focales añadidas y verificadas en CI (`51158949575`, `58/58 PASS`):**
   - [`DynamicEvaluationProjectionTests.cs`](../../backend/RL.API.Tests/Features/MatricesRiesgos/DynamicEvaluationProjectionTests.cs): `Map_P13Presentation_ResolvesLocalOptionsHistoricalCatalogsUnknownCodesDatesZeroAndNoCalc` (opción local `OPCION_B -> Opción B`, catálogo central histórico v1 vs etiqueta modificada en v2, código desconocido controlado, fecha válida ISO/UTC sin desfase, fecha nula, `0` numérico y formulario sin cálculos).
   - [`MatricesRiesgosP12DynamicExportTests.cs`](../../backend/RL.API.Tests/Features/MatricesRiesgos/MatricesRiesgosP12DynamicExportTests.cs): `P13PresentationParity_PhysicalXlsxAndPdfPreserveLabelsDatesWithoutShiftAndPersistedValues` (inspección física de `.xlsx` y `.pdf` generados desde el mapper real: `Opción B`, código preservado `OPCION_B`, `formatCode="dd/mm/yyyy"`, celda fecha `s="14"`, `22/12/2026`, ausencia de `2026-12-22`, código desconocido controlado, `0` numérico y cero fallback a 82 campos).
   - [`InstitutionalProjectionOracleIntegrationTests.cs`](../../backend/RL.API.Tests/Features/MatricesRiesgos/InstitutionalProjectionOracleIntegrationTests.cs): verificada la proyección `fecha_seguimiento` (`Valor="2026-12-22"`, `ValorVisible="22/12/2026"`) y su presencia física en XLSX y PDF dentro del ciclo completo P13 sobre Oracle XE CI.

---

## 6. Estándar institucional transversal Excel — P13-R2 (`#7967430161`, 2026-12-22)

Atendiendo la evidencia UAT de Javier sobre el visor compartido de Excel (`EVA-116`, familia `CERTIFICACION v1`: repetición de título/institución/filtros por columna, conteo de 4 filas frente a 1 evaluación y desfase de zona horaria `-06:00` en fechas) y la directriz de corregir el estándar institucional transversal para **todas** las exportaciones Excel de `RIESGO_LAVADO`:

| Campo | Valor |
|---|---|
| **Orden atendida** | [Issue #66 · comentario #7967430161](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-7967430161) |
| **Baseline previo** | `fe8abe122706d50b375bd0371eb20da428118b7b` (`0/0` con `origin/desarrollo`) |
| **Respaldo remoto verificado** | `respaldo/issue-66-p13-r2-excel-institucional-20261222` → `fe8abe122706d50b375bd0371eb20da428118b7b` |
| **Respaldo reversible local (custodia)** | `database_custodia_local/Respaldos/Issue-66-Punto-13/issue66-p13-r2-excel-institucional-20261222.bundle` (`git bundle verify` PASS, SHA-256 `33A076AA343581890F34BF6B68CCC40FA97CA5F98856A79F3B0E9CD52BDA8740`) |
| **SOURCE_CODE_SHA (P13-R2)** | `bbd1d3af3742bf25742523713942d216b9f30442` (secuencia `6eda4e09` → `bbd1d3af`, 6 archivos compartidos de frontend; `DDL=NO`) |
| **Quality Gate intermedio** | [51169205215](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/51169205215) (`6eda4e09`, `failure`: `jsdom` en Vitest no implementa `Blob.prototype.arrayBuffer()`, provocando fallback vacío en los 2 tests nuevos de `openExcelBlob`; resuelto en `bbd1d3af` mediante `readBlobBytes` con `Uint8Array` + fallback `FileReader`) |
| **Quality Gate final certificado** | [51180274962](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/51180274962) (`bbd1d3af`) — **`completed / success`** (`Detect CI scope`: `6/6 PASS, 2 SKIP`; `Validator, analyzers, build, tests, coverage, E2E and containers`: **`58/58 PASS, 0 FAIL, 0 SKIP`**) |
| **SECURITY_SCAN** | `PASS` (GitHub Actions `51180274962`) |
| **Estado** | **`READY_FOR_INDEPENDENT_REVIEW` / `READY_FOR_OWNER_UAT`** (`P13_CLOSED=NO` hasta revisión independiente de `CHAT` y UAT visual de Javier; `P14=NOT_AUTHORIZED`) |

### 6.1 Causas raíz verificadas (sin suposiciones)

1. **Repetición de título, institución y filtros + conteo de 4 filas en lugar de 1:** en [`report-preview.service.ts`](../../frontend/rl-app/src/app/shared/report-preview/report-preview.service.ts), `openExcelBlob` leía `row.getCell(column).value` para todas las columnas de una fila sin comprobar `cell.isMerged && cell.master.address !== cell.address`. En ExcelJS, cada celda combinada dentro de `A1:Y1`, `A2:Y2` y `A3:Y3` devuelve el valor de su celda maestra, replicando el encabezado 25 veces; esto hacía que `detectarFilasEncabezado` confundiera la fila 1 con la cabecera tabular y contara las filas 2, 3, 4 y 5 como 4 filas de datos.
2. **Desfase horario (`07:56:52 GMT-0600` vs `13:56`, `21/12 18:00` vs `22/12/2026`):** ExcelJS decodifica los seriales de fecha de OpenXML (`ToOADate`) como objetos `Date` en **UTC**, sin zona horaria. El preview entregaba ese `Date` crudo a la plantilla Angular (`Date.prototype.toString()`), aplicando el offset local del navegador (`UTC-6` en Honduras) e ignorando el `numFmt` (`dd/mm/yyyy` vs `dd/mm/yyyy hh:mm`). Asimismo, `construirLibroInstitucional` no convertía fechas locales JS a wall-clock UTC ni asignaba `numFmt` institucional.

### 6.2 Inventario completo y matriz de cobertura transversal Excel (productores y consumidores)

| Tipo | Módulo / Ruta | Componente / Servicio | Estándar compartido usado | Cobertura P13-R2 |
|---|---|---|---|---|
| **Productor Backend XLSX (único)** | Infraestructura compartida | [`InstitutionalXlsxWorkbook.cs`](../../backend/RL.API/Infrastructure/Reporting/InstitutionalXlsxWorkbook.cs) | OpenXML nativo (`A1:N1..A3:N3` combinados, `ySplit=4`, `autoFilter`, `numFmt 165` `dd/mm/yyyy hh:mm`, `numFmt 166` `dd/mm/yyyy`, logo) | Cubierto (P13-R1 + P13-R2) |
| **Consumidor Backend XLSX** | Matrices de Riesgos (`GET /api/matrices-riesgos/reportes/consolidado.xlsx`) | [`MatricesRiesgosReportExportService.cs`](../../backend/RL.API/Features/MatricesRiesgos/Application/MatricesRiesgosReportExportService.cs) | `InstitutionalXlsxWorkbook` → `ReportPreviewService.openExcelBlob` | Cubierto (82 campos institucionales) |
| **Consumidor Backend XLSX** | Matrices de Riesgos (`GET /api/matrices-riesgos/reportes/evaluaciones-consolidadas.xlsx`) | [`MatricesRiesgosReportExportService.cs`](../../backend/RL.API/Features/MatricesRiesgos/Application/MatricesRiesgosReportExportService.cs) | `InstitutionalXlsxWorkbook` → `ReportPreviewService.openExcelBlob` | Cubierto (Resumen, hojas dinámicas 6/10/25/82/150+, Relaciones, Cálculos) |
| **Productor Frontend XLSX (único)** | Infraestructura compartida | [`excel-export.util.ts`](../../frontend/rl-app/src/app/core/utils/excel-export.util.ts) | `construirLibroInstitucional`, `formatInstitutionalExcelDate`, `formatExcelCellForPreview`, `createExcelPreview` | Cubierto (fechas wall-clock UTC, `numFmt`, preview unificado) |
| **Visor Preview Compartido (único)** | Infraestructura compartida | [`report-preview.service.ts`](../../frontend/rl-app/src/app/shared/report-preview/report-preview.service.ts), [`report-preview.component.ts`](../../frontend/rl-app/src/app/shared/report-preview/report-preview.component.ts), [`report-preview.component.html`](../../frontend/rl-app/src/app/shared/report-preview/report-preview.component.html) | Merges reales, conteo de filas reales, fechas institucionales sin desfase, pestañas amigables familia/versión, agrupación por sección en encabezados dinámicos, scroll horizontal y encabezados fijos | Cubierto (100 % de las vistas previas Excel) |
| **Consumidor Frontend** | Listas — Cargar listas | `cargar-listas.component.ts` | `excel-export.util` + `ReportPreviewService.openExcel` | Cubierto automáticamente |
| **Consumidor Frontend** | Listas — Coincidencias empleado | `coincidencias-empleado.component.ts` | `excel-export.util` + `ReportPreviewService.openExcel` | Cubierto automáticamente |
| **Consumidor Frontend** | Listas — Coincidencias patrono | `coincidencias-patrono.component.ts` | `excel-export.util` + `ReportPreviewService.openExcel` | Cubierto automáticamente |
| **Consumidor Frontend** | Listas — Monitoreo (5 reportes: listado, fichas natural/patrono, coincidencias, seguimientos) | `monitoreo-listas.component.ts`, `monitoreo-listas.component.impl.ts` | `excel-export.util` + `ReportPreviewService.openExcel` | Cubierto automáticamente |
| **Consumidor Frontend** | Matrices de Riesgos — Consolidado y Evaluaciones Consolidadas | `matrices-riesgos.component.ts` | `ReportPreviewService.openExcelBlob` | Cubierto automáticamente |
| **No productores verificados** | Auditoría / Listas (importación) / Evidencias | `AuditoriaService.cs`, `ListasService.cs`, `EvidenciasService.cs` | Solo auditoría (`EXPORTACION_EXCEL`), carga de archivos entrantes `.xls`/`.xlsx` y validación MIME | Sin excepciones pendientes (`0` productores fuera del estándar) |

### 6.3 Evidencia de pruebas automatizadas en CI (`51180274962`, `58/58 PASS`)

- [`report-preview.service.spec.ts`](../../frontend/rl-app/src/app/shared/report-preview/report-preview.service.spec.ts): carga real de libros `.xlsx` físicos con celdas combinadas (`A1:G1..A3:G3`, `A1:J1..A3:J3`), verificando encabezados únicos sin repetición, `totalRows = 1` en `Resumen` y hoja dinámica, nombre amigable `CERTIFICACION — CERT_V1` preservando el nombre físico `CERTIFICACION_v173_A1B2C3D4`, fechas `dd/MM/yyyy` (`22/12/2026`), `dd/MM/yyyy HH:mm` (`22/12/2026 13:56`), medianoche (`22/12/2026 00:00`), ceros iniciales (`"00123"`), `0` numérico, `OPCION_B`/`Opción B`, texto seguro `=HYPERLINK(...)`, hojas vacías y libros multi-hoja no matriciales (`Coincidencias`).
- [`excel-export.util.spec.ts`](../../frontend/rl-app/src/app/core/utils/excel-export.util.spec.ts): validación de `formatInstitutionalExcelDate` (date-only, datetime, medianoche, redondeo sub-segundo de serial ExcelJS y `Date` local) y paridad física `construirLibroInstitucional` ↔ `createExcelPreview` (`numFmt` `dd/mm/yyyy` / `dd/mm/yyyy hh:mm`, ceros iniciales, `0`, texto seguro).
- Regresión integral (`51180274962`): `export-preview.regression.spec.ts`, `institutional-report-physical-parity.spec.ts`, suites Angular, backend, Oracle XE (Block 6 / P13 / 59 riesgos / 2,006 cálculos / 5 pares PDF-Excel), Playwright E2E, seguridad npm y contenedores no-root — **`58/58 PASS`**.

**STOP P13-R2; `P13_CLOSED=NO` hasta UAT visual de Javier y revisión independiente de `CHAT`; `P14=NOT_AUTHORIZED`.**
