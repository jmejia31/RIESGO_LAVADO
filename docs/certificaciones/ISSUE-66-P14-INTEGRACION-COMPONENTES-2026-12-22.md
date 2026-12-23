# Expediente P14 — Integración de componentes — Issue #66

**Fecha local:** 2026-12-22 23:14 -06:00

**Colaborador:** COD

**Orden:** [Issue #66, comentario #7979648128](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-7979648128)
**Rama:** `desarrollo`

## Dictamen y alcance

`STATUS=READY_FOR_INDEPENDENT_REVIEW` · `P14_CLOSED=NO` · `NEXT_POINT=NOT_AUTHORIZED`.

Se completó una conciliación estática de las rutas, contratos, servicios, repositorios y scripts versionados que participan en D01–D08. No se encontró una divergencia de tipos o identidad demostrable entre los contratos de consulta y proyección inspeccionados. Se identificó una brecha funcional comprobable de propagación de cancelación en la consulta consolidada. La evidencia XE de P12 quedó aprobada en el Gate posterior `51115818562`; su aceptación funcional fue registrada por el propietario en #7962200609 y la revisión independiente de CHAT permanece pendiente según el expediente P12. P14 no autoriza editar el contrato de cancelación; requiere autorización focal.

No se modificó código, pruebas, workflows ni SQL ejecutable. No hubo consultas HTTP, DDL/DML, conexión a Oracle, despliegue o publicación de recursos.

## Identidad y continuidad

| Campo | Valor |
|---|---|
| `BASE_SHA` (HEAD documental antes de P14) | `9154939885749eb6ef8ef56bf04dcb7c5a7b4aef` |
| `HEAD_REMOTO_PREVIO` | `9154939885749eb6ef8ef56bf04dcb7c5a7b4aef` |
| `SOURCE_CODE_SHA` funcional | `bbd1d3af3742bf25742523713942d216b9f30442` |
| Delta acumulado de `bbd1d3af` a `9154939` | Solo documentación; `backend/`, `frontend/` y `database/` sin diferencias |
| `EVIDENCE_COMMIT_SHA` | Se consignará en el handoff de GitHub tras el push documental |
| `DDL` / escritura Oracle institucional | `NO` / `NO` |
| `SECURITY_SCAN` | `REUSED_P13_R2_CI_EVIDENCE`; no se inició un escaneo nuevo por ser un delta documental sin cambios funcionales |
| Quality Gates heredados | P12: [51115818562](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/51115818562), `SUCCESS`, SHA `2f81ac1a`, 58/58 pasos; Block 6 XE 9 PASS/0 FAIL/1 skip esperado, incluyendo P10 historical linked rows PASS. P13-R2: [51180274962](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/51180274962), `SUCCESS`, SHA `bbd1d3af`, 58/58 pasos. |
| Quality Gate propio de P14 | Ninguno esperado: solo cambia documentación y el alcance CI existente se respeta; no se ejecutó ni despachó otro Gate |

**Respaldo reversible previo:** `database_custodia_local/Respaldos/Issue-66-Punto-14/issue66-p14-baseline-9154939885749eb6ef8ef56bf04dcb7c5a7b4aef.bundle`. `git bundle verify` confirmó historial completo y referencia `refs/heads/desarrollo` en el SHA base. SHA-256: `C038AB97F003893E378C6594ADCDCE87D86FB6C6D06B59E9C68E77C7CAEC823A`. El respaldo es local de custodia y no se versiona.

El fetch y `ls-remote` previos al expediente confirmaron que la rama remota apuntaba al mismo `BASE_SHA`. No se detectó un commit de código posterior al verde P13-R2 ni un cambio concurrente de ANTIG en el HEAD consultado. El checkout contenía archivos no rastreados preexistentes; se preservaron y quedaron fuera del stage.

## Mapa técnico verificado

Las referencias de línea son las del `SOURCE_CODE_SHA` indicado, que coincide con el código funcional en el HEAD documental.

| Capa | Archivo / símbolo | Contrato o responsabilidad observada |
|---|---|---|
| API de matrices | `backend/RL.API/Features/MatricesRiesgos/MatricesRiesgosController.cs:21-24,278-313,442-560`; `MatricesRiesgosController.ListarEvaluacionesConsolidadas` | `[Authorize]`, `[ModuloAuthorize(10)]`, `AuthenticatedRegistrarScope`; consulta individual `GET /api/matrices-riesgos/evaluaciones/{id}`, lista `GET .../evaluaciones`, consolidado `GET .../evaluaciones/consolidadas`, familias/versiones y legado `GET .../consolidado/paginado`. |
| Contrato de solicitud consolidada | `Contracts/Evaluaciones/ConsultaEvaluacionesConsolidadasDto.cs:3-19` | Página/tamaño, modo (`PREDETERMINADA`, `FAMILIA`, `TODAS_AUTORIZADAS`), modo registrador, IDs de familia/versión/riesgo/registrador, fechas, estado, búsqueda y orden. |
| Contrato de respuesta y opciones | `Contracts/Evaluaciones/EvaluacionesConsolidadasPaginadasDto.cs:6-64` | Filas, totales/estados, contexto resuelto, familia/versión y opciones de familia, versión y registrador. `VersionOpcionConsolidadaDto` declara el indicador de contrato institucional de cálculo. |
| Normalización y aplicación | `Application/MatricesRiesgosAppService.cs:640-718`; `Domain/ConsultaEvaluacionesConsolidadasNormalizer.cs:25+` | Normaliza la consulta, resuelve familia predeterminada o familia solicitada, valida que `VER_ID` pertenezca a `FAM_ID` y entrega el mismo filtro normalizado al camino paginado o exportación. |
| Cache/decorador | `Application/CachedMatricesRiesgosAppService.cs:172-182` | El decorador delega el listado consolidado y su variante de exportación; no cachea esas respuestas de filas. |
| Oracle: consulta | `Persistence/MatricesRiesgosRepository.cs:2898-2940,2926-3116,4389+` | Implementa paginado/export, parámetros Oracle, joins por IDs persistidos, conteos sobre el mismo predicado y orden generado desde lista permitida. Filtro temporal sobre fecha de registro (`>= desde`, `< hasta`). Estado deriva del último flujo por `FLU_FECHA DESC, FLU_ID DESC`. |
| Scope de registrador | `Core/Security/AuthenticatedRegistrarScopeActionFilter.cs:17-105` | El actor `PROPIOS` proviene del `NameIdentifier` autenticado y reemplaza un ID aportado por cliente; los modos de alcance/tipo inválidos producen 400. El filtro no reemplaza `[Authorize]` ni `[ModuloAuthorize]`. |
| Angular API | `frontend/rl-app/src/app/features/admin/matrices-riesgos/data-access/matrices-riesgos.service.ts:89-100,240-264,393-501,589+` | Consumidores tipados para consulta consolidada, historial/vigente, evaluación individual y proyección institucional/dinámica. Los reportes consolidados usan métodos Excel/PDF del mismo servicio y el filtro de consulta aplicado. |
| Angular modelos | `frontend/rl-app/src/app/features/admin/matrices-riesgos/models/matrices-riesgos.models.ts:184-258,373-480`; `models/dynamic-evaluation-projection.models.ts:44+` | Tipos de lista individual, solicitud consolidada, filas, opciones y respuesta conservan IDs separados; proyección incluye identidad exacta de evaluación, familia, versión, registrador y estado. |
| Angular UI/contexto | `pages/matrices-riesgos/matrices-riesgos.component.ts:103-207,1037-1145,1385-1512,2474-2565,2677-2725,3360-3435`; `.html` (vista Consolidado) | Señales/contexto y pestañas; construye filtros y pagina; `cargarConsolidado` usa `solicitudId` y contexto de sesión para ignorar respuestas obsoletas; la proyección dinámica alimenta el detalle; export toma filtro de la consulta aplicada. |
| Proyección dinámica | `InstitutionalProjectionController.cs:14-18,46-80`; `Application/DynamicEvaluationProjectionService.cs:9-26,28-128`; `Persistence/DynamicEvaluationProjectionReadRepository.cs:41-94,105-168,180-240`; `Application/DynamicEvaluationProjectionMapper.cs:19-45,140-177,236+`; `Contracts/DynamicEvaluationProjectionDtos.cs:3-55` | GET institucional y genérico conservan rutas distintas. El loader genérico lee por `EVA_ID` y `EVA_VERSION_ID` exacto; valida relaciones/hashes, devuelve conflicto si la identidad histórica no cuadra y no recalcula en GET. Batch en lotes de 500, conteos y proyección dentro de transacción serializable de solo lectura, cancelable y rollback al finalizar. Clasificación institucional se basa en el contrato acreditado, no solo en el conteo de campos. |
| Proyección institucional/relaciones | `Persistence/InstitutionalProjectionReadRepository.cs:20-92,96-170,218-300,326-351`; `Application/InstitutionalProjectionService.cs:9-105` | Lee evaluación, riesgo, controles, planes/actividades, alertas, automonitoreo y evidencias en consultas por lote/snapshot; capacidades de monitoreo se evalúan en backend. No se sustituye la relación histórica de evaluación. |
| Exportación API | `MatricesRiesgosReportesController.cs:17-21,102-175,270-304` | `GET /api/matrices-riesgos/reportes/evaluaciones-consolidadas.xlsx` y `.pdf`; autenticación, módulo 10, scope de registrador, auditoría y bloqueo 409 si el conjunto para exportar no coincide con el total. Proyecta IDs ya seleccionados por la consulta autorizada. |
| Exportación productora | `Application/MatricesRiesgosReportExportService.cs:145-215,217-380,434-600,989+` | Mantiene grupos `(FamilyId, VersionId)`, separa contrato institucional y genérico, y relaciona valores/filas por `EvaluationId`; usa proyecciones dinámica e institucional y no recalcula al exportar. El Excel incluye hojas relacionadas y persistidas en el mismo conjunto. |
| Persistencia versionada | `database/19_matrices_riesgos/transicion/06_reconstruir_modelo_17_tablas.sql:91-230` | Fuente versionada inspeccionada, no inspección de la instancia activa. FKs: versión→familia (107); evaluación→riesgo y versión (148-154); proyección→evaluación, única por evaluación (157-165); flujo/control/plan/alerta/automonitoreo→evaluación (166-230); actividad→plan (196-201); vínculo evidencia→evidencia (211-215). El destino del vínculo además usa discriminador y entidad (`EVV_TIPO_ENTIDAD`, `EVV_ENTIDAD_ID`); el script no define FK polimórfica a cada entidad. |

## Matriz D01–D08

| ID / puntos | Reconciliación y evidencias existentes | Estado P14 | Remanente |
|---|---|---|---|
| **D01 — contexto, P01–P06** | Familia predeterminada, familia elegida, versión exacta, riesgo, evaluación y registrador se mantienen como IDs distintos en DTO/FE. `PREDETERMINADA` resuelve la familia; `FAMILIA` valida pertenencia; no se observa fallback de `EVA_VERSION_ID` a la versión vigente. Orden/contexto UI evita que una respuesta de solicitud anterior reemplace una consulta nueva. | `PASS_STATIC` | Las respuestas tardías se descartan en UI, pero la solicitud HTTP sigue ejecutándose; ver GAP-CANCELACIÓN en D02. No se repitieron UAT de P04/P06. |
| **D02 — consultas Oracle, P05/P09/P11** | Controller→app service→normalizador→repositorio; filtros de familia/versión/riesgo/registrador/estado/texto/fecha y orden están tipados/parametrizados; count usa el mismo `WHERE`; el modo propio se toma del JWT. `CachedMatricesRiesgosAppService` delega sin cachear filas consolidadas. Reusadas: P05 CI/Oracle XE previos y P13-R2 Gate `51180274962`, sin nueva ejecución P14. | `PASS_STATIC` con `GAP` | **GAP-CANCELACIÓN:** el endpoint consolidado no recibe `CancellationToken` (`MatricesRiesgosController.ListarEvaluacionesConsolidadas`), ni el servicio/interfaz/repositorio; el frontend no guarda/termina la suscripción, solo valida secuencia/contexto. La lectura Oracle de ese listado continúa aunque se cambie el contexto o se cierre la vista. La consulta inicial de export tampoco pasa el token recibido a `ListarEvaluacionesConsolidadasParaExportacionAsync`; la fase batch posterior sí recibe token. Requiere autorización focal para propagar token end-to-end y pruebas específicas de desconexión/cambio rápido; no se implementó en P14. |
| **D03 — proyección unificada, P07/P08/P10** | Detalle genérico resuelve `EVA→VER→FAM` por FK exacta y hash; `InstitutionalProjectionMapper` mantiene adaptación especializada por contrato institucional acreditado. No recalcula ni cambia históricos. Pruebas existentes: `DynamicEvaluationProjectionTests`, `InstitutionalProjectionBatchServiceTests`, `InstitutionalProjectionOracleIntegrationTests`; evidencia física P13 y P13-R2 Gate `51180274962` reusada. | `PASS_STATIC` / evidencia previa | No se reabrió la validación XE genérica/institucional; ningún acceso a Oracle en P14. |
| **D04 — interfaz, P04/P06–P08** | La UI consolidada opera con el mismo modelo tipado, contexto de consulta aplicado, paginación y detalle dinámico. La lista individual conserva `listarEvaluaciones` como contrato independiente del consolidado; renderer y modal existentes se conservan. | `PASS_STATIC` | Aceptación visual P13 heredada del propietario; no se repitieron pruebas visuales. |
| **D05 — sin cálculos, P13** | El clasificador `EvaluationCalculationContractClassifier` distingue `SinCalculo` del resto por datos/relaciones de contrato, no por nombre; P13 reporta `{}` válido, `null/no aplica`, cero pins/proyecciones ficticios. Se reutilizan el ciclo Oracle XE físico P13 y la paridad XLSX/PDF de `51180274962`. | `PASS` según evidencia y aceptación del propietario | P13 se registra cerrado por la instrucción expresa de Javier en #7979648128. No se atribuye revisión independiente integral de CHAT. |
| **D06 — relacionados, P07–P10/P11** | Lotes de proyección institucional fijan snapshot serializable; consultas de mitigación/monitoreo filtran por EVA/plan y el detalle usa IDs de evaluación exactos. Evidencia polimórfica se identifica por tipo+ID; su asociación al ancestro depende de validación de aplicación porque el script solo FK a EVI. Se preservan la fuente de monitoreo y la selección B10 existentes, sin modificación. | `PASS_STATIC` / `BLOCKED_EVIDENCE` acotado | La lectura estática no acredita aislamiento vivo por principal ni revalida concurrencia Oracle. La brecha de cancelación del listado también afecta la consulta que precede a exportación, no la política de ancestro. No se afirma certificación P10 nueva. |
| **D07 — exportaciones, P12** | Los endpoints reutilizan filtros/población, proyecciones batch y agrupación por familia+versión; se conserva fecha, encabezado combinado y conteo de datos probados en P13-R2. El Gate correctivo P12 `51115818562` sobre `2f81ac1a` fue `SUCCESS`, 58/58 pasos; Block 6 XE reportó 9 PASS/0 FAIL/1 skip esperado y el caso `P10_HistoricalVersionAndLinkedRowsRemainBoundToTheirEvaluationAndTypedAncestor` pasó. El propietario registró P12 aceptado funcionalmente en #7962200609. | `PASS` integración técnica heredada | No se vuelve a declarar `P12_CLOSED`: el expediente P12 conserva revisión independiente de CHAT pendiente. El Gate rojo `51104356831` y la omisión XE informada en ese intento fueron supersedidos por el Gate verde `51115818562`; no son el estado actual. |
| **D08 — certificación futura, P15–P17** | Mapa de dependencia: P15 matriz CP01–CP19 y Gate sobre SHA; P16 UAT/CP20 y flujo de extremo a extremo con Javier; P17 dossier final, verificación de CHAT y decisión explícita del propietario. La orden reporta validaciones progresivas P16 del propietario. | `PASS` como preparación documental; ejecución `NOT_AUTHORIZED` | No se certifica CP20 ni P16 integral. No se ejecutó ni cerró P15, P16 o P17. |

### Grafo de dependencias

```text
P01 → P02 → P03 → P04 → P05 → P06 → P07 → P08 → P09 → P10 → P11 → P12 → P13 → P14 → P15 → P16 → P17
```

`D01=P01–P06` · `D02=P05/P09/P11` · `D03=P07/P08/P10` · `D04=P04/P06–P08` · `D05=P13` · `D06=P07–P10/P11` · `D07=P12` · `D08=P15–P17`. P14 integra evidencia y dependencias, no habilita saltos.

## Brecha funcional para autorización focal

**Causa raíz:** no existe parámetro de cancelación en el contrato de consulta consolidada: falta en la firma HTTP `MatricesRiesgosController.ListarEvaluacionesConsolidadas`, en `IMatricesRiesgosAppService`/`MatricesRiesgosAppService`, en `IMatricesRiesgosRepository`/`MatricesRiesgosRepository` y, por consiguiente, no se puede pasar a `OpenAsync`/lectores Oracle en este camino. Angular usa un contador de solicitud para ignorar respuesta vieja; esto evita pintar datos obsoletos, pero no cancela consumo de conexión/consulta. La ruta de exportación recibe `CancellationToken`, pero la consulta inicial no lo reenvía.

**Corrección mínima que requiere autorización separada:** añadir el token existente a ambos endpoints GET, interfaces/implementaciones/decorador y lectura paginada/exportadora hasta los comandos Oracle; mantener guardas de secuencia FE y el token de la proyección batch. No modificar filtros, autorizaciones ni contratos de payload. **Validación focal propuesta en GitHub Actions (no ejecutada aquí):** la consulta se cancela al cambiar de contexto/cerrar la petición, una respuesta tardía no reemplaza contexto nuevo, export cancelada no emite archivo parcial y las suites directas de consolidado/exports pasan. Se evitaría rerun de áreas sin dependencia demostrable.

## Evidencia reutilizada y límites

- **P13-R2:** Gate `51180274962`, SHA `bbd1d3af3742bf25742523713942d216b9f30442`, 58/58 pasos exitosos según la orden vigente. Reutilizado como evidencia heredada, no reejecutado.
- **P13 original/R1:** Gate `51144898004` y `51158949575` aparecen en el expediente P13; se conservan como historial, no se atribuye una nueva ejecución P14.
- **P12:** Gate correctivo `51115818562` (`2f81ac1a`) documenta `58/58 PASS`, Block 6 XE `9 PASS / 0 FAIL / 1 skip esperado`, y la prueba P10 histórica/relaciones pasó. La aprobación funcional del propietario se registró en #7962200609. Se conserva `P12_CLOSED=NO` hasta revisión independiente de CHAT; el Gate rojo anterior está supersedido.
- **Pruebas localizadas, no ejecutadas:** `MatricesRiesgosP05EvaluacionesConsolidadasTests`, `MatricesRiesgosP05OracleIntegrationTests`, `P11AuthenticatedRegistrarScopeTests`, `DynamicEvaluationProjectionTests`, `InstitutionalProjectionBatchServiceTests`, `InstitutionalProjectionOracleIntegrationTests`, `MatricesRiesgosP12DynamicExportTests` y `MatricesRiesgosPhase11ReportExportTests`.
- **No ejecutado por orden:** pruebas, build, restore, lint, Docker, Oracle XE, SQL/HTTP institucional, Playwright y UAT visual. No se afirma PASS local. `git diff --check` y consistencia estática del índice se verifican sobre el delta documental antes del push.
- `codex-graph` se consultó como mapa; su índice local incluyó carpetas no rastreadas del entorno. Se resolvieron símbolos contra los archivos versionados y el código directo, no contra nodos duplicados del graph.

## Resultado de seguridad y cambios de alcance

Los controllers consolidados, de reporte y proyección inspeccionados requieren autenticación y módulo 10. El filtro `PROPIOS` deriva el actor del JWT; no se observó una ACL de registrador independiente en este contrato y no se la inventó. Las opciones, detalle, relaciones y exportación se documentan como rutas con gate de módulo/alcance existente; este análisis estático no acredita revocación viva, BOLA ni respuesta 401/403/404 en una instancia. No hubo alteración de permisos.

`FILES_CHANGED`: expediente P14 y sidecar; `INDEX.json`; expediente P12 y su manifiesto (adenda que reconcilia el Gate final y aceptación); expediente P13 y su sidecar; bitácora y estado colaborativo. `MAIN=UNTOUCHED`; `PROD=UNTOUCHED`; `DNP_IHSS=UNTOUCHED`; `ORACLE_INSTITUTIONAL_READ_WRITE=NO`; `DATABASE_DDL_DML=NO`; no se publicaron recursos.

**Cierre:** P14 queda listo para revisión independiente con brecha de cancelación expresamente visible; D07/P12 conserva Gate verde y aceptación funcional heredada. `P14_CLOSED=NO` hasta revisión de CHAT. P15/P16/P17 permanecen sin nueva ejecución/autorización. **STOP P14.**
