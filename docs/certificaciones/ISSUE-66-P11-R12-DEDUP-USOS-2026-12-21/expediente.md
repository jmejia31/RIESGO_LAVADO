# Issue #66 — P11-R12: deduplicación exacta de usos del modal

- **Autor:** COD
- **Fecha local:** 2026-12-21 21:46 -06:00
- **Rama:** `desarrollo`
- **SHA base local/remoto:** `ea179211af73f097f54abe6b0e0a55ac72e2a8e2`
- **SOURCE_CODE_SHA:** `3d41a5af10164edc2a380db52f0de8b28d0a3c84`
- **EVIDENCE_COMMIT_SHA:** se registra en el comentario final de la Issue después del push selectivo.
- **Orden:** [Issue #66, comentario 7933436096](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-7933436096).
- **Estado:** cambio preparado; Gate para el SHA publicado pendiente. UAT visual de Javier pendiente. P11 no se cierra ni certifica aquí; P12 no autorizado.

## Causa y criterio aplicado

El modal presentaba en un bloque agregado los pins directos de una versión y, al final, los campos de formularios que consumen las versiones de fórmula alcanzadas por esos pins. Una relación `FORMULA` del bloque directo podía repetirse semánticamente en “Usos en formularios” cuando ambos registros identificaban el mismo `formulaVersionId`.

La presentación ahora retira ese uso directo solo si la consulta de usos en formularios terminó sin error y contiene el mismo identificador persistido de versión de fórmula que el consumidor directo. No compara nombres, códigos ni números de versión. Un uso de otra versión conserva su propia fila aunque el código funcional coincida.

Las dependencias salientes de la publicación exacta se conservan bajo “Dependencias técnicas (n)”. Los usos directos de funciones/parámetros y los usos de fórmulas que no estén representados por un registro de formulario conservan su información bajo “Usos directos de la versión (n)”. Si no quedan relaciones técnicas, el bloque se omite. “Usos en formularios (n)” permanece al final del modal y conserva cada relación, familia, campo y versión ya disponible.

Cuando la consulta de formularios falla o no se verificó, no se suprime ningún uso directo; el error institucional sigue visible. El modal de catálogo no tenía un bloque paralelo de usos en formularios: se inspeccionó y quedó sin cambios.

## Archivos del cambio

- `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/configuracion-calculo/configuracion-calculo.component.ts`
- `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/configuracion-calculo/configuracion-calculo.component.html`
- `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/configuracion-calculo/configuracion-calculo.component.spec.ts`

El delta no modifica endpoints/DTO, servicios de datos, backend, base de datos, Oracle, permisos, motor de cálculo, formularios de creación ni datos históricos.

## Cobertura agregada para CI

- Coincidencia completa: el uso directo por una versión exacta de fórmula se muestra solo en la lista de formularios, que contiene el detalle más completo.
- Coincidencia parcial/versiones distintas: un uso directo de otra versión, incluso con el mismo código de fórmula, permanece como uso directo; los pins técnicos permanecen.
- Sin usos: se muestra el estado vacío ya existente de formularios y no se renderiza un bloque técnico vacío.
- Consulta de formularios fallida: el uso directo queda visible y el error se mantiene; no se presenta como ausencia.
- El caso de parámetro conserva una dependencia directa a función aunque la cadena alcance formularios, porque son relaciones distintas.

**Ejecución local:** no se ejecutaron pruebas, builds, lint, Docker, Playwright ni Oracle local por la orden vigente. Los casos anteriores son cobertura modificada para la ejecución automatizada de GitHub Actions, no resultados ejecutados en esta intervención.

**Inspección estática:** `git diff --check` pasó antes de documentar; el diff de código quedó revisado y el stage de código fue selectivo. `git diff --cached --check` se verificó para ese delta. El Quality Gate del SHA publicado queda pendiente de leer, sin anticipar PASS.

## Respaldo y preservación

- Bundle previo al cambio: `database_custodia_local/Respaldos/Issue-66-Punto-11/issue66-p11-r12-before-7933436096-ea179211af73f097f54abe6b0e0a55ac72e2.bundle`.
- SHA-256 verificado: `18D622CFC88C7874B1B55C0DCB69161ADE96A79C431FE198F4E7AC7FF0C12C19`.
- `git bundle verify` confirmó que el bundle es íntegro, contiene historial completo y conserva `refs/heads/desarrollo` en el SHA base. Recuperación posible mediante clonación del bundle o extracción de la referencia y aplicación del delta versionado.
- Se conservaron fuera del stage los directorios worktree, artefactos y archivos no rastreados preexistentes. No se modificaron ramas `main`, producción ni Oracle institucional.

## Evidencia de publicación

El código y el expediente se publican selectivamente en `origin/desarrollo`. El SHA remoto, el SHA del commit de evidencia y el resultado/enlace del Quality Gate de ese SHA se consignan en el handoff final de la Issue #66. La aceptación visual y funcional corresponde a Javier; la revisión independiente corresponde a CHAT.
