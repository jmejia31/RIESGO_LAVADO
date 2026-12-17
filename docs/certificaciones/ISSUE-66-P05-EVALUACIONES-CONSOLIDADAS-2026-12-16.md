# Expediente Técnico de Certificación — Issue #66 / Punto P05: Consulta Consolidada de Evaluaciones por `EVA_ID`

- **Fecha:** 2026-12-16 20:30 -06:00
- **Autor:** `ANTIG` (Antigravity)
- **Repositorio / Rama:** `jmejia31/RIESGO_LAVADO` / `desarrollo`
- **Órdenes vinculantes:** [Issue #66](https://github.com/jmejia31/RIESGO_LAVADO/issues/66), precisión operativa [#7792130805](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-7792130805), adenda vinculante [#7792058650](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-7792058650), orden de reanudación [#7791978752](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-7791978752), certificación independiente CHAT [#7793136341](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-7793136341) y orden de cierre exclusivo [#7793296370](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-7793296370)
- **Estado de madurez:** `IMPLEMENTED=YES` · `CI_GREEN=YES` · `TECHNICALLY_CERTIFIED=YES` (`CHAT #7793136341`) · **`P05=FORMALLY_CLOSED_BACKEND`** · `P06=NOT_STARTED / NOT_AUTHORIZED_FOR_EXECUTION`
- **Baseline previo verificado:** `78eb309e2eaebf1ad7e7a91334394d91137b2243`
- **`SOURCE_CODE_SHA`:** `e9cd969d17959d4df3a9430f657758242896c0d2`
- **Quality Gate integral:** [49956587890](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/49956587890) — **`completed / success` (dos jobs success: 58 pasos en job principal, 8 en job de control; 0 FAIL)**

---

## 1. Respaldo Reversible Previo Verificado

- **Ubicación local en custodia:** `database_custodia_local/Respaldos/Issue-66-Punto-1/issue66-p05-baseline-20261216.bundle`
- **SHA-256:** `F124936F35391BE51147EFE479094662A435B607F27AE1ACBC824CD9DA1D1D16`
- **Referencia respaldada:** `78eb309e2eaebf1ad7e7a91334394d91137b2243` (`HEAD`, `refs/heads/desarrollo`)
- **Integridad:** `git bundle verify` → `PASS`
- **Procedimiento de restauración:** `git fetch <bundle> refs/heads/desarrollo:refs/heads/restauracion-p05` (sin `reset --hard` destructivo).

---

## 2. Contrato Funcional y Arquitectónico Implementado (P05 Backend-Only)

### 2.1 Mecanismo Aditivo y No Regresión
- Se implementó el endpoint aditivo `GET /api/matrices-riesgos/evaluaciones/consolidadas` en `MatricesRiesgosController` reutilizando el circuito existente `MatricesRiesgosController → IMatricesRiesgosAppService → CachedMatricesRiesgosAppService → MatricesRiesgosAppService → IMatricesRiesgosRepository → SafeMatricesRiesgosRepository → MatricesRiesgosRepository`.
- **Preservación total de consumidores legacy:**
  - `GET /api/matrices-riesgos/evaluaciones` (`ListarEvaluacionesPaginadas`, usado por Mitigación y Monitoreo) no fue alterado.
  - `GET /api/matrices-riesgos/consolidado/paginado` y exportaciones legacy XLSX/PDF no fueron alterados.
  - Punto #1 (Usuarios del Sistema, `AuthController`, `AuthService`, sincronización F5 y confirmación única) permanece intacto y cerrado.
  - Cero tablas, columnas, vistas, secuencias, migraciones o SQL institucional.
  - Cero cambios de frontend (P06 y ajuste de ruta inicial reservados).

### 2.2 Política de Autorización y Caché
- Hereda `[Authorize]` y `[ModuloAuthorize(10)]` de `MatricesRiesgosController`, **sin restricción por nombre de rol**.
- Cualquier usuario autenticado, activo y con módulo 10 efectivo accede en solo lectura a todas las evaluaciones institucionalmente disponibles (todas las familias, versiones y registradores).
- Sin autenticación → `401 Unauthorized`; sin módulo 10 o con módulo 10 revocado en vivo → `403 Forbidden`.
- `CachedMatricesRiesgosAppService.ListarEvaluacionesConsolidadasAsync` delega directamente al servicio interno sin almacenar resultados en caché compartida, evitando contaminación entre actores.

### 2.3 Reglas de Contexto, Identidad Histórica, Fechas (`H04=A`) y SQL Oracle 11g
- **Modos explícitos (`Modo`):**
  - `PREDETERMINADA` (default al omitirse): resuelve familia con `FAM_PREDETERMINADA = 1 AND FAM_ACTIVO = 1 AND FAM_ARCHIVADA = 0`. Si no existe, retorna `SinFamiliaPredeterminada = true`, `Items = []`, `TotalEvaluaciones = 0`, `TotalRiesgos = 0` (**sin fallback silencioso a todas**). Admite `VersionId` opcional dentro de la familia predeterminada (`H01=A`); si `VersionId` pertenece a otra familia o no existe → `400 Bad Request` con mensaje sanitizado sin fuga.
  - `FAMILIA`: exige `FamiliaId > 0` existente (incluyendo familias archivadas/inactivas en solo lectura). Admite `VersionId` opcional perteneciente a esa familia; versión cruzada → `400 Bad Request`.
  - `TODAS_AUTORIZADAS`: selección explícita global; rechaza (`400`) combinación contradictoria con `FamiliaId` o `VersionId`.
- **Identidad histórica exacta:** `EVA_ID → EVA_VERSION_ID (VER_ID) → VER_FAMILIA_ID (FAM_ID)`; `EVA_RIESGO_ID (RIE_ID)` separado; etiqueta `VersionEtiqueta = "v{VER_VERSION}"` (nunca `VER_ID`).
- **Fechas (`H04=A`):** opera sobre la columna física `RL_MR_EVALUACIONES_RIESGO.EVA_FECHA_REGISTRO` (`DATE`, nunca `PROY_FECHA_EVAL`). Fechas calendario inclusivas `YYYY-MM-DD` (`America/Tegucigalpa`, UTC-6 sin DST) convertidas a intervalo semiabierto `[fechaDesde 00:00:00, fechaHasta + 1 día 00:00:00)` con `DateTimeKind.Unspecified` y `OracleDbType.Date` (sin doble desplazamiento). Mismo día válido; invertido o inválido → `400`.
- **Cardinalidad y paginación Oracle 11g:** `LEFT JOIN RL_MR_PROYECCIONES_EVALUACION` (no descarta evaluaciones sin proyección), `LEFT JOIN RL_USUARIOS`, último flujo por `ROW_NUMBER() OVER (PARTITION BY FLU_EVALUACION_ID ORDER BY FLU_FECHA DESC, FLU_ID DESC) = 1` (1 fila por `EVA_ID`), `SELECT COUNT(*), COUNT(DISTINCT e.EVA_RIESGO_ID)` en una sola consulta (`TotalEvaluaciones` vs `TotalRiesgos`), ordenamiento allowlist con desempate determinístico por `e.EVA_ID` y paginación `ROWNUM`.
- **Opciones coherentes (`IncluirOpciones = true`):** `Familias`, `Versiones` (acotadas a la familia resuelta cuando aplica) y `Registradores` (acotados al contexto resuelto), calculados sobre la misma conexión sin N+1.

---

## 3. Mapa de Archivos Modificados y Creados (`e9cd969d17959d4df3a9430f657758242896c0d2`)

| Archivo | Tipo | Cambio |
| --- | --- | --- |
| `backend/RL.API/Features/MatricesRiesgos/Contracts/Evaluaciones/ConsultaEvaluacionesConsolidadasDto.cs` | Nuevo | DTO de consulta aditivo P05 |
| `backend/RL.API/Features/MatricesRiesgos/Contracts/Evaluaciones/EvaluacionConsolidadaItemDto.cs` | Nuevo | DTO de ítem con identidad histórica, registrador, estado, `FechaRegistro` y `TieneProyeccion` |
| `backend/RL.API/Features/MatricesRiesgos/Contracts/Evaluaciones/EvaluacionesConsolidadasPaginadasDto.cs` | Nuevo | DTO de respuesta paginada (`TotalEvaluaciones`, `TotalRiesgos`, contexto resuelto y `Opciones`) |
| `backend/RL.API/Features/MatricesRiesgos/Domain/ConsultaEvaluacionesConsolidadasNormalizer.cs` | Nuevo | Validación estricta de modos, límites, fechas `H04=A`, estados y ordenamiento allowlist |
| `backend/RL.API/Features/MatricesRiesgos/Persistence/IMatricesRiesgosRepository.cs` | Editado | Firma `ListarEvaluacionesConsolidadasAsync` |
| `backend/RL.API/Features/MatricesRiesgos/Persistence/SafeMatricesRiesgosRepository.cs` | Editado | Delegación pass-through de `ListarEvaluacionesConsolidadasAsync` |
| `backend/RL.API/Features/MatricesRiesgos/Persistence/MatricesRiesgosRepository.cs` | Editado | Consulta SQL parametrizada Oracle 11g + conteos coherentes + opciones + orden allowlist con desempate `EVA_ID` |
| `backend/RL.API/Features/MatricesRiesgos/Application/IMatricesRiesgosAppService.cs` | Editado | Firma `ListarEvaluacionesConsolidadasAsync` |
| `backend/RL.API/Features/MatricesRiesgos/Application/CachedMatricesRiesgosAppService.cs` | Editado | Delegación sin caché compartida para `ListarEvaluacionesConsolidadasAsync` |
| `backend/RL.API/Features/MatricesRiesgos/Application/MatricesRiesgosAppService.cs` | Editado | Validación de contexto (`PREDETERMINADA`, `FAMILIA`, `TODAS_AUTORIZADAS`), `H01=A`, `400` sin fuga |
| `backend/RL.API/Features/MatricesRiesgos/MatricesRiesgosController.cs` | Editado | Acción aditiva `[HttpGet("evaluaciones/consolidadas")]` bajo `[Authorize]` + `[ModuloAuthorize(10)]` |
| `backend/RL.API.Tests/Features/MatricesRiesgos/MatricesRiesgosP05EvaluacionesConsolidadasTests.cs` | Nuevo | 27 pruebas unitarias, contrato HTTP, autorización (401/403/revocación/roles), caché y preservación legacy |
| `backend/RL.API.Tests/Features/MatricesRiesgos/MatricesRiesgosP05OracleIntegrationTests.cs` | Nuevo | Certificación física Oracle XE 11g (4 familias, >200 filas, empates, `H01=A`, `H04=A`, sin PROY, multi-FLU, archivada, SQLi, sin default) |
| `.github/workflows/quality-gates.yml` | Editado | Paso CI `Certify Issue 66 P05 consolidated evaluations against disposable Oracle XE` (`ISSUE66_P05_ORACLE_XE=PASS`) |

---

## 4. Evidencia de Verificación y Quality Gate

### 4.1 Verificación Local (Entorno Aislado + Oracle XE 11g Descartable en Puerto `1532`)
- `dotnet build RIESGO_LAVADO.sln --configuration Release --no-restore`: **PASS** (`0` errores).
- `MatricesRiesgosP05EvaluacionesConsolidadasTests`: **27 PASS / 0 FAIL / 0 SKIP**.
- `MatricesRiesgosP05OracleIntegrationTests` contra contenedor descartable `gvenzl/oracle-xe:11.2.0.2-faststart` (`127.0.0.1:1532`, eliminado con `docker rm -f` al finalizar): **1 PASS / 0 FAIL / 0 SKIP** (`31.9s`).
- Validadores locales: `validate_repository_structure.ps1` (**PASS**), `validate_database_scripts.ps1` (**PASS**), `validate_documentation_links.ps1` (**PASS**), `validate_agent_skills.py` (**PASS**, 14 skills).
- Nota de verificación local Windows: en la corrida global `dotnet test` local (`1,612 PASS / 1 FAIL / 30 SKIP`), el único fallo correspondió a un test preexistente fuera de P05 (`CalculoConfiguracionContractTests.cs:256`) sensible a `\n` vs `\r\n` en checkout Windows; en CI Linux (`49956587890`) pasó `100%`.

### 4.2 Quality Gate Integral en GitHub Actions (`49956587890`)
- **Enlace:** https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/49956587890
- **SHA evaluado:** `e9cd969d17959d4df3a9430f657758242896c0d2`
- **Resultado:** **`completed / success`** — `58/58` pasos PASS en job principal (`0 FAIL`), `6/8` PASS en job de control (`0 FAIL`).
- **Marcadores verificados directamente en log del run:**
  - `ISSUE66_P05_ORACLE_XE=PASS` (`1/1 PASS`, `0 SKIP`)
  - `MATRICES_XE_REPOSITORY_TESTS_PASSED=16` (`16/16 PASS`, `0 SKIP`)
  - `ISSUE65_XE_47_PUBLISHED=47/47`
  - Playwright E2E: `110 passed` + suites focales PASS
  - Bloques 6 (`8 PASS / 1 SKIP`), 8 (`1/1`), 10 (`1/1`), 59 identidades (`1/1`), 30 transiciones (`1/1`), 34 cálculos (`1/1`), 2,006 cálculos Oracle XE/API/exports (`1/1`): todos **PASS**
  - Contenedores multistage backend y frontend: **PASS**

---

## 5. Límites, Seguridad, Observaciones para P06 y Cierre Formal Backend

- `ORACLE_INSTITUCIONAL=UNTOUCHED` (`INSTITUTIONAL_ORACLE=0`, cero consultas o escrituras en Oracle institucional).
- `MAIN_PROD=UNTOUCHED`.
- `USUARIOS_POINT1=CLOSED` (`FINAL_CLOSED`, intacto).
- `P05=FORMALLY_CLOSED_BACKEND` (`TECHNICALLY_CERTIFIED / BACKEND_SCOPE_CLOSED` por revisión independiente `CHAT` [#7793136341](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-7793136341) y orden de cierre exclusivo [#7793296370](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-7793296370)).
- **Alcance explícito del cierre:** este cierre formal corresponde exclusivamente al alcance backend P05 sobre entorno sintético y Oracle XE 11g descartable; **no equivale** a UAT visual/funcional de P06 ni a prueba sobre Oracle institucional.
- **Observación no bloqueante reservada para P06:** los contadores en `Opciones` están contextualizados por familia; `TotalEvaluaciones` de la respuesta principal refleja los resultados filtrados y los totales de `Opciones` no deben presentarse en UI como KPIs filtrados.
- `P06=NOT_STARTED / NOT_AUTHORIZED_FOR_EXECUTION` (la autorización ejecutiva previa de P06 en `#7793136341` fue suspendida por `#7793296370` hasta nueva orden expresa del propietario; no se modificó UI, filtros frontend ni ruta de aterrizaje inicial; no se inició P07).
- `SECURITY_SCAN=PASS` (sin credenciales, sin secretos, sin datos personales ni dumps en el expediente).
