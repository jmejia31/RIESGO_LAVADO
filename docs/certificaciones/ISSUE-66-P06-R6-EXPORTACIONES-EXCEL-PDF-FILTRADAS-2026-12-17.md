# Expediente de Certificación — Issue #66, P06-R6: Exportaciones Excel y PDF de Evaluaciones Consolidadas Respetando Filtros (2026-12-17)

- **Autor:** `ANTIG`
- **Orden correctiva:** [Issue #66 `#7810902514`](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-7810902514)
- **Rama:** `desarrollo`
- **Baseline previo:** `f5ca84c44770b223c59486a06f85cfbe740a6b9b`
- **Respaldo previo verificado (`git bundle verify` PASS):** `database_custodia_local/Respaldos/Issue-66-Punto-6/issue66-p06-r6-export-baseline-20261217.bundle` (SHA-256 `0620F1D30AD03B4E376DA4904B8F642501195FB41ADDF20E1E2E98036E4BA24D`)
- **`SOURCE_CODE_SHA`:** `18b72ad8bb9a0123de1738c550c3bff5b003e7f4` (secuencia `6e6bf3b1` → `8637e3ec` → `18b72ad8`)
- **Quality Gate integral VERDE:** [50099188185](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50099188185) — **`completed / success`** (**58/58 pasos PASS, 0 FAIL**, Job 1 control `success`, Job 2 principal `success`, `110/110` Playwright E2E PASS, `BLOCK12_ORACLE_XE_UI_RISK_IDENTITIES=59/59`, `BLOCK12_ORACLE_XE_FULL_MATRIX_UI_CALCULATIONS=2006/2006`, Oracle XE P05/Matrices/Issue #65 PASS, `SECURITY_AUDIT=PASS_FULL_TREE`, contenedores multistage PASS)
- **Estados acreditados:**
  - `P06_CONSOLIDATED_EXPORTS_FILTERED=PASS`
  - `P06_UAT_LOCAL_ENV=READY` (`http://127.0.0.1:4201` → `http://127.0.0.1:5045` → `LOCAL_XE`)
  - `P06_OWNER_UAT=PENDING` (aceptación visual y funcional definitiva exclusiva de Javier)
  - `P05=FORMALLY_CLOSED_BACKEND` | `USUARIOS_POINT1=FINAL_CLOSED` | `P07+=NOT_AUTHORIZED` | `ORACLE_INSTITUCIONAL/MAIN/PROD=UNTOUCHED`

---

## 1. Causa raíz identificada
1. En `MatricesRiesgosComponent.descargarConsolidado()`, los botones Excel y PDF de la pestaña **Evaluaciones Consolidadas** invocaban los endpoints legados `GET /api/matrices-riesgos/reportes/consolidado.xlsx` y `GET /api/matrices-riesgos/reportes/consolidado.pdf` con el DTO legado `FiltroReporteMatricesDto` (sin `modo`, `familiaId`, `versionId`, `registradorId`, ni `fechaRegistroDesde`/`fechaRegistroHasta`), provocando que siempre se consultara y exportara la matriz consolidada global completa (59 evaluaciones / ~188 páginas PDF), incluso con `buscar=ROP-CUMP-55` o con familias vacías.
2. Adicionalmente, la UI no distinguía la consulta efectivamente aplicada de ediciones posteriores en los filtros ni impedía la exportación cuando la consulta aplicada devolvía `0` evaluaciones.

---

## 2. Corrección quirúrgica aplicada (preservando exportadores legados y P05)

### Backend (aditivo, bajo `[Authorize]` + `[ModuloAuthorize(10)]` + `[AuditRequired]`)
- `backend/RL.API/Features/MatricesRiesgos/Persistence/IMatricesRiesgosRepository.cs`, `MatricesRiesgosRepository.cs`, `SafeMatricesRiesgosRepository.cs`: método aditivo `ListarEvaluacionesConsolidadasParaExportacionAsync`, compartiendo exactamente la misma consulta SQL, `WHERE`, `JOIN`, orden estable (`EVA_ID`) y guarda `sinFamiliaPredeterminada` de P05, **sin truncamiento por paginación (`ROWNUM`)** y sin consultar opciones innecesarias.
- `backend/RL.API/Features/MatricesRiesgos/Application/IMatricesRiesgosAppService.cs`, `MatricesRiesgosAppService.cs`, `CachedMatricesRiesgosAppService.cs`: método aditivo `ListarEvaluacionesConsolidadasParaExportacionAsync` compartiendo normalización y validación de familia/versión con `ListarEvaluacionesConsolidadasAsync` (sin caché compartida).
- `backend/RL.API/Features/MatricesRiesgos/MatricesRiesgosReportesController.cs`:
  - Nuevos endpoints aditivos `GET /api/matrices-riesgos/reportes/evaluaciones-consolidadas.xlsx` y `GET /api/matrices-riesgos/reportes/evaluaciones-consolidadas.pdf`.
  - Endpoints legados `consolidado.xlsx` y `consolidado.pdf` preservados intactos.
  - Cuando la consulta filtrada devuelve `0` evaluaciones, no se invoca `GetManyAsync` y se emite estado vacío explícito (`Sin información`, `Evaluaciones=0`) sin fuga de datos de otras familias.
  - Encabezado de filtros unificado (`Modo`, `Familia`, `VersiónId`, `RegistradorId`, `Estado`, `Desde`, `Hasta`, `Buscar`, `Evaluaciones=N`).

### Frontend (preservando botón Restablecer, filtros compactos, iconos Excel/PDF y vista previa)
- `frontend/rl-app/src/app/features/admin/matrices-riesgos/data-access/matrices-riesgos.service.ts`: métodos aditivos `descargarEvaluacionesConsolidadasExcel` y `descargarEvaluacionesConsolidadasPdf` compartiendo `parametrosEvaluacionesConsolidadas(..., incluirPaginacion: false)`.
- `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.ts` y `.html`:
  - Registro explícito de `consultaConsolidadoAplicada`, `filtrosConsolidadoPendientesDeAplicar` y `puedeExportarConsolidado`.
  - Bloqueo explícito de exportación cuando existen `0` evaluaciones o cuando se editaron filtros sin presionar **Consultar**, manteniendo los botones verde Excel / rojo PDF y el modal de vista previa institucional (`Matriz_Riesgos.xlsx` / `Matriz_Riesgos.pdf`).

---

## 3. Verificación automatizada y de archivos reales descargados en `LOCAL_XE` (`127.0.0.1:5045`)

### Pruebas unitarias focales y regresión
- **Backend:** `34/34 PASS` (`MatricesRiesgosPhase11ReportExportTests` + `MatricesRiesgosP05EvaluacionesConsolidadasTests`).
- **Frontend:** ESLint `0` errores; `62/62 PASS` en suites focales (`p06-consolidado`, `operaciones`, `service`, `service.coverage`) + `21/21 PASS` en `tabs-independientes.spec.ts`.
- **Quality Gate integral:** [50099188185](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50099188185) — **`completed / success` (58/58 PASS, 0 FAIL)**.

### Verificación de contenido real de archivos `.xlsx` y `.pdf` descargados desde `rl-oracle-xe-local`
| Escenario (`127.0.0.1:5045`, `DatabaseProfile=LOCAL_XE`) | Excel `.xlsx` real | PDF `.pdf` real |
| :--- | :--- | :--- |
| **Sin token (401)** | **HTTP 401** | **HTTP 401** |
| **`FAMILIA=3&buscar=ROP-CUMP-55`** | **HTTP 200**, `7,043` B, **`dataRows=1`**, `ROP-CUMP-55=true`, `ROP-CUMP-58=false`, `Evaluaciones=1` | **HTTP 200**, `22,636` B, `%PDF-1.4..%%EOF`, `ROP-CUMP-55=true`, `ROP-CUMP-58=false`, `Evaluaciones=1` |
| **`FAMILIA=3&buscar=ROP-CUMP-58`** | **HTTP 200**, `7,231` B, **`dataRows=1`**, `ROP-CUMP-58=true`, `ROP-CUMP-55=false`, `Evaluaciones=1` | **HTTP 200**, `23,500` B, `ROP-CUMP-58=true`, `ROP-CUMP-55=false`, `Evaluaciones=1` |
| **`PREDETERMINADA` (`BLOCK7_FAMILIA`, 0 evaluaciones)** | **HTTP 200**, `6,616` B, `Sin información=true`, `Evaluaciones=0`, `ROP-CUMP-55=false` | **HTTP 200**, `1,841` B, `Evaluaciones=0`, `ROP-CUMP-55=false` |
| **`FAMILIA=3&pagina=1&registrosPorPagina=10`** | **HTTP 200**, `56,075` B, **`dataRows=59`** (sin truncar a 10), `Evaluaciones=59` | **HTTP 200**, `1,451,321` B, `Evaluaciones=59` |
