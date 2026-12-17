# Issue #66 — P06: corrección residual de Evaluaciones Consolidadas

**Fecha:** 2026-12-17, America/Tegucigalpa
**Responsable:** COD
**Rama:** `desarrollo`
**HEAD de partida:** `314b9b04c60da301721ea2bde6ad08d547ca63e6`
**SHA de entrega y evidencia:** se identifica en el comentario de publicación de esta intervención en [Issue #66](https://github.com/jmejia31/RIESGO_LAVADO/issues/66).

## Alcance

Corrección limitada a los estados de consulta/opciones del frontend P06 y al encabezado del ciclo de Matrices que se superponía al contenido al desplazarse. No se modificó el backend, los contratos API, Oracle, permisos, exportaciones, ni módulos posteriores. Los botones Excel/PDF y la distribución compacta de filtros permanecen sin cambios.

## Causa raíz observada

La captura aportada por Javier muestra el error del consolidado junto con el mensaje de lista vacía y filtros sin opciones.

El código fuente vigente define `GET /api/matrices-riesgos/evaluaciones/consolidadas` en [`MatricesRiesgosController.cs:312`](../../backend/RL.API/Features/MatricesRiesgos/MatricesRiesgosController.cs#L312), bajo la ruta base [`MatricesRiesgosController.cs:23`](../../backend/RL.API/Features/MatricesRiesgos/MatricesRiesgosController.cs#L23). El servicio Angular invoca esa misma ruta en [`matrices-riesgos.service.ts:94`](../../frontend/rl-app/src/app/features/admin/matrices-riesgos/data-access/matrices-riesgos.service.ts#L94) y [`matrices-riesgos.service.ts:115`](../../frontend/rl-app/src/app/features/admin/matrices-riesgos/data-access/matrices-riesgos.service.ts#L115).

La lista de familias, versiones y registradores del consolidado llega dentro de la respuesta de ese endpoint y se consume en [`matrices-riesgos.component.ts:1776`](../../frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.ts#L1776). El log local `backend/RL.API/logs/rl-20261217.log` (material operativo restringido, no incluido) registra respuestas HTTP 404 repetidas para la ruta del consolidado.

La DLL presente en `backend/RL.API/bin/Debug/net10.0/RL.API.dll` tiene SHA-256 `E89FB9B8044A1B211ABAF09FB813807C7DDD40C74FEA3865ADE3B47B27C12A5E`, fecha `2026-12-16 17:58:45 -06:00` y no contiene el marcador de ruta `evaluaciones/consolidadas`. El código fuente de la ruta es posterior. Esto acredita que el proceso local sigue sirviendo una compilación anterior; el 404 no prueba desconexión de Oracle. La ausencia de opciones en esa respuesta tampoco acredita que no existan familias. Las dos familias referidas en la solicitud permanecen **reportadas, no verificadas por una respuesta actual del endpoint**.

## Corrección aplicada

- La interfaz modela por separado consulta inicial/en curso, resultado exitoso con filas, resultado exitoso vacío, ausencia de familia predeterminada, error HTTP y falta de autorización.
- El mensaje “No se encontraron evaluaciones…” se presenta únicamente después de una respuesta exitosa sin registros. Un error HTTP no produce el estado vacío.
- Durante una actualización del mismo conjunto de filtros se conservan filas válidas anteriores; ante cambio de contexto no se mezclan resultados. Un 401/403 limpia filas y opciones.
- Opciones omitidas o inválidas se distinguen de una lista autorizada realmente vacía. La interfaz lo comunica como indisponibilidad de opciones; no inventa opciones ni recurre a una fuente fuera del alcance autorizado.
- El encabezado `.matrices-cycle-nav` queda en el flujo normal (`position: static`) para evitar que tape los indicadores al desplazarse.
- No se tocaron el color, tamaño ni ubicación aprobados de Excel/PDF, filtros compactos, ni los botones Consultar/Restablecer.

## Verificación ejecutada

| Verificación | Resultado |
|---|---|
| Suite Angular completa (`npm test`) | PASS — 111 archivos, 1.292 pruebas, 0 fallos |
| Suite focal P06 + regresiones de tabla/pestañas | PASS — 3 archivos, 72 pruebas, 0 fallos |
| `npm run build` | PASS — compilación final correcta; advertencias existentes de presupuesto CSS y CommonJS `exceljs` |
| `npm run lint` | PASS |
| `git diff --check` | PASS |
| Navegador real / captura visual de esta intervención | NO VERIFICADO; aunque el propietario autorizó lectura, la política persistente del navegador denegó acceso al origen `http://localhost:4200`. La imagen aportada por el propietario no es una captura posterior al cambio. |
| Integración Angular + API + Oracle del entorno activo | BLOQUEADA por la DLL local anterior; no se reinició el servicio, no se enviaron solicitudes adicionales y no se consultó ni alteró Oracle. |
| Quality Gate GitHub del SHA de entrega | Pendiente de ejecución tras el push; se registrará el enlace y resultado en el comentario de publicación. |

## Estado de aceptación

- `FRONTEND_REGRESSION=PASS`
- `API_SOURCE_ROUTE=VERIFIED`
- `RUNNING_API_BINARY=CURRENT_SOURCE_MISMATCH`
- `REAL_DATA_OPTIONS=NOT_VERIFIED`
- `BROWSER_VISUAL=NOT_VERIFIED`
- `QUALITY_GATE=PENDING`
`P06_UAT=OWNER_ACCEPTANCE_PENDING`

El cambio corrige la presentación excluyente de error/vacío y la superposición del encabezado. La disponibilidad de los selectores y la integración con datos reales solo podrá confirmarse cuando el API activo ejecute la compilación que contiene la ruta. No se declara UAT ni cierre P06.
