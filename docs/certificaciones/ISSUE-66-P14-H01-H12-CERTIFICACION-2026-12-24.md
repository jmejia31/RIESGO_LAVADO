# Issue #66 — P14 H01–H12: certificación dinámica integral

**Autor:** COD
**Orden:** [P14 definitiva, comentario 8014373180](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-8014373180)
**Fecha:** 2026-12-24 04:30 -06:00
**Rama:** `desarrollo`
**Estado:** `READY_FOR_INDEPENDENT_REVIEW / READY_FOR_OWNER_UAT`; `P14_CLOSED=NO`; P15–P17 no iniciados ni autorizados.

## Identificadores y evidencia primaria

- `BASE_SHA` de esta revisión final: `92d5e5a6d2f068127326ae14eaabba3cf4a8bf69`.
- `SOURCE_CODE_SHA`: `85de03aac5e3d7f084bdc0e331e3d52d4d1c3630`.
- `EVIDENCE_COMMIT_SHA`: `c433e21c56a8e989f4213c6297936ad77e8be2df` (commit que introduce este expediente; actualización de metadatos en el commit documental siguiente).
- `QUALITY_GATE`: [51561405956](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/51561405956), run #3084, `completed / success`, cuyo `head_sha` es `SOURCE_CODE_SHA`.
- `GITHUB_EVIDENCE_INDEX_URL`: [expediente P14 H01–H12 en `desarrollo`](https://github.com/jmejia31/RIESGO_LAVADO/blob/desarrollo/docs/certificaciones/ISSUE-66-P14-H01-H12-CERTIFICACION-2026-12-24.md).
- `GITHUB_SIGNOFF_URL`: [Issue #66](https://github.com/jmejia31/RIESGO_LAVADO/issues/66); revisión independiente de CHAT y UAT funcional/visual de Javier pendientes.
- Respaldo previo a la actualización documental: `%TEMP%/RIESGO_LAVADO-P14-H01-H12-before-evidence-85de03aa.bundle`, SHA-256 `DE7FF58A421942C3B46CF2F51C72863B28ED2D77064EB3097AD1D42645B21210`. `git bundle verify` confirmó historia completa y ref `desarrollo` recuperable.
- Evidencia de navegador CI: [artifact `block7-browser-evidence-51561405956`](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/51561405956/artifacts/17760030683), digest `sha256:19407760c2613a91d94d199777066ad447f5298535406f43e26e932774a4a500`, 11,247,228 bytes, no vencido al verificar.

## Alcance de esta actualización final

La intervención P14 acumulada ya estaba en `SOURCE_CODE_SHA`. El único delta de código de la última corrección de Gate fue de pruebas, en `backend/RL.API.Tests/Features/MatricesRiesgos/InstitutionalProjectionOracleIntegrationTests.cs`: se declaró y llenó `labelEndIndexes` en el helper de extracción de etiquetas PDF envueltas y se reutilizó para los límites de las aserciones. El fallo previo `CS0103: labelIndexes no existe` quedó corregido. No se retiró ni debilitó ninguna aserción; no se cambió lógica productiva.

El respaldo anterior a la intervención funcional P14 permanece documentado en los expedientes previos. El respaldo aquí listado cubre reversiblemente el SHA de código final antes de esta actualización documental.

## Quality Gate del SHA efectivo

Lectura directa de GitHub Actions:

- Job `Detect CI scope and validate control files`: `success`, 8 pasos: 6 `success`, 2 `skipped` por alcance control-only, 0 fallidos.
- Job `Validator, analyzers, build, tests, coverage, E2E and containers`: `success`, 58/58 pasos `success`, 0 fallidos y 0 omitidos.
- Backend: 1,720 pruebas aprobadas, 19 omitidas y 0 fallidas; cobertura de líneas 48.02%, ramas 43.73%.
- Angular: 115 archivos spec, 1,374 pruebas aprobadas; statements 71.40%, branches 64.10%, functions 70.94%, lines 74.51%.
- E2E integral Block 7: 110 aprobadas. Una prueba no relacionada con P14 (Issue 61, sesión) falló transitoriamente en el primer intento y pasó al reintento; queda registrado como flake recuperado, no como una prueba aprobada al primer intento.
- Browser/Oracle XE Block 7/9: 1 aprobada.
- Cálculo independiente: 34 cálculos del workbook comparados con el oráculo independiente, aprobados.
- Ciclo XE de resultados: 2,006/2,006 cálculos del workbook verificados en persistencia, API y exportaciones, aprobados.
- Controles dirigidos también aprobados: reproducción de la falla previa Full Matrix en Oracle XE descartable, proyección canónica Block 6, semántica de consulta de monitoreo Block 8, selección consolidada Block 10, 59 identidades de riesgo, 30 transiciones/auditoría, recuperación durable de base y archivos, contratos/contendedores, auditoría npm y paridad física PDF/Excel.
- Seguridad: los pasos de auditoría npm del Gate terminaron `success`. Esto acredita esos controles automatizados, no una auditoría externa distinta.

El Gate ejecutó el pipeline obligatorio integral configurado por el repositorio; no se lanzó un workflow manual adicional. Todas las instancias Oracle usadas por el Gate fueron descartables de CI, no Oracle institucional.

## Matriz de conciliación H01–H12

| Hallazgo | Causa raíz / criterio | Corrección y evidencia automatizada | Límite o estado de revisión |
|---|---|---|---|
| H01 | La publicación podía aceptar un objeto `runtimeCalculo` presente pero incompleto y omitir su reconstrucción desde bindings persistidos. | El servicio recompone pines exactos cuando hay recursos configurados, valida versiones/hash/dependencias y preserva formularios sin cálculo. Regresión backend para runtime ausente/incompleto y caso sin cálculo; suite backend y controles XE del Gate verdes. | No se leyó ni modificó el JSON institucional MR_RH01 v2. UAT real pendiente de Javier. |
| H02 | Los tres campos GTIC necesitaban valor inicial opcional y persistencia explícita de ambos estados del control de validación. | IDs canónicos 17–19 opcionales por defecto; Validaciones conserva cambios `true`/`false` hasta el validador de evaluación. Regresiones frontend/backend incluidas en las suites verdes. | Confirmación visual manual pendiente. |
| H03 | TypeScript no estrechaba un descriptor opcional a partir de un predicado booleano. | Guarda explícita antes de leer `campoCanonicoId`; strict TypeScript continúa habilitado. Build Release Angular del Gate aprobó. | No se ejecutó build local. |
| H04 | La selección de una fórmula podía dejar fuera dependencias transitivas y versiones exactas. | Resolución recursiva de fórmulas, funciones, parámetros y catálogos con pins/versiones elegibles; regresiones de gobierno y publicación. Suite backend/Level 5 de 47 recursos en Oracle XE descartable aprobadas. | No se autoaprueban recursos que no sean elegibles. |
| H05 | Una referencia a catálogo central podía entrar por una ruta interpretada como mutación de su definición. | Incorporación/desvinculación usa referencias/snapshots locales y mantiene protegido el recurso central; prueba de integración de gobierno aprobada en CI. | Sin escritura de catálogo institucional. |
| H06 | Usos directos/indirectos y pins debían corresponder con relaciones durables y la versión usada. | Persistencia y recuperación consultan dependencias fijadas por recurso/revisión; el Gate pasó suites de backend y ciclo de publicación. | La evidencia corresponde a fixtures sintéticos de CI, no a una inspección nueva de Oracle institucional. |
| H07 | Los estados no son un enum universal: `LEGACY_REVIEW`, `APPROVED` y estados de publicación tienen significado distinto según contrato y asociación. | Se preserva el comportamiento por tipo de recurso: asociaciones de formulario pueden consumir snapshots legacy compatibles; dependencias de cálculo nuevas exigen revisión aprobada elegible y pins exactos. Gate XE de CI aprobado. | Se respetó la evidencia Oracle aportada por Javier; COD no hizo transición ni consulta/escritura institucional. Si se solicita transición real, requiere autorización y procedimiento gobernado separados. |
| H08 | Un requisito legacy de código/versión de regla se aplicaba también a formularios cuyo runtime está gobernado por bindings o que no declaran cálculos. | Validación distingue runtime gobernado, declaración legacy coherente y formulario sin cálculos; no inventa recursos ni relaja inconsistencias. Pruebas de publicación, evaluación y formularios manuales aprobadas en el Gate. | UAT de publicación y evaluación real pendiente de Javier. |
| H09 | El selector/fallback `esContratoInstitucional6Bloques` prevalecía sobre el JSON de la versión y forzaba la estructura institucional. | El flujo Crear/Editar deriva secciones/campos/navegación/validaciones del JSON persistido de la familia y versión exactas. Los casos de 1 sección/19 campos, varias secciones, configuraciones variables e históricos están en las suites verdes. No existe requisito general de 82 campos ni seis bloques. | El registro canónico se conserva como biblioteca/metadatos; no define el formulario publicado ni sus campos requeridos. UAT visual pendiente. |
| H10 | Predicados `EsContratoInstitucional82Acreditado`, `EsContratoInstitucional82` y el fallback de seis bloques confundían compatibilidad canónica con requisito de todos los formularios. | Búsqueda de fuente en backend API y `frontend/rl-app/src` no encuentra esos predicados ni `EsContratoInstitucional6Bloques`. Los endpoints actuales de exportación consolidada llaman a `CrearExcelMatrizDinamicaAsync` y `CrearPdfMatrizDinamicaAsync`; proyección y detalle usan versión/JSON exactos. CI aprobó contratos dinámicos, exportación física y E2E. | Sigue existiendo el proyector/metadato canónico de 82 campos y un método interno de exportación fija “Matriz completa 82 campos”; el análisis de referencias no encontró una llamada desde controllers/rutas actuales. Se documenta como compatibilidad específica, no como gate del flujo dinámico. CHAT debe confirmar que esta frontera satisface la orden; no se eliminó esa representación aprobada ni se la presenta como dinámica. |
| H11 | Hacía falta probar matemáticas independientes, límites, persistencia y recuperación para la configuración efectivamente declarada. | CI cotejó los 34 cálculos del workbook contra oráculo independiente y recorrió 2,006 casos por persistencia/API/exportación en Oracle XE descartable; además pasó la suite completa de motores/dependencias. | La evidencia acredita el corpus matemático versionado por las pruebas; no pretende enumerar todas las combinaciones futuras posibles de miles de formularios. La UAT de configuraciones del propietario continúa pendiente. |
| H12 | El Gate 51460025992 combinó un preview solicitado aun cuando el formulario no configuraba cálculos, una espera E2E en la ruta de proyección anterior y una expectativa 409 que no llegó a observarse tras el timeout anterior. | Helpers E2E ahora condicionan preview a cálculos de la versión persistida; el detalle espera la ruta activa `/proyeccion` y compara su proyección dinámica; se mantuvo la aserción de concurrencia `409`. La integración directa `DraftEndpoints_CreateReadUpdatePreviewAndRejectStaleVersionAgainstOracle`, E2E y Gate completo aprobaron. | `proyeccion-institucional` permanece como alias de compatibilidad, pero no es la ruta usada por el flujo E2E actual. No se amplió un timeout ni se suprimió la prueba matemática o de concurrencia. |

## Clasificación del Gate rojo 51460025992

1. **Preview:** expectativa desactualizada en el helper E2E que llamaba a `calculo-preview` aun en formularios sin cálculo configurado. Se conservó y reforzó el caso de preview cuando la versión sí declara cálculo; la selección dinámica se deriva del JSON persistido.
2. **Concurrencia:** el `409` esperado no fue observado porque el flujo previo quedó atascado y el endpoint de actualización concurrente no se alcanzó. Esto no demostraba una regresión de concurrencia. Se conservó la aserción 409 y el test directo de borrador/versionado con Oracle XE pasó en el Gate actual.
3. **Ruta de proyección:** el test esperaba `/proyeccion-institucional` para el flujo de detalle, mientras el cliente actual usa `/proyeccion`. Se alineó la instrumentación con el contrato usado. El alias anterior se mantiene por compatibilidad y ambos exponen la proyección dinámica exacta; no se reinstaló una plantilla de 82 campos.

El Gate 51560370550 detectó después un error real de compilación en el helper de extracción PDF (`labelIndexes` no declarado). El delta de `SOURCE_CODE_SHA` lo corrigió sin tocar aserciones de contenido. Gate 51561405956 confirma el SHA corregido.

## Alcance, protección y validación pendiente

- `git diff --check`: PASS en esta intervención; lectura de Git confirma `HEAD=origin/desarrollo=85de03a` previo al stage documental.
- No se ejecutaron localmente pruebas, compilaciones, instalaciones, Docker, Oracle XE ni Playwright. Los conteos anteriores provienen del Gate de GitHub Actions.
- No se modificó `main`, producción, DNP_IHSS, Oracle institucional, datos institucionales ni versiones históricas.
- Los archivos no rastreados ajenos detectados en el checkout se preservaron; no se incluyeron en el stage.
- `SECURITY_SCAN=PASS` para los pasos de auditoría npm del Gate.
- `GITHUB_REMOTE_VERIFIED=POST_PUSH_READBACK_REQUIRED`; la confirmación se registrará en el comentario de handoff de Issue #66 luego de leer el archivo y HEAD remotos.
- `REVIEW_READY=YES`; `CHAT_REVIEW=PENDING`; `OWNER_UAT=PENDING`; `P14_CLOSED=NO`; `NEXT_POINT=NOT_AUTHORIZED`.

### Referencias de continuidad

- Expediente acumulativo previo H01–H09: [`ISSUE-66-P14-R2-PUBLICACION-FORMULARIOS-2026-12-23.md`](ISSUE-66-P14-R2-PUBLICACION-FORMULARIOS-2026-12-23.md).
- Errores Gate 51460025992 y base de etiquetas: [`ESTADO_COLABORACION.md`](../0.0%20Documentación/ESTADO_COLABORACION.md), sección de 2026-12-23.
- Issue/orden y recepción del sign-off: [Issue #66](https://github.com/jmejia31/RIESGO_LAVADO/issues/66).
