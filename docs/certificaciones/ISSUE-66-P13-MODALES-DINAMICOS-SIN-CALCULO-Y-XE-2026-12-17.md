# Expediente Técnico — Issue #66 Punto P13 (Subalcance Modales Dinámicos Crear/Editar, Formularios Sin Cálculo y Evidencia Física Oracle XE)

- **Fecha y hora local:** 2026-12-17 15:48 -06:00
- **Autor:** `ANTIG` (Antigravity)
- **Repositorio / Rama:** `jmejia31/RIESGO_LAVADO` / `desarrollo`
- **Órdenes técnicas atendidas:**
  - [Issue #66 — comentario #7818426822](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-7818426822) (ampliación definitiva P13)
  - [Issue #66 — comentario #7820073153](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-7820073153) (UAT `Prueba v2`, riesgo obligatorio y permisos)
  - [Issue #66 — comentario #7820522998](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-7820522998) (controles preventivos, riesgo residual y planes de mitigación)
  - [Issue #66 — comentario #7820857282](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-7820857282) (señales de alerta)
- **Baseline previo verificado:** `6bf5d27bdfdb280588046da9ecbbe6587c67ac95` (`0/0` divergencia con `origin/desarrollo`)
- **Respaldo previo verificado:** `database_custodia_local/Respaldos/Issue-66-Evaluaciones-Dinamicas/issue66-eval-dinamica-baseline-20261217.bundle` (`git bundle verify` PASS, SHA-256 `3F5B70F5D7F759BF1DB5DAC9325D7D592A87F3E59728E9F762F2B5A4DCA30091`)
- **Commits de código fuente (`SOURCE_CODE_SHA`):**
  - `c1e27cc71f82c8bff0aa7740188439b0c179309e` — `feat(matrices): unificar modales dinamicos Crear/Editar y persistencia sin calculos (P13)`
  - `cd48bba8b1bc956f8fa9a5cf012dfe2de3165768` — `fix(matrices): unificar contenedor nav por modal para contrato B01 en P13`
  - `6a707537f75f3dddffc00fa11b3cf54b3c25bc80` — `fix(matrices): preservar firma IncorporarMetadatosRegla y stubs legacy sin campos en P13`
  - `d123703b90301fdf18e1fcaeaf9fdd0ea504b372` — `fix(matrices): desenvolver definicionFormulario en validacion/calculo/P07 y alinear codigos institucionales E2E (P13)`
  - `29d58e72772d3fb9a917a1426cdcf2f0bf933817` — `fix(matrices): habilitar boton siguiente en estado inicial sin familia para contrato E2E footer`
  - `28461c9f6ca5dd9c08f0e94d8f141e4fdfd4d72f` — `fix(matrices): marcar pestanas de navegacion del modal con data-ui-control=navigation`
- **`SOURCE_CODE_SHA` definitivo:** `28461c9f6ca5dd9c08f0e94d8f141e4fdfd4d72f`
- **Quality Gate integral aprobado:** [50161498688](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50161498688) — **`completed / success`** (`Detect CI scope and validate control files` 8/8 PASS + `Validator, analyzers, build, tests, coverage, E2E and containers` 57/57 pasos PASS, 0 FAIL, duración 21m0s)
- **Estado acreditado:** `P13_SUBSCOPE_READY_FOR_OWNER_UAT` (`P13_FULL_CLOSED=NO`, `P07_OWNER_UAT=PENDING`)

---

## 1. Causas raíz comprobadas (con evidencia primaria)

1. **Modales Crear/Editar imponían 6 pestañas institucionales y orden invertido en Crear:**
   - `matrices-riesgos.component.html` ubicaba `<nav>` encima de `.modal-header-institutional` en Crear e iteraba siempre sobre `bloquesEvaluacion = [1..6]` en Crear y Editar.
   - **Corrección:** ambos modales siguen el orden estricto **ENCABEZADO INSTITUCIONAL -> PESTAÑAS DINÁMICAS -> ALERTAS -> CUERPO/CAMPOS DINÁMICOS -> BARRA DE ACCIONES**, preservando 100 % el tema dinámico, colores, iconos y estilos institucionales. Para formularios no institucionales se renderizan exactamente `N` pestañas (1->1, 2->2, 3->3, N->N) según `seccionesModal()`, reiniciando estado y respuestas al cambiar familia/versión y respetando `EVA_VERSION_ID` histórico en edición.
2. **Falsa exigencia de `frecuencia_inherente`/`impacto_inherente` 1–5 en formularios sin cálculo (`Prueba v1`/`v2`):**
   - `MatricesRiesgosAppService.ValidarYCalcularEvaluacionAsync` caía incondicionalmente en `_calculador.CalcularYValidarRiesgo(...)` cuando no había fórmulas gobernadas ni inline; además `MatricesRiesgosRepository.ResolverReglaVersionFormularioAsync` exigía `reglaCalculo` obligatoria incluso para formularios sin cálculo.
   - Adicionalmente, los formularios creados por el Constructor guardan `VER_JSON` envuelto en `{"definicionFormulario": {"secciones": [...], "catalogos": [...]}}`, lo que hacía que `EvaluationCalculationContractClassifier`, `FormularioValidador.ValidarRespuestasAsync`, `MatricesRiesgosAppService.ObtenerClavesFormulario`, `DynamicEvaluationProjectionMapper` y `MatricesRiesgosRepository.TryExtraerReferenciaRegla` no encontraran `secciones`.
   - **Corrección:** creado [`EvaluationCalculationContract.cs`](../../backend/RL.API/Features/MatricesRiesgos/Domain/EvaluationCalculationContract.cs) con clasificación explícita (`SinCalculo`, `InstitucionalLegacy`, `InlineDsl`, `Gobernado`, `Inconsistente` fail-closed) y desenvolvimiento consistente de `definicionFormulario` en los 5 componentes backend.
3. **Mensaje «No fue posible verificar los permisos actuales. Intente nuevamente.» (`#7820073153`):**
   - Evidenciado en `rl-20261217_006.log` (`14:32:00.679` -> `14:32:16.038`, 15.1 s): `Current authorization lookup failed (OracleException)` en `localhost:5043` (`PRODUCTION`), respondido correctamente en fail-closed (`HTTP 503`) por `ModuloAuthorizeAttribute.cs:118` ante un timeout transitorio de conexión a Oracle institucional. Se preservó intacta la autorización fail-closed.
4. **Errores en controles preventivos, riesgo residual y planes de mitigación (`#7820522998`) en entorno aislado `rl-oracle-xe-local`:**
   - Evidenciados en `rl-20261217_007.log` (`14:45`–`14:48`, `127.0.0.1:5045`): `ORA-00942: table or view does not exist` en `RL_UAT_LOCAL_XE` (creada en P06-R5 con privilegios mínimos de solo lectura) al consultar `SEQ_RL_MR_CONTROLES`, `SEQ_RL_MR_PROYECCIONES`, `SEQ_RL_MR_PLANES` y tablas `RL_MR_*`. Resuelto otorgando privilegios mínimos DML/secuencias de Matrices exclusivamente dentro de `rl-oracle-xe-local`.
5. **Error en registro de señales de alerta (`#7820857282`) en entorno aislado `rl-oracle-xe-local`:**
   - Evidenciado en `rl-20261217_007.log:2365` (`15:14:30.669`, `127.0.0.1:5045`): `ORA-00001: unique constraint (RIESGO_LAVADO.PK_RL_MR_SENALES) violated` en `MatricesRiesgosMonitoreoRepository.CrearAlertaAsync:96`, causado por desincronización de `SEQ_RL_MR_SENALES` (`SEQ_LAST < MAX(ALE_ID)=151`) junto con otras 7 secuencias `SEQ_RL_MR_*` tras la siembra histórica con IDs explícitos en `rl-oracle-xe-local`. Se resincronizaron todas las secuencias `SEQ_RL_MR_*` a `MAX(PK)+10` exclusivamente en `rl-oracle-xe-local`, sin alterar datos ni constraints.

---

## 2. Archivos creados y modificados (`SOURCE_CODE_SHA=28461c9f6ca5dd9c08f0e94d8f141e4fdfd4d72f`)

### Backend
- [`backend/RL.API/Features/MatricesRiesgos/Domain/EvaluationCalculationContract.cs`](../../backend/RL.API/Features/MatricesRiesgos/Domain/EvaluationCalculationContract.cs) *(creado)*
- [`backend/RL.API/Features/MatricesRiesgos/Domain/FormularioValidador.cs`](../../backend/RL.API/Features/MatricesRiesgos/Domain/FormularioValidador.cs) *(modificado — desenvolvimiento `definicionFormulario` en `ValidarRespuestasAsync`)*
- [`backend/RL.API/Features/MatricesRiesgos/Application/MatricesRiesgosAppService.cs`](../../backend/RL.API/Features/MatricesRiesgos/Application/MatricesRiesgosAppService.cs) *(modificado — clasificación explícita en `ValidarYCalcularEvaluacionAsync` y desenvolvimiento `definicionFormulario` en `ObtenerClavesFormulario`)*
- [`backend/RL.API/Features/MatricesRiesgos/Application/DynamicEvaluationProjectionMapper.cs`](../../backend/RL.API/Features/MatricesRiesgos/Application/DynamicEvaluationProjectionMapper.cs) *(modificado — desenvolvimiento `definicionFormulario` para P07)*
- [`backend/RL.API/Features/MatricesRiesgos/Persistence/MatricesRiesgosRepository.cs`](../../backend/RL.API/Features/MatricesRiesgos/Persistence/MatricesRiesgosRepository.cs) *(modificado — `ResolverReglaVersionFormularioAsync` permite `regla=null` solo para `SinCalculo` preservando firma de 4 parámetros de `IncorporarMetadatosRegla`)*
- [`backend/RL.API.Tests/Features/MatricesRiesgos/DynamicEvaluationWithoutCalculationTests.cs`](../../backend/RL.API.Tests/Features/MatricesRiesgos/DynamicEvaluationWithoutCalculationTests.cs) *(creado — 6 pruebas cubriendo clasificación explícita, `Prueba v1`/`v2` plana y envuelta en `definicionFormulario`, `InstitucionalLegacy` 1–5, `Inconsistente` fail-closed, `InlineDsl` y P07)*

### Frontend
- [`frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.ts`](../../frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.ts) *(modificado — `esContratoInstitucional6Bloques`, `pestanasDinamicasEvaluacion`, `seccionDinamicaActual`, limpieza al cambiar familia, no exigir proyección institucional en formularios dinámicos, mensajes diferenciados riesgo vs versión)*
- [`frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.html`](../../frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.html) *(modificado selectivamente — orden Encabezado -> Pestañas Dinámicas -> Cuerpo -> Acciones, contenedor único `<nav>` B01 con `data-ui-control="navigation"`, preservando intactos los hunks locales de `COD`)*
- [`frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.p13-modales-dinamicos.spec.ts`](../../frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.p13-modales-dinamicos.spec.ts) *(creado — 4 pruebas focales de orden DOM, 1/2/3/6 pestañas dinámicas, limpieza al cambiar familia y guardado/reapertura histórica)*

---

## 3. Evidencias ejecutadas y verificadas en esta intervención

### 3.1 Verificación física real de las 5 operaciones en Oracle XE aislado (`127.0.0.1:5045` -> `rl-oracle-xe-local`)
1. **Evaluación dinámica sin cálculos (`Prueba v2` envuelto en `definicionFormulario`, 2 secciones, 8 campos):** `401` sin token, `POST /evaluaciones/borrador` **`200`** (`evaId=98`), `GET /evaluaciones/98` **`200`** (`evaDataCalcJson="{}"`, `VRI=null`, `VRR=null`), `PUT /evaluaciones/98/borrador` **`200`**, `GET /evaluaciones/consolidadas` **`200`** (`consolidated_found=true`), `GET /evaluaciones/98/proyeccion` (P07) **`200`** (`esContratoInstitucional82=false`, `totalSecciones=2`, `totalCampos=8`, `nombre="Carlos Editado"`, `apellido=0`).
2. **Control preventivo:** `POST /api/matrices-riesgos/mitigacion/controles` **`200`** (`conId=1462`), `GET .../controles` **`200`** (`control_persisted_and_found=true`).
3. **Valoración riesgo residual:** `GET /api/matrices-riesgos/evaluaciones/16/proyeccion-institucional` **`200`** (`82` campos proyectados).
4. **Plan de mitigación:** `POST /api/matrices-riesgos/mitigacion/planes` **`200`** (`plaId=2026`), `GET .../planes` **`200`** (`plan_persisted_and_found=true`).
5. **Señal de alerta (`Código=123`, `Estado=ACTIVO`, `Indicador=GDHDFHG`):** `401` sin token, `POST /api/matrices-riesgos/monitoreo/alertas` **`200`** (`aleId=162`), `GET .../alertas` **`200`** (`alerta_persisted_and_found=true`).
*(Todos los registros sintéticos fueron limpiados al cierre tras verificar persistencia y relectura.)*

### 3.2 Pruebas locales y Quality Gate integral en GitHub Actions
- Local: backend focal **94/94 PASS**, Angular `matrices-riesgos` **74/74 PASS**, `ux-action-icon-only.regression.spec.ts` **3/3 PASS**, `validate_b01_global_selection.test.js` **6/6 PASS**, `PREMIUM_MODAL_VALIDATOR=PASS`, `ALL_NODE_VALIDATORS=PASS`, `npm run lint` **0 errores**, `npm run build` **PASS**.
- **Quality Gate definitivo [50161498688](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50161498688)** sobre `28461c9f6ca5dd9c08f0e94d8f141e4fdfd4d72f`: **`completed / success`** (**57/57 pasos PASS, 0 FAIL**, 21m0s; Backend `1,640/1,640 PASS`, Angular `1,305/1,305 PASS`, Playwright E2E `111/111 PASS`, Oracle XE P0F/Matrices/P05/Issue #62/Issue #65 47/47/Package A/B3/5 pares PDF-Excel/59 identidades/2,006 cálculos, `SECURITY_AUDIT=PASS_FULL_TREE` y contenedores non-root PASS).

---

## 4. Salvaguardas y pendientes
- **Pendiente externo:** UAT visual y funcional del propietario (`Javier Mejía`) en `http://127.0.0.1:4201` (y tras reiniciar su API local en `5043` si valida en `4200`) y revisión independiente de `CHAT`.
- **Alcance respetado:** P05, P06, P07, exportaciones Excel/PDF, tema/colores dinámicos, Oracle institucional, `main`, producción y cambios locales de `CODEX` preservados intactos.
- **Seguridad documental:** `SECURITY_SCAN=CLEAN_NO_SECRETS_NO_PII`.
