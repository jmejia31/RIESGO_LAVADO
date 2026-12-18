# Issue #66 P06 — Rectificación focal de pruebas Angular del Gate 50194313706

**Autor:** COD (Codex)
**Fecha local:** 2026-12-17, America/Tegucigalpa
**Rama:** `desarrollo`
**SHA remoto y fuente bajo el Gate fallido:** `5f72fadb9c235132908629d9870a4b898580d2c4`
**Quality Gate observado:** [50194313706](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50194313706) — `FAILURE`
**Alcance de esta corrección:** solamente los dos specs Angular identificados abajo; el SHA corregido se registra en la entrega de esta intervención.

## Diagnóstico de las cinco fallas

La suite completa de CI del SHA base registró **1,309 aprobadas y 5 fallidas de 1,314**, todas dentro de los dos archivos listados. El código del componente y el contrato visual aceptado establecen que una carga vacía no presenta tabla ni paginador, y que una carga vigente cancela la solicitud anterior y vacía la proyección del contexto previo. Las fallas fueron expectativas obsoletas respecto de ese comportamiento; no se encontró una regresión productiva que justificara tocar el componente.

| Spec / caso | Resultado del Gate y causa | Ajuste de cobertura |
|---|---|---|
| `matrices-riesgos.component.evaluaciones-integracion.spec.ts`, #7 | El test esperaba el pie “Mostrando 0 a 0” y botones de paginación aunque la plantilla muestra el estado vacío sin tabla. | Verifica estado vacío institucional presente, texto de vacío presente y tabla/paginador ausentes. |
| `matrices-riesgos.component.evaluaciones-paginacion.spec.ts`, #16 | La segunda llamada a `cambiarPagina` era rechazada: la primera solicitud reinicia `totalPaginas` a cero y el paginador se deshabilita durante la carga; por tanto B nunca se iniciaba y la prueba no modelaba una acción disponible. | La segunda consulta ahora nace de cambiar el filtro de estado, acción que sí puede reemplazar una consulta en curso. Verifica A cancelada, B activa, y resultado final de B ante una emisión tardía de A. |
| Mismo spec, #25 | Usaba la misma secuencia de paginación imposible; A terminaba el indicador porque B nunca había comenzado. | Usa el cambio de filtro real; comprueba que la carga permanece hasta completar la consulta vigente B. |
| Mismo spec, #26 | La carga limpia intencionalmente la lista previa al cambiar de consulta. El test medía datos previos a `cargarEvaluaciones()` y atribuía su vaciado a `ngOnDestroy`. | Captura el estado al iniciar la solicitud, destruye el componente y verifica cancelación y ausencia de mutación tardía de ese estado. No se altera ningún registro histórico ni fixture persistido. |
| Mismo spec, #29 | Buscaba el botón Anterior aun cuando el estado vacío aprobado no renderiza tabla ni paginador. | Verifica explícitamente el estado vacío sin tabla ni controles de paginación. |

## Cambios y verificación

- Cambios de producto: **ninguno**. Cambios limitados a los dos specs Angular indicados.
- Se conservaron las pruebas de filtros multifamilia, selección histórica, contratos de matriz, columnas condicionales, estado vacío sin encabezados, permisos y acciones; no se cambiaron fixtures históricos ni resultados matemáticos.
- Reproducción focal inicial contra el checkout base: **2 archivos, 42 pruebas, 37 aprobadas y las mismas 5 fallidas** que el Gate.
- Verificación focal después de corregir los escenarios: comando `npx ng test --watch=false --include=src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.evaluaciones-integracion.spec.ts --include=src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.evaluaciones-paginacion.spec.ts`: **2 archivos aprobados, 42/42 pruebas aprobadas, 0 fallidas**. Angular generó el bundle temporal requerido para ejecutar esos tests.
- `git diff --check` focal: `PASS`.
- No ejecutados en esta intervención: suite general, `npm run build`, E2E/Playwright, Oracle XE, navegador/API y Quality Gate local. No se modificó código productivo; esas actividades no son dependencias de los dos specs corregidos. El workflow remoto del nuevo SHA deberá proporcionar el Gate aplicable.

## Integridad, límites y estado

- Copias previas a la edición, privadas y recuperables, fuera del repositorio:
  - `matrices-riesgos.component.evaluaciones-integracion.spec.ts`: SHA-256 `BDAD44A09196F1085839F45C53A50A72319C355C47F4891C7F8744E77D5A18F5`.
  - `matrices-riesgos.component.evaluaciones-paginacion.spec.ts`: SHA-256 `B3397879C4927B0F1401B1AA3E3575913E9497FCDE3368834553059E24570BE2`.
- Los cambios locales preexistentes del propietario/ANTIG permanecieron fuera del stage. En particular, no se modificó el cambio local de iconos del HTML del consolidado.
- No hubo cambios en backend, exportaciones, permisos, Oracle, `main` o producción.
- **Estado:** `FOCAL_ANGULAR_TESTS=PASS_42_OF_42`; `GATE_FOR_CORRECTED_SHA=PENDING`; `P06=OPEN`; aceptación visual/funcional de Javier pendiente. Este expediente no certifica el cierre de P06 ni de la Issue #66.
