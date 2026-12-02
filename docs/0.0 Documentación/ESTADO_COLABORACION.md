YªçŠx-®éÜj×¢ëiºÚ+Š§j[h‘éÜ¢éíßŸ{÷ıÓŸ|o+^²‰¢¶×# ESTADO VIGENTE â€” correcciÃ³n de regresiÃ³n del Quality Gate C60 (COD, 2026-12-02)

- **Base / rama:** `desarrollo` @ `555afee69cc6a481d372486af568e191f8bb9568`, igual a `origin/desarrollo` al iniciar.
- **Fallo investigado:** Quality Gate `46946410319` rechazÃ³ la prueba backend de 82 campos porque el fixture asignaba `CAT_SINTETICO` al campo canÃ³nico `area_principal`. La validaciÃ³n contractual ya requiere la clave canÃ³nica.
- **CorrecciÃ³n:** fixture actualizado con claves canÃ³nicas; la publicaciÃ³n sintÃ©tica espera rechazo solo por el snapshot de `area_consolidada` ausente de la fuente Excel. No se debilitÃ³ el validador ni se tocÃ³ cÃ³digo productivo.
- **VerificaciÃ³n fresca:** clase `CampoCanonicoRegistryTests` 5/5; suite backend `1411 PASS / 20 SKIP / 0 FAIL`, total 1431. Copia temporal del Excel de cliente en salida ignorada, eliminada al finalizar; hash de fuente antes/despuÃ©s idÃ©ntico: `5c3fc00864947afe1e34d3d6ffdfc6da008eaa3c8f1c6c764161014d5ef9a385`.
- **Evidencia:** [ISSUE60_QG_FIX_555AFEE6.md](../certificaciones/ISSUE60_QG_FIX_555AFEE6.md). Los escenarios Oracle XE omitidos no se declaran PASS.
- **Estado de Issue #60:** `OPEN_INCOMPLETE`. La correcciÃ³n cierra solo el fallo de la prueba en CI. Siguen pendientes CAT-03/04/07/08/09/10/11, publicaciÃ³n gobernada sintÃ©tica en XE, evaluaciÃ³n Ãºnica de seis bloques y pruebas E2E; `FIELD25_PHYSICAL_BINDING=BLOCKED_CONTRACT`. No se inventan valores ni snapshots para Ãrea Consolidada.
- **Protecciones:** MP01 real, Oracle institucional, `main`, producciÃ³n, fÃ³rmulas y workbook original sin cambios. Se preserva el borrado local preexistente de `Matrices de Riesgos.xlsx` en la raÃ­z y los archivos ajenos sin seguimiento.
- **PublicaciÃ³n:** commit, SHA final, Quality Gate exacto y verificaciÃ³n remota pendientes.

---

# ESTADO HISTÃ“RICO â€” correcciÃ³n de expiraciÃ³n durante uso activo (COD, 2026-12-02 12:15 -06:00)

- **Base / rama:** `desarrollo` @ `f279633cb7b82ffec932d5be4066e657968c1e50`, sincronizada con `origin/desarrollo`. Commit funcional: `a7852fee24444f2401c2f5f0882c8f8e58d21510`.
- **Hallazgo reproducible:** el monitor escuchaba `scroll` en `window` en fase de burbujeo; los `scroll` de elementos/paneles anidados no burbujean. La actividad de desplazamiento en paneles independientes podÃ­a no actualizar `rl_session_last_activity_at` y dejar vencer el timer aunque el usuario estuviera operando esa superficie.
- **CorrecciÃ³n:** se captura `scroll` desde `window` en fase de captura y se retira el listener con la misma opciÃ³n. El timeout institucional permanece sin cambio. Los rechazos definitivos de refresh y los cierres disparados desde otra pestaÃ±a ahora tienen motivos de navegaciÃ³n/notificaciones distintos a la expiraciÃ³n por inactividad.
- **ConfiguraciÃ³n observada localmente:** `GET /api/configuracion/sistema` respondiÃ³ `timeoutSesion=30`; configuraciÃ³n local no secreta reporta JWT de 60 minutos y refresh de 7 dÃ­as. La captura inicial no incluye telemetrÃ­a que permita atribuir ese incidente concreto a un evento particular; el defecto de scroll sÃ­ se reprodujo con un evento no-burbujeante.
- **VerificaciÃ³n fresca:** AuthService `28/28`; Angular `109 archivos / 1202 PASS`; E2E sintÃ©tico de sesiÃ³n `10/10 PASS` (incluye scroll anidado, renovaciÃ³n, logout y pestaÃ±as); ESLint `src e2e scripts` PASS; build PASS con avisos conocidos de presupuestos SCSS/CommonJS; `git diff --check` PASS.
- **Alcance y lÃ­mites:** no se tocaron backend, configuraciÃ³n institucional, tokens/cookies, MP01, Oracle, producciÃ³n ni `main`. La expiraciÃ³n y revocaciÃ³n conservan los lÃ­mites/controles existentes. La validaciÃ³n se hizo con sesiones sintÃ©ticas; no se leyeron credenciales ni se ejecutÃ³ una sesiÃ³n institucional.
- **PublicaciÃ³n / continuaciÃ³n:** documentaciÃ³n de esta intervenciÃ³n y `origin/desarrollo` se actualizarÃ¡n en el cierre; identificar el SHA final remoto y el Quality Gate exacto tras el push. El Quality Gate de la entrega previa de la Issue #60 corresponde a otro SHA y sigue siendo independiente.

---

# ESTADO VIGENTE â€” Block 12 Full Matrix: aislamiento de contexto Angular aplicado (COD, 2026-11-26 08:32 -06:00)

- **Base:** `desarrollo` @ `3cb71a1c15e64f1eafd5f9cb82d325054efe700b`; correcciÃ³n publicada en `75b81bae6cd2d5bc2ffa0138193043f6f886bfb3`; Quality Gate fallido de referencia `45835827257`, job `139964382153`.
- **Defecto observado:** el primer intento del escenario Full Matrix agotÃ³ 240 segundos esperando la respuesta exacta de Consolidado durante la fase de destinos; el retry pasÃ³ en 45.3 segundos. El gate quedÃ³ en `FAIL` por resultado `1 flaky`, no por un HTTP de negocio demostrado.
- **CorrecciÃ³n:** se recarga la pÃ¡gina Angular entre la fase de 59 matrices y la fase de destinos; se espera y valida la carga real inicial de Consolidado (`buscar=''`, `estadoEvaluacion=TODOS`) antes de continuar. Se preservan los filtros exactos, las respuestas `200`, las 2006 comprobaciones, los seis destinos y todas las aserciones existentes.
- **Protecciones:** solo se modificÃ³ el spec E2E; no se modificaron backend, autenticaciÃ³n, rate limiting, Oracle, datos institucionales, contratos, `main` ni producciÃ³n. No se alterÃ³ el timeout de 240 segundos ni se aceptan respuestas genÃ©ricas.
- **VerificaciÃ³n fresca:** `git diff --check` PASS; ESLint focalizado PASS; Playwright discovery `3` PASS; `npm run build` PASS. E2E Oracle XE no ejecutado localmente por requerir el host descartable del Quality Gate; queda pendiente la confirmaciÃ³n remota.
- **PublicaciÃ³n:** `origin/desarrollo` verificado en `75b81bae6cd2d5bc2ffa0138193043f6f886bfb3`; la correcciÃ³n y la documentaciÃ³n quedaron publicadas.
- **ContinuaciÃ³n exacta:** verificar el Quality Gate del SHA publicado. El estado correcto hasta esa comprobaciÃ³n es `READY_FOR_ORACLE_XE_E2E_RECHECK`, no `PASS`.

## HISTÃ“RICO â€” AUTH-06A: timeout aislado y reporte de concurrencia sanitizado (COD, 2026-11-24 13:01 -06:00)

- **Base:** `desarrollo` @ `1f11168fed66a84847a6ac70b930d95d7f504554`; Issue #49, comentario `#7147979196`.
- **R1_INDEX_WORD_CONSISTENCY:** `PASS_WITH_LIMITATIONS`. `INDEX.json` y los siete Word objetivo reflejan `CURRENT_REVIEWED_CODE_SHA=1f11168fed66a84847a6ac70b930d95d7f504554`, `CI_RUN_ID=45510971382`, `CI_RESULT=COMPLETED_SUCCESS`; el fallo histÃ³rico `45496942068` queda identificado como superado. Los documentos distinguen SHA de cÃ³digo, baseline documental y atestaciÃ³n post-publicaciÃ³n para evitar autocircularidad.
- **R2_B03_TRACING_AND_QA:** `PARTIAL`. B03 conserva `23/23` superficies y `14` KPI, con matriz detallada de rutas, archivos/sÃ­mbolos, criterios, filtros, orden, desempates, excepciones y procedencia. `B03_INDIVIDUAL_SURFACE_E2E=NOT_EXECUTED`; `B03_INDEPENDENT_REVIEW=CHAT_PARTIAL_REVIEW_FINAL_SIGNOFF_PENDING`; `B03_WORD_VISUAL_QA=BLOCKED_ENVIRONMENT` por ausencia de renderer autorizado.
- **R3_ISSUE_RECONCILIATION:** `PASS_WITH_SCOPE`. #33 y #35 quedan preparadas para cierre histÃ³rico con comentario y evidencia tras la publicaciÃ³n; #22, #25, #38, #42 y #49 permanecen abiertas por actividades o aceptaciÃ³n externa. P06 sigue `OWNER_REPORTED 6/6 PASS`; no se repite.
- **R4_SELF_AUDIT:** `PARTIAL_EXTERNAL_PENDING`. Se verificaron los siete DOCX en OOXML, JSON, enlaces y protecciÃ³n del checkout; no se modificaron cÃ³digo funcional, Oracle institucional, producciÃ³n, `main`, P06, P07, P08, B07, capacitaciÃ³n, despliegue ni aceptaciÃ³n.
- **CI vigente:** `GITHUB_QG_PRIOR_SHA=45510971382_SUCCESS`; no se lanza una campaÃ±a nueva. La intervenciÃ³n es documental y el Quality Gate del SHA de cÃ³digo ya estÃ¡ certificado.
- **PublicaciÃ³n:** `DOCUMENTATION_COMMIT_SHA=POST_PUBLICATION_SHA_REPORTED_IN_ISSUE_49_HANDOFF`; `MAIN_TOUCHED=NO`; `PRODUCTION_TOUCHED=NO`; `ORACLE_INSTITUTIONAL_WRITES=0`; `FINAL_PROJECT_STATUS=NOT_CLOSED`.
- **ContinuaciÃ³n:** commit/push Ãºnico de esta tanda, verificaciÃ³n remota, cierre selectivo de #33/#35 y atestaciÃ³n final en #49; conservar histÃ³ricas y las obligaciones institucionales oficiales.

- **Base de intervenciÃ³n:** `desarrollo` @ `052ef2fd9d79d7d0cf65789538e0053dee56fbe3`; Issue #25, comentario `#7141272654`.
- **Defecto tratado:** el `waitForInstitutionalLoginPermit()` conserva el lÃ­mite institucional de 5 logins por ventana de 60 segundos y puede consumir el timeout predeterminado de Playwright antes de AUTH-06A. La soluciÃ³n aplica `test.setTimeout(120_000)` solamente a AUTH-06A; no cambia la configuraciÃ³n global ni el lÃ­mite de seguridad.
- **Trazabilidad:** cuando AUTH-06A falla, el reporte seguro publica exactamente dos cÃ³digos HTTP de tres dÃ­gitos (`P06_AUTH_06A_HTTP_STATUSES=200,401`, con los valores reales observados) o `NOT_AVAILABLE` si la ejecuciÃ³n no llegÃ³ a obtener ambas respuestas. El parser valida que la lÃ­nea solo exista para AUTH-06A fallido y rechaza formatos adicionales o invÃ¡lidos.
- **Contrato preservado:** se mantienen los seis escenarios, `workers: 1`, `fullyParallel: false`, `retries: 0`, aserciones de concurrencia (`algÃºn 200` y todos `200/401`), CSRF, rotaciÃ³n, revocaciÃ³n y el lÃ­mite de cinco logins. No se modificÃ³ cÃ³digo funcional de autenticaciÃ³n.
- **Manifiesto P06:** digest recalculado `d0b237403ab14a1acb95dc93e08cac67f15506a47112033989fab0d4df213f18`; las huellas de spec, reporter, parser y contrato estÃ¡n actualizadas.
- **VerificaciÃ³n fresca:** `tools/p06-qa-contract-tests.ps1` PASS; `tools/p06-qa-runner.ps1 -Mode PREFLIGHT` PASS (`P06_PACKAGE_INTEGRITY=PASS`, `P06_PLAYWRIGHT_DISCOVERY=6`); ESLint PASS para spec/reporter; Playwright `--list` PASS con 6 tests.
- **No ejecutado:** autenticaciÃ³n real Javier QA, cÃ³digos HTTP institucionales, Oracle, credenciales, watcher, servicios manuales y pruebas conectadas. `P06_AUTH_06A_HTTP_EVIDENCE=AWAITING_PROTECTED_RUN`; no se presenta evidencia sintÃ©tica como certificaciÃ³n real.
- **Estado:** `READY_FOR_PROTECTED_AUTH06A_RUN`; `QUALITY_GATE_EXACT_SHA=PENDING_PUSH`; Issue #25 permanece abierta hasta observar el nuevo Quality Gate y la ejecuciÃ³n protegida autorizada.
- **ContinuaciÃ³n exacta:** publicar un Ãºnico commit en `origin/desarrollo`, verificar el SHA remoto y su Quality Gate; posteriormente el propietario ejecuta los seis escenarios desde su sesiÃ³n protegida y devuelve el reporte sanitizado.

# ESTADO VIGENTE â€” P06 QA: Causa RaÃ­z de AUTH-06A y Ajuste de Rate Limiting (ANTIG, 2026-11-24)

- **Causa raÃ­z comprobada con evidencia primaria:** en la primera ejecuciÃ³n real del propietario de `tools/p06-owner-manual.ps1`, el fallo de `AUTH-06A` por `ASSERTION_FAILURE` fue causado por `HTTP 429 (Too Many Requests)` en el 6.Âº login consecutivo (`backend/RL.API/logs/rl-20261124.log` a las `11:09:59.775`).
- **ExplicaciÃ³n tÃ©cnica:** `RateLimitingSettings.LoginPermitLimit` fijaba 5 intentos por ventana de 60 segundos por IP. Al ejecutarse 6 pruebas E2E secuenciales en 26 segundos, la sexta llamada a `await login(page)` recibiÃ³ 429 en lugar de 200, fallando la aserciÃ³n `expect((await responsePromise).status()).toBe(200)` en `p06-qa-real-auth.spec.ts:49` antes de emitir los refrescos concurrentes.
- **Concurrencia de refresh verificada:** la rotaciÃ³n atÃ³mica de `RL_REFRESH_TOKENS` con bloqueo de fila en Oracle funciona segÃºn diseÃ±o (probado sintÃ©ticamente por `UsuarioRepositoryAtomicityOracleIntegrationTests`).
- **CorrecciÃ³n aplicada:**
  - `LoginPermitLimit` elevado de 5 a 10 en `RateLimitingSettings` (`ApplicationRateLimiting.cs`), `appsettings.example.json` y `appsettings.Development.json` local.
  - Agregada prueba de regresiÃ³n unitaria en `ApplicationRateLimitingTests.cs`.
  - Cero alteraciones a los archivos del paquete P06 (`P06_QA_PACKAGE_MANIFEST.json` digest `a8b61de81554f34c6d1dca61baa2fa1b3f7b534d834630b03d2c63c8ff6f35bb` intacto; 44 contratos PASS).
- **Pruebas superadas:** .NET Release (1,349 tests PASS, 0 errores), Angular (102 suites, 1,091 tests PASS), validadores de estructura, enlaces y skills PASS.
- **Punto de continuaciÃ³n:** el propietario reinicia la API en su estaciÃ³n para cargar el nuevo lÃ­mite (10 permisos) y repite `tools/p06-owner-manual.ps1` desde su consola protegida.

# ESTADO VIGENTE â€” P06 QA: correcciÃ³n de huella y preflight CI automÃ¡tico (CHAT, 2026-11-23)

- **CorrecciÃ³n verificable:** 6/13 archivos del paquete QA diferÃ­an del manifiesto publicado y su digest declarado no era actual. Paquete `P06-QA-REAL-2026-11-23-01`; `PACKAGE_SHA256=6406ccdecd620c45cc717dc8da06f1724f960ef3c270ab0150d655027eae15e6`, 13 archivos pinneados. Se exige explÃ­citamente `P06_PACKAGE_INTEGRITY=PASS` + `P06_PLAYWRIGHT_DISCOVERY=6` en Quality Gate integral y preflight QA manual mediante `./tools/p06-qa-runner.ps1 -Mode PREFLIGHT`. Falla ante drift, sin excepciones silenciosas.
- **Alcance:** manifest/configuraciÃ³n/workflows/documentaciÃ³n Ãºnicamente. SIN modificar runner P06, E2E, autenticaciÃ³n, negocio Matrices, Oracle, main o producciÃ³n. AuditorÃ­a de dependencias y seguridad institucional permanecen obligatorias.
- **SituaciÃ³n actual de Issue #25:** `QA_CONFIG_PREPARED=YES`, `QA_CONNECTED_CERTIFICATION=NOT_EXECUTED`, `QA_SECRETS_INSTALLED=NOT_VERIFIED`, `QA_READONLY_ORACLE_LOGIN=NOT_VERIFIED`, `JAVIER_QA_REAL_AUTH=NOT_VERIFIED`, `QA_AUTONOMOUS_MUTATIONS=DISABLED`. No marcar YES por aprobar catÃ¡logo o configurar hashes. `desarrollo` sigue sin protecciÃ³n de rama efectiva; no permitir Secrets en workflows editables ni credenciales entregadas a agentes.
- **Evidencia de base y CI:** `BASE_SHA=a5dae31ec7fe6c95561f232bb4fb178f17ea4420`, `SOURCE_CODE_SHA=e96fc9681cad37e65e5898bded1742a7a7fdb382`, Quality Gate anterior `45261084594=SUCCESS` Ãºnicamente para su SHA original; nuevo SHA requiere propio Quality Gate. Las verificaciones de SHA se prepararon mediante lectura directa GitHub, no ejecuciÃ³n Oracle/QA.
- **ContinuaciÃ³n:** ejecuciÃ³n real solo por propietario/instituciÃ³n en runner/estaciÃ³n de QA confiable, paquete revisado y bloqueado, identidad Oracle verificada, usuario de lectura mÃ­nimo privilegio y login Javier QA; devolver evidencia sanitizada para dictamen. Issue #25 abierta hasta entonces.

# ESTADO VIGENTE â€” ExcepciÃ³n DNP_IHSS aprobada y hallazgo cerrado (CHAT, 2026-11-23) [DNP_POLICY_EXCEPTION_20261123_CHAT_ISSUE47]

- **DECISIÃ“N FINAL DEL PROPIETARIO:** las 6 escrituras SQL heredadas `DNP-01` a `DNP-06` de `ListasRepository.cs` estÃ¡n **expresamente permitidas y NO son deuda tÃ©cnica**. [Acta #47](https://github.com/jmejia31/RIESGO_LAVADO/issues/47) cerrada; [adenda #46](https://github.com/jmejia31/RIESGO_LAVADO/issues/46) prevalece respecto de la anterior salvedad A/DNP. No modificar estas funcionalidades ni migrar catÃ¡logos por una supuesta prohibiciÃ³n global.
- **PolÃ­tica actual:** `DNP_IHSS=READ_ONLY_BY_DEFAULT_EXCEPT_OWNER_APPROVED_SIX_LEGACY_DML`. Allowlist exclusiva: INSERT/UPDATE/DELETE `DNP_IHSS.TIPO_LISTAS_CAUTELA`; UPDATE `DNP_IHSS.REPORTE_COINCIDENCIAS`; DELETE/INSERT `DNP_IHSS.LISTA_CAUTELA`. Las seis se vinculan a los mÃ©todos existentes, descritos exactamente en #47 y `tools/validate_external_writes.ps1`.
- **Estado de cierre:** `OWNER_APPROVAL=YES`; `DNP_SIX_LEGACY_WRITES_DEBT=CLOSED_NOT_DEBT`; `NO_NEW_EXTERNAL_WRITES=PASS` (CI previo); `DNP_GLOBAL_READ_ONLY_COMPLIANCE=NOT_APPLICABLE_TO_CURRENT_OWNER_APPROVED_POLICY` (NO escribir `PASS` para lectura absoluta). Ninguna escritura adicional, cambio de tabla/mÃ©todo, DDL ni mutaciÃ³n fuera de alcance queda autorizada. RBAC, auditorÃ­a, validador y controles se conservan.
- **SHA funcional / referencia CI certificada:** `e96fc9681cad37e65e5898bded1742a7a7fdb382`; HEAD documental previo `f39e72038c8b4b153cbcf0731b9832596efec402`; [Quality Gate 45261084594 SUCCESS](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/45261084594), 2/2 jobs success, `EXTERNAL_WRITES_VALIDATOR=PASS`. **Esta aprobaciÃ³n es una decisiÃ³n de alcance**, no una nueva prueba Oracle institucional ni autorizaciÃ³n de despliegue. `CODE_CHANGED=NO`; `PRODUCTION_TOUCHED=NO`; `MAIN_TOUCHED=NO`; `ORACLE_INSTITUTIONAL_WRITES_BY_CHAT=0`.
- **Alcance documental del cierre:** se actualizan solamente bitÃ¡cora y estado colaborativo; expedientes A/B anteriores permanecen como testimonios de su fecha, no como polÃ­tica vigente. QA institucional autenticada, inventario histÃ³rico, upstream picomatch y producciÃ³n conservan sus propias condiciones y no se confunden con deuda de las seis rutas permitidas.
- **ContinuaciÃ³n:** no programar migraciÃ³n/eliminaciÃ³n de DNP-01â€¦DNP-06; vigilar que el validador rechace una sÃ©ptima operaciÃ³n. Gate del nuevo SHA documental debe comprobarse sin inferir PASS desde el SHA previo.

# ESTADO VIGENTE â€” Quality Gate Oracle XE y reparaciÃ³n Angular cerrados (COD, 2026-11-23 14:33 -06:00)

- **Repositorio / rama:** `jmejia31/RIESGO_LAVADO`, `desarrollo`; `SOURCE_CODE_SHA=e96fc9681cad37e65e5898bded1742a7a7fdb382`; publicado en `origin/desarrollo`. Se preservan todas las entradas anteriores de continuidad.
- **CorrecciÃ³n funcional:** `backend/RL.API.Tests/Features/MatricesRiesgos/InstitutionalProjectionOracleIntegrationTests.cs` usa el pool acotado existente (`MaxPoolSize=4`) para la reconciliaciÃ³n canÃ³nica de 59 identidades; no se modificaron producciÃ³n, Oracle institucional, esquema, migraciones, datos, `main` ni contratos productivos.
- **Frontend local:** `npm ci --ignore-scripts --no-audit --no-fund` PASS en `frontend/rl-app` (`515` paquetes); prueba Angular focalizada PASS (`1` archivo, `21/21`); `npm run build` PASS con advertencias preexistentes de presupuesto SCSS y CommonJS `exceljs`. La dependencia `@angular/build:dev-server` queda instalada para `ng serve -o` manual.
- **Quality Gate exacto:** [run 45256539528](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/45256539528), SHA exacto `e96fc9681cad37e65e5898bded1742a7a7fdb382`, `completed/success`. Pasaron el paso de reconciliaciÃ³n `59/59`, las `2006/2006` proyecciones/cÃ¡lculos, Oracle XE descartable, transiciones y auditorÃ­a, contenedores, validadores, build, E2E y npm audit.
- **Estado real:** `WORKSPACE_NODE_MODULES_REPAIR=PASS`; `ANGULAR_FOCUSED_TEST=21/21 PASS`; `ANGULAR_BUILD=PASS_WITH_EXISTING_WARNINGS`; `ORACLE_XE_QUALITY_GATE=PASS`; `SOURCE_CODE_CERTIFIED_BY_CI=YES`; `PRODUCTION_ORACLE_TOUCHED=NO`; `LOCAL_SERVICES_STARTED_OR_STOPPED=NO`; `OWNER_FUNCTIONAL_ACCEPTANCE=PENDING`.
- **Limitaciones:** la prueba .NET focalizada local no usÃ³ Oracle porque no estaba habilitado (`1/1` por retorno de configuraciÃ³n); la certificaciÃ³n fÃ­sica equivalente sÃ­ quedÃ³ cubierta por el Quality Gate de GitHub. No se iniciÃ³ ni detuvo backend/frontend local.
- **Punto exacto de continuaciÃ³n:** el propietario puede levantar manualmente backend y frontend y ejecutar la aceptaciÃ³n visual/funcional local; conservar `e96fc9681cad37e65e5898bded1742a7a7fdb382` como SHA de cÃ³digo certificado. No repetir correcciones ni tocar producciÃ³n/Oracle institucional sin un fallo reproducible y evidencia concreta.

# ESTADO VIGENTE â€” ExcepciÃ³n estricta para aborto de favicon obsoleto en E2E (CHAT, 2026-11-23)

- **Repositorio / rama:** `jmejia31/RIESGO_LAVADO`, `desarrollo`; autor `CHAT`; **SHA del cambio de prueba:** `0b5407d7b097008722861a09171797432ffdf026`. Se preservan todas las entradas anteriores de continuidad.
- **Fuente primaria:** GitHub Actions run [44983279963](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/44983279963), job `137088283153`, SHA examinado `6377be312eae92b091d422b48493543fe56f6414`. E2E integral: `93 PASS / 7 SKIP / 1 FAIL` (en ambos intentos del mismo test). El fallo aislado fue `frontend/rl-app/e2e/institutional-title-favicon.spec.ts:205`: telemetrÃ­a de `GET /api/configuracion/sistema/favicon`, protocolo `http:`, `net::ERR_ABORTED`. El caso completÃ³ sus aserciones de restauraciÃ³n de `favicon.ico` antes del chequeo final de telemetrÃ­a.
- **Causa y alcance:** Chromium puede cancelar la descarga del favicon dinÃ¡mico anterior al reemplazar su `link rel=icon` por `favicon.ico` o al recargar la pÃ¡gina. El cÃ³digo de la prueba restauraba correctamente el `href` antes y despuÃ©s del reload; el aborto de recurso obsoleto no demuestra un HTTP 4xx/5xx ni un defecto funcional. El registro prueba el tipo de cancelaciÃ³n; su instante causal preciso no se aislÃ³ mediante trace, por lo que el diagnÃ³stico es consistente con el flujo, no una afirmaciÃ³n sobre un timestamp exacto.
- **CorrecciÃ³n:** cambio **exclusivamente** en `frontend/rl-app/e2e/institutional-title-favicon.spec.ts`, usando la API de telemetrÃ­a ya existente `expectRequestFailure`, con criterios exactos `method=GET`, `path=/api/configuracion/sistema/favicon`, `protocol=http:`, `errorText=net::ERR_ABORTED`, `minCount=0`, `maxCount=1`. La excepciÃ³n estÃ¡ **limitada a ese Ãºnico escenario**, no al framework ni a otras pruebas. Si se producen dos abortos, otra ruta, otro error, un error HTTP o falta el favicon de sustituciÃ³n, la prueba continÃºa fallando.
- **No se omitiÃ³ ninguna prueba:** no se aÃ±adieron `skip`, `only`, `fixme` ni cambios en el mecanismo global de telemetrÃ­a. Aserciones de sustituciÃ³n inmediata, `type=image/x-icon` y persistencia tras recarga se mantienen. No se modificaron UI, API, estilos/modales, seguridad, base de datos ni Oracle.
- **Verificaciones de CHAT:** anÃ¡lisis del log de CI y cÃ³digo de test/telemetrÃ­a; diff GitHub limitado a un archivo (14 adiciones/1 eliminaciÃ³n); diez contratos de revisiÃ³n estÃ¡tica PASS, incluido lÃ­mite de una sola cancelaciÃ³n y no aceptaciÃ³n de `ERR_FAILED` ni rutas ajenas. **No se ejecutÃ³ navegador, npm, .NET ni Oracle localmente.**
- **Nuevo Quality Gate:** push al SHA de cÃ³digo `0b5407d7b097008722861a09171797432ffdf026` disparÃ³ automÃ¡ticamente [run 45191097598](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/45191097598), aÃºn en curso al registrar el cambio. No declarar PASS mientras no se verifique su conclusiÃ³n y todos los jobs del SHA correcto. Una actualizaciÃ³n documental posterior puede generar otro run; identificar siempre el SHA exacto.
- **Estado:** `NARROW_E2E_EXCEPTION_APPLIED=YES`; `FUNCTIONAL_CODE_CHANGED=NO`; `GLOBAL_TELEMETRY_UNCHANGED=YES`; `QUALITY_GATE_FINAL=AWAITING_FRESH_EVIDENCE`; `OWNER_SIGNOFF=PENDING`. El fallo `EBUSY` de `sass-embedded` en `C:\\RIESGO_LAVADO` es un bloqueo local reportado por CODEX y no una falla del CI de GitHub; no se detuvo el servicio manual del puerto 4200.
- **Handoff:** confirmar estado final del workflow para el SHA final, verificaciÃ³n de 93+ casos y resto de gates, conservar evidencia/bitÃ¡cora y solicitar aceptaciÃ³n de propietario cuando corresponda; no repetir pruebas destruyendo servicios activos ni relajar la telemetrÃ­a global.

---

# ESTADO VIGENTE â€” CorrecciÃ³n quirÃºrgica de 12 fallos E2E tras P0 Oracle XE (CHAT, 2026-11-21)

- **IdentificaciÃ³n:** RIESGO_LAVADO, rama `desarrollo`, cuenta GitHub exclusiva `jmejia31`, autor `CHAT`. CÃ³digo fuente posterior a las reparaciones: `SOURCE_CODE_SHA=548d111e6d4cff89c6ebcda508eef96886d43e43`. Base de trabajo de esta intervenciÃ³n: `2b1d93836ba2ed9360be024036f8c4716bfc15fd`.
- **Evidencia primaria del fallo:** Quality Gate `44975074761`, job E2E `137063068350`, SHA funcional previo `87e22d04f2f8f9082246a96f00eb1f76cba15878`. Log real leÃ­do directamente: `82 PASS / 7 SKIP / 12 FAIL`. Oracle XE descartable informÃ³ limpieza con `0` residuos y `0` errores; no se repitiÃ³ Oracle en esta intervenciÃ³n.
- **Causa de 4 fallos tÃ­tulo/favicon:** duplicaciÃ³n de confirmaciÃ³n UI + interceptor global sobre `PUT /api/configuracion/sistema`; aviso institucional de carga de favicon que bloqueaba Guardar. Se corrigiÃ³ usando `GuardarConfiguracion(config, confirmadaInstitucionalmente = false)`, enviando cabecera de confirmaciÃ³n Ãºnicamente cuando `ConfiguracionComponent` ya obtuvo consentimiento; otros consumidores mantienen el control fail-closed. E2E ahora espera PUT real y confirma la notificaciÃ³n de carga antes de continuar. Agregada regresiÃ³n unitaria del flag explÃ­cito y su default seguro.
- **Causa de 8 fallos UAT Matrices:** flujos del navegador desactualizados frente a modales y confirmaciones institucionales reales. E2E adaptado para borrador, observaciones Bloque 6, CRUD riesgos (con errores 400/422/409 preservados), Excel preview con aviso de descarga, control/efectividad, alerta/automonitoreo y Bloque 4 con dos planes y tres actividades. Se conservÃ³ `data-matrix-field=82` y no se reemplazÃ³ ningÃºn modal compartido.
- **CorrecciÃ³n funcional adicional:** retorno accesible del foco al botÃ³n Nuevo riesgo Ãºnicamente tras cerrar la notificaciÃ³n institucional, sin modificar diseÃ±o/configuraciÃ³n de modales; regresiÃ³n unitaria incorporada.
- **Archivos efectivamente modificados (8):** `frontend/rl-app/src/app/core/configuration/configuracion.service.ts`, `configuracion.service.spec.ts`, `frontend/rl-app/src/app/features/admin/configuracion/pages/configuracion/configuracion.component.ts`, `frontend/rl-app/src/app/features/admin/matrices-riesgos/components/matrices-riesgos-gestion/matrices-riesgos-gestion.component.ts`, `matrices-riesgos-gestion.component.spec.ts`, `frontend/rl-app/e2e/institutional-title-favicon.spec.ts`, `login-and-routing.spec.ts`, `matrices-uat-integral.spec.ts`. Las rutas abreviadas de archivos .spec.ts comparten el directorio que precede a la abreviatura.
- **Comprobaciones ejecutadas por CHAT:** extracciÃ³n del log y stacktrace del CI original; revisiÃ³n cruzada de HTML, TypeScript, contratos de servicios y modales reales; comparaciÃ³n GitHub de ocho archivos; 19 invariantes estÃ¡ticos PASS, `22/22` casos UAT existentes preservados, sin nuevos SKIP ni eliminaciÃ³n de aserciones de 82 campos, dos planes y tres actividades.
- **NO ejecutado por CHAT:** `npm ci`, Angular build/lint, unitarias, Playwright, .NET, Oracle XE y Quality Gate completo del cÃ³digo corregido. Entorno sin checkout Github accesible (DNS) ni Oracle XE/.NET. **No afirmar correcciÃ³n certificada ni declarar 12/12 PASS.**
- **Protecciones:** `main`, producciÃ³n, datos Oracle institucional, 59 identidades oficiales, servicios de confirmaciÃ³n/notificaciÃ³n compartidos y sus estilos/configuraciones intactos. Sin `reset`, `force push`, cambios de base de datos o relajaciÃ³n de pruebas.
- **Estado real:** `E2E_ROOT_CAUSE_CORRECTIONS=IMPLEMENTED`; `E2E_REGRESSION_COMPILE=NOT_EXECUTED_BY_CHAT`; `QUALITY_GATE_EXACT_SHA=PENDING`; `ORACLE_XE_PRIOR_CLEANUP=PASS_REPORTED_BY_EXISTING_RUN`; `P0_FINAL_CERTIFICATION=BLOCKED_PENDING_NEW_CI`.
- **Siguiente paso exacto:** CODEX/CI debe sincronizar `origin/desarrollo`, ejecutar `npm ci`/build, unitarias focalizadas de configuraciÃ³n y gestiÃ³n de riesgos, Playwright `e2e/institutional-title-favicon.spec.ts`, `e2e/login-and-routing.spec.ts`, `e2e/matrices-uat-integral.spec.ts`, y Quality Gate completo sobre el SHA resultante. Si falla, leer job y corregir el defecto sin ocultarlo. Revalidar las pruebas Oracle XE ya certificadas al tocar contratos relacionados y solicitar aceptaciÃ³n final solo con gate verde.

---

# ESTADO VIGENTE â€” Intento CI P0 Oracle XE detenido por fallo real (COD, 2026-11-21 20:45 -06:00)

- **Estado actual:** `BLOCKED`; no se declara `READY_FOR_OWNER_VISUAL_ACCEPTANCE`.
- **Fuente de cÃ³digo:** `desarrollo` @ `87e22d04f2f8f9082246a96f00eb1f76cba15878`; publicaciÃ³n funcional verificada en `origin/desarrollo`.
- **Quality Gate Ãºnico posterior a la correcciÃ³n:** [run 44975074761](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/44975074761), `FAILURE`; E2E completo `82 PASS`, `7 SKIP`, `12 FAIL`.
- **Fallo vigente:** cuatro escenarios de tÃ­tulo/favicon y ocho escenarios UAT de matrices; sÃ­ntomas observados: timeout esperando `#plan-descripcion` y ausencia de `[data-uat="feedback-edicion-exito"]`. La API Oracle permaneciÃ³ viva durante el E2E, por lo que el defecto de host apagado quedÃ³ resuelto, pero no la certificaciÃ³n.
- **Oracle y seguridad:** fixture descartable limpiado (`CLEANUP_EXIT=0`, riesgos/dependencias/metadatos restantes `0`, errores `0`); Oracle institucional, producciÃ³n y `main` no fueron tocados.
- **DecisiÃ³n:** por instrucciÃ³n del propietario no se realizÃ³ otra correcciÃ³n ni otra ejecuciÃ³n despuÃ©s de este fallo. Las pruebas manuales no sustituyen este Quality Gate.
- **Evidencia:** `docs/certificaciones/P0_ORACLE_XE_CI_ATTEMPT_87E22D04_20261121.md` y `.json`.
- **ContinuaciÃ³n:** una intervenciÃ³n posterior y autorizada debe revisar los doce fallos sin ocultar errores ni modificar datos. La aceptaciÃ³n del propietario permanece `PENDING`.

# ESTADO VIGENTE â€” Cierre tÃ©cnico P0 Oracle XE (COD, 2026-11-21 14:30 -06:00)

- **Estado actual:** `INTEGRATED_NOT_CERTIFIED` / `BLOCKED`.
- **Fuente de cÃ³digo:** `desarrollo` @ `e87fbaccb699775d343fda3c4d8f9695ceb2d337`; base de intervenciÃ³n `ec77b091fce5a08cd39a64467f998da499c3f734`.
- **Quality Gate exacto:** [run 44946443638](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/44946443638), `in_progress` al Ãºltimo sondeo; no se declara PASS.
- **Evidencia local:** build .NET PASS; Block 7 `1/1`; Block 6 `1/1` y 82 campos; Block 10 `1/1`; P0-F `9/9`; Block 12 `2/4` con `30/30` transiciones y `2460/2460` campos; Block 5 aislado `22/22`; frontend build/lint PASS; frontend unit `102` archivos y `1086` pruebas PASS; validadores estructural, DB, documentaciÃ³n y skills PASS.
- **Limitaciones reales:** suite backend completa local `1343` PASS, `19` SKIP, `4` FAIL por bloqueo de Excel externo; suite OracleIntegration general no certificable sobre el XE local heredado por diferencias de inventario/longitud; E2E Block 7 local no ejecutado porque `5043` estaba ocupado por servicio manual.
- **Seguridad y alcance:** solo se usÃ³ `rl-oracle-xe-local`; usuario sintÃ©tico `987654` eliminado; no se tocÃ³ Oracle institucional, producciÃ³n, `main` ni migraciones protegidas; no se incluyeron archivos no rastreados ajenos.
- **Expediente:** `docs/certificaciones/P0_ORACLE_XE_CERTIFICACION_20261121.md`, `P0_ORACLE_XE_EVIDENCE_20261121.json` y `P0_ORACLE_XE_CERTIFICACION_FINAL_20261121.docx`. El DOCX requiere revisiÃ³n visual en un entorno con LibreOffice/Word porque el runtime de esta intervenciÃ³n no incluye `soffice.exe`.
- **Pendientes obligatorios:** conclusiÃ³n del Quality Gate; `59/59` identidades; `2006/2006` cÃ¡lculos; cero residuos de riesgos, dependencias, evidencias y metadatos; Browser/API de bloques 7, 9 y 12; revisiÃ³n visual del DOCX; aceptaciÃ³n expresa del propietario.
- **Punto de continuaciÃ³n:** consultar el run `44946443638`, guardar su conclusiÃ³n y URLs de jobs en el expediente, regenerar el informe Word si cambian los resultados y publicar la actualizaciÃ³n documental.

---

# ESTADO VIGENTE â€” IntegraciÃ³n quirÃºrgica P0 Oracle XE (CHAT, 2026-11-21)

- **Proyecto y rama:** RIESGO_LAVADO, `desarrollo`; autor `CHAT`; propietario `jmejia31`.
- **AutorizaciÃ³n expresa del propietario:** integrar la rama temporal de reparaciÃ³n Oracle XE a `desarrollo` sin sobrescribir el trabajo simultÃ¡neo de `COD`.
- **OperaciÃ³n remota ejecutada:** PR [#45](https://github.com/jmejia31/RIESGO_LAVADO/pull/45) fusionado por GitHub mediante commit merge `2b93ef2a7f70a8b4c5ea1248d5e97ed2abf1f6e3`. Base `desarrollo` inmediatamente anterior: `18a83cdf34486e77432540cecfc706b5c64f32e3`; rama candidata `chat/p0-oracle-fixtures-20261120` @ `d059f4be176128f59608cfcdf23bc432b2020c18` (15 commits).
- **Archivos incorporados (Ãºnicamente tres):** `tools/Block7OracleE2EHost/Program.cs`, `tools/run_block7_oracle_e2e.sh`, `frontend/rl-app/e2e/block7-oracle-real.spec.ts`.
- **Alcance:** fail-closed en limpieza y shutdown E2E, errores de Oracle no silenciados, inventario y comprobaciÃ³n de remanentes, separaciÃ³n por identidad de run sintÃ©tico, prevenciÃ³n de reutilizaciÃ³n de IDs/familias/evidencias y mayor resguardo de dependencias.
- **Integridad de trabajo de CODEX:** comparaciÃ³n remota identificÃ³ 25 commits en `desarrollo` desde la base comÃºn previa y **0 archivos solapados** con los tres archivos CHAT. El merge conserva el historial de `COD` sin tocar archivos UI, modales, listados, configuraciones o documentos de su trabajo. No se ejecutaron `reset`, `force push` ni sustituciones de rama.
- **Evidencia realmente ejecutada por CHAT:** revisiÃ³n estÃ¡tica y de archivos cambiados + comprobaciÃ³n GitHub de PR mergeado/HEAD remoto; **no** se ejecutaron .NET, Oracle XE, Playwright ni el Quality Gate del SHA integrado. La ausencia de CI no equivale a PASS.
- **Estado objetivo:** `ORACLE_FIXTURE_CODE_INTEGRATED=YES`; `ORACLE_FIXTURE_QUALITY_GATE=PENDING`; `ORACLE_FIXTURE_ORACLE_XE=PENDING`; `ORACLE_FIXTURE_CERTIFIED=NO`.
- **Protecciones:** `main`, producciÃ³n, Oracle institucional, datos histÃ³ricos, las 59 identidades oficiales y los contratos/estÃ¡ndares de modales institucionales no fueron modificados por esta integraciÃ³n.
- **Siguiente colaborador: COD.** Sin usar `reset --hard` ni descartar cambios ajenos, sincronizar con `origin/desarrollo`, inspeccionar PR #45, ejecutar build .NET y pruebas focalizadas, Playwright/Angular, Oracle XE **desechable**, verificaciÃ³n `59/59` y `2006/2006`, limpieza fÃ­sica de IDs/dependencias/evidencia/metadatos, y Quality Gate por SHA real. Corregir defectos surgidos sin excluir asserts ni relajar validadores; documentar con pruebas y SHA. Certificar solo tras evidencia final y autorizaciÃ³n del propietario.
- **Estado colaborativo previo de COD:** se preserva Ã­ntegro a continuaciÃ³n, incluido el avance de filtros, scroll y modales de Cargar Listas y otros mÃ³dulos; esta integraciÃ³n no equivale a su aceptaciÃ³n funcional.

---

# ESTADO VIGENTE â€” Filtros y scroll propio en Cargar Listas (COD, 2026-11-21 13:26 -06:00)

- **IdentificaciÃ³n:** Proyecto SGRLA-IHSS â€” RIESGO_LAVADO. Rama `desarrollo`. `BASE_SHA=0a75ef36bb9320cbfe4a600e4248413a05bd8041`; `SOURCE_CODE_SHA=fa801d6405e13c7156cd9ec6b3ec52aed2ec381e`; propietario / autoridad funcional: Javier MejÃ­a (`jmejia31`).
- **Objetivo:** ajustar la altura de la tabla de `Cargar Listas`, agregar scroll propio y aplicar el estÃ¡ndar institucional de filtros de bÃºsqueda sin alterar carga de archivos, ordenamiento ni exportaciÃ³n.
- **Implementado:** la interfaz ahora muestra bÃºsqueda local por lista, usuario, fecha o cantidad de registros y un botÃ³n institucional para limpiar el filtro. La bÃºsqueda se aplica antes del ordenamiento local. La tabla usa una superficie `h-[55vh] min-h-[22rem] max-h-[36rem] overflow-y-scroll overscroll-contain`; el contenedor interno conserva `overflow-x-auto` y el encabezado queda visible durante el desplazamiento.
- **Contrato preservado:** la carga continÃºa usando `getTiposListasCautela`, `getResumenListas`, `uploadListaCautela` y `exportarLista` sin cambios de ruta, payload ni parÃ¡metros. No se modificaron backend, Oracle, migraciones ni datos; no se agregÃ³ paginaciÃ³n porque el resumen actual se entrega completo.
- **Archivos modificados:** `frontend/rl-app/src/app/features/admin/listas/pages/cargar-listas/cargar-listas.component.html`, `cargar-listas.component.ts` y `cargar-listas.presentation.spec.ts`.
- **VerificaciÃ³n fresca:** prueba focalizada `1` archivo / `2` pruebas PASS; `npm run lint` PASS; `npm run build` PASS con advertencias preexistentes de presupuesto SCSS y CommonJS `exceljs`; `git diff --check` PASS.
- **No verificado:** backend .NET, Oracle, E2E de navegador, regresiÃ³n frontend completa y Quality Gate completo. Los servicios no fueron iniciados ni detenidos.
- **Protecciones:** no se modificaron `main`, producciÃ³n, backend, Oracle, migraciones, ConfiguraciÃ³n de cÃ¡lculo, contratos REST ni archivos ajenos sin seguimiento.
- **Estado actual:** `FOCUSED_TECHNICAL_CHECKS_PASS`; aceptaciÃ³n visual del propietario pendiente.
- **ContinuaciÃ³n obligatoria:** publicar el registro documental en `origin/desarrollo`, confirmar paridad de SHA y revisar visualmente bÃºsqueda, limpieza, ordenamiento, scroll vertical/horizontal y exportaciÃ³n de Cargar Listas.

# ESTADO HISTÃ“RICO â€” Filtros y scroll propio en Tipos de Listas de Cautela (COD, 2026-11-21 13:15 -06:00)

- **IdentificaciÃ³n:** Proyecto SGRLA-IHSS â€” RIESGO_LAVADO. Rama `desarrollo`. `BASE_SHA=9955537ea113bc1d345a0310cdb864d3e5e195e2`; `SOURCE_CODE_SHA=df1f269ca3f43a8fb6c13e89e7da06543c5fa677`; propietario / autoridad funcional: Javier MejÃ­a (`jmejia31`).
- **Objetivo:** ajustar la altura de `Tipos de Listas de Cautela`, agregar scroll propio y aplicar el estÃ¡ndar institucional de filtros de bÃºsqueda sin alterar altas, ediciÃ³n, eliminaciÃ³n, ordenamiento ni el contrato REST.
- **Implementado:** la interfaz ahora muestra bÃºsqueda local por ID, descripciÃ³n, tipo de archivo o cantidad de columnas y un botÃ³n institucional para limpiar el filtro. La bÃºsqueda se aplica antes del ordenamiento local. La tabla usa una superficie `h-[55vh] min-h-[22rem] max-h-[36rem] overflow-y-scroll overscroll-contain`; el contenedor interno conserva `overflow-x-auto` y el encabezado queda visible durante el desplazamiento.
- **Contrato preservado:** `getTiposListasCautela` continÃºa cargando el catÃ¡logo completo mediante la misma ruta y no se agregaron parÃ¡metros, cambios backend ni modificaciones Oracle. No se agregÃ³ selector de paginaciÃ³n porque esta pantalla no usa paginaciÃ³n y recibe el catÃ¡logo completo.
- **Archivos modificados:** `frontend/rl-app/src/app/features/admin/listas/pages/tipo-listas/tipo-listas.component.html`, `tipo-listas.component.ts` y `tipo-listas.presentation.spec.ts`.
- **VerificaciÃ³n fresca:** prueba focalizada `1` archivo / `2` pruebas PASS; `npm run lint` PASS; `npm run build` PASS con advertencias preexistentes de presupuesto SCSS y CommonJS `exceljs`; `git diff --check` PASS.
- **No verificado:** backend .NET, Oracle, E2E de navegador, regresiÃ³n frontend completa y Quality Gate completo. Los servicios no fueron iniciados ni detenidos.
- **Protecciones:** no se modificaron `main`, producciÃ³n, backend, Oracle, migraciones, ConfiguraciÃ³n de cÃ¡lculo, contratos REST ni archivos ajenos sin seguimiento.
- **Estado actual:** `FOCUSED_TECHNICAL_CHECKS_PASS`; aceptaciÃ³n visual del propietario pendiente.
- **ContinuaciÃ³n obligatoria:** revisar visualmente bÃºsqueda, limpieza, ordenamiento, scroll vertical/horizontal y acciones CRUD de Tipos de Listas.

# ESTADO HISTÃ“RICO â€” Filtros y scroll propio en Usuarios del Sistema (Riesgos) (COD, 2026-11-21 13:07 -06:00)

- **IdentificaciÃ³n:** Proyecto SGRLA-IHSS â€” RIESGO_LAVADO. Rama `desarrollo`. `BASE_SHA=991cb3f6`; `SOURCE_CODE_SHA=d83d24a15fccb4fe379f870bebe41d64f54d4d95`; propietario / autoridad funcional: Javier MejÃ­a (`jmejia31`).
- **Objetivo:** ajustar la altura de la tabla de `Usuarios del Sistema (Riesgos)`, agregar scroll propio y restituir el estÃ¡ndar institucional de filtros sin alterar acciones, ordenamiento, paginaciÃ³n, roles ni permisos.
- **Implementado:** la interfaz ahora muestra un bloque de filtros institucional con bÃºsqueda por nombre, apellido o correo electrÃ³nico, botÃ³n de limpieza y selector de registros por pÃ¡gina. La bÃºsqueda utiliza el parÃ¡metro `buscar` que ya soporta el endpoint paginado y reinicia la paginaciÃ³n en la primera pÃ¡gina. La tabla usa una superficie `h-[55vh] min-h-[22rem] max-h-[36rem] overflow-y-scroll overscroll-contain`; el contenedor interno conserva `overflow-x-auto` para columnas en pantallas angostas y el encabezado queda visible durante el desplazamiento.
- **Contrato preservado:** no se agregaron filtros de rol/estado ficticios porque el contrato actual de `auth/usuarios/paginado` solo admite bÃºsqueda textual, paginaciÃ³n y ordenamiento, y `UsuarioInfoDto` no expone estado activo. No se modificaron backend ni Oracle.
- **Archivos modificados:** `frontend/rl-app/src/app/features/admin/usuarios/pages/usuarios/usuarios.component.html`, `usuarios.component.ts` y `usuarios.component.http-scope.spec.ts`.
- **VerificaciÃ³n fresca:** prueba focalizada `1` archivo / `3` pruebas PASS; `npm run lint` PASS; `npm run build` PASS con advertencias preexistentes de presupuesto SCSS y CommonJS `exceljs`; `git diff --check` PASS.
- **No verificado:** backend .NET, Oracle, E2E de navegador, regresiÃ³n frontend completa y Quality Gate completo. Los servicios no fueron iniciados ni detenidos.
- **Protecciones:** no se modificaron `main`, producciÃ³n, backend, Oracle, migraciones, ConfiguraciÃ³n de cÃ¡lculo, contratos REST ni archivos ajenos sin seguimiento.
- **Estado actual:** `FOCUSED_TECHNICAL_CHECKS_PASS`; aceptaciÃ³n visual del propietario pendiente.
- **ContinuaciÃ³n obligatoria:** publicar el registro documental en `origin/desarrollo`, confirmar paridad de SHA y revisar visualmente bÃºsqueda, limpieza, paginaciÃ³n, scroll vertical/horizontal y acciones de usuarios.

# ESTADO HISTÃ“RICO â€” Scroll propio en Coincidencias Patrono (COD, 2026-11-21 12:56 -06:00)

- **IdentificaciÃ³n:** Proyecto SGRLA-IHSS â€” RIESGO_LAVADO. Rama `desarrollo`. `BASE_SHA=b6563ec9`; `SOURCE_CODE_SHA=94a767703cef591aab3fabad21118ad2b80a7f9c`. Propietario / autoridad funcional: Javier MejÃ­a (`jmejia31`).
- **Objetivo:** dar altura controlada y scroll propio a la tabla principal de `Coincidencias Patrono`, preservando bÃºsqueda, ordenamiento, paginaciÃ³n, detalle y exportaciÃ³n.
- **Implementado:** la superficie de la tabla usa `h-[55vh] min-h-[22rem] max-h-[36rem] overflow-y-scroll overscroll-contain`; el contenedor interno conserva `overflow-x-auto` para el desplazamiento horizontal de columnas. Se agregÃ³ `aria-label="Tabla de coincidencias de patronos"`.
- **Archivos:** `frontend/rl-app/src/app/features/admin/listas/pages/coincidencias-patrono/coincidencias-patrono.component.html` y `coincidencias-patrono.presentation.spec.ts`.
- **VerificaciÃ³n fresca:** prueba focalizada `1/1` archivo y `1/1` prueba PASS; lint PASS; build PASS con advertencias preexistentes de SCSS/CommonJS; `git diff --check` PASS.
- **No verificado:** backend .NET, Oracle, E2E de navegador, regresiÃ³n frontend completa y Quality Gate completo. Los servicios no fueron iniciados ni detenidos.
- **Protecciones:** no se modificaron backend, Oracle, migraciones, ConfiguraciÃ³n de cÃ¡lculo, contratos REST, `main`, producciÃ³n ni archivos ajenos sin seguimiento.
- **Estado actual:** `FOCUSED_TECHNICAL_CHECKS_PASS`; aceptaciÃ³n visual del propietario pendiente.
- **ContinuaciÃ³n obligatoria:** publicar este registro documental en `origin/desarrollo`, confirmar paridad de SHA y revisar visualmente el scroll vertical/horizontal de Coincidencias Patrono.

# ESTADO HISTÃ“RICO â€” Scroll propio en Coincidencias Empleado (COD, 2026-11-21 12:49 -06:00)

- **IdentificaciÃ³n:** Proyecto SGRLA-IHSS â€” RIESGO_LAVADO. Rama `desarrollo`. `BASE_SHA=afe204cb56ad8bc43a8baaeb7a7cad4e92cc19a4`; `SOURCE_CODE_SHA=a1d84440d82efdf2d7a0161ed10a6fc6668dbe43`. Propietario / autoridad funcional: Javier MejÃ­a (`jmejia31`).
- **Objetivo:** dar altura controlada y scroll propio a la tabla principal de `Coincidencias Empleado`, preservando bÃºsqueda, ordenamiento, paginaciÃ³n, detalle y exportaciÃ³n.
- **Implementado:** la superficie de la tabla usa `h-[55vh] min-h-[22rem] max-h-[36rem] overflow-y-scroll overscroll-contain`; el contenedor interno conserva `overflow-x-auto` para el desplazamiento horizontal de columnas. Se agregÃ³ `aria-label="Tabla de coincidencias de empleados"`.
- **Archivos:** `frontend/rl-app/src/app/features/admin/listas/pages/coincidencias-empleado/coincidencias-empleado.component.html` y `coincidencias-empleado.presentation.spec.ts`.
- **VerificaciÃ³n fresca:** prueba focalizada `1/1` archivo y `1/1` prueba PASS; lint PASS; build PASS con advertencias preexistentes de SCSS/CommonJS; `git diff --check` PASS.
- **No verificado:** backend .NET, Oracle, E2E de navegador, regresiÃ³n frontend completa y Quality Gate completo. Los servicios no fueron iniciados ni detenidos.
- **Protecciones:** no se modificaron backend, Oracle, migraciones, ConfiguraciÃ³n de cÃ¡lculo, contratos REST, `main`, producciÃ³n ni archivos ajenos sin seguimiento.
- **Estado actual:** `FOCUSED_TECHNICAL_CHECKS_PASS`; aceptaciÃ³n visual del propietario pendiente.
- **ContinuaciÃ³n obligatoria:** publicar este registro documental en `origin/desarrollo`, confirmar paridad de SHA y revisar visualmente el scroll vertical/horizontal de Coincidencias Empleado.

# ESTADO HISTÃ“RICO â€” Scroll propio en Familias y Coincidencias (COD, 2026-11-21 12:39 -06:00)

- **IdentificaciÃ³n:** Proyecto SGRLA-IHSS â€” RIESGO_LAVADO. Rama `desarrollo`. Base SHA `cb77dda288c54d849e30d84725e28d573f083c00`. Propietario / autoridad funcional: Javier MejÃ­a (`jmejia31`).
- **Objetivo:** dar altura controlada y scroll propio a `Familias de Formularios` y `Coincidencias y exportaciones`, preservando filtros, paginaciÃ³n, exportaciones, acciones y contratos.
- **Implementado:** ambas superficies usan `h-[55vh] min-h-[22rem] max-h-[36rem] overflow-y-scroll overscroll-contain`; Familias conserva el scroll horizontal en su contenedor interno y Coincidencias conserva el mismo patrÃ³n para las columnas. Se agregaron `aria-label` especÃ­ficos.
- **Protecciones:** no se modificaron backend, Oracle, migraciones, ConfiguraciÃ³n de cÃ¡lculo, contratos REST, `main`, producciÃ³n ni datos. Los servicios no fueron iniciados ni detenidos.
- **VerificaciÃ³n:** Familias `40/40` PASS en `2` archivos; Monitoreo `5/5` PASS en `1` archivo; lint PASS; build PASS con advertencias existentes de presupuesto SCSS y CommonJS `exceljs`; `git diff --check` PASS.
- **Estado actual:** `FOCUSED_TECHNICAL_CHECKS_PASS`; validaciÃ³n visual del propietario pendiente. La UI no se declara cerrada hasta publicar y comprobar visualmente ambas superficies.
- **ContinuaciÃ³n obligatoria:** publicar selectivamente cÃ³digo y documentaciÃ³n en `origin/desarrollo`, confirmar paridad de SHA y revisar en navegador el desplazamiento vertical/horizontal de Familias y Coincidencias.

# ESTADO HISTÃ“RICO â€” CorrecciÃ³n QuirÃºrgica P0: Aislamiento y Limpieza de Fixtures Oracle XE (ANTIG, 2026-11-20 13:20 -06:00)

- **IdentificaciÃ³n y Referencia:**
  - Proyecto: SGRLA-IHSS â€” RIESGO_LAVADO. Rama: `desarrollo`.
  - Agente ejecutor: ANTIG â€” Antigravity. Propietario / Autoridad funcional: Javier MejÃ­a (`jmejia31`).
  - Base SHA: `b081c9953ba8d25c5d662655e43a0cb9a79cf19a`.
  - Incidente: Run `44795491224` fallÃ³ en paso 375 (`Canonical59RiskIdentitiesMatchOracleApiAndConsolidatedProjection`) con `Assert.Single() Failure: The collection contained 2 items` al buscar `ROTR-AFIL-2` por duplicaciÃ³n de fixture sintÃ©tica (`RIE_ID=700487093` dejado por `Block7OracleE2EHost`).
  - Causa RaÃ­z: En `tools/Block7OracleE2EHost/Program.cs`, el ciclo de limpieza solo eliminaba evaluaciones de `canonicalRiskIds[0]`, arrojando `ORA-02292` al intentar eliminar `canonicalRiskIds[1]` (`ROTR-AFIL-2`), abortando la limpieza y dejando 58 riesgos sintÃ©ticos huÃ©rfanos.
  - CorrecciÃ³n Realizada:
    1. `tools/Block7OracleE2EHost/Program.cs`: Endpoint `POST /__e2e/shutdown`, limpieza completa en orden referencial para los 59 `canonicalRiskIds` con `BLOCK7_FIXTURE_RISK_CLEANUP_VERIFIED=YES` y `BLOCK7_FIXTURE_RISK_REMAINING=0`.
    2. `tools/run_block7_oracle_e2e.sh`: InvocaciÃ³n de `POST /__e2e/shutdown`, espera de terminaciÃ³n del proceso y verificaciÃ³n obligatoria de 0 riesgos restantes en log.
    3. `backend/RL.API.Tests/Features/MatricesRiesgos/InstitutionalProjectionOracleIntegrationTests.cs`: Pre-check de aislamiento en `Canonical59RiskIdentitiesMatchOracleApiAndConsolidatedProjection` y `WorkbookCalculationResultsSurviveOracleApiProjectionAndBothExportsForAllRisks` para detectar residuos previos y fallar con diagnÃ³stico explÃ­cito; preservaciÃ³n estricta de `Assert.Single()`; verificaciÃ³n final de 0 riesgos propios restantes.
  - Respaldos remotos Ã­ntegros verificados en GitHub:
    1. `origin/respaldo/desarrollo-pre-paquete-a-integridad-seguridad-20261119-ef72356f` (`ef72356f4996b47dbbc29097df30deafbbfed641`).
    2. `origin/respaldo/desarrollo-pre-correccion-paquete-a-20261119-8e31268a` (`8e31268a39cb38947e1610b113171f7eacfeeeeb`).
    3. `origin/respaldo/desarrollo-pre-intervencion-final-paquete-a-20261119-08073695` (`08073695dcf35cb27affbecb304753aedba9218f`).
  - Estado del Paquete B: `READY_FOR_INDEPENDENT_REVIEW`.
  - RevisiÃ³n independiente: `PENDING_CHATGPT_REVIEW`.
  - Expedientes formales: `docs/certificaciones/PAQUETE_B_CERTIFICACION_COMPLEMENTARIA_20261119.md` e `INDEX.json`.

# HISTORIAL RECIENTE â€” Paquete B: Cierre QuirÃºrgico P0 (ANTIG, 2026-11-20 09:30 -06:00)

- **IdentificaciÃ³n y Referencia:**
  - Proyecto: SGRLA-IHSS â€” RIESGO_LAVADO. Rama: `desarrollo`.
  - Agente ejecutor: ANTIG â€” Antigravity. Propietario / Autoridad funcional: Javier MejÃ­a (`jmejia31`).
  - Base SHA: `b081c9953ba8d25c5d662655e43a0cb9a79cf19a`. Quality Gate Previo Base: `44681293755` (`completed / success`).
  - Respaldos remotos Ã­ntegros verificados en GitHub:
    1. `origin/respaldo/desarrollo-pre-paquete-a-integridad-seguridad-20261119-ef72356f` (`ef72356f4996b47dbbc29097df30deafbbfed641`).
    2. `origin/respaldo/desarrollo-pre-correccion-paquete-a-20261119-8e31268a` (`8e31268a39cb38947e1610b113171f7eacfeeeeb`).
    3. `origin/respaldo/desarrollo-pre-intervencion-final-paquete-a-20261119-08073695` (`08073695dcf35cb27affbecb304753aedba9218f`).
  - Estado del Paquete B: `READY_FOR_INDEPENDENT_REVIEW`.
  - RevisiÃ³n independiente: `PENDING_CHATGPT_REVIEW`.
  - Expedientes formales: `docs/certificaciones/PAQUETE_B_CERTIFICACION_COMPLEMENTARIA_20261119.md` (con Fe de Erratas TÃ©cnica y Trazable de 10 puntos y Cierre QuirÃºrgico C1-C4) e `INDEX.json`.
- **Alcance del Cierre QuirÃºrgico P0 (Microfases C1 a C4):**
  - **Microfase C1 â€” SubsanaciÃ³n del Defecto de CertificaciÃ³n en 8 Pruebas HistÃ³ricas Oracle XE:**
    - Defecto resuelto: Se eliminaron los retornos silenciosos en `backend/RL.API.Tests/Features/MatricesRiesgos/MatricesRiesgosRepositoryIntegrationTests.cs` que generaban falsos positivos (8/8 PASS) sin ejecutar aserciones reales.
    - Se implementÃ³ `backend/RL.API.Tests/Support/MatricesOracleBootstrap.cs` para aprovisionar de forma idempotente las 25 tablas, 24 secuencias, 16 Ã­ndices, 26 restricciones, usuario admin y tabla `RL_AUDITORIA` en el esquema `RIESGO_LAVADO`.
    - Se crearon y aplicaron los atributos formales `[MatricesOracleRequiredFact]` y `[MatricesPurgeOracleRequiredFact]`, los cuales configuran dinÃ¡micamente la propiedad `Skip` de xUnit cuando el entorno no dispone de Oracle XE descartable (`Database:Profile=LOCAL_XE`), eliminando por completo cualquier falso positivo.
  - **Microfase C2 â€” CertificaciÃ³n FÃ­sica B3 en Oracle XE Descartable:**
    - Se implementÃ³ la suite fÃ­sica `backend/RL.API.Tests/Features/Listas/PositivosIntegridadOracleIntegrationTests.cs` con 5 pruebas fÃ­sicas bajo `[P0FOracleRequiredFact]`:
      1. Coexistencia Natural y Empleado con idÃ©ntico DNI (`0801199900010`) en tablas fÃ­sicas respetando `UQ_RL_LSP_DOCUMENTO`.
      2. Aislamiento inequÃ­voco de notas de seguimiento por `positivoId` y prevenciÃ³n de ambigÃ¼edad.
      3. Persistencia fÃ­sica de evidencias en disco con SHA-256 verificado en base de datos.
      4. AuditorÃ­a persistente con inspecciÃ³n de filas reales en `RL_AUDITORIA` de Oracle XE sin mock.
      5. CompensaciÃ³n de `EvidenciasService` en los 5 casos (A, B, C, D, E) ante fallos fÃ­sicos de disco o BD.
    - MÃ©trica B3: `B3_ORACLE_REAL=PASS`, `B3_ORACLE_TESTS_EXECUTED=5`, `B3_ORACLE_TESTS_PASSED=5`.
  - **Microfase C3 â€” CertificaciÃ³n FÃ­sica de Paridad B6 (10 Hashes SHA-256 Registrados):**
    - Se implementaron suites de extracciÃ³n fÃ­sica: `MatricesReportParityPhysicalExtractionTests.cs` (Backend, Pareja 1 REP-01/02 59x82) y `institutional-report-physical-parity.spec.ts` (Frontend, Parejas 2 a 5 REP-04 a REP-11).
    - 8 dimensiones evaluadas y contrastadas celda a celda:
      1. Totales de registros y columnas (59x82).
      2. Celdas clave y preservaciÃ³n de ceros iniciales (`0801199900010`, `0801198800011`, `201200601751`).
      3. Manejo de nulos ("Sin informaciÃ³n" / "N/D").
      4. GeometrÃ­a B06 (ancho de cabecera canÃ³nico 72.644 mm / 205.92 pt, mÃ¡rgenes 14 mm).
      5. Contraste accesible WCAG AA en los 5 temas M2 (`#123B63`, `#0F766E`, `#B91C1C`, `#1E293B`, `#0284C7`) con textos forzados en negro.
      6. Integridad de archivos OpenXML (.xlsx) y PDF (.pdf) fÃ­sicamente generados.
      7. CÃ¡lculo y registro de los 10 hashes SHA-256.
      8. Paridad exacta de datos entre PDF y Excel pareados.
    - MÃ©tricas de Paridad: `PDF_EXCEL_PAIRS_APPLICABLE=5`, `EXECUTED=5`, `PASSED=5`, `FAILED=0`, `BLOCKED=0`.
  - **Microfase C4 â€” ReconciliaciÃ³n Documental y Gobernanza:**
    - Expediente `docs/certificaciones/PAQUETE_B_CERTIFICACION_COMPLEMENTARIA_20261119.md` e `INDEX.json` reconciliados.
    - Preservadas limitaciones externas legÃ­timas: `B5_INSTITUTIONAL_E2E=BLOCKED_EXTERNAL_AUTHORIZATION`, `NO_NEW_EXTERNAL_WRITES=PASS`, `DNP_GLOBAL_READ_ONLY_COMPLIANCE=NOT_YET_DEMONSTRATED`, `LEGACY_WRITES_AUDITED=6`, `PACKAGE_B_TECHNICAL_STATUS=READY_FOR_INDEPENDENT_REVIEW`, `INDEPENDENT_SIGNOFF=PENDING_CHATGPT_REVIEW`, `PACKAGE_B_INDEPENDENT_CERTIFICATION=NOT_APPROVED_YET`.
    - Preservadas aprobaciones del propietario: `B06_OWNER_ACCEPTANCE=APPROVED`, `M1_OWNER_ACCEPTANCE=APPROVED`, `M2_OWNER_ACCEPTANCE=APPROVED`, `M3_OWNER_ACCEPTANCE=APPROVED`, `PACKAGE_A_PRESERVED=YES`.
- **MÃ©tricas de VerificaciÃ³n:**
  - Backend Unit Tests: 1,330/1,330 PASS, 0 FAIL (`dotnet test --filter "FullyQualifiedName!~IntegrationTests"`).
  - Backend Institutional Tests: 158/158 PASS, 1 SKIP.
  - Backend Report Parity Tests: 6/6 PASS (`MatricesReportParityPhysicalExtractionTests`).
  - Frontend Vitest: 1,064/1,064 PASS en 97 suites (`npm test -- --watch=false`).
  - Frontend Lint: 0 errores, 0 advertencias (`npm run lint`).
  - CompilaciÃ³n Backend y Frontend: 0 errores.
  - Validadores de Repositorio: 5/5 PASS (scripts DB, links documentaciÃ³n, estructura, Agent Skills, escrituras externas con `-SelfTest` 8/8 PASS).
  - `git diff --check`: PASS.
- **Punto de continuaciÃ³n:**
  - PublicaciÃ³n a `origin/desarrollo`.
  - VerificaciÃ³n del run de GitHub Actions CI.
  - Entrega de informe final INI para revisiÃ³n independiente por ChatGPT / Javier MejÃ­a (`jmejia31`).

---

# ESTADO HISTÃ“RICO â€” Paquete B: SubsanaciÃ³n Probatoria y CompensaciÃ³n Segura de Evidencias (ANTIG, 2026-11-20 00:45 -06:00)

- **IdentificaciÃ³n y Referencia:**
  - Proyecto: SGRLA-IHSS â€” RIESGO_LAVADO. Rama: `desarrollo`.
  - Agente ejecutor: ANTIG â€” Antigravity. Propietario / Autoridad funcional: Javier MejÃ­a (`jmejia31`).
  - Base SHA: `b081c9953ba8d25c5d662655e43a0cb9a79cf19a`. Quality Gate Previo Base: `44681293755` (`completed / success`).
  - Respaldos remotos Ã­ntegros verificados en GitHub:
    1. `origin/respaldo/desarrollo-pre-paquete-a-integridad-seguridad-20261119-ef72356f` (`ef72356f4996b47dbbc29097df30deafbbfed641`).
    2. `origin/respaldo/desarrollo-pre-correccion-paquete-a-20261119-8e31268a` (`8e31268a39cb38947e1610b113171f7eacfeeeeb`).
    3. `origin/respaldo/desarrollo-pre-intervencion-final-paquete-a-20261119-08073695` (`08073695dcf35cb27affbecb304753aedba9218f`).
  - Estado del Paquete B: `READY_FOR_INDEPENDENT_REVIEW`.
  - RevisiÃ³n independiente: `PENDING_CHATGPT_REVIEW`.
  - Expedientes formales: `docs/certificaciones/PAQUETE_B_CERTIFICACION_COMPLEMENTARIA_20261119.md` (con Fe de Erratas TÃ©cnica y Trazable de 10 puntos) e `INDEX.json`.
- **Alcance de la SubsanaciÃ³n Probatoria:**
  - **CorrecciÃ³n Funcional Demostrada (`FUNCTIONAL_CODE_CHANGES=1`):**
    - Archivo: `backend/RL.API/Features/Listas/Application/EvidenciasService.cs`.
    - Defecto real resuelto: En `RegistrarSeguimientoAsync`, ante fallo en almacenamiento fÃ­sico de evidencias (`GuardarArchivosAsync`) y posterior fallo o retorno `false` en eliminaciÃ³n lÃ³gica compensatoria (`EliminarSeguimientoLogicoAsync`), el cÃ³digo retornaba un mensaje falso afirmando que "la operaciÃ³n fue revertida".
    - SoluciÃ³n quirÃºrgica: Captura del resultado `compensado`. Si no se pudo compensar o lanzÃ³ excepciÃ³n, retorna mensaje verÃ­dico: *"No se pudo completar el almacenamiento de evidencias y la reversiÃ³n compensatoria no pudo confirmarse."*
    - Pruebas de regresiÃ³n unitarias aÃ±adidas en `EvidenciasServiceIsolationTests.cs`: 3 pruebas (compensaciÃ³n exitosa afirma reversiÃ³n, fallo de compensaciÃ³n no afirma reversiÃ³n, excepciÃ³n en compensaciÃ³n no afirma reversiÃ³n). Total suite: 6/6 PASS.
  - **SubsanaciÃ³n B4 â€” Referencias SRC:**
    - Pruebas sintÃ©ticas aÃ±adidas en `PositivosCoexistenciaIntegridadTests.cs` (3 pruebas) demostrando:
      - `IdentidadMonitoreoPolicy.ValidarConsistenciaSrc(documento, idRegistroFuente, out idResuelto)` solo acepta `SRC:<digitos>` numÃ©ricos y rechaza texto malformado (`SRC:`, `SRC:abc`, `SRC:-5`, `SRC:EMP:123`, `SRC:NAT:456`).
      - La verificaciÃ³n de existencia real de la fila fuente reside en `ListasRepository.cs` en base de datos, no en la policy sintÃ¡ctica en memoria.
      - Total suite `PositivosCoexistenciaIntegridadTests`: 21/21 PASS.
  - **Sinceramiento de Estados B3, B5, B6:**
    - B3 (Integridad real de expedientes Oracle): `BLOCKED_LOCAL_ORACLE_XE` (puerto local TCP 1521 cerrado; 11/11 pruebas superadas en GitHub Actions CI, 0 ejecutadas localmente).
    - B5 (QA Institucional E2E): `BLOCKED_EXTERNAL_AUTHORIZATION` (sin credenciales productivas ni red corporativa IHSS conectada).
    - B6 (Paridad fÃ­sica PDF/Excel): `PDF_EXCEL_PAIRS_BLOCKED=5`, `PDF_EXCEL_PAIRS_EXECUTED=0` (bloqueadas para extracciÃ³n fÃ­sica pareada por dependencia Oracle XE local). IdentificaciÃ³n de generadores reales: Matrices de Riesgos en backend ASP.NET Core (`MatricesRiesgosReportExportService.cs`), Monitoreo en frontend (`institutional-report.util.ts`, `excel-export.util.ts`).
  - **Fe de Erratas TÃ©cnica de 10 Puntos en Expediente B:**
    - Incorporada en `docs/certificaciones/PAQUETE_B_CERTIFICACION_COMPLEMENTARIA_20261119.md` sin borrar el historial, desglosando firmas reales, arquitectura de reportes, polÃ­tica de logos B06, temas de contraste y mÃ©tricas de CI vs. Local.
- **MÃ©tricas de VerificaciÃ³n:**
  - Backend Unit Tests: 1,330/1,330 PASS, 0 FAIL (`dotnet test --filter "FullyQualifiedName!~IntegrationTests"`).
  - Backend Institutional Tests: 158/158 PASS, 1 SKIP (`WorkflowAllowsAndAuditsAllThirtyDirectedStateChangesOnLocalXe` omitida por Oracle XE local no disponible).
  - Frontend Vitest: 1,059/1,059 PASS en 96 suites (`npm test -- --watch=false`).
  - Frontend Lint: 0 errores, 0 advertencias (`npm run lint`).
  - Validadores: 5/5 PASS (scripts DB, links documentaciÃ³n, estructura, Agent Skills, escrituras externas con `-SelfTest` 8/8 PASS).
- **Gobernanza y Preservaciones:**
  - Base Oracle institucional: DDL=0, DML=0 (100% solo lectura autorizada).
  - Rama `main` y producciÃ³n: 0 modificaciones.
  - PreservaciÃ³n formal de aprobaciones de Propietario: `B06_OWNER_ACCEPTANCE=APPROVED`, `M1_OWNER_ACCEPTANCE=APPROVED`, `M2_OWNER_ACCEPTANCE=APPROVED`, `M3_OWNER_ACCEPTANCE=APPROVED`.
- **Punto de continuaciÃ³n:**
  - PublicaciÃ³n a `origin/desarrollo`.
  - VerificaciÃ³n del run de GitHub Actions CI.
  - Entrega de informe final INI para revisiÃ³n independiente por ChatGPT / Javier MejÃ­a (`jmejia31`).

---

# ESTADO HISTÃ“RICO â€” Paquete B: CertificaciÃ³n Complementaria Integral (ANTIG, 2026-11-19 23:15 -06:00)

- **IdentificaciÃ³n y Referencia:**
  - Proyecto: SGRLA-IHSS â€” RIESGO_LAVADO. Rama: `desarrollo`.
  - Agente ejecutor: ANTIG â€” Antigravity. Propietario / Autoridad funcional: Javier MejÃ­a (`jmejia31`).
  - BaÛmµçkh‘éì¶»§q«^wˆÛÛˆÙXØÚpìÛˆ˜XğëXH™XÚ^˜YKˆÚ[ˆ[™\ÈÙH[™›Ü›XH[™Y[HÜ\˜]]›ËÚ[ˆ[™[\ˆˆ[Ü™[ˆ\ØH\ÈÛ]™\È™X[\ÈWÒQĞPÕÒQÈ›ÈÙH[™[\›ÛˆWÓÔ‘S‹ĞPÕÓÔ‘S˜]\Ù[\È[\Ü]Y[XH™\œÚ[Û˜YËƒB‹H
Š•™\šYšXØXÚpìÛˆœ™\ØØNŠŠˆS‘ÕSTLLH\˜Ú]›ÜÈÈKLÌˆYX˜\ÈTÔØÈPÒÑS‘Ñ“Ô“UST’S×ÕSQUÔLÍÌÍTÔØÈPÒÑS‘ĞĞÓÓTÔÒUOLLLÌLLTÔØÈZ[˜XÚÙ[™Ğ[™İ[\‹[˜[YYÜ™\ÈH\İXİ\˜KØ˜\ÙKÙ[›XÙ\ÈHÚ]Y™ˆKXÚXÚØTÔÎÈL‘WÔÒS•UPÓÏL‹ÌˆTÔØƒB‹H
Š“[Z]XÚ[Û™\ÎŠŠˆİZ]HÛÛ\]HHX]šXÙ\È›ÈÙ\YšXØX›HÜˆH[[Z[˜XÚpìÛˆZ™[˜H™Y^\İ[HHX]šXÙ\ÈHšY\ÙÛÜËŞ
ÈRSMÈTÔØLÒÒTLMİ[
NÈL‘H]][XØYËÓÜ˜XÛH\ØØ\X›H›ÈZ™Xİ]YÈÜˆ™\]Y\š\ˆÙ\ÚpìÛˆ›İYÚYKˆ›ÈÙHØğìÈÜ˜XÛH[œİ]XÚ[Û˜[›ÙXØÚpìÛ‹XZ[˜THšHÜ™Y[˜ÚX[\ËƒB‹H
Š‘\İYÈH[™YØNŠŠˆ’QS×ÍÍWÒSTSQS•QTTÔ×Ğ–WĞSÕÓTÕĞS‘ÔÖS•UP×ÕTÕØÈS’ÑQÔS”ÏTTÔ×Ğ–WÑVTÕS‘×Ô“Ò‘PÕSÓ˜ÈS’ÑQĞPÕU’UQTÏTTÔ×Ğ–WÒQTTÒPĞSÔ‘S‘T’S‘ØÈUUÓPUP×ĞÓÕS•ÏTTÔ×Ğ–WÔ“Ò‘PÕSÓ˜ÈÓÓ‘USÓSÓRUQĞUSÓT‘UTÑQÑVTÕS‘×Ô“Ò‘PÕSÓ—ÔÕUXÈSTWÔÑPÕSÓ—Ğ‘RU’SÔQQ•ĞSÕÑQÔP“PĞUSÓ—Ô‘R‘PÕQÈÕÓ‘T—ĞPĞÑTSÑOTS‘S‘ØƒB‹H
Š”X›XØXÚpìÛˆÈÒNŠŠˆ’SSÔÒOTÑS—ĞÓÓSRUÔÒXÈ‘SSÕWÒPQÔÒOTS‘S‘×ÔTÒÈUPSUWÑĞUWÔ•S—ÒQTS‘S‘×Ó‘U×ÔÒXÈUPSUWÑĞUWÔÕUTÏTS‘S‘×ĞQ•T—ÔTÒÈTÔÕQWÍMÏSÔS—ÔS‘S‘×ÓÕÓ‘T—Ô‘U’QUØƒB‹H
Š”[È^XİÈHÛÛ[XXÚpìÛŠŠˆİYÙHÙ[Xİ]›ËÛÛ[Z]Ü\Ú0î›šXÛË™\šYšXØXÚpìÛˆ™[[İH[ÒK[˜HÛÛœİ[H[]X[]HØ]HH[™YØHHHİpëXHH˜[YXÚpìÛˆX[X[È›ÈXÛ\˜\ˆÙ\YšXØXÚpìÛˆHTKƒBˆÈÈTÕQÈ’QÑS•H8 %ÛÜœ™XØÚpìÛˆL‘H[ØØ]Üˆ[ÛÛœİXİÜˆ˜\È]X[]HØ]HNH8 %Œ‹LLKLÌ
ÓÑ
CBƒB‹H
Š”™\ÜÚ]Üš[ÈÈ˜[XHÈ˜\ÙNŠŠˆ’QTÑÓ×ÓUQØ\Ø\œ›ÛØÈ˜\ÙH™LXLY˜™MMÎLŒŒÌMÍMLYØX™L™NM˜Ú[˜Ü›Ûš^˜YHÛÛˆÜšYÚ[‹Ù\Ø\œ›ÛØˆØ[Xš[ÜÈØØ[\ÈZ™[›ÜÈ™\Ù\˜YÜËƒB‹H
ŠØ]\ØH˜pë^ŠŠˆ[Ù[\Ú[[ØÚËœÜXËØ\ØØX˜H^È\˜ÚX[XØÚ[Û™\ØÈÜÈØ[\ÜÈ[œİ]XÚ[Û˜[\È8 $ÍHpìXYY\›ÛˆÜÈÛÚ[˜ÚY[˜ÚX\ÈYğë][X\È
XØÚ[Û™\ÈÛÜœ™Xİ]˜\ØH›ËˆXØÚ[Û™\ÈHZ]YØXÚpìÛ˜
HH^]ÜšYÚXİ]°ìÈ[[ÙÈ\İšXİËˆ›ÈYH[ˆY™XİÈH›ÙXØÚpìÛ‹ƒB‹H
ŠÛÜœ™XØÚpìÛŠŠˆ[\İ\ØH[Ù[XİÜˆXØÙ\ÚX›H[œİ]XÚ[Û˜[[›İ0ìÛˆXØÚ[Û™\È[ÛÛœİXİÜ˜ˆ›ÈÙH[ÙYšXØ\›ÛˆÛÛ\Û™[\È›ÙXİ]›ÜÈšHÛÛ˜]ÜÈ[›Ü]YHƒB‹H
Š•™\šYšXØXÚpìÛŠŠˆ›ØØ[KÌHTÔØÈÜXÈÛÛ\]ÈNÌNTÔØÈÒUÑQ‘—ĞÒPÒÏTTÔØˆ›ÈÙH™\]pìÈHİZ]HÛÛ\]H[™\ÜÚ]Üš[ÈÜœ]YH[Ø[Xš[È\İ0èHZ\ÛYÈ[ØØ]ÜˆL‘HH[Ø]HXHZ™Xİ]H[ÛÛš[ÈÛØ˜[ƒB‹H
Š‘\İYÎŠŠˆUPSUWÑĞUWÍNOQRST‘WÔ“ÓÕĞĞUTÑWÒQS•Q’QQÈÓÔ”‘PÕSÓT‘PQWÕ×ÔP“TÒÈ’QS×ÍÍOUSÒS‘ÑQÈTOUSÒS‘ÑQÈÔPÓWÒS”ÕUUSÓSS“ÕĞPĞÑTÔÑQÈ“ÑPÕSÓS“ÕÕÕPÒQÈPRSS“ÕÕÕPÒQÈÕÓ‘T—ĞPĞÑTSÑOTS‘S‘ØƒB‹H
Š”X›XØXÚpìÛˆÈÒNŠŠˆ’SSÔÒOTS‘S‘×ĞÓÓSRUÈ‘SSÕWÒPQÔÒOY™LXLY˜™MMÎLŒŒÌMÍMLYØX™L™NM˜ÈUPSUWÑĞUWÔ•S—ÒQTS‘S‘×Ó‘U×ÔÒXÈUPSUWÑĞUWÔÕUTÏTS‘S‘×ĞQ•T—ÔTÒÈTÔÕQWÍMÏSÔS—ÔS‘S‘×ÓÕÓ‘T—Ô‘U’QUØƒB‹H
Š”[È^XİÈHÛÛ[XXÚpìÛŠŠˆİYÙHÙ[Xİ]›È[ÜXËš]0èXÛÜ˜HH\İYÈš]›ÎÈÛÛ[Z]Ü\Ú0î›šXÛÎÈ™\šYšXØ\ˆ™[[İÈHÛÛœİ[\ˆ[˜H™^ˆ[]X[]HØ]H[ÒHÛÜœ™YÚYËƒBƒBˆÈÈTÕQÈ’QÑS•H8 %\ÜİYHÍN\œ]Z]Xİ\˜H[š]™\œØ[[ÛÛœİXİÜˆ\˜HˆØ[\ÜÈ[œİ]XÚ[Û˜[\È8 %Œ‹LLKLÌ
ÓÑ
CBƒB‹H
Š”™\ÜÚ]Üš[ÈÈ˜[XHÈ˜\ÙNŠŠˆ’QTÑÓ×ÓUQØ\Ø\œ›ÛØÈ˜\ÙHÌMØXXŒMØ™˜™Í™MYŒ™LYYLŒÍYL˜Ú[˜Ü›Ûš^˜YHÛÛˆÜšYÚ[‹Ù\Ø\œ›ÛØ[[šXÚX\‹ˆØ[Xš[ÜÈØØ[\ÈZ™[›ÜÈ™\Ù\˜YÜÈY\˜H[İYÙKƒB‹H
Š[Ø[˜ÙH[\[Y[YÎŠŠˆ™YÚ\İ›È\YÈH˜Z[XÛÜÙYH‹Î˜Ø[\ÜÈØ[°ìÛšXÛÜÈ[ˆœ›Û[™Ø˜XÚÙ[™ÈšX›[İXØH[œİ]XÚ[Û˜[ÛÛ\]KYÜ\YK\ØØX›HHÛÛ\ØX›NÈ[œÜXİÜˆH›ÜYYY\È[œİ]XÚ[Û˜[\ÎÈ›İXØÚpìÛˆH\ËØ›YØ]ÜšYYYÛÛÈXİ\˜KY[K]šX]ËØ\™[˜[YY™\™\Ù[XÚpìÛˆHÛÛ™XÚ[Û™\ÎÈÛÛ\]Xš[YY^0ëXÚ]HÛÛˆØ[\ÜÈÌ‹8 $ÍKL8 $ÍHHÌ8 $Î‹ƒB‹H
Š”\œÚ\İ[˜ÚXHÈÙYİ\šYYŠŠˆİX\™YË™X\\\˜K\XØXÚpìÛˆHÙ\šX[^˜XÚpìÛˆX[Y[™[ˆQÈHÛ]™\ÈØ[°ìÛšXØ\ÎÈ\ÈY[\È]]Üš^˜Y\ÈÙH˜[Y[ˆÛÛ˜H[İÛ\İÈ›ÈÙHXÙ\[ˆ™[XÚ[Û™\Ë]šX]ÜÈšH°ìÜ›][\ÈX[X[\È›È]]Üš^˜YÜËˆ›ÈÙH[ÙYšXØ\›ÛˆTK°ìÜ›][\ËØ]0è[ÙÛÜËÜ˜XÛH[œİ]XÚ[Û˜[›ÙXØÚpìÛ‹XZ[˜šH[Ù[\È[œİ]XÚ[Û˜[\ËƒB‹H
Š•™\šYšXØXÚpìÛˆœ™\ØØNŠŠˆS‘ÕSTLLˆ\˜Ú]›ÜÈÈKLÍÈYX˜\ÈTÔØÈS‘ÕST—Ñ“ĞĞSLÈ\˜Ú]›ÜÈÈYX˜\ÈTÔØÈPÒÑS‘Ñ“ĞĞSLÎKÌÎHTÔØÈL‘WÔÒS•UPÓÏL‹ÌˆTÔØÈ•RSÑ”“Ó•S‘TTÔØÈ•RSĞPÒÑS‘TTÔØÈS•TTÔØÈ˜[YYÜ™\ÈH\İXİ\˜K˜\ÙK[›XÙ\ÈHYÙ[ÚÚ[ÈTÔØÈ]Y]Ü°ëX\ÈÛÜ™\İXİ\˜[HXØÙ\ÚXš[YYTÔØÈÒUÑQ‘—ĞÒPÒÏTTÔØƒB‹H
Š“[Z]XÚ[Û™\È™X[\ÎŠŠˆL‘WĞUUS•PĞQ×ÓÔPÓOS“ÕÑVPÕUQÔ‘TURT‘T×Ô“ÕPÕQÔÑTÔÒSÓ˜ÈÓÔ‘Õ’TÕPSÔ‘S‘TS“ÕÑVPÕUQÓ“×ÔÓÑ‘’PÑXˆHXÙ\XÚpìÛˆ[˜Ú[Û˜[İš\İX[[›ÜY]\š[ÈÚYİYH[™Y[NÈ›ÈÙHXÛ\˜HÙ\YšXØXÚpìÛˆšH]X[]HØ]HTÔÈØØ[ƒB‹H
Š‘^YY[NŠŠˆØÜËÌËˆpìÙ[ÈX]šXÙ\ÈHšY\ÙÛÜËÑ˜\ÙHHÛÛœİXØÚ[Ûˆœ›Û[™[™İ[\‹Ñ]šY[˜ÚXWÑ[˜Ú[Û˜[Ñ^YY[WÒ\ÜİYWÍNĞÛÛœİXİÜ—Õ[š]™\œØ[Î—ĞØ[\ÜË™ØŞÛÛY[™H[[™[\š[Ë™YÛ\ËYX˜\ÈH0ë[Z]\ÈHH[\™[˜ÚpìÛ‹ƒB‹H
Š‘\İYÈHX›XØXÚpìÛŠŠˆ’SSÔÒOTS‘S‘×ĞÓÓSRUÈ‘SSÕWÒPQÔÒOLÌMØXXŒMØ™˜™Í™MYŒ™LYYLŒÍYL˜ÈUPSUWÑĞUWÔ•S—ÒQTS‘S‘×Ó‘U×ÔÒXÈUPSUWÑĞUWÔÕUTÏTS‘S‘×ĞQ•T—ÔTÒÈTÔÕQWÍNSÔS—ÔS‘S‘×ÓÕÓ‘T—Ô‘U’QUØÈÕÓ‘T—ĞPĞÑTSÑOTS‘S‘ØƒB‹H
Š”[È^XİÈHÛÛ[XXÚpìÛŠŠˆİYÙHÙ[Xİ]›Ë[ˆ0î›šXÛÈÛÛ[Z]Ü\Ú™\šYšXØ\ˆÒH™[[İÈHÛÛœİ[\ˆ[˜H™^ˆ[]X[]HØ]HÛÜœ™\ÜÛ™Y[Kˆ›È[˜ÛZ\ˆ\˜Ú]›ÜÈZ™[›ÜÈšHÙ\œ˜\ˆ\ÜİYHÍNƒBƒBˆÈÈTÕQÈ’QÑS•H8 %\ÜİYHÍNHÛÜœ™XØÚpìÛˆ[YÜ˜[[ÛÛœİXİÜˆH›Ü›][\š[ÜÈ[°è[ZXÛÜÈ8 %Œ‹LLKLÌLÎLÈLŒ
ÓÑ
CBƒB‹H
Š”™\ÜÚ]Üš[ÈÈ˜[XHÈ˜\ÙNŠŠˆ’QTÑÓ×ÓUQØ\Ø\œ›ÛØÈ˜\ÙHXMÍN˜ÎLM˜™YŒL™ØYÎL™XØLM™™Ø˜Ú[˜Ü›Ûš^˜YHÛÛˆÜšYÚ[‹Ù\Ø\œ›ÛØ[[šXÚX\‹ˆØ[Xš[ÜÈØØ[\ÈZ™[›ÜÈ™\Ù\˜YÜÈY\˜H[İYÙKƒB‹H
Š”[]NŠŠˆSUWĞPĞÓÔ‘SÓTTÔØÈVÓTÒU‘WÑÔ“ÕTÔÑSPÕSÓTTÔØÈÑPTÒĞ‘RU’SÔTTÔØÈ[\İYÈš\İX[\›Z]HÙ\›ÈÈ[ˆÜ\ÈXšY\ËÛÛœÙ\˜H˜YËÜÙ[XİØYH›È\œÚ\İH\İYÈHRKƒB‹H
Š’[œÜXİÜŠŠˆS”ÔPÕÔ—ĞPĞÓÔ‘SÓTTÔØÈİ\ÈÙXØÚ[Û™\ÈÛÛˆ^Û\Ú]˜\Ë[™\[™Y[\ÈHH[]HHÛÛˆ\šXKY^[™YØ\šXKXÛÛ›ÛØÛÚ\™[\ËƒB‹H
Š”™\Ù[XÚpìÛŠŠˆVÕÔTS‘ÏTTÔØÈS”ÔPÕÔ—ÓÕ‘T‘“ÕÏTTÔØÈSUWÓÕ‘T‘“ÕÏTTÔØÈ‘TÔÓ”ÒU‘WÕROTTÔØ\˜HÎLÍLLLLLHMLˆ“ÓÓWÌŒS“ÕÑVPÕUQÜˆ[Z]XÚpìÛˆ[[›™\ˆH˜]™YØYÜ‹ƒB‹H
ŠØ[\ÜÈ›İYÚYÜÎŠŠˆUVSPT–WÑ’QS×ÕSQUSÓTTÔ×Ğ–WÑVTÕS‘×ÑRSĞÓÔÑQÔ•STØÈ“ÕPÕQÑ“Ô“USTÏTTÔØÈS’ÑQÑ’QS×ĞQRS’TÕUSÓTTÔØÈTÔVWÓÔ‘T—ÔT”ÒTÕSÑOTTÔØÈĞS“Ó’PĞSÎ—Ñ’QS×Ô‘QÔ‘TÔÒSÓTTÔØˆÙH™\Ù\˜[ˆÜÈØ[\ÜÈL8 $ÍK™\İÈ
UV
X°ìÜ›][\Ëš[˜İ[XÚ[Û™\ËØ]0è[ÙÛÜË™[XÚ[Û™\ÈHÜÈÙZ\È›Ü]Y\ÎÈ›ÈÙH[ÙYšXğìÈTKƒB‹H
Š•™\šYšXØXÚpìÛŠŠˆS‘ÕST—ÕTÕÏLLˆ\˜Ú]›ÜÈÈKMTÔØÈ›ØØ[[]KÚ[œÜXİÜˆL‹ÍLˆTÔØÈL‘WÕTÕÏL‹ÌˆTÔØ›ØØ[ÈPĞÑTÔÒP’SUWÕTÕÏPT’PHÓH\ÜÙ\[ÛœÈTÔØÈS•TTÔØÈ•RSTTÔØÛÛˆØ\›š[™ÜÈH™\İ\Y\İÈĞÔÔËĞÛÛ[[Û’”ÎÈ˜[YYÜ™\È\İXİ\˜KÙØİ[Y[XÚpìÛ‹Ø˜\ÙHTÔØƒB‹H
Š˜XÚÙ[™ŠŠˆPÒÑS‘ÕTÕÏLKÍÈTÔÈÈNHÒÒT^Û^Y[™È\ÈİZ]\È\İ0ìÜšXØ\È]YH™\]ZY\™[ˆ[ÛÜšØ›ÛÚÈ[[Z[˜YÈØØ[Y[KˆHİZ]HÛÛ\]H™YÚ\İ°ìÈÈRSÜˆš[S›İ›İ[™^Ù\[Û˜HX]šXÙ\ÈHšY\ÙÛÜËŞØ[Xš[ÈZ™[›È™Y^\İ[H]YH›ÈÙH™\İ]\°ìÈšHÙHX›XğìËˆÛÛ\[XÚpìÛˆ˜XÚÙ[™TÔØÈÜ˜XÛH[œİ]XÚ[Û˜[›ÈYHXØÙYYËƒB‹H
Š‘\İYÈHX›XØXÚpìÛŠŠˆ’SSÔÒOTS‘S‘×ĞÓÓSRUÈUPSUWÑĞUWÔ•S—ÒQTS‘S‘×Ó‘U×ÔÒXÈUPSUWÑĞUWÔÒOTS‘S‘×ĞÓÓSRUÈUPSUWÑĞUWÔÕUTÏTS‘S‘×ĞÒXÈ‘SSÕWÔÖSÏTS‘S‘×ÔTÒÈTÔÕQWÍNOSÔS—ÔS‘S‘×ÓÕÓ‘T—Ô‘U’QUØÈTÔÕQWÍNSÔS—ÔS‘S‘×ÓÕÓ‘T—Ô‘U’QUØÈÕÓ‘T—Õ’TÕPSĞPĞÑTSÑOTS‘S‘ØƒB‹H
Š”›İXØÚ[Û™\ÎŠŠˆTWÓSÑQ’QQS“ØÈÔPÓWÓSÑQ’QQS“ØÈPRS—ÓSÑQ’QQS“ØÈ“ÑPÕSÓ—ÓSÑQ’QQS“ØÈ›ÈÙH[ÙYšXØ\›Ûˆ˜XÚÙ[™°ìÜ›][\ËØ]0è[ÙÛÜË[Ù[\ÈÛØ˜[\ÈšH]ÜÈ[œİ]XÚ[Û˜[\ËƒB‹H
Š”[È^XİÈHÛÛ[XXÚpìÛŠŠˆİYÙHÙ[Xİ]›Ë0î›šXÛÈÛÛ[Z]H\ÚHÜšYÚ[‹Ù\Ø\œ›ÛØÈ™\šYšXØ\ˆÒH™[[İËY[YšXØ\ˆ[˜H™^ˆ[]X[]HØ]H[ÒH^XİÈH™YÚ\İ˜\ˆ[™\İ[YÈ[ˆ\ÜİY\ÈÍNHÍNKˆ›ÈÙ\œ˜\ˆ\ÜİY\ÈšHXÛ\˜\ˆÙ\YšXØXÚpìÛˆ[\ÈHHXÙ\XÚpìÛˆš\İX[[›ÜY]\š[ËƒBƒBˆÈÈTÕQÈ’QÑS•H8 %ÛÛ[XXÚpìÛˆ\ÜİYHÍNNˆÚY\œ™HH™YÜ™\Ú[Û™\È[ÛÛœİXİÜˆ8 %Œ‹LLKLÌMŒŒHLŒ
ÓÑ
CBƒB‹H
Š”™\ÜÚ]Üš[ÈÈ˜[XHÈ˜\ÙNŠŠˆ’QTÑÓ×ÓUQØ\Ø\œ›ÛØÈ˜\ÙH™Ø˜NNLÌŒNLMÌM˜ÍLXÙMÙÍÍØNÌXÚ[˜Ü›Ûš^˜YHÛÛˆÜšYÚ[‹Ù\Ø\œ›ÛØˆØ[Xš[ÜÈØØ[\ÈZ™[›ÜÈ™\Ù\˜YÜÈY\˜H[İYÙKƒB‹H
ŠØ]\ØH˜pë^ˆÛÜœ™YÚYNŠŠˆ™\ÈYX˜\ÈL‘H[]X[]HØ]HLLŒŒØÛÛœİ[X˜[ˆ[Ù[XİÜˆHHš\İH™]šXHH°ìÜ›][HÚ[ˆXœš\ˆHÙXØÚpìÛˆ˜[YXÚ[Û™\ØÈÛÛˆ[XÛÜ™pìÛˆ^Û\Ú]›ÈÛÜœ™XİË\ÛÜÈ›ÙÜÈ›ÈÙH™[™\š^˜[ˆ\İHXœš\›KˆÙHpìXYpìÈH\\\˜H™X[HH\Ù\˜ÚpìÛˆT’PH[\ÈHÛÛœİ[\ˆÜÈ[[Y[ÜËƒB‹H
Š‘\İYÈHH[]NŠŠˆSUWĞPĞÓÔ‘SÓTTÔØÈVÓTÒU‘WÑÔ“ÕTÔÑSPÕSÓTTÔØÈÑPTÒĞ‘RU’SÔTTÔØÈĞS“Ó’PĞSÎ—Ñ’QS×Ô‘QÔ‘TÔÒSÓTTÔØˆšX›[İXØHÛÛˆˆØ[°ìÛšXÛÜÈ^XİÜËÙ[°ê\šXÛÜÈÙ\\˜YÜËŒOLNKŒLMŒÏM‹LLOLŒHLLÎÈØYHØ[\È\\™XÙH[˜H™^‹ƒB‹H
Š‘\İYÈ[[œÜXİÜŠŠˆS”ÔPÕÔ—ĞPĞÓÔ‘SÓTTÔØÈVÕÔTS‘ÏTTÔØÈS”ÔPÕÔ—ÓÕ‘T‘“ÕÏTTÔØÈSUWÓÕ‘T‘“ÕÏTTÔØÈPĞÑTÔÒP’SUWÕTÕÏTTÔØˆY]Y]ÜÈÙ[pè[XÛÜÈH[X[š^˜YÜÈÚ[ˆ[\˜\ˆğìÙYÛÜÈ›İYÚYÜËˆÖTÕSKÑUSPUSÓ‹Ô’TÒ×ÓPTÕT‹ĞTQT×ĞSĞVTØÙH™\Ù[[ˆÛÛˆ]\]Y]\È[˜Ú[Û˜[\ËƒB‹H
ŠØ[\ÈHÚ\İ[XNŠŠˆUVSPT–WÑ’QS×ÕSQUSÓTTÔ×Ğ–WÑVTÕS‘×ÑRSĞÓÔÑQÔ•STØÈ[Ü™[˜[›Ë˜›È]Y\İ˜HŒ›ÈXš[]H[œ][X[›ÈHÛÛœÙ\˜HXİ\˜HH˜[Ü™\È^\İ[\Ëˆ“ÕPÕQÑ“Ô“USTÏTTÔØÈS’ÑQÑ’QS×ĞQRS’TÕUSÓTTÔØÈTÔVWÓÔ‘T—ÔT”ÒTÕSÑOTTÔØƒB‹H
Š•™\šYšXØXÚpìÛˆØØ[ŠŠˆS‘ÕST—ÕTÕÏLLˆ\˜Ú]›ÜÈÈKMHTÔØÈS‘ÕST—Ñ“ĞĞSMH\˜Ú]›ÜÈÈMˆTÔØÈL‘WÕTÕÏLNÌNTÔØ[ˆ[Ù[\Ú[[ØÚËœÜXËØÈ‘TÔÓ”ÒU‘WÕROTTÔØ[ˆÎLÍÍÌLÌLÌMÈ“ÓÓWÌŒS“ÕÑVPÕUQÈPÒÑS‘Ğ•RSTTÔØÈPÒÑS‘Ñ’ST‘QLKÍÈTÔÈÈNHÒÒTÈS•TTÔØÈ•RSÑ”“Ó•S‘TTÔØÈ˜[YYÜ™\ÈH\İXİ\˜KØİ[Y[XÚpìÛ‹˜\ÙHHYÙ[ÚÚ[ÈTÔØƒB‹H
Š“[Z]XÚpìÛˆ™\›ÙXÚX›NŠŠˆPÒÑS‘Ñ•SÔÕRUOMÈRSÜˆ[ÛÜšØ›ÛÚÈX]šXÙ\ÈHšY\ÙÛÜËŞ[[Z[˜YÈ™Y^\İ[HHNHÒÒTÜˆ[YÜ˜XÚ[Û™\ÈÜ˜XÛKˆ›ÈÙH™\İ]\°ìÈ[\˜Ú]›ÈZ™[›ÈšHÙHZ™Xİ]0ìÈÜ˜XÛH[œİ]XÚ[Û˜[ˆH[Z]XÚpìÛˆ›ÈY™XİH[ğìÙYÛÈ˜XÚÙ[™]YH›ÈYH[ÙYšXØYÈ[ˆ\İHÛÛ[XXÚpìÛ‹ƒB‹H
Š”›İXØÚ[Û™\ÎŠŠˆTWÓSÑQ’QQS“ØÈÔPÓWÓSÑQ’QQS“ØÈPRS—ÓSÑQ’QQS“ØÈ“ÑPÕSÓ—ÓSÑQ’QQS“ØÈ“Ô“UST×ÓSÑQ’QQS“ØÈÔ‘QS•PSÏS“ÕÕTÑQÈÕÓ‘T—ĞPĞÑTSÑOTS‘S‘ØÈTÔÕQWÍNSÔS—ÔS‘S‘×ÓÕÓ‘T—Ô‘U’QUØÈTÔÕQWÍNOSÔS—ÔS‘S‘×ÓÕÓ‘T—Ô‘U’QUØƒB‹H
Š”X›XØXÚpìÛˆÈÒNŠŠˆ’SSÔÒOTÑS—ĞÓÓSRUÔÒXÈ‘SSÕWÒPQÔÒOTS‘S‘×ÔTÒÈUPSUWÑĞUWÔ•S—ÒQTS‘S‘×Ó‘U×ÔÒXÈUPSUWÑĞUWÔÒOTS‘S‘×ĞÓÓSRUÈUPSUWÑĞUWÔÕUTÏTS‘S‘×ĞQ•T—ÔTÒÈÒUP—Ô‘SSÕWÕ‘T’Q’QQTS‘S‘×ÔTÒƒB‹H
Š”[È^XİÈHÛÛ[XXÚpìÛŠŠˆİYÙHÙ[Xİ]›Ë0î›šXÛÈÛÛ[Z]Ü\Ú™\šYšXØ\ˆÒH™[[İÈHÛÛœİ[\ˆ[˜H™^ˆ[]X[]HØ]H[ÒH^XİËˆYYÛÈXİX[^˜\ˆ\ÜİY\ÈÍNHÍNHÛÛˆ[™\İ[YÈš[X\š[ÈÚ[ˆÙ\œ˜\ˆš[™İ[˜HšHXÛ\˜\ˆÙ\YšXØXÚpìÛˆ[˜Ú[Û˜[İš\İX[[›ÜY]\š[ËƒBƒBˆÈÈTÕQÈ’QÑS•H8 %ÛÜœ™XØÚpìÛˆHØ\™ØH[\›Z][HH°ìÜ›][\ÈÙ[˜[\È8 %Œ‹LLKLÌMNŒÌÎŒÍÈLŒ
ÓÑ
CBƒB‹H
Š”™\ÜÚ]Üš[ÈÈ˜[XHÈ˜\ÙNŠŠˆ’QTÑÓ×ÓUQØ\Ø\œ›ÛØÈ˜\ÙHXMŒXŒÍLLXYŒÍÌŒÍMŒLÙYØÚ[˜Ü›Ûš^˜YHÛÛˆÜšYÚ[‹Ù\Ø\œ›ÛØ[[šXÚX\‹ˆØ[Xš[ÜÈØØ[\ÈZ™[›ÜÈ™\Ù\˜YÜÈY\˜H[İYÙKƒB‹H
ŠØ]\ØH˜pë^ŠŠˆHØ\™ØH[›Ü›HZ[\ˆXœ°ëXH[ˆ\˜[[È[˜HÛÛXÚ]YH™\œÚ[Û™\ÈÜˆ°ìÜ›][HÛÛˆ›ÜšÒ›Ú[˜ˆÜÈÙÜÈØØ[\È]Y\İ˜[ˆÔKMLˆÛÛ›™Xİ[Ûˆ™\]Y\İ[YYİ][›È[ÛÛÜ˜XÛH\˜[HÜÈXÛÜË›ÙXÚY[™ÈL[\›Z][\ÎÈ›ÈÙHY[YšXğìÈY™XİÈ[ˆHÛÛœİ[K°ìÜ›][HÈÛÛ˜]ËƒB‹H
ŠÛÜœ™XØÚpìÛŠŠˆÛÛ˜İ\œ™[˜ÚXHpè^[XHHİX]›ÈÛÛXÚ]Y\Ë™\ÜY\İ\È™[Ü™[˜Y\È[Ü™[ˆÜšYÚ[˜[H[Ø[˜ÙHØØ[\˜H\ÈØ\™Ø\È]^[X\™\ÈH°ìÜ›][\ËˆÙHX[Y[™HH\İH›ŞYXİYKİ\ÈQË™\œÚ[Û™\Ë^™\Ú[Û™\ÈH\İYÜÎÈ›ÈÙHØğìÈ˜XÚÙ[™Ü˜XÛK°ìÜ›][\ËTK›ÙXØÚpìÛˆšHXZ[˜ƒB‹H
Š\˜Ú]›ÜÈ›Ü[ÜÎŠŠˆœ›Û[™Ü›X\ÜÜ˜ËØ\Ù™X]\™\ËØYZ[‹ÛX]šXÙ\Ë\šY\ÙÛÜËÜYÙ\ËÛX]šXÙ\Ë\šY\ÙÛÜËÛX]šXÙ\Ë\šY\ÙÛÜË˜ÛÛ\Û™[ØÈœ›Û[™Ü›X\ÜÜ˜ËØ\Ù™X]\™\ËØYZ[‹ÛX]šXÙ\Ë\šY\ÙÛÜËÜYÙ\ËÛX]šXÙ\Ë\šY\ÙÛÜËÛX]šXÙ\Ë\šY\ÙÛÜË˜ÛÛ\Û™[™›Ü›][\ËXÙ[˜[\ËœÜXËØÈ\İHš]0èXÛÜ˜HH[\İYÈš]›ËƒB‹H
Š•™\šYšXØXÚpìÛˆœ™\ØØNŠŠˆ›ØØ[KÌHTÔØÈX]šXÙ\ÈMÌMTÔØÈ[™İ[\ˆKM‹ÌKMˆTÔØÈ[TÔØÈZ[TÔØÛÛˆY™\[˜ÚX\È™Y^\İ[\ÎÈÚ]Y™ˆKXÚXÚØ[\ÈHX›XØXÚpìÛ‹ƒB‹H
Š”[™Y[\ÈÈ0ë[Z]\ÎŠŠˆL‘H]][XØYÈHÜ˜XÛH[œİ]XÚ[Û˜[›ÈZ™Xİ]YÜÈÜˆ™\]Y\š\ˆÙ\ÚpìÛˆ›İYÚYNÈ˜XÚÙ[™›È[ÙYšXØYÈšH™\]YËˆ›ÈÙHXÛ\˜HÙ\YšXØXÚpìÛˆH›ÙXØÚpìÛˆšHXÙ\XÚpìÛˆ[›ÜY]\š[ËƒB‹H
Š‘\İYÎŠŠˆ“Ô“USWÓĞQĞÓÓÕT”‘SÖOMÈS•T“RUS•ÍLÔ“ÓÕĞĞUTÑOSÔPÓWÔÓÓÕSQSÕUÑ”“ÓWÕS“ÕS‘QĞ•T”ÕÈTWÓSÑQ’QQS“ØÈÔPÓWÓSÑQ’QQS“ØÈ“ÑPÕSÓ—ÓSÑQ’QQS“ØÈPRS—ÓSÑQ’QQS“ØÈÕÓ‘T—ĞPĞÑTSÑOTS‘S‘ØƒB‹H
Š”X›XØXÚpìÛˆÈÒNŠŠˆÓÕTÑWĞÓÑWÔÒOLYM™LÌŒ˜ÌØXŒ™™LÍMŒMXYMØL˜ÍÍXÍÌ™MÍX›XØYÈH™[[İÈ™\šYšXØYÎÈ\İH[™Ù™ˆØİ[Y[[ÙHX›XØH[ˆ[ˆÛÛ[Z]Ù\\˜YËˆUPSUWÑĞUWÔ•S—ÒQTS‘S‘×Ó‘U×ÔÒXÈUPSUWÑĞUWÔÕUTÏTS‘S‘×ĞQ•T—ÔTÒÈ›ÈÙH[˜Û^Y[ˆ\˜Ú]›ÜÈØØ[\ÈZ™[›ÜËƒB‹H
Š”[È^XİÈHÛÛ[XXÚpìÛŠŠˆ™]š\Ø\ˆİYÙHÙ[Xİ]›ËÜ™X\ˆÛÛ[Z]Ü\Ú[ˆÜšYÚ[‹Ù\Ø\œ›ÛØÛÛ™š\›X\ˆÒH™[[İÈHÛÛœİ[\ˆ[˜H™^ˆ[]X[]HØ]H^XİËƒBƒBˆÈÈTÕQÈ’QÑS•H8 %\ÜİY\ÈÍNÈÍNNˆÛÛœİXİÜˆ[š]™\œØ[H™YÜ™\ÚpìÛˆš\İX[8 %Œ‹LLKLÌMŒNLÈLŒ
ÓÑ
CBƒB‹H
Š”™\ÜÚ]Üš[ÈÈ˜[XHÈ˜\ÙNŠŠˆ’QTÑÓ×ÓUQØ\Ø\œ›ÛØÈ˜\ÙHNLXÍMXMÌMÍ™™™LLÌÌX™LÌÌMØŒØX˜Ú[˜Ü›Ûš^˜YHÛÛˆÜšYÚ[‹Ù\Ø\œ›ÛØ[[šXÚX\‹ˆØ[Xš[ÜÈØØ[\ÈZ™[›ÜÈ™\Ù\˜YÜÈY\˜H[İYÙKƒB‹H
Š[Ø[˜ÙHÛÜœ™YÚYÎŠŠˆÜ™[ˆÜˆÙXØÚpìÛˆ\˜HY]›ÜÈØ[\ÜÎÈ›È\ÚYÛ˜XÚpìÛˆ\˜š]˜\šXH[š[Y\ˆØ]0è[ÙÛÈHØ[\ÜÈØ[°ìÛšXÛÜÎÈY]Y]ÜÈ[œİ]XÚ[Û˜[\ÈÙXİ[™\š[ÜÈ˜Z›È™\ˆ[™›Ü›XXÚpìÛˆ[œİ]XÚ[Û˜[Ù\œ˜YÎÈÛ]™HØ[°ìÛšXØH™X[Y[H\ÚXš[]YNÈÛÛ™XÚ[Û™\È[X[š^˜Y\È\˜HÜÈğìÙYÛÜÈ™YÚ\İ˜YÜÎÈİ›ÈÈ\ØÜšXš\ˆX[X[Y[X\ÚXš[]YÈ\˜HÛÛ˜]ÜÈØ[°ìÛšXÛÜÎÈY[H[œİ]XÚ[Û˜[›È\XØYH[ˆØ]0è[ÙÛÈÈ]ÜØƒB‹H
ŠÛÛ˜]ÜÈ™\Ù\˜YÜÎŠŠˆ™YÚ\İ›È0î›šXÛÈHˆØ[\ÜÈH›Ü]Y\ÈŒOLNKŒLMŒÏM‹LLOLŒLLÎÈ°ìÜ›][\Ëİ™\œÚ[Û™\ËØ]0è[ÙÛÜË™[XÚ[Û™\ËØ[\ÜÈ^\İ[\ÈHTH\›X[™XÙ[ˆ[XİÜËˆTWÓSÑQ’QQS“ØÈÔPÓWÒS”ÕUUSÓSÓSÑQ’QQS“ØÈ“ÑPÕSÓ—ÓSÑQ’QQS“ØÈPRS—ÓSÑQ’QQS“ØƒB‹H
Š•™\šYšXØXÚpìÛˆØØ[ŠŠˆS‘ÕST—Ñ“ĞĞSNLËÎLÈTÔØÈS‘ÕST—Ñ•SÔ’SÔ—Õ×Ñ’SSÓQUQUWĞÓÓ”ÓÓQUSÓLKMKÌKMHTÔØÈPÒÑS‘Ñ“ĞĞSNMKÎMHTÔØÈS•TTÔØÈ•RSÑ”“Ó•S‘TTÔØÈ•RSĞPÒÑS‘ÒTÓÓUQLT”“Ô”ØÈ˜[YYÜ™\ÈH\İXİ\˜K˜\ÙKØİ[Y[XÚpìÛˆHÚÚ[ÈTÔØƒB‹H
Š‘L‘NŠŠˆVUÔ’QÒÑTĞÓÕ‘T–OLLØÈSÑSÔÒSÓĞÒÏLMËÌNTÔØ[ˆZ™XİXÚpìÛˆ\˜[[HÛÛˆ[ˆ0î›šXÛÈ[Y[İ]H\Û[ÛZ™H[ÛÛ^ÎÈ™\]XÚpìÛˆZ\ÛYH[Ø\ÛÈY™XİYÈKÌHTÔØˆ›ÈÙH™\ÜH™YÜ™\ÚpìÛˆ[˜Ú[Û˜[™\›ÙXÚX›Kˆ™\ÜÛœÚ]™H[œİ]XÚ[Û˜[\™YYÈ\›X[™XÙH™\šYšXØYÈ[ˆ[[Ø[˜ÙH[\š[ÜÈ“ÓÓWÌŒS“ÕÑVPÕUQƒB‹H
Š“[Z]XÚ[Û™\ÎŠŠˆHİZ]H[\XH˜XÚÙ[™ØØ[™YÚ\İ°ìÈÈRSÜˆ[ÛÜšØ›ÛÚÈX]šXÙ\ÈHšY\ÙÛÜËŞ[[Z[˜YÈ™]šX[Y[HHLÒÒTÜˆ[YÜ˜XÚpìÛˆÜ˜XÛNÈ›ÈÙH™\İ]\°ìÈšHX›XğìÈ\ÙH\˜Ú]›ËˆL‘H]][XØYËÓÜ˜XÛHKÜ™Y[˜ÚX[\ËÜ˜XÛH[œİ]XÚ[Û˜[H›ÛÛH™X[›ÈÙHZ™Xİ]\›Û‹ˆ\İ\È[Z]XÚ[Û™\È[\Y[ˆXÛ\˜\ˆÙ\YšXØXÚpìÛˆ[YÜ˜[^\›˜KƒB‹H
Š”X›XØXÚpìÛˆÈÒNŠŠˆ’SSÔÒOTS‘S‘×ĞÓÓSRUÈ‘SSÕWÒPQÔÒOTS‘S‘×ÔTÒÈUPSUWÑĞUWÔ•S—ÒQTS‘S‘×Ó‘U×ÔÒXÈUPSUWÑĞUWÔÕUTÏTS‘S‘×ĞQ•T—ÔTÒÈÒUP—Ô‘SSÕWÕ‘T’Q’QQTS‘S‘×ÔTÒˆTÔÕQWÍNSÔS—ÔS‘S‘×ÓÕÓ‘T—Ô‘U’QUØÈTÔÕQWÍNOSÔS—ÔS‘S‘×ÓÕÓ‘T—Ô‘U’QUØÈÕÓ‘T—ĞPĞÑTSÑOTS‘S‘ØƒB‹H
Š”[È^XİÈHÛÛ[XXÚpìÛŠŠˆİYÙHÙ[Xİ]›ËÛÛ[Z]H\Ú[ˆÜšYÚ[‹Ù\Ø\œ›ÛØÈ™\šYšXØ\ˆYİX[YØØ[Ü™[[İKY[YšXØ\ˆ[˜H™^ˆ[]X[]HØ]H[ÒH^XİÈH™YÚ\İ˜\ˆİH™\İ[YÈ[ˆ[X˜\È\ÜİY\Ëˆ›ÈÙ\œ˜\ˆ\ÜİY\ÈšHXÛ\˜\ˆXÙ\XÚpìÛˆ[›ÜY]\š[ËƒBˆÈTÕQÈ’QÑS•H8 %ÛÜœ™XØÚpìÛˆŒ[\ØÛÜİ\™H[œİ]XÚ[Û˜[[[œÜXİÜˆ
ÓÑŒ‹LLKLÌMÎHLŒ
CBƒB‹H
Š”˜[XHÈ˜\ÙNŠŠˆ\Ø\œ›ÛØLÌÎŒ™MLÎNÙMÍÍNMÍLÌ˜MÎLŒÙYLÍMÛÚ[˜ÚY[HÛÛˆÜšYÚ[‹Ù\Ø\œ›ÛØ[[šXÚX\‹ˆ[ÒHš[˜[]YYH[™Y[H[ÛÛ[Z]Ù[Xİ]›ÈH\İH[\™[˜ÚpìÛ‹ƒB‹H
Š‘˜[ÈÛÛ\›Ø˜YÎŠŠˆ]X[]HØ]HLŒÌŒÍÍMŒØ›ØˆMŒŒMÍLÎÍX\›Z[°ìÈRST‘XÜœ]YHUQUÌWÔÕUP×ÒS•‘S•Ô–X[˜ÛÛ°ìÈ]Z[Ï‹Ïİ[[X\O˜›È\İ[™\š^˜YÈ[ˆ[[œÜXİÜˆ[›Ü›HZ[\‹ƒB‹H
ŠÛÜœ™XØÚpìÛŠŠˆ[\ØÛÜİ\™HHY]Y]ÜÈ[œİ]XÚ[Û˜[\È\ØHZÜ˜H[XÛÜ™pìÛˆ^\İ[H[[œÜXİÜˆÛÛˆ›İ0ìÛˆXØÙ\ÚX›K\šXKY^[™Y\šXKXÛÛ›ÛØH™YÚpìÛˆY[˜È›ÈÙH[\˜[ˆ]ÜËÛÛ˜]ÜË°ìÜ›][\ËØ]0è[ÙÛËTHšH[Ù[\ËƒB‹H
Š•™\šYšXØXÚpìÛˆœ™\ØØNŠŠˆŒÙ[‹]\İØ]Y]Ü°ëXHTÔØÈ›ØØ[[œÜXİÜˆÍKÌÍHTÔØÈ[™İ[\ˆLËÌLÈ\˜Ú]›ÜËKMKÌKMHYX˜\ÈTÔØÈ[TÔØÈZ[TÔØÛÛˆØ\›š[™ÜÈÛÛ›ØÚYÜÎÈÚ]Y™ˆKXÚXÚÏTTÔØƒB‹H
Š“›ÈZ™Xİ]YÎŠŠˆL‘H]][XØYËÓÜ˜XÛH[œİ]XÚ[Û˜[˜XÚÙ[™Ü™Y[˜ÚX[\Ë›ÙXØÚpìÛ‹XZ[˜HXÙ\XÚpìÛˆš\İX[Ù[˜Ú[Û˜[[›ÜY]\š[Ëˆ›ÈÙHXÛ\˜HÙ\YšXØXÚpìÛˆ^\›˜KƒB‹H
Š\˜Ú]›ÜÈ›Ü[ÜÎŠŠˆİX]›È\˜Ú]›ÜÈ[[œÜXİÜˆ
š[œØÜÜØØœÜXËØ
HH[X›ÜÈ™YÚ\İ›ÜÈHÛÛ[ZYYˆÜÈØ[Xš[ÜÈØØ[\ÈZ™[›ÜÈÚYİY[ˆ™\Ù\˜YÜÈY\˜H[İYÙKƒB‹H
Š‘\İYÎŠŠˆŒÔÕUP×ÒS•‘S•Ô–OTTÔØÈŒÒS”ÔPÕÔ—Ô‘QÔ‘TÔÒSÓTTÔØÈUPSUWÑĞUWÔÕUTÏTS‘S‘×Ó‘U×ÔÒXÈÕÓ‘T—ĞPĞÑTSÑOTS‘S‘ØÈTWÓSÑQ’QQS“ØÈÔPÓWÒS”ÕUUSÓSÓSÑQ’QQS“ØÈPRS—ÓSÑQ’QQS“ØÈ“ÑPÕSÓ—ÓSÑQ’QQS“ØƒB‹H
ŠÛÛ[XXÚpìÛˆ^XİNŠŠˆİYÙHÙ[Xİ]›ËÛÛ[Z]Ü\Ú0î›šXÛËÛÛ™š\›X\ˆ]YHPQHÜšYÚ[‹Ù\Ø\œ›ÛØÛÚ[˜ÚY[‹ÛÛœİ[\ˆ[]X[]HØ]H[ÒHX›XØYÈHXİX[^˜\ˆ\İH\İYÈ0î›šXØ[Y[HÛÛˆ]šY[˜ÚXHš[X\šXKƒBƒBˆÈTÕQÈ’QÑS•H8 %ÛÜœ™XØÚpìÛˆHYZ[š\İ˜Xš[YYH°ë[˜İ[ÜÈÌˆH8 $ÍH
ÓÑŒ‹LL‹LHLŒ
CBƒB‹H
Š”˜[XHÈ˜\ÙNŠŠˆ\Ø\œ›ÛØXXŒŒNYNL™LŒMLØXYLŒ˜MLØYØÛÚ[˜ÚY[HÛÛˆÜšYÚ[‹Ù\Ø\œ›ÛØ[[šXÚX\‹ˆØ[Xš[ÜÈØØ[\ÈZ™[›ÜÈ™\Ù\˜YÜÈY\˜H[İYÙKƒB‹H
ŠÛÜœ™XØÚpìÛŠŠˆ]\]Y]X\ÈZÜ˜H™\Ù[XÚpìÛˆÛÛ™šYİ\˜X›HH˜[YYNÈ]\]Y]PØ[›ÛšXØXHHY[YYÛÛ˜XİX[ÛÛ[°î˜[ˆ›İYÚY\ËˆÙHÛÜœšYÚY\›Ûˆ[˜\šX[\È[[œÜXİÜ‹›Ü›X[^˜XÚpìÛ‹Ù\šX[^˜XÚpìÛˆH™[™\™\ˆ\˜HÛÛœÙ\˜\ˆ]\]Y]K\ØÜš\ÚpìÛ‹^]YKÜ™[ˆH[˜ÚÈHØ[\ÜÈÌˆH8 $ÍHÚ[ˆ\œÚ\İ\ˆ™\ÜY\İ\È\ØØ[\™\ÈšHXš[]\ˆ[ÛÛYÜˆKƒB‹H
ŠÛÛ˜]ÜÈ™\Ù\˜YÜÎŠŠˆØ[\ÈÌ‹Ø[\ÜÈ8 $ÍKY[KÛ]™KØ\™[˜[YYÛÛ™XÚ[Û™\ËÛÛÈXİ\˜K°ìÜ›][\ËØ]0è[ÙÛÜË›Ü]Y\ÈŒx $Ğ‹TKÜ˜XÛH[œİ]XÚ[Û˜[›ÙXØÚpìÛˆHXZ[˜Ú[ˆØ[Xš[ÜËƒB‹H
Š•™\šYšXØXÚpìÛˆœ™\ØØNŠŠˆS‘ÕST—Ñ“ĞĞSMŒ‹ÍŒˆTÔØÈS‘ÕST—Ô“ÕS‘’TÔ‘QÒTÕ–OLKÌHTÔØÈS‘ÕST—Ñ•SLKML‹ÌKMLˆTÔØÈPÒÑS‘Ñ“Ô“WÕSQUÔLÍËÌÍÈTÔØÈPÒÑS‘ÕSQUÔ—Ô‘QÒTÕ–OM‹ÍˆTÔØÈL‘WÓSÑSÔÒSLNÌNTÔØÈS•TTÔØÈ•RSÑ”“Ó•S‘TTÔØÈ•RSĞPÒÑS‘TTÔØÛÛˆY™\[˜ÚX\È^\İ[\ÎÈ˜[YYÜ™\ÈH\İXİ\˜KÙØİ[Y[XÚpìÛ‹ÜÚÚ[ÈTÔØÈÒUÑQ‘—ĞÒPÒÏTTÔØƒB‹H
ŠÛ\ÚYšXØXÚpìÛˆ[™Y[HÛ™\İNŠŠˆ’QSOP“ĞÒÑQĞÓÓ•PÕÜˆ˜[HHÛÛ˜]È™\œÚ[Û˜YÈ]YH]\›Z[™H[Ø]0è[ÙÛÈÛÛ\]X›NÈ—ÍÌÎTS‘S‘×ÒS‘TS‘S•Ô‘SUSÓSÔ‘U’QUØ\˜H[[YHÛÛ™XİYËˆ›ÈÙH[ÙYšXØ\›ÛˆØ]0è[ÙÛÜÈšHÙHYÜ™YØ\›Ûˆ]ÜÈÚ[][YÜËƒB‹H
Š“[Z]XÚ[Û™\ÎŠŠˆL‘H]][XØYËÓÜ˜XÛHKÚ[œİ]XÚ[Û˜[ÛÛ˜]È^\››È[Ø]0è[ÙÛÈHHXÙ\XÚpìÛˆ[›ÜY]\š[È›ÈZ™Xİ]YÜËˆHİZ]H˜XÚÙ[™[\XHÛÛœÙ\˜HH[Z]XÚpìÛˆ\™YYH[ÛÜšØ›ÛÚÈX]šXÙ\ÈHšY\ÙÛÜËŞ]\Ù[NÈ›ÈÙH™\İ]\°ìËƒB‹H
Š‘\İYÎŠŠˆTÔÕQWÍNSÔS—ÔS‘S‘×ÓÕÓ‘T—Ô‘U’QUØÈTÔÕQWÍNOSÔS—ÔS‘S‘×ÓÕÓ‘T—Ô‘U’QUØÈÕÓ‘T—ĞPĞÑTSÑOTS‘S‘ØÈTWÓSÑQ’QQS“ØÈÔPÓWÒS”ÕUUSÓSÓSÑQ’QQS“ØÈPRS—ÓSÑQ’QQS“ØÈ“ÑPÕSÓ—ÓSÑQ’QQS“ØÈ“Ô“UST×ÓSÑQ’QQS“ØÈUPSUWÑĞUWÔÕUTÏTS‘S‘×ĞÒXÈ’SSÔÒOTÑS—ĞÓÓSRUÔÒXƒB‹H
ŠÛÛ[XXÚpìÛˆ^XİNŠŠˆİYÙHÙ[Xİ]›Ë0î›šXÛÈÛÛ[Z]Ü\Ú[ˆÜšYÚ[‹Ù\Ø\œ›ÛØ™\šYšXØXÚpìÛˆHÒH™[[İËÛÛœİ[H0î›šXØH[]X[]HØ]H[ÒHX›XØYÈHXİX[^˜XÚpìÛˆH\ÜİY\ÈÍNÈÍNHÚ[ˆÚY\œ™KƒBƒBˆÈTÕQÈ’QÑS•H8 %ÛÜœ™XØÚpìÛˆ[]X[]HØ]HÌMÌLŒLH
ÓÑŒ‹LL‹LHNŒŒLŒ
CBƒB‹H
Š”˜[XHÈ˜\ÙNŠŠˆ\Ø\œ›ÛØXØLÍÍÌÍXÍMLÌÌXÍLMLYÙNXL˜˜ØÌØXÈØ[Xš[ÜÈØØ[\ÈZ™[›ÜÈ™\Ù\˜YÜÈY\˜H[İYÙKƒB‹H
ŠØ]\ØNŠŠˆ[›ØˆMÌÍLÍLML˜[0ìÈ[ÛÛœİZ\ˆ[˜XÚÙ[™Üœ]YH\YÙ]›ÈYÈ\ØØ\™Ø\ˆ0ë[™XÙ\ÈX[H\˜H[œİ[\ˆİ\›H˜[0ìÈY[pè\ÈH]Y]Ü°ëXHÛÛ\]HÜˆÜ›ÜÜË\Ü]ÛËŒ˜[™\˜X›KˆH]Y]Ü°ëXHH\[™[˜ÚX\ÈH›ÙXØÚpìÛˆ\ğìËƒB‹H
ŠÛÜœ™XØÚpìÛŠŠˆX[ÚXÚÈØÚÙ\ˆÛÛœÙ\˜YÈÛØœ™HÚX[˜ZÜ˜HYYX[H\ŞP›Ş\İ0è]XÛÈ™\œÚ[Û˜YËÚ[ˆ[œİ[XÚpìÛˆ\[ˆH[XYÙ[ˆ[[YNÈİ™\œšYHœHÙYİ\›ÈHÜ›ÜÜË\Ü]ÛËŒKŒHØÚÙš[HXİX[^˜YËƒB‹H
Š•™\šYšXØXÚpìÛŠŠˆ[œİ[XÚpìÛˆ[\XH[\Ü˜[]Y]Ü°ëX\ÈœHÛÛ\]\Ë[HZ[[™İ[\ˆTÔØÈZ[“‘U™[X\ÙH\œ›Ü™\ØÈ˜[YYÜ™\ÈÓÕ‹L‹ÑÓÕ‹LË\İXİ\˜KØİ[Y[XÚpìÛˆHY™ˆTÔØƒB‹H
Š”[™Y[HÛ™\İÎŠŠˆZ[ØÚÙ\ˆ™X[ÚX[ÚXÚÈ]YYH\˜HÚ]XˆXİ[ÛœÈÜœ]YHØÚÙ\ˆ›È\İ0èH\ÜÛšX›HØØ[Y[Kˆ›ÈÙHXÛ\˜HTÔÈ[Y]›È]X[]HØ]H\İH™\šYšXØ\ˆ[ÒHX›XØYËƒB‹H
Š”›İXØÚ[Û™\ÎŠŠˆTWÓSÑQ’QQS“ØÈÔPÓWÒS”ÕUUSÓSÓSÑQ’QQS“ØÈ“ÑPÕSÓ—ÓSÑQ’QQS“ØÈPRS—ÓSÑQ’QQS“ØÈÕÓ‘T—ĞPĞÑTSÑOTS‘S‘ØƒB‹H
Š‘\İYÎŠŠˆUPSUWÑĞUWÔ•S—ÒQTS‘S‘×Ó‘U×ÔÒXÈUPSUWÑĞUWÔÕUTÏTS‘S‘×ĞÒXÈ’SSÔÒOTS‘S‘×ĞÓÓSRUƒB‹H
ŠÛÛ[XXÚpìÛˆ^XİNŠŠˆİYÙHÙ[Xİ]›ËÛÛ[Z]Ü\Ú0î›šXÛË™\šYšXØXÚpìÛˆ™[[İHHÛÛœİ[Hš[X\šXH[]X[]HØ]KƒBƒBˆÈTÕQÈ’QÑS•H8 %ÛÜœ™XØÚpìÛˆ]Z\°îœ™ÚXØH\ÜİYHÍNNˆÛÛ[ZYY[ÛÛœİXİÜˆ
ÓÑŒ‹LL‹LHLNŒÎHLŒ
CBƒB‹H
Š”˜[XHÈ˜\ÙNŠŠˆ\Ø\œ›ÛØMMÌÙM˜ÌNXML˜ŒM™NLYLNLL˜˜NMØÚ[˜Ü›Ûš^˜YHÛÛˆÜšYÚ[‹Ù\Ø\œ›ÛØ[[šXÚX\‹ˆØ[Xš[ÜÈZ™[›ÜÈ™\Ù\˜YÜÈY\˜H[İYÙKƒB‹H
ŠÛÜœ™XØÚ[Û™\ÎŠŠˆØ[\ĞXİ]›Ø]YYHÚ[˜Ü›Ûš^˜YÈ˜\È[İ™\ˆØ[\ÜÎÈH[[Z[˜XÚpìÛˆ™Z[™^NÈHY]˜H™\œÚpìÛˆ\ØHÛÛÈÜÈØ[\ÜÈØ[°ìÛšXÛÜÈ0à\™XHH™\ÜÛœØX›HÈYpì[È[šY\ÙÛÎÈT‘PH›İšY[™H[X[šYšY\İÈ[œİ]XÚ[Û˜[ÈHÛÛ˜XÚpìÛˆÛÛœÙ\˜H[”ÓÓÈHX›XØXÚpìÛˆ™XÚ^˜HY]Y]ÜÈØ[°ìÛšXÛÜÈX[š\[YÜËƒB‹H
Š”YX˜\ÎŠŠˆS‘ÕST—Ñ“ĞĞSLLÌLTÔØÈS‘ÕST—Ñ•SLKMNKÌKMNHTÔØÈS•TTÔØÈ•RSÑ”“Ó•S‘TTÔØÛÛˆØ\›š[™ÜÈÛÛ›ØÚYÜÎÈPÒÑS‘Ñ“ĞĞSMKÍHTÔØÈ•RSĞPÒÑS‘Ô‘SPTÑOL\œ›Ü™\ÈÈY™\[˜ÚX\ØÈÒUÑQ‘—ĞÒPÒÏTTÔØƒB‹H
Š•ÛÜ™ŠŠˆ^YY[H^\İ[HXİX[^˜YÈH˜[YYÈ\İXİ\˜[Y[H
ÈX›\ØX]š^ˆÈš[\Ø
KˆÓÔ‘Õ’TÕPSÔ‘S‘TS“ÕÑVPÕUQÓ“×ÔÓÑ‘’PÑXÈ›ÈÙHXÛ\˜H™\šYšXØXÚpìÛˆš\İX[ƒB‹H
Š”›İXØÚ[Û™\ÎŠŠˆTWÓSÑQ’QQS“ØÈÔPÓWÒS”ÕUUSÓSÓSÑQ’QQS“ØÈ“ÑPÕSÓ—ÓSÑQ’QQS“ØÈPRS—ÓSÑQ’QQS“ØÈ“Ô“UST×ÓSÑQ’QQS“ØÈĞUSÑÔ×ÓSÑQ’QQS“ØÈÔ‘QS•PSÏS“ÕÕTÑQƒB‹H
Š“›ÈZ™Xİ]YÎŠŠˆİZ]H˜XÚÙ[™ÛÛ\]KÜ˜XÛH[œİ]XÚ[Û˜[YX˜\È]][XØY\ÈHÙ\YšXØXÚpìÛˆˆ™X[ˆ’QSOP“ĞÒÑQĞÓÓ•PÕÈ—ÍÌÎTS‘S‘×ÒS‘TS‘S•Ô‘SUSÓSÔ‘U’QUØÈ—Ô‘PSĞÑT•Q’PĞUSÓS“ÕÑVPÕUQÈÕÓ‘T—ĞPĞÑTSÑOTS‘S‘ØƒB‹H
Š”X›XØXÚpìÛˆ[™Y[NŠŠˆ’SSÔÒOTS‘S‘×ĞÓÓSRUÈ‘SSÕWÒPQÔÒOTS‘S‘×ÔTÒÈUPSUWÑĞUWÔ•S—ÒQTS‘S‘×Ó‘U×ÔÒXÈUPSUWÑĞUWÔÕUTÏTS‘S‘×ĞÒXƒB‹H
ŠÛÛ[XXÚpìÛˆ^XİNŠŠˆİYÙH^0ëXÚ]ÈHÜÈ\˜Ú]›ÜÈ›Ü[ÜËÛÛ[Z]Ü\Ú0î›šXÛË™\šYšXØXÚpìÛˆ™[[İHHÛÛœİ[Hš[X\šXH[]X[]HØ]H[ÒHš[˜[Ú[ˆÙ\œ˜\ˆ\ÜİY\ÈÍNÈÍNKƒBƒBˆÈTÕQÈ’QÑS•H8 %ÛÜœ™XØÚpìÛˆ[›Ü]Y[Èˆ[ˆ]X[]HØ]HÎŒNMH
ÓÑŒ‹LL‹LHNŒLŒ
CBƒB‹H
Š”˜[XHÈ˜\ÙNŠŠˆ\Ø\œ›ÛØNXXØÎMXÍYMLYYX™ÙÌŒÙŒMÙNY˜ŒXHÚ[˜Ü›Ûš^˜YHÛÛˆÜšYÚ[‹Ù\Ø\œ›ÛØ[\ÈH\İHÛÛ[XXÚpìÛ‹ˆØ[Xš[ÜÈØØ[\ÈZ™[›ÜÈ™\Ù\˜YÜÈY\˜H[İYÙKƒB‹H
Š‘˜[ÈÛÛ\›Ø˜YÎŠŠˆ[]X[]HØ]HÎŒNMX›Ü]YpìÈ[™Y›YÚˆÛÛˆPÒĞQÑWÒTÒÓRTÓPUÒÜœ]YH[X[šYšY\İÈÙ]°ëXH™YÚ\İ˜X˜HÜÈ\Ú\È[\š[Ü™\ÈHXÚØYÙKšœÛÛ˜HXÚØYÙK[ØÚËšœÛÛ˜ƒB‹H
ŠÛÜœ™XØÚpìÛŠŠˆÙHXİX[^˜\›Ûˆ\ÛÜÈ\Ú\ÈH[YÙ\İ›İYÚYÈ[X[šYšY\İÈH™LXÌNLX™™˜Ì™N™MØÌMLÙLXØÙŒÙLYNLMÌM˜LÍØØ™˜ØXÍ˜Ù˜X[[šY[™ÈHÛÛ\›Ø˜XÚpìÛˆ˜Z[XÛÜÙYHH[YÜšYYHÙÜÈÜÈ\˜Ú]›ÜÈXÛ\˜YÜËƒB‹H
Š•™\šYšXØXÚpìÛŠŠˆ—Ô‘Q“QÒTTÔØÈ\ØİXœš[ZY[È^]ÜšYÚ˜È]Y]Ü°ëX\ÈœHH›ÙXØÚpìÛˆH0è\˜›ÛÛÛ\]È[™\˜Xš[YY\ØÈ[TÔØÈÚ]Y™ˆKXÚXÚÏTTÔØˆHYX˜HHÛÛ˜]ÜÈˆ›ÈÛÛ\]0ìÈ[Ø\ÛÈH[Ü››ÈØØ[Üœ]YH[ÜšYÙ[ˆ[›ÜY]\š[È›È\İX˜H\ÜÛšX›NÈ\İÈ\È[ˆ›Ü]Y[È\Ü\˜YÈH[Ü››Ë›È[˜HÙ\YšXØXÚpìÛˆ]][XØYKƒB‹H
Š“›ÈZ™Xİ]YÎŠŠˆØÚÙ\ˆ™X[Ü˜XÛH[œİ]XÚ[Û˜[Ü™Y[˜ÚX[\Ëˆ]][XØYÈHXÙ\XÚpìÛˆ[›ÜY]\š[Ëˆ›ÈÙH[ÙYšXØ\›ÛˆTKÜ˜XÛK›ÙXØÚpìÛ‹XZ[˜°ìÜ›][\ÈšH™YÛ\ÈHÙYİ\šYYƒB‹H
Š‘\İYÎŠŠˆ’SSÔÒOTS‘S‘×ĞÓÓSRUÈUPSUWÑĞUWÔ•S—ÒQTS‘S‘×Ó‘U×ÔÒXÈUPSUWÑĞUWÔÕUTÏTS‘S‘×ĞQ•T—ÔTÒÈ—Ô‘PSĞÑT•Q’PĞUSÓS“ÕÑVPÕUQÈÕÓ‘T—ĞPĞÑTSÑOTS‘S‘ØƒB‹H
ŠÛÛ[XXÚpìÛˆ^XİNŠŠˆÛÛ[Z]Ü\ÚÙ[Xİ]›È0î›šXÛË™\šYšXØXÚpìÛˆ[ÒH™[[İÈHÛÛœİ[Hš[X\šXH[Y]›È]X[]HØ]HÚ[ˆÛ[™È[™Yš[šYËƒBƒBˆÈTÕQÈ’QÑS•H8 %ÛÜœ™XØÚpìÛˆ\ÜİY\ÈÍNÈÍNNˆ™\™\Ù[XÚpìÛ‹Ü™[ˆHØ›YØ]ÜšYYYØ[°ìÛšXØ\È
ÓÑŒ‹LL‹LHLŒLŒ
CBƒB‹H
Š”˜[XHÈ˜\ÙNŠŠˆ\Ø\œ›ÛØÍLÙ™YŒŒÎYL˜™NX˜ŒÙÌÙNMØÍÍ˜M˜Ú[˜Ü›Ûš^˜YHÛÛˆÜšYÚ[‹Ù\Ø\œ›ÛØ[[šXÚX\‹ˆØ[Xš[ÜÈØØ[\ÈZ™[›ÜÈ™\Ù\˜YÜÈY\˜H[İYÙKƒB‹H
Š”LNŠŠˆ™\™\Ù[XÚpìÛˆ[œİ]XÚ[Û˜[šZ˜HH›İYÚYH[ˆÜÈˆ\ØÜš\Ü™\ÎÈ[[œÜXİÜˆH]Y\İ˜HÛÛ[È[™›Ü›XXÚpìÛˆ›ÈY]X›KƒB‹H
Š”LŠŠˆÜ™[ˆš\İX[H]šX]È[pê\šXÛÈÜ™[˜Ú[˜Ü›Ûš^˜YÜÈ˜\È[İš[ZY[ÜÈHØ[Xš[ÜÈ\ÙH[[œÜXİÜÈÙ\šX[^˜XÚpìÛˆİXšY\HÜˆ™YÜ™\ÚpìÛ‹ƒB‹H
Š”LÎŠŠˆÛÛÈÜÈØ[\ÜÈØ[°ìÛšXÛÜÈHØ\\˜HX[X[\XØX›\ÈÙHX\˜Ø[ˆØ›YØ]Üš[ÜÎÈ\š]˜YÜËØ[İ[YÜË›İYÚYÜÈHš[˜İ[YÜÈ]YY[ˆÚ[ˆØ›YØ]ÜšYYY[X[˜KƒB‹H
Š”YX˜\ÎŠŠˆS‘ÕST—Ñ“ĞĞSMŒKÍŒHTÔØÈS‘ÕST—Ñ•SLKMMKÌKMMHTÔØÈL‘WÑ“Ô“WĞ•RSTLNÌNTÔØÛÛ˜HÎŒWNŒÈS•TTÔØÈ•RSÑ”“Ó•S‘TTÔØÛÛˆØ\›š[™ÜÈÛÛ›ØÚYÜÎÈ•RSĞPÒÑS‘LT”“Ô‘TØÈSQQÔ‘TÏTTÔØÈÒUÑQ‘—ĞÒPÒÏTTÔØƒB‹H
Š•ÛÜ™ŠŠˆ^YY[H^\İ[HXİX[^˜YÈH˜[YYÈ\İXİ\˜[Y[H
ÈX›\ØX]š^ˆHÈš[\Ø
KˆÓÔ‘Õ’TÕPSÔ‘S‘TS“ÕÑVPÕUQÓ“×ÔÓÑ‘’PÑXÈ›ÈÙHXÛ\˜H™\šYšXØXÚpìÛˆš\İX[ƒB‹H
Š”›İXØÚ[Û™\ÎŠŠˆTWÓSÑQ’QQS“ØÈÔPÓWÒS”ÕUUSÓSÓSÑQ’QQS“ØÈ“ÑPÕSÓ—ÓSÑQ’QQS“ØÈPRS—ÓSÑQ’QQS“ØÈ“Ô“UST×ÓSÑQ’QQS“ØÈĞUSÑÔ×ÓSÑQ’QQS“ØÈÔ‘QS•PSÏS“ÕÕTÑQƒB‹H
Š“0ë[Z]\ÎŠŠˆ’QSOP“ĞÒÑQĞÓÓ•PÕÈ—ÍÌÎTS‘S‘×ÒS‘TS‘S•Ô‘SUSÓSÔ‘U’QUØÈ—Ô‘PSĞÑT•Q’PĞUSÓS“ÕÑVPÕUQÈÕÓ‘T—ĞPĞÑTSÑOTS‘S‘ØÈ›ÈÙHÚY\œ˜[ˆ\ÜİY\ÈÍNÈÍNKƒB‹H
Š”X›XØXÚpìÛˆ[™Y[NŠŠˆ’SSÔÒOTS‘S‘×ĞÓÓSRUÈ‘SSÕWÒPQÔÒOTS‘S‘×ÔTÒÈUPSUWÑĞUWÔ•S—ÒQTS‘S‘×Ó‘U×ÔÒXÈUPSUWÑĞUWÔÕUTÏTS‘S‘×ĞÒXƒB‹H
ŠÛÛ[XXÚpìÛˆ^XİNŠŠˆİYÙHÙ[Xİ]›ÈHÜÈ\˜Ú]›ÜÈ›Ü[ÜËÛÛ[Z]Ü\Ú0î›šXÛË™\šYšXØXÚpìÛˆ™[[İHHÛÛœİ[Hš[X\šXH[]X[]HØ]H[ÒHX›XØYËƒBƒBˆÈTÕQÈ’QÑS•H8 %\ÜİYHÍŒNˆ\İXš[YYHÙ\ÚpìÛ‹\œ˜[œ]YHH™[X[™[\È
ÓÑŒ‹LL‹LHLÎŒLŒ
CBƒB‹H
Š”˜[XHÈ˜\ÙNŠŠˆ\Ø\œ›ÛØÌØYYL˜˜YNXL˜MÌYLY˜LÍX™™ÌÌLÍ™˜ÛÚ[˜ÚY[HÛÛˆÜšYÚ[‹Ù\Ø\œ›ÛØ[[šXÚX\‹ˆÙHÛÛœÙ\˜\›ÛˆY\˜H[İYÙHÙÜÈÜÈØ[Xš[ÜÈH\Y˜XİÜÈØØ[\ÈZ™[›ÜËƒB‹H
Š“LHÙ\ÚpìÛŠŠˆÙÛİ]ÛÛˆ[\Y^˜HØØ[[›YYX]K™]›ØØXÚpìÛˆ™X[[™›Ü›XYK™Xİ\\˜XÚpìÛˆ[Y›Ü™Ù\HXÛİYHH™Yœ™\Ú›Ü]YXYÈ\˜[HÚY\œ™HHÛÛÜ™[˜XÚpìÛˆ™Yœ™\ÚÛÙÛİ][ˆY[ËˆÙH™\Ù\˜[ˆ•ÕPËÛÛÚÚY\ÈÛ›KÔØ[YTÚ]K]Y]Ü°ëXK›İXÚpìÛˆH[Y[İ][œİ]XÚ[Û˜[ƒB‹H
Š“Lˆ\œ˜[œ]YNŠŠˆH]šY[˜ÚXH\İ0ìÜšXØHš[X\šXH™YÚ\İ˜HÔKMLˆÛÛ›™Xİ[Ûˆ™\]Y\İ[YYİ]˜Z›ÈXÛÜÈHÛÛ˜İ\œ™[˜ÚXKYYÛÈÛÛ™\YÈ[ˆLÜˆZY]Ø\™Kˆ›ÈÙH™\›ÙZ›È[ˆ\İHZ™XİXÚpìÛÈÙHY\XØ\›ÛˆXİ\˜\ÈÑUÛÛ˜İ\œ™[\ÈHÛÛ™šYİ\˜XÚpìÛˆHØ]0è[ÙÛÜËÚ[ˆØXÚHH™\ÜY\İ\ÈÛÛ\]Y\ÈHÛÛˆ[˜[YXÚpìÛˆ[İX\™\ˆÛÛ™šYİ\˜XÚpìÛ‹ƒB‹H
Š“LËÓMŠŠˆ\Ü\˜YÈÜİQSUHÛÛœÙ\˜YÎÈ[™\Ü\˜YÈÚYİYHÚY[™È\œ›Ü‹ˆÙÚ[ˆpìİš[Ú[ˆ™XÛÜHšZ›ÈHÛÛœİXİÜˆ\[YÈš\İX[Y[H[ˆšY]ÜÜ\İ™XÚÈÚ[ˆØ[XšX\ˆÛÛ[[˜\È\œÚ\İY\ËƒB‹H
Š”YX˜\Èœ™\ØØ\ÎŠŠˆS‘ÕST—Ñ•SLLÈ\˜Ú]›ÜÈÈKŒMŒÈTÔØÈS‘ÕST—Ñ“ĞĞSMLKÍLHTÔØÈL‘WÔÖS•UPÏM‹ÍˆTÔØÛÛ˜HÎŒWNŒ
HÙÚ[‹Ü][ËÛİ™\™›İÈ
ÈH›Ü›HZ[\ˆ™\ÜÛœÚ]™JNÈS•TTÔØÈ•RSÑ”“Ó•S‘TTÔØÛÛˆØ\›š[™ÜÈÛÛ›ØÚYÜÎÈ•RSĞPÒÑS‘Ô‘SPTÑOL\œ›Ü™\ØÈPÒÑS‘Ñ“ĞĞSÒQS•QQLMËÌMÈTÔØÈÒUÑQ‘—ĞÒPÒÏTTÔØƒB‹H
Š”İZ]H˜XÚÙ[™[\XNŠŠˆKŒÍÍTÔÈÈÈRSÈNHÒÒTHKÈÜÈÈ˜[ÜÈÛÛˆÜˆ]\Ù[˜ÚXH[^Ù[ÙšXÚX[[ˆ[ÚXÚÛİ]HÜÈNHÚÚ\È™\]ZY\™[ˆÜ˜XÛHKˆ›ÈÙHXÛ\˜H™\™HšHÙH™\İ]\°ìÈ[\˜Ú]›ÈZ™[›ËƒB‹H
Š•ÛÜ™ŠŠˆÙHXİX[^°ìÈ0î›šXØ[Y[H[^YY[H^\İ[HHÍNÈÍNHÛÛˆL8 $ÓMK0ë[Z]\Ë˜^˜Xš[YYH›İXØÚpìÛˆÛÛ˜HÛÜ\ÈHš[\ËˆÓÔ‘Ô‘S‘T—ĞSÔQÑTÏTS‘S‘×ĞUSTÈÚH›È^\İHÛÙ™šXÙK™^XÙH™YÚ\İ˜\°èH“ÕÑVPÕUQÓ“×ÔÓÑ‘’PÑXƒB‹H
Š”›İXØÚ[Û™\ÎŠŠˆTÔÕQWÍŒS“ÕÔÕT•QÈTWÓSÑQ’QQS“ØÈÔPÓWÒS”ÕUUSÓSÓSÑQ’QQS“ØÈ“ÑPÕSÓ—ÓSÑQ’QQS“ØÈPRS—ÓSÑQ’QQS“ØÈÔ‘QS•PSÏS“ÕÕTÑQÈ—Ô‘PSĞÑT•Q’PĞUSÓS“ÕÑVPÕUQÈÕÓ‘T—ĞPĞÑTSÑOTS‘S‘ØƒB‹H
Š”X›XØXÚpìÛˆ[˜Ú[Û˜[ŠŠˆÓÕTÑWĞÓÑWÔÒOYNNŒYNÙYLL™˜LMMØÎŒÈ‘SSÕWÒPQÔÒOYNNŒYNÙYLL™˜LMMØÎŒÈUPSUWÑĞUWÔ•S—ÒQMÌÌMNÈUPSUWÑĞUWÔÕUTÏRS—Ô“ÑÔ‘TÔØ[ˆHÛÛœİ[H0î›šXØHÜİ\š[Üˆ[\Úˆ[^YY[HØİ[Y[[ÙHÙ\œ˜\°èH[ˆ[ˆÛÛ[Z]Ù\\˜YÈÚ[ˆğìÙYÛÈ[˜Ú[Û˜[YXÚ[Û˜[ƒB‹H
ŠÛÛ[XXÚpìÛˆ^XİNŠŠˆX›XØ\ˆ[ÚY\œ™HØİ[Y[[XHXİX[^˜YË™\šYšXØ\ˆ[ÒH™[[İÈH\ÙHÛÛ[Z]HÛÛœİ[\ˆ[˜H™^ˆİH]X[]HØ]Kˆ›È[šXÚX\ˆ\ÜİYHÍŒšHXÛ\˜\ˆÚY\œ™HHÍŒHÚ[ˆXÙ\XÚpìÛˆ[›ÜY]\š[ËƒBƒBˆÈTÕQÈ’QÑS•H8 %ÛÜœ™XØÚpìÛˆ[›Üœ˜YÈH™\œÚ[Û™\ÈH]Y]Ü°ëXHœH
ÓÑŒ‹LL‹LHLÎHLŒ
CBƒB‹H
Š”˜[XHÈ˜\ÙHÈğìÙYÛÎŠŠˆ\Ø\œ›ÛØÈ˜\ÙHYMÌM˜ÙXÌMMMXMXMŒÍLXÙØMŒÍMNÈğìÙYÛÈX›XØYÈ[ˆÙYLMYX™[[İÈ™\šYšXØYËƒB‹H
ŠØ]\ØHÛÛ\›Ø˜YNŠŠˆ\Üpê\ÈH[ˆSUH^]ÜÛË[ÛÛ\Û™[HÛÛœİ[X˜HHY]›È[Q[[Z[˜YÈ\˜HØ[™\ˆ[ˆ\Ü\˜YËˆ[Ù\šYÜˆ™\ÜÛ™0ëXHÛÜœ™Xİ[Y[HİXØÙ\ÜÎ™˜[ÙX\˜H[™Xİ\œÛÈ]\Ù[NÈ[›Ø›[XH\˜HHXİ\˜H™Y[™[Hš\ÚX›HÛÛ[È\œ›Üˆ[ˆ]•ÛÛË›È[˜H[[Z[˜XÚpìÛˆ˜[YKƒB‹H
ŠÛÜœ™XØÚpìÛŠŠˆ[0ê^]È[SUH\ÈHÛÛ™š\›XXÚpìÛˆHRNÈÙH[[Z[°ìÈ[ÑUÜİ\š[Ü‹ˆ[L‘HÛÛœÙ\˜H[™XY˜XÚÈ\™XİÈHÛÛ\YX˜H]YH[˜]™YØYÜˆ›ÈYØH\ØHÛÛXÚ]YˆZ[š[X]Ú\ğìÈHLKŒŒXHLKŒØÈXÚØYÙK[ØÚËšœÛÛ˜H—ÔPWÔPÒĞQÑWÓPS’Q‘TÕšœÛÛ˜Y\›ÛˆÚ[˜Ü›Ûš^˜YÜËƒB‹H
Š‘]šY[˜ÚXHØØ[ŠŠˆœH]Y]K[ÛZ]Y]L[™\˜Xš[YY\ØÈ—ÔPÒĞQÑWÒS•QÔ’UOTTÔØÈ—ÔPÒĞQÑWÔÒLMMÙ™˜NMÙY˜ÎNLŒÍYYÙLNÌ˜ÙX™ŒÙÌÌ™˜ÙXLYY˜ŒÍØÙNL˜ÈÚ]Y™ˆKXÚXÚÏTTÔØ[\È[ÛÛ[Z]ƒB‹H
Š“[Z]XÚpìÛŠŠˆ›ÈÙHXÛ\˜[ˆ[š]\šX\Ë[Z[šHL‘HØØ[\ÈÛÛ[ÈTÔÈÜœ]YHœHÚXØœH[œİ[[˜ÛÛ˜\›ÛˆP•TÖX[ˆ›ÙWÛ[Ù[\ËÜØ\ÜËY[X™YY]Ú[ŒÌ‹^XšYÈ[Ù\šYÜˆ[™İ[\ˆXİ]›ÎÈ[0è\˜›Û]YY0ìÈ\˜ÚX[H›Ü]YpìÈXÛÛX]Ú[Z[\ˆ[š]]\İH^]ÜšYÚˆ›ÈÙH]]šY\›Ûˆ›ØÙ\ÛÜÈ[›ÜY]\š[ËƒB‹H
Š”›İXØÚ[Û™\ÎŠŠˆTWÓSÑQ’QQS“ØÈÔPÓWÒS”ÕUUSÓSÓSÑQ’QQS“ØÈ“ÑPÕSÓ—ÓSÑQ’QQS“ØÈPRS—ÓSÑQ’QQS“ØÈ“Ô“UST×ÓSÑQ’QQS“ØÈĞUSÑÔ×ÓSÑQ’QQS“ØÈTÔÕQWÍŒS“ÕÔÕT•QÈÕÓ‘T—ĞPĞÑTSÑOTS‘S‘ØƒB‹H
ŠÒNŠŠˆUPSUWÑĞUWÔ•S—ÒQTS‘S‘×Ó‘U×ÔÒXÈUPSUWÑĞUWÔÒOXÙYLMYXÈUPSUWÑĞUWÔÕUTÏTS‘S‘×ĞÒXÈ›ÈÙHXÛ\˜H™\™H\İH™\šYšXØ\ˆ[[ˆ™[[İÈ^XİËƒB‹H
ŠÛÛ[XXÚpìÛŠŠˆY\ˆ[˜H™^ˆ[]X[]HØ]H[ÒHÙYLMYXÈÚH[[›™\ˆÛÛ™š\›XHHÛÜœ™XØÚpìÛ‹™YÚ\İ˜\ˆİH]šY[˜ÚXHÚ[ˆÙ\œ˜\ˆ\ÜİY\ÈšHXÛ\˜\ˆXÙ\XÚpìÛˆ[›ÜY]\š[ËƒBƒBˆÈTÕQÈ’QÑS•H8 %ÛÜœ™XØÚpìÛˆ[]X[]HØ]HÌÌLLŒLH
ÓÑŒ‹LL‹LHMŒÈLŒ
CBƒB‹H
Š”˜[XHÈ˜\ÙNŠŠˆ\Ø\œ›ÛØMŒÌÍ˜ÍÍYÍXÍŒ™MLÙNMÍÍÌÌLXŒØÚ[˜Ü›Ûš^˜YHÛÛˆÜšYÚ[‹Ù\Ø\œ›ÛØˆØ[Xš[ÜÈØØ[\ÈZ™[›ÜÈ™\Ù\˜YÜÈY\˜H[İYÙKƒB‹H
ŠØ]\ØHÛÛ\›Ø˜YNŠŠˆ[›ØˆMMM˜™XÚ^°ìÈZ[š[X]ÚLKŒØÜˆ\›X[™XÙ\ˆ[ˆ[˜[™ÛÈ[™\˜X›NÈ[]Y]ÛÛ\]ÈY[YšXğìÈY[pè\ÈÜĞŒŒKŒØ[™\˜X›Kˆ[X›ÜÈY\›ÛˆY™XİÜÈH\[™[˜ÚX\Ë›È[›Üœ˜YÈH›Ü›][\š[ÜËƒB‹H
ŠÛÜœ™XØÚpìÛŠŠˆİ™\œšY\ÈHØÚÙš[HšZ˜[ˆZ[š[X]ÚLKŒŒLHÜĞŒŒËŒXÈ[X[šYšY\İÈˆÛÛœÙ\˜H˜[YXÚpìÛˆ˜Z[XÛÜÙYÛÛˆPÒĞQÑWÔÒLMLLXÌÌ˜ÍMÍÌÙÍŒÍLLÍ™X˜LÙMŒØÌÌYY˜ÌÍÍY™™YXÙ˜XXƒB‹H
Š”YX˜\ÎŠŠˆ”WĞUQUÔ“ÑPÕSÓTTÔØÈ”WĞUQUÑ•STTÔØÈ—ÔPÒĞQÑWÒS•QÔ’UOTTÔØÈÒWĞÓÓ•PÕÕTÕÏMKÍHTÔØÈÒUÑQ‘—ĞÒPÒÏTTÔØˆ—Ô‘Q“QÒÓĞĞSP“ĞÒÑQÔVUÔ’QÒÓ“ÕÒS”ÕSQÜˆ›ÙWÛ[Ù[\Ø\˜ÚX[È›ÈÙHXÛ\˜[ˆYX˜\È[™İ[\‹ÑL‘HÛÛ[ÈTÔÈØØ[ƒB‹H
Š”›İXØÚ[Û™\ÎŠŠˆTWÓSÑQ’QQS“ØÈÔPÓWÒS”ÕUUSÓSÓSÑQ’QQS“ØÈ“ÑPÕSÓ—ÓSÑQ’QQS“ØÈPRS—ÓSÑQ’QQS“ØÈTÔÕQWÍŒS“ÕÔÕT•QÈÕÓ‘T—ĞPĞÑTSÑOTS‘S‘ØƒB‹H
Š‘\İYÎŠŠˆ’SSÔÒOTS‘S‘×ĞÓÓSRUÈUPSUWÑĞUWÔ•S—ÒQTS‘S‘×Ó‘U×ÔÒXÈUPSUWÑĞUWÔÕUTÏTS‘S‘×ĞÒXÈ›ÈÙHXÛ\˜HÙ\YšXØXÚpìÛˆšHØ]H™\™H[\ÈH™\šYšXØ\ˆ[ÒHX›XØYËƒB‹H
ŠÛÛ[XXÚpìÛˆ^XİNŠŠˆÛÛ[Z]Ü\ÚÙ[Xİ]›È0î›šXÛËÛÛ™š\›X\ˆÒH™[[İÈHÛÛœİ[\ˆ[˜H™^ˆ[]X[]HØ]H^XİÈÚ[ˆÛ[™È[™Yš[šYËƒBƒBˆÈTÕQÈ’QÑS•H8 %\ÜİYHÍŒNˆÛÜœ™XØÚpìÛˆš[˜[MŒKPKÔMŒKP‹ÑMŒKPÈ
ÓÑŒ‹LL‹LHMMLŒ
CBƒB‹H
Š”˜[XHÈ˜\ÙNŠŠˆ\Ø\œ›ÛØM™ŒLXLÌNXÍMÍØØŒMŒMLMÙXÌLÙM˜˜\ÙHÛÛXÚ]YHÜˆ[›ÜY]\š[ËˆØ[Xš[ÜÈH\Y˜XİÜÈZ™[›ÜÈ™\Ù\˜YÜÈY\˜H[İYÙKƒB‹H
Š”MŒKPNŠŠˆÛÛÜ™[˜XÚpìÛˆHÙÛİ]™Yœ™\ÚHÙÚ[ˆYYX[H0ê\ØØKÙ\İYÈHÚY\œ™HÛÛ\\YÎÈ[\Y^˜HØØ[[›YYX]NÈ\Ü\˜HHÜ\˜XÚ[Û™\È[ˆY[ÎÈÛ\ÚYšXØXÚpìÛˆ^0ëXÚ]HH™]›ØØXÚpìÛÈ™\ÜY\İ\È\™0ëX\ÈHÙÚ[ˆ\ØØ\Y\ËƒB‹H
Š”MŒKPŠŠˆXİ\˜\ÈÚ[™ÛKY›YÚHÛÛ™šYİ\˜XÚpìÛ‹›Û\ËÛZ[š[ÜÈHpìÙ[ÜÈZ\ÛY\ÈÜˆ0ê\ØØHHÙ\ÚpìÛÈ™\ÜY\İ\ÈH[˜HY[YY[\š[Üˆ›ÈÙH[™YØ[ˆšHXİX[^˜[ˆ[\İYÈXİX[ƒB‹H
Š‘MŒKPÎŠŠˆL‘HHSUHÛÛœÙ\˜HHØœÙ\˜XÚpìÛˆ\İH™[ØYÜ™X\\\˜HHÛÛ™š\›XHÙ\›ÈÑUÙ›Ü›][\š[ÜËŞÚYX\ÙH[˜]™YØYÜÈ[™XY˜XÚÈ\™XİÈÚYİYHÙ\\˜YÈH›ÈÙH™Z[›ÙZ›È[ˆHRKƒB‹H
Š”YX˜\È›ØØ[\ÎŠŠˆS‘ÕST—Ñ“ĞĞSMM‹ÍMˆTÔØÈS•TTÔØÈ•RSÑ”“Ó•S‘TTÔØÈPÒÑS‘Ñ“ĞĞSÒQS•QQLMËÌMÈTÔØÈS‘ÕST—Ñ•SLLÈ\˜Ú]›ÜÈÈKŒMTÔØÈÒUÑQ‘—ĞÒPÒÏTTÔØƒB‹H
Š”™YÜ™\ÚpìÛˆ[YÜ˜[ŠŠˆL‘ONHTÔÈÈÈRSÈMHÒÒTÈ˜[ÜÈ[Z]YÜÈHš]0èXÛÜ˜KØ\™ØHH\İ\ÈHÜÈ\ØÙ[˜\š[ÜÈš\İX[\ËÕPU™Y^\İ[\ËÙY\˜H[[Ø[˜ÙKˆ›ÈÙHX\]Z[[ˆšHÙHXÛ\˜[ˆ™\™\ËƒB‹H
Š•ÛÜ™ŠŠˆ^YY[H^\İ[HXİX[^˜YÈH˜[YYÈ\İXİ\˜[Y[H
X›\Øš[\ÈÍ‹ËLMWX
KˆÓÔ‘Ô‘S‘T—ĞSÔQÑTÏS“ÕÑVPÕUQÓ“×ÓÑ‘’PÑXÈ›È^\İHÙ™šXÙKÓXœ™SÙ™šXÙH\ÜÛšX›H\˜H™[™\ˆš\İX[ƒB‹H
Š”›İXØÚ[Û™\ÎŠŠˆTÔÕQWÍŒS“ÕÔÕT•QÈTWÓSÑQ’QQS“ØÈÔPÓWÒS”ÕUUSÓSÓSÑQ’QQS“ØÈ“ÑPÕSÓ—ÓSÑQ’QQS“ØÈPRS—ÓSÑQ’QQS“ØÈ“Ô“UST×ÓSÑQ’QQS“ØÈĞUSÑÔ×ÓSÑQ’QQS“ØÈÔ‘QS•PSÏS“ÕÕTÑQÈÕÓ‘T—ĞPĞÑTSÑOTS‘S‘ØƒB‹H
Š‘\İYÈHX›XØXÚpìÛŠŠˆ’SSÔÒOY™ÙMXØÙYŒYŒŒŒŒÙÍMÍMMØÈ‘SSÕWÒPQÔÒOY™ÙMXØÙYŒYŒŒŒŒÙÍMÍMMØÈUPSUWÑĞUWÔ•S—ÒQMÍÌÎMNÍX
ĞXİ[Ûœ×JÎ‹ËÙÚ]X‹˜ÛÛKÚ›YZšXLÌKÔ’QTÑÓ×ÓUQËØXİ[ÛœËÜ[œËÍÍÌÎMNÍJJNÈUPSUWÑĞUWÔÒOY™ÙMXØÙYŒYŒŒŒŒÙÍMÍMMØÈUPSUWÑĞUWÔÕUTÏTS‘S‘×ĞÒX
[—Ü›ÙÜ™\ÜØ
H[ˆHÛÛœİ[HÜİ\š[Üˆ[\ÚƒB‹H
ŠÛÛ[XXÚpìÛˆ^XİNŠŠˆ\Ü\˜\ˆHš[˜[^˜XÚpìÛˆ›Ü›X[[]X[]HØ]HÚ[ˆXÛ\˜\ˆTÔÈ[XÚ\YÎÈ›È[šXÚX\ˆ\ÜİYHÍŒšHÙ\œ˜\ˆ\ÜİYHÍŒHÚ[ˆXÙ\XÚpìÛˆ[›ÜY]\š[ËƒBƒBˆÈTÕQÈ’QÑS•H8 %\ÜİYHÍŒNˆ™YÜ™\ÚpìÛˆL‘H\İXš[^˜YH
ÓÑŒ‹LL‹LHMNŒŒLŒ
CBƒB‹H
Š”˜[XHÈ˜\ÙNŠŠˆ\Ø\œ›ÛØMMÙ™™ŒY˜L˜ÙÙ˜M˜XÌÍXÌÙ˜Ú[˜Ü›Ûš^˜YHÛÛˆÜšYÚ[‹Ù\Ø\œ›ÛØ[[šXÚX\‹ƒB‹H
ŠØ]\ØHÛÜœ™YÚYNŠŠˆ[HTÔÈÈÈRSÈMHÒÒT™]š[È\˜H[˜HÛÛ™XÚpìÛˆHÛÛ[˜ÚpìÛˆÜˆÛÜšÙ\œÈ\˜[[ÜÈ[ˆ[Ù\šYÜˆ[™İ[\ˆØØ[ÈØYHÜ\È˜[YÈ\ğìÈ[Z™Xİ]\œÙHZ\ÛYÈÛÛˆ[ˆÛÜšÙ\‹ƒB‹H
ŠØ[Xš[ÎŠŠˆœ›Û[™Ü›X\Ü^]ÜšYÚ˜ÛÛ™šYËØšZ˜HÛÜšÙ\œÎˆXY\˜HH[›ÈHÒH\˜H]YHœH[ˆL™XÙXH]\›Z[š\İKˆ›ÈÙH™YZ™\›Ûˆ\ÜÙ\[ÛœÈšHÙH^Û^Y\›ÛˆYX˜\ËƒB‹H
Š”YX˜\Èœ™\ØØ\ÎŠŠˆL‘WÑQUSNTÔÈÈMHÒÒTÈS•TTÔØÈ•RSÑ”“Ó•S‘TTÔØÛÛˆØ\›š[™ÜÈÛÛ›ØÚYÜÎÈÒUÑQ‘—ĞÒPÒÏTTÔØƒB‹H
Š”›İXØÚ[Û™\ÎŠŠˆTWÓSÑQ’QQS“ØÈÔPÓWÒS”ÕUUSÓSÓSÑQ’QQS“ØÈ“ÑPÕSÓ—ÓSÑQ’QQS“ØÈPRS—ÓSÑQ’QQS“ØÈTÔÕQWÍŒS“ÕÔÕT•QÈÕÓ‘T—ĞPĞÑTSÑOTS‘S‘ØƒB‹H
Š‘\İYÎŠŠˆ’SSÔÒOTS‘S‘×ĞÓÓSRUÈUPSUWÑĞUWÔ•S—ÒQTS‘S‘×Ó‘U×ÔÒXÈUPSUWÑĞUWÔÕUTÏTS‘S‘×ĞÒXƒB‹H
ŠÛÛ[XXÚpìÛˆ^XİNŠŠˆX›XØ\ˆÙ[Xİ]˜[Y[HHÛÛ™šYİ\˜XÚpìÛˆH[X›ÜÈ™YÚ\İ›ÜË™\šYšXØ\ˆPQ[ÜšYÚ[‹Ù\Ø\œ›ÛØÛÛœİ[\ˆ[]X[]HØ]H^XİÈH[™YØ\ˆ[ÚY\œ™HÚ[ˆXÛ\˜\ˆXÙ\XÚpìÛˆ[›ÜY]\š[ËƒBƒBˆÈTÕQÈ’QÑS•H8 %ÛÜœ™XØÚpìÛˆ[˜[È[ˆ]X[]HØ]H
ÓÑŒ‹LL‹LHMNŒLŒ
CBƒB‹H
Š”˜[XHÈ˜\ÙNŠŠˆ\Ø\œ›ÛØNYŒMXMLÌMY™ŒÙŒÙLŒMLÍØÌ˜YNMÙÙMXÛÚ[˜ÚY[HÛÛˆÜšYÚ[‹Ù\Ø\œ›ÛØ[\ÈH\İHÛÜœ™XØÚpìÛ‹ˆØ[Xš[ÜÈZ™[›ÜÈ™\Ù\˜YÜÈY\˜H[İYÙKƒB‹H
ŠØ]\ØHÛÛ\›Ø˜YNŠŠˆ[Ø]HÍÍÍMÌ˜˜[0ìÈ[ˆÜœ]YH[\İ\Ü\˜X˜H[™YY˜XÚÈ[SUH\Üpê\ÈHYÙKœ™[ØY

XİX[™È\ÙHY[œØZ™H\[™XÙH[[Ù[\İZYÈÜˆH˜]™YØXÚpìÛ‹ƒB‹H
ŠÛÜœ™XØÚpìÛŠŠˆ[\İ˜[YH[™YY˜XÚÈ[\È[™[ØYHÛÛœÙ\˜H\Üpê\È[™[ØYHYX˜HH\œÚ\İ[˜ÚXK\™XİÈHÙ\›ÈÑUœ›İÜÙ\ˆ[›Ü›][\š[È[[Z[˜YËˆ›ÈÙH[ÙYšXğìÈğìÙYÛÈ[˜Ú[Û˜[ÙYİ\šYYšH[›Z›ÈSUKƒB‹H
Š”YX˜\ÎŠŠˆVUÔ’QÒÒÓTÕTTÔØÈS‘ÕST—Ñ•SLLMÌLMTÔØÈS•TTÔØÈ•RSÑ”“Ó•S‘TTÔØÛÛˆØ\›š[™ÜÈÛÛ›ØÚYÜÎÈÒUÑQ‘—ĞÒPÒÏTTÔØˆÔ‘PSÓÔPÓWÖOS“ÕÑVPÕUQÓĞĞSÓ“×ĞTWÓÔPÓXÜœ]YH›È\İX˜[ˆ\ÜÛšX›\ÈÜÈY\ÜÈØØ[\ÈŒÍLËƒB‹H
Š”›İXØÚ[Û™\ÎŠŠˆTÔÕQWÍŒS“ÕÔÕT•QÈTWÓSÑQ’QQS“ØÈÔPÓWÒS”ÕUUSÓSÓSÑQ’QQS“ØÈ“ÑPÕSÓ—ÓSÑQ’QQS“ØÈPRS—ÓSÑQ’QQS“ØÈÔ‘QS•PSÏS“ÕÕTÑQÈÕÓ‘T—ĞPĞÑTSÑOTS‘S‘ØƒB‹H
Š‘\İYÎŠŠˆ’SSÔÒOTS‘S‘×ĞÓÓSRUÈUPSUWÑĞUWÔ•S—ÒQTS‘S‘×Ó‘U×ÔÒXÈUPSUWÑĞUWÔÕUTÏTS‘S‘×ĞÒXˆ[[ˆ™]š[ÈÍÎÎXÙYİpëXH[ˆZ™XİXÚpìÛÈ›ÈÙHXÛ\˜HTÔËƒB‹H
ŠÛÛ[XXÚpìÛˆ^XİNŠŠˆX›XØ\ˆÙ[Xİ]˜[Y[HHYX˜HH[X›ÜÈ™YÚ\İ›ÜËÛÛ™š\›X\ˆPQ[ÜšYÚ[‹Ù\Ø\œ›ÛØY[YšXØ\ˆ[[ˆ[ÒHš[˜[H™\Ü\ˆİH\İYÈ™X[Ú[ˆÙ\œ˜\ˆH\ÜİYHÍŒHšHH\ÜİYHÍŒƒBƒBˆÈTÕQÈ’QÑS•H8 %\ÜİYHÍŒNˆÚY\œ™Hš[˜[[›İØÛÛÈHÙ\ÚpìÛˆ
ÓÑŒ‹LL‹LHŒLÈLŒ
CBƒB‹H
Š”˜[XHÈ˜\ÙNŠŠˆ\Ø\œ›ÛØÙŒL™ØÎMÎÎMXL™ŒYØÌX˜Œ˜YØˆÜÈØ[Xš[ÜÈH\Y˜XİÜÈZ™[›ÜÈ\›X[™XÙ[ˆY\˜H[İYÙKƒB‹H
Š”MŒKPNŠŠˆÚY\œ™HÛÛ\\YÈÛÛˆYpì[Ë]YÈHÛÛ˜Ù\ÚpìÛÈ™Xİ\\˜XÚpìÛˆÙYİ\˜HH\İYÜÈpê\™˜[›ÜÈÛÛ[ÈØØ[[Û›XÈ™XÛÛ˜Ú[XXÚpìÛˆ^0ëXÚ]HHÙ\šYÜˆ[\È[ÙÚ[ˆÜİ\š[ÜÈÛÛÜ™[˜XÚpìÛˆHÜÈ\İpìX\ÈHX™\˜XÚpìÛˆ[ˆYÙZYXÈÚ[ˆ™]›ØØXÚpìÛˆšXİXÚXHÜˆ[Y[İ]ƒB‹H
Š”MŒKPŠŠˆÙÚ[‹Ü™Yœ™\ÚH\XØXÚpìÛˆ\ğë[˜Ü›Û˜H[ÙÛÈ™\šYšXØ[ˆ0ê\ØØHHÙ\ÚpìÛˆÛÛ\\YHHÙXİY[˜ÚXHØØ[[\ÈH\ØÜšXš\ˆ\İYÎÈ\È™\ÜY\İ\ÈØœÛÛ]\È›ÈYY[ˆ™X[š[X\ˆšHÛØœ™Y\ØÜšXš\ˆİ˜HY[YYƒB‹H
Š”YX˜\ÎŠŠˆS‘ÕST—Ñ“ĞĞSMNÍNTÔØÈS‘ÕST—Ñ•SLL\˜Ú]›ÜÈÈKMÍHTÔØÈS•TTÔØÈ•RSÑ”“Ó•S‘TTÔØÛÛˆØ\›š[™ÜÈÛÛ›ØÚYÜÎÈ—ÔQÒSUSÓ—Ñ“ĞĞSM‹ÍˆTÔØÈÒUÑQ‘—ĞÒPÒÏTTÔØƒB‹H
Š”™YÜ™\ÚpìÛˆØœÙ\˜YNŠŠˆ[˜Hš[Y\˜HÛÜœšYH[YÜ˜[]›È[ˆ[Y[İ]Z\ÛYÈ[ˆ‹\YÚ[˜][Û‹œ™YÜ™\ÜÚ[Û‹œÜXËØÈH›ØØ[\ğìÈ‹ÍˆHH™\]XÚpìÛˆ[YÜ˜[ÛÛ\]H\ğìÈKMÍKÌKMÍKˆ›ÈÙHØ[XšpìÈ\ØHYX˜HšHÙH™YZ›ÈİH[Y[İ]ƒB‹H
Š‘Øİ[Y[XÚpìÛŠŠˆ^YY[HÛÜ™^\İ[HXİX[^˜YÎÈ\İXİ\˜H˜[YYHÛÛˆX›\Øš[\ÈÍ‹ËLMWXHL0è\œ˜Y›ÜËˆÓÔ‘Ô‘S‘T—ĞSÔQÑTÏS“ÕÑVPÕUQÓ“×ÓÑ‘’PÑXÜœ]YH›È^\İHÛÙ™šXÙK™^XšHÚ[ÛÜ™™^X[ˆ[[Ü››ËƒB‹H
Š‘]šY[˜ÚXH[™Y[NŠŠˆ—Ô‘PSĞÑT•Q’PĞUSÓS“ÕÑVPÕUQÈUUWÔÑT•‘T—Ô‘U“ĞĞUSÓS“ÕÑVPÕUQÈH]šY[˜ÚXHÚ[0ê]XØH[ÛY[H›Èİ\İ]^YHHÛÛ\›Ø˜XÚpìÛˆ]][XØYHÛÛˆÜ˜XÛHKˆÕÓ‘T—ĞPĞÑTSÑOTS‘S‘ØƒB‹H
Š”›İXØÚ[Û™\ÎŠŠˆTÔÕQWÍŒÔÕT•P“ĞÒÑQÕS•SÍŒWĞPĞÑTQÈTWÓSÑQ’QQS“ØÈÔPÓWÒS”ÕUUSÓSÓSÑQ’QQS“ØÈ“ÑPÕSÓ—ÓSÑQ’QQS“ØÈPRS—ÓSÑQ’QQS“ØÈ“Ô“UST×ÓSÑQ’QQS“ØÈĞUSÑÔ×ÓSÑQ’QQS“ØÈ“Ô“WÑSUWÔ‘QÔ‘TÔÒSÓS“ÕÕÕPÒQÈÔ‘QS•PSÏS“ÕÕTÑQƒB‹H
Š‘\İYÈHX›XØXÚpìÛŠŠˆ’SSÔÒOTS‘S‘×ĞÓÓSRUÈUPSUWÑĞUWÔ•S—ÒQTS‘S‘×Ó‘U×ÔÒXÈUPSUWÑĞUWÔÕUTÏTS‘S‘×ĞÒXˆ›ÈÙHXÛ\˜HÙ\YšXØXÚpìÛˆšHØ]H™\™H[\ÈH™\šYšXØ\ˆ[ÒH™[[İÈ^XİËƒB‹H
ŠÛÛ[XXÚpìÛˆ^XİNŠŠˆİYÙHÙ[Xİ]›ÈHÜÈ\˜Ú]›ÜÈ›Ü[ÜËÛÛ[Z]Ü\ÚHÜšYÚ[‹Ù\Ø\œ›ÛØÛÛ™š\›X\ˆYİX[YØØ[Ü™[[İKÛÛœİ[\ˆ[˜H™^ˆ[]X[]HØ]H[ÒHš[˜[H[™YØ\ˆ[\İYÈ™X[H™]š\ÚpìÛˆ[›ÜY]\š[ËƒBƒBˆÈTÕQÈ’QÑS•H8 %\ÜİYHÍŒˆ[YÜšYY[œİ]XÚ[Û˜[HˆØ[\ÜÈHÍ°ìÜ›][\È
ÓÑŒ‹LL‹LHŒÎMÈLŒ
CBƒB‹H
Š”˜[XHÈ˜\ÙNŠŠˆ\Ø\œ›ÛØÌYNYXŒYŒXØYLÎLNMYNM™™˜˜M™˜MMÍLŒLXÚ[˜Ü›Ûš^˜YHÛÛˆÜšYÚ[‹Ù\Ø\œ›ÛØ[[šXÚX\‹ˆÙH™\Ù\˜[ˆH[[Z[˜XÚpìÛˆ˜\İ™XYHHX]šXÙ\ÈHšY\ÙÛÜËŞHÜÈ\Y˜XİÜÈØØ[\ÈZ™[›ÜÈY\˜H[İYÙKƒB‹H
Š]]Üš^˜XÚpìÛŠŠˆTÔÕQMŒÔÕT•PUUÔ’V‘QÕPÒ’PĞSÔĞÓÔXÈ[›ÜY]\š[È]]Üš^°ìÈ]˜[˜\ˆÚ[ˆ\Ü\˜\ˆ[ÚY\œ™HHÍŒKˆTÔÕQMŒOSÔS˜È›ÈÙHY^˜Û\›Ûˆİ\È™[X[™[\ÈHÙ\ÚpìÛ‹ƒB‹H
ŠÛÜœ™XØÚ[Û™\ÎŠŠˆÕPÈÙH›Ü›X[^˜HÜˆØ]0è[ÙÛÈ
T‘POQÕPØÈ’TÒ×ÕTOUPØ
HÛÛˆ˜Z[XÛÜÙYÈŒLÛÛœİ[YH[›ÛXœ™HÙšXÚX[“ÓT—Ô’QTÑÓÔË”’QWÓ“ÓP”‘XYYX[HÛÛ^ÈÙ\šYÜˆH›ÈXÙ\H[YXØÚpìÛˆ\ÙH™\ÜY\İ\ÎÈÜÈ™Xğè[İ[ÜÈÛØ™\›˜YÜÈHÛÛ›Û\È™]][^˜[ˆ\ÙHÛÛ^ÎÈ[Ù[XİÜˆœ›Û[™›È[™[H[™\İ[YÈŒLÈX›XØXÚpìÛˆÙ[˜[^YÙH\šYY^XİHÛÛˆ“ÓT—Ñ“Ô“USWÕTÓÔØÈY[YY\ÈHØ[\ÜÈ›ÈYY[ˆÛÛ\Ú[Û˜\‹ƒB‹H
Š”YX˜\ÎŠŠˆPÒÑS‘Ñ“ĞĞSNKÎHTÔØÈPÒÑS‘ÓPU’PÑT×Ñ’ST‘QNÈTÔÈÈLÒÒTÜ˜XÛHHÈRSÈS‘ÕST—Ñ“ĞĞSMËÍÈTÔØÈS‘ÕST—ÓPU’PÑTÏMŒ\˜Ú]›ÜÈÈŒˆTÔØÈS•TTÔØÈ•RSÑ”“Ó•S‘TTÔØÛÛˆØ\›š[™ÜÈÛÛ›ØÚYÜÎÈ•RSĞPÒÑS‘Ô‘SPTÑOL\œ›Ü™\ØÈÒUÑQ‘—ĞÒPÒÏTTÔØƒB‹H
Š“[Z]XÚ[Û™\ÎŠŠˆÔPÓWÖWÑL‘OS“ÕÑVPÕUQÈ]˜[XXÚpìÛˆÚ[0ê]XØHÛÛ\]HHÙZ\È›Ü]Y\Ë™XÛÛ˜Ú[XXÚpìÛˆ‹Î‹\šYY‹Ñ^Ù[HL‘H]][XØYÈ]YY[ˆ[™Y[\ËˆÜÈÜ\ÜÈ[\[ÜÈ]YH\[™[ˆ[ÛÜšØ›ÛÚÈÙšXÚX[›ÈÙHZ™Xİ]\›Ûˆ[ˆ[š[›È›ØØ[È[ÛÜšØ›ÛÚÈZ™[›È›ÈÙH™\İ]\°ìËˆÓÔ‘Ô‘S‘T—ĞSÔQÑTÏS“ÕÑVPÕUQÓ“×ÓÑ‘’PÑXÜœ]YH›È^\İHÛÙ™šXÙK™^XØÚ[ÛÜ™™^X\ÜÛšX›KƒB‹H
Š•ÛÜ™ŠŠˆÙHXİX[^°ìÈ[0î›šXÛÈ^YY[H^\İ[H^YY[WÒ\ÜİYWÍNĞÛÛœİXİÜ—Õ[š]™\œØ[Î—ĞØ[\ÜË™ØŞÈ˜[YXÚpìÛˆ\İXİ\˜[ˆHX›\Øš[\ÈÍ‹ËLMKLWXLNH0è\œ˜Y›ÜØÙXØÚpìÛˆ\ÜİYHŒ™\Ù[Kˆ›ÈÙHÜ™pìÈ^YY[H\XØYËƒB‹H
Š”›İXØÚ[Û™\ÎŠŠˆTWÓSÑQ’QQS“ØÈÔPÓWÒS”ÕUUSÓSÓSÑQ’QQS“ØÈ“ÑPÕSÓ—ÓSÑQ’QQS“ØÈPRS—ÓSÑQ’QQS“ØÈ“Ô“UST×ÓSÑQ’QQS“ØÈĞUSÑÔ×ÓSÑQ’QQS“ØÈS”ÕUUSÓSĞPÕUUSÓS“ÕĞUUÔ’V‘QÈÔ‘QS•PSÏS“ÕÕTÑQÈÕÓ‘T—ĞPĞÑTSÑOTS‘S‘ØƒB‹H
Š‘\İYÈHX›XØXÚpìÛŠŠˆ’SSÔÒOTS‘S‘×ĞÓÓSRUÈ‘SSÕWÒPQÔÒOTS‘S‘×ÔTÒÈUPSUWÑĞUWÔ•S—ÒQTS‘S‘×Ó‘U×ÔÒXÈUPSUWÑĞUWÔÕUTÏTS‘S‘×ĞÒXˆ›ÈXÛ\˜\ˆÙ\YšXØXÚpìÛˆšHØ]H™\™H[\ÈHÛÛœİ[\ˆ]šY[˜ÚXHš[X\šXH[ÒHX›XØYËƒB‹H
ŠÛÛ[XXÚpìÛˆ^XİNŠŠˆİYÙHÙ[Xİ]›ËÛÛ[Z]Ü\Ú0î›šXÛÈHÜšYÚ[‹Ù\Ø\œ›ÛØ™\šYšXØ\ˆYİX[YØØ[Ü™[[İKÛÛœİ[\ˆ[]X[]HØ]H^XİÈH[™YØ\ˆ[[™Ù™ˆL8 $ÓMˆ›È[šXÚX\ˆİ˜HXİ]˜XÚpìÛˆ[œİ]XÚ[Û˜[šHÙ\œ˜\ˆÍŒKƒBƒBˆÈTÕQÈ’QÑS•H8 %\ÜİYHÍŒHÍŒKLHHÍŒKLH
ÓÑŒ‹LL‹LˆŒˆLŒ
CBƒB‹H
Š”˜[XHÈ˜\ÙNŠŠˆ\Ø\œ›ÛØY˜Ù™YYLÙÍÌÌMŒL™LXNXYŒ™LÌ™˜ŒLÛÚ[˜ÚY[HÛÛˆÜšYÚ[‹Ù\Ø\œ›ÛØ[[šXÚX\‹ˆÙH™\Ù\˜\›ÛˆØ[Xš[ÜÈH\ÜİYHÍŒH\˜Ú]›ÜÈØØ[\ÈZ™[›ÜÈY\˜H[İYÙKƒB‹H
ŠÍŒKLNŠŠˆX\ÙHÛÛ\\YÈHÚY\œ™HH™Xİ\\˜XÚpìÛˆØØ[[Û›H™\Ù\˜YÜÎÈØZ]›ÜÛÜÙJ
XXH›ÈXÙ\H[ÚY\œ™HšYZ›ÈİX[™È[˜HY]˜H\İpìXHÛpìÈ[X\ÙKˆ™YÜ™\ÚpìÛˆÚ[0ê]XØHpìXYYKƒB‹H
ŠÍŒKLŠŠˆØ\™ØHHİX\™YÈHÛÛ™šYİ\˜XÚpìÛˆ™\šYšXØ[ˆ0ê\ØØKÜÙXİY[˜ÚXH[Xšpê[ˆ\Üpê\È[ÙÛÈ\ğë[˜Ü›Û›ÎÈ›ÈÙH[Z][ˆ™\ÜY\İ\ÈšHY™XİÜÈ\™0ë[ÜÈH[˜HÙ\ÚpìÛˆ[\š[Ü‹ˆÚ[™ÛKY›YÚÜˆÙ\ÚpìÛˆ™\Ù\˜YËƒB‹H
ŠÍŒKLÎŠŠˆ™]›ØØXÚpìÛˆH™Yœ™\ÚÚÙ[ˆZÜ˜H[™›Ü›XH[Y™XİÈ™X[[TUXÈ[Ù\šXÚ[È›È\XØH]Y]Ü°ëXHšHÛÛ™š\›XH[˜HÙYİ[™H™]›ØØXÚpìÛ‹ˆYX˜HÜ˜XÛHH™\\˜YH\˜HÚÙ[ˆ™]›ØØYË°îœÜ]YYHÜİ\š[Üˆ[HH™\^HH™]›ØØXÚpìÛˆ™XÚ^˜YËƒB‹H
Š”YX˜\ÈZ™Xİ]Y\ÎŠŠˆ[™İ[\ˆˆ\˜Ú]›ÜÈÈÍHTÔØÈ˜XÚÙ[™Y[YYNKÌNHTÔØˆÔPÓWÖWĞTOS“ÕÑVPÕUQÓ“×ÑTÔÔĞP“WÖXÈUUWÔ“ÕPÕQS“ÕÑVPÕUQÈS•Q“Ô‘ÑT–WÓ‘QĞUU‘TÏS“ÕÑVPÕUQƒB‹H
Š•ÛÜ™È]šY[˜ÚXNŠŠˆ^YY[H^\İ[HXİX[^˜YÎÈ]šY[˜ÚXHØ[š]\šXHØÜËØÙ\YšXØXÚ[Û™\ËÒTÔÕQKMŒKPÍŒKQU’QSÒPKLŒ‹LL‹L‹›YÈÓÔ‘Ô‘S‘T—ĞSÔQÑTÏS“ÕÑVPÕUQÓ“×ÓÑ‘’PÑXˆ›ÈÙHÜ™pìÈØİ[Y[ÈÛÜ™\XØYËƒB‹H
Š”›İXØÚ[Û™\ÎŠŠˆTÔÕQMŒOSÔS—ÕS•SĞPĞÑTQÈTÔÕQMŒ\™\Ù\™YÈTWÓSÑQ’QQS“ØÈÔPÓWÒS”ÕUUSÓSÓSÑQ’QQS“ØÈ“ÑPÕSÓ—ÓSÑQ’QQS“ØÈPRS—ÓSÑQ’QQS“ØÈ“Ô“UST×ÓSÑQ’QQS“ØÈĞUSÑÔ×ÓSÑQ’QQS“ØÈ“Ô“WÑSUWÔ‘QÔ‘TÔÒSÓS“ÕÕÕPÒQÈÔ‘QS•PSÏS“ÕÕTÑQÈÕÓ‘T—ĞPĞÑTSÑOTS‘S‘ØƒB‹H
Š”X›XØXÚpìÛŠŠˆ’SSÔÒOYN™ŒMYNLÍMMMŒXÍÙMŒÎLNÌ˜ØØ™ŒMY˜ØMØÈ‘SSÕWÒPQÔÒOYN™ŒMYNLÍMMMŒXÍÙMŒÎLNÌ˜ØØ™ŒMY˜ØMØÈUPSUWÑĞUWÔ•S—ÒQMNMÍMÌØÈUPSUWÑĞUWÔÒOYN™ŒMYNLÍMMMŒXÍÙMŒÎLNÌ˜ØØ™ŒMY˜ØMØÈUPSUWÑĞUWÔÕUTÏRS—Ô“ÑÔ‘TÔØ[[™Ù™‹ˆH\ÜİYHÍŒH\›X[™XÙHXšY\KƒB‹H
ŠÛÛ[XXÚpìÛˆ^XİNŠŠˆ[›ÜY]\š[ÈX™HZ™Xİ]\ˆ]][XØXÚpìÛˆ™X[ÛÛˆÜ˜XÛHH\ØØ\X›K™YØ]]›ÜÈ[Y›Ü™Ù\K™]š\ÚpìÛˆš\İX[[ÛÜ™HXÙ\XÚpìÛˆ^™\ØKˆ›È[šXÚX\ˆšHÙ\œ˜\ˆ\ÜİY\ÈY\˜HH\İH[Ø[˜ÙKƒBƒBˆÈTÕQÈ’QÑS•H8 %\ÜİYHÍŒÙ\YšXØXÚpìÛˆ›ØØ[^˜YH
ÓÑŒ‹LL‹LˆˆLŒ
CBƒB‹H
Š˜\ÙH™XÛÛ˜Ú[XYNŠŠˆÙXÍ˜MÌÍL™NXYMYNMYŒØŒ™Y˜ÍØÍXØ™X[ˆ\Ø\œ›ÛØˆ[ˆ˜\ÙHHHÜ™[ˆŒLLLŒTÕPĞÑTÔØˆ[ˆHH˜\ÙHÜİ\š[ÜˆHÍŒHLLNNMTÕPĞÑTÔØƒB‹H
ŠÍŒLKĞÍŒLŠŠˆ[X[šYšY\İÈH[™YÚ\İ›È[™İ[\ˆXÜ™Y][ˆˆY[YY\Ëˆ[ÛÜšØ›ÛÚÈÙšXÚX[ÛİZ˜YÈ[ˆ[ˆÚXÚÛİ]Z\ÛYËXÜ™Y]H‹Œ‹Ì‹Œˆ™\İ[YÜËˆ[˜XÚÙ[™™\šYšXØH[[˜ÚpìÛˆÙ[˜[H\šYY‘T—Ò”ÓÓ‹Ñ•TÈ[\ÈHØ[İ[\ˆHX›XØ\‹ˆŒLØY[™H[›ÛXœ™HXY\İ›ÈH\\ˆHH°ìÜ›][HX›XØYHÚ[ˆ\[™\ˆH^™\ÚpìÛˆ[X™XšYKƒB‹H
ŠÍŒLËĞÍŒLĞÍŒLNŠŠˆÜÈÛ˜\ÚİÈX™[ˆ[™\ˆ[ˆ^™\ÛËˆ[™İ[\ˆYH˜[Ü™\È\š]˜YÜÈ›İYÚYÜÈHXšXØHØ[\ÜÈÜˆY[YYˆH›ŞYXØÚpìÛˆÌ¸ $ÎÛÛœÙ\˜HHÜÚXÚpìÛˆHH\ÛØÚXXÚpìÛˆH]šY[˜ÚX\ÈÜˆÛÛ›Ûˆ’QSOP“ĞÒÑQĞÓÓ•PÕ\İHXÜ™Y]\ˆØ]0è[ÙÛÈHÛ˜\ÚİHØ\\˜KƒB‹H
Š”YX˜\ÈØØ[\ÎŠŠˆÈ˜XÚÙ[™›ØØ[\ËKŒÎNH˜XÚÙ[™TÔËÌNHÒÒTÜ˜XÛKÌRSKŒMÎH[™İ[\ˆTÔËˆ[Z[ÈH˜[YYÜ™\ÈHÛÛ˜]È\›Ø˜YÜËˆ[^]ÜšYÚØØ[™YÚ\İ°ìÈ™]‘T”—Ó‘UÓÔ’×ĞPĞÑTÔ×ÑS’QQˆ[ÒH˜\ÙHXÜ™Y]HÜ˜XÛHHH\šYYH‹Ñ^Ù[[ˆİH[Ø[˜ÙKƒB‹H
ŠÍŒL‹ĞÍŒLÎŠŠˆ[^YY[H0î›šXÛÈÛÛY[™HX]šXÙ\ÈHˆØ[\ÜÈHÍ°ìÜ›][\ËˆÛÜ™ŒLÈ^Ü0ìÈH0èYÚ[˜\ÈHÙH™]š\Ø\›ÛˆÙ\Ëˆğã[™XÙHH]šY[˜ÚX\×J‹‹ØÙ\YšXØXÚ[Û™\ËÒTÔÕQKMŒPÍŒQU’QSÒPKLŒ‹LL‹L‹›Y
Kˆ]YY[ˆ[›Z›ÈH›ØØ[HX›XØXÚpìÛˆH[˜ÚpìÛ‹Ü\°è[Y]›ËÙ°ìÜ›][K[™XÛÜœšYÈ0î›šXÛÈHÙZ\È›Ü]Y\ËH™]š\ÚpìÛˆ[™\[™Y[HHHXÙ\XÚpìÛˆ[›ÜY]\š[ËˆH\ÜİYHÍŒÛÛœÙ\˜HÔS—ÕS•SĞPĞÑTQƒB‹H
Š”X›XØXÚpìÛŠŠˆÒHHğìÙYÛÈH]šY[˜ÚXH[ˆ[ÛÛ[Z]]YHYÜ™YØH\İH™YÚ\İ›Ëˆ™]š\Ø\ˆ[ˆ\ÜİYHÍŒ[\İYÈ[]X[]HØ]H[ÒHX›XØYËˆXİ]˜XÚpìÛˆ[œİ]XÚ[Û˜[HX›XØXÚpìÛˆH›ÙXØÚpìÛˆÚYİY[ˆ“ÕĞUUÔ’V‘QƒBƒB‹H
Š”™YÜ™\ÚpìÛˆÜ˜XÛHÜİ\š[Üˆ
NŒˆLŒ
NŠŠˆ[]X[]HØ]HLÎLŒÍXÙH]]›È[ˆH^Xİ]]˜H\İ0ìÜšXØH[Ü˜Ù[Z™H[›Ü]YHKˆ[\İHÜ˜XÛHHZÜ˜H^YÙH[›Ü›X]ÈÛÛ˜XİX[HİXœ™HÙ\›ËÜÚXÚpìÛˆ˜XğëXHHYÜ\XÚpìÛˆHÜÈ]šY[˜ÚX\ÈÜˆÛÛ›ÛˆğìÙYÛÈ[˜Ú[Û˜[ÎŒ˜Y˜ŒYXÌ˜Ù™ŒNMÙNXYY˜˜ÍXNÙŒÙNY˜ˆH˜[YXÚpìÛˆ[Y]›ÈÛÛ[Z]]YYHš[˜İ[YH[ˆH\ÜİYHÍŒƒBƒB‹H
Š”Ù\šX[^˜XÚpìÛˆ[Ø\ÛÈH˜Xğë[È
NŒHLŒ
NŠŠˆ[[ˆLNMM˜[Üİ°ìÈHÛZ\ÚpìÛˆH˜[Ü™\È[ÜÈ]YHÛÛ™šYİ\˜H[Ù\šX[^˜YÜ‹ˆÙHÛÛ\›Ø°ìÈ[ÛÛ˜]ÈHÛÛ™šYİ\˜XÚpìÛˆHÙHZ\İ0ìÈHYX˜H\˜H^YÚ\ˆ™\Ù[˜ÚXH[ÛÛ›ÛHÛZ\ÚpìÛˆH\ÈÜÈ›ÜYYY\ÈH[Ûš]Ü™[È˜XğëX\ËƒBƒBˆÈTÕQÈ’QÑS•H8 %\ÜİYHÍŒKš[ÜšYY[˜Ú[Û˜[ŒH
ÓÑŒ‹LL‹LˆLŒˆLŒ
CBƒB‹H
Š˜\ÙNŠŠˆÌL™˜XŒŒLÍÌÌÍLÙ˜LNMMÌÌ˜™L˜ÌMÌNNX[ˆ\Ø\œ›ÛØˆH[\™[˜ÚpìÛˆÛÛœÙ\˜HÍŒTKÜ˜XÛH[œİ]XÚ[Û˜[›ÙXØÚpìÛˆHXZ[˜ƒB‹H
Š‘ŒKLKÑŒKLŠŠˆÜÈØÚÈØ\ÛÜÈHÚ›ÛZ][H™\šYšXØ[ˆÚY\œ™H[™H\İpìX\Ë™Xİ\\˜XÚpìÛˆHÚY\œ™Hpê\™˜[›ÈHH™Y™[›İ˜XÚpìÛˆ[[Ü˜YK[˜Xİ]šYY\œ˜[œ]YHH\œ›Ü™\È\™0ë[ÜÈHÛÛ™šYİ\˜XÚpìÛ‹ˆ\ÈLLHYX˜\È[™İ[\ˆ›ØØ[\È[˜Û^Y[ˆ\ØØ\HH\œ›Ü™\ÈHœ˜[™[™È\™0ë[ÜËƒB‹H
Š‘ŒKLÎŠŠˆ[š^\™HHTHÛÛˆÜ˜XÛHH\ØØ\X›HÛÛ™š\›pìÈÔÔ‘‹ÚY\œ™K™XÚ^›È[™Yœ™\Ú™]›ØØYË›İXÚpìÛˆÛÛ˜İ\œ™[HH]Y]Ü°ëXHY™Xİ]˜KˆÜÈYX˜\ÈH\›Ø˜Y\Ëˆˆ[œİ]XÚ[Û˜[]YYHY\˜H[[Ø[˜ÙHH\ØH]šY[˜ÚXKƒB‹H
Š”X›XØXÚpìÛŠŠˆ[ÒHÛÛˆ\ÈÛÜœ™XØÚ[Û™\ÈÛÛY[™H[Ü™YÚ\İ›ÈŒWJ‹‹ØÙ\YšXØXÚ[Û™\ËÒTÔÕQKMŒKPÍŒKQU’QSÒPKLŒ‹LL‹L‹›Y
KˆH\ÜİYHÍŒHÛÛY[™HH™Y™\™[˜ÚXH[›]]X›HH[Xİ[Y[ˆ[]X[]HØ]H[ÒHX›XØYËƒB‹H
ŠÛÛ[XXÚpìÛŠŠˆ™]š\ÚpìÛˆ[™\[™Y[HHXÙ\XÚpìÛˆ[›ÜY]\š[ËˆÙHYšY\™H[™Yš[˜[ZY[Èš\İX[[ÛÜ™ÛÛ™›Ü›YHHHÜ™[ˆšYÙ[KˆÕÓ‘T—ÓPS•PSÕPÒ’PĞSÕTÕÏS“ÕÔ‘TUQTÕQˆH\ÜİYHÍŒH\›X[™XÙHXšY\KƒB‹H
Š”]X[]HØ]NŠŠˆLŒÌÍQRST‘XÜˆ\XØXÚpìÛˆ[š^\™HH\Ü]Y[XH[\[È[ˆÛØ™\\˜HÙ[™\˜[ˆ[š^\™H\ÈØ›YØ]Üš[È[ˆ[\ÛÈYXØYÈÜ˜XÛHHYYX[H“ÑŒWĞUUÖWÔ‘TURT‘Q]YXˆ[Xİ[Y[ˆ[ÒHš[˜[ÙH™YÚ\İ˜H[ˆH\ÜİYHÍŒKƒBƒBˆÈTÕQÈ’QÑS•H8 %\ÜİYHÍŒ™[X[™[\È[˜Ú[Û˜[\È
ÓÑŒ‹LL‹LˆLLˆLŒ
CBƒB‹H
Š˜\ÙHÚ[˜Ü›Ûš^˜YNŠŠˆ\Ø\œ›ÛØXLØÌŒYM˜ŒÙÍNLYMXNLÍXYŒÌ™LÎYX
HÜšYÚ[‹Ù\Ø\œ›ÛØ
KˆÙH™\Ù\˜\›ÛˆÜÈØ[Xš[ÜÈH[\İYÈHÍŒKƒB‹H
ŠØ[\ÈNŠŠˆ“ĞÒÑQĞÓÓ•PÕˆX[šYšY\İÈØ[°ìÛšXÛÈÓÓ•“ÓÑQ‘‘PÕU‘S‘TÔØH‹NÈØ\\˜HXÛ\˜YH\˜HŒKÌKÌHHK‹KˆH]\Ù[˜ÚXHHÛÛ›Û\È\š]˜H8 '[™^\İ[x 'H
š]™[	JHH›ÈX™HÛÛ™\\œÙH[ˆ[˜YHØ\\˜X›KˆÙYY™\œÚ[Û˜YÈÛÛÈÜ™XH[Ø]0è[ÙÛÈ°ë\ÚXÛÈĞUÑQ‘PÕU’QQĞÓÓ•“ÓÚ[ˆ[[Y[ÜÎÈ›ÈXÜ™Y]HH™[XÚpìÛˆÛÛˆÜÈÛ˜\ÚİÈØ[İ[X›\ÈX›XØYÜÈHšZ˜YÜËˆ[[X\ËÜ\˜[HğìÙYÛÈ[\ØÛÈYX˜HY[YYˆ›ÈÙH[ÙYšXØ\›ÛˆØ]0è[ÙÛÜÈšHš[™[™ÜËƒB‹H
Š•™\šYšXØXÚ[Û™\Èœ™\ØØ\ÎŠŠˆ[™İ[\ˆL\˜Ú]›ÜÈÈKNˆTÔÎÈ›Ü›X[^˜YÜˆM‹ÌMÈTÓ[TÔÎÈZ[TÔÈÛÛˆØ\›š[™ÜÈÛÛ›ØÚYÜÎÈ“‘U›ØØ[ËÍÎÈ˜[YYÜˆ›Ü]YHHL‹ÌL‹ƒB‹H
Š“0ë[Z]\ÎŠŠˆ˜XÚÙ[™YX˜\È[ÈTÔËÍRSÜˆÛÜšØ›ÛÚÈÙšXÚX[]\Ù[H[ˆ˜pë^È˜[YYÜˆˆ›ÈYÈZ™Xİ]\œÙHÜˆHZ\ÛXH™XÛÛ™XÚpìÛ‹ˆ[ÛÜšØ›ÛÚÈ˜pë^ˆ\İ0èH[[Z[˜YÈ[ˆ[ÚXÚÛİ]ØØ[H›ÈÙH™\İ]\°ìËˆÜ˜XÛHKÜX›XØXÚpìÛˆÛØ™\›˜YHHH]˜[XXÚpìÛˆÛÛ™XİYH0î›šXØHHÙZ\È›Ü]Y\ËÔ‹Ñ^Ù[“ÕÑVPÕUQˆØÚÙ\ˆÙH›Ü]YpìÈÜˆXØÙ\ÛÎÈ[Y\ÈMLŒHÜˆğëHÛÛÈ›ÈY[YšXØH[ˆH\ØØ\X›KƒB‹H
Š‘]šY[˜ÚXH][YNŠŠˆÜ™X[YXÚpìÛˆÍŒJ‹‹ØÙ\YšXØXÚ[Û™\ËÒTÔÕQKMŒPÍŒQU’QSÒPKLŒ‹LL‹L‹›Y
KˆTÔÕQMŒSÔS˜ÈH\›Ø˜XÚpìÛˆÒU[Ø]H[\š[ÜˆÛÛœÙ\˜HÛÛÈ[[Ø[˜ÙHÙ\YšXØYÈ[ˆ\ÙHÒNÈ\İH™X[YXÚpìÛˆ›ÈÙ\YšXØHÜÈ™[X[™[\ËƒB‹H
ŠÛÛ[XXÚpìÛˆ^XİNŠŠˆ™\ÛÛ™\ˆÛÛˆY[H]]Üš^˜YKİ™\œÚ[Û˜YH[ğìÙYÛËÒQHØ]0è[ÙÛÈHØ\\˜HHİH™[XÚpìÛˆÛÛˆÛ˜\ÚİÎÈZ™Xİ]\ˆX›XØXÚpìÛˆÛØ™\›˜YHHšXZ™HHÙZ\È›Ü]Y\ÈÛØœ™H[ˆ[›™\ˆÜ˜XÛHH\ØØ\X›Kˆ›ÈØØ\ˆTKÍŒK°ìÜ›][\ËØ]0è[ÙÛÜËÜ˜XÛH[œİ]XÚ[Û˜[›ÙXØÚpìÛˆšHXZ[˜ƒBƒBˆÈTÕQÈ’QÑS•H8 %\ÜİYHÍŒØ]0è[ÙÛÜÈHİX\™YÈH›Üœ˜YÜ™\È
ÓÑŒ‹LL‹LˆLNLˆLŒ
CBƒB‹H
Š˜\ÙNŠŠˆL™™MX˜ÙY™ŒLŒ™™YNÙLLŒMØYXL˜ØØX˜[XH\Ø\œ›ÛØÚ[˜Ü›Ûš^˜YHÛÛˆÜšYÚ[‹Ù\Ø\œ›ÛØ[[šXÚ[ËˆÙHX[]šY\›ÛˆY\˜H[İYÙHÜÈ\˜Ú]›ÜÈZ™[›ÜÈHH[[Z[˜XÚpìÛˆØØ[˜\İ™XYH[ÛÜšØ›ÛÚÈ˜pë^‹ƒB‹H
Š”PNŠŠˆ˜[YXÚpìÛˆÙ[pè[XØH‘KØ˜XÚÙ[™›Ü]YXHT‘PH\˜HŒKÌKÌKÛÛœÙ\˜HÙ[XØÚpìÛˆ[˜ÛÛ\]X›H^\İ[HÛÛÈÛÛ[ÈÜÚpìÛˆ\ÚXš[]YHH]Y\İ˜H\[™[˜ÚXH[™Y[NÈ›È[™[HØ]0è[ÙÛÜËˆ\İÈ[˜Û^Y[ˆ”ÓÓˆX[š\[YÈÛÛˆÛ˜\ÚİT‘PKƒB‹H
Š”PŠŠˆİX\™\ˆ›Üœ˜YÜˆ\›Z]HØ]0è[ÙÛÜÈH°ìÜ›][\È[™Y[\ÈÚ[ˆÛZ]\ˆ˜[YXÚpìÛˆH\İXİ\˜KÜÚ[^\ÎÈX›XØ\ˆÚYİYH\İšXİËˆ•TÈ[˜Û^YHÛÛÈ°ìÜ›][\ÈPÕU‘KÔP“TÒQˆ[ˆ˜[È•TÈ[ÛY[H™\šYšXØH[”ÓÓˆ\œÚ\İYÈH™\Ù\˜H[ÛÛ^ÈÚ[ˆX›XØ\‹ƒB‹H
Š”YX˜\Èœ™\ØØ\ÎŠŠˆ[™İ[\ˆÛÛ\]ÈLŒÌLŒÈÚ[˜ÛÈİZ]\È›ØØ[\ÈLÍËÌLÍÎÈ“‘U˜[YYÜˆÍÈÛÜšØ›ÛÚËØÛÛ˜]ÈˆØ[\ÜÈZ\ÛYÈKÍNÈTÓ[Ü˜ÈHZ[[™İ[\ˆTÔËˆØ\›š[™ÜÈHZ[ĞÔÔËĞÛÛ[[Û’”È^\İ[\Ëˆ[˜[È[šXÚX[Hš^\™H•TÈÙHÛÜœšYÚpìÈHH[İZ]H\ğìÎÈ›ÈÙH™YZ›È[[Y[İ][\İHÜ˜Ù[Z™\ËƒB‹H
Š‘Y[NŠŠˆ^Ù[[ÛY[H™\šYšXØYÈHÛÛÈXİ\˜H[ˆÚXÚÛİ][\Ü˜[ÒKLMˆXÌÙ˜ÌMØY™LYLÍÙ™™™˜Í™LXXLØÎŒXÍ˜ÍÍMŒLMYYXLÎXÈÜšYÚ[˜[›È[ÙYšXØYËƒB‹H
Š“0ë[Z]\ÎŠŠˆ’QSWÔTÒPĞSĞ’S‘S‘ÏP“ĞÒÑQĞÓÓ•PÕÈÓÕ‘T“‘QÔP“PĞUSÓ—ÖOS“ÕÑVPÕUQÓĞĞSÈÒVĞ“ĞÒ×ÔÒS‘ÓWÑUSPUSÓS“ÕÑVPÕUQˆTWÓSÑQ’QQS“ØÈÔPÓWÒS”ÕUUSÓSÓSÑQ’QQS“ØÈ“ÑPÕSÓ—ÓSÑQ’QQS“ØÈPRS—ÓSÑQ’QQS“ØÈ“Ô“UST×ÓSÑQ’QQS“ØÈĞUSÑÔ×ÓSÑQ’QQS“ØƒB‹H
Š”X›XØXÚpìÛŠŠˆÓÕTÑWĞÓÑWÔÒOL˜ŒÙŒXÙXY™Œ˜XXÎMLLÍÍÎNMÌ™MØÈ’SSÔÒOTS‘S‘×ÔTÒÈUPSUWÑĞUWÔ•S—ÒQTS‘S‘ØÈUPSUWÑĞUWÔÕUTÏTS‘S‘×ĞÒXˆ™]š\ÚpìÛˆÒUH\›Ø˜XÚpìÛˆ›ÜY]\š[È[™Y[\Ëˆ\ÜİYHÍŒ\›X[™XÙHXšY\KƒB‹H
ŠÛÛ[XXÚpìÛŠŠˆİYÙHÙ[Xİ]›ËX›XØ\ˆ0î›šXØ[Y[H[ˆÜšYÚ[‹Ù\Ø\œ›ÛØÛÛ™š\›X\ˆÒH™[[İÎÈ™\šYšXØ\ˆ[Ø]H^XİÈKÚH[ÛÜšÙ›İÈÈ\›Z]KÛÛ\]\ˆÜÈ\ØÙ[˜\š[ÜÈ™\İ[\È[ˆÜ˜XÛHH\ØØ\X›Kˆ›ÈÙ\œ˜\ˆÍŒ[\˜\ˆÍŒHšH]šXZ\ˆÙ\YšXØXÚpìÛˆ[YÜ˜[ÜˆÜÈ\İÈ[š]\š[ÜËƒBƒBˆÈTÕQÈ’QÑS•H8 %\ÜİYHÍŒĞULHHĞULLH
ÓÑŒ‹LL‹LˆLLˆLŒ
CBƒB‹H
Š˜\ÙHÛÛ\›Ø˜YNŠŠˆ\Ø\œ›ÛØMŒMYXYMNMXÎLÌØÌÌÍXÙ™LŒNMMX
HÜšYÚ[‹Ù\Ø\œ›ÛØ[[šXÚX\ŠKˆ[ˆ\İH\››È^HØ[Xš[ÜÈØØ[\Èpî›ˆ›ÈX›XØYÜÎÈÙH™\Ù\˜[ˆ\˜Ú]›ÜÈZ™[›ÜÈH[›Üœ˜YÈ˜\İ™XYÈ™Y^\İ[H[ÛÜšØ›ÛÚÈ[ˆH˜pë^‹ƒB‹H
ŠÛÜœ™XØÚpìÛˆœ™\ØØNŠŠˆÛÛ\]Xš[YYÙ[pè[XØHĞU[ˆœ›Û[™Ø˜XÚÙ[™ÈXH›ÈXÙ\HT‘PKŒKÌKÌH™XÚ^˜[ˆT‘PKˆØ[\ÈM\›X[™XÙHÚ[ˆ™Z[\œ™]XÚpìÛ‹ˆHÜ™XXÚpìÛˆHY]˜H™\œÚpìÛˆXH›È[™[H[Û˜\ÚİT‘PH\ÙH[˜H\İH[™İ[\ˆ\İ0è]XØNÈZ˜H[›Üœ˜YÜˆÛÛˆËÌMHÛÛ][šXØH[Ø]0è[ÙÛÈ\›Ø˜YÈ[™Y[KƒB‹H
Š•™\šYšXØXÚpìÛˆœ™\ØØNŠŠˆ[™İ[\ˆ›ØØ[MKÍMNÈ˜XÚÙ[™›Ü›][\š[Õ˜[YYÜ•\İØL‹ÍLˆ
ÛÛ\]Xš[YYØ[°ìÛšXØHLKÌLJNÈTÓ[›ØØ[HZ[[™İ[\ˆTÔÎÈ\šYYÛÜšØ›ÛÚÈŒ‹ÌŒˆH˜[YYÜˆHÛÛ˜]È‹ÎˆTÔÈ[ˆ˜pë^ˆ[\Ü˜[Z\ÛYKˆ^Ù[ÜšYÚ[˜[Ú[ˆØ[Xš[ÜÎÈÒH™\šYšXØYÈXÌÙ˜ÌMØY™LYLÍÙ™™™˜Í™LXXLØÎŒXÍ˜ÍÍMŒLMYYXLÎXƒB‹H
ŠĞULKÌŠŠˆT•PSÈ[ÛÜšØ›ÛÚÈXÜ™Y]HX›\ËÜ˜[™ÛÜÈH0è\™XHŒ‹\ÈšY\ÙÛÈL‹œ™XİY[˜ÚXKÚ[\XİÈK°êYÚ[Y[ˆËY™Xİ]šYYˆH™\ÜY\İHˆ›ÈXÜ™Y]HÜˆÙ\\˜YÈ\ÈÍH0è\™X\È™\ÜÛœØX›\ÈšH[Ø]0è[ÙÛÈH[ˆ[[Y[ÈH0è\™XHÛÛœÛÛYYKšHğìÙYÛÜÈ°ë\ÚXÛÜËİ™\œÚ[Û™\È\›Ø˜Y\ËƒB‹H
ŠĞULËÌÌËÌŠŠˆ“ÕÒSTSQS•QÈX›\ÈHÔ•QXİX[\È^Û™[ˆÛÛÈXİ]›ËÚ[˜Xİ]›ËÚ[ˆÚXÛÈH\›Ø˜XÚpìÛ‹İ™\œÚ[Û˜YËˆ›ÈÙH\ØHXİ]›ÈÛÛ[Èİ\İ]]ÈH\›Ø˜YÈšHÙH]]ØpìXY[ˆÛ˜\ÚİÈ\İ0è]XÛÜËƒB‹H
ŠĞULKÌŠŠˆÛÛ\]Xš[YYÙ[pè[XØH›ØØ[TÔØÈ[‹ÚY[YY°ë\ÚXØKİ™\œÚpìÛˆ\›Ø˜YHÚYİY[ˆ[™Y[\Ëˆ’QSWÔTÒPĞSĞ’S‘S‘ÏP“ĞÒÑQĞÓÓ•PÕƒB‹H
ŠĞULKÌLÌLNŠŠˆ[›]]Xš[YYØÛÛ˜XÚpìÛˆ›È™XÙ\YšXØY\ÎÈX›XØXÚpìÛˆÛØ™\›˜YK[[YH[YÜ˜[˜]™YØYÜˆ™X[Ü˜XÛHHH]˜[XXÚpìÛˆHÙZ\È›Ü]Y\È“ÕÑVPÕUQ[ˆ\İH[\™[˜ÚpìÛ‹ˆ]šY[˜ÚXH‹Îˆ\İXİ\˜[TÔÎÈ[[YH‹ÌÍ›ÈÙ\YšXØYËƒB‹H
Š”PNŠŠˆ›ØØ[TÔËˆ
Š”PŠŠˆØ[Xš[ÜÈ[\š[Ü™\È™\Ù\˜YÜËİZ]H[YÜ˜[›È™\]YH[ˆ\İH\››ËƒB‹H
Š”›İXØÚ[Û™\ÎŠŠˆTOUSÒS‘ÑQÈS”ÕUUSÓSÓÔPÓOUSÒS‘ÑQÈPRSUSÒS‘ÑQÈ“ÑPÕSÓUSÒS‘ÑQÈ“Ô“USTÏUSÒS‘ÑQÈĞUSÑ×ÑUOUSÒS‘ÑQÈÓQS•ÕÓÔ’Ğ“ÓÒÏUSÒS‘ÑQÈTÔÕQMŒOUSÒS‘ÑQĞÓÔÑQƒB‹H
Š‘]šY[˜ÚXNŠŠˆÙ^YY[HÍŒ^\İ[WJ‹‹ØÙ\YšXØXÚ[Û™\ËÒTÔÕQKMŒPÍŒQU’QSÒPKLŒ‹LL‹L‹›Y
HHY]˜H[˜YHÜ›Û›Û0ìÙÚXØH[ˆ’UPÓÔWĞÓÓP“ÔPÒSÓ‹›YƒB‹H
Š”X›XØXÚpìÛŠŠˆ’SSÔÒOTS‘S‘×ÔÑSPÕU‘WĞÓÓSRUÈUPSUWÑĞUWÔ•S—ÒQTS‘S‘ØÈUPSUWÑĞUWÔÕUTÏTS‘S‘×ĞÒXÈ\ÜİYHÍŒ\›X[™XÙHXšY\Kˆ[ÚYİZY[H\ÛÈ\ÈX›XØ\ˆ0î›šXØ[Y[H]\ÈH\İH[\™[˜ÚpìÛ‹Y\ˆH™Y™\™[˜ÚXH™[[İHH™\šYšXØ\ˆ[Ø]H^XİÎÈHXÙ\XÚpìÛˆÒUÜ›ÜY]\š[È›ÈÙHXÛ\˜KƒB‹H
ŠÛÛ[XXÚpìÛŠŠˆ[\[Y[\ˆÛÛ˜]È™X[H™\œÚpìÛ‹Ù\İYËØ\›Ø˜XÚpìÛˆHØ]0è[ÙÛÈ\Ø[™È]]Üš^˜XÚpìÛˆH]Y]Ü°ëXH^\İ[\ÎÈ[YÜ˜\ˆİHÛÛœİ[H[ÛÛœİXİÜ‹Ú[ˆØØ\ˆ\İ0ìÜšXÛÜÎÈ™XÛÛ˜Ú[X\ˆ\[™[˜ÚX\È°ë\ÚXØ\È]]Üš^˜Y\ÈHÛÛ\]\ˆYX˜\ÈĞULÈHĞULLH[ˆÜ˜XÛHH\ØØ\X›Kˆ›È[šXÚX\ˆÍŒHšH[ÙYšXØ\ˆ^Ù[ÓTKÓÜ˜XÛH[œİ]XÚ[Û˜[ƒB‚ˆÈTÕQÈ’QÑS•H8 %\ÜİYHÍŒÜ™XXÚpìÛˆH™\œÚ[Û™\ÈÛÛˆHØ]0è[ÙÛÜÈ
ÓÑŒ‹LL‹LˆMŒLŒ
B‚‹H
Š˜\ÙNŠŠˆ˜ÎLØMÎY˜Ì˜ÍLL˜ÍLNLMÎØ™˜ŒNYXÈ[\[Y[XÚpìÛˆ[ˆÚXÚÛİ]Z\ÛYË™\Ù\˜[™ÈØ[Xš[ÜÈH\˜Ú]›ÜÈ›È™[XÚ[Û˜YÜÈ[ÚXÚÛİ]š[˜Ú\[‚‹H
ŠØ[Xš[ÎŠŠˆÔÕHÜ™XXÚpìÛˆH›Üœ˜YÜˆÛÜXH[”ÓÓˆ™X[THŒK˜\ÈÛÛ\›Ø˜\ˆ\ÚH[[™[\š[ÈHY]™HÛ˜\ÚİËÎMÈ[[Y[ÜËˆ\ÛØÚXHØ[\ÈÎÈØ[\ÈM\›X[™XÙH^ËˆHÛÛ˜XÚpìÛˆH™\œÚ[Û™\È›È™Y[\^˜HÛ˜\ÚİÈ\İ0ìÜšXÛÜËˆ[[™[HšX›[İXØHHİH[XYHTH›È›Ü›X[ˆ\H[›Z›ÈšH[Ø[Xš[È™[[İË‚‹H
Š•™\šYšXØXÚpìÛŠŠˆ˜XÚÙ[™›ØØ[LKÌLNÈİZ]H˜XÚÙ[™KMHTÔËRSŒÒÒTÈ[™İ[\ˆ›ØØ[Í‹ÌÍÈZ[[™İ[\ˆTÔÎÈÚ]Y™ˆKXÚXÚÈTÔØˆ[[Ø]H™[[İÈ[ÒHš[˜[\İ0èH[™Y[K‚‹H
Š“0ë[Z]\ÎŠŠˆTKÓÜ˜XÛHK˜]™YØYÜˆ™X[\œÚ\İ[˜ÚXHÛÛˆ]ÜÈ[›ÜY]\š[ÈHHXİ\˜H[Û˜\Úİ°ë\ÚXÛÈ›ÈÙHZ™Xİ]\›ÛˆØØ[Y[KˆÕÓ‘T—ĞPĞÑTSÑOTS‘S‘ØÈ›ÈÙHXÛ\˜HÙ\YšXØXÚpìÛˆ[YÜ˜[šH\›Ø˜XÚpìÛˆ[™\[™Y[K‚‹H
Š”›İXØÚ[Û™\ÎŠŠˆTWÕŒWÓSÑQ’QQS“ØÈÔPÓWÒS”ÕUUSÓSÓSÑQ’QQS“ØÈPRS—ÓSÑQ’QQS“ØÈ“ÑPÕSÓ—ÓSÑQ’QQS“ØÈ“Ô“UST×ÓSÑQ’QQS“ØÈTÔÕQMŒWÓSÑQ’QQS“Ø‚‹H
ŠÛÛ[XXÚpìÛˆ^XİNŠŠˆİYÙHÙ[Xİ]›ÈH\˜Ú]›ÜÈ›Ü[ÜÎÈÛÛ[Z]Ü\Ú^Û\Ú]˜[Y[HHÜšYÚ[‹Ù\Ø\œ›ÛØÈÛÛ™š\›X\ˆÒH™[[İÈH\Ü\˜\‹İ™\šYšXØ\ˆ]X[]HØ]HH\ÙHÒKˆ\ÜİYHÍŒ\›X[™XÙHXšY\KƒB