# Expediente técnico — Issue #66, P14

## Control de versión y alcance

- Orden: [Issue #66, comentario 8127229954](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-8127229954).
- Autor: COD.
- Rama autorizada: `desarrollo`.
- `BASE_SHA`: `e619cfab9d05bbe1118730e6436832be0c1004a2`.
- `SOURCE_CODE_SHA`: `83564ed3e48b9223d1cef9b55bbaab3e277e3373`.
- `EVIDENCE_COMMIT_SHA`: el commit documental que contiene este expediente; el SHA exacto se registrará en el comentario final de Issue #66.
- `QUALITY_GATE`: run [52162739921](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/52162739921) rojo por TS2339 en `f91218c`; resuelto en `66e73035`. Run [52165257396](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/52165257396) compiló y pasó backend, pero falló en dos localizadores E2E obsoletos; corregidos en `b6a39a17`. Run [52167276484](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/52167276484) pasó backend (1,687 PASS/19 SKIP/0 FAIL), contratos dinámicos y PDF/Excel, pero falló en una expectativa E2E que esperaba el texto técnico `Sin valor (nulo)` para un campo con estado `NULL`; la UI presenta el rótulo `Sin dato registrado`. Corregido en `83564ed3`; Gate final de ese SHA pendiente.
- `GITHUB_REMOTE_VERIFIED`: lectura remota confirmó `23d99f5bcf7dbe0549ae76631d5f031291996165`; publicación de `83564ed3` y su expediente está pendiente.
- `GITHUB_EVIDENCE_INDEX_URL`: [índice de este expediente](INDICE.md).
- `GITHUB_SIGNOFF_URL`: pendiente del comentario final de entrega en Issue #66.
- `SECURITY_SCAN`: auditorías npm de producción y árbol completo pasaron en `52167276484`; el Gate total falló en E2E. Gate final para `83564ed3` pendiente.
- `REVIEW_READY`: `NO — AWAITING_FINAL_CORRECTIVE_QUALITY_GATE`.
- Estado de fase: `P14_CLOSED=NO`; UAT de Javier y revisión independiente de CHAT pendientes. P15, P16 y P17 no iniciados.

## Respaldo recuperable previo

El respaldo fue creado antes de editar y se verificó contra el baseline `e619cfab9d05bbe1118730e6436832be0c1004a2`:

- Referencia remota: `respaldo/issue-66-p14-8127229954-e619cfab-20261227-122750`.
- Bundle Git: `issue66-p14-8127229954-e619cfab-20261227-122750.bundle`.
- SHA-256 del bundle: `13CF68A77F4DF39FE81CE7D867270006F25B1DF45238F79BFE5C9F3904FD2CDA`.
- Verificación: `git bundle verify` aprobó; se restauró en un espejo temporal y se confirmó que el ref restaurado coincidía con el baseline.
- Archivo previo de objetos sin seguimiento: `issue66-p14-8127229954-e619cfab-20261227-122750-untracked-v2.tar.gz`.
- SHA-256 del archivo: `A44A446AF17571828293FC023DF1A10DE08F65F67E0918BEBAA73C6D049C1A50`.
- SHA-256 de su manifiesto: `BF5DDBF4671D91450C721392D8CD7EDFA407E86497A1F8308BD4ED028F96B256`.
- Inventario verificado: 658 rutas, 76,299 entradas archivadas, 69,010 archivos y 1.426 GB. Los archivos ajenos al cambio se preservaron fuera del stage.

## Causas y correcciones

### Diagnóstico de CI y corrección de compilación

El primer push de código/evidencia activó el Quality Gate [52162739921](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/52162739921), sobre `f91218c577cc63cc769ba70a95dbd6f02d5059f9`. El job de control de alcance concluyó `success`. El job principal pasó los controles previos; .NET reportó 1,687 PASS, 19 SKIP, 0 FAIL (1,706 total). El paso `Run repository quality gates` falló al compilar Angular con `TS2339: Property 'catalogoCodigo' does not exist on type 'CampoFormulario'` en `dynamic-field-renderer.component.ts:692`. La causa fue una referencia a una propiedad inexistente en el modelo; el contrato define `codigoCatalogo`. El fallo impidió atribuir un resultado Angular/E2E a esa ejecución.

La corrección focal quedó en `66e730358105306e07aa4b310babdeb705998e9d`: se cambió la lectura al miembro vigente `codigoCatalogo` y se añadió una regresión que verifica que, si el catálogo configurado no entrega etiqueta, se muestre `Etiqueta no disponible` y no se filtre la clave técnica. No se debilitó el renderer ni se cambió el contrato. `git show --check` pasó; no se ejecutaron pruebas ni compilaciones localmente. El nuevo Gate automático de Actions, posterior al push correctivo, sigue pendiente.

El Quality Gate [52165257396](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/52165257396), sobre `98fa95f412339db53ec6b8ec0fd27f80413e43b5`, confirmó que el error TS2339 ya no aparece; el backend reportó 1,687 PASS, 19 SKIP y 0 FAIL (1,706 total). El E2E falló con `toHaveCount(1)` y 0 opciones que coincidieran con `#314 ·` (retry: `#315 ·`). El componente presenta `Evaluación ID: <id> · Riesgo ID: <id> · <visible status>`, y el Gate previo [52141537277](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/52141537277) mostró PASS para ese escenario antes del cambio de etiqueta. El commit `b6a39a17680be63ccae5eb637ae42062908b220b` actualizó únicamente los dos localizadores al prefijo visible `Evaluación ID: <id> ·`, conservando `toHaveCount(1)`.

El Gate [52167276484](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/52167276484), SHA `23d99f5bcf7dbe0549ae76631d5f031291996165`, volvió a pasar compilación, controles de matrices/exportación y backend (`1,687 PASS / 19 SKIP / 0 FAIL`); la auditoría npm de producción y árbol completo pasó. El E2E de Block 12 verificó que el formulario muestra los cálculos declarados por la versión persistida. En Block 7, la aserción de estado `NULL` pasó, pero el helper esperaba el copy técnico `Sin valor (nulo)` y el detalle muestra `Sin dato registrado`. La causa es únicamente el mapeo esperado del helper E2E; no altera el valor nulo ni lo confunde con `0`, `No aplica`, error o pendiente. El commit `83564ed3e48b9223d1cef9b55bbaab3e277e3373` cambia esa única etiqueta esperada, conserva la aserción separada del estado y el cotejo exacto del valor, y no modifica código productivo. El Gate automático del SHA `83564ed3` está pendiente.

1. **Claves visibles en interfaces y reportes.** Algunas vistas mostraban el código del catálogo o el estado persistido sin una etiqueta; los exportadores imprimían códigos de estado, tablas internas y nombres/hash de IDs en títulos o pestañas. Se usan etiquetas de catálogos y estados ya definidos. Los valores desconocidos se presentan como `Etiqueta no disponible` o `Estado no disponible`, sin mostrar una clave como si fuera nombre. Los encabezados de identificación son explícitos (`Evaluación ID`, `Familia ID`, etc.); las hojas usan el nombre de familia y número de versión.
2. **Porcentajes y ausencia.** La conversión visual no separaba de forma uniforme `null`, valor no disponible y cero. Ahora el formato compartido conserva `0%`, presenta `4%`, devuelve ausencia registrada para `null` y `Dato no disponible` para `undefined`, tipos inválidos, `NaN`, infinito o cadenas no finitas. Los exportadores aplican la misma protección a valores dinámicos y resúmenes persistidos; no convierten errores en cero.
3. **Respuestas fuera de selección.** Mitigación y Monitoreo podían aceptar respuestas tardías de una selección anterior y dejar listas o detalles incongruentes. Se agregaron guardas por evaluación, control, plan y secuencia de solicitud. Cada operación exitosa emite la notificación de persistencia para refrescar el padre y actualiza localmente el contexto aún seleccionado; un resultado previo no reemplaza una selección actual.
4. **Independencia de datos.** La efectividad histórica del control y la efectividad/estado de monitoreo se mantienen en fuentes y etiquetas separadas. El 4% histórico no se copia a monitoreo, y la ausencia de registro de monitoreo no se representa como cero.
5. **Exportación dinámica.** PDF/XLSX conserva los campos y relaciones de cada proyección de familia/versión, traduce estados, valores relacionados y procedencia a etiquetas visibles, conserva las identidades reales en columnas ID y evita tokens no finitos. Los nombres de pestaña usan la familia y versión visible; los números/hashes de IDs no se usan como nombres visibles. El PDF corta texto en límites de palabra cuando existen, sin quitar contenido.

## Matriz focal de la orden 8127229954

| Área | Fuente/identidad preservada | Corrección de esta intervención | Evidencia automatizada propuesta al Gate |
|---|---|---|---|
| Evaluaciones y detalle | Proyección de la evaluación y versión exacta; campos según la definición persistida | Las etiquetas de catálogo/estado se presentan como texto visible; estados desconocidos no exponen claves; valores no finitos se muestran como no disponibles | Specs de detalle/campo dinámico y pruebas backend de proyección/exportación |
| Riesgos y consultas consolidadas | IDs de evaluación y riesgo permanecen como datos internos y aparecen solo en columnas rotuladas como ID | Encabezados explícitos y etiqueta visible del estado en la proyección consolidada | Specs de tabla consolidada y exportación física |
| Mitigación | EVA, control, plan y actividad conservan sus IDs y valores de servicio | Respuestas tardías se descartan por selección/solicitud; persistencia exitosa dispara refresco y protege el estado de otra selección | Specs focales de concurrencia/actualización de Mitigación |
| Monitoreo | Evaluación, control, alerta y automonitoreo permanecen asociados a su ID; estado/efectividad de monitoreo no se copia desde la efectividad histórica | Etiquetas visibles, selección vigente y refresco posterior a operaciones autorizadas, manteniendo nulo distinto de cero | Specs focales de concurrencia/actualización de Monitoreo |
| PDF y Excel | Secciones/campos/relaciones de cada proyección exacta y sus valores persistidos | Encabezados y pestañas legibles; etiquetas de estados, tipo y automatización; valores nulos/no finitos sin convertirlos a cero | Pruebas de artefactos PDF/XLSX y esquemas de 10/150 campos ya presentes en la suite |

El rastreo de cardinalidad en backend encontró que `ListarControlesAsync`, `ListarEvaluacionesControlAsync`, `ListarPlanesAsync`, `ListarActividadesAsync`, `ListarAlertasAsync` y `ListarAutomonitoreoAsync` recorren el resultado completo del lector, filtrado por el EVA/control/plan solicitado, sin `Take`, `LIMIT` ni corte fijo. `ObtenerBloque4Async` arma planes/actividades desde la unión por sus identidades; `ObtenerBloque6Async` mantiene la colección de alertas y los controles con sus evidencias. La UI presenta las listas mediante iteración identificada por ID, y carga todas las evaluaciones históricas de efectividad y automonitoreos en sus listas dedicadas. El `FirstOrDefault` del backend se usa para el resumen del último automonitoreo; no reemplaza la lista completa que muestra Monitoreo. El límite 200 se mantiene en la consulta paginada de evaluaciones y está fuera de las listas operativas 0..N; la evidencia H13-B existente cubre 201 registros sintéticos.

La intervención no reemplaza la fuente de verdad de ninguna relación ni introduce límites de cardinalidad. Mitigación y Monitoreo siguen consumiendo las colecciones dinámicas de sus servicios; los guardas nuevos evitan únicamente que una respuesta de un contexto anterior pise la selección actual. La confirmación de estas regresiones y los controles institucionales queda pendiente del workflow de GitHub Actions para el SHA publicado. Las capturas UAT sobre EVA #117 son datos reportados por el propietario: no se leyeron ni modificaron filas institucionales.

No se cambiaron persistencia, contratos REST, permisos, fórmulas, datos institucionales, registros históricos ni configuración Oracle. No se añadieron datos o estados institucionales.

## Archivos de código y regresión

- `backend/RL.API/Features/MatricesRiesgos/Application/MatricesRiesgosReportExportService.cs`
- `backend/RL.API/Features/MatricesRiesgos/Domain/MatrizRiesgosCatalogoCanonico.cs`
- `backend/RL.API.Tests/Features/MatricesRiesgos/MatricesRiesgosP12DynamicExportTests.cs`
- `backend/RL.API.Tests/Features/MatricesRiesgos/InstitutionalProjectionOracleIntegrationTests.cs`
- `frontend/rl-app/src/app/features/admin/matrices-riesgos/components/dynamic-field-renderer/dynamic-field-renderer.component.ts` y `.spec.ts`
- `frontend/rl-app/src/app/features/admin/matrices-riesgos/components/evaluacion-detalle-dinamico/evaluacion-detalle-dinamico.component.ts`
- `frontend/rl-app/src/app/features/admin/matrices-riesgos/components/matrices-reporte-tabla/matrices-reporte-tabla.component.ts`, `.html` y `.spec.ts`
- `frontend/rl-app/src/app/features/admin/matrices-riesgos/components/matrices-riesgos-mitigacion/matrices-riesgos-mitigacion.component.ts`, `.html` y `.spec.ts`
- `frontend/rl-app/src/app/features/admin/matrices-riesgos/components/matrices-riesgos-monitoreo-operativo/matrices-riesgos-monitoreo-operativo.component.ts`, `.html` y `.spec.ts`
- `frontend/rl-app/src/app/features/admin/matrices-riesgos/utils/matrices-riesgos-catalogos-canonicos.ts` y `.spec.ts`

Las pruebas cambiadas agregan cobertura de PDF/XLSX físicos, encabezados y nombres visibles, estados, etiquetas de control, ausencia/nulo/0/4%, no finitos, respuestas tardías y refresco post-persistencia. No se debilitaron aserciones matemáticas, de datos ni de seguridad.

## Verificación

- Ejecutado en esta intervención: `git diff --check` y `git diff --cached --check`, ambos sin errores de whitespace. Git emitió avisos de conversión CRLF para archivos de trabajo; no indican errores de patch.
- No ejecutado por instrucción: pruebas Angular o .NET, compilación, instalación, E2E, Playwright, Docker, Oracle XE, pruebas visuales o conexión/escritura a Oracle institucional.
- Ejecutado en Actions: runs `52162739921`, `52165257396` y `52167276484` terminaron rojos por las causas escalonadas documentadas arriba. Los dos últimos reportaron backend `1,687 PASS / 19 SKIP / 0 FAIL`; en `52167276484` también pasaron la UI dinámica de Block 12 y las auditorías npm; quedó un E2E fallido por el copy esperado para estado `NULL`. Se ajustó solo ese texto esperado. No se ejecutaron pruebas locales ni se lanzó `workflow_dispatch`.
- Estado de evidencia: el Gate del `SOURCE_CODE_SHA` `83564ed3` y la lectura remota de la siguiente publicación están pendientes. Este expediente no certifica cierre de P14.

## Límites y recuperación

Solo se autoriza la rama `desarrollo`. `main`, producción, `DNP_IHSS`, Oracle institucional, esquema y datos/versiones históricos permanecen fuera del cambio. Se conservaron sin stage los directorios/archivos ajenos preexistentes. Para revertir el código, se puede restaurar el ref de respaldo o el bundle verificado identificado arriba.
