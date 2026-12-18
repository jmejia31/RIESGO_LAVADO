# Expediente técnico — Issue #66 · P10 Históricos y relaciones de información

## 1. Identificación y evidencia

| Campo | Valor |
|---|---|
| Responsable | `COD` |
| Rama | `desarrollo` |
| Baseline | `a3fbc1e27db5ab8b1b84ad4f977f807a58cd83fc` |
| `SOURCE_CODE_SHA` candidato corregido | `3f1c3cd80f019b505bc160e32c4ce2ccd168e46d` |
| Publicación del candidato corregido | Pendiente del push selectivo; remoto actual conserva `f1bbfb4217b95060e36495f56fd42f2100f5c95c` |
| Quality Gate inicial | [50348684003](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50348684003), `completed / failure` sobre `f1bbfb4217b95060e36495f56fd42f2100f5c95c` |
| Gate del candidato corregido | Pendiente de ejecución remota después del push; no atribuir el resultado del Gate inicial al candidato |
| Gate heredado P09 | [50335266206](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50335266206), `completed / success` para P09; no se presenta como certificación P10 |
| Respaldo de baseline | Custodia local restringida: `database_custodia_local/Respaldos/Issue-66-Punto-9/issue66-p10-baseline-a3fbc1e-20261218.bundle`; SHA-256 `6ADFA4CED35817740C993F7D7DDBED9E9B1A5AB1E5976B9CC8D394213D3FCD4E` |
| `EVIDENCE_COMMIT_SHA` | Pendiente de publicación documental |
| `GITHUB_EVIDENCE_INDEX_URL` | Pendiente de publicación documental |
| `GITHUB_SIGNOFF_URL` | Pendiente de publicar el sidecar SHA-256 |
| `GITHUB_REMOTE_VERIFIED` | Pendiente de verificar el push del candidato y expediente |
| `SECURITY_SCAN` | Gate inicial completó `SECURITY_AUDIT=PASS_FULL_TREE`; resultado del candidato corregido pendiente |
| `REVIEW_READY` | `WAITING_FOR_CORRECTED_GATE_AND_CHAT_REVIEW` |
| DDL / datos institucionales | `DDL_INSTITUCIONAL=NO`; Oracle institucional no consultado ni modificado. El test opt-in puede crear `RL_MR_EVALUACIONES_CONTROL` en Oracle XE desechable si aún no existe. |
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

## 5. Matriz de verificación

| Verificación | Estado | Evidencia / límite |
|---|---|---|
| Revisión focal del diff corregido | `PASS` | El delta de corrección contiene exclusivamente cuatro cambios de identificador en dos archivos de pruebas. |
| `git diff --cached --check` | `PASS` | Revisado para el delta de pruebas antes del commit `3f1c3cd8`. |
| Gate inicial [50348684003](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50348684003) | `FAILURE` | El job principal falló en `Run .NET analyzers with compiler warnings blocking`; cuatro `CS1061` porque `CatalogRevisionId` no existe en el DTO (la propiedad contractual se llama `CatalogoRevisionId`). El error impidió compilar `RL.API.Tests`; estas pruebas no alcanzaron ejecución en ese run. El detector de alcance pasó. |
| Unitarias nuevas V1/V2 y `409` | `PENDING_CI` | Corregido el nombre contractual en `DynamicEvaluationProjectionTests.cs`; no se ejecutaron localmente. |
| Integración Oracle XE P10 | `PENDING_CI` | Corregido el nombre contractual en `InstitutionalProjectionOracleIntegrationTests.cs`; debe compilar y ejecutarse mediante `LOCAL_XE` descartable en el Gate nuevo. No se ejecutó Oracle local ni institucional. |
| Gate del candidato `3f1c3cd8` | `PENDING_PUSH_AND_CI` | Debe verificarse sobre el SHA remoto efectivo antes de afirmar cualquier PASS. |
| P01–P09 | `PRESERVED` | Gate y decisiones P09 reutilizados como antecedente; no se repitieron pruebas cerradas. |
| UAT visual/funcional | `NOT_RUN_BY_COD` | No hay cambios de UI; aceptación manual corresponde a Javier cuando aplique. |
| Oracle institucional / `main` / producción | `NOT_TOUCHED` | Sin conexión, SQL, DDL/DML ni despliegue. |

No se declara ningún resultado PASS de pruebas nuevas hasta que exista salida verificable del workflow. La suite local, builds, lint, Docker, Playwright y Oracle local no se ejecutaron conforme al mandato P10. El Gate remoto es el control aplicable para el SHA publicado.

## 6. Respaldo, riesgos y estado

- El bundle de baseline se verificó antes de intervenir; SHA-256 consignado arriba. El respaldo está en custodia local restringida y queda fuera del stage.
- Riesgo residual: el Gate nuevo puede descubrir incompatibilidades del fixture Oracle XE; si ocurre, corregir solo causa P10 y conservar aserciones históricas. El fallo inicial fue una referencia de propiedad incorrecta en pruebas, ya corregida en el candidato local `3f1c3cd8`.
- No se borraron ni recalcularon históricos reales. El fixture sintético usa IDs aleatorios, filas temporales y limpieza acotada al perfil `LOCAL_XE`.
- Estado actual: `P10=CORRECTION_READY_FOR_REMOTE_GATE`; `POINT=P10`; `P11=NOT_AUTHORIZED`; `P10_CERTIFIED=NO`; `CHAT_REVIEW=PENDING`; `OWNER_ACCEPTANCE=PENDING`. No declarar aprobación hasta revisar el Gate del SHA corregido.
