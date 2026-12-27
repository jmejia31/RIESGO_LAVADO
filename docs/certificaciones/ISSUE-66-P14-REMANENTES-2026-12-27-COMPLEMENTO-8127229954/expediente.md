# Expediente técnico — Issue #66, remanentes P14

## Identificación y control

- Orden vigente: [Issue #66, comentario 8127229954](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-8127229954).
- Autor: COD. Rama: desarrollo.
- BASE_SHA: e619cfab9d05bbe1118730e6436832be0c1004a2.
- SOURCE_CODE_SHA: b8226122f369fad7ce78b25a21921516723e1eb1.
- Cambios de producto: 106ddcc4 (proyección dinámica, etiquetas visibles, relaciones y exportaciones); 66e73035 (miembro contractual codigoCatalogo).
- EVIDENCE_COMMIT_SHA: REPORTED_IN_FINAL_ISSUE_HANDOFF (el comentario final identifica el SHA documental exacto y evita una referencia autorreflexiva dentro del commit).
- QUALITY_GATE: [52181332503](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/52181332503), SUCCESS, evaluó exactamente b8226122f369fad7ce78b25a21921516723e1eb1. El job principal terminó 58/58 pasos y el job de detección de alcance/control terminó exitosamente.
- GITHUB_EVIDENCE_INDEX_URL: [índice de este expediente](INDICE.md); [índice central](../INDEX.json).
- GITHUB_SIGNOFF_URL: [Issue #66](https://github.com/jmejia31/RIESGO_LAVADO/issues/66); el comentario final contiene el enlace permanente de entrega.
- SECURITY_SCAN: npm audit completo aprobado, cero vulnerabilidades reportadas.
- REVIEW_READY: READY_FOR_CHAT_REVIEW_AND_OWNER_UAT.
- P14_CLOSED=NO; UAT de Javier y revisión independiente de CHAT pendientes. P15, P16 y P17 NOT_STARTED.

## Respaldo recuperable previo

Antes de cualquier cambio se creó y verificó el respaldo del checkout base e619cfab9d05bbe1118730e6436832be0c1004a2:

- Ref remoto: [respaldo/issue-66-p14-8127229954-e619cfab-20261227-122750](https://github.com/jmejia31/RIESGO_LAVADO/tree/respaldo/issue-66-p14-8127229954-e619cfab-20261227-122750).
- Bundle Git completo: SHA-256 13CF68A77F4DF39FE81CE7D867270006F25B1DF45238F79BFE5C9F3904FD2CDA; git bundle verify y restauración en espejo temporal coincidieron con el baseline.
- Snapshot separado de los objetos sin seguimiento preexistentes: SHA-256 A44A446AF17571828293FC023DF1A10DE08F65F67E0918BEBAA73C6D049C1A50; manifiesto SHA-256 BF5DDBF4671D91450C721392D8CD7EDFA407E86497A1F8308BD4ED028F96B256. Inventario verificado: 658 rutas, 76,299 entradas, 69,010 archivos y 1.426 GB.
- Los archivos ajenos se conservaron fuera del stage. El ref remoto permite recuperar el estado versionado completo; el snapshot local mantiene los elementos no rastreados tal como estaban antes de la intervención.

## Causas raíz y resolución

La revisión de la Issue y el historial separó los problemas de comportamiento de los resultados de CI:

1. Etiquetas y valores visibles. Algunas vistas y proyecciones necesitaban resolver la etiqueta visible del valor realmente persistido, sin convertir claves técnicas en texto de usuario. El cambio de producto reutiliza las etiquetas gobernadas, rotula expresamente los identificadores y usa un mensaje no técnico cuando la etiqueta no está disponible.
2. Nulos, ceros y porcentajes. La presentación debía conservar la diferencia entre null, undefined/dato no verificable, cero y valores finitos. El formateo presenta 0% y 4% como datos, representa la ausencia registrada por separado y evita producir NaN% o transformar datos no disponibles en cero.
3. Relaciones y actualización. Mitigación y Monitoreo mantienen identidades y colecciones asociadas a evaluaciones, controles, planes, actividades, alertas y automonitoreos. Las listas completas permanecen sin un límite fijo de elementos; se descartan respuestas tardías de un contexto que ya cambió y las operaciones exitosas refrescan la consulta seleccionada.
4. Fuentes semánticas independientes. La efectividad histórica del control (ECO) y el estado/efectividad de monitoreo siguen siendo fuentes separadas. Un 4% de una fuente no se copia a la otra; la ausencia de registro no se convierte en cero.
5. Contratos E2E atrasados. Los cinco Gates rojos intermedios descritos abajo expusieron un miembro contractual incorrecto o aserciones que seguían buscando copy/encabezados anteriores. Se actualizaron únicamente las expectativas o setup de prueba correspondientes, manteniendo unicidad, identidad, estado, valor y checks de exportación. No se revirtió la interfaz a etiquetas técnicas.

## Matriz de cobertura

| Área | Integridad que conserva el producto | Evidencia del Gate final |
|---|---|---|
| Evaluaciones y detalle dinámico | Familia y versión exactas, JSON persistido, campos y etiquetas visibles; ID solo donde el campo lo identifica | Unitarias Angular, E2E y proyección API aprobadas |
| Riesgos y consolidadas | Identidades EVA/riesgo explícitas; valores y estados legibles según el resultado real | Suite del job principal exitosa |
| Mitigación | Colecciones e identidades de controles, planes y actividades, con actualización luego de operaciones autorizadas | Suite y regresiones focales incluidas en Gate |
| Monitoreo | Alertas y automonitoreos completos; su fuente permanece separada de efectividad histórica | Suite y regresiones focales incluidas en Gate |
| PDF y Excel | Campos declarados por familia/versión, valores tipados, filtros e identidades preservados; sin límite estático de campos | Pruebas físicas con 10, 15, 25 y 150 campos; matrices mixtas/históricas; rechazo seguro entre versiones |
| Cálculos | 34 fórmulas y 2,006 resultados del workbook a través de persistencia Oracle XE desechable, proyección API y ambos formatos | Marcadores CI: BLOCK12_FORMULAS=34/34, BLOCK12_FORMULA_RESULTS=2006/2006, BLOCK12_FORMULA_FULL_CHAIN_ORACLE_XE=PASS |
| Paginación/cardinalidad | Listas relacionadas sin corte fijo; continuidad de páginas y datos | Evidencia H13-B previamente aprobada de 201 registros sintéticos reutilizada; CI también verificó 2,006 resultados sin requerir más filas institucionales |

Los tests de exportación del Gate incluyen formularios de 1 y 83 campos, casos físicos de 10/15/25/150 campos, mezcla de familias y versiones históricas, identidad filtrada, etiquetas visibles, texto largo sin truncamiento, cancelación y rechazo seguro si la proyección usa otra versión. Ninguna cantidad fija es un contrato del producto.

## Diagnóstico de Quality Gates

| Run / SHA | Resultado observado | Causa demostrada | Resolución |
|---|---|---|---|
| [52162739921](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/52162739921) / f91218c5 | Rojo: Angular TS2339 | El renderer usaba catalogoCodigo, ausente en CampoFormulario; el contrato define codigoCatalogo | Corregido en 66e73035; regresión conserva el fallback sin clave técnica |
| [52165257396](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/52165257396) / 98fa95f4 | Rojo: 2 localizadores E2E | Las opciones mostraban Evaluación ID: … · Riesgo ID: …; el spec buscaba #314 · | Solo localizadores actualizados en b6a39a17; se retuvo toHaveCount(1) |
| [52167276484](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/52167276484) / 23d99f5b | Rojo: 1 expectativa E2E de null | El estado NULL era correcto; la expectativa buscaba Sin valor (nulo) y el copy visible era Sin dato registrado | Solo la expectativa cambió en 83564ed3; estado y valor permanecieron verificados por separado |
| [52175583111](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/52175583111) / fafa8f9c | Rojo: aserción de proyección/exportación | El PDF/XLSX dinámico usa el encabezado visible Orden; el test exigía el encabezado antiguo Orden de exportación | Solo la aserción del test se alineó en 675f7977 |
| [52178483135](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/52178483135) / 675f7977 | Rojo: selector de sección PDF | El PDF tenía Evaluación ID {id} — Código de riesgo …; el test buscaba Evaluación {id} | Solo el prefijo esperado cambió en b8226122; se mantuvieron conteos y verificaciones de resultados |
| [52181332503](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/52181332503) / b8226122 | SUCCESS | Corrida final después de alinear expectativas anteriores | Job principal 58/58; job de scope/control success |

## Verificación automatizada final

Resultados leídos de los registros de GitHub Actions del run 52181332503:

- Backend: Failed 0, Passed 1687, Skipped 19, Total 1706.
- Angular/Vitest: 115 archivos de prueba aprobados (115/115).
- Playwright E2E: 111 pruebas aprobadas.
- Cálculos del workbook: 34 fórmulas y 2,006 resultados; referencia independiente y cadena Oracle XE descartable/API/proyección/exportaciones PASS.
- PDF y Excel físicos: tests dinámicos para 10, 15, 25 y 150 campos; mezcla de familias/versiones y controles de paridad aprobados.
- BLOCK12_ROP_CUMP_54_FULL_CHAIN_UI=34/34.
- npm audit: SECURITY_AUDIT=PASS_FULL_TREE; registros reportan cero vulnerabilidades.
- Job de alcance/control: success. Job principal: 58/58 pasos exitosos.

No se ejecutaron pruebas, compilaciones, instalaciones, Docker, Oracle XE ni validaciones visuales localmente. Oracle XE se usó únicamente dentro de pruebas descartables en CI. No se accedió ni escribió en Oracle institucional. No se volvió a lanzar manualmente un workflow ni se canceló una ejecución.

## Archivos y commits

Delta de producto desde el baseline:
- backend/RL.API/Features/MatricesRiesgos/Application/MatricesRiesgosReportExportService.cs
- backend/RL.API/Features/MatricesRiesgos/Domain/MatrizRiesgosCatalogoCanonico.cs
- frontend/rl-app/src/app/features/admin/matrices-riesgos/components/dynamic-field-renderer/dynamic-field-renderer.component.ts
- frontend/rl-app/src/app/features/admin/matrices-riesgos/components/evaluacion-detalle-dinamico/evaluacion-detalle-dinamico.component.ts
- frontend/rl-app/src/app/features/admin/matrices-riesgos/components/matrices-reporte-tabla/matrices-reporte-tabla.component.html
- frontend/rl-app/src/app/features/admin/matrices-riesgos/components/matrices-reporte-tabla/matrices-reporte-tabla.component.ts
- frontend/rl-app/src/app/features/admin/matrices-riesgos/components/matrices-riesgos-mitigacion/matrices-riesgos-mitigacion.component.html
- frontend/rl-app/src/app/features/admin/matrices-riesgos/components/matrices-riesgos-mitigacion/matrices-riesgos-mitigacion.component.ts
- frontend/rl-app/src/app/features/admin/matrices-riesgos/components/matrices-riesgos-monitoreo-operativo/matrices-riesgos-monitoreo-operativo.component.html
- frontend/rl-app/src/app/features/admin/matrices-riesgos/components/matrices-riesgos-monitoreo-operativo/matrices-riesgos-monitoreo-operativo.component.ts
- frontend/rl-app/src/app/features/admin/matrices-riesgos/utils/matrices-riesgos-catalogos-canonicos.ts

Regresiones y alineaciones de pruebas:
- backend/RL.API.Tests/Features/MatricesRiesgos/InstitutionalProjectionOracleIntegrationTests.cs
- backend/RL.API.Tests/Features/MatricesRiesgos/MatricesRiesgosP12DynamicExportTests.cs
- frontend/rl-app/e2e/block7-oracle-real.spec.ts
- frontend/rl-app/e2e/login-and-routing.spec.ts
- frontend/rl-app/e2e/matrices-uat-integral.spec.ts
- frontend/rl-app/src/app/features/admin/matrices-riesgos/components/dynamic-field-renderer/dynamic-field-renderer.component.spec.ts
- frontend/rl-app/src/app/features/admin/matrices-riesgos/components/matrices-reporte-tabla/matrices-reporte-tabla.component.spec.ts
- frontend/rl-app/src/app/features/admin/matrices-riesgos/components/matrices-riesgos-mitigacion/matrices-riesgos-mitigacion.component.spec.ts
- frontend/rl-app/src/app/features/admin/matrices-riesgos/components/matrices-riesgos-monitoreo-operativo/matrices-riesgos-monitoreo-operativo.component.spec.ts
- frontend/rl-app/src/app/features/admin/matrices-riesgos/utils/matrices-riesgos-catalogos-canonicos.spec.ts

Secuencia de cambios relevantes: 106ddcc4, 66e73035, b6a39a17, 83564ed3, 62a5c574, fafa8f9c, 675f7977 y b8226122; además de commits documentales que registran cada Gate.

## Límites y continuidad

- No se modificaron Oracle institucional, DNP_IHSS, main, producción, permisos, motor matemático, esquema/base institucional ni registros históricos.
- No se inventaron cantidades, etiquetas, valores, estados ni condiciones de aplicabilidad.
- El respaldo permite revertir al estado versionado previo; el snapshot preserva objetos no rastreados anteriores.
- Esta entrega deja código/evidencia en desarrollo; no equivale a aceptación funcional/visual del propietario ni revisión independiente de CHAT.
- P14 permanece abierta hasta aprobación expresa de Javier. P15, P16 y P17 no iniciados.
