# Issue #66 — P14, remanentes focales de UAT (2026-12-27)

- **Autor:** COD.
- **Orden aplicada:** [comment 8122522731](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-8122522731).
- **Rama:** `desarrollo`.
- **BASE_SHA:** `3e21d012f1f2ae183b17b2e9dff2bc870d450a22`.
- **SOURCE_CODE_SHA:** `8e52475bd0f3c3cbcb509c9e83a1a8fe8b818b57` (delta funcional, import requerido y texto contextual de efectividad vacía; el push/evidencia remota se documentan en el comentario final de la Issue).
- **EVIDENCE_COMMIT_SHA:** se identifica en el comentario final de la Issue; el expediente no se atribuye su propio SHA.
- **Estado actual:** `QUALITY_GATE_SUCCESS; READY_FOR_INDEPENDENT_REVIEW`; Gate 52137760895 terminó verde sobre HEAD `7f917da5a291c5fd5102eafd347a7c0a8b8149be`. UAT visual/funcional de Javier y revisión independiente de CHAT siguen pendientes. `P14_CLOSED=NO`; P15–P17 no iniciados.

## Respaldo y estado inicial

- `origin/desarrollo` y HEAD local se verificaron en `3e21d012f1f2ae183b17b2e9dff2bc870d450a22`; se recibió con `git pull --ff-only` sin divergencia.
- Respaldo remoto previo al cambio: [`respaldo/issue-66-p14-remanentes-20261227-3e21d012`](https://github.com/jmejia31/RIESGO_LAVADO/tree/respaldo/issue-66-p14-remanentes-20261227-3e21d012), confirmado por `git ls-remote` en el SHA base.
- Bundle local completo con 61 refs: `git bundle verify` pasó y se restauró en un clon temporal en el mismo SHA. SHA-256: `423AA8D2F6C4682A9AEA378A6B555DF17F61BAC43E396F58B4A40C4E191A5B52`.
- El archivo separado de entradas sin seguimiento se verificó mediante manifiesto de tamaños y SHA-256 antes/después (658 entradas; 69.010 archivos/symlinks). SHA-256 del archivo: `53A18BCCA1A60FBD326E95804806334B6BD5A773E0C406DE068E6BFEBDDD1354`. Permanece en custodia local y no se publicó.
- No había un workflow de Quality Gate en ejecución antes de preparar el cambio. Los Gates anteriores `51883289765` y `51886251104` estaban completados en verde.

## Diagnóstico y corrección

### Etiquetas visibles

El resumen persistido de cálculos conserva claves estables, pero el detalle las usaba directamente como rótulos. El mapper dinámico también permitía que una clave/ID técnico usado como etiqueta cayera al usuario. Ahora toma primero la etiqueta declarada por la definición exacta de la versión; si esta es técnica, utiliza los metadatos del campo canónico gobernado. Cuando no hay etiqueta verificable presenta `Campo sin etiqueta visible` en el detalle y `Resultado calculado` para una entrada persistida que no resuelve a un campo. Las claves internas, valores, definición histórica y trazabilidad permanecen intactos.

PDF y Excel aplican el mismo resolvedor al encabezado de resultados persistidos. Los campos de la estructura variable continúan usando las etiquetas y valores visibles de la proyección de la familia y versión seleccionadas. No se añadieron contratos de 82 campos/seis bloques, capitalización heurística ni catálogo rígido.

### Efectividad, estado y fuentes independientes

La fuente del registro manual de efectividad es `RL_MR_EVALUACIONES_CONTROL` (`ECO_EFECTIVIDAD`, `ECO_COMENTARIO`), ligada a su control por `ECO_CONTROL_ID`. El estado operativo del control y los datos de monitoreo proceden de `RL_MR_CONTROLES_RIESGO` (`CON_ESTADO`, `CON_ESTADO_MONITOREO`, `CON_EFECTIVIDAD_MONITOREO`). La lectura anterior proyectaba el control y sus campos de monitoreo, pero no el historial ECO; por eso podía perderse el 4 % y su comentario en la vista dinámica/exportación, aunque la consulta de Mitigación tuviera el registro. Que los campos de monitoreo sean `NULL` no invalida una efectividad manual registrada.

La lectura por lote ahora incluye el historial ECO por identidad de control y evaluación, ordenado por `ECO_ID` descendente; conserva cada registro. El detalle muestra el control preventivo, su automatización manual, estado activo, historial de efectividad y comentario por separado de estado/efectividad de monitoreo. Excel/PDF exportan la historia manual con sus rótulos, valor y procedencia, y conservan de forma separada estado y efectividad de monitoreo. El exportador comprueba que cada historial pertenezca al EVA y control exportados. No se copian valores entre fuentes, no se rellenan nulos con cero/activo, no se recalcula ni modifica historial.

La mención de EVA #117 y su 4 % proviene de la evidencia UAT de Javier. No se leyó Oracle institucional ni se verificaron sus filas directamente. Los nuevos casos reproducibles usan fixtures sintéticos aislados: EVA A con control activo, 4 % y comentario, monitoreo nulo; EVA B conserva su propia efectividad distinta. El test existente de Oracle XE compara el fingerprint antes/después y no se conecta a datos institucionales.

### Paginación H13-B reutilizada

No hubo cambio a la paginación. El expediente anterior P14-R3 H10/H13-B/H13-C ya registra la prueba sintética de 201 elementos, dos páginas, recepción del último registro, identidad/continuidad y rechazo de páginas incompletas/duplicadas, fallidas o con contexto inconsistente. Sus Gates `51883289765` y `51886251104` se confirmaron completados en verde antes de esta intervención. Se reutiliza esa evidencia y no se insertan registros reales ni se repite la suite de paginación.

## Archivos fuente del delta

- `backend/RL.API/Features/MatricesRiesgos/Contracts/DynamicEvaluationProjectionDtos.cs`
- `backend/RL.API/Features/MatricesRiesgos/Persistence/DynamicEvaluationProjectionReadRepository.cs`
- `backend/RL.API/Features/MatricesRiesgos/Persistence/InstitutionalProjectionReadRepository.cs`
- `backend/RL.API/Features/MatricesRiesgos/Application/DynamicEvaluationProjectionMapper.cs`
- `backend/RL.API/Features/MatricesRiesgos/Application/MatricesRiesgosReportExportService.cs`
- `frontend/rl-app/src/app/features/admin/matrices-riesgos/models/dynamic-evaluation-projection.models.ts`
- `frontend/rl-app/src/app/features/admin/matrices-riesgos/components/evaluacion-detalle-dinamico/evaluacion-detalle-dinamico.component.ts`
- `backend/RL.API.Tests/Features/MatricesRiesgos/DynamicEvaluationProjectionTests.cs`
- `backend/RL.API.Tests/Features/MatricesRiesgos/InstitutionalProjectionOracleIntegrationTests.cs`
- `backend/RL.API.Tests/Features/MatricesRiesgos/MatricesRiesgosP12DynamicExportTests.cs`
- `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.p07-detalle-dinamico.spec.ts`

## Verificación

- `git diff --check`: PASS; revisión de cambios y rutas afectadas completada.
- Regresiones añadidas para etiqueta de campo calculado por versión histórica/personalizada y fallback no técnico; proyección del historial ECO y aislamiento EVA/control; extracción física de XLSX/PDF con rótulos, comentario, 4 %, estado activo y monitoreo nulo; detalle dinámico con esas fuentes separadas.
- No se ejecutaron pruebas, compilaciones, instalaciones, Docker ni pruebas visuales localmente, conforme a la orden. La ejecución requerida es el Quality Gate automático del push coordinado. Su SHA, run y conteos observados se registran en el comentario final de la Issue; hasta entonces no se atribuye PASS a estos nuevos casos.
- El primer Gate del push, [52130503777](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/52130503777), terminó `FAILURE` en el SHA `f3f032fd515cbc2524101878e64695654a633276`. El paso “Validate canonical risk workbook text” ejecutó `dotnet run` y el log identificó dos errores `CS0103` en `InstitutionalProjectionReadRepository.cs`: faltaba importar `RL.API.Features.MatricesRiesgos.Domain`, donde vive `TextoVisibleUtf8Normalizer`. El control de scope pasó; el error impidió que el control de workbook terminara y detuvo los pasos posteriores. Corrección quirúrgica: una directiva `using` en el mismo archivo; no se cambió lógica. El SHA corregido es `598f0b61035c3d898bd1556241aaa87f92bfe2eb`; su Gate queda pendiente de la publicación correctiva y no se declara verde aquí.
- Segundo Gate [52131692286](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/52131692286), SHA `e770731ed3fbe098358add46e4bda62f26e13b64`, terminó `FAILURE` en el bloque E2E: `109 passed`, `7 skipped`, `2 failed`. Los dos fallos (`login-and-routing.spec.ts:748` y `matrices-uat-integral.spec.ts:799`) esperaban que el texto visible incluyera `frecuencia_residual_aux`; el navegador recibió `Frecuencia residual auxiliar` con su valor, y para el nulo `Resultado opcional`/`Sin valor`. Se clasifican como expectativas de UI desactualizadas, no como regresión funcional, porque exigían exponer la clave técnica que esta corrección debe ocultar. Se actualizaron únicamente estos dos specs: el primero exige los rótulos visibles y prohíbe ambas claves; el segundo conserva los 20 valores/resultados y exige rótulos presentes sin claves técnicas. No se redujeron aserciones matemáticas ni de seguridad. El nuevo Gate de esas aserciones queda pendiente de publicación; no se declara verde aquí.
- Tercer Gate [52134854626](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/52134854626), SHA `93583fcba7e77d7c4b9f1eb9342d2bbce282221e`, terminó `FAILURE` solo en el guardrail `ux-copy-context.regression.spec.ts`: Angular `1,377 passed / 1 failed`, backend `1,687 passed / 19 skipped`, E2E `111 passed / 7 skipped`. La única falla fue causada por el texto de estado vacío `Sin registros` agregado para controles sin historial ECO; el scanner institucional lo clasifica como genérico. Se conservó el guardrail y se reemplazó por el copy contextual `No se ha registrado efectividad para este control.` en el mismo bloque. Commit `8e52475bd0f3c3cbcb509c9e83a1a8fe8b818b57`. El Gate del nuevo SHA queda pendiente; no se declara PASS.
- Gate final [52137760895](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/52137760895), HEAD `7f917da5a291c5fd5102eafd347a7c0a8b8149be`: conclusión `SUCCESS`; control de alcance PASS, job principal 58/58 pasos PASS. Backend: 1,687 PASS, 19 SKIP, 0 FAIL. Angular: 115 archivos y 1,378 pruebas PASS. E2E: 111 PASS, 7 SKIP. Auditoría npm completa: 0 vulnerabilidades; fork de seguridad y construcción de contenedores PASS. Las comprobaciones Oracle XE usaron solo el servicio desechable de GitHub Actions.
- `GITHUB_REMOTE_VERIFIED`: el push quedó en `origin/desarrollo` en SHA `7f917da5a291c5fd5102eafd347a7c0a8b8149be`, verificado con `git ls-remote`; la rama local coincide para archivos versionados. Los archivos locales sin seguimiento ajenos se preservaron fuera del stage.
- H13-B se reutiliza desde los Gates verdes `51883289765` y `51886251104` (201 registros sintéticos, dos páginas); no se agregaron filas institucionales ni se repitió esa prueba.
- No se repitieron pruebas aprobadas de H13-B. No se accedió ni escribió Oracle institucional, no se alteraron formularios/recursos/históricos/datos reales, no se modificaron `main`, producción o DNP_IHSS, y no se tocaron filtros, permisos, motor de cálculo ni UAT visual.

## Enlaces y estado de colaboración

- `GITHUB_EVIDENCE_INDEX_URL`: [docs/certificaciones/INDEX.json](https://github.com/jmejia31/RIESGO_LAVADO/blob/desarrollo/docs/certificaciones/INDEX.json).
- `GITHUB_SIGNOFF_URL`: [Issue #66](https://github.com/jmejia31/RIESGO_LAVADO/issues/66).
- `GITHUB_REMOTE_VERIFIED`: `origin/desarrollo` y expediente se leyeron de GitHub; HEAD `7f917da5a291c5fd5102eafd347a7c0a8b8149be` coincide con la lectura remota.
- `SECURITY_SCAN`: auditoría npm de dependencias de producción y árbol completo PASS, cero vulnerabilidades, en Gate 52137760895.
- `REVIEW_READY`: listo para revisión independiente de CHAT y UAT Javier. Ambas siguen pendientes; P14 continúa abierta.

**Límite de esta entrega:** corrección del contrato de etiqueta y recuperación/presentación de efectividad manual ya persistida; no demuestra consulta de filas reales de EVA #117. La confirmación visual/funcional final pertenece a Javier. No iniciar P15, P16 ni P17.
