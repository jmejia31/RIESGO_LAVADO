# Expediente técnico — Issue #66 · P10 Históricos y relaciones de información

## 1. Identificación y evidencia

| Campo | Valor |
|---|---|
| Responsable | `COD` (implementación inicial) / `ANTIG` (continuidad residual y cierre Gate verde `#7849887601`) |
| Rama | `desarrollo` |
| Baseline | `a3fbc1e27db5ab8b1b84ad4f977f807a58cd83fc` (P09) / continuidad ANTIG desde `1d87a37bd1711f0fa882a43a70f219a86336ae64` |
| `SOURCE_CODE_SHA` final efectivo | `9a7f9cee86c045d0103adf6aae6155e633ae4bc4` (acumulado P10: `f1bbfb42` → `3f1c3cd8` → `b28fc916` → `9a7f9cee`) |
| Quality Gate final certificado | [50363114785](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50363114785), **`completed / success`** sobre `9a7f9cee86c045d0103adf6aae6155e633ae4bc4` (`Detect CI scope`: `6/6 PASS, 2 SKIP`; `Validator, analyzers, build, tests, coverage, E2E and containers`: **`58/58 PASS, 0 FAIL, 0 SKIP`**) |
| Quality Gates intermedios históricos | [50348684003](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50348684003) (`failure`, `CS1061` resuelto en `3f1c3cd8`); [50351297360](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50351297360) (`failure`, `ORA-02291` resuelto en `b28fc916`); [50357871179](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50357871179) (`failure`, `ORA-01745` resuelto en `9a7f9cee`) |
| Gate heredado P09 | [50335266206](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50335266206), `completed / success` para P09 |
| Respaldo de baseline | Custodia local restringida: `database_custodia_local/Respaldos/Issue-66-Punto-9/issue66-p10-baseline-a3fbc1e-20261218.bundle`; SHA-256 `6ADFA4CED35817740C993F7D7DDBED9E9B1A5AB1E5976B9CC8D394213D3FCD4E` |
| `SECURITY_SCAN` | `PASS` (GitHub Actions `50363114785`) |
| `REVIEW_READY` | `READY_FOR_INDEPENDENT_REVIEW` (`P10_CLOSED=NO` hasta revisión independiente de `CHAT`; `P11=NOT_STARTED`) |
| DDL / datos institucionales | `DDL_INSTITUCIONAL=NO`; Oracle institucional no consultado ni modificado. El test opt-in opera exclusivamente sobre `LOCAL_XE` desechable en CI. |
| Alcance | P10 únicamente; P01–P09 preservados; P11 no iniciado |

La copia de respaldo permanece fuera del repositorio, en custodia local. No contiene credenciales publicadas ni se distribuye con esta evidencia.

## 2. Diagnóstico y cambio

`DynamicEvaluationProjectionReadRepository.ReadManyAsync` resolvía evaluación, riesgo, versión y familia mediante `INNER JOIN`. Si faltaba una relación histórica, Oracle excluía la fila antes de que la aplicación pudiera distinguir corrupción referencial de una evaluación inexistente. En una consulta individual esto podía terminar como `404`; en lotes podía parecer una evaluación ausente. Eso ocultaba una integridad rota y no ofrecía el diagnóstico contractual de P10.

La consulta conserva el anclaje `EVA_ID → EVA_RIESGO_ID`, `EVA_VERSION_ID → VER_ID` y `VER_FAMILIA_ID → FAM_ID`, pero ahora usa `LEFT JOIN` para las tres relaciones. Identifica la existencia del riesgo por su PK `RIE_ID`, y verifica `RIE_ID`, `FAM_ID` y `VER_ID` antes de mapear. Ante un ancestro ausente, lanza `DynamicEvaluationProjectionIntegrityException`; el servicio responde `409 Conflict` con un mensaje explícito y no sustituye versiones, recupera catálogos ni altera datos. La proyección válida sigue usando el `VER_JSON` y `VER_HASH` asociados a `EVA_VERSION_ID`, y los valores/resúmenes de `EVA_DATOS_JSON` y `EVA_CALCULOS_JSON` persistidos.

La consulta continúa en transacción `Serializable` de solo lectura y hace rollback en `finally`. Se preservan autorización, cancelación, batching, validación del hash de versión y los errores de infraestructura existentes. No se cambió ningún endpoint ni el contrato de respuestas válidas.

## 3. Relaciones auditadas y cobertura agregada

| Relación | Regla preservada / verificada por el escenario añadido |
|---|---|
| Evaluación → riesgo | `EVA_RIESGO_ID = RIE_ID`; la fila sintética de riesgo compartido no fusiona los datos propios de dos evaluaciones. La ausencia del riesgo se reporta como integridad incompleta. |
| Evaluación → versión → familia | `EVA_VERSION_ID = VER_ID` exacto y `VER_FAMILIA_ID = FAM_ID`. La versión histórica V1 conserva su definición, hash, contrato y catálogo embebido aunque exista V2 vigente, otra familia con versión vigente y la familia histórica se archive. No se selecciona por etiqueta, código o predeterminada. La ausencia de versión o familia no se oculta ni activa fallback. |
| Respuestas y cálculos | Se comprueban `EVA_DATOS_JSON` y `EVA_CALCULOS_JSON` distintos por evaluación y una huella anterior/posterior a las lecturas. No hay recálculo en lectura. |
| Control y evaluación de control | `CON_EVALUACION_ID` ancla cada control a su evaluación; `ECO_CONTROL_ID` ancla toda la historia ECO al control exacto. El caso usa identificadores numéricos repetidos entre tipos distintos para detectar joins que omitan el ancestro tipado. |
| Plan y actividad | `PLA_EVALUACION_ID` y `ACT_PLAN_ID` se mantienen; se prueban varios planes y actividades y se comprueba que cada actividad permanezca bajo su plan y evaluación. |
| Señales y automonitoreo | `ALE_EVALUACION_ID` y `MON_EVALUACION_ID`; cada evaluación conserva únicamente su señal y estado más reciente. |
| Evidencias | La vinculación exige `EVV_TIPO_ENTIDAD='CONTROL'` junto con `EVV_ENTIDAD_ID=CON_ID`; las evidencias múltiples se conservan. Una vinculación de tipo `PLAN` con el mismo valor numérico que un control no se muestra como evidencia de control. |
| Revisiones de catálogo | El contrato histórico usa las revisiones registradas en el `VER_JSON` exacto. Los snapshots/pins físicos de `CREV` y recursos se reutilizan de la evidencia P09 aprobada; esta intervención no los reescribe ni vuelve a certificar su Gate. |

Las reglas de acceso de lectura siguen las políticas previas del módulo y de P03. Este cambio no inventa autorización por fila ni amplía acceso.

## 4. Cambios versionados

- [`DynamicEvaluationProjectionReadRepository.cs`](../../backend/RL.API/Features/MatricesRiesgos/Persistence/DynamicEvaluationProjectionReadRepository.cs): detección fail-closed de relación física faltante sin ocultar la evaluación mediante joins internos.
- [`DynamicEvaluationProjectionService.cs`](../../backend/RL.API/Features/MatricesRiesgos/Application/DynamicEvaluationProjectionService.cs): conversión del defecto referencial a `409`, mensaje seguro y registro de diagnóstico.
- [`DynamicEvaluationProjectionTests.cs`](../../backend/RL.API.Tests/Features/MatricesRiesgos/DynamicEvaluationProjectionTests.cs): casos V1/V2 de una misma familia con contratos y revisiones de catálogo distintos; respuesta `409` para lecturas individual y por lote ante integridad incompleta.
- [`InstitutionalProjectionOracleIntegrationTests.cs`](../../backend/RL.API.Tests/Features/MatricesRiesgos/InstitutionalProjectionOracleIntegrationTests.cs): fixture opt-in, únicamente para el perfil desechable `LOCAL_XE`, que cubre V1/V2, familia archivada, contenido/hash persistidos, tres ancestros faltantes y relaciones tipadas/múltiples entre controles, ECO, planes, actividades, alertas, monitoreo y evidencias; compara huellas de lectura antes/después y elimina sus filas sintéticas en `finally`.
- **Rectificación de compilación de pruebas:** `DynamicEvaluationFieldDto` expone `CatalogoRevisionId`; cuatro aserciones nuevas lo referenciaban como `CatalogRevisionId`. CI reportó cuatro `CS1061` en los dos archivos anteriores. La corrección cambia únicamente esos nombres en las pruebas; no modifica DTO, servicio, endpoint ni comportamiento productivo.

No se modificaron frontend, controladores, autorizaciones, scripts SQL versionados, configuración, workflows, exportaciones ni datos institucionales. El test opt-in solo crea su tabla fixture en Oracle XE desechable; no ejecuta DDL institucional. El cambio local ajeno en `MatricesRiesgosReportesController.cs` y los archivos no rastreados del propietario permanecieron fuera del stage.

### Corrección focal posterior al Gate `50351297360`

El Gate terminó rojo en `InstitutionalProjectionOracleIntegrationTests.P10_HistoricalVersionAndLinkedRowsRemainBoundToTheirEvaluationAndTypedAncestor`: `ORA-02291`, restricción `FK_RL_MR_VER_FAM`, al insertar deliberadamente una versión histórica con `VER_FAMILIA_ID` ausente (línea 1626 del SHA evaluado). El test necesita ese estado físicamente inconsistente para comprobar que la lectura devuelve un error explícito en vez de ocultar o sustituir el ancestro. Las restricciones del XE compartido por el bootstrap no permitían construir ese caso; el test fallaba antes de ejecutar las aserciones de integridad.

El commit local `b28fc916` desactiva temporalmente, y solo durante ese fixture de CI con conexión `LOCAL_XE`, las tres FK que impiden crear los ancestros huérfanos sintéticos (`FK_RL_MR_VER_FAM`, `FK_RL_MR_EVA_RIE`, `FK_RL_MR_EVA_VER`). Antes de hacerlo verifica en `USER_CONSTRAINTS` que existen habilitadas y validadas; la limpieza elimina las filas sintéticas en orden hijo→padre y el `finally` las restaura con `ENABLE VALIDATE`. Si su estado inicial no coincide, el test falla cerrado sin cambiarlo. No cambia producción ni permite que el escenario use una conexión institucional.

## 5. Matriz de verificación

| Verificación | Estado | Evidencia / límite |
|---|---|---|
| Revisión focal del diff inicial | `PASS` | Cuatro correcciones de identificador en dos archivos de pruebas, publicadas antes del Gate `50351297360`. |
| `git diff --check` del delta actual | `PASS` | Revisión estática local; no ejecuta tests ni build. Una advertencia de conversión de fin de línea pertenece al archivo ajeno del propietario, no al diff staged de P10. |
| Gate inicial [50348684003](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50348684003) | `FAILURE` | El job principal falló en `Run .NET analyzers with compiler warnings blocking`; cuatro `CS1061` porque `CatalogRevisionId` no existe en el DTO (la propiedad contractual se llama `CatalogoRevisionId`). El error impidió compilar `RL.API.Tests`; estas pruebas no alcanzaron ejecución en ese run. El detector de alcance pasó. |
| Unitarias nuevas V1/V2 y `409` | `PASS_CI` | Compilación/analyzers y gates de tests alcanzados pasaron en el run `50351297360`; no se ejecutaron localmente. |
| Repositorio de matrices en Oracle XE | `PASS_CI` | `50351297360`: 16 ejecutadas, 16 aprobadas, cero omitidas. |
| Prueba P10 de ancestros históricos en Oracle XE | `FAILURE_CI_FIXTURE` | La clase ejecutó 10 pruebas (8 aprobadas, 1 fallida, 1 omitida); falló exclusivamente el test P10 al intentar insertar una versión huérfana con la FK habilitada. La lectura productiva no alcanzó esa aserción. |
| Corrección de fixture y nuevo Gate | `PENDING_PUSH_AND_CI` | Commit focal `b28fc916ee14444ade9f668961d4392e705d82a5`, solo en el test Oracle P10; no se ejecutó localmente. Debe validarse por CI antes de declarar PASS. |
| Resto de pasos posteriores al fallo | `NOT_REACHED` | El job se detuvo en el paso de proyección Block 6; pruebas, seguridad final y contenedores posteriores no deben presentarse como ejecutados en este Gate. |
| P01–P09 | `PRESERVED` | Gate y decisiones P09 reutilizados como antecedente; no se repitieron pruebas cerradas. |
| UAT visual/funcional | `NOT_RUN_BY_COD` | No hay cambios de UI; aceptación manual corresponde a Javier cuando aplique. |
| Oracle institucional / `main` / producción | `NOT_TOUCHED` | Sin conexión, SQL, DDL/DML ni despliegue. |

Los PASS indicados arriba se limitan a lo que el run `50351297360` alcanzó y reportó; no representan aprobación del escenario físico P10. La suite local, builds, lint, Docker, Playwright y Oracle local no se ejecutaron conforme al mandato. Un nuevo Gate remoto debe ejecutar el fixture corregido y los controles bloqueantes posteriores.

## 6. Respaldo, riesgos y estado

- El bundle de baseline se verificó antes de intervenir; SHA-256 consignado arriba. El respaldo está en custodia local restringida y queda fuera del stage.
- Riesgo residual: el fixture corregido debe demostrar por CI que restaura las tres restricciones y conserva las aserciones históricas. El Gate `50351297360` no certifica P10; las correcciones de compilación anteriores pasaron, pero el test físico P10 falló antes de consultar la proyección.
- No se borraron ni recalcularon históricos reales. El fixture sintético usa IDs aleatorios, filas temporales y limpieza acotada al perfil `LOCAL_XE`.
- Estado actual: `P10=READY_FOR_INDEPENDENT_REVIEW`; `POINT=P10`; `P11=NOT_AUTHORIZED`; `P10_CLOSED=NO`; `CHAT_REVIEW=PENDING`; `OWNER_ACCEPTANCE=N/A_NO_UI_IMPACT`.

## 7. Addendum de cierre técnico — ANTIG (`#7849887601`, Gate VERDE `50363114785`)

- **Causa raíz confirmada en Gate [50357871179](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50357871179) (`1d87a37b`):** `P10_HistoricalVersionAndLinkedRowsRemainBoundToTheirEvaluationAndTypedAncestor` falló en la línea 1647 con `ORA-01745: invalid host/bind variable name` por el uso del bind reservado `:start` en `RL_MR_PLANES` / `RL_MR_ACTIVIDADES`. La auditoría integral del fixture detectó además 6 usos del bind reservado `:date` en `RL_MR_SENALES_ALERTA`, `RL_MR_AUTOMONITOREO`, `RL_MR_EVIDENCIAS` y `RL_MR_EVIDENCIAS_VINCULOS` (líneas 1652–1662).
- **Corrección aplicada en `9a7f9cee86c045d0103adf6aae6155e633ae4bc4` (solo [`InstitutionalProjectionOracleIntegrationTests.cs`](../../backend/RL.API.Tests/Features/MatricesRiesgos/InstitutionalProjectionOracleIntegrationTests.cs), preservando el delta local válido de CODEX y sin tocar producción):**
  1. Conservados `:p10StartDate` y `:p10FinishDate` (delta local previo de CODEX) en `RL_MR_PLANES` y `RL_MR_ACTIVIDADES`.
  2. Reemplazados los 6 binds reservados `:date` por `:p10Date`.
  3. Blindado el `finally` con `try { DELETE ... } finally { RestoreP10CorruptLineageConstraintsAsync(...); }` para garantizar restauración `ENABLE VALIDATE` incluso ante excepción durante la limpieza de filas sintéticas.
  4. Emitidos los 4 tokens de verificación física P10 por `Console.WriteLine` y `_output.WriteLine`.
- **Evidencia real verificada en Quality Gate [50363114785](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50363114785) (`completed / success`, `58/58 PASS, 0 FAIL, 0 SKIP`):**
  - `P10_XE_HISTORY_EXACT_VERSION_AND_CATALOG_PINS=PASS`
  - `P10_XE_RELATIONS_EVALUATION_CONTROL_PLAN_ACTIVITY_MONITOR_EVIDENCE=PASS`
  - `P10_XE_READS_PRESERVE_JSON_HASH_AND_RELATION_COUNTS=PASS`
  - `P10_XE_SYNTHETIC_ORPHAN_FIXTURE_CONSTRAINTS_RESTORED=PASS`
  - `Passed P10_HistoricalVersionAndLinkedRowsRemainBoundToTheirEvaluationAndTypedAncestor [1 s]`
  - `BLOCK12_ORACLE_59_IDENTITY_DB_API_CONSOLIDATED=59/59`, `MATRICES_XE_REPOSITORY_TESTS=16/16`, `ISSUE66_P05_ORACLE_XE=PASS`, `ISSUE65_LEVEL5_ORACLE_XE=PASS`, analizadores .NET, ESLint, `npm audit`, pruebas unitarias backend/Angular, Playwright E2E y contenedores no-root PASS.
- **Omitido localmente:** cero pruebas, builds, lint, Docker, XE ni Playwright locales conforme a `#7849887601`. Cambio ajeno local (`MatricesRiesgosReportesController.cs`), P01–P09, `main`, `PROD` y Oracle institucional preservados intactos. **STOP P10; P11 no iniciado.**
