# Issue 61 C61 Evidence

## Scope

- Project: `RIESGO_LAVADO`
- Collaborator: `COD`
- Branch: `desarrollo`
- Source base SHA: `5fcdbeee27d372729612e1a869af0be0c2d42b10`
- Evidence commit SHA: `e8ff15e93414a561c7e60c91832ccbf0855fcb97`
- Published remote SHA: `e8ff15e93414a561c7e60c91832ccbf0855fcb97`
- Quality Gate run: `46898974973` (`IN_PROGRESS` at handoff)
- Issue: `61`, kept open until owner acceptance
- Issue 60: preserved; no institutional activation performed

This file records evidence from the 02/12/2026 continuation. It separates
checks executed in this checkout from checks that require the protected owner
session or disposable Oracle XE. It does not certify production, institutional
Oracle, MP01, or owner acceptance.

## C61-01 Session close lease

`SessionScopeService.waitForClose()` now re-reads the shared close state when a
closed event arrives. A closed event for an older lease cannot resolve a waiter
while another tab owns a newer active lease. The focused synthetic regression
creates an expired orphan, starts a replacement lease, emits the old closed
event, and verifies that only the replacement close resolves the wait.

Result: included in the Angular focused run below, `PASS`.

## C61-02 Stale configuration responses

`ConfiguracionService.CargarConfiguracion()` and
`ConfiguracionService.GuardarConfiguracion()` now apply the session epoch and
operation guard after the asynchronous report-logo stage as well as before it.
Both successful and error completions from a logo belonging to an old session
are discarded. Single-flight deduplication remains scoped to the current
session and completed reads are not cached by this change.

Result: both delayed-logo success and delayed-logo error regressions are
included in the Angular focused run below, `PASS`.

## C61-03 Server revocation preparation

`IUsuarioRepository.RevocarRefreshTokenAsync` now returns whether Oracle's
`UPDATE RL_REFRESH_TOKENS` affected a row. `AuthService.LogoutAsync` only emits
the LOGOUT audit and reports server revocation when that result is true. A
concurrent second logout therefore cannot claim a fresh revocation after the
first request has already revoked the row.

The disposable-XE integration test also verifies that a synthetic refresh token
is revoked, no longer resolves to a user, and cannot be revoked a second time.
The test was prepared but not executed in this checkout because
`P0F_ORACLE_CONNECTION_STRING` is absent and no Oracle XE endpoint was used.

## Executed checks

| Check | Result | Provenance |
|---|---:|---|
| Angular `session-scope.service.spec.ts` + `configuracion.service.spec.ts` | `2 files / 35 tests PASS` | Executed locally in this intervention |
| Backend `IdentidadModuleCharacterizationTests` | `19/19 PASS` | Executed locally in this intervention |
| Oracle XE revocation/API flow | `NOT EXECUTED` | Requires protected disposable-XE environment; no credentials used |
| Protected six-scenario authentication / AUTH05 | `NOT EXECUTED` | Requires owner-operated QA session |
| Word render of every page | `NOT EXECUTED_NO_OFFICE` | Neither `soffice.exe` nor `winword.exe` is available |

## Protected owner procedure

The owner/authorized operator must run the authenticated API and browser checks
without sharing credentials with COD:

1. In a protected QA session, open two tabs with one identity and trigger
   logout concurrently. Confirm local cleanup, one effective server
   revocation, and rejection of refresh with the revoked cookie.
2. Reload or close one tab during the close lease, then log in again and confirm
   that the orphan is classified `local-only` until the explicit server
   reconciliation completes.
3. Delay the configuration/logo response, change the session identity, and
   confirm that no old configuration, branding, or error-path result reaches
   the new identity.
4. Execute the real API antiforgery negatives and AUTH05 against disposable
   Oracle XE. Record the two HTTP concurrency results and the sanitized request
   correlation evidence.
5. Render and inspect the existing Word expediente, then record explicit owner
   acceptance. No external approval is asserted by this evidence file.

## Safety statements

- `MP01_MODIFIED=NO`
- `ORACLE_INSTITUTIONAL_MODIFIED=NO`
- `PRODUCTION_MODIFIED=NO`
- `MAIN_MODIFIED=NO`
- `FORMULAS_MODIFIED=NO`
- `CATALOGS_MODIFIED=NO`
- `FORM_DELETE_REGRESSION=NOT_TOUCHED`
- `CREDENTIALS=NOT_USED`
- `OWNER_ACCEPTANCE=PENDING`

## Continuación funcional F61 (COD, 2026-12-02)

Este registro agrega evidencia a la intervención histórica anterior. La
[orden vigente del propietario](https://github.com/jmejia31/RIESGO_LAVADO/issues/61#issuecomment-7350060543)
asigna a COD las comprobaciones sintéticas y difiere el refinamiento del Word.

- `BASE_SHA=dc092fab2610373353fa19572472be0db6c17199`. El [Quality Gate de la base](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/46911666059) corresponde a la Issue #60.
- `SOURCE_CODE_SHA=4434463693cd1dce6ae4c97d405b8d28e75c33ac`. El SHA final de evidencia y del gate se registra en la Issue #61 tras publicar el ajuste de orquestación.
- `WORD_VISUAL_FINAL=DEFERRED_BY_OWNER_PRIORITY`, `OWNER_MANUAL_TECHNICAL_TESTS=NOT_REQUESTED`, `OWNER_ACCEPTANCE=PENDING`.
- `AUTH05_REAL_INSTITUTIONAL=NOT_EXECUTED`, `AUTH06A_REAL_INSTITUTIONAL=NOT_EXECUTED`, `P06_REAL_CERTIFICATION=NOT_EXECUTED`. Las sesiones de este registro usan identidades sintéticas.

### Hallazgos reproducidos y correcciones

| Control | Observación primaria previa | Corrección y aserción |
|---|---|---|
| F61-01. Recarga durante el cierre | Chromium observó `closed` con `reconciliationRequired=false` después de la recarga. | Una finalización obsoleta ya no sobrescribe un cierre huérfano. Un fallo de transporte conserva la reconciliación pendiente. Dos consumidores esperaron el mismo cierre, con un propietario activo y un solicitante en espera. |
| F61-01. Logout entre pestañas con refresh demorado | La traza sintética registró la secuencia `logout, refresh-response`. | Las operaciones que modifican cookies se coordinan en el navegador. La regresión exige `refresh-response, logout`, ausencia de cookie al terminar y login posterior válido. Las mutaciones diferidas se revalidan antes de enviar la solicitud. |
| F61-02. Respuestas tardías de configuración | Dos errores HTTP 500 de una época anterior alcanzaron a los observadores Angular. | El contexto vigencia/secuencia protege al consumidor y la notificación global. Un error vigente conserva el contrato HTTP. Un GET temporal solo se reintenta mientras siga vigente. |

### Ejecución y límites

- Navegador Chromium con dos páginas de un mismo BrowserContext, navegador local `localhost:4203` y endpoints interceptados en el fixture. `node scripts/run-e2e.mjs e2e/issue61-session.spec.ts --reporter=line`. Se verifica el orden de solicitudes, la propagación local y el comportamiento de cookies en el navegador. Las respuestas sintéticas de esa capa no acreditan persistencia en Oracle.
- Configuración Angular con HttpTestingController y el interceptor de resiliencia. Se verifica deduplicación, marca y tema, carga/guardado tardíos, logotipo asíncrono y recuperación de un GET de arranque. Los casos de inicio no reproducen un HTTP 500 de infraestructura institucional.
- F61-03 usa ASP.NET Core, el controlador y los servicios reales, JWT, antiforgery, rate limiting y Oracle XE aislado. La prueba se incorpora al paso Oracle XE del Quality Gate bajo el filtro `FullyQualifiedName~UsuarioRepositoryAtomicityOracleIntegrationTests`.
- Las pruebas de navegador y HTTP aportan evidencia separada. Los datos, contraseñas y cookies sintéticos se mantienen fuera de la evidencia versionada. Los artefactos operativos y trazas de navegador se quedan bajo custodia local.

### Resultados primarios sanitizados

| Ejecución local | Resultado observado |
|---|---|
| Chromium, `e2e/issue61-session.spec.ts` | 8 PASS, 0 FAIL. Cierre manual y simultáneo, recarga, reconciliación única, recuperación de red, renovación en otra pestaña, inactividad, arranque con GET temporal y descarte de dos HTTP 500 tardíos. |
| Angular, `core/auth/*.spec.ts`, `core/configuration/*.spec.ts` e interceptor de resiliencia | 111 PASS, 0 FAIL, 7 archivos. Se verificó el caso de error tardío y las etapas asíncronas del branding. |
| Backend, Identidad, revocación y rate limiting | 43 PASS, 0 FAIL. |
| Backend, regresión desde checkout aislado con workbook verificado | 1.399 PASS, 20 SKIP por Oracle XE, 0 FAIL. Los dos casos XE de Identidad se ejecutaron por separado. |
| Backend, `dotnet test backend/RL.API.Tests/RL.API.Tests.csproj -c Release --no-build --no-restore --filter FullyQualifiedName~UsuarioRepositoryAtomicityOracleIntegrationTests --logger "console;verbosity=normal"` | 2 PASS, 0 FAIL, 0 SKIP. Instancia local Oracle XE 11g descartable. |
| Build Release, lint, build Angular, estructura, enlaces y diferencias de Git | Ejecutados y satisfactorios. Angular conserva advertencias de presupuesto SCSS y CommonJS. |

Salida de la prueba de API real, posterior a todas sus aserciones:

```text
F61_HTTP_LOGIN=200 PROFILE=200 CSRF_MISSING=400 CSRF_INVALID=400
REFRESH_CONCURRENT=200,401 LOGOUT=200 COOKIES_CLEARED=3
ACTIVE_AFTER_LOGOUT=0 REVOKED_REFRESH=401 EFFECTIVE_LOGOUT_AUDITS=1
NEW_LOGIN=200 NEW_REFRESH=200
```

El entorno HTTP de prueba usa Kestrel y autenticación efectiva contra Oracle;
la verificación de inactividad que dispara ese mismo contrato se ejecutó en
Chromium con reloj controlado y transporte sintético. Web Locks coordina el
cierre entre pestañas en Chromium sobre localhost. Los navegadores sin la API
conservan el flujo previo de transporte y quedan fuera de la evidencia de
exclusión entre pestañas.

### Aislamiento en CI

El [run 46923267688](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/46923267688/job/143610826610)
superó el paso Oracle dedicado. La cobertura general luego intentó iniciar un
segundo fixture F61 sobre el esquema compartido ya poblado y recibió
`Requires a clean disposable identity schema` (1 fallo, 1.408 aprobados,
9 omitidos). La activación `RL_F61_AUTH_XE_REQUIRED=true` identifica el paso
Oracle dedicado con esquema limpio. Ese paso exige dos pruebas efectivamente
ejecutadas, cero omisiones y el marcador de los resultados HTTP y Oracle.
La regresión general conserva los controles y la configuración de cobertura.

`GITHUB_SIGNOFF_URL=NOT_ISSUED`. El dictamen independiente y la aceptación
del propietario se registran por sus responsables. La Issue #61 queda abierta.
