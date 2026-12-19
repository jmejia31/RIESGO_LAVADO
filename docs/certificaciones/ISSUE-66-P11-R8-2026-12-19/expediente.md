# Issue #66 — P11 R8 — auditoría institucional de iconos, acciones y feedback

**Autor:** COD (CODEX)
**Rama:** `desarrollo`
**SHA base comprobado:** `2f1d24290e8429540bb5dfc6a5e2bdfc1b995237`
**SOURCE_CODE_SHA:** `15e12ab545d657747fa9aa9b5044dddae5fe0da5` (corrección focal de CI, contratos y metadatos HTTP; cambios fuente R8 previos preservados).
**EVIDENCE_COMMIT_SHA:** `POST_PUBLICATION_SHA_REPORTED_IN_ISSUE_HANDOFF` (el commit documental posterior al Gate se informará en el comentario final).
**FINAL_PUBLISHED_SHA:** `POST_PUBLICATION_SHA_REPORTED_IN_ISSUE_HANDOFF`.
**GITHUB_REMOTE_VERIFIED:** `b3c469716225c23081a736994ddc785e83b2b602` fue leído en `origin/desarrollo`; el commit del addendum final se verificará tras publicarlo.
**Respaldo reutilizado:** `database_custodia_local/Respaldos/Issue-66-Punto-11/issue66-p11-baseline-7cba8bc3.bundle`; SHA-256 `AABEF1890961134FD48C43D290670AC0F08E184C24696368E0E7428761372037`.
**Control CI heredado:** [Quality Gate R7 50452050802](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50452050802), SUCCESS en el SHA R7 `2e54112017e2be213e7128f0beaeacde4b235d52`; no certifica este delta.

## Alcance y método

Se revisó estáticamente la superficie Angular existente desde `app.routes.ts`, el resolver de ruta inicial, plantillas externas e inline, componentes compartidos, estilos, botones, interacciones no basadas en botón, registros de iconos, diálogos institucionales, scopes del interceptor y sitios de notificación. Se comparó cada acción visible y cada icono con el registro institucional, incluyendo consumidores dinámicos, aliases geométricos y controles especializados. El alcance cuantitativo exacto y la ubicación de cada referencia están en los CSV/JSON que acompañan este expediente.

El inventario cubre las **39 fuentes de plantilla Angular actualmente encontradas** (29 HTML y 10 templates inline), las **14 entradas de ruta/resolver**, las **13 hojas de estilo**, los botones, interacciones no-button, feedback, SVG inline y las 55 claves del registro. Las filas y excepciones están conciliadas; no quedaron hallazgos estáticos sin resolver. Esto acredita cobertura de fuentes del checkout revisado, no el comportamiento renderizado en todos los navegadores. Los CSV/JSON son el inventario trazable de esta inspección, no se afirma que exista un generador automático.

ISO 26000 se usa únicamente como orientación de responsabilidad, transparencia y respeto al usuario. No se presenta como estándar técnico de iconografía ni como certificación. Los criterios de iconos son el estándar institucional documentado en [`ESTANDAR_TEMA_DINAMICO_Y_MODALES.md`](../../0.0%20Documentación/ESTANDAR_TEMA_DINAMICO_Y_MODALES.md), el registro canónico y los requisitos de accesibilidad aplicables.

## Inventario y conciliación

| Área | Conteo auditado | Estado |
|---|---:|---|
| Plantillas Angular | 39 (29 externas, 10 inline) | Revisadas |
| Rutas y resolver | 14 declaraciones/entradas | Revisados |
| Elementos `<button>` | 439 | 395 comandos y 44 controles especializados; 0 sin clasificación |
| Falsos positivos contextuales | 14 | Conciliados manualmente |
| Interacciones que no usan `<button>` | 33 | Inventariadas |
| Claves de iconos / tipo TS | 55 / 55 | Cada geometría y consumer inventariado |
| Grupos de geometría SVG | 45 | 52 claves con consumers; `pause`, `play`, `resume` se conservan sin consumer de producción |
| Referencias de iconos estáticas | 430 | Inventariadas |
| SVG inline visuales | 97 | Separados de los iconos de acción |
| Sitios de feedback | 132 | Confirmaciones, notificaciones, estados y diálogos inventariados |
| Regiones live únicas | 97 | 125 marcadores se reconcilian con 97 elementos; 28 combinan `role` y `aria-live` en el mismo elemento |
| Hojas CSS con construcciones tipo icono | 2 de 13 | Revisadas; no se encontraron consumidores de una biblioteca de iconos paralela |
| Hallazgos estáticos sin resolver | 0 | Revisión independiente y UAT visual siguen pendientes |

El registro bidireccional está en `action-icon-registry.csv` y `action-icon-semantic-standards.csv`; las acciones sin icono también están en `action-controls.csv` y `nonbutton-interactions.csv`. El selector/arrastre compartido de archivos se clasifica como comando `upload`, porque es un botón accionable con icono y nombre accesible, no como excepción fuera de la semántica de acciones. Los tres iconos registrados sin uso actual no se eliminaron ni se declararon defectuosos. Un alias de geometría no sustituye el nombre accesible ni transforma dos intenciones en una acción.

## Causa y correcciones

| Hallazgo | Antes | Corrección R8 | Evidencia |
|---|---|---|---|
| Semántica de controles direccionales y filtro | La geometría de `clear-filters` era un filtro genérico y `move-up/down` no representaba dirección vertical | Geometrías centrales para quitar filtros y movimiento vertical | `action-icon-registry.csv`, `action-icon-semantic-standards.csv`, `correction-matrix.csv` |
| Encabezado de errores | Un aviso podía reutilizar `cancel`, que representa una decisión del usuario | El resultado usa `reject`; el botón que reconoce el aviso usa `exit` | Servicio institucional y su spec; matriz de corrección |
| Detalle técnico en feedback | Respuestas/excepciones de HTTP podían llegar directamente al banner o diálogo | Sanitizador central con mensajes funcionales y fallback seguro; diagnósticos técnicos se reducen a tipo/estado sin payload | `user-message.util.ts` y specs, estado HTTP global |
| Confirmación repetida | El formulario de slides ya confirmaba y el interceptor volvía a pedir confirmación; los diálogos de recuperación/cambio de contraseña también precedían una mutación interceptada | Los cinco caminos afectados marcan consentimiento previo; el interceptor sigue activo y retira las cabeceras internas antes de transportar la solicitud | `confirmation-error-flow.csv`, specs de servicios e interceptor |
| Error repetido en monitoreo | Consulta/detalle/report mostraban feedback local mientras el interceptor publicaba además un banner global | Las consultas paginadas, detalle, positivo y seguimientos usan scope local donde la UI ya gestiona el error; lookups sin manejador local permanecen globales | `confirmation-error-flow.csv`, specs de `ListasService` |

Las confirmaciones canceladas siguen terminando antes de invocar la mutación desde su componente; un encabezado interno solo expresa que ya se obtuvo consentimiento y el interceptor lo elimina de la petición saliente. No se desactivó el interceptor global, no se alteraron autorización por módulo, auditoría, controles de publicación ni transiciones de recursos.

### Hallazgo del Quality Gate y remediación

El Gate [50515998645](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50515998645) detectó que `tools/validate_dynamic_system_theme.js` solo reconocía la forma antigua `confirmButtonColor`, aunque las confirmaciones institucionales ahora usan `buttonsStyling: false`, la clase central `modal-action-icon--primary` y colores CSS dinámicos `--ihss-50-rgb`, `--ihss-200-rgb` y `--ihss-on-50-rgb`. Los controles de tema/modal y contraste sí aprobaron; el diagnóstico fue una detección obsoleta del validador, no un color fijo en la interfaz.

La corrección en `796ae3905b84b694264587f41a8f86ddbb07e74f` conserva el cierre estricto: valida el renderer compartido, la clase de variante primaria y sus tokens dinámicos en CSS; mantiene la detección previa de `confirmButtonColor` y de colores HEX prohibidos. No se cambió el diseño, se debilitó el gate ni se ejecutó localmente el validador. El nuevo Gate de GitHub Actions debe confirmar el arreglo en el SHA corregido.

El Gate [50517091796](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50517091796) confirmó `DYNAMIC_THEME_VALIDATOR=PASS`, `MODAL_STANDARD_VALIDATOR=PASS` y `SECURITY_AUDIT=PASS`, pero terminó FAILURE en Block7: `TS7006` para `mensaje` en el `map` de `usuarios.component.ts:320`. El origen está en la sanitización R8 de `3bd169ed74a05ed9502ae69fd9c58492d31971b9`, porque `Array.isArray` trata elementos como `any` bajo strict. El intento `611472c7` tipó el callback de `map`; el Gate [50518371899](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50518371899) pasó el map pero detectó que el predicado `filter` seguía sin tipo explícito (`usuarios.component.ts:320:93`). El fix definitivo `7c79a7469903855e39de42532d84cc01492f201a` declara el resultado del map como `string | null` y el elemento del predicate como `string | null`, estrechándolo a `string` solo cuando no es null. Se conserva la sanitización; no cambian datos, permisos ni mensajes. El Gate que confirme compilación y Block7 E2E sobre este SHA está pendiente.

### Quality Gate 50527945352 y corrección focal

El Gate [50527945352](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50527945352) validó los controles previos, compilación, auditoría de dependencias y los jobs backend/Oracle XE; solo falló `Run repository quality gates`, donde Angular registró 1.331 aprobadas y 15 fallidas de 1.346. El log directo del job `155907815595` atribuye las fallas: (a) la regresión semántica no reconocía los dos controles accesibles de selección de familia y el selector/arrastre de archivos, y comparaba el orden expand/collapse como lista; (b) dos expectativas HTTP comparaban URL sin query params; (c) tres expectativas de scope esperaban `global` donde la consulta maneja localmente sus errores; (d) una prueba esperaba icono `delete` para `Retirar`, aunque el contrato del control y el registro central corresponden a `deactivate`; (e) cuatro expectativas de mensajes conservaban textos técnicos/genéricos anteriores frente al mensaje institucional seguro; (f) dos expectativas de eliminación usaban una cadena distinta a la respuesta vigente. Estas eran expectativas/cobertura desactualizadas: se alinearon al comportamiento y estándar ya implementados, sin desactivar assertions.

Una falla sí identificó un defecto real de metadatos: la prueba de diagnóstico esperaba el tipo `HttpErrorResponse`, pero el utilitario devolvía `Error`. En el commit correctivo `15e12ab545d657747fa9aa9b5044dddae5fe0da5`, `resumenErrorTecnico` identifica explícitamente `HttpErrorResponse`, conserva solo tipo y estado HTTP, y nunca conserva payload, mensaje o stack. La regresión global ahora exige la semántica de selección de familia y de `upload`; el inventario pasa a 395 comandos y 44 controles especializados, 439 en total. Los iconos aprobados y las superficies de exportación no se modificaron.

## Matriz completa y artefactos

- [`action-controls.csv`](action-controls.csv): acción, ruta, archivo/línea, binding/handler, icono y expectativa semántica; el selector accesible de archivos se clasifica como comando `upload`, junto con los controles especializados restantes.
- [`action-icon-registry.csv`](action-icon-registry.csv): cada clave tipada, hash de geometría, aliases exactos y ubicaciones consumidoras.
- [`action-icon-semantic-standards.csv`](action-icon-semantic-standards.csv): canon semántico para las claves registradas.
- [`dynamic-icon-renderer-consumers.csv`](dynamic-icon-renderer-consumers.csv): consumidores que construyen iconos dinámicamente.
- [`template-coverage.csv`](template-coverage.csv), [`route-coverage.csv`](route-coverage.csv), [`stylesheet-icon-audit.csv`](stylesheet-icon-audit.csv), [`inline-svg-inventory.csv`](inline-svg-inventory.csv) y [`nonbutton-interactions.csv`](nonbutton-interactions.csv): cobertura de interfaz y excepciones visuales/no-button.
- [`feedback-call-sites.csv`](feedback-call-sites.csv) y [`live-feedback-regions.csv`](live-feedback-regions.csv): mensajes, confirmaciones y accesibilidad.
- [`confirmation-error-flow.csv`](confirmation-error-flow.csv): dueño de confirmación, alcance HTTP, cancelación y dueño de errores por flujo.
- [`correction-matrix.csv`](correction-matrix.csv): estado antes/después, causa, corrección y respaldo de cada hallazgo.
- [`static-audit-summary.json`](static-audit-summary.json): conteos reconciliados, cobertura y límites.
- `SHA256SUMS.txt`: hashes SHA-256 de los artefactos estáticos, excluyendo el propio manifiesto.

## Pruebas, evidencia y límites

- Pruebas nuevas/ajustadas están en las specs listadas en `confirmation-error-flow.csv` y en `institutional-notification.service.spec.ts`, `user-message.util.spec.ts`, `global-http-state.service.spec.ts` y `ux-action-icon-only.regression.spec.ts`.
- **Pruebas locales/build/lint/Docker/Oracle XE/Playwright: no ejecutadas**, conforme a la orden R8. No se informa PASS local. `git -c core.whitespace=cr-at-eol diff --check` se usó para respetar los finales CRLF del repositorio. El Quality Gate automático del SHA publicado `b3c469716225c23081a736994ddc785e83b2b602` terminó `SUCCESS`: [run 50532406519](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50532406519), ambos jobs SUCCESS; el job principal `155921734701` completó build Release, ESLint, controles institucionales, Oracle XE, pruebas de repositorio, contenedores y controles de dependencias.
- Los Gates `50517091796` y `50518371899` llevaron a completar el tipado estricto de Usuarios. El Gate `50527945352` expuso los contratos Angular y el defecto real de metadatos HTTP descritos arriba. La corrección fuente `15e12ab545d657747fa9aa9b5044dddae5fe0da5` y el expediente se publicaron en `desarrollo`; el run automático `50532406519` finalizó SUCCESS para el commit de punta `b3c469716225c23081a736994ddc785e83b2b602`. No se inició ni canceló manualmente Actions. Los archivos no rastreados ajenos permanecieron fuera del stage.
- **UAT visual: pendiente de Javier.** Revisión independiente de CHAT: pendiente. No se afirma aprobación visual ni certificación integral de P11.
- No hubo cambios a Oracle institucional, `main`, producción, motor de cálculo, fórmulas, permisos ni fases P01–P10. P12 permanece `NOT_AUTHORIZED`.

## Dictamen

La inspección estática del conjunto inventariado quedó conciliada, con 439 botones clasificados y cobertura semántica ampliada. El Gate 50527945352 distinguió las expectativas desactualizadas de pruebas de una brecha real de metadatos; se corrigieron esos puntos sin debilitar assertions. No se ejecutaron pruebas locales. El Gate automático 50532406519 terminó SUCCESS sobre `b3c469716225c23081a736994ddc785e83b2b602`. Se requieren revisión independiente de CHAT y UAT visual de Javier; la evidencia está lista para ambas revisiones. **P11 no se declara certificado ni cerrado. P12 no se inicia.**

### Resultado final del Quality Gate y estado de la entrega

- **Run automático:** [Quality Gates 50532406519](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50532406519), asociado al SHA publicado `b3c469716225c23081a736994ddc785e83b2b602`; job de control de alcance y job integral concluyeron `SUCCESS`, sin pasos fallidos.
- **Controles observados:** el job integral finalizó con éxito incluyendo .NET analyzers, ESLint, build Release, pruebas del repositorio, controles estáticos de UI, suites Oracle XE desechables, validación de contenedores y npm audit. No se reprodujeron estos controles localmente.
- **Fuente correctiva:** `15e12ab545d657747fa9aa9b5044dddae5fe0da5`. **Commit de evidencia previo al addendum final:** `b3c469716225c23081a736994ddc785e83b2b602`; `origin/desarrollo` fue leído y coincidía con ese SHA. El commit que actualiza este resultado posterior al Gate se reportará en el comentario final de la Issue.
- **Resultado del control de cambios:** el follow-up actual solo consolida metadatos de Gate, bitácora y estado; no altera código ni artefactos de inventario. El hash del expediente se registra en `SHA256SUMS.txt`; el manifiesto excluye su propio hash.
- **Pendientes externos:** revisión independiente de CHAT y aceptación visual/funcional de Javier. La aprobación del Gate no sustituye esas revisiones; `P11_CERTIFIED=NO`, `P12=NOT_AUTHORIZED`.
