# Issue #66 — P11-R11 — consultas exactas de recursos de cálculo

**Autor:** COD (CODEX)
**Rama:** `desarrollo`
**Orden:** [P11-R11](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-7911471823)
**Fecha local:** 2026-12-21 06:39 -06:00
**Baseline local/remoto comprobado:** `b00084954db1e3087988b558a626affd8823ac8e`
**SOURCE_CODE_SHA:** `7441d858d9c4da0d8e424bb3adb5cec6c346c41e`.
**EVIDENCE_COMMIT_SHA:** se identifica en el comentario final de la Issue después de la verificación remota.
**Estado de la corrección:** `QUALITY_GATE_SUCCESS; OWNER_UAT_AND_INDEPENDENT_REVIEW_PENDING`; P11 no se cierra y P12 no se inicia.

## Respaldo y continuidad

- `origin/desarrollo` y HEAD local coincidían en `b00084954db1e3087988b558a626affd8823ac8e` antes del cambio. Se verificaron de nuevo los refs remotos: la rama de respaldo `respaldo/pre-ajustes-recursos-2026-12-20` permanece en `bae24aff5132ffccd94e2f9f9a250df7d986547c`.
- Bundle de recuperación R11: `database_custodia_local/Respaldos/Issue-66-Punto-11/issue66-p11-r11-baseline-b00084954db1e3087988b558a626affd8823ac8e.bundle`.
- `git bundle verify`: completo, historial disponible y recuperable. SHA-256: `4184C887357698F833D122E8426F3F28AFB806E2DFC567C04B62DCA1E4115C4B`.
- El bundle conserva el baseline Git; no contiene archivos ajenos no rastreados ni sustituye respaldos de Oracle.
- Quality Gate del baseline `b0008495`: [50688389055 SUCCESS](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50688389055). Es evidencia del baseline, no del cambio R11.
- Se preservaron sin stage los archivos ajenos y no rastreados que ya existían en el checkout. No se hizo fetch con limpieza, reset ni cambio de rama.

## Cambios y evidencia estática

La vista de versión exacta ahora usa los controles de consulta equivalentes a cada formulario de creación y los bloquea para escritura: fórmula (código, nombre, descripción del maestro, expresión y resultado), función (código, nombre, descripción/categoría del maestro, tipo, resultado, implementación o expresión, aridad y argumentos), parámetro (código, nombre, descripción del maestro, tipo y valor) y catálogo (identidad funcional, finalidad y elementos de la versión seleccionada). No se agregaron acciones de guardar o editar al modal.

Los argumentos incluyen los valores persistidos de posición, código, nombre, tipo, obligatoriedad, variabilidad, valor predeterminado y descripción cuando existen. Para catálogos se usa primero el snapshot de revisión asociado a la selección exacta, con columnas de elementos equivalentes a la tabla institucional; el código no sustituye un nombre funcional. La vista de catálogo etiqueta estados históricos/archivados cuando la fuente de estado los acredita.

Los usos y dependencias consultan primero el nombre funcional entregado por el contrato existente y luego los maestros ya cargados. Se quitaron de las presentaciones de relaciones los códigos de formulario y se evita repetir el nombre de familia. El modal solo presenta la sección Dependencias con resultado verificado no vacío; los fallos de consulta se mantienen fail-closed y se comunican por `InstitutionalNotificationService`, sin banner persistente ni texto Oracle.

Se conserva un solo ojo por fila de versión consultable (incluida función); se retiró el texto redundante “Solo lectura” del listado, los disclosures/identificadores/hashes del modal y el texto explicativo fijo del panel de catálogo. Se agregó el botón institucional inferior de cierre y un límite de altura con desplazamiento y encabezado de tabla fijo a los listados de versiones afectados.

### Matriz de criterios P11-R11

| Criterio | Cambio comprobable | Verificación | Estado |
|---|---|---|---|
| Formas de creación en Ver | Controles/orden de formulario por fórmula, función, parámetro y catálogo; readonly/disabled | Inspección estática y regresiones Angular añadidas/actualizadas | CI del SHA fuente PASS; UAT pendiente |
| Contenido exacto | Expresión/resultado, implementación/argumentos completos, valor de parámetro y elementos del catálogo | Contrato de DTO y binding a versión/revisión seleccionada | CI del SHA fuente PASS; UAT pendiente |
| Un único icono de Ver | Funciones con un ojo por versión; tabla de catálogos conserva una acción de Ver por versión | Inspección de plantilla y validadores CI | CI del SHA fuente PASS; UAT pendiente |
| Usos y nombres funcionales | Preferencia por nombre contractual; fallback de lectura a listas maestras cargadas; no se imprime código de formulario | Pruebas Angular de fallback; inspección de los bloques de uso | CI PASS; nombres runtime aún requieren UAT autorizada |
| Dependencias vacías y error | Lista vacía no crea sección; error evita presentarla como vacía y emite aviso institucional sanitizado | Prueba Angular de error y ausencia de sección | CI del SHA fuente PASS; sin verificación en Oracle institucional |
| Histórico y estado de catálogo | Estado histórico/archivado visible al provenir de la fuente de estado; elementos exactos priorizan revisión | Prueba Angular con revisión histórica sintética | CI del SHA fuente PASS; UAT pendiente |
| Cierre institucional | X superior y acción institucional inferior de cierre | Inspección de markup y regresión Angular existente ampliada | CI del SHA fuente PASS; UAT pendiente |
| Espacio de versiones | Alto máximo y scroll independiente para tablas de versiones; encabezado sticky | Inspección de estilos y validadores CI | CI del SHA fuente PASS; UAT pendiente |
| No mutación / permisos | Solo cambió la presentación de consulta; backend, API, repositorios y permisos no cambiaron | Diff limitado a HTML, TS de la página, SCSS y spec | Revisado estáticamente |

## Archivos del delta

- `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/configuracion-calculo/configuracion-calculo.component.html`
- `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/configuracion-calculo/configuracion-calculo.component.scss`
- `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/configuracion-calculo/configuracion-calculo.component.ts`
- `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/configuracion-calculo/configuracion-calculo.component.spec.ts`
- Este expediente, su sidecar SHA-256, índice de evidencias, bitácora y estado colaborativo.

## Pruebas, alcance y límites

- **Pruebas y builds locales:** no ejecutados, por prohibición explícita de P11-R11. Las pruebas descritas abajo corresponden exclusivamente a GitHub Actions.
- **Verificación realizada:** lectura de la orden, comprobación de HEAD/ref remoto, bundle verificable y su hash, inspección estática focal del diff, búsqueda de referencias técnicas en las vistas y `git diff --check` (sin errores; Git avisa que normalizará LF a CRLF en el SCSS).
- **GitHub Actions:** el run [50813981005](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50813981005), asociado al SHA fuente `7441d858d9c4da0d8e424bb3adb5cec6c346c41e`, terminó `SUCCESS` en el segundo intento del job fallido. Ambos jobs quedaron en verde.
- No se modificaron backend, contratos API, consultas SQL, datos Oracle, fórmulas matemáticas, recursos/versiones persistidas, permisos, exportaciones, `main` ni producción. No se publicaron recursos de prueba.
- La comprobación de nombres es estática sobre los DTO y listas existentes. No se ejecutaron solicitudes HTTP ni se verificó una instancia de datos; cualquier nombre ausente en runtime queda pendiente de UAT y no se inventa.
- No se declara P11 certificado/cerrado. Aceptación visual y funcional de Javier y revisión independiente de CHAT siguen pendientes. P12: `NOT_AUTHORIZED`.

## Hallazgo del primer Quality Gate y corrección

- El push inicial `1ca62ace49530210072ca28f18ac1a9592f3833a` disparó el Quality Gate [50804302355](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50804302355), que terminó `FAILURE` en `Validate institutional modal standard and dynamic system theme`.
- La causa fue localizada en el botón inferior nuevo: el validador institucional requiere `exit`/`logout` para cerrar desde el pie y reserva `close` para la X del encabezado. La vista tenía ambas acciones con `close`.
- La corrección conserva la X superior y cambia solo el icono inferior a `exit`; la prueba Angular focal ahora verifica esa semántica exacta. No se modificaron la capa de seguridad, backend, consulta, datos ni estado de los recursos.
- No se ejecutan pruebas locales. El Gate del commit correctivo publicado se consultará aparte; el primer Gate permanece rojo en el historial y no se presenta como aprobado.

## Hallazgo del segundo Quality Gate y corrección de regresiones Angular

- El delta correctivo anterior `5815eb9c4f8ddcf33805f7ccfd07721b665b0c1c` está en `origin/desarrollo`. El Quality Gate [50805122539](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50805122539) terminó `FAILURE` dentro de `Run repository quality gates`; los validadores institucionales, build Release, ESLint, controles Oracle XE previos y restantes pasos visibles terminaron correctamente.
- CI informó `1351 passed / 3 failed` en `configuracion-calculo.component.spec.ts`. Dos fallos comparaban `textContent` del diálogo con valores ligados a `<textarea>`; esos valores viven en la propiedad DOM `value`, no en el texto hijo. Son aserciones de prueba desactualizadas respecto al binding verificado, no un defecto de presentación.
- El tercer fallo tomaba el primer catálogo antes de activar la pestaña `Catálogos`. La carga de la biblioteca es deliberadamente diferida y el fixture evitaba `seleccionarTab`, por lo que construía el detalle desde una lista aún vacía. Se clasificó como fixture desactualizado, no como regresión productiva.
- Corrección local focal: las dos aserciones consultan la propiedad `value` del textarea correspondiente y el escenario de catálogo navega por `seleccionarTab('catalogos')` antes de leer la biblioteca. No se cambia código productivo, carga diferida, controles, datos ni contratos.
- No se ejecutaron pruebas locales por la orden. La higiene del diff se revisó; el delta corregido queda sujeto a un nuevo Quality Gate de GitHub Actions. Los dos Gates fallidos permanecen registrados como historial y no se declaran PASS.
- El expediente y su sidecar reflejan el historial hasta el SHA remoto `5815eb9c4f8ddcf33805f7ccfd07721b665b0c1c`; el SHA del delta de prueba y el Gate final se informarán cuando el push y CI concluyan.

## Hallazgo del tercer Quality Gate y corrección final de las aserciones DOM

- El delta anterior `ce490a52199b902d27acc92e670da882e47dac62` está en `origin/desarrollo`. El Quality Gate [50809937243](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50809937243) terminó `FAILURE` en las pruebas Angular: `1353 passed / 1 failed`.
- Los registros verifican que las dos aserciones de expresión de fórmula, la carga diferida del catálogo y los casos restantes incluidos en el test corrigieron sus fallos. Persistió una expectativa del DSL de función (`ARGUMENTO * 2`) consultada mediante `dialog.textContent`, aunque el valor está ligado a un textarea. En el mismo test se identificaron comprobaciones análogas para valores de argumentos, categoría/descripción de función y campos de parámetro.
- Corrección local focal: el spec lee valores de `input`, `textarea` y `select` desde sus propiedades DOM `value`; las etiquetas visibles permanecen comprobadas por texto. Se conservan los valores exactos y la estructura de la cobertura. No se cambia código productivo.
- No se ejecutaron pruebas locales. El delta y el expediente quedan sujetos al cuarto Gate de GitHub Actions; los Gate [50804302355](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50804302355), [50805122539](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50805122539) y [50809937243](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50809937243) permanecen como fallos históricos, no PASS.
- El commit `7441d858d9c4da0d8e424bb3adb5cec6c346c41e` está publicado y es el HEAD remoto de `desarrollo`. El run [50813981005](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50813981005) aprobó en su segundo intento. Los tres gates anteriores continúan documentados como fallidos históricos.

## Resultado del cuarto Quality Gate: primera ejecución fallida y reintento verde

- El SHA fuente del cuarto delta es `7441d858d9c4da0d8e424bb3adb5cec6c346c41e`. El run [50813981005](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50813981005) tuvo un primer intento fallido por timeout en `e2e/h08-family-lifecycle-real.spec.ts`: el contexto de petición se cerró al vencer el tiempo de espera. La spec Angular focal y sus controles previos habían pasado.
- Se solicitó exclusivamente el reintento del job fallido existente; no se despachó otro workflow ni se canceló una ejecución. El intento 2 terminó `SUCCESS`, con ambos jobs del run exitosos.
- Evidencia del intento 2: la suite Angular registró 115 archivos y 1.354 pruebas aprobadas; `configuracion-calculo.component.spec.ts`, afectada por P11-R11, registró sus 53 pruebas aprobadas. E2E registró 111 aprobadas, incluida H08, que aprobó en 25,9 s. Backend: 1.695 aprobadas, 19 omitidas y 0 fallidas. Quality Gates del repositorio y los pasos obligatorios del workflow concluyeron correctamente.
- El único delta de código del SHA final frente a `ce490a52199b902d27acc92e670da882e47dac62` está en `configuracion-calculo.component.spec.ts`: las expectativas de valores de campos leen `value` para input/textarea/select. No cambió código productivo en ese delta.
- Pruebas locales: ninguna, conforme a la orden. No se repitieron de forma local Oracle XE, builds, Angular, E2E ni validaciones; todo el resultado anterior procede de GitHub Actions.
- No se alteraron Oracle institucional, recursos, historial, datos, permisos, API, exportaciones, `main` ni producción. No se declara P11 cerrado/certificado. La UAT de Javier y la revisión independiente de CHAT permanecen pendientes; P12=`NOT_AUTHORIZED`.

## Guion UAT breve para Javier

1. Abrir Ver en una versión vigente e histórica de fórmula, función, parámetro y catálogo; cotejar campos, orden, valores y estado contra la fila seleccionada.
2. En función, verificar posición, argumento, tipo, obligatorio, múltiple, default y descripción; confirmar que todos los controles estén bloqueados.
3. Abrir un catálogo con snapshot distinto del maestro y otro sin dependencias; revisar elementos de la revisión exacta y ausencia de una sección Dependencias vacía. Simular o comprobar un fallo solo en entorno de pruebas autorizado y confirmar la notificación institucional sin revelar error técnico.
4. Confirmar un solo icono de Ver por versión, X superior, botón de cierre inferior y desplazamiento del listado de versiones sin perder filas.
5. Verificar que recursos retirados/históricos siguen solo consultables y que crear/editar/publicar continúa con las operaciones y permisos aprobados.
