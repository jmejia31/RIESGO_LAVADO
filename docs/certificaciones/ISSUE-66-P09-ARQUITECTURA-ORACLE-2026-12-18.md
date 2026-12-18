# Expediente Técnico — Issue #66 · Punto P09: Arquitectura y Compatibilidad Oracle (2026-12-18)

## 1. Identificación y trazabilidad

| Campo | Valor |
|---|---|
| **Colaborador** | `ANTIG` |
| **Orden atendida** | [Issue #66 · comentario #7845873871](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-7845873871) |
| **Rama** | `desarrollo` (`main` y `PROD` intactos) |
| **Baseline de partida** | `d09a35b390c468d36b23424055dd0a9d7da8be14` (P08 sobre `7821e5b4`, Gate [50319194617](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50319194617) `completed / success`) |
| **SOURCE_CODE_SHA** | `6656ba5b1be73d4b15186ba509ebf47447bbbf24` (secuencia `e3e33b2e` → `6656ba5b`, 3 archivos) |
| **Quality Gate intermedio** | [50334261149](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50334261149) (`e3e33b2e`) — `failure` (descubrió defecto real `ORA-01013` por falta de guarda `CancellationToken` previa a `OpenAsync`) |
| **Quality Gate final certificado** | [50335266206](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50335266206) (`6656ba5b`) — **`completed / success`** (`Detect CI scope`: `6/6 PASS, 2 SKIP`; `Validator, analyzers, build, tests, coverage, E2E and containers`: **`58/58 PASS, 0 FAIL, 0 SKIP`**) |
| **Respaldo reversible local (custodia)** | `database_custodia_local/Respaldos/Issue-66-Punto-9/issue66-p09-baseline-20261218.bundle` (`git bundle verify` PASS, SHA-256 `59A1F9105D0EE606A55433D97C09D05D5236D9D3AFDA37097FE2BC3AA69E9338`) |
| **DDL requerido** | **`DDL=NO`** (modelo físico C2 existente demostrado suficiente; cero tablas, columnas, índices, secuencias, vistas o migraciones nuevas) |
| **Oracle institucional** | **NO INSPECCIONADO / NO CERTIFICADO / NO MODIFICADO** (`ACCESS_RESTRICTED`; toda evidencia física procede exclusivamente de Oracle XE 11.2.0.2 descartable en CI) |
| **SECURITY_SCAN** | `PASS` (GitHub Actions `50335266206`) |
| **Estado** | `READY_FOR_INDEPENDENT_REVIEW` (`P09_CLOSED=NO` hasta revisión independiente de `CHAT`; `P10=NOT_STARTED`) |

---

## 2. Mapa físico C2 inventariado (fuentes versionadas)

> **Distinción explícita:** las tablas base (18 objetos en `06_reconstruir_modelo_17_tablas.sql` + `59_apply_catalog_revision_history.sql`) se distinguen del inventario ampliado de cálculo y gobernanza (`15`, `29`, `47`, `51`, `54`, `62`) y de las tablas transversales (`RL_USUARIOS`, `RL_ROLES`, `RL_USUARIO_CAPACIDADES`, `RL_AUDITORIA`). Scripts `67`–`70` y reconstrucción `06` no fueron modificados ni ejecutados contra Oracle institucional.

| Grupo | Tabla | PK / UQ / FK principales | Columnas clave / CLOB / Constraints | Cardinalidad y uso verificado | Script fuente |
|---|---|---|---|---|---|
| Base C2 | `RL_MR_FAMILIAS_FORMULARIO` | `PK_RL_MR_FAMILIAS(FAM_ID)`, `UQ_RL_MR_FAM_COD(FAM_CODIGO)`, `UQ_RL_MR_FAMILIA_DEFAULT` (índice funcional `FAM_PREDETERMINADA=1`) | `FAM_ACTIVO(0,1)`, `FAM_PREDETERMINADA(0,1)`, `FAM_ARCHIVADA(0,1)` | `1:N` con versiones; lectura de contexto sin escribir default | [`06`](../../database/19_matrices_riesgos/transicion/06_reconstruir_modelo_17_tablas.sql), [`29`](../../database/19_matrices_riesgos/transicion/29_ddl_familia_predeterminada_fp1.sql), [`54`](../../database/19_matrices_riesgos/transicion/54_ddl_ciclo_vida_familias_archivado.sql) |
| Base C2 | `RL_MR_VERSIONES_FORMULARIO` | `PK_RL_MR_VERSIONES(VER_ID)`, `FK_RL_MR_VER_FAM→FAM_ID`, `FK_RL_MR_VER_USR→USR_ID`, `UQ_RL_MR_VER_FAM_VER(VER_FAMILIA_ID,VER_VERSION)` | `VER_JSON CLOB NOT NULL`, `VER_HASH VARCHAR2(64)`, `CK_RL_MR_VER_EST`, `CK_RL_MR_VER_VIG` | `1:N` con evaluaciones; definición histórica inmutable al publicarse | [`06`](../../database/19_matrices_riesgos/transicion/06_reconstruir_modelo_17_tablas.sql) |
| Base C2 | `RL_MR_RIESGOS` | `PK_RL_MR_RIESGOS(RIE_ID)`, `UQ_RL_MR_RIE_COD(RIE_CODIGO)`, `FK_RL_MR_RIE_USR→USR_ID` | `RIE_ACTIVO(0,1)`, `RIE_CODIGO VARCHAR2(30)`, `RIE_NOMBRE VARCHAR2(250)` | `1:N` con evaluaciones; join estricto por `EVA_RIESGO_ID = RIE_ID` | [`06`](../../database/19_matrices_riesgos/transicion/06_reconstruir_modelo_17_tablas.sql) |
| Base C2 | `RL_MR_EVALUACIONES_RIESGO` | `PK_RL_MR_EVALUACIONES(EVA_ID)`, `FK_RL_MR_EVA_RIE→RIE_ID`, `FK_RL_MR_EVA_VER→VER_ID`, `FK_RL_MR_EVA_USR→USR_ID` | `EVA_DATOS_JSON CLOB NOT NULL`, `EVA_CALCULOS_JSON CLOB NOT NULL`, `EVA_FECHA_REGISTRO DATE`, `EVA_VERSION_ROW`, `EVA_ACTIVO(0,1)` | Raíz de consulta; filtro obligatorio `EVA_ACTIVO = 1`; control optimista `EVA_VERSION_ROW` | [`06`](../../database/19_matrices_riesgos/transicion/06_reconstruir_modelo_17_tablas.sql) |
| Base C2 | `RL_MR_PROYECCIONES_EVALUACION` | `PK_RL_MR_PROYECCIONES(PROY_ID)`, `FK_RL_MR_PROY_EVA→EVA_ID`, `UQ_RL_MR_PROY_EVA(PROY_EVALUACION_ID)` | `PROY_VRI/VRR NUMBER(8,2)`, `PROY_NIVEL_*`, `PROY_FECHA_EVAL` | **`0:1` opcional (`LEFT JOIN`)**; formularios sin cálculo operan sin fila ficticia | [`06`](../../database/19_matrices_riesgos/transicion/06_reconstruir_modelo_17_tablas.sql) |
| Base C2 | `RL_MR_FLUJOS_EVALUACION` | `PK_RL_MR_FLUJOS(FLU_ID)`, `FK_RL_MR_FLU_EVA→EVA_ID`, `FK_RL_MR_FLU_USR→USR_ID` | `CK_RL_MR_FLU_EST` (6 estados), `FLU_FECHA DATE` | **`1:N`**; último estado determinista por `ROW_NUMBER() OVER(PARTITION BY FLU_EVALUACION_ID ORDER BY FLU_FECHA DESC, FLU_ID DESC)` | [`06`](../../database/19_matrices_riesgos/transicion/06_reconstruir_modelo_17_tablas.sql) |
| Base C2 | `RL_MR_CONTROLES_RIESGO` / `RL_MR_EVALUACIONES_CONTROL` | `PK_RL_MR_CONTROLES`, `FK_RL_MR_CON_EVA→EVA_ID`; `PK_RL_MR_EVAL_CONTROLES`, `FK_RL_MR_ECO_CON→CON_ID` | `CK_RL_MR_CON_TIPO/AUTO/MON_EF`, `CK_RL_MR_ECO_EF(0..100)` | `1:N` por evaluación y `1:N` por control | [`06`](../../database/19_matrices_riesgos/transicion/06_reconstruir_modelo_17_tablas.sql), [`51`](../../database/19_matrices_riesgos/transicion/51_ddl_bloque6.sql) |
| Base C2 | `RL_MR_PLANES` / `RL_MR_ACTIVIDADES` | `PK_RL_MR_PLANES`, `FK_RL_MR_PLA_EVA→EVA_ID`; `PK_RL_MR_ACTIVIDADES`, `FK_RL_MR_ACT_PLAN→PLA_ID` | `PLA_MONITOREO_SEGUIMIENTO/RESPONSABLES/RECURSOS VARCHAR2(1000 CHAR)`, `CK_RL_MR_PLA_AV/PR`, `CK_RL_MR_ACT_AV` | `1:N` por evaluación y `1:N` por plan | [`06`](../../database/19_matrices_riesgos/transicion/06_reconstruir_modelo_17_tablas.sql), [`47`](../../database/19_matrices_riesgos/transicion/47_ddl_bloque4_plan_campos.sql) |
| Base C2 | `RL_MR_SENALES_ALERTA` / `RL_MR_AUTOMONITOREO` | `FK_RL_MR_ALE_EVA→EVA_ID`; `FK_RL_MR_MON_EVA→EVA_ID`, `FK_RL_MR_MON_USR→USR_ID` | `CK_RL_MR_ALE_EST`, `MON_OBSERVACIONES_AREA/UGR VARCHAR2(2000 CHAR)` | `1:N` por evaluación | [`06`](../../database/19_matrices_riesgos/transicion/06_reconstruir_modelo_17_tablas.sql), [`51`](../../database/19_matrices_riesgos/transicion/51_ddl_bloque6.sql) |
| Base C2 | `RL_MR_EVIDENCIAS` / `RL_MR_EVIDENCIAS_VINCULOS` | `PK_RL_MR_EVIDENCIAS`, `FK_RL_MR_EVV_EVI→EVI_ID`, `UQ_RL_MR_EVV_UNICO(EVV_EVIDENCIA_ID,EVV_TIPO_ENTIDAD,EVV_ENTIDAD_ID)` | `CK_RL_MR_EVI_TAM(>0)`, `CK_RL_MR_EVV_TIPO` (7 entidades) | Vínculo polimórfico tipado; índice `IDX_RL_MR_EVV_ENTIDAD` | [`06`](../../database/19_matrices_riesgos/transicion/06_reconstruir_modelo_17_tablas.sql) |
| Base C2 | `RL_MR_CATALOGOS` / `RL_MR_ELEMENTOS_CATALOGO` / `RL_MR_CATALOGOS_REVISIONES` | `PK_RL_MR_CATALOGOS`, `FK_RL_MR_ELE_CAT→CAT_ID`, `FK_RL_MR_CAT_REV_CAT→CAT_ID`, `UQ_RL_MR_CAT_REV_VER` | `CREV_SNAPSHOT_JSON CLOB NOT NULL`, `CK_RL_MR_CAT_REV_HASH(LENGTH=64)` | Biblioteca central + historial de revisiones inmutables | [`06`](../../database/19_matrices_riesgos/transicion/06_reconstruir_modelo_17_tablas.sql), [`59`](../../database/19_matrices_riesgos/transicion/59_apply_catalog_revision_history.sql) |
| Base C2 | `RL_MR_REGLAS_CALCULO` | `PK_RL_MR_REGLAS`, `UQ_RL_MR_REG_COD(REG_CODIGO,REG_VERSION)` | `REG_ALGORITMO_ID`, `CK_RL_MR_REG_ACT` | Contrato histórico válido | [`06`](../../database/19_matrices_riesgos/transicion/06_reconstruir_modelo_17_tablas.sql) |
| Cálculo 3.12 | `RL_MR_FORMULAS`, `RL_MR_FORMULA_VERSIONES`, `RL_MR_FORMULA_USOS`, `RL_MR_FUNCIONES`, `RL_MR_FUNCION_VERSIONES`, `RL_MR_FUNCION_ARGUMENTOS`, `RL_MR_PARAMETROS_CALCULO`, `RL_MR_PARAMETRO_VERSIONES` | PK/FK/UQ por recurso y versión + 6 índices `IDX_RL_MR_FOV_FOR`, `FUS_VERF`, `FUS_FOV`, `FUV_FUN`, `FUA_FUV`, `PAV_PAC` + 8 secuencias | Expresiones y versiones gobernadas | `1:N` por recurso; vínculo `FUS_VERSION_FORMULARIO_ID → VER_ID` | [`15`](../../database/19_matrices_riesgos/transicion/15_ddl_configuracion_calculo_312.sql) |
| Pins Nivel 5 | `RL_MR_CALC_PUBLICACIONES`, `RL_MR_CALC_PUBLICACION_DEPS` | `RCP_ID→RCD_PUBLICACION_ID`, `RCD_REVISION_ID→CREV_ID` + 2 secuencias | **2 triggers de inmutabilidad:** `TRG_RL_MR_CALC_PUB_IMM` (`-20657`) y `TRG_RL_MR_CALC_PIN_IMM` (`-20658`) | Historial y pins transitivos inmutables | [`62`](../../database/19_matrices_riesgos/transicion/62_apply_resource_publication_pins.sql) |
| Transversal | `RL_USUARIOS`, `RL_ROLES`, `RL_USUARIO_CAPACIDADES`, `RL_AUDITORIA` | `USR_ID`, `IDX_RL_UCP_CAP(UCP_CAPACIDAD,UCP_ACTIVO)` | `UCP_ACTIVO = 1` (`NULL` nunca concede capacidad) | Registrador, capacidades y auditoría | [`01`](../../database/01_create_tables.sql), [`51`](../../database/19_matrices_riesgos/transicion/51_ddl_bloque6.sql) |

**Secuencias C2:** 18 secuencias base (`SEQ_RL_MR_*` en `modelo_17_objetos.json`) + 8 secuencias de cálculo (`15`) + 2 secuencias de publicaciones/pins (`62`).  
**Índices críticos C2 verificados físicamente en Oracle XE (`USER_INDEXES`, `STATUS='VALID'`):** `6/6` (`IDX_RL_MR_EVA_VER`, `IDX_RL_MR_EVA_RIE`, `IDX_RL_MR_VER_VIG`, `IDX_RL_MR_FLU_EVA_FEC`, `IDX_RL_MR_PROY_BUSQ`, `IDX_RL_MR_EVV_ENTIDAD`).  
**Vistas permanentes nuevas:** `0`. **Triggers:** únicamente los 2 de inmutabilidad de publicaciones/pins (`62`).

---

## 3. Matriz de auditoría de consultas, planes, mediciones e integridad (Oracle XE 11.2.0.2 CI)

> **Límite explícito:** las mediciones y planes siguientes corresponden **exclusivamente** al contenedor descartable Oracle XE 11.2.0.2 en GitHub Actions (`50335266206`, dataset sintético de 202 evaluaciones / 1,050 IDs en batch / CLOB de 38,870 caracteres) y **no se extrapolan a producción ni certifican Oracle institucional**.

| Consulta / Escenario | Repositorio / Contrato | Índice / Plan `DBMS_XPLAN` real en XE (`50335266206`) | Medición real en XE | Integridad y controles verificados |
|---|---|---|---|---|
| **Q1 — Conteo consolidado y riesgos distintos** (`COUNT(*)`, `COUNT(DISTINCT e.EVA_RIESGO_ID)`) | `MatricesRiesgosRepository.EjecutarConsultaEvaluacionesConsolidadasAsync` | `SORT AGGREGATE` → `HASH GROUP BY` → `NESTED LOOPS` → `INDEX RANGE SCAN IDX_RL_MR_VER_VIG` → `INDEX RANGE SCAN IDX_RL_MR_EVA_VER` → `TABLE ACCESS BY INDEX ROWID RL_MR_EVALUACIONES_RIESGO` | Incluido en `PAGE_202 = 517 ms` (count + página + opciones) | `e.EVA_ACTIVO = 1`, joins estrictos por FK, `LEFT JOIN PROY`, bind params, `TotalEvaluaciones(202) ≠ TotalRiesgos(201)` |
| **Q2 — Paginación `ROWNUM` Oracle 11g con orden estable** | `MatricesRiesgosRepository.EjecutarConsultaEvaluacionesConsolidadasAsync` + `ConstruirOrdenEvaluacionesConsolidadas` | `COUNT STOPKEY` → `SORT ORDER BY STOPKEY` → `NESTED LOOPS` → `INDEX RANGE SCAN IDX_RL_MR_VER_VIG` → `INDEX RANGE SCAN IDX_RL_MR_EVA_VER` → `TABLE ACCESS BY INDEX ROWID RL_MR_EVALUACIONES_RIESGO` | `PAGE_202 = 517 ms` (202 filas, 5 páginas de 50) | Desempate obligatorio por `e.EVA_ID`, allowlist estricta de orden, 0 duplicados/0 omisiones entre páginas, SQLi `' OR 1=1 --` → `0` filas |
| **Q3 — Proyección batch dinámica y límite `IN` > 1000 (`ORA-01795`)** | `DynamicEvaluationProjectionReadRepository.ReadManyAsync` (`BatchSize = 500`) | `NESTED LOOPS` → `INDEX RANGE SCAN IDX_RL_MR_EVA_VER` → `TABLE ACCESS BY INDEX ROWID RL_MR_EVALUACIONES_RIESGO` | `DYN_BATCH_1050 = 1,289 ms` (1,050 IDs → 3 chunks) | **`QueryCount = 9`** (`ceil(1050/500) * 3`), 0 N+1, 0 `ORA-01795`, `IsolationLevel.Serializable` + `RollbackAsync`, `userId <= 0` rechazado (`null`) |
| **Q4 — Proyección batch institucional 82 campos > 1000 IDs** | `InstitutionalProjectionReadRepository.ReadManyAsync` (`BatchSize = 500`) | Set-based por chunks de 500 sobre `EVA`, `RIE`, `CON`, `PLA/ACT`, `ALE`, `MON`, `EVV` | `INST_BATCH_1050 = 698 ms` (1,050 IDs → 3 chunks) | **`QueryCount = 23`** (`ceil(1050/500) * 7 + 2`), `ReadRisksBatchAsync` también acotado a `≤500`, `UCP_ACTIVO = 1` (`NULL` no autoriza) |
| **Q5 — `CLOB > 32K` + Unicode (`VER_JSON`, `EVA_DATOS_JSON`, `EVA_CALCULOS_JSON`)** | `MatricesRiesgosRepository` (escritura `OracleDbType.Clob`) + `DynamicEvaluationProjectionReadRepository` (lectura) | Lectura directa por `PK_RL_MR_EVALUACIONES` y `PK_RL_MR_VERSIONES` | `LEN = 38,870` caracteres (`áéíóúñÜ¿¡—€`) | Igualdad exacta carácter a carácter sin truncamiento >32 KB; `EVA_VERSION_ROW` sin mutación tras lectura |
| **Q6 — Cancelación (`CancellationToken`) y aislamiento solo lectura** | `DynamicEvaluationProjectionReadRepository` + `InstitutionalProjectionReadRepository` | Cortocircuito previo a `CreateConnection()` / `OpenAsync()` | `P09_XE_CANCEL_READONLY=PASS` | **Defecto real corregido:** antes de `6656ba5b`, ODP.NET lanzaba `OracleException ORA-01013` en `OpenAsync`; ahora lanza `OperationCanceledException` sin abrir conexión |
| **Q7 — Fail-closed sin familia predeterminada (`NULL` / `0`)** | `MatricesRiesgosRepository` + `MatricesRiesgosAppService` | Consulta `FAM_PREDETERMINADA = 1` | Verificado en `ISSUE66_P05_ORACLE_XE=PASS` | `SinFamiliaPredeterminada = true`, `0` filas, sin fallback silencioso a todas las familias |

---

## 4. Defecto real demostrado y corrección quirúrgica aplicada

- **Defecto demostrado en Gate intermedio [50334261149](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50334261149) (`e3e33b2e`):** al invocar `DynamicEvaluationProjectionReadRepository.ReadAsync`/`ReadManyAsync` o `InstitutionalProjectionReadRepository.ReadAsync`/`ReadManyAsync` con un `CancellationToken` ya cancelado, `connection.OpenAsync(cancellationToken)` delegaba en `OracleConnectionInternal.OpenAsyncHelper` que arrojaba `OracleException (ORA-01013: User requested cancel of current operation)` en lugar de `OperationCanceledException`, además de intentar abrir conexión del pool innecesariamente.
- **Delta mínimo aplicado (`6656ba5b`, +3 líneas productivas, 0 DDL, 0 cambios frontend):**
  - [`DynamicEvaluationProjectionReadRepository.cs`](../../backend/RL.API/Features/MatricesRiesgos/Persistence/DynamicEvaluationProjectionReadRepository.cs): `cancellationToken.ThrowIfCancellationRequested();` antes de `database.CreateConnection()` en `ReadManyAsync`.
  - [`InstitutionalProjectionReadRepository.cs`](../../backend/RL.API/Features/MatricesRiesgos/Persistence/InstitutionalProjectionReadRepository.cs): `cancellationToken.ThrowIfCancellationRequested();` antes de `database.CreateConnection()` en `ReadManyAsync` y `ReadAsync`.
- **Prueba focal agregada (`e3e33b2e`):**
  - [`MatricesRiesgosP05OracleIntegrationTests.cs`](../../backend/RL.API.Tests/Features/MatricesRiesgos/MatricesRiesgosP05OracleIntegrationTests.cs): sección P09 dentro de `P05_EvaluacionesConsolidadas_CertificacionFisicaOracleXe11g` (`USER_INDEXES` 6/6, `EXPLAIN PLAN` + `DBMS_XPLAN.DISPLAY` Q1/Q2/Q3, `Stopwatch`, batch 1,050 IDs > límite `IN` 1,000, CLOB 38,870 Unicode, `CancellationToken` y no mutación).

---

## 5. Pruebas reutilizadas, ejecutadas en CI y omitidas

- **Ejecutadas y verificadas en CI — Quality Gate [50335266206](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50335266206) (`6656ba5b`, `58/58 PASS, 0 FAIL, 0 SKIP`):**
  - `ISSUE66_P05_ORACLE_XE=PASS` (incluye P09: `P09_XE_INDEXES=6/6`, `P09_XE_EXPLAIN_Q1/Q2/Q3`, `P09_XE_BATCH_1050_IN_LIMIT=PASS DYN_Q=9 INST_Q=23`, `P09_XE_TIMING_MS PAGE_202=517 DYN_BATCH_1050=1289 INST_BATCH_1050=698`, `P09_XE_CLOB_38K_UNICODE=PASS LEN=38870`, `P09_XE_CANCEL_READONLY=PASS`).
  - `MATRICES_XE_REPOSITORY_TESTS_EXECUTED=16 / PASSED=16 / SKIPPED=0`.
  - `ISSUE65_LEVEL5_ORACLE_XE=PASS` (`47/47`), `BLOCK12_ORACLE_59_IDENTITY_DB_API_CONSOLIDATED=59/59`, paridad 34 fórmulas / 2,006 cálculos / 5 pares PDF-Excel, analizadores .NET, ESLint, `npm audit`, Angular unitarias, Playwright E2E y contenedores no-root.
- **Reutilizadas como evidencia estática vigente:** validadores de scripts SQL (`validate_database_scripts.ps1`, `validate_db03_oracle_profiling.ps1`), ejecutados dentro del mismo Gate `50335266206`.
- **Omitidas localmente por mandato expreso de `#7845873871`:** cero instalaciones, builds, lint, pruebas unitarias/integración, Docker, Oracle XE local, Playwright local ni consultas/escrituras a Oracle institucional.

## 6. Riesgos, límites y cierre

- **Límite Oracle XE vs producción:** los tiempos (`517 ms`, `1,289 ms`, `698 ms`) y planes `DBMS_XPLAN` se obtuvieron en Oracle XE 11.2.0.2 descartable con 202 filas sintéticas; no sustituyen profiling DBA (`DB-03`) sobre volumen y estadísticas reales de Oracle institucional.
- **Impacto UAT:** sin impacto visual ni cambios en frontend, endpoints, contratos DTO o datos históricos.
- **Preservación:** `P01–P08`, `MP01 v1/v2` en borrador, 47 recursos, 59 identidades, `main`, `PROD` y cambio local ajeno (`MatricesRiesgosReportesController.cs`) intactos. **STOP P09; P10 no iniciado.**
