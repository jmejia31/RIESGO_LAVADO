# Issue #66 — Complemento de remanentes P14

**Orden:** [comentario 8127229954](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-8127229954)
**Autor:** COD
**Estado de este expediente:** `THREE_GATE_FAILURES_DIAGNOSED; TEST_EXPECTATIONS_CORRECTED; AWAITING_FINAL_GATE`

Consulte el [expediente técnico](expediente.md). `52162739921` detectó `TS2339`, corregido con `codigoCatalogo`. `52165257396` mostró dos localizadores E2E atrasados respecto de la etiqueta explícita `Evaluación ID`; se actualizaron conservando `toHaveCount(1)`. `52167276484` reveló que el helper esperaba `Sin valor (nulo)` para estado `NULL`, mientras la UI presenta `Sin dato registrado`; la expectativa exacta se alineó, manteniendo la verificación independiente de estado y valor. Source SHA `83564ed3e48b9223d1cef9b55bbaab3e277e3373`; Gate final pendiente. No se ejecutaron pruebas localmente.

La decisión final, el `EVIDENCE_COMMIT_SHA`, el enlace del Quality Gate y la lectura remota se incorporarán en el comentario de entrega de la Issue #66 una vez finalice Actions. P14 permanece abierta; P15–P17 no se inician.
