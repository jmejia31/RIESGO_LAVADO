# Issue #66 — P11-R9 — Feedback operativo institucional

**Autor:** COD (CODEX)
**Rama:** `desarrollo`
**Issue:** [#66](https://github.com/jmejia31/RIESGO_LAVADO/issues/66)
**Orden:** [P11-R9](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-7874591359)
**SHA base observado:** `3c0769e8a1b771f1592a06862809b3b28ca0feb5`
**SOURCE_CODE_SHA:** `33c35592ea76283cb1cd4e7857ef80bedef744ee`
**EVIDENCE_COMMIT_SHA:** `d76b3a65779f74c99e914e1db26884f9319e6ec5`
**Quality Gate del SHA efectivo:** los Gate fallidos 50544619950–50561078981 tienen causa y alcance documentados; el undécimo detectó cinco expectativas Angular desfasadas y el delta de pruebas está publicado; Gate siguiente pendiente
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

`SOURCE_CODE_SHA=94b8975e1fa7a9c1c23399f9637103e49d497f7e`. La fuente contiene solo ajustes E2E para interactuar con resultados institucionales reales; no modifica código productivo. Los Gates 50544619950 (TS2554/TS2345), 50545958146 (contrato E2E y aceptación del diálogo), 50548069571 (copy de guardado), 50549284289 (avisos entre transiciones) y 50550515029 (aviso del ciclo de familia) terminaron FAILURE; sus causas y fixes se registran históricamente. Gate del SHA final publicado pendiente. SHA de evidencia, readback remoto y resultado se registrarán en el comentario de Issue #66. `GITHUB_REMOTE_VERIFIED=PENDING`; `SECURITY_SCAN=PENDING_CORRECTIVE_GITHUB_ACTIONS`; revisión CHAT y UAT Javier pendientes. `P11=NOT_CLOSED`; `P12=NOT_AUTHORIZED`.

## Tercer Quality Gate y corrección puntual de la expectativa E2E

El Gate [50548069571](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50548069571), sobre el commit de evidencia `ce8228f6e0274a5978fec912a1b9a3cde9b2dfbf`, terminó `FAILURE`. La compilación Angular pasó; el job backend reportó 1.691 pruebas aprobadas, 19 omitidas y 0 fallidas. Las otras dos pruebas E2E del job pasaron. El único fallo restante en Block 7 fue una expectativa de texto: el diálogo institucional real mostró “El borrador se guardó correctamente.”, mientras la spec esperaba el mensaje de otra variante de guardado. El host DOM institucional y la transición interactiva ya eran comprobados correctamente.

La causa fue una expectativa desactualizada en `frontend/rl-app/e2e/block7-oracle-real.spec.ts`, no un defecto en el texto del producto ni en el servicio institucional. El commit fuente `02c5df15087a362540c2d5ba884505f189ffaa62` alinea únicamente esa expectativa con el texto observado en CI. No cambia código productivo ni elimina comprobaciones: la spec sigue exigiendo una única notificación institucional visible y su aceptación antes de continuar. No se ejecutaron pruebas locales, según la orden. Gate de este nuevo SHA pendiente de GitHub Actions.

El historial de los tres Gates fallidos se conserva. La compilación y backend permanecen documentados conforme a sus logs; esta corrección no se considera aprobada hasta que el Gate automático del SHA publicado termine. UAT de Javier y revisión independiente de CHAT pendientes.

## Cuarto Quality Gate: avisos consecutivos del flujo de seguimiento

El Gate [50549284289](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50549284289), asociado al commit documental `40d274e38b776a96281031c30230ccfbd3528aea`, concluyó `FAILURE` en la prueba E2E Block 7. El job de validación de alcance pasó. En el job integral, compilación y los controles previos pasaron; backend: 1.691 aprobadas, 19 omitidas, 0 fallidas; la suite Oracle XE desechable concluyó sus pasos correctamente; Full Matrix (2.006 cálculos) y los demás E2E registrados pasaron. La falla fue un timeout del mismo flujo Block 7 al ejecutar la transición siguiente, de EN_REVISION a OBSERVADA.

La causa real fue que el test recorría varias transiciones seguidas en el modal de seguimiento. Tras cada POST correcto, R9 abre una notificación institucional que requiere aceptación y bloquea la interacción con el modal subyacente. La spec reconocía el aviso del guardado, pero no aceptaba los resultados de las transiciones sucesivas antes de pulsar “Aplicar transición de estado”. Por ello el siguiente botón permanecía inaccesible; no se observó una respuesta fallida del endpoint de transición ni un defecto de estado de negocio.

El commit fuente `42ed511777741af35e730223bf8142d1f50d306a` añade a la spec existente la comprobación y aceptación del texto institucional después de EN_REVISION, OBSERVADA y APROBADA. El helper sigue verificando el host visible único y el mensaje exacto. No se cambia el producto ni se omite ninguna transición o aserción HTTP. Pruebas locales no ejecutadas por instrucción. Gate del SHA que incluye esta corrección y el expediente actualizado pendiente.

## Quinto Quality Gate: ciclo de vida de familia en navegador

El Gate [50550515029](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50550515029), sobre el commit documental `3c20312c093155b9c635ad69393391af1cfbb1dc`, concluyó `FAILURE`. El job de alcance pasó; el job integral compiló y completó los controles previos. Backend reportó 1.691 aprobadas, 19 omitidas y 0 fallidas; auditoría npm completa pasó. El E2E H08 llegó al baseline y falló en el clic de “Archivar” después de desactivar la familia: la notificación de éxito de desactivación había quedado abierta. El log confirma que el botón estaba presente, pero el diálogo institucional requería aceptación y mantenía bloqueada la interfaz. No se observó error en la solicitud de archivado ni inconsistencia de persistencia; el test ni siquiera pudo iniciar esa acción.

La migración de resultados de P11-R9 a la notificación institucional también afecta consumidores E2E del ciclo de familia, no solo Block 7. H08 seguía esperando el comportamiento no bloqueante de avisos previos. El commit fuente `94b8975e1fa7a9c1c23399f9637103e49d497f7e` modifica únicamente `frontend/rl-app/e2e/h08-family-lifecycle-real.spec.ts`: añade un helper que comprueba diálogo institucional visible, contenido exacto, una sola instancia y aceptación. Lo aplica a los resultados de desactivar/archivar/restaurar/activar familias, cambiar vigencia de versión, guardar/verificar/publicar el formulario y guardar el borrador de evaluación. Se conservan las confirmaciones previas, llamadas HTTP, estados, comprobaciones de historial y controles de integridad. Ningún código productivo ni fixture institucional fue modificado. Pruebas locales no ejecutadas por orden. Gate del SHA que contiene esta corrección pendiente.

## Sexto Quality Gate: expectativa obsoleta de publicación directa

El Gate [50551770388](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50551770388), sobre el SHA `7247289b7fcbaca0749c0df78ca532097997462e`, terminó `FAILURE` en el único escenario E2E reportado: `frontend/rl-app/e2e/p0-direct-publication-real.spec.ts`. La validación del alcance pasó; el backend registró 1.691 pruebas aprobadas, 19 omitidas y 0 fallidas; H08 A–E pasó, la limpieza confirmó cero registros de fixture pendientes y la auditoría completa de npm pasó.

La traza confirma que la publicación alcanzó la respuesta HTTP exitosa y el GET de lectura posterior. El test falló al buscar `data-uat="feedback-form-builder-success"`, banner local que P11-R9 retiró correctamente al migrar el resultado al diálogo institucional. Al detenerse ahí, no alcanzó su snapshot final: este Gate no acredita esa última aserción del caso P0. La prueba hermana `p0-publication-with-changes-real.spec.ts` conservaba la misma expectativa obsoleta; se corrigió preventivamente en el mismo delta, pero no se afirma que hubiese fallado en este run.

El commit fuente `c220ce0d437d8c6fde6b38968e12d07e3139b2a3` modifica solo ambos specs E2E. Ahora esperan el rol/nombre del diálogo de notificación institucional, el texto exacto de publicación, una única superposición y la aceptación/cierre del resultado. No se alteró el componente productivo, la confirmación previa, las aserciones HTTP, el estado persistido ni la auditoría. Se conservó la aserción negativa de TX12, que verifica que no se renderiza el banner local en un error.

No se ejecutaron pruebas ni builds locales por instrucción. `git diff --check` y la revisión del diff de los dos specs pasaron. El Gate del nuevo SHA publicado queda pendiente; tampoco se declara P11 cerrado/certificado. La UAT de Javier y la revisión independiente de CHAT continúan pendientes.

## Séptimo Quality Gate: aviso de eliminación de borrador en H08

El Gate [50553517604](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50553517604), sobre `a6e5e3c858b4be6b00ba42d5fce84d0ea7d35227`, terminó `FAILURE` exclusivamente en `frontend/rl-app/e2e/h08-version-delete-real.spec.ts`. La validación de alcance pasó; backend: 1.691 aprobadas, 19 omitidas y 0 fallidas; TX12, H08 ciclo de vida, P0 publicación directa y P0 publicación con cambios pasaron en Chromium contra Oracle XE; la limpieza de fixtures y auditoría completa npm también pasaron.

El E2E de eliminación recibió HTTP 2xx y verificó que la versión borrador objetivo desapareció de la tabla mientras la otra permaneció. Falló al buscar el antiguo `[role="status"]` local que contenía “borrador v1”; la operación R9 informa el resultado en el diálogo institucional. Por detenerse en esa aserción, este run no llegó a las comprobaciones de navegación completa, snapshot final, histórico ni auditoría del resto del escenario; no se atribuye PASS a esas comprobaciones.

El commit fuente `b5a4862222e37877818a87e230e635087971ab71` cambia dos specs. H08 eliminación ahora comprueba el diálogo de notificación real, el copy exacto, la única superposición y su aceptación/cierre. `matrices-uat-integral.spec.ts` se actualiza preventivamente porque su caso de edición esperaba un `data-uat="feedback-edicion-exito"` local ya no renderizado; también verifica el diálogo institucional, el texto y que no se renderice el banner obsoleto. Este segundo spec no fue ejecutado en el Gate 50553517604. No cambia código productivo ni reduce comprobaciones.

No se ejecutaron pruebas ni builds locales por instrucción. El diff focal y `git diff --check` pasaron. La verificación automatizada de ambos specs y el Gate del SHA consolidado quedan pendientes de GitHub Actions. P11 sigue abierto/no certificado; UAT de Javier y revisión CHAT pendientes.

## Octavo Quality Gate: tres consumidores E2E de notificación institucional

El Gate [50555045436](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50555045436), sobre el commit de evidencia `1c4c9fc68d9b7422f3e01187150c5dfadecddb7d`, terminó `FAILURE` en `Run repository quality gates`. El job de alcance/control-files pasó. El log del job integral reportó Backend `1691 passed, 19 skipped, 0 failed` y Chromium E2E `108 passed, 7 skipped, 3 failed`.

Los tres fallos fueron consumidores de UI que no habían seguido el contrato modal de resultados R9; no se detectó rechazo HTTP ni error de operación en estas trazas:

1. `frontend/rl-app/e2e/login-and-routing.spec.ts` (prueba “navega entre bloques sin guardar y solo persiste con Guardar borrador”): el POST del borrador había concluido, pero la expectativa del encabezado ocurría mientras seguía abierto el diálogo institucional. La prueba ahora verifica el host DOM `.institutional-confirmation`, el texto `El borrador se guardó correctamente.`, una sola superposición y acepta/cierra el resultado antes de continuar con sus aserciones del editor.
2. `frontend/rl-app/e2e/matrices-uat-integral.spec.ts` (BLOCK 3, campo 39): la prueba esperaba `Los cambios de la evaluación se guardaron y verificaron correctamente.`, pero el diálogo real emitía `El borrador se guardó correctamente.`. Solo se alinea la expectativa con la respuesta visible observada; se conservan la comprobación de persistencia, la apertura posterior y la verificación del valor.
3. La misma spec (N5-D, gestor de catálogo): después de cada operación exitosa o error controlado, el diálogo modal quedaba pendiente de aceptación e impedía llegar al botón de agregar elemento, con timeout de 30 segundos. Ahora se comprueba y acepta cada resultado de creación, guardado por lote, error controlado, reintento y reordenamiento. Se preservan las interacciones, requests y comprobaciones de estado existentes.

La corrección está en el commit fuente `1d4c041c5e4f1bb0ee1603f4257c46de5d5552e4`; modifica exclusivamente las dos specs E2E anteriores. Las aserciones ejercitan el diálogo institucional renderizado y sus acciones accesibles; no sustituyen el contrato por lectura de signals ni relajan controles. La revisión estática confirma que el código productivo de R9 ya usa `InstitutionalNotificationService`; la plantilla de Configuración de cálculo conserva los avisos contextuales de error/conflicto y no el banner de éxito local. La spec de componente ya conecta el servicio institucional real con el host visible, mensaje y conteo de una instancia. El Gate 505550 no mostró un nuevo fallo productivo.

No se ejecutaron pruebas, builds, lint, Docker, Oracle XE ni Playwright locales por instrucción expresa. La revisión de diff y `git diff --check` se efectuaron; la nueva ejecución automatizada del SHA consolidado queda pendiente. El SHA del frontend local servido al navegador de Javier no se verificó en esta intervención, así que no se atribuye la diferencia visual a caché ni se declara UAT aprobada. P11 continúa abierto; revisión CHAT y aceptación visual/funcional de Javier pendientes; P12 no autorizado.

## Estado de publicación actualizado

`SOURCE_CODE_SHA=1d4c041c5e4f1bb0ee1603f4257c46de5d5552e4`. La corrección residual es solo de tests E2E; la implementación de notificaciones institucionales ya publicada se conserva. El Gate `50555045436` se registra como fallo real y sus tres fallos están clasificados arriba. El Gate del SHA consolidado y el readback remoto de este expediente quedan pendientes de la publicación única. `P11_CLOSED=NO`; `P11_CERTIFIED=NO`; `OWNER_UAT=PENDING`; `CHAT_REVIEW=PENDING`; `P12=NOT_AUTHORIZED`.


## Noveno Quality Gate: imports ausentes del servicio institucional en specs Angular

El Gate [50557905919](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50557905919), sobre `f158f8377c1006356266e99d19917548a9d6b0c9`, terminó `FAILURE` en `Run repository quality gates`. La verificación de alcance/control-files pasó. Backend: 1.691 aprobadas, 19 omitidas, 0 fallidas; auditoría npm completa: `found 0 vulnerabilities` y `SECURITY_AUDIT=PASS_FULL_TREE`.

Los tres casos E2E que fallaron en el Gate anterior sí pasaron en este run: navegación y guardado de borrador (`login-and-routing`, caso 34); persistencia/copy del campo 39 (`matrices-uat-integral`, caso 84); gestión del catálogo y aceptación de sus avisos (`matrices-uat-integral`, caso 88). El bloqueo restante ocurrió después, al compilar las pruebas unitarias Angular: 14 specs de `MatricesRiesgosComponent` usaban `InstitutionalNotificationService` en `TestBed.overrideProvider`/`TestBed.inject` sin importarlo. TypeScript informó TS2304/TS2552; dos usos adicionales recibieron `unknown` (TS18046/TS2571) por el mismo tipo no resuelto. La recolección de pruebas/cobertura frontend terminó con error en `tools/run_quality_gates.ps1:193`; no se llegó a ejecutar la suite Angular completa.

El commit fuente correctivo `dc3baad7c83b2829df54d97f1ebd12b2cc479f19` añade solo el import real del servicio a las 14 specs que aparecen en los diagnósticos CI: ciclo de vida, filtros, integración, paginación, tabla, familias, persistencia, operaciones, renderer dinámico, componente principal, pestañas independientes, UAT F6.5, UI-FAM1 y workflow. No cambia producción, providers, asserts, comportamiento funcional ni el servicio institucional. La importación tipa también las inyecciones que originaban los errores `unknown`.

No se ejecutaron tests, builds, lint, Docker, XE ni Playwright local por instrucción. `git -c core.whitespace=cr-at-eol diff --check` pasó para el delta de imports. El Gate del nuevo SHA publicado queda pendiente; su resultado será la única fuente para afirmar si la compilación y suites ahora pasan. Se preservan los resultados históricos y el Gate 505579 como rojo.

`SOURCE_CODE_SHA=dc3baad7c83b2829df54d97f1ebd12b2cc479f19`. P11 no se declara cerrado ni certificado; UAT Javier y revisión CHAT pendientes; P12 no autorizado.

## Décimo Quality Gate: sintaxis de import en una spec Angular

El Gate [50560108575](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50560108575), sobre el commit documental `b476005d97f7b66649ad64493a054b9a3eefd243`, terminó `FAILURE` en el paso bloqueante `Run frontend ESLint as blocking gate`. ESLint reportó únicamente `Parsing error: Identifier expected` en la línea 7 de `matrices-riesgos.component.evaluaciones-tabla.spec.ts`: el import del servicio institucional había quedado dentro del import multilinea de modelos. No es una regresión de producto ni un problema de las aserciones.

El gate confirma como exitosos instalación reproducible, controles de paquetes/picomatch, auditorías npm de producción y árbol completo, GOV-02/GOV-03, integridad UTF-8/workbook y analizadores .NET. Por fallar ESLint, omitió las validaciones posteriores (database/API, compilación y pruebas frontend, XE, E2E y contenedores); no se atribuye resultado a esas etapas. La limpieza de contenedores completó y el control final de la auditoría npm reportó éxito.

El commit fuente `949ced1183a04afbd353fa7138efbf3f7f51b2f3` mueve ese import existente fuera del bloque de tipos, en un único spec. No cambia aplicación, servicios, providers, aserciones ni datos de prueba. El cambio pasó `git diff --cached --check`; no se ejecutaron pruebas, build ni lint local por la orden vigente. El Gate automático del SHA consolidado sigue pendiente.

`SOURCE_CODE_SHA=949ced1183a04afbd353fa7138efbf3f7f51b2f3`. P11 continúa abierto y sin certificación; la UAT de Javier y la revisión independiente de CHAT siguen pendientes. No se modificaron las funcionalidades administrativas aprobadas, Oracle institucional, `main` ni producción. `P12=NOT_AUTHORIZED`.

## Undécimo Quality Gate: cinco expectativas de tests Angular desfasadas

El Gate [50561078981](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50561078981), sobre `34c0b4901038ec5e6f826828ad054a95cb865ae0`, pasó ESLint y terminó `FAILURE` en la suite frontend. Backend reportó 1.691 aprobadas, 19 omitidas y 0 fallidas; los E2E Chromium reportaron 111 aprobadas y 7 omitidas. Angular reportó 1.346 aprobadas y 5 fallidas en cuatro archivos (115 archivos/specs; 1.351 pruebas). No se encontró un fallo productivo en las trazas: las fallas fueron contratos de test que no correspondían al componente/copy actual o un spy no aislado.

1. `ux-action-icon-only.regression.spec.ts`: aún esperaba la expresión anterior que contemplaba un estado `exito` en el feedback del constructor. El HTML actual asigna `reject` a error y `view` a información; la corrección afirma el `<app-action-icon>` y su binding reales.
2. `form-builder-catalog-management.spec.ts`: la baja diferida limpia `feedbackCatalogo` y notifica por `InstitutionalNotificationService` con tipo informativo, sin declarar éxito persistido. La spec buscaba el signal anterior; ahora comprueba la llamada, título, copy, icono `info`, estado local vacío y ausencia de notificación `success`, preservando la aserción de payload y persistencia diferida.
3. `configuracion-calculo.component.spec.ts` (publicación): el rechazo de auditoría usa `fallar(..., 'error')`, que comunica mediante el servicio institucional y mantiene `error()` vacío. El test ahora exige el aviso institucional de error, mensaje, variante `danger` y que el recurso permanezca `APPROVED`.
4. La misma spec (N5-CAT-GESTOR): el test esperaba cero notificaciones durante una edición local, pero conservaba en el spy el resultado de la creación exitosa del borrador ocurrida antes. La prueba ahora acredita esa notificación y limpia el spy justo antes de editar, manteniendo la expectativa de que la edición local no genera resultado ni escritura.
5. `matrices-riesgos.component.uat-f6.5-regression.spec.ts`: el texto vigente es “Los cambios de la evaluación se guardaron y verificaron correctamente.”; el test afirmaba una frase antigua con participio “guardados”. Solo se alinea el fragmento esperado; la comprobación del diálogo institucional y la relectura del detalle permanecen.

El commit `33c35592ea76283cb1cd4e7857ef80bedef744ee` cambia exclusivamente esos cuatro specs. No modifica código productivo, notificaciones, servicios, contratos, roles, operaciones administrativas ni datos. Conserva o fortalece aserciones: comprueba la notificación institucional en errores y resultados, valida el icono real, evita falsos positivos por llamadas anteriores y mantiene el estado de publicación.

La ejecución local de pruebas, lint y build no se realizó por instrucción. La revisión de los logs CI y `git diff --check` del delta de tests fueron satisfactorios. La actualización del expediente y el manifest hash se verifican antes de publicarse. El Quality Gate automático del SHA consolidado sigue pendiente; no se considera que los cinco casos hayan pasado aún.

`SOURCE_CODE_SHA=33c35592ea76283cb1cd4e7857ef80bedef744ee`. P11 sigue abierto/no certificado; UAT Javier y revisión independiente CHAT pendientes; `P12=NOT_AUTHORIZED`. No hubo cambios Oracle institucional, `main`, producción o funciones administrativas.

## Duodécimo Quality Gate: el test esperaba exponer un error técnico de Oracle

El Gate [50563714728](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50563714728), ejecutado sobre `a272d369f55bbca2dde7f7601977ba793a2458ba`, terminó `FAILURE` únicamente en la spec Angular `configuracion-calculo.component.spec.ts`, caso `N5-CAT-GESTOR`. ESLint pasó; backend reportó 1.691 aprobadas, 19 omitidas y 0 fallidas; Chromium reportó 111 aprobadas y 7 omitidas; Angular reportó 1.350 aprobadas y una fallida de 1.351.

La prueba inyectó un fallo de recarga cuyo detalle interno era `Timeout Oracle`, pero esperaba encontrar ese texto técnico en `catalogosError`. El componente lo sustituye por el copy institucional “La biblioteca no está verificada y la edición está bloqueada. Use Reintentar para volver a cargarla.” y mantiene `catalogosEscrituraBloqueada() === true`. La aserción anterior estaba desactualizada y habría premiado la exposición de información interna; no se encontró una regresión del producto.

El commit fuente `12c5c0df8f43d09aa2d3a705c0f7e844ee5d3e94` cambia únicamente esa expectativa: exige el mensaje sanitizado exacto y que no incluya `Timeout Oracle`. Conserva la comprobación de que una recarga no verificada bloquea la escritura. No modifica código productivo, flujos administrativos, notificaciones, contratos, datos, Oracle ni fixtures compartidos.

La corrección no se ejecutó localmente conforme a la orden. El nuevo Gate sobre el SHA consolidado queda pendiente de GitHub Actions. P11 permanece abierto y no certificado; la UAT visual/funcional de Javier y la revisión independiente de CHAT siguen pendientes; P12 no está autorizado.
