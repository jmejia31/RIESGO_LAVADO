# Expediente Técnico — Issue #66 Punto P07: Acción «Ver» de Evaluaciones Consolidadas (Detalle Dinámico Histórico de Solo Lectura)

- **Fecha y hora local:** 2026-12-17 13:20 -06:00
- **Autor:** `ANTIG` (Antigravity)
- **Repositorio / Rama:** `jmejia31/RIESGO_LAVADO` / `desarrollo`
- **Orden técnica ejecutada:** [Issue #66 — comentario #7816390995](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-7816390995)
- **Baseline previo verificado:** `2add164f8e3bc2f5e3518408b6d46a0478d45175` (`0/0` divergencia con `origin/desarrollo`)
- **Respaldo previo verificado:** `database_custodia_local/Respaldos/Issue-66-Punto-7/issue66-p07-baseline-20261217.bundle` (`git bundle verify` PASS, SHA-256 `AC14CBF9399CD273EAA8BE0F63956906748592C96B5B51F3A61807164CB313A`)
- **Commits de código fuente P07:**
  - `a4f1f48b9658366276746fa56492f34e1b783d5b` — `feat(matrices): implementar P07 detalle dinamico historico solo lectura en Ver Evaluaciones Consolidadas`
  - `9bfdd7f4bf0f5476cb82035804a0819ad23a4fc4` — `fix(p07): preservar hash de Program.cs para manifiesto P06 resolviendo proyeccion dinamica en controlador`
- **`SOURCE_CODE_SHA`:** `9bfdd7f4bf0f5476cb82035804a0819ad23a4fc4`
- **Quality Gate integral aprobado:** [50131361030](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50131361030) — **`completed / success`** (`Detect CI scope and validate control files` 8/8 PASS + `Validator, analyzers, build, tests, coverage, E2E and containers` 57/57 pasos PASS, 0 FAIL, duración 23m50s)
- **Estado acreditado:** `P07_READY_FOR_OWNER_UAT` (`P07_OWNER_UAT=PENDING`, `P07_CLOSED=NO`)

---

## 1. Objetivo y alcance

Implementar íntegramente la acción **«Ver»** de **Evaluaciones Consolidadas** para presentar un detalle estrictamente de **solo lectura**, **histórico** y **dinámico** para cualquier evaluación autorizada y cualquier familia/versión de formulario (10, 15, 25, 82, 150 o más campos — sin límite fijo de campos), garantizando:

1. Trazabilidad exacta por claves foráneas `EVA_ID -> EVA_VERSION_ID -> VER_ID -> VER_FAMILIA_ID`, sin sustitución por la versión activa actual ni inferencia por posición de campo.
2. Preservación íntegra de `VER_JSON`, verificación estricta de `VER_HASH` (`SHA-256(UTF-8(VER_JSON))` en modo fail-closed `HTTP 409`), lectura exclusiva de `EVA_DATOS_JSON` y `EVA_CALCULOS_JSON` persistidos (sin recálculo ni mutación).
3. Resolución histórica de catálogos exclusivamente desde el snapshot contenido en `VER_JSON`, visibilidad condicional determinista y diferenciación explícita de estados (`0`, `false`, `null`, `EMPTY`, `NOT_CAPTURED`, `PENDING`, `NOT_APPLICABLE`, `ERROR`).
4. Compatibilidad total con el contrato institucional de 82 campos (`MATRIZ_RIESGOS_LAFT` con `RL_MR_PROYECCIONES_EVALUACION` poblada) preservando `GET /api/matrices-riesgos/evaluaciones/{evaluationId}/proyeccion-institucional` y el modal institucional existente (`modalMatrizCompletaAbierto`).
5. Arquitectura lista para reutilización en lote (P12) mediante `ReadManyAsync` / `GetManyAsync` acotado a 500 IDs.

---

## 2. Archivos creados y modificados (`SOURCE_CODE_SHA=9bfdd7f4bf0f5476cb82035804a0819ad23a4fc4`)

### Backend (`backend/RL.API` y `backend/RL.API.Tests`)
- [`backend/RL.API/Features/MatricesRiesgos/Contracts/DynamicEvaluationProjectionDtos.cs`](../../backend/RL.API/Features/MatricesRiesgos/Contracts/DynamicEvaluationProjectionDtos.cs) *(creado)*: contrato tipado de proyección dinámica histórica de solo lectura (`DynamicEvaluationProjectionResponseDto`, secciones, campos, estados y cálculos persistidos).
- [`backend/RL.API/Features/MatricesRiesgos/Persistence/DynamicEvaluationProjectionReadRepository.cs`](../../backend/RL.API/Features/MatricesRiesgos/Persistence/DynamicEvaluationProjectionReadRepository.cs) *(creado)*: repositorio parametrizado Oracle en transacción de solo lectura `Serializable` con rollback garantizado en `finally`, soporte `ReadAsync` y `ReadManyAsync` (máximo 500 IDs).
- [`backend/RL.API/Features/MatricesRiesgos/Application/DynamicEvaluationProjectionMapper.cs`](../../backend/RL.API/Features/MatricesRiesgos/Application/DynamicEvaluationProjectionMapper.cs) *(creado)*: mapeador puro y determinista sin límite de campos, validación estricta de `VER_HASH`, catálogos históricos desde `VER_JSON`, visibilidad condicional, diferenciación de estados/valores y bandera `EsContratoInstitucional82 = snapshot.TieneProyeccionInstitucional`.
- [`backend/RL.API/Features/MatricesRiesgos/Application/DynamicEvaluationProjectionService.cs`](../../backend/RL.API/Features/MatricesRiesgos/Application/DynamicEvaluationProjectionService.cs) *(creado)*: servicio de aplicación `GetAsync` / `GetManyAsync` fail-closed (`400`/`404`/`409`/`503`).
- [`backend/RL.API/Features/MatricesRiesgos/InstitutionalProjectionController.cs`](../../backend/RL.API/Features/MatricesRiesgos/InstitutionalProjectionController.cs) *(modificado)*: nuevo endpoint aditivo `GET /api/matrices-riesgos/evaluaciones/{evaluationId:long}/proyeccion` bajo `[Authorize]` + `[ModuloAuthorize(10)]`; preserva intacto `GET /proyeccion-institucional` y resuelve `DynamicEvaluationProjectionService` con `[ActivatorUtilitiesConstructor]` para conservar byte a byte el hash de `backend/RL.API/Program.cs` fijado en `tools/qa/P06_QA_PACKAGE_MANIFEST.json`.
- [`backend/RL.API.Tests/Features/MatricesRiesgos/DynamicEvaluationProjectionTests.cs`](../../backend/RL.API.Tests/Features/MatricesRiesgos/DynamicEvaluationProjectionTests.cs) *(creado)*: 8 pruebas unitarias y de contrato (10/15/25/150 campos, preservación histórica V1 vs V2, campos homónimos entre familias, descarte de claves extra desconocidas, diferenciación `0`/`false`/`null`/`EMPTY`/`NOT_CAPTURED`/`PENDING`/`NOT_APPLICABLE`, catálogos históricos + multiselección + Unicode/XSS, bandera 82 campos, `VER_HASH`/`VER_JSON` corrupto fail-closed `409`, inexistente `404` y atributos `[Authorize]` + `[ModuloAuthorize(10)]`).

### Frontend (`frontend/rl-app`)
- [`frontend/rl-app/src/app/features/admin/matrices-riesgos/models/dynamic-evaluation-projection.models.ts`](../../frontend/rl-app/src/app/features/admin/matrices-riesgos/models/dynamic-evaluation-projection.models.ts) *(creado)*: interfaces TypeScript alineadas al DTO backend.
- [`frontend/rl-app/src/app/features/admin/matrices-riesgos/components/evaluacion-detalle-dinamico/evaluacion-detalle-dinamico.component.ts`](../../frontend/rl-app/src/app/features/admin/matrices-riesgos/components/evaluacion-detalle-dinamico/evaluacion-detalle-dinamico.component.ts) *(creado)*: componente standalone 100 % solo lectura (cero `<input>`, `<select>`, `<textarea>` o botones mutadores) para renderizar metadatos, secciones y campos ordenados dinámicamente, valores tipados/catálogo, insignias de estado y cálculos persistidos.
- [`frontend/rl-app/src/app/features/admin/matrices-riesgos/data-access/matrices-riesgos.service.ts`](../../frontend/rl-app/src/app/features/admin/matrices-riesgos/data-access/matrices-riesgos.service.ts) *(modificado)*: método `obtenerProyeccionDinamicaEvaluacion(evaluationId)`.
- [`frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.ts`](../../frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.ts) *(modificado)*: integración en `abrirMatrizCompleta` / `cerrarMatrizCompleta` con guarda de secuencia anti-race-condition y validación estricta de identidad `evaluationId` / `versionId`.
- [`frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.html`](../../frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.html) *(modificado selectivamente)*: renderizado de `<app-evaluacion-detalle-dinamico>` dentro del modal institucional existente cuando `!esContratoInstitucional82`, preservando intactas las líneas locales ajenas de `COD` sin incluirlas en el commit.
- [`frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.p07-detalle-dinamico.spec.ts`](../../frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.p07-detalle-dinamico.spec.ts) *(creado)*: 5 pruebas focales Angular (formularios de 10/15/25/150 campos en solo lectura, cero controles editables en el DOM, rechazo fail-closed por discrepancia `EVA_ID`/`VER_ID`, cancelación de respuesta tardía al cerrar).

---

## 3. Evidencias ejecutadas y verificadas en esta intervención

### 3.1 Pruebas locales y preflight
- `tools/p06-qa-runner.ps1 -Mode PREFLIGHT`: **`P06_PACKAGE_INTEGRITY=PASS`**, **`P06_PREFLIGHT=PASS`** (`backend/RL.API/Program.cs` mantiene hash exacto `0db901f605f68dd2ab8014620b6fc6406adc91d5f565506141c87a2219b54237`).
- Backend focal (`DynamicEvaluationProjectionTests` + `MatricesRiesgosP05` + `MatricesRiesgosPhase11ReportExportTests`): **42/42 PASS** (`8/8` P07 + `34/34` P05/exportaciones).
- Frontend: `npm run lint` **0 errores**; `p07-detalle-dinamico.spec.ts` **5/5 PASS**, `p06-consolidado.spec.ts` **14/14 PASS**, `operaciones.spec.ts` **11/11 PASS**.

### 3.2 Verificación en vivo sobre Oracle XE local aislado (`LOCAL_XE`, `127.0.0.1:5045` -> `rl-oracle-xe-local`)
Ejecutada sobre `9bfdd7f4bf0f5476cb82035804a0819ad23a4fc4` sin tocar Oracle institucional:
- Sin token: **`HTTP 401`** (`P07_XE_no_token_status=401`).
- Evaluación inexistente: **`HTTP 404`** (`P07_XE_not_found_status=404`).
- Evaluación real (`EVA_ID=87`, `VER_ID=61`, `MATRIZ_RIESGOS_LAFT`, `v1`): **`HTTP 200`** (`matchesEvaId=true`, `matchesVerId=true`, `esContratoInstitucional82=true`, `totalSecciones=4`, `totalCampos=12`, `totalCamposVisibles=12`).
- Integridad de cero mutaciones: **`P07_XE_zero_mutation=true`** (verificados `EVA_VERSION_ROW`, `VER_HASH` y conteo de `RL_AUDITORIA` idénticos antes y después del `GET`).
- Bundle UAT aislado (`http://127.0.0.1:4201` -> `http://127.0.0.1:5045`): recompilado con P07 y verificado sin llamadas al puerto institucional `5043` (`UAT_DIST_5043_HITS=0`).

### 3.3 Quality Gate integral en GitHub Actions
- Gate previo [50130160593](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50130160593) sobre `a4f1f48b`: `failure` únicamente en `Verify P06 QA package integrity` (`PACKAGE_HASH_MISMATCH` en `Program.cs`), resuelto en `9bfdd7f4`.
- **Quality Gate definitivo [50131361030](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50131361030)** sobre `9bfdd7f4bf0f5476cb82035804a0819ad23a4fc4`: **`completed / success`** (57/57 pasos PASS, 0 FAIL: `P06_PACKAGE_INTEGRITY`, `SECURITY_AUDIT`, analizadores .NET, ESLint, contratos FE/BD/modales/tema, Oracle XE P0F/Matrices/P05/Issue #62/Issue #65 47/47/Package A/B3/5 pares PDF-Excel, suite completa backend/frontend/Playwright E2E, 59/59 identidades, 2,006/2,006 cálculos y contenedores non-root).

---

## 4. Límites, pendientes y salvaguardas

- **Pendiente externo:** UAT visual y funcional del propietario (`Javier Mejía`) en `http://127.0.0.1:4201` y posterior revisión independiente de `CHAT`.
- **No ejecutado por política:** ninguna operación ni prueba contra Oracle institucional, `main` ni producción (`ORACLE_INSTITUCIONAL/MAIN/PROD=UNTOUCHED`).
- **Trabajo ajeno preservado:** se conservaron intactos los cambios locales no publicados de `COD` en el árbol de trabajo (`matrices-riesgos.component.html` líneas 334–342, `matrices-uat-integral.spec.ts` y `matrices-riesgos.component.p06-consolidado.spec.ts`).
- **Alcance respetado:** P05, P06, exportaciones Excel/PDF y P08–P17 no fueron modificados ni iniciados.
- **Seguridad documental:** `SECURITY_SCAN=CLEAN_NO_SECRETS_NO_PII`.
