# Issue #66 — P11-R10 — configuración de cálculo y recursos retirados

**Autor:** COD (CODEX)
**Rama:** `desarrollo`
**Baseline:** `bae24aff5132ffccd94e2f9f9a250df7d986547c`
**SOURCE_CODE_SHA / EVIDENCE_COMMIT_SHA:** se consignarán en el comentario final de la Issue #66 una vez se confirme el commit remoto final; el Gate del candidato actual sigue pendiente.
**Quality Gate:** baseline `50566263330` SUCCESS; candidato `a8311a5fe0f8a33d19f334e5c64f9d57def36847` falló en el fixture XE por `ORA-00932` (comparación CLOB/VARCHAR2), corregido en `a5679e8d12ed1addf2f40d68737c6fdbb6e5f023` usando `DBMS_LOB.COMPARE`. El Gate [50678650377](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50678650377) encontró que activar un catálogo `RETIRED` devolvía HTTP 200 sin mutarlo; el backend fue corregido para responder 409. El Gate [50679669609](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50679669609) confirmó esa respuesta 409 y detectó que una aserción XE buscaba `AUD_ACCION='CATALOG_RETIRED'`. El helper institucional guarda `AUD_ACCION='UPDATE'` y el evento `CATALOG_RETIRED` en `AUD_DATOS_NVO`; no faltaba auditoría. El fixture ahora verifica la forma persistida sin alterar el mecanismo. El siguiente Gate está pendiente.
**Estado:** `CORRECTION_READY_FOR_REMOTE_GATE`; P11 integral no certificado ni cerrado; P12 no autorizado.

## Respaldo y continuidad

- Rama remota inicial `origin/desarrollo`: `bae24aff5132ffccd94e2f9f9a250df7d986547c`.
- Referencia remota `respaldo/pre-ajustes-recursos-2026-12-20`: mismo SHA. Se comprobó con `git ls-remote`; la referencia no fue modificada.
- Bundle local verificable: `database_custodia_local/Respaldos/Issue-66-Punto-11/issue66-p11-r10-baseline-bae24aff5132ffccd94e2f9f9a250df7d986547c.bundle`.
- `git bundle verify`: completo y recuperable, con historial completo.
- SHA-256 del bundle: `2EFDE3D9D4273AE141627932DFB1794E72716E03D953B1B499D7545250F451E2`.
- El bundle conserva el punto de recuperación Git; no incluye archivos de trabajo sin commit ni sustituye respaldos institucionales.
- `origin/desarrollo` tenía una ejecución Quality Gates SUCCESS para el baseline: [50566263330](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50566263330). No se presenta como resultado del candidato R10.

## Matriz de cumplimiento

| Criterio R10 | Cambio/contrato comprobable | Evidencia automatizada prevista | Estado de esta entrega |
|---|---|---|---|
| 1. Confirmación de familia predeterminada | El botón de confirmación usa la acción institucional `save`; mantiene cancelar, nombre accesible y confirmación única. | Regresión icon-only y suite de matrices en GitHub Actions. | Cambio aplicado; CI pendiente. |
| 2. Maestros `RETIRED` inmutables | UI conserva consulta exacta y quita operaciones. Backend bloquea mutaciones/versiones/transiciones de fórmula, función y parámetro; el catálogo conserva guards DRAFT/estado, reserva identidad y rechaza retiro repetido. La reactivación de un catálogo `RETIRED` devuelve conflicto HTTP 409 en vez de la respuesta 200 con `false` previa. La aserción de auditoría valida `UPDATE` más el evento guardado en `AUD_DATOS_NVO`. No se borran versiones, borradores ni pins. `INACTIVE` conserva su contrato existente. | Angular de configuración; contratos de backend; fixture Oracle XE de edición/meta/estado, creación de versiones, retiro, retiro repetido, reactivación terminal y evento de auditoría. | Corrección aplicada; nuevo CI requerido. |
| 3. Concurrencia y rechazo seguro | Orden maestro→versión en operaciones por versión. Vincular fórmula verifica y bloquea el maestro activo mientras valida la versión publicada. El reuso manual registra también si el estado cambia a `RETIRED` mientras adquiere el bloqueo; en tal caso devuelve conflicto en vez de insertar otra identidad equivalente. `ORA-08177` se convierte en conflicto de dominio y revierte la transacción. Fixtures sintéticos cubren retiro/edición y retiro/reuso concurrentes, comparando identidad, contenido, versión de fila y auditoría. | Contratos del lock y manejo `ORA-08177`; Oracle XE para ambas carreras; CI requerido. | Implementado en código/prueba; carreras no ejecutadas localmente. |
| 4. Usos, dependencias y nombres | Consultas devuelven nombres funcionales y familia/formulario/versión/campo desde relaciones persistidas. Para campos se lee el JSON guardado. La procedencia de nombres actuales se etiqueta `MAESTRO_ACTUAL`; sin dato persistido se informa como no disponible. Lectura por lote; IDs y hashes quedan en sección técnica secundaria. | Contrato de backend, Angular y XE dentro del Quality Gate. | Cambio aplicado; CI pendiente. |
| 5. Ver detalle de versión exacta | Fórmula, función y parámetro se abren desde DTO/versiones exactas; endpoint exige autenticación y módulo 10 y añade publicación/pins persistidos. Los argumentos se consultan por ID exacto. La categoría funcional se captura junto con el maestro al abrir una versión exacta y no cambia si luego cambia la selección. El detalle existente de catálogo conserva revisión/versión, orden, elementos y estado. Todas las superficies son de consulta. | Prueba focal Angular de versiones exactas, categoría y estabilidad frente a cambio de selección; contrato de ruta/autorización; controles del Gate. | Cambio aplicado; CI pendiente. |
| 6. Vigencia frente a histórico | La etiqueta se calcula con estado del maestro, conjunto de versiones publicadas e identidad exacta de la versión elegida; no por el estado aislado. Versión más reciente publicada del maestro activo se presenta vigente; versiones anteriores o maestro retirado, históricas. | Suite Angular y controles del Gate; revisión UAT de Javier pendiente. | Reutilizado y preservado; CI/UAT pendientes. |
| 7. Estándares R9 | No se sustituyeron `InstitutionalNotificationService`, los iconos/acciones aprobados ni la política de una confirmación. Los avisos previos de P11-R9 permanecen en sus superficies; esta intervención solo ajusta el icono de confirmar predeterminada. | Suite Angular y regresiones del Gate. | Preservado; CI pendiente. La aceptación R9 de Javier se registra solo dentro de ese alcance. |
| 8. Autorización GTIC | Se conserva `[Authorize]` y `[ModuloAuthorize(10)]` en el controlador. No se cambiaron roles, política de publicación, permisos de aprobación ni el Publication Gate. Bloqueo `RETIRED` aplica incluso al administrador. | Contrato HTTP/autorización y suites institucionales de seguridad del Gate. | Preservado; CI pendiente. |

## Archivos del delta

- Backend: `CatalogoRepository.cs`, `CalculoConfiguracionRepository.cs`, servicios/interfaces, DTOs y ruta de detalle de versión exacta del controlador.
- Pruebas: `CalculoConfiguracionContractTests.cs`, `CalculoConfiguracionPublicationOracleIntegrationTests.cs` y `configuracion-calculo.component.spec.ts`.
- Frontend: servicio/modelos/página de configuración de cálculo, la lista de versiones en HTML, metadatos de usos en matrices y la regresión institucional de iconos.
- Documentación: este expediente, bitácora y estado colaborativo.

El stage se hará por lista explícita. Archivos del propietario/no rastreados, SQL de transición, artefactos de performance y cambios ajenos permanecen sin tocar y fuera del stage.

## Verificación y límites

- Pruebas, build, lint, Docker, Oracle XE local y Playwright local: **no ejecutados**, por la orden P11-R10; no se sustituyen por mocks ni se declaran PASS.
- Pruebas añadidas/ajustadas para GitHub Actions: contrato de reuso de fórmulas retiradas, del indicador de retiro observado al bloquear cada candidato y traducción segura de `ORA-08177`; fixture Oracle XE para intentos de cambio de fórmula/función/parámetro retirados, carreras retiro/edición y retiro/reuso, reuso solo cuando haya equivalente activo, y validación del estado persistido/auditoría; Angular de modal de lectura exacta, categoría capturada al abrir y estabilidad frente a nueva selección, acciones; regresión del icono institucional. **No ejecutadas localmente.**
- La primera ejecución remota del candidato `a8311a5fe0f8a33d19f334e5c64f9d57def36847`, [Quality Gate 50678002882](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50678002882), falló en `EndToEndLevel5GovernancePublicationRetryTransitiveAndRollbackOnDisposableXe`: una aserción nueva comparaba CLOB con bind VARCHAR2 (`ORA-00932`). El fixture se corrigió con `DBMS_LOB.COMPARE(FOV_EXPRESION, TO_CLOB(:expression))=0` y se publicó en `a5679e8d12ed1addf2f40d68737c6fdbb6e5f023`.
- [Quality Gate 50678650377](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50678650377) para `a5679e8d12ed1addf2f40d68737c6fdbb6e5f023` pasó la compilación y llegó al fixture XE, que encontró un defecto funcional adicional en `CatalogoRepository.CambiarActivacionCatalogoConPrecondicionAsync`: el estado `RETIRED` sí impedía la mutación, pero retornaba `false`, que el controlador serializaba como HTTP 200. La prueba existente exige HTTP 409 para esa operación terminal. La corrección productiva focal lanza `InvalidOperationException` al solicitar activar un maestro `RETIRED`; el controlador existente traduce esa excepción a 409. No se modifica el contrato del estado `INACTIVE`, ni se reactiva ni altera el catálogo. La nueva corrección está pendiente de su Gate remoto.
- [Quality Gate 50679669609](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50679669609) verificó HTTP 409 después de la corrección, pero falló en la aserción de auditoría. El método `CatalogoRepository.AuditarAsync` traduce eventos funcionales a `AUD_ACCION='UPDATE'` y serializa el tipo de evento en `AUD_DATOS_NVO`; así se conserva la semántica institucional `INSERT/UPDATE/DELETE`. La consulta XE exigía incorrectamente el valor funcional en `AUD_ACCION` y dio 0. Se actualizó la aserción para requerir fila de catálogo, mismo `AUD_REGISTRO_ID`, `AUD_ACCION='UPDATE'` y `DBMS_LOB.INSTR(AUD_DATOS_NVO,'CATALOG_RETIRED')>0`. Es una corrección de fixture que mantiene la verificación del registro real, no una reducción de cobertura.
- Oracle institucional, DDL/DML real, `main`, producción, exportaciones y datos históricos: sin intervención.
- Revisiones realizadas en este checkout: continuidad Git y rama de respaldo, verificación del bundle y SHA-256, inspección estática del diff y referencias de rutas/contratos. Esto no certifica ejecución de pruebas.
- La verificación final de `origin/desarrollo`, `SOURCE_CODE_SHA`, `EVIDENCE_COMMIT_SHA`, `GITHUB_EVIDENCE_INDEX_URL`, `SECURITY_SCAN` y Gate aplicable se consigna en el comentario final vinculado desde esta evidencia. No se declara PASS hasta leer el Gate del SHA que incluya esta última corrección.

## Guion mínimo de aceptación manual de Javier

1. En configuración de matrices, confirmar y cancelar “Establecer como familia predeterminada”; comprobar el icono institucional, la acción única, el estado final y la notificación aprobada.
2. Consultar fórmula, función, parámetro y catálogo con historial. Para cada uno abrir versiones exactas en estado borrador, publicada e histórica; validar contenido, argumentos/elementos, dependencias y etiqueta vigente/histórica. La vista no debe ofrecer edición.
3. Abrir usos de fórmula, función, parámetro y catálogo: cotejar familia, formulario, campo y versiones contra los registros visibles; comprobar que códigos/hash estén bajo la sección de identidad técnica y que valores ausentes se anuncien como no disponibles, sin inferencias.
4. Consultar un maestro retirado con versiones en estados distintos. Confirmar que el historial sigue visible, todas las acciones mutantes están ausentes o deshabilitadas y no se pierden borradores, versiones, dependencias ni referencias. Confirmar desde API solo si Javier dispone de una sesión y entorno autorizados; la protección del servidor se valida además con CI.
5. Confirmar que un recurso inactivo mantiene el comportamiento previo (no se extrapolan las restricciones de retirado) y que aprobación/publicación continúan limitadas por la autorización ya aprobada.

**Aceptación funcional/visual final:** pendiente de Javier.
**Revisión independiente:** pendiente de CHAT.
**P11 integral:** abierta por los remanentes multiusuario previamente identificados.
**P12:** `NOT_AUTHORIZED`.

## Addendum CI — remanente B04 de Configuración de cálculo (2026-12-20 15:24 -06:00)

- **HEAD de continuidad:** 6fb9c2bdfa68ef300951b68dc41eddc6fbe5e82a; origin/desarrollo y HEAD coinciden. La referencia remota de respaldo sigue en ae24aff5132ffccd94e2f9f9a250df7d986547c; el bundle local vuelve a verificarse como historia completa/recuperable, SHA-256 2EFDE3D9D4273AE141627932DFB1794E72716E03D953B1B499D7545250F451E2.
- **Quality Gate observado:** [50680436303](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50680436303) terminó FAILURE en Run repository quality gates. Las comprobaciones de build/analyzers, ESLint, controles de base y preparación, suites XE de matrices, P05, Issue 62, P05 governance/47 recursos, informes PDF/Excel y auditoría npm que aparecen como pasos satisfactorios se preservan como evidencia del run; la certificación integral del SHA no pasó.
- **Causa exacta:** el inventario B04 encontró <details>/<summary> sin estandarizar en configuracion-calculo.component.html; la misma plantilla mantenía la identidad técnica exacta como disclosure nativa. No era un fallo de datos, autorización, catálogo o backend.
- **Corrección focal:** las expansiones de identidad y valores técnicos ahora usan botones de icono pp-action-icon con ria-expanded, ria-controls, nombre accesible y estado de expansión; los valores técnicos siguen disponibles solo al expandir. Las claves por elemento generan IDs de control únicos. No se cambian consultas, contratos, cálculos, permisos, acciones administrativas, estados de recursos ni datos institucionales.
- **Validación de esta preparación:** revisión del diff y git diff --check sin errores; búsqueda de etiquetas nativas <details>/<summary> en la plantilla sin resultados. Esto no sustituye Angular, B04 ni el Quality Gate remoto.
- **Pruebas/build locales:** no ejecutados por la orden. Las pruebas afectadas y los controles obligatorios deben ejecutarse en Actions para el nuevo SHA. Estado de gate del nuevo commit: pendiente de lectura remota; no declarar PASS antes de esa lectura.
- **Publicación:** stage selectivo de la plantilla, componente y documentos de handoff; artefactos y archivos no rastreados ajenos quedan fuera. No se usó Oracle institucional, no se tocaron main, producción, exportaciones ni formularios históricos.
- **Estado:** P11-R10 continúa sin certificación integral hasta que el Gate del SHA efectivo termine satisfactoriamente. UAT manual final de Javier y revisión independiente de CHAT siguen pendientes; P12=NOT_AUTHORIZED.