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
