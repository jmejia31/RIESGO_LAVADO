# Issue #66 — P06-R7: ajuste visual de Evaluaciones Consolidadas

**Fecha:** 2026-12-17 (America/Tegucigalpa)

**Autor:** COD

**Rama:** `desarrollo`

**SHA base remoto:** `062a04e06d0e0fb6d6305564ff96ffff84f974ad`

**SOURCE_CODE_SHA:** `96b0eef574f8dbd7c1d0f56468fc439d7c99aa76` (commit `fix(matrices): pulir presentación de consolidado P06-R7`)

**EVIDENCE_COMMIT_SHA:** el commit documental que contiene este expediente; SHA exacto enlazado en el comentario de cierre de Issue #66.
**Estado P06:** cambios técnicos R7 implementados; UAT visual/funcional de Javier pendiente. No se cierra P06.

## Alcance y cambios

Se aplicaron cambios exclusivamente en la vista Angular de Evaluaciones Consolidadas y sus pruebas:

- La tarjeta ahora se titula **Matriz seleccionada** y presenta el nombre funcional de la familia sin código técnico. El fallback del formulario dejó de mostrar el código de versión.
- Los selectores y las columnas de familia/versión muestran nombres funcionales y `vN`/estado histórico, sin suprimir identificadores numéricos usados por el contrato y las solicitudes.
- Se reorganizó la segunda fila de filtros con una cuadrícula adaptable, anchos mínimos seguros y acciones que se envuelven en pantallas estrechas. Se conservan Consultar, Restablecer, sus acciones y accesibilidad; el icono institucional de búsqueda se usa en Consultar.
- Los rótulos de acción aparecen cuando hay espacio y se ocultan en los anchos compactos; los `aria-label` y `title` siguen disponibles.
- No se modificaron el backend, las consultas, permisos, Oracle ni los endpoints/exportadores. Los botones Excel/PDF, colores, iconos, ubicación y comportamiento de P06-R6 permanecen intactos por alcance; no se repitieron sus pruebas reales.

## Cambios versionados

1. `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.html`
2. `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.ts`
3. `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.scss`
4. `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.p06-consolidado.spec.ts`
5. `frontend/rl-app/e2e/matrices-uat-integral.spec.ts`

## Respaldo previo

La copia de trabajo anterior a R7 está en custodia local ignorada por Git:
`database_custodia_local/Respaldos/Issue-66-Punto-6/issue66-p06r7-pre-20261217/`.

- `issue66-p06r7-baseline.bundle` SHA-256: `2A5862594F0E87E7BEF89B5E2EBF4EC866921595DECAEA9BB38A237659975732`; `git bundle verify` PASS, contiene el HEAD base `062a04e06d0e0fb6d6305564ff96ffff84f974ad`.
- Copias y hashes de referencia: HTML `954E4CA5E556A4B7448F0DB1C162BD6351C2625A2F66184B7DC92EC731744374`; TS `EA9579D55359D9E694DABC28C15354AD0FDE6062FE508F106E511C87949A2756`; SCSS `A98EFC5EDE71AED27D850DBF1B001DDE95DB6423F233C06BD0AC185F36511FE1`; prueba unitaria `94E05C0950C671F06C451C219E1E58DCCEEA65F5DBF631FFC0F113B1B47390D1`; prueba E2E `6587D762AB057A57EA0F9E36192522D8EB0A35244C6FB109813322B6D8F2DBD8`.
- Las copias originales permanecen preservadas. No se modificó ni eliminó material de custodia.

## Verificación ejecutada

| Comprobación | Resultado | Alcance |
|---|---|---|
| Angular focal `matrices-riesgos.component.p06-consolidado.spec.ts` | PASS, 14/14 | Nombres visibles, ausencia de códigos, IDs/versiones y acciones accesibles. |
| Playwright Chromium `--grep='P06-R7'`, puerto aislado 4271 | PASS, 1/1 | Viewports 1366, 1280, 1024, 390, 1093, 911, 853, 819, 1536 y 1600 px; límites de filtros/acciones y visibilidad de rótulos. Datos de fixture sintético; no acredita integración con API/Oracle ni UAT. |
| ESLint focal para TypeScript y Playwright | PASS, sin errores | No incluye plantillas HTML/SCSS, que ESLint configura como ignoradas. |
| `npm run build` | PASS | Compilación Angular correcta. Permanecen advertencias de presupuesto SCSS (incluida esta hoja, 5.03 KB frente a 4 KB) y CommonJS exceljs; no se trataron porque son ajenas al cambio visual y los botones Excel/PDF se preservan. |
| `git diff --check` | PASS | Sin errores de whitespace. Git reporta avisos de conversión LF/CRLF en archivos del checkout. |
| Quality Gate remoto del SHA R7 | PENDIENTE | Se verificará en GitHub Actions después del push; no se declara verde anticipadamente. |

La prueba Playwright ejercita el layout del navegador usando respuestas sintéticas. No se realizó prueba visual manual ni se afirma aceptación de Javier. Las comprobaciones del Gate R6 `50099188185` se heredan únicamente como evidencia de esa versión y no sustituyen el Gate del nuevo SHA.

## Integridad, límites y continuación

- `P06-R7=IMPLEMENTED`; `P06_OWNER_UAT=PENDING`; `P06=OPEN`.
- `P07=BLOCKED_PENDING_P06_OWNER_UAT`; no se inició P07 ni se alteraron criterios posteriores.
- Oracle institucional, `main`, producción, backend, P05, permisos, API, consultas y exportaciones R6: sin cambios por esta intervención.
- El Gate y el SHA de evidencia remotos se informan en el comentario de cierre de la Issue una vez verificados.
