# Issue #66 — P11-R12: deduplicación exacta de usos del modal

- **Autor:** COD
- **Fecha local:** 2026-12-21 21:46 -06:00
- **Rama:** `desarrollo`
- **SHA base local/remoto:** `ea179211af73f097f54abe6b0e0a55ac72e2a8e2`
- **SOURCE_CODE_SHA:** `0976a7e6199569ffa507ac6c061109311aeecb25` (incluye corrección de fixtures; la funcionalidad visual original está en `3d41a5af10164edc2a380db52f0de8b28d0a3c84`).
- **EVIDENCE_COMMIT_SHA:** se registra en el comentario final de la Issue después del push selectivo del expediente final.
- **Orden:** [Issue #66, comentario 7933436096](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-7933436096).
- **Estado:** corrección fuente con Quality Gate PASS; UAT visual de Javier y revisión CHAT pendientes. P11 no se cierra ni certifica aquí; P12 no autorizado.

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

El código y el expediente se publicaron selectivamente en `origin/desarrollo`. El SHA del commit de evidencia se consigna en el handoff final de la Issue #66. La aceptación visual y funcional corresponde a Javier; la revisión independiente corresponde a CHAT.

## Corrección del fixture detectado por el primer Gate

- **Gate observado:** [50966711947](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50966711947), ejecutado sobre `795cf20b857e579ce410bacb332bf947b0c1c24f`, terminó `FAILURE` en la compilación Angular. El error fue `TS2345`: dos fixtures de `FuncionDto` en `configuracion-calculo.component.spec.ts` omitían la propiedad obligatoria `categoria` (líneas 311 y 360 del SHA ejecutado). No fue un fallo de comportamiento productivo ni una aserción fallida.
- **Corrección acotada:** el commit `0976a7e6199569ffa507ac6c061109311aeecb25` agrega `categoria: 'CALCULO'` a esos dos objetos de prueba. No cambia implementación, contratos, consultas, plantilla ni datos.
- **Estado de validación:** ninguna prueba o build local fue ejecutado. `git diff --check` pasó. En el momento de ese primer push el Gate estaba pendiente; el resultado final SUCCESS se documenta en “Resultado del Quality Gate de la corrección” más abajo.
- **Respaldo de continuidad:** el bundle del HEAD `795cf20b857e579ce410bacb332bf947b0c1c24f` fue verificado con `git bundle verify`; SHA-256 `D12839B8E37B361879209DFCE53BA438ACF85D9852AFBAE3AE85241918F3DEE1`. El parche del delta local se guardó aparte para recuperación; SHA-256 `D68C3DBABF7711FE010F29F622D004D36DE71991749C7E6A3A6C1B70942B1A61`. El bundle previo de base también conserva SHA-256 `18D622CFC88C7874B1B55C0DCB69161ADE96A79C431FE198F4E7AC7FF0C12C19`.
- **Continuidad y alcance:** se preservaron archivos no rastreados ajenos; sin cambios a backend/API, catálogo, motor, fórmulas, permisos, Oracle, `main`, producción ni funcionalidades P11 previamente aprobadas. P11 continúa abierto/no certificado; UAT Javier y revisión independiente CHAT pendientes; P12 `NOT_AUTHORIZED`.

## Resultado del Quality Gate de la corrección

- **Workflow:** [Quality Gates #3017 / run 50970184067](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50970184067), `SUCCESS`, para `c95c7281c5a5ed0a3e62be4c57299850754778e0` (incluye el source fix `0976a7e6199569ffa507ac6c061109311aeecb25`). Ambos jobs del workflow terminaron `SUCCESS`.
- **Frontend:** generación Angular completa; 115 archivos y 1.358 pruebas PASS.
- **Backend:** 1.695 PASS, 19 SKIP, 0 FAIL.
- **E2E:** 111 PASS; las verificaciones del Gate y su auditoría completa de dependencias terminaron PASS.
- **Causa original cerrada:** los dos fixtures ahora satisfacen `FuncionDto.categoria`; el error TS2345 del run 50966711947 no reapareció. No se modificó ni se silenció la funcionalidad.
- **Pruebas locales:** ninguna; todos los conteos anteriores provienen exclusivamente del log remoto de GitHub Actions. No se repitieron manualmente.
- **Límite de aprobación:** Quality Gate técnico PASS no equivale a UAT ni aceptación de interfaz. Javier mantiene la validación funcional/visual y CHAT la revisión independiente; P11 no está certificado ni cerrado y P12 sigue `NOT_AUTHORIZED`.
