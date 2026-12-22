# Expediente Técnico — Issue #66 · Punto P13: Formularios Sin Cálculos (2026-12-22)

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

**STOP P13; P14 no iniciado.**
