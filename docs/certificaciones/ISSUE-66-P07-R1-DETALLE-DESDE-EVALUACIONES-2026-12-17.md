# Issue #66 — P07-R1: ver detalle dinámico desde Evaluaciones

- **Fecha/hora local:** 2026-12-17 20:47 -06:00
- **Autor:** COD (Codex)
- **Orden vigente:** [Issue #66, comentario #7827916056](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-7827916056)
- **Punto:** P07 exclusivamente. P08 no iniciado.
- **Rama:** `desarrollo`
- **SHA base local/remoto verificado:** `54d0a94e40c2af12db2b8d2855df5fb29a1a3a99`
- **`SOURCE_CODE_SHA`:** `96d1e5c2b082333d2c078bf35bca714db803c2cb`
- **`EVIDENCE_COMMIT_SHA`:** `8c39f3eeec2cc9c64f5132e11b05d41ce8fff9a3` (commit que incorporó el expediente y el handoff).
- **Índice remoto del expediente:** [ISSUE-66-P07-R1](https://github.com/jmejia31/RIESGO_LAVADO/blob/8c39f3eeec2cc9c64f5132e11b05d41ce8fff9a3/docs/certificaciones/ISSUE-66-P07-R1-DETALLE-DESDE-EVALUACIONES-2026-12-17.md); checksum declarado en el sidecar `.sha256`.
- **Gate previo de base:** [50200126071](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50200126071), `completed / success` sobre el SHA base; no valida este delta.
- **Gate de la implementación P07 original:** [50131361030](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50131361030), `completed / success`, evidencia previa reutilizada, no repetida.
- **Respaldo reversible del HEAD base:** `database_custodia_local/Respaldos/Issue-66-Punto-7/issue66-p07-cod-before-r2-20261217.bundle`; `git bundle verify` PASS; SHA-256 `39BE1D3117760C3F363F5D9E39092B14D7D7B85202A9367808E522B3FFB8F1DD`; contiene historia completa hasta `54d0a94e40c2af12db2b8d2855df5fb29a1a3a99`.

## Causa comprobada y corrección

El botón **Ver evaluación** de la pestaña «Evaluaciones» llamaba `abrirModalVer`, que obtenía la metodología histórica por separado y no solicitaba el endpoint P07. «Evaluaciones consolidadas» ya llamaba `abrirMatrizCompleta`, donde se valida la identidad exacta de `EVA_ID` y `VER_ID`, se descartan respuestas tardías y se representa la proyección histórica de solo lectura. Se conectó el botón de Evaluaciones a ese flujo existente; no se reconstruyó el modal ni se modificó el contrato institucional de 82 campos.

También se detectó que `ValidateVersionHash` aceptaba un hash vacío al omitir la comparación. P07 requiere verificar la integridad de `VER_JSON` y rechazar fallos de integridad de forma controlada. Ahora un `VER_HASH` vacío falla cerrado igual que un hash inconsistente. La prueba sintética separa el caso de hash ausente del JSON inválido y le da al JSON inválido su hash correcto para comprobar ambas validaciones.

## Archivos del delta de código

- `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.html`: únicamente el enlace del botón **Ver evaluación** al flujo dinámico P07. La modificación previa del propietario en los botones de P06 permanece fuera del stage y del commit.
- `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.p07-detalle-dinamico.spec.ts`: regresión de interacción desde la pestaña, identidad de evaluación/versión y render de 15 campos.
- `backend/RL.API/Features/MatricesRiesgos/Application/DynamicEvaluationProjectionMapper.cs`: rechazo controlado del `VER_HASH` ausente.
- `backend/RL.API.Tests/Features/MatricesRiesgos/DynamicEvaluationProjectionTests.cs`: cobertura separada para hash ausente y JSON corrupto con hash íntegro.

## Verificación y límites

- **Revisión estática focal:** confirmada la ruta anterior, la ruta reutilizada y los checks de identidad/solicitud tardía ya existentes.
- **`git diff --check`:** PASS antes del commit de código.
- **Pruebas/build/lint/Docker/Oracle XE/Playwright locales:** no ejecutados, por prohibición expresa de la orden P07. Las dos regresiones añadidas se ejecutarán en el Quality Gate remoto tras la publicación.
- **Pruebas anteriores reutilizadas, no repetidas:** P07 frontend 5/5, backend focal 42/42 y XE `401/404/200`, cero mutaciones; corresponden al SHA anterior `9bfdd7f4` y Gate `50131361030`, no prueban este delta.
- **Quality Gate del delta:** pendiente del push; no se anticipa resultado.
- **Datos/seguridad:** ninguna escritura Oracle; sin cambios de permisos, endpoint, SQL, P05, filtros/columnas P06, exportaciones, `main` o producción.
- **Trabajo local ajeno:** todas las modificaciones previas y no rastreadas se preservan sin stage; en particular los iconos del propietario en el HTML de P06 no están incluidos.

## Estado

`P07_R1=IMPLEMENTED_PENDING_REMOTE_GATE_AND_OWNER_UAT`
`P07_OWNER_UAT=PENDING` · `CHAT_REVIEW=PENDING` · `P07_CLOSED=NO` · `P08=NOT_STARTED`

---

## Rectificación P07-R2 — compatibilidad del modal de Evaluaciones

- **Fecha/hora local:** 2026-12-17 21:22 -06:00 (actualización posterior al Gate; el SHA de esta rectificación se registra en el handoff publicado).
- **`R2_SOURCE_CODE_SHA`:** `9cbdbe58e3c0005cb42d65a62140aa7d230bd80f` (`fix(matrices): preserve evaluation detail modal contract`).
- **Hallazgo CI primario:** [Quality Gate 50212925781](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50212925781), `completed / failure`, `HEAD=e4a9c96ea9a95a7de57340af7e8c096babf488b5`. Sus validadores, ESLint, build Release y pasos Oracle XE anteriores al quality gate completaron sin fallos; el bloque E2E de `run_quality_gates.ps1` registró `109 passed`, `2 failed`, `7 skipped`.
- **Falla 1:** `matrices-uat-integral.spec.ts:424`, “Vista de evaluación presenta su acción de cierre de footer icon-only”; el flujo P07 abría el modal dinámico correcto, pero su botón de pie conservaba `aria-label="Cerrar Matriz completa"` y no el contrato de la acción «Ver evaluación» (`Cerrar vista de evaluación`).
- **Falla 2:** `matrices-uat-integral.spec.ts:1924`, H5-B; el modal dinámico no exponía el selector histórico `#titulo-modal-ver`, esperado para identificar `Evaluación #20`. No se observó en ese escenario evidencia de 404; el fallo fue de compatibilidad de presentación/accesibilidad.
- **Causa raíz:** el cambio R1 reutilizó `abrirMatrizCompleta` y su proyección dinámica, pero no adaptó el título ni las etiquetas accesibles a la entrada desde la tabla «Evaluaciones». La vista desde «Evaluaciones Consolidadas» debe conservar su identidad «Matriz completa».
- **Corrección quirúrgica R2:** el flujo compartido conserva el renderer P07, cargas, validación de `EVA_ID`/`VER_ID`, guardas de respuestas tardías y modo lectura. Un indicador de contexto diferencia únicamente la presentación cuando el origen es «Evaluaciones»: título con ID de evaluación, nombre accesible del cierre superior `Cerrar vista` y cierre de pie `Cerrar vista de evaluación`. Al entrar desde otros orígenes se conservan los nombres de «Matriz completa». Cerrar limpia el contexto. Se añadieron aserciones al spec P07 existente para fijar esos contratos y la proyección dinámica.
- **Archivos de código R2:** `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.ts`, `.../matrices-riesgos.component.html` y `.../matrices-riesgos.component.p07-detalle-dinamico.spec.ts`. No se modificó el E2E existente, el backend, consultas, permisos, P05/P06, exportaciones, Oracle, `main` ni producción.
- **Verificación de esta intervención:** revisión del diff causal y de los dos selectores en los logs remotos; `git diff --check` PASS. No se ejecutaron pruebas, build, lint, Playwright, Docker ni Oracle localmente, según las restricciones P07. Las nuevas aserciones y regresiones quedan para el Gate remoto del SHA correctivo.
- **Gate R2:** pendiente hasta que concluya el workflow único disparado por la publicación consolidada. El Gate `50212925781` permanece FAILURE y no se presenta como PASS ni como validación del arreglo R2.
- **`EVIDENCE_COMMIT_SHA`:** `965145d2a0e0781b5f361f426a0c835e0e395d7d` — commit que publicó el expediente R2, bitácora y handoff; [índice de evidencia](https://github.com/jmejia31/RIESGO_LAVADO/blob/965145d2a0e0781b5f361f426a0c835e0e395d7d/docs/certificaciones/ISSUE-66-P07-R1-DETALLE-DESDE-EVALUACIONES-2026-12-17.md). La verificación remota se registra tras la publicación consolidada.
- **Límites/aceptación:** no hubo UAT manual; Javier conserva aceptación visual/funcional y CHAT la revisión independiente. `P07=OPEN`; no se declara certificación ni se inicia P08.

---

## Rectificación P07-R3 — fixture CI y confirmación de iconos

- **Fecha/hora local:** 2026-12-17 21:53 -06:00.
- **Autor:** COD (Codex).
- **Rama/base:** `desarrollo`; Gate fallido evaluó el SHA `6d2d211c0ac76fc171b08112bb431161129aa742`; HEAD remoto y local coincidían antes de esta corrección.
- **Quality Gate revisado:** [50217304865](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50217304865), `completed / failure`.
- **Causa específica acreditada por log:** al pulsar «Ver evaluación», el flujo dinámico P07 reutiliza `abrirMatrizCompleta` y sus lecturas existentes. El fixture de `matrices-riesgos.component.evaluaciones-tabla.spec.ts` no definía cinco métodos que esa ruta invoca (`obtenerRiesgo`, `obtenerVersionFormulario`, `listarControles`, `obtenerMitigacionBloque4`, `obtenerBloque6`). Vitest registró dos excepciones no controladas `this.service.listarControles is not a function`; no se alteró el comportamiento productivo ni se cambiaron aserciones para obtener PASS. La consulta remota también muestra que la auditoría npm bloqueante quedó omitida tras el fallo previo; su reevaluación pertenece al siguiente Gate y no se afirma como aprobada aquí.
- **Corrección del fixture:** se añadieron respuestas sintéticas con contrato mínimo para esas cinco lecturas a `matrices-riesgos.component.evaluaciones-tabla.spec.ts`. La prueba continúa activando el botón real de Evaluaciones; los métodos de servicio ahora están preparados como en la ruta existente. No se toca producción.
- **Acciones Consultar/Restablecer:** conforme a la instrucción expresa de Javier, se incluye en el mismo delta el hunk icon-only ya presente en el checkout, junto con aserciones que requieren iconos institucionales `view` y `clear-filters`, texto visible vacío y nombres accesibles. Javier reporta que ambas acciones funcionan visualmente. Esto se registra como **confirmación funcional del propietario**, no como prueba visual realizada por COD; el nuevo Gate verificará el contrato automatizado. No se modifican filtros, consultas, exportaciones ni estilos compartidos adicionales.
- **`SOURCE_CODE_SHA`:** `0efd721d789f354f5c81218be577914063865b06` (`test(matrices): completa mocks del detalle dinamico` y `fix(matrices): conserva acciones de filtro solo con iconos`, más la prueba de contrato icon-only solicitada).
- **Archivos funcionales de este delta:**
  - `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.evaluaciones-tabla.spec.ts`
  - `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.html` (solo los dos botones del filtro consolidado)
  - `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.p06-consolidado.spec.ts` (solo contrato de icon-only, sin texto visible)
- **Verificación ejecutada:** revisión de logs del Gate, causa y llamadas consumidoras; revisión de los diffs selectivos; `git diff --check` PASS. Pruebas locales, builds, lint, navegador, Playwright, Docker y Oracle no ejecutados conforme a la orden P07. No se atribuye PASS al fixture antes de GitHub Actions.
- **Preservación:** se mantuvieron sin stage y sin modificación los demás diffs locales y archivos no rastreados del propietario/ANTIG. Sin backend, API, Oracle, permisos, filtros/columnas, exportaciones, `main` o producción.
- **Publicación:** commits de código preparados localmente; el índice/evidence commit, push único y verificación del SHA remoto se completarán en el handoff documental. El Gate nuevo del SHA final todavía no existe.
- **Estado:** `P07_R3=FIXED_PENDING_REMOTE_GATE`; `ICONOS_CONSULTAR_RESTABLECER=OWNER_CONFIRMED_UAT`; validación automatizada de icon-only pendiente del nuevo Gate; `P07=OPEN`; `CHAT_REVIEW=PENDING`; `P08=NOT_STARTED`.

---

## Rectificación P07-R4 — expectativa E2E de botones icon-only

- **Fecha/hora local:** 2026-12-18 07:45 -06:00.
- **Quality Gate revisado:** [50221771841](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50221771841), `completed / failure` sobre `ebf4cc0d271ea2d742b900957c431bf776e20771`.
- **Resultado del job E2E:** 110 passed, 7 skipped, 1 failed. El único fallo fue `matrices-uat-integral.spec.ts:815`, a 1024 px: la aserción previa esperaba que el texto «Consultar» fuera visible. La interfaz icon-only cumplió la instrucción vigente y no mostró ese texto; es una expectativa E2E obsoleta, no un fallo de acción, geometría ni carga. La traza también confirmó etiqueta accesible; no se modificó el producto para reintroducir texto.
- **Seguridad del Gate:** `SECURITY_AUDIT=PASS_FULL_TREE`; los demás validadores y pruebas no reportaron fallos en el job inspeccionado.
- **Corrección focal:** en `frontend/rl-app/e2e/matrices-uat-integral.spec.ts`, el escenario responsive ahora exige para todas sus anchuras texto visible vacío en ambos botones y conserva las comprobaciones de `aria-label`. No se eliminó el escenario, no se redujo cobertura y no se relajaron los controles geométricos.
- **`SOURCE_CODE_SHA`:** `2075cd1981b28cfdf14fad49ce54a41f7757afcd`.
- **Archivo de este delta:** `frontend/rl-app/e2e/matrices-uat-integral.spec.ts` (un hunk de expectativas icon-only; el diff local previo de esta ruta era exclusivamente este cambio).
- **Verificación:** revisión del log Playwright y diff exacto; `git diff --check` PASS. No se ejecutaron pruebas/build/lint/Playwright localmente por la orden P07.
- **Iconos Consultar/Restablecer:** el cambio icon-only y su aserción unitaria del R3 siguen incluidos; Javier confirmó que funcionan. R4 alinea el E2E responsive con esa aceptación. La verificación CI del nuevo SHA queda pendiente.
- **Preservación:** sin cambios de producto adicionales, backend, API, Oracle, permisos, exportaciones, `main`, producción u otras tareas. Los demás cambios locales permanecen fuera del stage.
- **Estado:** `P07_R4=FIXED_PENDING_REMOTE_GATE`; `P07=OPEN`; `P08=NOT_STARTED`.
