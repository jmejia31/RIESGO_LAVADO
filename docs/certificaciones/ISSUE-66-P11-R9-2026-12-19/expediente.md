# Issue #66 — P11-R9 — Feedback operativo institucional

**Autor:** COD (CODEX)
**Rama:** `desarrollo`
**Issue:** [#66](https://github.com/jmejia31/RIESGO_LAVADO/issues/66)
**Orden:** [P11-R9](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-7874591359)
**SHA base observado:** `3c0769e8a1b771f1592a06862809b3b28ca0feb5`
**SOURCE_CODE_SHA:** `fafba59a1a1e48287d95e25401fdfed60ba2321d`
**EVIDENCE_COMMIT_SHA:** se informará en el comentario final de Issue #66
**Quality Gate del SHA efectivo:** dos Gate fallidos; corrección E2E publicada y Gate definitivo pendiente
**P11 cerrado/certificado:** NO
**P12:** `NOT_AUTHORIZED`

## Hallazgo y corrección

La revisión de UAT de R8 rechazó el resultado porque `Configuración de cálculo` todavía renderizaba avisos de operación en banners locales. El controlador de la vista asignaba el resultado a un signal y la plantilla lo mostraba, en paralelo al estándar compartido. La presencia de texto correcto en el signal no demostraba el uso del host institucional.

En R9, las operaciones de fórmulas, funciones, parámetros y catálogos de cálculo envían sus resultados mediante `InstitutionalNotificationService`, cuyo transporte institucional usa el diálogo central existente. Se retiró el banner verde local de éxito. Los fallos de mutación, conflictos de concurrencia y avisos posteriores a persistencia también usan el servicio; los errores de validación, carga y recuperación que requieren acción contextual permanecen en su formulario o región correspondiente.

Se aplicó el mismo patrón a los resultados de Matrices de Riesgos, el constructor de formularios/catálogos y las operaciones de familia. Se quitaron los banners de éxito locales y señales duplicadas de presentación. La edición de familia informa el resultado una sola vez desde el propietario de la operación; el modal de detalle conserva su aviso contextual de error. Configuración del sistema ya usaba el servicio común y se retiró su estado local redundante.

Los textos notificados usan nombres descriptivos y resultados comprensibles; se quitaron códigos, IDs, nombres internos del gate y diagnósticos técnicos innecesarios. El servicio central conserva el saneamiento HTML y el fallback seguro. No se alteraron estados del dominio, permisos, auditoría, acciones administrativas, contratos API, cálculos, Oracle ni las geometrías del registro de iconos.

## Matriz de corrección

| Superficie | Antes | Resultado R9 | Evidencia técnica |
|---|---|---|---|
| Configuración de cálculo | Banner local de éxito en la plantilla; algunos errores de mutación también acababan en el alert genérico de la página | Éxito/error/warning de mutación por `InstitutionalNotificationService`; banner verde eliminado; conflicto conserva instrucción contextual de recarga | `configuracion-calculo.component.ts/.html/.spec.ts` |
| Configuración de cálculo — confirmación | Mensajes podían incluir códigos o referencias técnicas del recurso/gate | Mensajes descriptivos, una notificación de resultado; confirmación previa conserva una sola decisión explícita | Spec de ciclo de versión y borrador |
| Matrices de Riesgos | Banners de éxito en página y modales de nueva/edición | Resultados centralizados; markup local de éxito retirado; mensajes de operación ya no incluyen IDs internos | `matrices-riesgos.component.ts/.html` y specs de operaciones/workflow |
| Constructor/catálogos | Éxitos y retiros locales en el área de catálogo | Avisos mediante servicio compartido, distinguiendo cambios del borrador de persistencia; validaciones y bloqueos siguen en contexto | `form-builder.component.ts/.html/.scss` y specs de catálogos |
| Familia: edición/detalle | El modal de edición mostraba éxito además del resultado del padre | Un solo dueño emite el resultado; modal sin banner de éxito. Errores del detalle continúan como recuperación contextual | componentes de detalle/edición y specs |
| Configuración del sistema | El resultado ya usaba notificación institucional y mantenía signals locales redundantes | Se conserva la notificación existente y se eliminó estado local no renderizado | `configuracion.component.ts` |
| Resto de mensajes encontrados | Estados de dominio, validación AD, carga, selección y recuperación | Se conservaron: no son confirmaciones de mutación y ofrecen estado o acción contextual | Búsqueda estática de templates Angular en `frontend/rl-app/src/app` |

## Pruebas automatizadas añadidas/ajustadas

La cobertura verifica el contrato del servicio y su presentación, no solo el contenido de un signal:

- La spec de Configuración de cálculo ejecuta una operación del componente, conecta el servicio institucional real y comprueba el host `.institutional-confirmation`, el mensaje visible y una sola instancia abierta.
- Casos de ciclo de versión y eliminación de borrador comprueban una notificación por resultado, una confirmación por mutación destructiva y ausencia de códigos internos.
- Caso de error al crear un catálogo comprueba el servicio institucional, la ausencia de banner local y el saneamiento de texto Oracle/SQL.
- Specs del constructor comprueban los avisos de catálogo/elemento, la distinción borrador/persistencia y la ausencia del feedback local duplicado.
- La regresión de edición de evaluación comprueba el mensaje centralizado y la ausencia del banner antiguo.
- La spec del servicio comprueba el host institucional renderizado, el cierre desde su acción y el escape/saneamiento del contenido.

Estas pruebas fueron incorporadas o ajustadas en las 41 rutas del commit fuente (incluyendo stubs de los consumidores y regresiones relacionadas). **No se ejecutaron pruebas, builds, lint, Docker, Oracle XE ni Playwright localmente**, por instrucción expresa. Su resultado real queda pendiente de los jobs automáticos de GitHub Actions para el SHA publicado; no se informa PASS anticipado ni aceptación visual.

## Corrección posterior al primer Quality Gate

El primer Quality Gate [50544619950](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50544619950), ejecutado para el SHA documental `5d876f48724f898166cc826e610126c9631e34ed`, terminó `FAILURE` en `Run repository quality gates`. El job backend terminó con 1.691 pruebas aprobadas, 19 omitidas y 0 fallidas; la certificación browser/API de Block 7 se detuvo porque la compilación Angular encontró dos errores de tipos, por lo que el Gate completo no aprobó.

- `familia-detalle-modal.component.ts:213`: llamada a `mostrarFeedbackVersiones` con dos argumentos aunque el método recibe uno. Se corrigió para pasar el mensaje sanitizado como único argumento.
- `matrices-riesgos.component.ts:5156`: se intentaba usar `null` con el helper `establecerError`, cuyo contrato requiere `string`. La limpieza se cambió a `establecerAlerta(scope, null, null)`, que sí expresa el borrado de ambos estados.

La corrección mínima quedó en el commit fuente `5e5c776de481e5177930e5eeac8f65126864b31a`. No se ejecutaron pruebas ni compilaciones locales; el diff se revisó y `git diff --check` pasó. La comprobación automatizada definitiva y el readback remoto del commit que incluya esta corrección y su expediente siguen pendientes de GitHub Actions. La evidencia del primer Gate se conserva como fallo real, no se declara PASS ni se modifica el resultado histórico.

El segundo Quality Gate [50545958146](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50545958146), SHA `1d3c47f5635cdc1936942222de4e99cbb46566f1`, confirmó que esos errores de compilación quedaron corregidos: el job backend reportó 1.691 aprobadas, 19 omitidas y 0 fallidas. El job terminó `FAILURE` porque el E2E de Block 7 aún buscaba el antiguo texto local `Borrador #<id> guardado.` después de guardar, mientras R9 lo reemplazó por la notificación institucional sin ID. Al detenerse en esa aserción, el test tampoco alcanzó la interacción posterior del editor concurrente; su verificación HTTP ausente fue consecuencia del corte prematuro.

El E2E de la matriz completa también intentaba cerrar el modal de seguimiento mientras estaba abierto el diálogo institucional de resultado de transición. No era una pérdida del control de cierre: el nuevo aviso modal requiere que el usuario lo acepte antes de interactuar con el contenido de fondo. En el commit fuente `fafba59a1a1e48287d95e25401fdfed60ba2321d`, la spec real de Block 7 ahora comprueba el host `.institutional-confirmation`, su texto seguro exacto y una sola instancia; acepta la notificación y continúa el flujo. Los cambios de estado EN_REVISION y APROBADA se validan del mismo modo antes de cerrar seguimiento. Así se conserva el contrato UI aprobado y se ejercitan las interacciones resultantes, sin relajar validaciones.

No se ejecutaron estas pruebas localmente. Los dos Gate previos permanecen registrados con su resultado real. El Gate del nuevo SHA final, incluyendo esta actualización de evidencia, sigue pendiente de GitHub Actions.

## Alcance preservado y límites

- Respaldo anterior reutilizado; la verificación de los 39 archivos contra el manifiesto concluyó íntegra. SHA-256 del manifiesto: `1AC7FB9CAFF02FE1CDEF84AA23B296F64C8068A4AEAB5CD5EF01BACBB7BA9129`. La copia se mantiene en custodia local autorizada y no se publica.
- Los cambios son Angular, specs y documentación. No hubo escrituras Oracle institucionales, cambios a `main`/producción, API/backend, motor de cálculo, permisos ni datos históricos.
- Los botones/iconos de acciones aprobadas se conservaron; se quitaron únicamente iconos de cierre pertenecientes a banners locales de éxito que ya no existen.
- El inventario confirma las superficies de operación revisadas en este delta y los estados contextuales que se dejaron deliberadamente. No sustituye las pruebas visuales/funcionales de Javier ni una revisión independiente de CHAT.
- La prueba estática disponible (`git -c core.whitespace=cr-at-eol diff --check`) se ejecutó antes del commit fuente y no encontró errores de whitespace. Ninguna prueba funcional local fue ejecutada.

## Estado de publicación

`SOURCE_CODE_SHA=fafba59a1a1e48287d95e25401fdfed60ba2321d`. El expediente, matriz, índice y handoff se publicarán selectivamente a `origin/desarrollo`. Gate 50544619950 detectó los dos errores de compilación TS2554/TS2345 y Gate 50545958146, con compilación corregida, detectó expectativas E2E antiguas y la necesidad de aceptar el diálogo institucional antes de interactuar con el seguimiento. Ambos fallos están descritos y sus causas corregidas en la spec de Block 7. El Gate del SHA efectivo que contenga este delta de prueba y expediente queda pendiente. SHA de evidencia, readback remoto y resultado final se registrarán en el comentario de Issue #66. `GITHUB_REMOTE_VERIFIED=PENDING`; `SECURITY_SCAN=PENDING_CORRECTIVE_GITHUB_ACTIONS`; revisión CHAT y UAT Javier pendientes. `P11=NOT_CLOSED`; `P12=NOT_AUTHORIZED`.
