# Issue #66 · P14 · Evaluación #119 / MP01 v2

**Orden:** [issuecomment-8158170286](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-8158170286)

**Autor:** COD · **Rama:** `desarrollo` · **Fecha local:** 2026-12-28 (UTC−06:00)
**Estado:** `READY_FOR_INDEPENDENT_REVIEW_WITH_BLOCKED_INSTITUTIONAL_EVIDENCE` · P14 permanece abierta.

## Respaldo previo

- HEAD inicial local/remoto: `42829c3ab64137fdf3c8bd6143911ca8296d1b46`.
- Referencia remota: `respaldo/issue-66-p14-eval119-mp01v2-8158170286-42829c3a-20261228-112045`, verificada contra el HEAD inicial.
- Bundle: `C:\RIESGO_LAVADO_BACKUPS\issue66-p14-eval119-mp01v2-8158170286-42829c3a-20261228-112045\repository.bundle`.
- SHA-256: `C4E8D3C5618E704DF5EB483A9C1EFA41CA2E252DE39DED4021506BAC84C0A2E9`.
- `git bundle verify` y restauración independiente a un espejo bare con el mismo SHA: PASS antes de editar código.
- Se conservaron en sitio 658 entradas no rastreadas preexistentes; ninguna se agregó al stage ni se alteró.

## Fuente y alcance

- `BASE_SHA`: `42829c3ab64137fdf3c8bd6143911ca8296d1b46`.
- `SOURCE_CODE_SHA`: `89dc45c7c84a45a75cea13274a0473ba967c05eb`.
- `EVIDENCE_COMMIT_SHA`: se registra en el handoff final después del push.
- No se consultó ni modificó Oracle institucional, datos de la Evaluación #119, versiones publicadas, fórmulas, permisos, `main`, producción ni DNP_IHSS.

Hashes SHA-256 de los cuatro archivos de código/prueba del `SOURCE_CODE_SHA`:

| Archivo | SHA-256 |
| --- | --- |
| `frontend/rl-app/src/app/features/admin/matrices-riesgos/utils/dynamic-form-renderer.util.ts` | `18E5BFA8B357A71082C7409C7F8FF632F689142AF20F8C1875E8FEDB1639B0C7` |
| `frontend/rl-app/src/app/features/admin/matrices-riesgos/utils/dynamic-form-renderer.util.spec.ts` | `85CA423495D107C96CE1EDC3433A4C3462B51C956E4CA314FD2D01AB4BD3DBAA` |
| `frontend/rl-app/src/app/features/admin/matrices-riesgos/components/dynamic-field-renderer/dynamic-field-renderer.component.ts` | `911FEDCB2FBAEF39EF1775DDD19278CBAD2D131224567110B13DEF63E810FF2E` |
| `frontend/rl-app/src/app/features/admin/matrices-riesgos/components/dynamic-field-renderer/dynamic-field-renderer.component.spec.ts` | `FE98B081C5A688039B93C1BE8BB67D8D9A0641ADD200ED3CB3937B8C332AA440` |

## Hallazgos y resolución

| Punto | Evidencia de código | Resultado |
| --- | --- | --- |
| B6, campos 70–80 | El registro canónico los define como `OPERATIONAL`, con fuentes de monitoreo, controles o evidencias. El renderer de la captura dinámica los protege como campos no editables; el componente Monitoreo expone la gestión de señales, automonitoreo, estado/efectividad de controles y evidencias mediante sus rutas existentes. | No se desbloquearon campos derivados dentro del formulario de evaluación. Las observaciones 81–82 son las entradas directas sujetas a las capacidades existentes `MATRICES_RIESGO_OBSERVACIONES_AREA_EDITAR` y `MATRICES_RIESGO_OBSERVACIONES_UGR_EDITAR`. Esto coincide con las fuentes y separación actual de responsabilidades. |
| Control detectivo #17 y efectividad | La proyección obtiene `CON_EFECTIVIDAD_MONITOREO` del control; el registro/historial de evaluaciones de efectividad es una fuente separada. | No se sincronizaron ni inventaron valores. Sin lectura institucional autorizada no se confirma el estado real del control #17 ni su historial. `BLOCKED_EVIDENCE` para esa fila concreta. |
| 8 acciones / 21 actividades | Bloque 4 define el conteo de acciones como filas de `RL_MR_PLANES`; las actividades se leen desde `RL_MR_ACTIVIDADES` por `ACT_PLAN_ID`, bajo planes de la evaluación. El mapper devuelve el número de planes y el número de filas de actividad relacionadas. | Una descripción que enumera ocho acciones sigue siendo una fila/plan según el contrato persistido. No se parseó texto ni se crearon filas. No se dispone de evidencia autorizada para confirmar que las 21 actividades estén vinculadas a un plan de la evaluación #119; `BLOCKED_EVIDENCE`. |
| `nivel_inherente` | La ruta de proyección guardada puede exigir la clave resuelta desde `proyecciones` de la versión; en contratos sin ese mapping conserva compatibilidad legacy con `nivel_inherente`. El repositorio contiene una excepción explícita cuando una clave requerida no aparece. | La ruta real de la versión MP01 v2 y su payload de #119 no están disponibles en una fixture sanitizada; no se reprodujo la excepción ni se atribuyó causalidad al alias. Sin prueba del JSON y payload exactos no se cambió el contrato. `BLOCKED_EVIDENCE`; requiere exportación sanitizada de la definición vigente y un caso sintético equivalente para decidir una corrección segura. |
| Porcentajes y decimales | El renderer anterior enviaba el valor a un formateador genérico que usaba `String(number)` y no consultaba el tipo de dato canónico. El registro canónico marca los porcentajes calculados con `tipoDato=PERCENTAGE`. | Corregido solo para presentación: el renderer consulta el tipo canónico; escala valores proporcionales entre −1 y 1 a porcentaje visible, conserva entradas ya expresadas en unidades de porcentaje y normaliza diferencias dentro de tolerancia de coma flotante. El valor de entrada y los cálculos no se mutan. |

## Cambios y regresiones añadidas

- `dynamic-field-renderer.component.ts`: obtiene el tipo declarado por el campo canónico antes de presentar el valor.
- `dynamic-form-renderer.util.ts`: presenta porcentajes con su símbolo y evita artefactos binarios próximos a un decimal representable; conserva precisión decimal significativa y el valor persistido.
- Pruebas añadidas en `dynamic-field-renderer.component.spec.ts` y `dynamic-form-renderer.util.spec.ts`: proporción `0.9` como `90 %`, tipo decimal sin conversión, eliminación de artefactos `0.29999999999999993` / `0.4999999999999999` y conservación de precisión/tiny values.
- Hash SHA-256 de archivos fuente/tests: ver el índice de certificación de esta entrada.

## Validación

- `git diff --check`: PASS.
- Pruebas unitarias, build, instalaciones, Oracle XE, E2E y UAT visual locales: **no ejecutados** por la orden vigente.
- Las pruebas focalizadas añadidas se delegan a GitHub Actions. El Quality Gate del SHA final queda pendiente hasta el push; no se afirma PASS anticipadamente.
- El último Quality Gate observado para el baseline `42829c3ab64137fdf3c8bd6143911ca8296d1b46` fue [52336670600](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/52336670600), `SUCCESS`. No sustituye al Gate requerido para el nuevo SHA.

## Límites y continuidad

- No hay evidencia suficiente para afirmar el conteo institucional de actividades, el valor de efectividad del control #17 o la reproducción actual del error `nivel_inherente`; esos tres resultados quedan explícitamente `BLOCKED_EVIDENCE`.
- La UAT visual/funcional corresponde a Javier; la revisión independiente corresponde a CHAT.
- `P14_CLOSED=NO`; `P15=NOT_STARTED`; `P16=NOT_STARTED`; `P17=NOT_STARTED`.
