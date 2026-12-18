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
