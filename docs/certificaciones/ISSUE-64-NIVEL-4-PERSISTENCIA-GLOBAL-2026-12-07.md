# Issue #64 — Nivel 4: persistencia global y reutilización institucional

**Estado:** `PARTIAL — READY_FOR_INDEPENDENT_REVIEW`
**Autor:** COD
**Rama:** `desarrollo`
**SOURCE_CODE_SHA:** `73ea9944f8bdaf47103a23f95f18c1e6eddfa182`
**Issue:** [#64](https://github.com/jmejia31/RIESGO_LAVADO/issues/64)
**Quality Gate del SHA fuente:** `SUCCESS`, run [47785889463](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/47785889463).
**Oracle institucional:** solo lectura; `INSTITUTIONAL_DDL_DML=0`.
**Oracle XE:** solo esquema descartable/sintético.
**MP01 real/formulario publicado:** no modificado; `FORM_PUBLICATION=0`.

## Resultado ejecutivo

Se corrigió un caso de falso éxito al cargar la biblioteca de catálogos. La API ahora rechaza la creación del borrador cuando faltan las revisiones o las columnas de gobernanza del catálogo, informa que el borrador no fue creado y no usa una consulta de compatibilidad que podía tratar un esquema incompleto como una biblioteca vacía. Se actualizaron las pruebas de esquema y su bootstrap Oracle para representar las columnas de gobernanza versionada.

El cambio no acredita el cierre del Nivel 4. La prueba de crecimiento física disponible opera a nivel repositorio; no se ejecutó el recorrido autenticado Chromium + API real + XE, ni el reinicio de un proceso API conectado al mismo XE, ni la recuperación real de MP01 v2. Se conservan como parciales los criterios que exigen esas comprobaciones.

## Evidencia ejecutada

| Comprobación | Resultado y límite |
|---|---|
| Pruebas focales `CatalogWorkflowSchemaTests`, `MatricesRiesgosRepositorySqlContractTests`, `CatalogLibraryMergerTests` después del ajuste | `29 PASS / 0 FAIL / 0 SKIP`, salida local del 2026-12-07, build aislado para no sobrescribir el DLL que mantenía abierto la API local. |
| Validador de scripts de base de datos | `PASS`; 19 scripts activos, 16 alcanzables desde actualización segura. |
| Validador del paquete de revisiones de Issue #62 | `ISSUE62_CATALOG_REVISION_PACKAGE_STATIC_VALIDATION=PASS`; pre/postchecks y compatibilidad Oracle 11g revisados estáticamente. |
| Git diff check | `PASS` para el stage propio. |
| Suite backend amplia anterior a la corrección final del bootstrap | `1459 PASS / 0 FAIL / 23 SKIP`; Oracle integration omitida en esa ejecución sin la variable requerida. No sustituye la suite XE actual. |
| Integración contra XE descartable | En el run [47785889463](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/47785889463), el paso “Certify Matrices repository tests against disposable Oracle XE” terminó `11 PASS / 0 FAIL / 0 SKIP` usando el bootstrap corregido en el SHA fuente. El run también pasó las suites XE #62, purge sintético, coexistencia, integridad física B3, proyección, 30 transiciones, recuperación tras terminación de proceso y cálculos/exportaciones según los pasos del workflow. Esto no equivale al escenario específico UI autenticada + API de catálogo + esa misma XE con 11→12→13 y reinicio aislado de API. |
| GitHub Actions del commit anterior `ea80007bc5e821486c42c874d2ec4e3109150973` | Run [47784162885](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/47784162885) terminó `FAIL`: 9/11 tests Oracle; falló el fixture de gobernanza. La corrección del bootstrap se publicó en `73ea9944`. El run final [47785889463](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/47785889463) para SHA exacto `73ea9944f8bdaf47103a23f95f18c1e6eddfa182` terminó `SUCCESS`; sus dos jobs finalizaron correctamente, incluido el Gate integral y Oracle XE. |
| API local | Se verificó que PID 16352 ejecutaba `C:\RIESGO_LAVADO\backend\RL.API\bin\Debug\net10.0\RL.API.dll`; se reconstruyó y reinició en perfil `http`. Resultado observado: `/readyz=200`; DLL SHA-256 `93450A91C14393D6A21B8EF1BFC7D6F771662513792958A8B473C4EE2C2EB142`. Esta API no se usó para escritura de prueba y no se afirma que su Oracle sea XE. |
| Frontend local | `/main.js=200`. No hubo cambios de frontend, por lo que no se reinició el servidor 4200. Esto solo acredita disponibilidad HTTP, no prueba E2E. |
| Acceso Docker local | El CLI en `C:\Program Files\Docker\Docker\resources\bin\docker.exe` informa acceso denegado a `C:\Users\francisco.perez\.docker\config.json` y al pipe `npipe:////./pipe/docker_engine`. No se pudo ejecutar la prueba XE local en esta continuación. No se modificaron permisos. |

## Estado de criterios 18–24

| ID | Estado | Evidencia / remanente |
|---|---|---|
| 18 — Persistencia física al guardar borrador | `PARTIAL` | La transacción de persistencia existente fue ejercitada en tests de repositorio. Falta repetir la creación/edición por API autenticada y comprobar cabecera, elementos, revisión, hash, auditoría y `VER_JSON` en la misma conexión XE. |
| 19 — Disponibilidad global | `PARTIAL` | El escenario sintético de repositorio cruza familias y verifica lectura después de crear otra instancia de repositorio. Falta prueba de navegador y API real en el mismo fixture. |
| 20 — Recuperación de MP01 v2 | `BLOCKED_EXTERNAL` | No se recuperó ni modificó la versión real. Los requisitos acumulativos de identidad/respaldo/restaurabilidad institucional siguen parciales según expedientes #60–#63; no se ejecutó escritura institucional. |
| 21 — Sin falsos mensajes de éxito | `PARTIAL` | Ahora se falla cerrado ante esquema/revisiones incompletos; pruebas unitarias/contrato focales verdes. Falta verificar la respuesta HTTP y el mensaje en navegador ante biblioteca no disponible y vacío legítimo. |
| 22 — Asociaciones compatibles | `PARTIAL` | Las pruebas existentes de catálogo/compatibilidad no acreditan el recorrido completo de las asociaciones de los 82 campos contra los snapshots del mismo XE. |
| 23 — Transacción, concurrencia, cancelación, rollback y reintento | `PARTIAL` | Se reutiliza evidencia de rollback y concurrencia del conjunto Oracle anterior. Falta el escenario API completo de doble alta, cancelación, error precommit, respuesta perdida postcommit, reintento idempotente y versión obsoleta. |
| 24 — Eliminar, clonar, reabrir e historial tras reinicio | `PARTIAL` | El test del repositorio anterior recreó el repositorio y encontró datos persistidos. No se terminó la prueba requerida de API aislada tras reinicio, Chromium, clonación ni origen ausente. |

## Niveles acumulados y límites

- `LEVEL_1=PARTIAL`, `LEVEL_2=PARTIAL`, `LEVEL_3=PARTIAL`: se reutiliza el estado documentado; esta intervención no repitió sus auditorías ni aplicó escrituras institucionales.
- `LEVEL_4=PARTIAL`; `ISSUE64=OPEN`; ningún formulario fue publicado y no se iniciaron niveles posteriores.
- `INSTITUTIONAL_DDL_DML=0`; `OTHER_MODULE_WRITES=0`; `FORM_PUBLICATION=0`.
- No se tocaron MP01 real, datos Oracle institucionales, Excel original, `main` ni producción.
- Los cambios de la intervención se limitaron al control de esquema, pruebas/fixture Oracle y este expediente con sus índices de colaboración.

## Commits y publicación

- Corrección fail-closed: `ea80007bc5e821486c42c874d2ec4e3109150973`.
- Alineación del bootstrap Oracle y conversión invariante: `73ea9944f8bdaf47103a23f95f18c1e6eddfa182`.
- `LOCAL_REMOTE_SYNC=PASS` al verificar `HEAD=origin/desarrollo=73ea9944f8bdaf47103a23f95f18c1e6eddfa182` después del push.
- `GITHUB_REMOTE_VERIFIED=PASS`: la API de GitHub devolvió el expediente y sidecar desde `desarrollo`, y la ref remota coincide con `865bf4d50dd6cb9dd7c16083605f569834d0143f`.
- `GITHUB_EVIDENCE_INDEX_URL=https://github.com/jmejia31/RIESGO_LAVADO/blob/865bf4d50dd6cb9dd7c16083605f569834d0143f/docs/certificaciones/ISSUE-64-NIVEL-4-PERSISTENCIA-GLOBAL-2026-12-07.md`.
- `EVIDENCE_COMMIT_SHA=865bf4d50dd6cb9dd7c16083605f569834d0143f` (commit documental verificado por API; esta actualización deja registrada la lectura remota).
- `EVIDENCE_SHA256=CHECKSUM_SIDECAR`; el valor vigente está en el archivo `.md.sha256` junto al expediente (evita duplicar dentro del archivo el hash que debe calcularse sobre sí mismo).
- `GITHUB_SIGNOFF_URL=NOT_AVAILABLE`; no se emitió una aprobación independiente de CHAT ni aceptación del propietario.
- `REVIEW_READY=READY_FOR_INDEPENDENT_REVIEW`; `SECURITY_SCAN=PASS` dentro del run `47785889463`.

## Siguiente punto exacto

El Quality Gate del SHA `73ea9944f8bdaf47103a23f95f18c1e6eddfa182` terminó `SUCCESS` en run `47785889463`; la suite de repositorio de catálogos pasó 11/11 en XE descartable. El Nivel 4 permanece parcial hasta ejecutar el escenario autenticado Chromium + API + Oracle XE, incluyendo las altas 11→12→13 y el reinicio aislado; recuperar MP01 v2 real solo después de acreditar las precondiciones institucionales acumuladas.

## Addendum de verificación del Quality Gate — 2026-12-07

- Run del SHA exacto: [47785889463](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/47785889463), commit `73ea9944f8bdaf47103a23f95f18c1e6eddfa182`.
- Ambos jobs terminaron `SUCCESS`. El job integral concluyó instalación reproducible, auditorías npm, analizadores, ESLint, validadores, build Release, suites Oracle XE, cálculos y exportaciones, contenedores y publicación de capturas/trazas del navegador.
- El paso “Certify Matrices repository tests against disposable Oracle XE” pasó `11/11`, sin fallos ni omisiones. El workflow incluye pruebas XE adicionales del repositorio, pero no acredita el recorrido de aceptación Level 4 11→12→13 mediante el flujo autenticado exacto ni reinicio de API conectado al mismo fixture.
- Resultado terminal: `QUALITY_GATE=SUCCESS` para `SOURCE_CODE_SHA=73ea9944f8bdaf47103a23f95f18c1e6eddfa182`. La evidencia primaria es el run enlazado arriba; la clasificación de los criterios es la evaluación de este expediente, no una certificación independiente.
- Validación documental local: `tools/validate_documentation_links.ps1` revisó 281 Markdown y 297 enlaces locales, `PASS`; `git -c core.whitespace=cr-at-eol diff --check`, `PASS`.
- Limitación funcional no resuelta por el Gate: no está probado el recorrido autenticado de UI + API + misma XE con crecimiento 11→12→13 ni el reinicio de API aislada en la misma fixture. MP01 v2 tampoco fue recuperada. El Nivel 4 sigue `PARTIAL`; no se publicó formulario ni se ejecutaron escrituras institucionales.
- El sidecar publicado declara el SHA-256 del expediente. El commit documental `865bf4d50dd6cb9dd7c16083605f569834d0143f` y la lectura remota quedan registrados en `Commits y publicación`. Cambios locales ajenos continúan fuera del stage.

## Addendum residual — incompatibilidad del esquema PERSISTED (COD, 2026-12-07)

- **Autoridad de niveles previos:** la orden vigente de GitHub confirma #60 y #62 `CLOSED_COMPLETED`, #63 `CLOSED_COMPLETED_SCOPED`, criterios 01–17 aceptados. No se repitieron esas actividades. Base observada: `HEAD=origin/desarrollo=80a169ffffb4cc0434a878b27ca6677ec33472d6`; Gate heredado exacto `47908342070=SUCCESS` reutilizado, no repetido.
- **Defecto corregido en el árbol de trabajo:** `CatalogWorkflowSchema` clasifica la forma física en `BasePersisted` (CAT_ID/CAT_CODIGO/CAT_NOMBRE/CAT_ACTIVO y las seis columnas contractuales de revisiones), `Governed` (las ocho columnas aditivas completas), `Incomplete` o `Inconsistent` (gobernanza parcial). El primer modelo usa proyección `PERSISTED`; el segundo mantiene filtros/columnas de gobernanza. No se agrega DDL, no se publica automáticamente y las formas incompletas fallan cerradas.
- **Integridad de la biblioteca:** antes de listar o fusionar se detectan catálogos activos sin revisión; la unión de selección ya no puede ocultarlos. Hash, código y nombre del snapshot siguen verificándose. La ausencia de fila MP01 v1 no impide leer la biblioteca global persistida; si hay snapshot legado válido puede seguir aportando compatibilidad. No se leyó ni modificó MP01 real.
- **Pruebas ejecutadas:** `dotnet test backend/RL.API.Tests/RL.API.Tests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~CatalogWorkflowSchemaTests|FullyQualifiedName~MatricesRiesgosRepositorySqlContractTests|FullyQualifiedName~CatalogLibraryMergerTests|FullyQualifiedName~CatalogoSnapshotBibliotecaTests" --logger "console;verbosity=quiet"` → **49 PASS / 0 FAIL / 0 SKIP**. `git -c core.whitespace=cr-at-eol diff --check` → PASS. La primera compilación Debug encontró el DLL bloqueado por el backend activo; se dejó intacto y la compilación/prueba Release aislada terminó correctamente.
- **Prueba integrada pendiente:** no se ejecutó Chromium autenticado + frontend + API + XE, ni 11→12→13, lectura independiente, reinicio de API, asociaciones/transacciones completas o recuperación sintética de MP01 v2. Docker CLI `29.6.2` está disponible, pero en esta sesión `docker version` termina `permission denied ... npipe:////./pipe/docker_engine`; también deniega `C:\Users\francisco.perez\.docker\config.json`. No se accedió a la sesión autenticada del propietario ni se usó una base institucional. La acción mínima externa es que el propietario/IT habilite el acceso de la sesión de Codex al daemon Docker y reinicie la sesión de escritorio para renovar el token de grupo; después se ejecuta el fixture temporal. No se elevó ni se alteró ACL.
- **Criterios 18–24:** todos permanecen `PARTIAL`; la corrección de lectura/esquema y 49 pruebas focales no sustituyen la evidencia integrada. MP01 v2 real permanece reservada al propietario vía su flujo, sin SQL institucional por COD.
- **Checkout/publicación:** los cinco archivos de código/prueba y este expediente están modificados localmente. `git add` fue rechazado porque Windows negó crear `C:\RIESGO_LAVADO\.git\index.lock` (`Permission denied`); no hubo stage, commit ni push. El árbol de trabajo y archivos ajenos se preservan. `SOURCE_CODE_SHA=NOT_COMMITTED`; `QUALITY_GATE=NOT_RUN`; Gate de baseline reutilizado `47908342070`.
- **Resultado:** `LEVEL_1=CLOSED_COMPLETED_REUSED`, `LEVEL_2=CLOSED_COMPLETED_REUSED`, `LEVEL_3=CLOSED_COMPLETED_SCOPED_REUSED`, `LEVEL_4=PARTIAL`, `ISSUE64=OPEN`, `LEVEL_5=NOT_STARTED`, `INSTITUTIONAL_DDL_DML=0`, `FORM_PUBLICATION=0`.

## Addendum de reanudación — Chromium + API + XE descartable (COD, 2026-12-07)

- **Checkout inicial:** `C:\RIESGO_LAVADO`, `desarrollo`; `HEAD=origin/desarrollo=80a169ffffb4cc0434a878b27ca6677ec33472d6`, divergencia de commits 0/0. Se reutilizó el Gate heredado `47908342070=SUCCESS`; no se repitieron niveles 1–3 ni ese Gate.
- **Docker desde esta sesión:** se usó `C:\Program Files\Docker\Docker\resources\bin\docker.exe` con `--context desktop-linux`. Se preservaron `codex-issue64-xe-20261207` (Up), `rl-oracle-xe-local` (Up) y `varistorehn-mysql` (Exited 137, estado preexistente). El contenedor creado únicamente para esta prueba fue `codex-issue64-l4-20261207`, sin volumen y ligado a loopback `127.0.0.1:1523`; se retiró al cerrar la prueba. Postcheck: solo permanecieron los tres contenedores preexistentes.
- **Fixture PERSISTED XE:** Oracle XE 11.2 descartable, esquema base de catálogos con cuatro columnas y tabla de revisiones; 11 catálogos sintéticos/103 elementos con snapshots. Un primer seeding defectuoso dejó duplicados sintéticos sin revisión; la solicitud de borrador falló cerrada con el diagnóstico esperado. Se restableció solo el XE propio y se repitió desde limpio. Postseed independiente: `CATALOGS=11`, `ELEMENTS=103`, `REVISIONS=11`, `MISSING_REVISION=0`.
- **Pruebas .NET:** `CatalogWorkflowSchemaTests` Release `8 PASS / 0 FAIL / 0 SKIP` (base PERSISTED, gobernanza completa, esquema ausente/parcial y falta de revisiones). `CatalogosBiblioteca_RecuperaInicialesPersisteNuevosYCreceEnVersionesYFamilias` en XE limpio `1 PASS / 0 FAIL / 0 SKIP`; cubre el contrato de repositorio y sus casos internos de persistencia, auditoría, retry, conflictos, rollback, snapshot y versiones históricas. La ejecución fresca fue necesaria para inicializar la nueva XE; las 49 pruebas focales comunicadas/aceptadas previamente no se repitieron como suite.
- **API real autenticada y crecimiento:** API .NET Release en `127.0.0.1:5143`, perfil `LOCAL_XE`, JWT sintético firmado, actor ID 1; no se usaron credenciales institucionales. Tres familias distintas crearon borradores de prueba. A guardado normal: catálogo 12 y dos elementos; nueva familia recibió los 12. B guardado normal: catálogo 13 y un elemento; tercera familia recibió los 13. Las definiciones tenían `secciones=[]`, por lo que las nuevas altas no dependieron de asociación a campos. Los borradores 112, 113 y 114 persistieron en `DRAFT`, `VER_VIGENTE=0`; publicados/vigentes `0`.
- **Verificación física independiente después del API restart:** una segunda conexión ODP.NET a la misma XE encontró `13` catálogos sintéticos activos, `106` elementos, `13` revisiones, `0` sin revisión y `0` discrepancias de identidad/hash/revisión al recalcular SHA-256 con `JsonNode.ToJsonString()` y UTF-8. Para los catálogos 12 y 13: `1` revisión, `1` auditoría `CATALOG_CREATED_FROM_DRAFT` y actor ID `1` por catálogo. Luego de detener y volver a iniciar el API aislado en el mismo puerto/XE, `/readyz=Healthy` y el GET del borrador 114 devolvió `DRAFT`, `13` catálogos y `106` elementos.
- **Chromium + Angular:** Microsoft Edge/Chromium automatizado contra Angular de desarrollo en `127.0.0.1:4201`; el JWT se instaló solo en el contexto efímero del navegador. Las rutas `matrices-riesgos` se reenviaron al API real `5143`; únicamente servicios ajenos de la carcasa (`configuración/sistema`, configuración/login, módulos y auditoría) recibieron respuestas sintéticas para no depender de tablas de otros módulos ausentes en el XE. Sin mocks para rutas de Matrices. Familias A/B/C visibles a resoluciones `1280×900` y `390×844`; respuestas de las rutas observadas `200`, `HTTP_ERRORS=0`, `PAGE_ERRORS=0`. La primera pasada sin stubs de carcasa produjo una alerta por un endpoint de configuración externo al módulo; no se atribuyó al API de Matrices y se aisló explícitamente en la pasada válida.
- **Servicios temporales y aislamiento:** se detuvieron únicamente los procesos de prueba Angular `4201` y API `5143`; después se comprobó que el frontend y API del propietario seguían escuchando en `4200` y `5043`. No se modificaron sus sesiones. Los scripts temporales de prueba se retiraron. El reinicio del API registró error de acceso a la ubicación predeterminada de ASP.NET Data Protection en AppData (lectura de claves antiguas y escritura denegada); la aplicación aun así arrancó y pasó health, API y pruebas autenticadas. No se alteraron ACL ni se escribieron claves allí.
- **Alcance que queda parcial:** no se ejecutó recuperación sintética de MP01 v2, clonación vía navegador, matriz de asociaciones/compatibilidad, simultaneidad real desde dos clientes, cancelación de una transacción ni el recorrido UI del constructor para editar el catálogo. Los aspectos cubiertos por el test de repositorio se citan como test de repositorio, no como E2E. Los criterios 18–19 tienen evidencia integrada nueva; 20–24 siguen parciales donde faltan esos recorridos.
- **Protección:** `INSTITUTIONAL_SQL=0`, `INSTITUTIONAL_DDL_DML=0`, `MP01_REAL_MODIFIED=0`, `FORM_PUBLICATION=0`, `OTHER_MODULE_WRITES=0`, `LEVEL_5_STARTED=0`. El baseline remoto/HEAD no cambió durante la prueba; la implementación local y cambios ajenos siguen sin commit.
- **Publicación:** `SOURCE_CODE_SHA=LOCAL_DELTA_UNCOMMITTED` (base `80a169ffffb4cc0434a878b27ca6677ec33472d6`); `EVIDENCE_COMMIT_SHA=NOT_CREATED`; `GITHUB_REMOTE_VERIFIED=BASELINE_ONLY`; `QUALITY_GATE=NOT_RUN_FOR_LOCAL_DELTA`. El commit/push requiere autorización específica de Codex para stage selectivo, commit de los cinco archivos de implementación/pruebas y push único de `desarrollo`; no se stagearon archivos aún. El sidecar se recalcula después de cerrar el contenido documental.
- **Resultado acumulado:** `LEVEL_1=TECHNICALLY_COMPLETE_REUSED`, `LEVEL_2=TECHNICALLY_COMPLETE_REUSED`, `LEVEL_3=TECHNICALLY_COMPLETE_SCOPED_REUSED`, `CATALOG_GLOBAL_PERSISTENCE=SYNTHETIC_API_XE_PASS`, `GROWTH_11_12_13=PASS`, `CROSS_FAMILY_REUSE=PASS`, `DRAFT_NOT_PUBLISHED=PASS`, `API_RESTART_PERSISTENCE=PASS`, `LEVEL_4=PARTIAL`, `ISSUE64=OPEN`, `LEVEL_5=NOT_STARTED`.

## Addendum — diagnóstico dotnet y cancelación sintética — 2026-12-08 04:02 -06:00

- **Proceso y causa:** el proceso de prueba PID 32244, registrado en tmp/issue64-l4-api-residual2.pid, ya terminó. stderr de tmp/issue64-l4-api-residual2.err muestra una IOException fatal de Kestrel al enlazar http://127.0.0.1:5145, con SocketException 10048 (puerto ocupado), en Program.cs:264. Data Protection reportó además claves antiguas no descifrables por DPAPI y acceso denegado al perfil AppData. No se cambiaron ACL ni appsettings.json.
- **Eventos Windows:** no se encontró Application Error 1000 contemporáneo. El único .NET Runtime 1026 observado a las 08:42:55 corresponde a otro arranque, con ArgumentNullException por Jwt:SecretKey ausente en Program.cs:107; no es la causa del proceso que chocó en 5145.
- **API aislada:** PID 36396, puerto 5146, configuración JWT sintética y Data Protection bajo ruta privada. /readyz=200; endpoint protegido con JWT válido=200, token inválido=401 y sin token=401. stderr vacío en el arranque verificado. En esta continuación los servicios propietarios siguieron escuchando en 4200 y 5043; no se reiniciaron ni cerraron.
- **Cancelación de guardado:** ya aceptada por CHAT y no repetida aquí: solicitud esperando lock en Oracle XE, cliente cancela, rollback sin marcador y revisiones 8→8, sin HTTP 500. Cambios focales existentes propagan RequestAborted y el middleware solo absorbe OperationCanceledException cuando RequestAborted está marcado; otras excepciones siguen el handler 500. Build API Release 0 errores y 44 pruebas focales PASS reportadas en el tramo anterior.
- **Otros resultados aceptados:** transición estructural 25→26, persistencia 11→13, asociaciones positivas/negativas previas, reinicio y Chromium se reutilizan solo según el alcance/trazas especificados por la Issue vigente. No se atribuyen como ejecución nueva.
- **Pendientes que esta entrega debe completar:** revisar evidencia existente para v2 sintética, asociaciones/incompatibilidades, concurrencia/doble alta/RBAC/retry, clonación/origen ausente e históricos; ejecutar solo las brechas. Las pruebas de repositorio no sustituyen evidencia API/XE para un criterio que la Issue exige integrado.
- **Protección:** Oracle institucional sin SQL/DML/DDL; MP01 real/v1 no recuperada; servicios, contenedores propietarios, Excel, otros módulos, main y producción preservados. Issue #64 abierta; Nivel 4 parcial; Nivel 5 no iniciado.
- **Publicación:** HEAD y origin/desarrollo observados en 80a169ffffb4cc0434a878b27ca6677ec33472d6. Fetch no pudo escribir FETCH_HEAD por permiso del repositorio. El delta local sigue sin publicar; stage selectivo y un único push autorizado tras completar los remanentes. No existe Quality Gate para el delta actual; no esperar Actions.

## Continuación residual Issue #64 — pruebas y correcciones sintéticas (COD, 2026-12-08)

- Orden vigente leída desde GitHub: Issue #64 sigue OPEN; niveles 1–3 cerrados y aceptados; alcance activo limitado a criterios 18–24. Se reutilizó la evidencia ya aprobada (incluye transición 25→26, flujo de cancelación con rollback, API JWT/Data Protection aislados, 11→13 y Chromium). No se repitieron niveles 1–3, restauraciones ni publicación de formulario.
- Reproducción/corrección de asociaciones: la API aceptaba un catálogo en el campo canónico 14, de tipo texto. `CatalogosPlantillaInstitucional.ValidarAsociacionesCanonicas` ahora verifica el registro canónico, tipo declarado y capacidad de catálogo; el caso inválido responde HTTP 409 y deja sin cambio el hash y el JSON del borrador sintético. La asociación válida del campo selector 21 respondió HTTP 200 y persistió como DRAFT. La prueba anterior de clonación/versiones conserva el hash de origen.
- Concurrencia/doble alta: el escenario real de XE reprodujo dos solicitudes simultáneas con el mismo código: una tuvo éxito y la perdedora daba HTTP 500, aunque solo quedaba una fila. `CatalogoRepository.CrearCatalogoMatricesAsync` ahora captura únicamente ORA-00001; revierte la transacción perdedora, vuelve a leer la propuesta pendiente y comparte la identidad solo si código, nombre y rol semántico coinciden exactamente. La misma carrera después del cambio devolvió HTTP 200 a ambas solicitudes con el mismo ID, una sola fila física y reintento secuencial con el mismo ID. Un conflicto con propuesta distinta no reutiliza la identidad.
- Recuperación sintética de versión 2: se creó en XE un catálogo sintético, se aprobó por actores de prueba distintos y se creó una familia sintética. La versión 2 DRAFT se dejó vacía por el endpoint normal y se ejecutó la recuperación existente: `agregados=2`, sin conflictos; una segunda solicitud con hash actualizado devolvió `agregados=0`, mismo hash y mismo contenido. Una consulta independiente Oracle confirmó ambos snapshots, estado DRAFT y `VER_VIGENTE=0`. MP01 v1 no se consultó ni se recuperó.
- Negativos y protección: asociar catálogo al campo de texto devolvió 409 y no escribió; clonar desde origen inexistente devolvió 404 sin crear versión; el acceso con JWT del módulo equivocado devolvió 403 (evidencia sintética previa reutilizada); la asociación válida devolvió 200. No se publicó formulario ni se modificaron datos institucionales.
- Middleware de errores: revisión del código confirma que solo absorbe `OperationCanceledException` cuando `HttpContext.RequestAborted.IsCancellationRequested` está marcado. La cancelación sin ese marcador pasa al manejo general: se registra como excepción y devuelve respuesta segura 500; el test focal lo verifica. La cancelación real del cliente y rollback bloqueado son evidencia aceptada anterior, no repetida.
- Pruebas ejecutadas en esta intervención: `dotnet test backend/RL.API.Tests/RL.API.Tests.csproj --configuration Release --no-restore --verbosity quiet --filter 'FullyQualifiedName~CatalogApprovalRevisionContractTests|FullyQualifiedName~CatalogosPlantillaInstitucionalTests|FullyQualifiedName~ErrorHandlingMiddlewareTests'` → 27 PASS, 0 FAIL, 0 SKIP. Warning de LF/CRLF de Git únicamente. `git diff --check` sobre los cambios focales → PASS. Se recompiló la API sintética y quedó escuchando en 5146 con `/readyz=200`; Oracle XE sintético sigue en 1524. Los servicios del propietario permanecieron en 4200/5043.
- Alcance aún parcial: esta intervención no repitió navegador; se reutiliza exclusivamente la evidencia Chromium aceptada anteriormente. No se ejecutó aquí una carrera concurrente de edición de la misma versión, ni una desconexión post-commit, ni todas las validaciones negativas de UI. El punto 20 de MP01 v2 real sigue reservado al propietario por el flujo autorizado; este resultado solo acredita recuperación sintética. No hay evidencia nueva para declarar completos todos los criterios 18–24.
- Seguridad/alcance: Oracle institucional DDL/DML/SQL=0; MP01 real/v1 intacta; otros módulos sin cambios; publicación de formulario=0; Nivel 5 no iniciado. El endpoint 5146 usa XE y JWT sintéticos; no divulgar credenciales.
- Estado de código/documentación antes del commit: `HEAD=origin/desarrollo=80a169ffffb4cc0434a878b27ca6677ec33472d6`; delta focal aún local. Quality Gate del delta nuevo no ejecutado; no se espera Actions conforme a la orden. La publicación consolidada solo incluirá rutas revisadas de Nivel 4 y esta documentación; se excluirán la eliminación local de Excel, documentos del cliente, scripts de otros niveles, artefactos de rendimiento, temporales y demás cambios ajenos.

```ini
SYNTHETIC_V2_RECOVERY=PASS_IDEMPOTENT
CATALOG_ASSOCIATION_VALID=PASS
CATALOG_ASSOCIATION_INCOMPATIBLE=HTTP_409_NO_WRITE
CONCURRENT_IDENTICAL_CREATE=PASS_ONE_PHYSICAL_ID
RBAC_WRONG_MODULE=HTTP_403_REUSED
CLONE_MISSING_ORIGIN=HTTP_404_NO_WRITE
DRAFT_AND_HISTORY_PRESERVED=PASS_SYNTHETIC
MIDDLEWARE_CLIENT_CANCEL_ONLY=PASS
FOCAL_TESTS=27_PASS_0_FAIL_0_SKIP
API_SYNTHETIC_READY=5146_200
ORACLE_XE_SYNTHETIC=1524
INSTITUTIONAL_ORACLE_SQL=0
MP01_V1_RECOVERY=0
FORM_PUBLICATION=0
LEVEL_4=PARTIAL
ISSUE64=OPEN
LEVEL_5=NOT_STARTED
QUALITY_GATE_DELTA=NOT_RUN
```
## Corrección posterior al Gate fallido — 2026-12-08 (COD)

- **Gate del commit anterior:** GitHub Actions `48041308026`, SHA `4573ecf238d99a09582c6c475d42c10face55052`, terminó FAILURE. El diagnóstico fue `P06_PREFLIGHT=PACKAGE_HASH_MISMATCH`: el cambio de `Program.cs` para personalizar Data Protection alteró un archivo incluido en el paquete P06 con integridad fijada; por dependencia, la auditoría completa de npm quedó omitida. Esto no demuestra una vulnerabilidad, pero tampoco permite declarar `SECURITY_AUDIT=PASS` para ese run.
- **Corrección:** se retiró exclusivamente ese bloque de `Program.cs`, restaurando el contenido esperado por el manifiesto firmado. No se cambió el manifiesto, firma, workflow ni controles. El preflight local, con el npm oficial de `C:\Program Files\nodejs` seleccionado solo para este proceso PowerShell, produjo `P06_PACKAGE_INTEGRITY=PASS`, SHA del paquete `83d82701a5534f942f6fcfa9e39bf64c72d98ed000ad07e7e1e1629b31fac648`, seis pruebas Playwright descubiertas y `P06_PREFLIGHT=PASS` (`P06_REAL_CERTIFICATION=NOT_EXECUTED`). El `dotnet build` Release de la API a una carpeta de salida aislada compiló con 0 advertencias y 0 errores.
- **Estado de infraestructura observado:** contenedor `codex-issue64-residual-20261207` activo en 1524; Docker CLI/Engine accesibles. Frontend/backend del propietario siguen escuchando en 4200/5043. La API sintética en 5146 está detenida tras retirar la versión cuyo binario/configuración correspondía al cambio rechazado. No se reinició ni terminó ningún servicio del propietario ni se modificó contenedor alguno.
- **Límites de esta corrección:** no se repitieron las 27 pruebas focales ni los recorridos previos aceptados. No se ejecutó Chromium adicional, auditoría completa de npm, escenario integrado completo en la misma XE, ni recuperación institucional de MP01 v2. Por tanto, criterios 18–24 y Nivel 4 siguen `PARTIAL`; Issue #64 permanece abierta y Nivel 5 no iniciado.
- **Seguridad y preservación:** SQL/DML/DDL Oracle institucional=0; MP01 real/v1 no recuperada; publicación de formulario=0. Cambios ajenos locales permanecen sin stage. El SHA corregido requiere commit y publicación selectiva; el nuevo Quality Gate todavía no existe.

```ini
PREVIOUS_GATE_48041308026=FAIL_PACKAGE_HASH_MISMATCH
P06_LOCAL_PREFLIGHT=PASS
P06_FULL_NPM_AUDIT=NOT_RUN
API_RELEASE_BUILD=PASS_0_WARNINGS_0_ERRORS
OWNER_FRONTEND_4200=RUNNING
OWNER_BACKEND_5043=RUNNING
SYNTHETIC_API_5146=STOPPED
SYNTHETIC_XE_CONTAINER_1524=RUNNING
ISSUE64=OPEN
LEVEL_4=PARTIAL
LEVEL_5=NOT_STARTED
```
### Aclaración de integración remota — 2026-12-08 (COD)

El remoto avanzó a `50ad9afed4ce5965dde5ae37e64745847b167821` después del Gate fallido. La revisión CHAT actualizó el paquete P06 a `P06-QA-REAL-2026-12-08-01` y su manifiesto ahora incluye el SHA-256 revisado de `Program.cs` con la configuración opcional de Data Protection. Por ello se conserva dicha configuración; el fallo del run `48041308026` correspondió al manifiesto anterior y la actualización remota es la solución revisada. La pasada local registrada arriba solo validó el paquete antiguo y no es evidencia del nuevo manifiesto. Deben repetirse el preflight focal y el build tras integrar `origin/desarrollo`. El Gate del SHA corregido permanece pendiente y no se atribuye como SUCCESS.
### Verificación tras integrar el manifiesto revisado — 2026-12-08 (COD)

- Integrado el cambio remoto CHAT `50ad9afed4ce5965dde5ae37e64745847b167821`, que actualiza la versión/digest P06 para el cambio Data Protection de `Program.cs`; no se alteraron sus controles.
- Repetición focal con el manifiesto vigente: `P06_PACKAGE_INTEGRITY=PASS`, digest `fa8048bab5bea2eeb74f8c7fafd45aa3b0a3dcb856ec27d43ec4a484a0631995`, seis pruebas descubiertas, `P06_PREFLIGHT=PASS`. `P06_REAL_CERTIFICATION=NOT_EXECUTED`; no equivale a la suite completa ni a auditoría npm.
- Build Release de `RL.API.csproj` con salida aislada: exit 0, 0 advertencias y 0 errores. La compilación no tocó la salida bloqueada por procesos propietarios.
- Docker XE residual sigue disponible. No se repitió Chromium ni se levantó una segunda API en este tramo. Run 48041308026 es del SHA anterior; el resultado del SHA que se publique ahora queda pendiente y no se declara SUCCESS.
- Nivel 4 continúa parcial: queda pendiente la evidencia integrada única Chromium + frontend/API sintéticos + Oracle XE con todas las ramas exigidas; la recuperación de MP01 v2 institucional corresponde al propietario mediante su flujo gobernado. Issue #64 abierta; Nivel 5 sin iniciar.

## Continuación integrada del Nivel 4 — 2026-12-08 (COD)

**Base:** `desarrollo`, `SOURCE_CODE_SHA=53ecdcdd58cf5c54fd741b30eb60c9798ab030e2`; `HEAD=origin/desarrollo` al inicio. Esta evidencia complementa y sustituye los estados parciales anteriores únicamente para los casos aquí cubiertos. Los niveles 1–3 y las pruebas aceptadas de concurrencia, cancelación/rollback, RBAC, clonación e históricos se reutilizan; no se repitieron.

### Evidencia nueva

- Recorrido autenticado real con Chromium, Angular, API .NET Release de Matrices de Riesgos y Oracle XE descartable: viewports 1280×900 y 390×844. Angular de prueba en 4201, API aislada en 5146 y XE aislada en 1525. Las rutas `/api/matrices-riesgos/*` fueron reales y sin mocks. Para la carcasa general solo `/api/configuracion/sistema` y `/api/catalogos/modulos` usaron respuestas sintéticas, pues la XE no tenía fixtures de esos servicios ajenos.
- Procedencia del fixture de recuperación inicial: definición sintética de 11 catálogos/103 elementos, SHA-256 `19F06EC091BF73A7E60189CD36046471B637C750B5A36654E768994095E2E480`; no contiene el Excel ni datos Oracle institucionales.
- Partiendo del fixture sintético 11 catálogos/103 elementos: la familia A, versión 124, creó C12 y guardó normalmente el borrador; API 200 y lectura Oracle independiente 12/105. La familia B, versión 126, creó C13 y guardó normalmente; API 200 y lectura independiente 13/106. Ambos catálogos se guardaron sin asociación a campo.
- Tras reiniciar exclusivamente la API aislada conectada a la misma XE, las versiones 124 y 126 reabrieron con sus catálogos. Otra familia, versión 127, recibió la biblioteca global 13/106.
- Oracle independiente confirmó 13 cabeceras, 106 elementos y 13 revisiones. Los 13 hashes de revisión coincidieron con `CAT_HASH` y SHA-256 UTF-8 recalculado sobre los snapshots. Los `VER_HASH` de las versiones sintéticas 124, 126, 127 y 129 coincidieron con SHA-256 recalculado (4/4). Cero discrepancias. Versiones y recursos permanecieron DRAFT; publicación automática=0.
- Recuperación sintética de v2: versión 129 DRAFT/no vigente, con catálogos retirados solo para ese fixture. El endpoint existente restauró 13 sin cambiar secciones, campos ni reglas. Primera llamada 200/13 agregados/0 conflictos; reintento 200/0 agregados/hash estable; una auditoría. MP01 v2 institucional no se modificó.
- Asociación explícita del campo canónico 03 con `MR_AREA_PRINCIPAL`: HTTP 200. Un catálogo incompatible fue rechazado HTTP 409 sin cambio de JSON/hash. Los campos 03 y 14 nacen como texto y sin asociación; 14 permaneció así. El alta desde el menú de acciones no mostraba el formulario porque el cambio de pestaña borraba el estado; se corrigió el orden del manejador y se agregó regresión.
- Pruebas focales ejecutadas: backend dominio 62/62 PASS; integración Oracle de biblioteca 2/2 PASS; Angular `ng test` 147/147 PASS en cuatro archivos. No se cuenta una invocación preliminar directa de Vitest que carecía de inicialización TestBed.
- Concurrencia/doble alta, cancelación/rollback, reintento, RBAC, clonación con origen ausente, históricos y dependencias: `PASS_REUSED` conforme a evidencia previa aceptada; no se repitieron.

### Estado de criterios y límites

| Criterio | Resultado |
|---|---|
| 18 — Guardado físico de borrador | `PASS`, crecimiento 11/103 → 12/105 → 13/106 desde guardados normales y conexión independiente. |
| 19 — Biblioteca global | `PASS`, familias/versiones distintas y reapertura después del reinicio. |
| 20 — Recuperación v2 | `PASS_SYNTHETIC`; `MP01_V2_INSTITUTIONAL=OWNER_ACTION`. |
| 21 — Éxito y alta | `PASS` para el flujo probado; menú corregido y borrador guardado. |
| 22 — Asociaciones | `PASS`, vínculo exacto permitido, incompatible 409 sin escritura, campo 14 textual. |
| 23 — Transacción/concurrencia/rollback/reintento | `PASS_REUSED`, pruebas previamente aceptadas. |
| 24 — Reapertura/históricos/clonación | `PASS` sintético para reinicio/recuperación; clonación e históricos `PASS_REUSED`. |

- El frontend de prueba registró respuestas 500 de solo lectura para `GET /api/configuracion/sistema` en el backend del propietario antes de aislar esa ruta con respuesta sintética. No se modificó ese servicio ni sus datos. Los procesos Angular/API propios se detuvieron al terminar; no se reiniciaron servicios del propietario.
- Oracle institucional, MP01 real, Excel, otros módulos, `main`, producción y formularios publicados permanecieron intactos. `INSTITUTIONAL_SQL_DDL_DML=0`; `FORM_PUBLICATION=0`; Nivel 5 no iniciado.
- La recuperación institucional real de MP01 v2 corresponde al propietario y sigue sin ejecutarse por COD. Issue #64 permanece abierta para revisión y aceptación del propietario.
- Gate base aceptado: `48067278487=SUCCESS` para SHA `53ecdcdd58cf5c54fd741b30eb60c9798ab030e2`. No se esperó el Gate del SHA nuevo por instrucción; CHAT debe revisarlo. No se anticipa un resultado SUCCESS.

```ini
SYNTHETIC_CATALOG_GROWTH=11_103_TO_12_105_TO_13_106
CROSS_FAMILY_REUSE=PASS
API_RESTART_PERSISTENCE=PASS
SNAPSHOT_AND_VERSION_HASHES=PASS_17_OF_17
SYNTHETIC_V2_RECOVERY=PASS_IDEMPOTENT
FIELD_03_VALID=PASS
FIELD_03_INCOMPATIBLE=HTTP_409_NO_WRITE
FIELD_14=TEXT_UNBOUND
BACKEND_FOCAL=62_PASS
ORACLE_LIBRARY_INTEGRATION=2_PASS
ANGULAR_FOCAL=147_PASS
CHROMIUM_VIEWPORTS=1280x900,390x844
INSTITUTIONAL_ORACLE_WRITES=0
REAL_MP01_MODIFIED=0
FORM_PUBLICATION=0
MP01_V2_INSTITUTIONAL=OWNER_ACTION
ISSUE64=OPEN
LEVEL_4=READY_FOR_OWNER_REVIEW
LEVEL_5=NOT_STARTED
QUALITY_GATE_FINAL=PENDING_CHAT_REVIEW
```

- Registro completado: 2026-12-08 08:58:16 -06:00 (hora local America/Tegucigalpa).

## Addendum de cierre técnico de la regresión del Gate — 2026-12-08 (COD)

- **Orden vigente:** se consultó la descripción actual de la Issue #64 y la orden definitiva del propietario. Se preservan los flujos ya aceptados de creación de versiones, carga automática de la biblioteca, guardado normal y reutilización global de catálogos. No se reinició el Nivel 4 ni se inició el Nivel 5.
- **MP01 v2:** la orden vigente aclara que la única versión institucional a conservar es MP01 v1; la antigua v2 fue un ejemplo eliminado. `MP01_V2_INSTITUTIONAL_RECOVERY=NOT_APPLICABLE`. Se retira como acción pendiente cualquier recuperación real/restauración institucional de esa versión. La recuperación sintética documentada previamente es evidencia histórica y no implica recuperar datos reales.
- **Causa del Gate 48088839257:** sus tres fallos estaban en aserciones de `CatalogLibraryMergerTests` que exigían asociación automática del campo canónico 03. La implementación no tiene mapeo automático para dicho campo; el contrato validado por el propietario es que 03 comienza `texto`, sin asociación, y el catálogo se vincula solo tras la selección explícita de un tipo selector y un catálogo compatible. El fallo era una expectativa de prueba desactualizada, no una regresión del flujo funcional.
- **Corrección de pruebas:** se actualizaron únicamente tres casos en `backend/RL.API.Tests/Features/MatricesRiesgos/CatalogLibraryMergerTests.cs`. Las pruebas ahora verifican campo 03 textual y sin vínculo al iniciar, asociación explícita preservada en una reutilización posterior, 11 catálogos/103 elementos y su idempotencia, y campo 14 textual/sin catálogo. No cambió código de producción, formularios, esquemas ni datos.
- **Validación ejecutada:** tres pruebas focales: `3 PASS / 0 FAIL / 0 SKIP`. Suite backend completa en Debug: `1474 PASS / 0 FAIL / 23 SKIP` (1497 total). Suite backend completa en Release: `1474 PASS / 0 FAIL / 23 SKIP` (1497 total). Para ambas suites se usó un directorio de compilación aislado, sin sobrescribir el ensamblado bloqueado por la API del propietario. La suite Release se ejecutó con una copia temporal del Excel institucional ubicado en `docs/0. Documentación del Cliente/Matrices de Riesgos.xlsx`; el SHA-256 del original y la copia temporal coincidió (`5C3FC00864947AFE1E34D3D6FFDFC6DA008EAA3C8F1C6C764161014D5EF9A385`). El archivo temporal raíz fue retirado al terminar y la eliminación local preexistente del Excel raíz se conserva.
- **Evidencia integrada reutilizada, no repetida:** el recorrido Chromium/Angular/API Matrices/Oracle XE descrito arriba y asociado al delta `53ecdcdd58cf5c54fd741b30eb60c9798ab030e2` conserva sus resultados previamente aceptados: crecimiento 11/103→12/105→13/106, reutilización entre familias, reapertura tras reinicio de API aislada, hashes, recuperación sintética, asociaciones y viewports 1280×900/390×844. Es evidencia heredada; la única verificación nueva fue la corrección de expectativas y la suite backend indicada. La última orden confirma que MP01 v2 institucional no forma parte de aceptación.
- **GET `/api/configuracion/sistema` 500:** pertenece al servicio `ConfiguracionController`/`ConfiguracionRepository`, que consulta `RL_CONFIG_SISTEMA`; no es una ruta ni una dependencia de la biblioteca de Matrices. En esta intervención no se invocó ni reinició el backend del propietario. La evidencia disponible solo reporta el estado HTTP; no incluye body, excepción, stderr ni evento correlacionable. La causa exacta no queda demostrada y no se modificó otro módulo ni se atribuye el 500 a esta corrección.
- **Protección y alcance:** no se ejecutó SQL institucional ni hubo escrituras institucionales; MP01 v1, Excel original, otros módulos, `main`, producción y servicios del propietario se preservaron. No se publicó formulario. Los cambios locales ajenos siguen fuera del stage.
- **Estado:** `ISSUE64=OPEN`; `LEVEL_4=PARTIAL_PENDING_OWNER_UAT_AND_CHAT_REVIEW`; `LEVEL_5=NOT_STARTED`. El Quality Gate de la revisión anterior falló por las tres aserciones; este delta corregido se publica sin esperar GitHub Actions. No se declara verde el Gate del SHA nuevo.

```ini
GATE_48088839257=FAIL_STALE_FIELD03_ASSERTIONS
FIELD03_INITIAL=TEXT_UNBOUND
FIELD03_EXPLICIT_COMPATIBLE_BINDING=PRESERVED
MP01_V2_INSTITUTIONAL_RECOVERY=NOT_APPLICABLE
FOCAL_TESTS=3_PASS_0_FAIL_0_SKIP
BACKEND_DEBUG=1474_PASS_0_FAIL_23_SKIP
BACKEND_RELEASE=1474_PASS_0_FAIL_23_SKIP
EXCEL_TEMP_COPY_SHA256=5C3FC00864947AFE1E34D3D6FFDFC6DA008EAA3C8F1C6C764161014D5EF9A385
OWNER_API_AND_FRONTEND_RESTARTED=0
INSTITUTIONAL_ORACLE_SQL=0
FORM_PUBLICATION=0
ISSUE64=OPEN
LEVEL_4=PARTIAL_PENDING_OWNER_UAT_AND_CHAT_REVIEW
LEVEL_5=NOT_STARTED
QUALITY_GATE_NEW_SHA=PENDING_CHAT_REVIEW
```

## Addendum residual — contrato seguro, baja global y recuperación focal MP01 v1 (COD, 2026-12-08)

**Estado:** `PARTIAL — FOCAL_CODE_AND_XE_PASS; OWNER_MP01_EXPORT_AND_INTEGRATED_ACCEPTANCE_PENDING`

**Base local:** rama `desarrollo`, `9760b1ae51118f42a1b780a6454ccc99e2da97ec`; los cambios descritos aún no estaban publicados al redactar este addendum.

**SOURCE_CODE_SHA:** `d95901a3fd7968c7757a98498eb572ac37dd4c98`.

### Correcciones y evidencia nueva

- El guardado de definición usa `PUT /formularios/{id}/definicion-v2`. El backend rechaza cuerpos-envelope (`jsonConfig`, `hashEsperado`, `catalogosRetirar`), JSON inválido, código de formulario contradictorio y una colección `secciones` ausente; no delega esos cuerpos al repositorio. La interfaz reconoce respuestas vacías o incompatibles para versiones persistidas y bloquea guardar sobre una definición vacía. Después del guardado vuelve a cargar la definición devuelta por el servidor.
- El retiro global sigue siendo una intención explícita dentro del guardado normal. El repositorio valida identidad, revisión y hash esperado, bloquea las filas en orden determinista, verifica dependencias y evaluaciones, conserva revisión/snapshot, desactiva cabecera y elementos y registra auditoría dentro de la transacción. Los catálogos inactivos quedan fuera de la biblioteca de nuevas versiones. Un clon conserva el snapshot histórico exacto; si el formulario clonado aún depende de un catálogo retirado, el clon falla cerrado.
- La proyección de catálogos nuevos usa el snapshot físico persistido completo, incluidos metadatos de extensión, y liga ID/revisión/hash solo después de validar el hash de revisión. El workflow de XE espera `12/12`, que coincide con los doce casos del test de repositorio, sin reducir el conjunto.
- Backend Release, pruebas focales de controller/application más dos regresiones en Oracle XE sintético: `34 PASS / 0 FAIL / 0 SKIP`. Las dos pruebas XE cubren retiro global con dependencia entre familias, rollback sin cambios, identidad/revisión/hash/auditoría consultados por conexión independiente, retry idempotente, conflicto optimista, exclusión en una familia nueva, clon histórico exacto y crecimiento/reutilización entre familias con la instancia de repositorio reabierta.
- Angular: cinco archivos focales, `116 PASS / 0 FAIL`; compilación de pruebas completada. El comando `npm` del entorno apunta a un `npm-cli.js` ausente; se ejecutó el CLI Angular directamente. Un intento con `pnpm` apartó paquetes existentes a `node_modules/.ignored`; se canceló, se devolvieron todos los paquetes apartados y se verificó su presencia. No quedó cambio de lockfile ni cambio funcional en dependencias.
- El procesador privado de recuperación MP01 se validó con export sintético: hash del wrapper, extracción exacta de la cadena JSON, hash del candidato, separación de salidas y guardas de identidad/hash/CLOB, rollback, auditoría y postcheck: `PASS`. No se procesó un export institucional ni se ejecutó el SQL que genera.

### MP01 v1: recuperación preparada, no ejecutada

La sesión no dispone del CLOB institucional actual ni de un export actual de `VER_ID=96`. El candidato histórico en custodia no se usó como fuente ni fue restaurado. El paquete privado permite que el propietario/DBA exporte la fila actual en modo `READ ONLY`; el procesador solo genera la recuperación focal si el hash de la exportación coincide con `VER_HASH`. El SQL resultante exige la fila exacta MP01 v1/ID96 en DRAFT y no vigente, compara el CLOB completo, solicita un actor administrador activo, limita la actualización a esa fila y registra auditoría; cualquier conflicto o postcheck fallido hace rollback. La ejecución corresponde al propietario/DBA. Por tanto `MP01_V1_RECOVERY=PREPARED_OWNER_EXPORT_REQUIRED`, no `PASS`.

Los scripts, instrucciones y hashes están en custodia local con acceso heredado para `francisco.perez`; `database_custodia_local` queda ignorada por Git y tiene cero archivos rastreados. `ACCESS_RESTRICTED=TRUE`; no se incorporó export, definición ni SQL generado con datos a este repositorio.

| Artefacto estático privado | Bytes | SHA-256 |
|---|---:|---|
| `extraer_MP01_v1_ID96_readonly.sql` | 2717 | `AB69D4B7746DBD7F53AED4AC57B8EE1D13D75DD4EA48E68F80297296BB05C0E0` |
| `procesar_MP01_v1_ID96_export.ps1` | 15536 | `A426532DF0AE93F99864DEDACB01ABD91A4B93B46D80455828C1012CD50CD1F3` |
| `README_MP01_v1_ID96.txt` | 3645 | `FA4852DCF17677D2D23B44658300637A74C55C03BF2DCE7AD3B7969B7187B792` |
| `MANIFIESTO_PAQUETE_MP01_V1.txt` | 661 | `667894346555F52BC0695DBF35975AAC67EE474F5F6FA3765792BD0279D92D6F` |

### Límites y estado

- Evidencia nueva de Chromium autenticado contra API y esta misma XE, doble transacción concurrente sobre el mismo catálogo, RBAC HTTP, matriz íntegra de pins/dependencias históricas y aceptación visual no se produjo en esta intervención. Se conservan como evidencia heredada únicamente los resultados previos indicados en sus addenda; no se presentan como repetidos ni como prueba de la nueva ruta de baja.
- `INSTITUTIONAL_SQL=0`; `INSTITUTIONAL_DDL_DML=0`; `MP01_MUTATION=0`; `FORM_PUBLICATION=0`; servicios del propietario sin reiniciar. MP01 v2 institucional continúa `NOT_APPLICABLE` según la orden del propietario.
- Criterios 18–19: `PASS_FOCAL_XE`; 21: `PASS_FOCAL_UNIT_UI`; 22: `PASS_FOCAL_ASSOCIATION`; 23: `PARTIAL` (rollback, hash obsoleto, retry e integridad atómica probados; carrera simultánea no repetida); 24: `PARTIAL` (futuras versiones y clon histórico exacto cubiertos; matriz completa de dependencias/Chromium pendiente); MP01 v1: `OWNER_EXPORT_AND_EXECUTION_PENDING`.
- `ISSUE64=OPEN`; `LEVEL_4=PARTIAL_PENDING_OWNER_MP01_EXPORT_AND_INTEGRATED_REVIEW`; `LEVEL_5=NOT_STARTED`. No se esperó GitHub Actions. El Quality Gate del SHA de entrega queda sujeto a la revisión de CHAT; no se declara verde.
- Hash del código y commit de evidencia: se consignan en el handoff final después de crear los commits selectivos. Las modificaciones ajenas del checkout, incluido el Excel eliminado localmente y los cambios Oracle/documentales preexistentes, permanecen fuera del stage.

## Intervención vigente — MP01 v1, Gate 48146723548 y evidencia integrada (COD, 2026-12-08)

**Código:** `6a51222ad32ddeb37dd4f965b24d3aa6938f6259`. **Estado:** `READY_FOR_INDEPENDENT_REVIEW`. Los addenda previos son antecedentes. La ejecución institucional y el UAT de MP01 v1 siguen siendo condiciones de cierre a cargo del propietario/DBA. La v2 institucional eliminada continúa fuera del alcance.

### Recuperación focal

Se utilizó la conexión institucional configurada y el extractor privado existente, en transacción de solo lectura. La fila confirmó ID96, familia 46, MP01 v1, borrador no vigente y coincidencia de SHA-256 UTF-8 externo con VER_HASH. El procesador extrajo la cadena interna exacta. La comparación privada con la fuente histórica comprobó 6 secciones, 80 campos, 44 referencias canónicas y 34 referencias de fórmula. No faltan claves históricas de campo ni de catálogo. El candidato actual tiene 12 catálogos y 104 elementos, frente a 11 y 103 históricos. Los cambios del catálogo adicional se conservan en el candidato actual.

En XE 11g se ejecutó el procedimiento completo con una definición sintética de 6 secciones y 34 referencias de fórmula. Se obtuvo equivalencia UTF-8 exacta, rechazo con actor ausente y hash obsoleto, una sola auditoría, otra fila intacta y reintento idempotente. Para la aplicación del candidato real, el propietario/DBA verifica el destino y el actor, usa el SQL focal generado a partir de la exportación vigente y coteja el hash del postcheck con el manifiesto privado. La aceptación visual consiste en abrir MP01 v1 ID96 tras actualizar juntos frontend y backend de este SHA y contrastar su definición con el candidato privado. No hace falta guardar ni publicar el formulario para comprobarla. `ACCESS_RESTRICTED=TRUE`. El expediente público contiene únicamente resultados, sin CLOB institucional.

### Código y verificación

- El Gate [48146723548](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/48146723548) falló en la prueba de crecimiento por esperar que el JSON guardado omitiera los metadatos que permiten baja y reapertura, y en la prueba de carrera por enviar un hash ficticio. Las regresiones ahora exigen que solo se agregue la identidad física leída de Oracle y que la carrera reciba el hash real. Se corrigió además la proyección de catálogos cuyo código procede de la clave del mapa. El contador exacto del Gate sigue en 12.
- Los cambios válidos persisten la revisión en la misma transacción antes de proyectar sus metadatos. Los reintentos obsoletos solo se aceptan si coinciden con un resultado durable. Guardados, altas y bajas usan un orden común por código y la baja debe pertenecer al snapshot de origen. Se incorporaron las expectativas de hash, cuerpo y ruta que faltaban en las suites generales.
- Suite general Release del SHA de código: 1479 aprobadas, 0 fallidas, 24 omitidas por condiciones de integración. En XE limpio pasaron las 12 pruebas de repositorio y 13 contratos del delta funcional anterior al ajuste final de orden de inserción. Tras ese ajuste pasaron 15 focales, incluidas baja y reutilización en XE. Angular 109 archivos y 1210 pruebas aprobados, lint y build aprobados. El Excel de cliente se usó en la salida aislada de pruebas.
- Navegador Chromium real, 1280×900 y 390×844, Angular compilado, API .NET autenticada y mismo esquema XE. Los únicos stubs fueron lecturas de la carcasa general fuera de Matrices. Se probó pérdida de respuesta posterior al commit, retry, retiro tras reapertura, cancelación, reutilización entre familias, clon exacto y reinicio del proceso de API. Una conexión Oracle independiente comprobó 4/4 hashes de formulario, una revisión y una auditoría por alta/baja. La prueba HTTP de fallo previo al commit usó un disparador exclusivo de la fixture XE para rechazar la auditoría final y verificar rollback. El disparador se retiró antes del reintento. Ninguno de estos recursos se instala en Oracle institucional.

| Criterio | Evidencia técnica |
|---|---|
| 18 | Guardado de catálogo y elemento desde Chromium sin asociarlos a un campo. Revisión y auditoría físicas, reintento posterior a pérdida de respuesta y verificación independiente. |
| 19 | Biblioteca física entre familias, catálogo activo disponible tras reiniciar la API y catálogo retirado ausente. Se reutiliza el crecimiento 11/103 a 13/106 acreditado en el expediente. |
| 20 | Recuperación sintética de v2 vacía con conservación del diseño y reintento en la suite Oracle. v2 institucional N/A. |
| 21 | Rechazos observados por contrato cruzado 404/405, envoltorio 400 y conflicto obsoleto 409. Suite cubre esquema parcial, revisión incompleta y estados del constructor. |
| 22 | Asociación compatible conservada, 03/14 iniciales y dependencias entre familias cubiertas por regresiones XE y Angular, con el escenario previo de asociación por API conservado en el expediente. |
| 23 | HTTP simultáneo 200/409 para dos editores y doble alta. Oracle confirmó una identidad/revisión/auditoría. RBAC 403 por rol/módulo; fallo precommit 500 sin persistencia; reintentos verificados. |
| 24 | Baja lógica de cabecera y elementos, protección por dependencia entre familias, clausura de catálogo en versiones nuevas, persistencia tras reinicio, clon histórico exacto y cancelación. La matriz exhaustiva institucional de pins queda fuera de la evidencia sintética de esta corrida. |

[Resultados técnicos sanitizados](ISSUE-64-EVIDENCIA-RESIDUAL-2026-12-08.json). El Gate del nuevo SHA queda pendiente de revisión CHAT. La intervención no cerró la Issue #64 ni inició Nivel 5.

Para UAT local, el propietario controla la ventana de cambio y parte del checkout `C:\RIESGO_LAVADO` sincronizado en `desarrollo`. Desde ese checkout arranca la API con `dotnet run --project backend/RL.API/RL.API.csproj` con su configuración institucional autorizada. En otra terminal, desde `frontend/rl-app`, arranca Angular con `npm start`. Antes de abrir MP01 comprueba que el Swagger servido por la API en 5043 ofrece el PUT `/api/matrices-riesgos/formularios/{id}/definicion-v2` y que esa ruta aparece en el bundle servido por el frontend 4200. Reinicia su navegador o recarga sin caché para consumir ese bundle. El postcheck de la reparación aporta el hash del CLOB, y UAT confirma el mismo ID96, su diseño y su inventario privado al volver a abrirlo.

## Addendum histórico COD — baja global de catálogo, hash esperado y clonación (2026-12-08)

**Base observada:** `f103ea5004cefc4f8d6a2f1d4261663eb81a5b29` en `desarrollo`; `origin/desarrollo` se confirmó en ese SHA antes del cambio. La corrección introduce una intención explícita de baja global dentro del guardado normal del borrador. No se usa la omisión JSON como DELETE implícito. La baja conserva identidad, revisión y snapshot, desactiva catálogo/elementos, registra auditoría y excluye el catálogo retirado de nuevas versiones y clones. La eliminación se bloquea cuando el borrador aún lo asocia o existe una dependencia almacenada comprobable. La edición exige el hash esperado del borrador leído; una edición obsoleta distinta entra en conflicto, mientras que el reintento idéntico ya confirmado es idempotente.

**Evidencia ejecutada en esta intervención:**

- Oracle XE sintético, prueba focal `CatalogoRetirado_ActualizaBibliotecaGlobalYElRetryExactoEsIdempotente`: `1 PASS`. Creó datos sintéticos, comprobó asociación bloqueada sin cambio físico, baja confirmada tras quitar asociación, lectura independiente de catálogo/elementos/revisión/auditoría, reintento idéntico, exclusión en nueva familia y clon, y conflicto de hash obsoleto. La prueba elimina solo sus registros `TMR_RETIRE_*`.
- Backend, clases focales de controller/validación/roundtrip/cobertura: `30 PASS`.
- Angular, tres specs focales del constructor/servicio: `90 PASS`. Incluye confirmación de baja persistida, intención enviada al guardado normal, retención tras fallo y limpieza tras hash nuevo.
- `git diff --check` validado con tratamiento CRLF (`core.whitespace=cr-at-eol`) en los archivos frontend afectados.

**Matriz residual:** criterio 21 `PASS_FOCAL` para diagnósticos de constructor, conflicto y estados; no se afirma recorrido HTTP real. Criterio 23 `PARTIAL`: hash optimista, conflicto, retry y atomicidad de la baja comprobados en XE; doble transacción simultánea, RBAC HTTP, fallo inducido precommit y pérdida de respuesta postcommit no se ejecutaron en esta intervención. Criterio 24 `PARTIAL`: exclusión de retirados en familia nueva y clon probada en XE; no se ejecutó Chromium autenticado contra API real ni la matriz completa de evaluaciones, fórmulas/pins e históricos. Los escenarios previos 11→13, reinicio aislado, 1280×900/390×844 y asociaciones se reutilizan únicamente como evidencia heredada y no acreditan esta nueva baja.

**Límites:** no se ejecutó SQL institucional, no se alteró MP01 v1, no se recuperó MP01 v2, no se publicó formulario, no se reiniciaron servicios del propietario y no se modificó otro módulo. No se esperó GitHub Actions. `ISSUE64=OPEN`; `LEVEL_4=PARTIAL_PENDING_API_CHROMIUM_AND_REMAINING_TRANSACTIONAL_EVIDENCE`; `LEVEL_5=NOT_STARTED`; Gate del SHA de entrega queda para revisión CHAT. `SOURCE_CODE_BASE_SHA=f103ea5004cefc4f8d6a2f1d4261663eb81a5b29`; el SHA exacto de código y evidencia se registra en el handoff de esta entrega.

## Addendum residual de identidad canónica y diagnóstico — 2026-12-08 16:44 -06:00 (COD)

- **Código:** commit local cea3fcdc2110c89a4f89cfba9b80200cd123b8c6, rama desarrollo, sobre baseline feaf0f353b4fc4de15b6ad1e49a015eeb5439677. Stage selectivo de 14 archivos de API, constructor, contratos y specs. La biblioteca ya no incorpora snapshots MP01 como fallback; nuevas versiones consultan biblioteca física. Los códigos se comparan con trim + invariant uppercase, se reservan identidades físicas retiradas, las variantes activas ambiguas fallan cerrado y un alias histórico inactivo solo puede resolverse al único activo canónico sin cambiar el ID histórico. Las escrituras de catálogo se serializan usando una fila estable existente de familias en la transacción; no se agrega DDL.
- **UI/diagnósticos:** un catálogo creado en esta sesión se elimina localmente. Para uno persistido, el constructor consulta biblioteca, valida ID/revisión/hash y usa la confirmación institucional existente antes de programar retiro. Error, revisión faltante, identidad ambigua o cambio de ID no producen mensaje de baja institucional ni mutación del borrador.
- **TX12/consumidores:** los dos matchers E2E del guardado de definición usan /definicion-v2. El inventario encontró un servicio Angular de guardado, dos specs Playwright y pruebas de contrato del controlador. No se ejecutó el matcher corregido en Chromium/API/XE en esta intervención.
- **Pruebas ejecutadas:** backend Release focal 26 PASS / 0 FAIL / 0 SKIP; Angular focal 61 PASS / 0 FAIL en 4 archivos; npm lint --no-cache PASS; npm run build PASS con avisos de presupuesto SCSS y dependencia CommonJS preexistentes. git diff --check con tratamiento CRLF PASS antes del commit.
- **Acceso Oracle:** abrir la conexión configurada expiró con ORA-50000 antes de establecer sesión y antes de emitir consulta. MP01_V1_CURRENT_INTEGRITY=NOT_VERIFIED e ID37_ID38_READ_ONLY_DIAGNOSIS=NOT_VERIFIED_BY_COD. Capturas aportadas por Javier muestran ID37 prue inactivo e ID38 PRUE activo; evidencia del propietario, no consulta reproducida. No se eligió identidad ni se reconciliaron filas.
- **No ejecutado:** E2E autenticado TX12, carreras HTTP reales en XE, lectura focal actual de ID96/151 y dependencias, matriz de pins/históricos con XE, Gate del nuevo SHA y revisión CHAT. No se reiniciaron servicios del propietario ni alteraron contenedores preexistentes.
- **Seguridad/alcance:** consultas institucionales ejecutadas 0; DDL/DML institucional 0; recuperación/guardado/publicación de MP01 0; otros módulos, Excel y main intactos; Issue #64 abierta, Nivel 5 no iniciado.
- **Estado:** corrección local y pruebas focales verdes, pero criterios 18–24 no quedan certificados integralmente. LEVEL_4=PARTIAL / READY_FOR_INDEPENDENT_REVIEW; siguen pendientes lectura independiente autorizada, E2E afectado, Gate del SHA publicado, revisión CHAT y aceptación del propietario.

## Addendum de auditoría — continuación desde 9b89c06a (2026-12-08 18:42 -06:00, COD)

**Orden revisada:** [Issue #64](https://github.com/jmejia31/RIESGO_LAVADO/issues/64), incluida la auditoría CHAT del [Gate 48180634342](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/48180634342). El checkout local/remoto antes del delta estaba en `9b89c06ad93fdf9b4d4d387e9307b1c27691739c`.

**Cambios y evidencia de esta continuación:**

- Se adaptó la prueba contractual al predicado canónico del reintento. Se mantienen rollback antes de la relectura, manejo específico de ORA-00001, enumeración de candidatos y reutilización solo de una coincidencia única de código físico, nombre y rol. Se agregaron negativos sintéticos de candidato ambiguo, colisión activa y variante de código retirado.
- La biblioteca continúa disponible si hay otras identidades no ambiguas; filtra el código con más de una fila activa y nunca escoge un ID. La validación por código canónico bloquea operaciones ambiguas sin renumerar, eliminar o modificar históricos.
- Los snapshots históricos solo conservan metadata del `CAT_ID` retirado si ese ID tiene una revisión verificable, hash recalculado correcto y metadata opcional coincidente. Revisión inexistente/incompatible o ID malformado falla cerrado.
- Oracle XE descartable: regresión focal `38 PASS / 0 FAIL / 0 SKIP`, incluyendo cuatro pruebas físicas de repositorio. Suite backend Release `1490 PASS / 0 FAIL / 27 SKIP` (1517 total). El workflow preserva controles y actualiza el conteo de pruebas de repositorio XE a 15, correspondiente al inventario probado.
- No se modificó frontend en esta continuación; build/lint anteriores son evidencia heredada, no se reejecutaron. TX12 ya observa `/definicion-v2`, pero no se ejecutó Playwright: el fixture mutante apunta a `127.0.0.1:5043`, en uso por la API del propietario, preservada sin reinicio ni manipulación.

**Pendientes:** no hubo lectura Oracle institucional en esta continuación, por lo que no se certifica integridad actual de MP01 v1, situación real ID37/ID38 ni matriz institucional de pins/dependencias. Tampoco se ejecutaron Chromium/API/XE TX12, carrera HTTP de retiro frente a una nueva dependencia, Gate del SHA nuevo, revisión CHAT ni UAT focal del propietario. No se realizó DDL/DML institucional, ni se modificó o restauró MP01. `LEVEL_4=PARTIAL_READY_FOR_INDEPENDENT_REVIEW`; Issue #64 abierta; Nivel 5 no iniciado.

`SOURCE_CODE_BASE_SHA=9b89c06ad93fdf9b4d4d387e9307b1c27691739c`; `SOURCE_CODE_SHA=4d56fd418ff972354f141b62382c0fcfdd0f8577`; `EVIDENCE_COMMIT_SHA=ecf9b0d65f4b49e0546ae59435162091836b5a75`. El SHA del cierre que registra estos identificadores se publica inmediatamente después; el Gate de la entrega debe comprobarlo CHAT.

## Addendum COD — remanentes de lock y dependencias (2026-12-09 06:38 -06:00)

**Base de código:** `b70f256a0f900f13a339fe44f86fab66cd5162ef`, rama `desarrollo`. **SOURCE_CODE_SHA:** `d70cf7f5c14ce1f396f98975fe5faf7377ac5319`. Este addendum conserva la evidencia histórica anterior; no la sustituye ni certifica el Nivel 4.

- Se actualizó la prueba contractual que dependía de un bloqueo por fila obsoleto. El guardado y la creación de versiones toman el lock global de catálogo antes de bloquear familia y versión, y revalidan la relación de familia al adquirir `FOR UPDATE`.
- Las escrituras que hacen persistentes dependencias (uso de fórmula, publicación versionada y evaluación) toman lock `ROW SHARE`; la baja global toma lock exclusivo en su transacción. El guard de retiro falla cerrado ante uso de fórmula/evaluación huérfano, JSON no verificable, esquema parcial de pins, asociaciones activas e identidad canónica obligatoria. También contrasta pins directos de catálogo por identidad, código y revisión. No elimina filas históricas.
- Se añadieron/extendieron pruebas automatizadas para la contención crear-versión/guardar, protecciones por fórmula/evaluación, y carrera entre alta de un uso de fórmula y baja global. La propia fixture conserva la versión de fórmula publicada hasta concluir la carrera y cubre la ruta en que cualquiera de las dos transacciones obtiene primero el lock.
- **No ejecutado por instrucción expresa del propietario:** tests (incluida la suite Oracle XE), build, Docker, Playwright, GitHub Actions, SQL institucional y pruebas funcionales. `git -c core.whitespace=cr-at-eol diff --check=PASS`; este resultado no certifica compilación ni ejecución.
- **Estado real:** `QUALITY_GATE=PENDING_CI`; revisión CHAT y UAT Javier pendientes; `ISSUE64=OPEN`; `LEVEL_4=PARTIAL_NOT_CERTIFIED`; `LEVEL_5=NOT_STARTED`. Los criterios 18–24 no se declaran PASS hasta Gate exacto y aceptación requeridos por la Issue vigente.
- Alcance institucional: `INSTITUTIONAL_DDL_DML=0`, `MP01_RESTORE_OR_MUTATION=0`; no se tocaron servicios del propietario. El stage de código fue selectivo y dejó todos los otros cambios locales fuera.

## Addendum COD — bloqueo de biblioteca vacía (2026-12-09 00:40 -06:00)

**Base:** `65ed96a610b72a69fafdae62472d6d4ad701561a` en `desarrollo`. **Código:** commit `3a8a07b0387b71fb0f54cc832e47cbc36a223d52`.

- Se reemplazó el lock basado en `MIN(CAT_ID) FOR UPDATE`, que no podía bloquear una tabla sin filas, por `LOCK TABLE RL_MR_CATALOGOS IN EXCLUSIVE MODE WAIT 30`, liberado por el commit/rollback de la transacción. El flujo de nueva versión adquiere este lock antes del lock de familia para mantener el orden compartido.
- **XE limpio:** clase `MatricesRiesgosRepositoryIntegrationTests`, `16 PASS / 0 FAIL / 0 SKIP`, incluyendo alta con biblioteca vacía, liberación por commit/rollback, alta concurrente canónica y ambos fixtures independientes. Log local restringido: `%TEMP%\issue64-integration-clean-xe.log`; SHA-256 `C354996214DC96C6F8775383BC49959500A59E5FAB2ABA5C564A63788D645E00`.
- **TX12:** el runner aislado registró los marcadores de interacción Angular, error HTTP, fallo de auditoría, rollback de JSON/hash/estado/vigencia y ausencia de falso éxito en PASS. Log local restringido SHA-256 `E0955EF60130886BC7E1920B805130C3541268F68BF6FAD62EC296D94A56E3F9`. El mismo runner ampliado terminó con Block7 E2E en FAILURE: el caso de edición entre pestañas recibió la notificación de sesión cerrada y nunca emitió el PUT 409 esperado. Esa E2E file pertenecía a cambios locales no incluidos en el commit de código; no se atribuye PASS al SHA publicado ni se afirma que el Nivel 4 esté certificado.
- `git diff --check=PASS`. No se consultó ni escribió Oracle institucional; no se restauró ni guardó MP01; el puerto/API 5043 del propietario no fue consultado, reiniciado ni detenido. El fallo amplio se deja visible para revisión CHAT; esta entrega solo contiene la corrección y pruebas de identidad de catálogo.
- `LEVEL_4=PARTIAL`; `QUALITY_GATE=CHAT_REVIEW_PENDING`; `ISSUE64=OPEN`; `LEVEL_5=NOT_STARTED`. La aceptación visual/manual corresponde a Javier.

## Addendum COD — reconciliación del conteo del Gate (2026-12-09)

En el Gate `48245935769` del SHA `f99406733f69bfffbef36950c6225f7a7e36ce85`, la suite Oracle XE finalizó con `16/16 PASS`, `0 FAIL`, `0 SKIP`. El paso 29 falló después de las pruebas porque sus cuatro verificaciones/indicadores aún exigían 15. El workflow se ajusta a 16 en esas cuatro líneas; conserva el mismo filtro, exige que todas pasen y prohíbe omisiones. La evidencia XE reutilizada corresponde al mismo árbol de código (`3a8a07b0387b71fb0f54cc832e47cbc36a223d52`), log SHA-256 `C354996214DC96C6F8775383BC49959500A59E5FAB2ABA5C564A63788D645E00`.

La corrección del workflow queda pendiente de ejecución remota sobre el nuevo SHA y revisión independiente CHAT. No es certificación del Nivel 4: siguen pendientes el Gate verde del SHA final y la aceptación/UAT de Javier. No hubo operaciones Oracle institucionales ni cambios de MP01; el Nivel 5 no se inició.

## Addendum COD — corrección del fixture XE y cobertura residual de dependencias (2026-12-09)

**Base:** `d8093200150e43eef90cf055b769fc8d1648aae5`, rama `desarrollo`. La orden vigente identifica el Gate `48304262727`, job `148304478148`: 15 pruebas XE pasaron y una falló antes de alcanzar las suites generales/TX12.

- Se corrigió `SiguienteSecuenciaAsync` para aceptar únicamente las secuencias incluidas en las dos listas blancas ya existentes (`SecuenciasModelo17` y `SecuenciasConfiguracionCalculo`). No se amplió la lista operativa del modelo ni se alteró SQL productivo.
- La fixture ahora calcula el hash de fórmula sobre `1|DECIMAL`, conforme al contrato de expresión y tipo de resultado. Los callbacks de la carrera retiro/alta de uso convierten un `false` en fallo explícito; así la aserción de exclusión mutua no confunde una operación rechazada silenciosamente con éxito.
- Se completó cobertura contractual de pins: tabla parcial falla cerrado; con ambas tablas se comprueban las columnas esperadas y la dependencia de catálogo por ID, código canónico o ID de revisión. Las pruebas exigen que el guard no muta ni elimina pins. La carrera física existente sigue verificando alta persistente frente a retiro, incluido el resultado durable de cada lado.
- **No se ejecutaron** tests, builds, Docker, Playwright, XE local ni GitHub Actions, por orden expresa. La verificación se limita a revisión estática del diff y `git diff --check`; el resultado del Gate nuevo queda a GitHub Actions/CHAT.

### Rectificación del incidente de aislamiento Block7

Esta rectificación **sustituye** las frases anteriores de este expediente que afirmaban que el API del propietario en 5043 no fue consultado o que no hubo peticiones. La orden vigente informa que COD reportó solicitudes a `localhost:5043` con PID `16816`: HTTP 200 para el borrador `100000002` y la evidencia `200000004`, asociada al archivo `block9-…ui-control-evidence.pdf`. La ruta física de destino y el impacto sobre datos permanecen **UNKNOWN / NOT VERIFIED**. No se concluye que no hubo escrituras ni que exista contaminación confirmada. En esta intervención no se enviaron solicitudes, no se ejecutó SQL ni limpieza, y no se reinició ni eliminó servicio alguno. La verificación de solo lectura y cualquier decisión de remediación quedan al propietario/DBA; se preservan las trazas y cambios locales del harness.

**Estado de entrega:** `QUALITY_GATE=PENDING_CI`; `CHAT_REVIEW=PENDING`; `OWNER_FUNCTIONAL_ACCEPTANCE=PENDING`; `ISSUE64=OPEN`; `LEVEL_4=NOT_CERTIFIED`; `LEVEL_5=NOT_STARTED`. `SOURCE_CODE_SHA=ae8a95553c4748d79fcdd8c964007fbbfe75e6db`. Los hashes de este expediente y del JSON residual constan en sus sidecars `.sha256`.

## Addendum COD — contrato de reemplazo de usos de fórmula (2026-12-09)

**Base:** `670a07f4e0ec5edb2970a9ceae56f84badd975ec`; Gate reportado por la Issue: `48307852808`, job `148316983980`. El paso Oracle XE ya aprobó `16/16`, `0 FAIL`, `0 SKIP`; el paso backend general terminó `1501 PASS / 1 FAIL / 18 SKIP` de 1520. El único fallo indicado fue la aserción obsoleta en `CalculoConfiguracionContractTests.cs` que esperaba solo `VER_ESTADO`.

- Se actualizó exclusivamente el contrato de prueba: el `SELECT ... FOR UPDATE` esperado ahora incluye `VER_ESTADO,VER_JSON`. El método del contrato también comprueba que el lock de dependencias preceda al lock de versión; borrador, campo existente y fórmula publicada se validen antes del `DELETE`; y borrado, inserción, auditoría, commit y rollback usen la misma transacción.
- No se modificó código productivo ni se repitieron las pruebas XE. No se ejecutaron tests, builds ni entornos locales. Se revisó estáticamente el diff y se ejecutó diff-check con la regla CRLF del repositorio; GitHub Actions realizará las pruebas.
- `SOURCE_CODE_SHA=df199310d9ff6cf3cb4461f2910d7a4378dce6fa`; Gate de ese SHA pendiente de CI, revisión CHAT y aceptación funcional de Javier. Incidente 5043 continúa con destino/impacto desconocidos según la rectificación anterior. `ISSUE64=OPEN`; `LEVEL_4=NOT_CERTIFIED`; `LEVEL_5=NOT_STARTED`.

## Addendum COD — TX12 y bloqueo de compilación del frontend (2026-12-09 08:18 -06:00)

Base: 9f9a9add39d3b4a1fe97c8ad76719ee457ff4e4b. Commit de código: e40e430e9016cb2010b7c17ba9ebc123bbdc9364. Rama: desarrollo.

- TX12: codigoFormulario coincide con VER_CODIGO TX12_AUDIT_V1; se conserva el código de regla de cálculo TX12-AUDIT-{stamp} como dato distinto. Se añadieron precondiciones de identidad al JSON leído y al payload enviado. Los demás fixtures directos de escritura/publicación del host alinean cada VER_CODIGO con la definición y su SHA-256 UTF-8 final; el hash placeholder de BLOCK7_E2E se sustituyó por el hash del JSON.
- La salida ng serve -o entregada por Javier informó Application bundle generation failed con NG5002 en la plantilla de Configuración de cálculo, líneas 118 y 132. Llaves sobrantes cerraban prematuramente bloques Angular e impedían compilar el frontend. Se corrigieron esas llaves. La ruta Matrices /matrices-riesgos, el guard moduloGuard(10) y el MOD_ID 10 del registro versionado están alineados.
- No se ejecutaron build, tests, Playwright, Docker, Oracle XE, navegador ni servicios, de acuerdo con la orden vigente. La salida recibida acredita el error anterior a la corrección; la compilación posterior y la selección visual quedan pendientes de recarga automática y aceptación de Javier. Se hizo revisión estática y diff-check únicamente.
- No se modificaron datos institucionales, MP01 ni otros módulos; no se reiniciaron servicios. Los avances publicados de Issue 65 se preservan. Los cambios locales ajenos quedaron fuera del commit.
- SOURCE_CODE_SHA=e40e430e9016cb2010b7c17ba9ebc123bbdc9364; QUALITY_GATE=PENDING_GITHUB_ACTIONS; CHAT_REVIEW=PENDING; OWNER_FUNCTIONAL_ACCEPTANCE=PENDING; ISSUE64=OPEN; LEVEL_4=NOT_CERTIFIED; ISSUE65=AUTHORIZED_AND_PRESERVED. El SHA del expediente y sus sidecars consta en el handoff de publicación.

## Addendum ANTIG — Remanentes P01 y P02 de Issue #64 (2026-12-09)

**Base remota:** `0379fbfb1b1e3b2a43116252498a72edab318890`, rama `desarrollo`. **SOURCE_CODE_SHA:** `9a7dd38bc7b6931ba7d1e3c39c07e6c22d9f0574`.

- **P01 (`CalculoConfiguracionAuthorizationIntegrationTests.cs`):** se actualizó únicamente la suite de pruebas de autorización para reflejar los `30` endpoints reales de `CalculoConfiguracionController` (`12` GET y `18` mutaciones: `9` de fórmulas, `4` de funciones, `4` de parámetros y `1` de publicación). Se verifican explícitamente las `6` rutas con `[Authorize(Roles = SystemRoles.Administrador)]` (`GET recursos/dependencias-publicables`, `PATCH formula-versiones/{id:long}/estado`, `PATCH funcion-versiones/{id:long}/estado`, `PATCH parametro-versiones/{id:long}/estado`, `POST recursos/{tipo}/{versionId:long}/publicar` y `PUT formulas/{id:long}/metadatos`) mediante un conjunto esperado explícito sin derivarlo del atributo bajo prueba. Se cubren negativos `401`/`403` (sin token, módulo `9`, sin claim de módulos, módulo inválido, roles `ANALISTA`/`SUPERVISOR`) y positivo `200 OK` para `GET recursos/dependencias-publicables` con `ADMINISTRADOR` + módulo `10` usando respuesta controlada del stub (`InterfaceStub`), sin enviar JSON inválido en el positivo GET ni modificar código productivo.
- **P02 (`tools/Block7OracleE2EHost/Program.cs`, `frontend/rl-app/e2e/tx12-audit-rollback-real.spec.ts`, `tools/run_block7_oracle_e2e.sh`):**
  - Alineación de fixture H08 en `Block7OracleE2EHost/Program.cs`: `lifecycleDefinition = CreateDefinition(lifecycleRuleCode, lifecycleFamilyCode)` para que `codigoFormulario` coincida con `VER_CODIGO` (`lifecycleFamilyCode`), manteniendo `lifecycleRuleCode` independiente y recalculando `lifecycleDefinitionHash`.
  - Correlación causal TX12 (`ORA-20991`): se incorporó en `Block7OracleE2EHost` (`Tx12AuditFaultTracker` y `Tx12AuditFaultLoggerProvider`, activos bajo `RL_P03_TX12_AUDIT_FAILURE_REQUIRED=true`) observación en memoria de excepciones `OracleException` `20991` en `PUT /api/matrices-riesgos/formularios/{tx12AuditVersionId}/definicion-v2` ligadas por `HttpContext.TraceIdentifier` al trigger `TRG_TX12_FAIL_*`, expuesta sanitizada en `/__e2e/tx12-audit-snapshot` (`causalFaultCount`, `causalFaults`, sin SQL ni datos institucionales).
  - La spec `tx12-audit-rollback-real.spec.ts` exige HTTP `500` con `traceId` no nulo, ausencia de fuga `ORA-20991`/nombre de trigger en la respuesta al cliente, diagnóstico sanitizado ante status inesperado, rollback completo y coincidencia 1 a 1 del `traceId` con `ORA-20991` y trigger habilitado antes de emitir `TX12_REAL_ORACLE_AUDIT_FAILURE=PASS` y `TX12_CAUSAL_AUDIT_FAULT_CORRELATED=PASS`. El runner `tools/run_block7_oracle_e2e.sh` audita además la ventana exacta `[tx12_log_start_line+1 .. tx12_log_end_line]` con `validate_block7_oracle_logs.py` exigiendo `BLOCK7_EXPECTED_TX12_ORACLE_EVENTS=1` y `BLOCK7_UNEXPECTED_ORACLE_ERRORS=0`.
- **Restricciones y verificación:** conforme a la orden vigente, **no se ejecutaron** pruebas locales, compilaciones locales, Playwright, Docker, Oracle XE ni lecturas/escrituras institucionales. Validación ejecutada: revisión estática de coherencia y `git -c core.whitespace=cr-at-eol diff --cached --check` (`PASS`). Se preservaron fuera de stage todos los cambios locales preexistentes del checkout y los avances de la Issue #65.
- **Pendientes:** ejecución del Quality Gate remoto en GitHub Actions para el SHA publicado, compilación Angular en CI, lecturas solo lectura en Oracle institucional (MP01 v1/v2, IDs `37`/`38`, matriz de dependencias), resolución/verificación del incidente Block7 (`localhost:5043`), revisión independiente de CHAT y aceptación funcional de Javier. `ISSUE64=OPEN`; `LEVEL_4=PARTIAL_NOT_CERTIFIED`; `LEVEL6_8=NOT_STARTED`.

## Addendum ANTIG — Corrección matcher `definicion-v2` en H08 tras Gate `48329582874` (2026-12-09)

**Base remota:** `96cfcf2fe9d70d815afd1589ce0f891382a50527`, rama `desarrollo`. **SOURCE_CODE_SHA:** `4ecd7e9f4051d119c905bcc61ddfb74c60a20fad`.

- **Evidencia observada del Gate `48329582874` (job `148394145742`):**
  - La suite backend en `Release` (incluida `CalculoConfiguracionAuthorizationIntegrationTests` de P01), la suite `Block 7 / Block 12` (`3/3`) y la validación causal TX12 (`TX12_CAUSAL_AUDIT_FAULT_CORRELATED=PASS`, `P03_TX12_CAUSAL_ORA20991_CORRELATED=PASS`, `P03_TX12_FRONTEND_NEGATIVE_E2E=PASS`, `P03_TX12_TEMPORARY_FAULT_REMOVED=YES`) finalizaron en `PASS`.
  - El fallo ocurrió exclusivamente en `frontend/rl-app/e2e/h08-family-lifecycle-real.spec.ts` (líneas `162-163`, timeout de `30000ms` tras `H08_A_GATE=PASS`): `publishVersionThroughBuilder` esperaba `PUT /api/matrices-riesgos/formularios/\d+$`, mientras el log real de la API en CI registró `OPTIONS`/`PUT /api/matrices-riesgos/formularios/1797728290755/definicion-v2`.
- **Corrección quirúrgica (`frontend/rl-app/e2e/h08-family-lifecycle-real.spec.ts`):**
  - Construida exclusivamente desde el blob de `HEAD` (`96cfcf2fe9d70d815afd1589ce0f891382a50527`) para preservar sin contaminación en `git` los cambios locales previos no confirmados del árbol de trabajo.
  - Se actualizó `saveResponse` al patrón `/\/api\/matrices-riesgos\/formularios\/\d+\/definicion-v2$/` y el mensaje de error asociado a `PUT /formularios/{id}/definicion-v2`. No se modificó código productivo, Angular, contratos REST, Oracle ni otras specs E2E (`p0-publication-with-changes-real.spec.ts` y `tx12-audit-rollback-real.spec.ts` ya empleaban `/definicion-v2`).
- **Verificación local y pendientes:** revisión estática y `git -c core.whitespace=cr-at-eol diff --cached --check` (`PASS`). Por orden expresa no se ejecutaron pruebas, builds, Playwright, Docker ni Oracle XE locales. Quedan pendientes el nuevo Quality Gate en GitHub Actions para `4ecd7e9f4051d119c905bcc61ddfb74c60a20fad` (revalidación completa incluido `H08` y pasos posteriores), revisión independiente de CHAT, aceptación visual/funcional de Javier, lecturas institucionales y verificación del incidente `5043`. `ISSUE64=OPEN`; `LEVEL_4=PARTIAL_NOT_CERTIFIED`; `LEVEL6_8=NOT_STARTED`.

## Addendum ANTIG — Corrección UX `ux-action-icon-only.regression.spec.ts` en `configuracion-calculo` tras Gate `48331938914` (2026-12-09)

**Base remota:** `64570319d7492be46280cb2669b37389ff0e6c00`, rama `desarrollo`. **SOURCE_CODE_SHA:** `acc8a7930eec912ff3992d63f9f5aa46d5dfd8e9`.

- **Evidencia observada del Gate `48331938914`:**
  - `H08` (`e2e/h08-family-lifecycle-real.spec.ts`) aprobó completo (`H08_A_GATE=PASS`, `H08_B_GATE=PASS`, `H08_C_GATE=PASS`, `H08_D_*` PASS).
  - La suite unitaria Angular aprobó `108/109` archivos y `1215/1216` pruebas, fallando exclusivamente `src/app/ux-action-icon-only.regression.spec.ts` (`mantiene iconos canónicos y nombres accesibles para acciones icon-only del footer`) con `32` violaciones sobre `8` botones de acción (`lines 94, 118, 132, 186`) en `configuracion-calculo.component.html` sin `aria-label`, `title` ni `<app-action-icon>`.
- **Corrección quirúrgica (`configuracion-calculo.component.html`, `configuracion-calculo.component.ts`):**
  - Se añadieron `[attr.aria-label]`/`aria-label`, `[attr.title]`/`title` e icono canónico `<app-action-icon>` en los botones de transición de ciclo de versión, `Revisar y publicar`, `Cancelar` y `Validar y publicar versión`, junto con el helper `iconoAccionEstado(estado): ActionIconName` (`approve`/`back`/`validate`/`confirm`) sin alterar contratos REST, texto visible ni lógica de negocio.
- **Verificación local y pendientes:** revisión estática equivalente a `ux-action-icon-only.regression.spec.ts` (`CHECKED_ACTION_BUTTONS=39`, `VIOLATIONS=[]`, `HTML_STRUCTURE_CHECK=PASS`) y `git -c core.whitespace=cr-at-eol diff --cached --check` (`PASS`). Sin builds ni pruebas locales por orden expresa; quedan pendientes el Quality Gate de GitHub Actions para `acc8a7930eec912ff3992d63f9f5aa46d5dfd8e9`, revisión de CHAT, aceptación de Javier, lecturas institucionales e incidente `5043`. `ISSUE64=OPEN`; `LEVEL_4=PARTIAL_NOT_CERTIFIED`; `LEVEL6_8=NOT_STARTED`.

## Addendum ANTIG — Campo institucional 14 (`dueno_riesgo`): alternancia `Texto` / `Lista desplegable` con `MR_AREA_RESPONSABLE` (2026-12-09)

**Base remota:** `1459cb689dde653996cc0c84a1be98e799d57482`, rama `desarrollo`. **SOURCE_CODE_SHA:** `289465c1ea08cd509c2ba21bd48f13cdc94d573e`.

- **Alcance implementado en frontend y backend (.NET + Angular):**
  - Se mantiene `texto` como representación inicial del campo canónico `14` (`dueno_riesgo`, `obligatorio=true`, `tipoDatoInstitucional="TEXT"`, cardinalidad `1:1`, almacenamiento en `EVA_DATA_JSON.dueno_riesgo` y proyección `PROY_DUENO_RIESGO` intactos), sin asociación automática ni alteración del campo `03` ni de los restantes `80` campos.
  - **Inspector y modelo (`form-builder-inspector.component.ts/.html`, `form-builder.models.ts`):** habilita alternancia `texto` ↔ `selector-catalogo` para campo `14`; al elegir `Lista desplegable`, ofrece exclusivamente `MR_AREA_RESPONSABLE` mediante selección explícita y habilita la opción de escritura manual (`permiteValorManual`) acorde a `tipoDato="TEXT"`. Al regresar a `Texto`, limpia `codigoCatalogo`, `catalogoFuente`, alias (`catalogoCodigo`/`catalogo`) y `permiteValorManual`. Garantiza persistencia bidireccional (`serializarBuilderModelAJson` ↔ `normalizarJsonABuilderModel`).
  - **Validadores y catálogo (`matrices-riesgos-catalogos-canonicos.ts`, `form-builder-validator.util.ts`, `MatrizRiesgosCatalogoCanonico.cs`, `CatalogosPlantillaInstitucional.cs`, `FormularioValidador.cs`):** aceptan únicamente `MR_AREA_RESPONSABLE` con identidad exacta en campo `14` cuando es `selector-catalogo`, prohíben catálogos cuando está en `texto`, permiten `permiteValorManual` en `14` (`TEXT`) y rechazan catálogos incompatibles, inexistentes o ambiguos/duplicados.
  - **Pruebas agregadas/actualizadas para GitHub Actions:** `CatalogosPlantillaInstitucionalTests.cs`, `FormularioValidadorTests.cs`, `matrices-riesgos-catalogos-canonicos.spec.ts`, `form-builder.roundtrip.spec.ts`, `form-builder-validator.util.spec.ts`, `form-builder-inspector.component.spec.ts`.
- **Verificación local y pendientes:** por mandato expreso **no se ejecutaron** pruebas, compilaciones, Docker ni Playwright locales; verificación acotada a revisión estática de coherencia y `git -c core.whitespace=cr-at-eol diff --cached --check` (`PASS`). No se tocó MP01 v1/v2, Oracle institucional ni Issue #65. Quedan pendientes ejecución del Quality Gate en GitHub Actions para `289465c1ea08cd509c2ba21bd48f13cdc94d573e`, aceptación visual/funcional de Javier y revisión de CHAT. `ISSUE64=OPEN`; `LEVEL_4=PARTIAL_NOT_CERTIFIED`.

## Addendum ANTIG — Alineación de mensaje `no admite catálogo` tras Gate `48348156267` (2026-12-09)

**Base remota:** `b981c5940bff6d5510506fc3ba638d75d2b46ac5`, rama `desarrollo`. **SOURCE_CODE_SHA:** `8ba81b8a89e1d2115c7cc5249c29409fdbdb54e3`.

- **Evidencia del run `48348156267`:** la suite backend compiló sin errores/advertencias y ejecutó `1504 PASS / 1 FAIL / 18 SKIP`; el único fallo ocurrió en `CatalogosPlantillaInstitucionalTests.ValidarAsociacionesCanonicas_RechazaCatalogoEnCampoTexto` (`CatalogosPlantillaInstitucionalTests.cs:156`) por esperar la subcadena exacta `"no admite catálogo"` donde se había redactado `"no admite asociación a catálogo"`.
- **Corrección puntual:** en `CatalogosPlantillaInstitucional.cs` y `FormularioValidador.cs` se ajustó únicamente el texto de rechazo a `"no admite catálogo"`, manteniendo intacta la aserción de la prueba existente y todo el comportamiento previo.
- **Verificación y pendientes:** revisión estática y `git -c core.whitespace=cr-at-eol diff --cached --check` (`PASS`); sin compilaciones ni pruebas locales por orden expresa. Pendientes: nuevo Gate en GitHub Actions para `8ba81b8a89e1d2115c7cc5249c29409fdbdb54e3`, aceptación de Javier y revisión de CHAT. `ISSUE64=OPEN`; `LEVEL_4=PARTIAL_NOT_CERTIFIED`.

## Addendum ANTIG — Ajuste aserciones campo 03/14 textual en `matrices-riesgos.component.spec.ts` tras Gate `48349937502` (2026-12-09)

**Base remota:** `468d99f9de0ed747baaea93f5e87509cff35fdad`, rama `desarrollo`. **SOURCE_CODE_SHA:** `af697ecb6eb951d5f555c8180ba8a31c8c33f4cd`.

- **Evidencia del run `48349937502`:** backend `1505 PASS / 0 FAIL / 18 SKIP`; frontend `1218 PASS / 1 FAIL`. El único fallo fue `matrices-riesgos.component.spec.ts` líneas `740-741` (`expected undefined to be null`) porque `serializarCampo` elimina explícitamente `codigoCatalogo`, `catalogoCodigo` y `catalogo` cuando los campos `03` y `14` están en modalidad `texto`.
- **Corrección puntual (`matrices-riesgos.component.spec.ts`):** se reemplazaron ambas aserciones por comprobación estricta de ausencia de las tres propiedades (`'codigoCatalogo' in campo === false`, `'catalogoCodigo' in campo === false`, `'catalogo' in campo === false`), preservando el comportamiento del constructor, las demás validaciones y la cobertura de `selector-catalogo`.
- **Nota transversal (fuera de Issue #64):** el diagnóstico de la incidencia P0 de autenticación/conectividad (`ORA-50000`, AD `The server is unavailable`, latencias 34–59 s frente a `SHARED_COOKIE_REQUEST_TIMEOUT_MS=30000` y clasificación de indisponibilidad AD en `AuthService.cs:80-109`) queda documentado sin cambios de código publicados, a la espera de autorización expresa de Javier.
- **Verificación y pendientes:** revisión estática y `git -c core.whitespace=cr-at-eol diff --cached --check` (`PASS`); sin compilaciones ni pruebas locales por orden expresa. Pendientes: ejecución de GitHub Actions para `af697ecb6eb951d5f555c8180ba8a31c8c33f4cd`, UAT/aceptación de Javier y revisión de CHAT. `ISSUE64=OPEN`; `LEVEL_4=PARTIAL_NOT_CERTIFIED`.
