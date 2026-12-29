# Expediente Técnico — Issue #66 · Punto P15 · Actividades Bloque 4, Presentación PDF/Excel/VER, Precisión Numérica y Generalización Dinámica

- **Fecha local:** 2026-12-29 10:15 -06:00
- **Autor:** `ANTIG`
- **Rama:** `desarrollo`
- **Orden vinculante:** [issuecomment-8189580458](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-8189580458)
- **Respaldo previo verificado:**
  - Ref remota: `origin/respaldo/issue-66-p15-8189580458-788c17dd-20261229`
  - Bundle local: `database_custodia_local/Respaldos/Issue-66-Punto-15/issue66-p15-8189580458-788c17dd-20261229.bundle` (`git bundle verify` PASS, `SHA-256: 7D958E4749EAD8C9124917608EEDF89303FA82E10F260CD08C6B05AEE6B1F9D8`)
- **`BASE_SHA`:** `788c17dd0f21489d704940fcd17e23bb5244c87d`
- **`SOURCE_CODE_SHA`:** `f9d55a02af28a547787bff7c066fb1d2447f9830` (cadena: `f92673c3` → `668b3460` → `f9d55a02`)
- **Quality Gate final verificado:** [52555590234](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/52555590234) — **`completed / success`** (**58/58 PASS, 0 FAIL, 0 SKIP**; `Detect CI scope`: 6 PASS / 2 SKIP / 0 FAIL; `SECURITY_SCAN=PASS`)
- **Estado:** `READY_FOR_INDEPENDENT_REVIEW` (`P15_CLOSED=NO`, `NEXT_POINT=NOT_AUTHORIZED`, `DDL=NO`)

---

## 1. Diagnóstico y evidencia de los 4 criterios de P15

### 1.1 Campo `Actividades` (`actividades_descripcion`, ID 42) y `Cantidad de Actividades` (`cantidad_actividades`, ID 43)
- **Fuente única y relaciones verificadas (`InstitutionalProjectionMapper.cs:190-210`, `InstitutionalProjectionReadRepository.cs:485-498`):**
  - Los planes de mitigación residen en `RL_MR_PLANES` (`PLA_ID`, `PLA_EVALUACION_ID`, `PLA_DESCRIPCION`, `PLA_MONITOREO_SEGUIMIENTO`, `PLA_RESPONSABLES`, `PLA_FECHA_INICIO`, `PLA_FECHA_FIN`, `PLA_RECURSOS`, `PLA_PRESUPUESTO`).
  - Las actividades estructuradas residen en `RL_MR_ACTIVIDADES` vinculadas por llave foránea `ACT_PLAN_ID → RL_MR_PLANES.PLA_ID`.
  - Campo 41 (`No. Acciones de Mitigación`) = `COUNT(RL_MR_PLANES)` (3 planes: `#12`, `#13`, `#14`).
  - Campo 42 (`actividades_descripcion`) proyecta exclusivamente las filas de `RL_MR_ACTIVIDADES` agrupadas por plan (`{planIdx}.{actIdx} {ACT_DESCRIPCION}`); cuando existen `0` filas en `RL_MR_ACTIVIDADES`, su estado es `LEGIT_BLANK`.
  - Campo 43 (`cantidad_actividades`) = `COUNT(RL_MR_ACTIVIDADES)` (`0`).
- **Conclusión demostrada:** Las 8 acciones redactadas dentro del texto descriptivo del Plan `#12` son texto libre de `PLA_DESCRIPCION`, **no** filas en `RL_MR_ACTIVIDADES`. No existe defecto de lectura ni proyección; `Cantidad de Actividades = 0` es fiel a la base de datos y **no se inventan registros ni se convierte texto libre en entidades**.
- **Flujo de alta existente:** Para registrar actividades reales vinculadas a un plan, abrir el panel **Mitigación y controles** (en Bloque 4 de Editar Evaluación o en la pestaña Mitigación), seleccionar el plan (`#12`, `#13` o `#14`) y pulsar **Nueva actividad (`+`)** (`POST /api/matrices-riesgos/mitigacion/actividades`).
- **Mejora de presentación ante ausencia legítima:** En `MatricesRiesgosReportExportService.cs` (PDF/Excel) y `evaluacion-detalle-dinamico.component.ts` (VER evaluación), el campo 42 en estado `LEGIT_BLANK` ahora muestra explícitamente **`Sin actividades registradas`** en lugar de `Sin dato` o vacío.

### 1.2 Presentación humana de Planes de Mitigación en PDF, Excel y VER evaluación (sin JSON técnico)
- **Causa raíz identificada:** En `MatricesRiesgosReportExportService.cs:985-991`, `ConvertJsonValue` serializaba cualquier `IEnumerable` distinto de `string` con `JsonSerializer.Serialize(value)`, exponiendo literalmente `[{"PlanOrdinalIndex":1,"Value":"...","State":"VALUE"}]` en las columnas de Bloque 4 de PDF y Excel. En `evaluacion-detalle-dinamico.component.ts:276-282`, `textoElemento` anteponía `${position}. ` produciendo numeración duplicada (`1. 1. ...`) y mostraba fechas ISO crudas (`2026-12-28T00:00:00`).
- **Corrección implementada:**
  - `MatricesRiesgosReportExportService.cs`: nuevos formateadores `FormatearProyeccionPlanes`, `TryFormatearProyeccionPlanesJson` y `FormatearValorElementoPlan` que renderizan cada elemento como `Plan {ordinal}: {valor}` separado por saltos de línea, con fechas locales `dd/MM/yyyy`, presupuestos formateados `#,##0.00`, valores ausentes como `Sin dato` y **cero JSON técnico** ni numeración duplicada.
  - `evaluacion-detalle-dinamico.component.ts`: `textoElemento` y `formatearValorPlan` aplican el mismo formato `Plan {ordinal}: {valor}` con fechas `dd/MM/yyyy` y normalización numérica limpia.

### 1.3 Precisión de resultados matemáticos en salidas (`0.29999999999999993` → `0.3`, `0.4999999999999999` → `0.5`)
- **Regla aplicada (solo representación de salida, sin alterar fórmulas, cálculos internos ni valores persistidos):**
  - Backend (`MatricesRiesgosReportExportService.cs`): `NormalizarArtefactoDecimal` y `FormatearNumeroNormalizado` normalizan artefactos binarios IEEE-754 cuando `|valor - Math.Round(valor, 6)| < 1e-10` (consistente con `DynamicEvaluationProjectionMapper.FormatNumericDisplay`), preservando intactos `0`, negativos (`-0.3`), enteros y decimales legítimos de mayor precisión (`0.123456789`). Aplicado tanto en texto visible PDF (`FormatearObjetoVisible`) como en celdas numéricas Excel (`ValorPersistidoExportable`).
  - Frontend (`dynamic-form-renderer.util.ts` exportando `normalizarArtefactoComaFlotante` → `evaluacion-detalle-dinamico.component.ts`): aplicado a los valores numéricos de `calculosPersistidosEntradas()` en VER evaluación.

### 1.4 Certificación de formularios dinámicos independientes (sin suponer 82 campos ni MP01)
- Acreditada mediante la suite sintética `backend/RL.API.Tests/Features/MatricesRiesgos/DynamicFormGeneralizationTests.cs`:
  - `ArbitraryDynamicFormSizes_SupportCreateEditCascadeRecalculationRecoveryProjectionAndExports` (`[Theory]` con `9`, `10`, `15` y `20` campos): creación, edición, recálculo en cascada, recuperación no destructiva, proyección dinámica y exportaciones físicas PDF/Excel.
  - `DynamicProjection_PreservesSectionColumnsAndFieldSpans_ForOneToFourColumns`: layout dinámico 1–4 columnas por sección.
  - `P15_ExportsRenderHumanMitigationPlansWithoutRawJson_CleanActivitiesEmpty_AndNormalizedFloatPrecision`: 3 planes (`#12/#13/#14`), fechas ISO, presupuesto, `Sin actividades registradas`, ausencia total de `PlanOrdinalIndex` y precisión `0.3`, `0.5`, `0`, `-0.3`, `0.123456789` en Excel y PDF.
- Regresión Angular añadida en `matrices-riesgos-monitoreo-operativo.component.spec.ts` verificando `EvaluacionDetalleDinamicoComponent` (`Plan 1: 1. Acción inicial`, `Plan 1: 28/12/2026`, `Sin actividades registradas`, `0.3`, `0.5`, `0`, `-0.3`).

---

## 2. Verificación y restricciones
- **Quality Gate CI:** [52555590234](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/52555590234) (`f9d55a02af28a547787bff7c066fb1d2447f9830`) — **`completed / success`** (**58/58 PASS, 0 FAIL, 0 SKIP**; `SECURITY_SCAN=PASS`).
- **Ejecución local:** cero builds, tests, Docker, Oracle XE o UAT visual locales. `git diff --check` PASS.
- **Protecciones:** P14, 82 campos institucionales, fórmulas, catálogos, versiones publicadas, Oracle institucional, `main` y producción intactos. **`P15_CLOSED=NO`** (pendiente UAT visual de Javier); **`P16=NOT_AUTHORIZED`**.

---

## 3. Addendum P15-R1 — Corrección focal en `VER evaluación` para campo `Actividades` (`2026-12-29 10:50 -06:00`)

- **Observación visual reportada por el propietario (`jmejia31`):** En la evaluación `#119` (MP01 v2), `EDITAR evaluación` mostraba correctamente `"Sin actividades registradas"` en los tres planes (`#12`, `#13`, `#14`), pero `VER evaluación` dejaba el campo `Actividades` (`actividades_descripcion`, ID 42) completamente vacío, mientras `Cantidad de Actividades` (ID 43) mostraba `0`.
- **Causa raíz exacta demostrada:**
  1. En `backend/RL.API/Features/MatricesRiesgos/Application/InstitutionalProjectionMapper.cs` (líneas 204–206), cuando existían planes (`#12/#13/#14`) pero `0` registros reales en `RL_MR_ACTIVIDADES`, `string.Join(Environment.NewLine, plans.Select(...))` devolvía `"\r\n\r\n"` (cadena no nula de saltos de línea) junto con `State = "LEGIT_BLANK"`, en lugar de `(null, "LEGIT_BLANK")`.
  2. En `frontend/rl-app/src/app/features/admin/matrices-riesgos/components/evaluacion-detalle-dinamico/evaluacion-detalle-dinamico.component.ts`, `tieneValorPresentable(campo)` evaluaba `campo.valor !== null && campo.valor !== undefined` sin descartar cadenas de solo espacios/saltos de línea ni arreglos vacíos, haciendo que el template entrara en `<span>{{ textoValor(campo) }}</span>` (vacío visual) en lugar de renderizar `etiquetaEstadoCampo(campo)` (`"Sin actividades registradas"`).
- **Corrección quirúrgica aplicada:**
  - `InstitutionalProjectionMapper.cs`: el campo `42` devuelve `(null, "LEGIT_BLANK")` cuando `activities.Length == 0`, y filtra entradas vacías cuando existen actividades reales en `RL_MR_ACTIVIDADES` (sin interpretar texto libre de `PLA_DESCRIPCION`).
  - `evaluacion-detalle-dinamico.component.ts`: `tieneValorPresentable(campo)` valida contenido real mediante `tieneContenido(valor)` (preserva `0` y `false`; descarta `null`, `undefined`, cadenas en blanco y arreglos vacíos), garantizando la visualización de `"Sin actividades registradas"` tanto en `VER evaluación` como en `VER evaluaciones consolidadas`.
- **Pruebas focales ejecutadas y verificadas (sin repetir Quality Gate completo, conforme a instrucción):**
  - Backend: `dotnet test backend/RL.API.Tests/RL.API.Tests.csproj --configuration Release --filter "FullyQualifiedName~DynamicFormGeneralizationTests"` → **9/9 PASS, 0 FAIL, 0 SKIP** (incluye nueva prueba `P15_InstitutionalProjection_Field42ReturnsNullLegitBlankWhenPlansHaveNoRealActivitiesAndIgnoresPlanDescriptionText`).
  - Frontend: `npx ng test --watch=false --include="src/app/features/admin/matrices-riesgos/components/matrices-riesgos-monitoreo-operativo/matrices-riesgos-monitoreo-operativo.component.spec.ts"` → **33/33 PASS, 0 FAIL, 0 SKIP** (incluye prueba DOM para `actividades_descripcion` en `LEGIT_BLANK` con `"\r\n\r\n"` → `"Sin actividades registradas"` y `cantidad_actividades = 0`).
  - Lint focal: `npx eslint` sobre `evaluacion-detalle-dinamico.component.ts` y `matrices-riesgos-monitoreo-operativo.component.spec.ts` → **0 errores, 0 advertencias**.
- **Estado:** **`P15_CLOSED=NO`** (pendiente revalidación visual del propietario tras reiniciar backend/frontend), **`NEXT_POINT=NOT_AUTHORIZED`**.

---

## 4. Addendum P15-R2 — Dictamen forense sobre `Observaciones del Área` y `Observaciones UGR` (`2026-12-29 11:10 -06:00`)

- **Orden ejecutada:** [issuecomment-8193209227](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-8193209227).
- **Dictamen:** **`STATUS=BLOCKED_EVIDENCE`** respecto a la cadena ya persistida en Oracle institucional (`RL_MR_AUTOMONITOREO`, `MON_ID = 7`), **sin defecto de concatenación ni pérdida de saltos de línea en código productivo** y **cero modificaciones a datos institucionales**.
- **Evidencia primaria demostrada de extremo a extremo:**
  1. **Datos almacenados (`Matriz_Riesgos (17).xlsx` de 29/12/2026 08:52 a. m. y `Matriz_Riesgos (19).xlsx` de 29/12/2026 10:59 a. m.):**
     - En `xl/worksheets/sheet6.xml` (`Relaciones Automonitoreo`, lectura fila a fila sin agregación de `RL_MR_AUTOMONITOREO`):
       - `MON_ID = 6` (`28/12/2026 16:50`, `MON_USR_ID = 4`): `Observaciones del área = NULL` (`Sin dato registrado`), `Observaciones UGR = NULL` (`Sin dato registrado`).
       - `MON_ID = 7` (`28/12/2026 19:58`, `MON_USR_ID = 4`): `Observaciones del área` y `Observaciones UGR` contienen literalmente la cadena única `Prueba para la certificación2. Certificación de Evaluaciones v2` (sin `\r`, sin `\n` y sin prefijo `1. `).
     - En el **mismo libro** `Matriz_Riesgos (19).xlsx` (`xl/worksheets/sheet2.xml`, `INTOCABLE_v2`), la columna `HG` (`Señales de Alerta`) sí contiene `1. Prueba para la certificación\n2. Certificación de Evaluaciones v2`, demostrando que ni la proyección ni Excel/PDF eliminan saltos de línea cuando existen en la fuente.
  2. **Auditoría de todas las capas productivas (cero concatenación y preservación íntegra de `\n`):**
     - **Captura UI:** `dynamic-field-renderer.component.ts` (`<textarea>`, `emitirTexto`) y `matrices-riesgos-monitoreo-operativo.component.html` (`<textarea [(ngModel)]>`) emiten el texto literal con saltos de línea intactos.
     - **Servicios:** `MatricesRiesgosAppService.cs` y `MatricesRiesgosMonitoreoService.cs` solo aplican `.Trim()` y `TextoVisibleUtf8Normalizer.Normalizar` (reemplazos de mojibake; no altera `\r`/`\n` ni concatena).
     - **Persistencia:** `MatricesRiesgosMonitoreoRepository.cs` (`PersistirObservacionAsync`) ejecuta `UPDATE RL_MR_AUTOMONITOREO SET {columna}=:texto WHERE MON_ID=:id` (reemplaza el valor, nunca concatena con `anterior`); `RegistrarAutomonitoreoAsync` copia `prevObsArea`/`prevObsUgr` sin concatenar.
     - **Lectura y proyección:** `InstitutionalProjectionReadRepository.cs` e `InstitutionalProjectionMapper.cs` (líneas 155–156) proyectan el último valor no nulo por separado sin concatenar filas históricas ni suprimir saltos de línea.
     - **Presentación:** `evaluacion-detalle-dinamico.component.ts` (`whitespace-pre-wrap`), `InstitutionalPdfDocument.cs` (`Sanitizar` + `Wrap` dividiendo por `'\n'`) y `MatricesRiesgosReportExportService.cs` (`xml:space="preserve"`) preservan íntegramente los saltos de línea y nunca inyectan separadores artificiales dentro de una cadena literal persistida.
- **Pruebas focales añadidas y verificadas (sin modificar código productivo ni datos Oracle):**
  - Backend (`DynamicFormGeneralizationTests`, `Release`): **10/10 PASS, 0 FAIL, 0 SKIP** (nueva prueba `P15R2_Observations_PreserveNewlinesAcrossProjectionAndExports_NeverConcatenateMonitoringRowsOrAlterLiteralText`).
  - Frontend (`matrices-riesgos-monitoreo-operativo.component.spec.ts`, Vitest + ESLint): **34/34 PASS, 0 FAIL, 0 SKIP**, ESLint **0 errores**.
- **Acción recomendada para rectificación del dato en evaluación `#119`:** Al confirmarse que `Prueba para la certificación2. Certificación de Evaluaciones v2` es el valor literal almacenado en `RL_MR_AUTOMONITOREO` (`MON_ID = 7`), no se edita Oracle ni se insertan separadores artificiales por código. Si el propietario desea corregirlo en la evaluación `#119`, basta editar y guardar los campos `Observaciones del Área` y `Observaciones UGR` desde **Editar Evaluación #119** con el texto/saltos de línea deseados (o autorizar explícitamente una rectificación de datos).
- **Estado:** **`STATUS=BLOCKED_EVIDENCE`**, **`P15-R1=ACEPTADO_VISUALMENTE`**, **`P15_CLOSED=NO`**, **`NEXT_POINT=NOT_AUTHORIZED`**.
