# Expediente de Certificación — Issue #66 · Filtros Multifamilia en Pestaña «Evaluaciones» (Reutilización P05/P06)

- **Repositorio:** `jmejia31/RIESGO_LAVADO`
- **Rama:** `desarrollo`
- **Autor:** `ANTIG` (`Antigravity`)
- **Fecha local:** `2026-12-17`
- **Orden ejecutada:** [Issue #66 · comentario #7822177331](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-7822177331)
- **`SOURCE_CODE_SHA`:** `42a965231b415fa36b4a35e0c455e7a8cf4faa0f`
- **Quality Gate integral:** [50169042818](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50169042818) — **`completed / success`** (`58/58` pasos `PASS`, `0 FAIL`, `0 SKIP`)
- **Respaldo reversible previo:** `database_custodia_local/Respaldos/Issue-66-Filtros-Evaluaciones/issue66-filtros-evaluaciones-baseline-20261217.bundle` (`git bundle verify` OK, base `4d20ce4307563e45978c9815912cca4f345fbc9f`, SHA-256 `B97331D0DAA98EB1374AA29CD1BFE00E6CAA39DDA08078E53D6F1B7913BCC290`)
- **`SECURITY_SCAN`:** `PASS` (bloqueo `npm audit`, NuGetAudit, `[Authorize]` + `[ModuloAuthorize(10)]`, `401/403` fail-closed y cero credenciales/secretos publicados)
- **`REVIEW_READY`:** `READY_FOR_OWNER_UAT` (pendiente únicamente aceptación visual/funcional del propietario)

---

## 1. Arquitectura implementada (reutilización real sin duplicar motores)

1. **Backend (.NET / Oracle — motor único P05):**
   - `MatricesRiesgosAppService.ListarEvaluacionesPaginadasAsync` delega directamente a `EjecutarConsultaEvaluacionesConsolidadasAsync` (motor P05 certificado) cuando recibe cualquiera de los filtros multifamilia (`modo`, `familiaId`, `versionId`, `registradorId`, `fechaRegistroDesde`, `fechaRegistroHasta`, `incluirOpciones`), garantizando equivalencia exacta de `EVA_ID`, seguridad `[ModuloAuthorize(10)]`, validaciones `400` y opciones autorizadas con `GET /api/matrices-riesgos/evaluaciones/consolidadas`.
   - Extensión estrictamente aditiva y retrocompatible en `EvaluacionConsolidadaItemDto` (`Vri`, `Vrr`, `NivelResidual`), `EvaluacionesConsolidadasPaginadasDto` (`TotalBorrador`, `TotalEnRevision`, `TotalAprobadas` calculados en la misma consulta `COUNT` del servidor antes de paginar), `ConsultaEvaluacionesConsolidadasNormalizer` (`vri`, `vrr`, `nivelResidual`) y los DTOs operativos `ConsultaEvaluacionPaginadaDto`, `EvaluacionRiesgoResumenDto` y `EvaluacionesPaginadasDto`.
   - Conserva íntegra la ruta legacy cuando un consumidor directo omite parámetros multifamilia, sin tocar `Program.cs`, P06, exportaciones Excel/PDF, Oracle institucional ni `main`.

2. **Frontend (Angular — reutilización P06 y preservación visual):**
   - La pestaña **Evaluaciones** incorpora exactamente los mismos filtros que **Evaluaciones Consolidadas**: **Modo de consulta** (`PREDETERMINADA`, `FAMILIA`, `TODAS_AUTORIZADAS`), **Familia**, **Versión** (vigente e históricas), **Registrador** (incluyendo `Mis evaluaciones` y registradores autorizados), **Desde/Hasta** (rango inclusivo validado), **Estado**, **Buscar**, **Tamaño de página**, **Consultar** y **Restablecer**.
   - Se unificaron los helpers de parseo de IDs, validación de rango de fechas, filtrado de versiones por contexto y normalización de opciones entre ambas pestañas.
   - Los KPIs de **Evaluaciones** (`Total evaluaciones`, `En borrador`, `En revisión`, `Aprobadas`) consumen totales del servidor sobre el conjunto filtrado completo antes de paginar (`en la consulta actual`).
   - Cada fila muestra la **familia funcional y versión** (con badge `Histórica` / `Archivada` cuando aplica, sin exponer códigos técnicos innecesarios) y conserva intactas las acciones **Crear** (versión vigente de la familia elegida en su modal), **Editar** (versión histórica exacta de la fila), **Ver** (P07) y **Seguimiento**, sin trasladar filtros del listado a los payloads de alta o edición.
   - Colores, temas dinámicos, tokens e iconos institucionales preservados sin alteraciones.

---

## 2. Archivos modificados y creados (`SOURCE_CODE_SHA=42a965231b415fa36b4a35e0c455e7a8cf4faa0f`)

- `backend/RL.API/Features/MatricesRiesgos/Contracts/Evaluaciones/EvaluacionConsolidadaItemDto.cs`
- `backend/RL.API/Features/MatricesRiesgos/Contracts/Evaluaciones/EvaluacionesConsolidadasPaginadasDto.cs`
- `backend/RL.API/Features/MatricesRiesgos/Contracts/Evaluaciones/ConsultaEvaluacionPaginadaDto.cs`
- `backend/RL.API/Features/MatricesRiesgos/Contracts/Evaluaciones/EvaluacionRiesgoResumenDto.cs`
- `backend/RL.API/Features/MatricesRiesgos/Contracts/Evaluaciones/EvaluacionesPaginadasDto.cs`
- `backend/RL.API/Features/MatricesRiesgos/Domain/ConsultaEvaluacionesConsolidadasNormalizer.cs`
- `backend/RL.API/Features/MatricesRiesgos/Persistence/MatricesRiesgosRepository.cs`
- `backend/RL.API/Features/MatricesRiesgos/Application/MatricesRiesgosAppService.cs`
- `backend/RL.API.Tests/Features/MatricesRiesgos/EvaluacionesMultifamiliaReusoP05Tests.cs`
- `frontend/rl-app/src/app/features/admin/matrices-riesgos/models/matrices-riesgos.models.ts`
- `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.ts`
- `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.html` (stage selectivo preservando intacto el diff local de `CODEX` en el working tree)
- `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.evaluaciones-tabla.spec.ts`
- `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.evaluaciones-multifamilia.spec.ts`

---

## 3. Evidencia de verificación (ejecutada y verificada en esta intervención)

### 3.1 Pruebas locales focales y validadores institucionales
- **Backend focal (`dotnet test --configuration Release`):** `35/35 PASS`, `0 FAIL` (`EvaluacionesMultifamiliaReusoP05Tests` + `MatricesRiesgosP05EvaluacionesConsolidadasTests`).
- **Frontend focal (`ESLint` + `ng test` + `ng build`):** `94/94 PASS` en las 7 suites focales (`evaluaciones-multifamilia`, `evaluaciones-tabla`, `evaluaciones-filtros`, `evaluaciones-paginacion`, `evaluaciones-integracion`, `p06-consolidado`, `ux-action-icon-only`), `ESLint 0` errores, `npm run build` exitoso.
- **Validadores estáticos institucionales:** `B01` (`6/6 PASS`), `B04` (`PASS`), `premium_modal_design` (`PASS`), `modal_icon_contrast` (`PASS`), `no_native_dialogs` (`6/6 PASS`), `no_parallel_confirmations` (`PASS`).

### 3.2 Verificación física en Oracle XE aislado (`rl-oracle-xe-local` vía `127.0.0.1:5045`)
- `XE_UNAUTH_401=PASS (401)` — rechazo sin sesión.
- `XE_PREDETERMINADA_PARITY=PASS` — paridad exacta entre `/evaluaciones` y `/evaluaciones/consolidadas` para la familia predeterminada efectiva sin mezcla.
- `XE_TODAS_AUTORIZADAS_PARITY=PASS` — `total=61`, paridad exacta de `EVA_ID` y totales, con `familiaNombre` y `versionEtiqueta` en cada fila.
- `XE_PER_FAMILY_ISOLATION=PASS` — aislamiento verificado en 4 familias distintas sin mezcla de registros.
- `XE_PAGINATION_GT10=PASS` — paginación en servidor (`pagina=2`, `10` registros de `61`).
- `XE_SORT_COLUMNS=PASS` — ordenamiento estable en servidor para `vri`, `vrr`, `nivelResidual`, `familia`, `version`, `registrador` y `fecha`.
- `XE_NEGATIVE_400=PASS` — rechazos `400` para `FAMILIA` sin `familiaId`, `TODAS_AUTORIZADAS` + `familiaId`, rango de fechas invertido y `versionId` perteneciente a otra familia.

### 3.3 Certificación integral CI (`GitHub Actions`)
- **Run:** [50169042818](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50169042818)
- **Estado:** `completed / success` (`21m 38s`)
- **`Detect CI scope and validate control files`:** `success` (`6/6 PASS`, `0 FAIL`)
- **`Validator, analyzers, build, tests, coverage, E2E and containers`:** `success` (`58/58 PASS`, `0 FAIL`, `0 SKIP`) — incluye analizadores .NET, ESLint, auditoría `npm`, suite completa backend/Angular/Playwright E2E, Oracle XE (P05, Nivel 5, Bloque 7, Bloque 12 59/59 y 2006/2006), paridad PDF/Excel y contenedores multistage non-root.

---

## 4. Pruebas no ejecutadas / Pendientes
- **UAT visual y funcional del propietario en entorno local:** pendiente exclusivamente de confirmación de Javier Mejía (el entorno aislado `127.0.0.1:4201` -> `127.0.0.1:5045` quedó actualizado con el build compilado de este commit).
- **Oracle institucional / producción / `main`:** no intervenidos por restricción expresa.
