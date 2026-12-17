# Expediente Técnico Correctivo — Issue #66 / P06-R3: Resolución del Quality Gate (`N5-UX-NAV` / TX12) y Auditoría de Aislamiento Oracle XE Local

- **Fecha:** 2026-12-17 08:04 -06:00
- **Autor:** `ANTIG` (Antigravity)
- **Repositorio / Rama:** `jmejia31/RIESGO_LAVADO` / `desarrollo`
- **Orden vinculante:** [Issue #66 — #7807650344](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-7807650344)
- **Estados oficiales:** **`P06_TX12_GATE=PASS`** · **`P06_LOCAL_XE_AUTH_HTTP=BLOCKED_BY_MISSING_AUTH_TABLES_NO_WRITES`** · **`P06_OWNER_UAT=PENDING`** · `P05=FORMALLY_CLOSED_BACKEND` · `USUARIOS_POINT1=FINAL_CLOSED` · `P07+=NOT_AUTHORIZED` · `ORACLE_INSTITUCIONAL/MAIN/PROD=UNTOUCHED`
- **Baseline previo verificado:** `300e463cb0a94eacd68668da118c3de6b55dac27`
- **`SOURCE_CODE_SHA`:** `d23bc2b6f274bbbe26670a7a278e54c69f0ece52` (`1` archivo, `+2/-2`)
- **Quality Gate anterior (permanece fallido):** [50037071720](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50037071720) (`completed / failure`)
- **Nuevo Quality Gate integral aprobado:** [50065891167](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50065891167) — **`completed / success` (dos jobs success: 58/58 pasos PASS en job principal, 6/8 PASS en job de control, 0 FAIL)**

---

## 1. Respaldo Reversible Previo Verificado

- **Respaldo previo existente (COD):** `database_custodia_local/Respaldos/Issue-66-Punto-6/issue66-p06-pre-correction-20261217.bundle` (intacto).
- **Respaldo previo de esta intervención (ANTIG):** `database_custodia_local/Respaldos/Issue-66-Punto-1/issue66-p06-r3-baseline-20261217.bundle`
  - **SHA-256:** `B77A952B4463F77B85577EF3EF604C2512F6262BA60200F7718EF1C0DDCA41C1`
  - **Referencia respaldada:** `300e463cb0a94eacd68668da118c3de6b55dac27` (`HEAD`, `refs/heads/desarrollo`)
  - **Integridad:** `git bundle verify` → `PASS`

---

## 2. Frente A — Diagnóstico Real de `50037071720` (TX12 vs. `N5-UX-NAV`) y Corrección Mínima

### 2.1 Matriz de Causa Raíz Demostrada
- **Hipótesis inicial descartada con evidencia:** `ORA-20991: TX12 disposable audit failure` **NO** fue la causa del fallo del Gate `50037071720`. TX12 (`e2e/tx12-audit-rollback-real.spec.ts:39:5`) pasó correctamente; el registro `ORA-20991` correspondía al trigger deliberado de prueba de rollback de TX12 impreso en el volcado final de `Block7OracleE2EHost` que emite `tools/run_quality_gates.ps1` cuando cualquier prueba Playwright falla.
- **Primer y único fallo determinante en `50037071720` (`109 passed, 1 failed, 7 skipped`):**
  - **Archivo / líneas:** `frontend/rl-app/e2e/matrices-uat-integral.spec.ts` líneas `2746` y `2756`.
  - **Prueba:** `N5-UX-NAV: la barra superior del ciclo mantiene geometría idéntica en las 5 vistas y Reglas de cálculo presenta ficha funcional clara`.
  - **Expected:** `"sticky"` · **Received:** `"static"`.
  - **Origen exacto:** el commit `300e463c` (`fix(matrices): separate consolidated query states`, corrección UAT `#7802531945` que debe preservarse) cambió `.matrices-cycle-nav` de `position: sticky` a `position: static` en `matrices-riesgos-ciclo-integral.component.scss` para eliminar la superposición del encabezado al desplazarse, pero dejó sin actualizar las 2 aserciones `'sticky'` de `N5-UX-NAV`.

### 2.2 Corrección Mínima Aplicada (`d23bc2b6f274bbbe26670a7a278e54c69f0ece52`)
- **Archivo modificado (único):** `frontend/rl-app/e2e/matrices-uat-integral.spec.ts` (`+2/-2`).
- Actualizadas exclusivamente las líneas `2746` y `2756` de `'sticky'` a `'static'`, preservando intactas todas las validaciones de geometría idéntica de la barra superior en las 5 vistas (título, subtítulo, clases, coordenadas `x`/`y`, `width`, `height`, 5 botones), la corrección de superposición de `300e463c`, TX12 y el resto de pruebas.

### 2.3 Evidencia del Nuevo Quality Gate Integral ([50065891167](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50065891167))
- **SHA evaluado:** `d23bc2b6f274bbbe26670a7a278e54c69f0ece52`
- **Resultado:** **`completed / success`** — **58/58 pasos PASS, 0 FAIL** en job principal; **6/8 PASS, 0 FAIL** en job de control.
- **Conteos verificados directamente en log:**
  - `e2e/tx12-audit-rollback-real.spec.ts:39:5` (TX12): **PASS** (`6.5s` dedicada y `2.9s` en suite completa)
  - `e2e/matrices-uat-integral.spec.ts:2686:5` (`N5-UX-NAV`): **PASS** (`2.1s`)
  - Playwright E2E completo: **110 passed** + `block7-oracle-real` **3 passed** + suites focales PASS
  - Backend (`RL.API.Tests`): **1,623 PASS / 0 FAIL / 19 SKIP** (`Total: 1,642`)
  - Frontend Angular (`npm test`): **111/111 archivos PASS (`0 FAIL`)**
  - Oracle XE 11g descartable en CI: `MATRICES_XE_REPOSITORY_TESTS_PASSED=16`, `ISSUE66_P05_ORACLE_XE=PASS`, `ISSUE65_XE_47_PUBLISHED=47/47`
  - Seguridad: `SECURITY_AUDIT=PASS_FULL_TREE`
  - Contenedores multistage backend y frontend: **PASS**

---

## 3. Frente B — Auditoría Fail-Closed de Oracle XE Local y API Temporal Aislada

### 3.1 Preservación de Procesos Institucionales Activos
- API `PRODUCTION` (PID `12192`, puerto `5043` en `127.0.0.1`/`::1`) y Frontend (PID `46260`, puerto `4200` en `::1`): **no reiniciados, no modificados y verificados activos antes y después de la intervención**.
- Cero consultas autenticadas contra Oracle institucional; cero modificación de secretos o configuración global.

### 3.2 Preflight Fail-Closed de `rl-oracle-xe-local` (Solo Lectura, Cero Escrituras)
- **Contenedor:** `rl-oracle-xe-local` (`riesgo-lavado-oracle-xe:local`, `Up`), `INSTANCE=XE`, `HOST=39cf1a6a5a6f`, `VERSION=11.2.0.2.0`.
- **Aislamiento demostrado:** `NetworkMode=bridge`, enlace exclusivo loopback `127.0.0.1:1521->1521/tcp`, **`DB_LINKS=0`**, sin túneles ni redirección a Oracle institucional.
- **Inventario del esquema `RIESGO_LAVADO` en `rl-oracle-xe-local`:**
  - `RL_MR_FAMILIAS_FORMULARIO`: **4** registros (`FAM=1 BLOCK7_FAMILIA` predeterminada `ACT=1 PRED=1`; `FAM=3 MATRIZ_RIESGOS_LAFT` `ACT=1 PRED=0`; 2 familias sintéticas `H02_*`).
  - `RL_MR_VERSIONES_FORMULARIO`: **2** registros (`VER=1 FAM=1 v1 PUBLISHED VIG=1`; `VER=61 FAM=3 v1 PUBLISHED VIG=1`).
  - `RL_MR_EVALUACIONES_RIESGO`: **59** evaluaciones activas, todas en `FAM=3 MATRIZ_RIESGOS_LAFT` / `VER=61 v1`.
  - `RL_USUARIOS`: **2** registros (`USR=1`, `USR=2`, ambos `ACTIVO=1`).
  - **Bloqueo estructural detectado (sin escrituras):** `RL_MODULOS_EXISTS=0`, `RL_USUARIOS_MODULOS_EXISTS=0`, `RL_USUARIO_CAPACIDADES=0`.

### 3.3 Prueba con API Temporal Separada (`LOCAL_XE`, Puerto `127.0.0.1:5045`)
- Se levantó un proceso efímero aislado de `backend/RL.API/bin/Release/net10.0/RL.API.dll` (PID temporal `52792`, detenido al finalizar) con `Database__Profile=LOCAL_XE`, `ASPNETCORE_URLS=http://127.0.0.1:5045` y `ConnectionStrings__OracleDB_Production=""` / `ConnectionStrings__OracleDB=""` (bloqueo físico contra fallback a `PRODUCTION`).
- **Resultados HTTP observados (solo contra `127.0.0.1:5045`):**
  - Arranque confirmado con log `DatabaseProfile=LOCAL_XE` y `GET /swagger/v1/swagger.json` → **HTTP 200**.
  - `GET /api/matrices-riesgos/evaluaciones/consolidadas` sin token → **HTTP 401**.
  - `GET /api/matrices-riesgos/evaluaciones/consolidadas` con JWT efímero → **HTTP 503** (respuesta fail-closed esperada de `ModuloAuthorizeAttribute`, ya que `rl-oracle-xe-local` carece de las tablas de autorización de módulos `RL_MODULOS`/`RL_USUARIOS_MODULOS`).
- **Cumplimiento estricto de `#7807650344`:** no se ejecutó ninguna escritura ni DDL sobre `rl-oracle-xe-local`. Las consultas P05/P06 con autenticación y autorización sobre Oracle XE 11g con esquema completo quedan acreditadas en CI (`ISSUE66_P05_ORACLE_XE=PASS` y `block7-oracle-real` `3/3 PASS` en Gate `50065891167`).

---

## 4. Pasos Mínimos para UAT Visual/Funcional de Javier (Sesión Autorizada)

1. Sincronizar el checkout local (`git pull --ff-only origin desarrollo`) para incorporar `d23bc2b6`.
2. Abrir `http://localhost:4200` en su navegador con su sesión institucional autorizada (módulo 10) y acceder a **Matrices de Riesgos → Evaluaciones consolidadas**.
3. Verificar visualmente:
   - La barra superior del ciclo no se superpone al desplazarse (`position: static`) y mantiene los botones Excel (verde) y PDF (rojo) intactos.
   - Los filtros compactos (Modo `Predeterminada` / `Por familia` / `Todas las autorizadas`, Familia, Versión histórica `vN`, Registrador, Desde/Hasta, Estado, Buscar, Consultar y Restablecer) cargan las familias/versiones/registradores reales y filtran correctamente.
   - Los estados de carga, vacío, error y sin familia predeterminada se presentan separados y sin superposición.
   - Al iniciar sesión o entrar a `/`, el aterrizaje prioriza `/matrices-riesgos` cuando hay módulo 10 efectivo (preservando F5 y deep links).
4. Si adicionalmente desea habilitar consultas HTTP autenticadas locales sobre `rl-oracle-xe-local` (puerto `1521`), se requiere autorización expresa para aplicar únicamente el DDL de tablas de módulos/permisos sintéticos en ese contenedor local.
