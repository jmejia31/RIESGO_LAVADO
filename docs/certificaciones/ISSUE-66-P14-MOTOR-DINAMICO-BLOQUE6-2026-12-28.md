# Expediente Técnico — Issue #66 · Punto P14 · Motor Dinámico Universal, Recuperación Automática y Bloque 6

- **Fecha local:** 2026-12-28 16:16 -06:00
- **Autor:** `ANTIG`
- **Rama:** `desarrollo`
- **Órdenes vinculantes:** [issuecomment-8164100784](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-8164100784) y [issuecomment-8165113325](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-8165113325)
- **Estado:** `READY_FOR_INDEPENDENT_REVIEW` (`P14_CLOSED=NO`, `NEXT_POINT=NOT_AUTHORIZED`)
- **`BASE_SHA`:** `33df28674496730a855f8fb4e4040a22b3ca06cc`
- **`SOURCE_CODE_SHA`:** `f9db34fada914d2c5faf708766fb50d36d818177` (delta acumulado `aadbe877105f1649242aab8ea0b2e184d31631b5` + `f9db34fada914d2c5faf708766fb50d36d818177`)
- **Quality Gate verificado:** [52393208948](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/52393208948) — **`completed / success`** (**58/58 PASS, 0 FAIL, 0 SKIP**; `Detect CI scope`: 6 PASS / 2 SKIP / 0 FAIL; `SECURITY_SCAN=PASS`)

## 1. Respaldos verificados antes de intervenir

| Momento | Ruta local | Referencia remota | SHA base | `git bundle verify` | SHA-256 |
| --- | --- | --- | --- | --- | --- |
| Pre-corrida 1 | `database_custodia_local/Respaldos/Issue-66-Punto-14/issue66-p14-definitiva-33df2867-20261228.bundle` | `origin/respaldo/issue-66-p14-antig-33df2867-20261228` | `33df28674496730a855f8fb4e4040a22b3ca06cc` | PASS (`is okay`) | `55B4626D5F43219E84CA9AAB809BAE1730F58DBB2F8146CD688B60C5D2DA3263` |
| Pre-corrida 2 (seguimiento) | `database_custodia_local/Respaldos/Issue-66-Punto-14/issue66-p14-seguimiento-aadbe877-20261228.bundle` | `origin/desarrollo` (`aadbe877`) | `aadbe877105f1649242aab8ea0b2e184d31631b5` | PASS (`is okay`) | `5B6C0914271E1126A6CAF913BFAE0CE32571FE37F1351DD58B0E6C6994CC67DB` |

## 2. Diagnóstico y correcciones implementadas

### 2.1 Motor de cálculo dinámico universal y persistencia de borradores
- **Causa raíz 1:** `GuardarBorradorEvaluacionAsync` y `ActualizarBorradorEvaluacionAsync` en `MatricesRiesgosAppService.cs` borraban `dto.EvaDataCalcJson = "{}"` y anulaban `EvaVri`, `EvaEtp`, `EvaVrr` cada vez que existía al menos un campo obligatorio pendiente (`validacion.ObligatoriosPendientes.Count > 0`).
- **Corrección:** Ambos métodos ahora invocan siempre `ValidarYCalcularEvaluacionAsync(..., permitirObligatoriosPendientes: validacion.ObligatoriosPendientes.Count > 0)`, persistiendo todos los resultados cuyas dependencias ya estén disponibles (incluidos valores `0`), sin exigir completar campos ajenos al cálculo.
- **Causa raíz 2 (E2E `matrices-uat-integral.spec.ts:2246`):** `solicitarCalculoPreview()` en `matrices-riesgos.component.ts` no comprobaba `this.formularioActualTieneCalculos()`, provocando peticiones de cálculo en formularios sin fórmulas al abrir edición; además no disparaba recálculo al cambiar el riesgo maestro en nueva evaluación y borraba `calculoPreview` antes del debounce.
- **Corrección:** Agregado helper `esCampoCalculado(campo)` (reconoce `tipo === 'formula'`, `formula`, `formulaModo === 'central'`, `formulaVersionId` y `formulaCodigo`), guarda en `solicitarCalculoPreview()`, disparo reactivo en `seleccionarRiesgoNuevaEvaluacion()`, y preservación de valores previos sin parpadeo.

### 2.2 Recuperación automática de evaluaciones existentes (protegiendo históricos inmutables)
- **Implementación:** `DynamicEvaluationProjectionService.TryMergeMissingCalculationsAsync` (inyectando `VersionedCalculationRuntimeService` opcional desde `InstitutionalProjectionController` y `MatricesRiesgosReportesController`) y `MatricesRiesgosAppService.ReconstruirCalculosFaltantesEnLecturaAsync`:
  - Cuando una evaluación existente tiene `EVA_DATA_CALC_JSON` vacío o le faltan claves calculadas declaradas en su `VER_JSON` histórico exacto, reconstruye en memoria únicamente las claves faltantes usando sus datos persistidos, su versión histórica exacta, la presencia real de controles y el nombre del riesgo maestro (`allowPendingDependencies: true`).
  - **Regla de inmutabilidad:** Nunca sobrescribe claves calculadas ya persistidas en `EVA_DATA_CALC_JSON` ni realiza escrituras en BD en operaciones de lectura.
  - Beneficia de forma unificada a **Editar Evaluación**, **Ver (Detalle Dinámico)**, **Evaluaciones Consolidadas** y **Exportaciones PDF/Excel**.

### 2.3 Proyección consolidada (`nivel_inherente` / `nivel_residual`) e integración de controles
- `MatricesRiesgosRepository.ConstruirProyeccion` ahora resuelve las 5 claves canónicas por versión (`area`=3, `nivelInherente`=13, `dueno`=14, `nivelResidual`=38, `respuesta`=39) con `ResolverClaveCampoCanonico`, evitando errores cuando la versión usa `nivel_riesgo_inherente` o `nivel_riesgo_residual`.
- `MatricesRiesgosRepository.IntentarConstruirProyeccion` tolera la ausencia de campos textuales de proyección en borradores parciales (`BORRADOR`) sin abortar el guardado, manteniendo validación estricta para evaluaciones completas.
- `MatricesRiesgosMitigacionService.CrearControlGobernadoAsync` y `ActualizarControlGobernadoAsync` propagan `allowPendingDependencies` cuando la evaluación está en estado `BORRADOR`, evitando bloqueos al registrar/editar controles desde Mitigación o el modal de Evaluación.

### 2.4 Bloque 6 (campos 70–82) — Matriz de contrato campo por campo

| ID | Campo | Modo canónico | Origen / tabla autorizada | Edición en Evaluación | Proyección y ruta funcional |
| --- | --- | --- | --- | --- | --- |
| 70 | Señales de Alerta | `OPERATIONAL` | `RL_MR_SENALES_ALERTA` (`ALE_ESTADO = 'ACTIVO'`) | Solo lectura en campo proyectado; gestión en panel operativo embebido | Proyectado desde Monitoreo + `<app-matrices-riesgos-monitoreo-operativo>` embebido en Bloque 6 |
| 71 | Estado del Riesgo | `OPERATIONAL` | `RL_MR_AUTOMONITOREO.MON_ESTADO_RIESGO` (último registro) | Solo lectura en campo proyectado; registro vía Automonitoreo | Si no existe registro de automonitoreo, `InstitutionalProjectionMapper` proyecta `Pendiente de monitoreo` (`OPERATIONAL_PENDING`) |
| 72, 75, 78 | Estado Control Preventivo / Detectivo / Correctivo | `OPERATIONAL` | `RL_MR_CONTROLES_RIESGO.CON_ESTADO_MONITOREO` | Solo lectura en campo proyectado; edición en panel operativo de Monitoreo | Corregido `dynamic-field-renderer.component.ts` para mostrar el valor proyectado en `<select disabled>` aunque no coincida con un código del catálogo |
| 73, 76, 79 | Evaluación de Efectividad Control Preventivo / Detectivo / Correctivo | `OPERATIONAL` | `RL_MR_CONTROLES_RIESGO.CON_EFECTIVIDAD_MONITOREO` | Solo lectura en campo proyectado; edición en panel operativo de Monitoreo | Proyectado y refrescado en vivo tras `(persisted)` |
| 74, 77, 80 | Evidencia(s) Control Preventivo / Detectivo / Correctivo | `OPERATIONAL` | `RL_MR_EVIDENCIAS_VINCULOS` + `RL_MR_EVIDENCIAS` (`EVV_TIPO_ENTIDAD='CONTROL'`) | Solo lectura en campo proyectado; carga/desvinculación en panel operativo de Monitoreo | Proyectado y refrescado en vivo tras `(persisted)` |
| 81, 82 | Observaciones del Área / Observaciones UGR | `OPERATIONAL` (capacidades) | `RL_MR_AUTOMONITOREO.MON_OBSERVACIONES_AREA` / `MON_OBSERVACIONES_UGR` | Editable según capacidades `MATRICES_RIESGO_OBSERVACIONES_AREA_EDITAR` y `MATRICES_RIESGO_OBSERVACIONES_UGR_EDITAR` | Preservado intacto |

- **Integración visual del Bloque 6:** `matrices-riesgos.component.html` ahora embebe `<app-matrices-riesgos-monitoreo-operativo [evaluacionIdInicial]="evaluation.evaId" (persisted)="refrescarProyeccionEvaluacion()" />` dinámicamente en cualquier sección que declare campos operativos `70–80`, replicando exactamente el patrón de Bloque 2 (`controles`) y Bloque 4 (`planes`).
- **Límite documental (`BLOCKED_EVIDENCE` institucional):** Sin acceso de lectura directa a Oracle institucional desde este entorno no se pudo inspeccionar la tabla física `RL_MR_SENALES_ALERTA` ni `RL_MR_AUTOMONITOREO` de la evaluación real `#119`; el estado `"Pendiente de monitoreo"` procede de `InstitutionalProjectionMapper.cs:150-151` cuando `source.Monitoring.EstadoRiesgo` es nulo/vacío.

### 2.5 Mitigación — Plan #12 y contadores (Bloque 4)
- Verificado en `InstitutionalProjectionMapper.cs` y `dynamic-field-renderer.component.ts`:
  - Campo 41 (`No. Acciones de Mitigación`) refleja `COUNT(RL_MR_PLANES)` (1 fila = Plan #12).
  - Campos 42–43 (`Actividades` / `Cantidad de Actividades`) reflejan filas estructuradas de `RL_MR_ACTIVIDADES` vinculadas por `ACT_PLAN_ID = PLA_ID`.
  - No existe defecto en el mapeo respecto a las entidades persistidas; conforme a la orden, no se parsea texto libre ni se inventan registros.

## 3. Pruebas automatizadas y verificación

- **Regresiones nuevas añadidas:**
  - `DynamicEvaluationProjectionTests.cs`: `DynamicProjectionService_ReconstructsMissingCalculationsForExistingEvaluation_WithoutOverwritingPersistedHistoricalValues` (formulario dinámico arbitrario, cascada, valor `0`, preservación de valor histórico persistido).
  - `MatricesRiesgosApplicationCoverageTests.cs`: `GuardarBorradorConObligatoriosPendientes_PersisteCalculosDisponiblesYObtenerRecuperaFaltantes`.
  - `dynamic-field-renderer.component.spec.ts`: proyección visible en `<select disabled>` del Bloque 6.
  - `matrices-riesgos.component.spec.ts`: no disparo de `/previsualizar-calculo` en formularios sin fórmulas + detección dinámica de `monitoreo-vinculado` en secciones con campos `70–80`.
- **Quality Gate CI:** [52393208948](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/52393208948) (`f9db34fada914d2c5faf708766fb50d36d818177`) — **`completed / success`** (**58/58 pasos PASS, 0 FAIL, 0 SKIP**).
- **Ejecución local:** No se ejecutaron builds, tests, Docker, Oracle XE ni pruebas visuales localmente; `git diff --check` PASS.
- **Protecciones:** Oracle institucional, `DNP_IHSS`, fórmulas/versiones publicadas, `main` y producción no fueron modificados. `P14_CLOSED=NO`; `NEXT_POINT=NOT_AUTHORIZED`.
