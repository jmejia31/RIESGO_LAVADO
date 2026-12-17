# Expediente Técnico de Certificación — Issue #66 / Punto P06: Tabla Dinámica de Evaluaciones Consolidadas y Corrección de Ruta Inicial

- **Fecha:** 2026-12-16 22:58 -06:00
- **Autor:** `ANTIG` (Antigravity)
- **Repositorio / Rama:** `jmejia31/RIESGO_LAVADO` / `desarrollo`
- **Orden vinculante:** [Issue #66 — #7793491035](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-7793491035)
- **Estado de madurez:** **`P06=IMPLEMENTED_AND_CI_GREEN_READY_FOR_OWNER_UAT`** · `P05=FORMALLY_CLOSED_BACKEND` · `USUARIOS_POINT1=FINAL_CLOSED` · `P07+=NOT_STARTED / NOT_AUTHORIZED`
- **Baseline previo verificado:** `37a3eefc13d7c9742481495ea1f3c63a3a5a61fb`
- **`SOURCE_CODE_SHA`:** `922d9a1da6254b63dd04ded5f39d6bc68e8c7358` (secuencia `5c5b38c5` → `8dbccac1` → `55d06812` → `5926c1db` → `922d9a1d`, `16` archivos exclusivamente dentro de `frontend/rl-app/`)
- **Quality Gate integral:** [49976584254](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/49976584254) — **`completed / success` (dos jobs success: 58/58 pasos PASS en job principal, 6/8 PASS en job de control, 0 FAIL)**

---

## 1. Respaldo Reversible Previo Verificado

- **Ubicación local en custodia:** `database_custodia_local/Respaldos/Issue-66-Punto-1/issue66-p06-baseline-20261216.bundle`
- **SHA-256:** `0B19F234D320E0F518B56298F97DED2B0DFDF9E8B756EDC0B74F9DB59F37377A`
- **Referencia respaldada:** `37a3eefc13d7c9742481495ea1f3c63a3a5a61fb` (`HEAD`, `refs/heads/desarrollo`)
- **Integridad:** `git bundle verify` → `PASS`
- **Procedimiento de restauración:** `git fetch <bundle> refs/heads/desarrollo:refs/heads/restauracion-p06` (sin `reset --hard` destructivo).

---

## 2. Contrato Funcional Implementado (P06 + Ruta Inicial)

### 2.1 Tabla Dinámica de Evaluaciones Consolidadas (`#panel-consolidado`)
- Evolucionada la pestaña existente **Evaluaciones consolidadas** dentro de `MatricesRiesgosComponent` conectándola directamente al endpoint certificado P05 `GET /api/matrices-riesgos/evaluaciones/consolidadas` vía `MatricesRiesgosService.listarEvaluacionesConsolidadas(...)`.
- **Filtros completos implementados y conectados al contrato real P05:**
  - **Modo de consulta:** `PREDETERMINADA`, `FAMILIA`, `TODAS_AUTORIZADAS`.
  - **Familia:** bloqueada mostrando la familia predeterminada resuelta en `PREDETERMINADA`, habilitada con opciones reales P05 (incluyendo archivadas/inactivas etiquetadas) en `FAMILIA`, bloqueada en `TODAS_AUTORIZADAS`.
  - **Versión histórica (`H01=A`):** habilitada en `PREDETERMINADA` (si existe default) y en `FAMILIA`, mostrando `vN` (`VER_VERSION`) + código + indicador `Histórica` cuando `!versionVigente`. Al cambiar de modo o familia limpia selecciones incompatibles.
  - **Registrador:** "Todos los registradores" + opciones reales P05.
  - **Periodo (`H04=A`):** `Desde` y `Hasta` calendario `YYYY-MM-DD` sin `toISOString()` ni defaults del mockup; validación cliente `desde <= hasta` bloqueando peticiones inválidas; nota de periodo inclusivo.
  - **Estado, Buscar, Consultar, Restablecer y tamaño de página** (`10`, `20`, `50`), con ordenamiento allowlist y paginación real del servidor.
- **Tabla dinámica real (`1 fila por EVA_ID`):** N.º, Código (`riesgoCodigo` + `EVA-{evaId}`), Riesgo, Familia (con etiqueta `Archivada` si aplica), Versión (`vN` + `Histórica`), Registrador, Fecha de registro (`EVA_FECHA_REGISTRO`), Estado y acción existente **Ver Matriz completa** (`data-matrix-open="complete"` conectada al flujo real autorizado existente).
- **Indicadores veraces (sin datos ni agregaciones inventadas):**
  - **Evaluaciones consolidadas** (`data-kpi="matrices-registradas"` = `totalEvaluaciones` filtrado).
  - **Riesgos distintos** (`data-kpi="riesgos-distintos"` = `totalRiesgos` filtrado).
  - **Contexto de consulta activo** (familia/modo resuelto y periodo si fue indicado).
  - **Observación explícita sobre KPIs del mockup:** el backend certificado P05 no entrega subtotales agregados por estado (`Aprobadas`, `En revisión`, `Rechazadas`, `Archivadas`) sobre todo el conjunto filtrado, y los contadores de `Opciones` son contextuales por familia; conforme a `#7793491035`, no se amplió P05 ni se inventaron tarjetas ficticias con conteos parciales de la página visible.
- **Estados funcionales y concurrencia:** carga inicial accesible (`role="status"`), vacío por filtros, sin familia predeterminada (`SinFamiliaPredeterminada=true`) con botones explícitos sin fallback silencioso a todas, error recuperable con botón **Reintentar**, acceso no autorizado `401/403` limpiando registros previos sin fuga, y descarte de respuestas tardías obsoletas mediante secuencia monotónica (`secuenciaCargaConsolidado`).
- **Frontera P07 / P12 preservada:** no se implementó panel lateral de detalle P07 ni nuevas exportaciones P12; se conservaron intactos `GET /evaluaciones`, `obtenerConsolidadoPaginado`, exportaciones legacy Excel/PDF y las pestañas vecinas.

### 2.2 Corrección de Ruta Inicial (`app.routes.ts`)
- Extraída y aplicada `resolverRutaInicial(modulosIds)` en el guard de `/home`:
  - Prioriza `/matrices-riesgos` **únicamente si el usuario posee módulo 10 efectivo** (independientemente del nombre del rol).
  - Si no tiene módulo 10, navega al primer módulo realmente autorizado en orden institucional (`2 → /usuarios`, `3 → /configuracion`, `4 → /monitoreo-listas`, `5 → /bitacora`, `6 → /tipo-listas`, `7 → /cargar-listas`, `8 → /coincidencias-patrono`, `9 → /coincidencias-empleado`).
  - Sin módulos autorizados → `/sin-acceso`.
- Preserva íntegramente deep links explícitos autorizados, `authGuard` con reconciliación F5, `moduloGuard`, `AuthService`, cookies, CSRF, Web Locks y el cierre de Usuarios Punto #1.

---

## 3. Mapa de Archivos Modificados y Creados (`16` archivos, solo `frontend/rl-app/`)

| Archivo | Cambio |
| --- | --- |
| `frontend/rl-app/src/app/app.routes.ts` | Función pura `resolverRutaInicial` priorizando `/matrices-riesgos` (módulo 10) en `/home` |
| `frontend/rl-app/src/app/app.routes.p06.spec.ts` | Nuevo: 4 pruebas de ruta inicial, roles con módulo 10, fallbacks, revocación y 0 módulos |
| `frontend/rl-app/src/app/db-pagination.regression.spec.ts` | Actualizado contrato de paginación de `MatricesRiesgosComponent` a `listarEvaluacionesConsolidadas` |
| `frontend/rl-app/src/app/features/admin/matrices-riesgos/models/matrices-riesgos.models.ts` | Tipos aditivos P05/P06 (`ConsultaEvaluacionesConsolidadas`, `EvaluacionConsolidadaItem`, opciones y respuesta paginada) |
| `frontend/rl-app/src/app/features/admin/matrices-riesgos/data-access/matrices-riesgos.service.ts` | Método `listarEvaluacionesConsolidadas` hacia `GET /evaluaciones/consolidadas` (preservando legacy) |
| `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.ts` | Estado, filtros, validaciones `H01=A`/`H04=A`, manejo `401/403`/sin default/race conditions y conexión P05 |
| `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.html` | UI de `#panel-consolidado` con filtros completos, KPIs reales, estados, accesibilidad e iconos canónicos |
| `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.p06-consolidado.spec.ts` | Nuevo: 6 pruebas focalizadas P06 (filas por `EVA_ID`, KPIs 205/198, `H01=A`, `H04=A`, sin default, `403`, race condition) |
| `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.spec.ts` | Alineación de mocks de consolidado a `listarEvaluacionesConsolidadas` |
| `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.operaciones.spec.ts` | Alineación de mocks de error/payload malformado a `listarEvaluacionesConsolidadas` |
| `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.tabs-independientes.spec.ts` | Alineación de encabezados/KPIs/empty state P06 |
| `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.workflow.spec.ts` | Alineación de invalidación tras transición a `listarEvaluacionesConsolidadas` |
| `frontend/rl-app/e2e/block7-oracle-real.spec.ts` | Intercepción `/evaluaciones/consolidadas` y selección explícita de `TODAS_AUTORIZADAS` en host sin default |
| `frontend/rl-app/e2e/login-and-routing.spec.ts` | Fixture `/evaluaciones/consolidadas` |
| `frontend/rl-app/e2e/matrices-authorization.spec.ts` | Fixture `/evaluaciones/consolidadas` para prueba de refresco sin overlay |
| `frontend/rl-app/e2e/matrices-uat-integral.spec.ts` | Fixtures `/evaluaciones/consolidadas` y aceptación del encabezado `Evaluaciones Consolidadas` |

---

## 4. Evidencia de Pruebas y Quality Gate (`49976584254`)

- **Local (verificado antes del push):**
  - `npm run lint`: **PASS** (`0` errores)
  - `npm run build`: **PASS** (`0` errores, `matrices-riesgos.component.scss` en `4.99 kB` < `8.00 kB`)
  - Suites focales y regresivas Angular (`22` archivos + `ux-action-icon-only.regression.spec.ts`): **PASS** (`330/330 PASS`, incluyendo `p06-consolidado` `6/6`, `app.routes.p06` `4/4`, `guards` + `auth.service` F5 + `usuarios.component.http-scope` + `ux-action-icon-only` `3/3`).
  - Validación UTF-8 en los 16 archivos modificados/creados: **PASS**.
  - Validación visual manual en navegador: **NOT_RUN por agente** (reservada expresamente para UAT visual/funcional de Javier).
- **Quality Gate Integral en GitHub Actions ([49976584254](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/49976584254)):**
  - **SHA evaluado:** `922d9a1da6254b63dd04ded5f39d6bc68e8c7358`
  - **Resultado:** **`completed / success`** — **58/58 pasos PASS, 0 FAIL** en job principal; **6/8 PASS, 0 FAIL** en job de control.
  - **Conteos verificados directamente en log:**
    - Backend (`RL.API.Tests`): **1,623 PASS / 0 FAIL / 19 SKIP** (`Total: 1,642`)
    - Frontend Angular (`npm test`): **111/111 archivos PASS (`1,288/1,288` pruebas PASS, `0 FAIL`)**
    - Playwright E2E: **110 passed** + `block7-oracle-real` (**3 passed** contra Oracle XE real) + suites focales PASS
    - Oracle XE 11g descartable: `MATRICES_XE_REPOSITORY_TESTS_PASSED=16`, `ISSUE66_P05_ORACLE_XE=PASS`, `ISSUE65_XE_47_PUBLISHED=47/47`
    - Seguridad: `SECURITY_AUDIT=PASS_FULL_TREE`
    - Contenedores multistage backend y frontend: **PASS**

---

## 5. Parada Secuencial y Restricciones

- `ORACLE_INSTITUCIONAL=UNTOUCHED` · `MAIN_PROD=UNTOUCHED` · `P05=FORMALLY_CLOSED_BACKEND` · `USUARIOS_POINT1=FINAL_CLOSED` · **`P07+=NOT_STARTED / NOT_AUTHORIZED`**.
- `P06` queda en **`IMPLEMENTED_AND_CI_GREEN_READY_FOR_OWNER_UAT`**, listo para revisión independiente de `CHAT` y UAT visual/funcional de Javier.
