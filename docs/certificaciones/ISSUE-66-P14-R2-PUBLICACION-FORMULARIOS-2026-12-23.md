# Issue #66 — P14-R2: publicación de formularios, GTIC y compilación Angular

**Autor:** COD
**Rama:** `desarrollo`
**Orden:** [P14-R2](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-8003568787)
**Estado actual:** `AWAITING_FINAL_SHA_QUALITY_GATE`; no declarar `READY_FOR_INDEPENDENT_REVIEW` ni P14 cerrado antes de verificar CI. `P14_CLOSED=NO`; `NEXT_POINT=NOT_AUTHORIZED`.

## Continuidad, respaldo y alcance

- `BASE_SHA=ce34d5f82ae1de3caafd8b01f9c374325b907ba8`, rama local y remota `desarrollo` al iniciar esta corrección. La rama estaba alineada y el Gate `51403573936` del `BASE_SHA` ya se encontraba en ejecución.
- Respaldo recuperable verificado: `database_custodia_local/Respaldos/Issue-66-Punto-14/issue66-p14-r2-cod-preflight-ce34d5f8.bundle`; SHA-256 `869B7C118CDBF90BBB7335E55A72712C4A7C932039774BF12BD18760867F1326`; `git bundle verify` confirmó que puede recuperarse.
- Se preservaron los archivos no rastreados ajenos y los cambios aprobados de P14-R1. No se tocó `main`, producción, `DNP_IHSS`, Oracle institucional ni datos de formularios.
- El respaldo se revalidó en esta continuación: `git bundle verify` PASS, historia completa, ref `desarrollo` en `ce34d5f82ae1de3caafd8b01f9c374325b907ba8`; SHA-256 idéntico al documentado arriba.

## H01 — causa y corrección de publicación

### Causa raíz verificada en código

En `MatricesRiesgosAppService.PublicarVersionFormularioAsync`, la secuencia es: reconciliar usos declarados → materializar runtime → validar el runtime efectivo → persistir el JSON efectivo al publicar. La primera corrección de ANTIG agregó la materialización para un formulario con fórmulas centrales, pero `VersionedCalculationRuntimeService.EnsureRuntimeCalculoForPublicationAsync` devolvía el JSON sin cambios si la raíz ya contenía cualquier objeto `runtimeCalculo`. Un objeto vacío o incompleto, por tanto, evitaba reconstruir los pines de función, parámetro y catálogo y llegaba a `ValidateForPublicationAsync`, que fallaba al leer el contrato gobernado.

Esto es un defecto real del código publicado en `201f27a00461908ec284a09e85e3e61ce3c02d66`, no una relajación de validación. El test original de ese commit cubría un JSON sin `runtimeCalculo`; no cubría el objeto presente pero incompleto. No se leyó la fila institucional MR_RH01 v2 ni se afirma que su payload exacto tuviera esa forma.

### Delta COD

Se quitó únicamente el retorno anticipado que aceptaba el objeto preexistente. Cuando hay vinculaciones de fórmula, el runtime se vuelve a construir desde las vinculaciones persistidas y sus dependencias publicadas; se conservan los chequeos de estado, hash, versiones fijadas y catálogos requeridos. La ruta existente entrega el JSON resultante al validador y repositorio. Si no existen vinculaciones de cálculo, el método conserva la definición sin fabricar un runtime, de modo que formularios válidos sin cálculos siguen pudiendo publicarse.

La regresión backend focal amplía el escenario de formulario de un solo bloque con fórmulas inherentes para cubrir tanto runtime ausente como runtime existente con mapas vacíos. En ambos casos el test comprueba materialización, validación y evaluación gobernada; además, el escenario sin cálculo conserva el JSON sin añadir runtime. El test asegura que la variante incompleta realmente incluye la propiedad bajo prueba.

**Evidencia de integración pendiente:** la UAT reportó el HTTP 400, pero no se inspeccionaron los datos institucionales ni un payload capturado de MR_RH01. La corrección cubre el bypass comprobado en el flujo de código; la publicación funcional de Javier sigue pendiente. No se declara UAT aprobada.

### Reproducción UAT pendiente y binario local

La prueba reciente de Javier volvió a mostrar el error. Lectura local de solo consulta encontró el listener TCP `5043` en PID `63144`, ejecutable `C:\Program Files\dotnet\dotnet.exe`, con `C:\RIESGO_LAVADO\backend\RL.API\bin\Debug\net10.0\RL.API.dll` cargada. La DLL tiene `LastWriteTime=2026-12-23 11:55:13 -06:00` y SHA-256 `12D42E7A585FC62F2525AA1747933E47B951E00288431BC22829A03B1898FA11`; es anterior al `BASE_SHA` y al delta COD. Esto demuestra que la API observada no está ejecutando la corrección actual. No se compiló/reinició ese servicio ni se enviaron solicitudes; Javier debe probar después con el binario del SHA que pase CI. El hallazgo no demuestra el estado del payload persistido de MR_RH01 v2, que permanece sin consultar.

## H02 — obligatoriedad GTIC

Se preserva lo incorporado por ANTIG en `201f27a00461908ec284a09e85e3e61ce3c02d66`: los IDs canónicos 17, 18 y 19 inician opcionales (`campo-canonico-registry.ts`), la casilla de Validaciones permite cambiar `obligatorio`, y la deserialización/serialización conserva valores explícitos `true` y `false`. La prueba round-trip frontend y las pruebas backend del validador cubren el valor opcional por defecto y la obligatoriedad configurada. No se modificó esta implementación en el residual.

El Gate `51403573936` detectó que el nuevo test de inspector no abría de forma idempotente el acordeón en su ciclo `[17,18,19]`: la primera pasada lo abría y la segunda llamada al helper de toggle lo cerraba, por lo que el selector DOM era `null`. La configuración inicial de la prueba y las aserciones no representaban un fallo de los campos ni del template. Se ajustó únicamente el setup del test para abrir «Validaciones» si está cerrada; no se cambió el componente ni se debilitó ninguna aserción.

## H03 — compilación Angular estricta

Se preserva la corrección ya publicada en `ce34d5f82ae1de3caafd8b01f9c374325b907ba8`: se comprueba explícitamente que el descriptor de campo existe antes de leer `campoCanonicoId`. No se desactivó ni relajó el modo estricto de TypeScript.

## Verificación y límites

- No se ejecutaron pruebas, builds, instalaciones, Docker, Oracle XE, SQL ni Playwright localmente; la orden exige validación automatizada en GitHub Actions.
- Gate previo [51403573936](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/51403573936) terminó `failure` en `BASE_SHA`, antes de incluir este delta: backend `1714 PASS / 19 SKIP / 0 FAIL`; frontend `114 archivos PASS, 1 FAIL` (`1366 PASS / 1 FAIL / 1367`), únicamente el setup GTIC descrito arriba; E2E `111 PASS`; auditoría npm completa `0 vulnerabilidades`. Por ello el Gate no valida la corrección nueva y se requiere una ejecución para el SHA actualizado.
- `git diff --check` fue ejecutado después del ajuste del setup y pasó; Git emitió únicamente avisos de normalización LF/CRLF.
- Gate del `BASE_SHA` no prueba el delta local y no se reejecutó. El Gate final se disparará con la única publicación del delta y se registrará en el handoff de Issue #66 junto con la lectura remota del SHA efectivo.
- El proceso API local fue inspeccionado sin enviar HTTP y se comprobó que la DLL cargada precede el delta. No se compiló ni reinició; por ello la UAT repetida con ese proceso no puede validar este código pendiente de CI.
- No se alteraron las validaciones del motor ni los estados publicados/históricos; el cambio opera en la preparación del borrador que se va a publicar.

## Trazabilidad final

| Campo | Resultado |
|---|---|
| `SOURCE_CODE_SHA` | Se anotará en el handoff final de Issue #66 para el commit publicado que contiene este delta. |
| `EVIDENCE_COMMIT_SHA` | `RECORDED_IN_FINAL_ISSUE_HANDOFF` (SHA exacto posterior al commit se informará en Issue #66). |
| Quality Gate de `BASE_SHA` | [51403573936](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/51403573936), `completed / failure`; un test GTIC fallido por setup no idempotente, no por el componente. npm audit: `0 vulnerabilidades`. |
| Gate del delta final | Pendiente de la ejecución automática correspondiente al SHA publicado; no se declarará PASS por el Gate base. |
| `SECURITY_SCAN` | En el Gate previo: auditoría npm completa `PASS`; escaneo integral del SHA final pendiente. |
| `GITHUB_REMOTE_VERIFIED` | Pendiente de push/readback del commit de esta intervención. |
| `P14_CLOSED` / `NEXT_POINT` | `NO` / `NOT_AUTHORIZED`. |
| `P15–P17` | No iniciados. |

## Hallazgo residual H01 — resolución del pin durable de catálogo

**Observación UAT (2026-12-23):** el mensaje pasó a identificar explícitamente que no encontraba `CAT_NIVEL_RIESGO`. El código de publicación lee los pins durables de la fórmula (`RCD_VERSION_ID`, `RCD_REVISION_ID`, `RCD_HASH`, `RCD_RUNTIME_HASH`), pero antes de esta corrección descartaba `RCD_REVISION_ID` y buscaba el catálogo solo mediante `ListarRevisionesCatalogoPersistidasAsync`, que devuelve candidatos activos/publicados vigentes. Un pin histórico exacto válido podía quedar fuera de esa lista aunque su revisión siguiera persistida y autorizada por la política de históricos. El mismo backend ya usa `ObtenerRevisionCatalogoPorIdAsync` al validar pins congelados de publicaciones.

**Corrección COD:** `VersionedCalculationRuntimeService` ahora resuelve una dependencia durable de catálogo por `VersionId + RevisionCatalogoId`, y compara código, versión, hash de revisión y runtime hash antes de fijar el snapshot. No sustituye el pin por la última revisión. Para referencias sin un pin durable se conserva la búsqueda vigente existente; una revisión ausente, divergente o explícitamente retirada continúa fallando de forma segura. No cambian contratos API, datos, Oracle, fórmulas ni reglas de cálculo.

**Regresión añadida:** `EnsureRuntimeCalculoForPublication_Block1OnlyFormWithInherentFormulas_MaterializesOrRepairsPinsPassesValidationAndEvaluates` ahora proporciona el pin exacto de `CAT_NIVEL_RIESGO` y deja vacía la lista de revisiones activas. Verifica que se consulta la revisión exacta y que la materialización no usa una revisión activa/latest como reemplazo. **No ejecutada localmente** por orden; la validación automatizada corresponde al Gate del SHA publicado.

**Límite de la evidencia:** no se consultó Oracle ni el estado actual de la revisión en el entorno de Javier. La captura demuestra el mensaje de validación, pero no distingue entre una revisión congelada accesible, una revisión ausente o una retirada explícita. Por tanto, esta corrección elimina el defecto de resolución cuando existe un pin durable elegible; si el error persiste con la API recompilada desde el SHA que apruebe CI, el estado de la revisión exacta requiere una consulta de solo lectura autorizada por Javier/DBA. No ejecutar el script de materialización P28 sin sus aprobaciones institucionales.

**API local observada:** al revisar la captura, `5043` estaba atendido por PID `62704`, `C:\Program Files\dotnet\dotnet.exe`, con `backend/RL.API/bin/Debug/net10.0/RL.API.dll` cargada, `LastWriteTime=2026-12-23 12:48:52 -06:00`, SHA-256 `B85C4F6760ABF0BB31A8494DD823A5FE827C4B73DAB1357FF01E35F8411BCF96`. PID `63144` había sido detenido previamente por petición de Javier. COD no envió solicitudes HTTP ni reconstruyó/reinició el servicio; la DLL observada precede este nuevo delta y debe reemplazarse después de que el SHA pase CI.

**Respaldo previo a este delta:** `%TEMP%/issue66-p14-r2-before-exact-catalog-02f7a22.bundle`, historial completo, ref `desarrollo` recuperable en `02f7a22e65690e5699d542182e1d633ef8c12d7f`; `git bundle verify` PASS; SHA-256 `BDCB07171C5FD781AD2218E62EEF70F5BEAD41D07B12F6E23C951CD7BA04490B`. Restauración: `git fetch <ruta-del-bundle> refs/heads/desarrollo` y recuperar la ref verificada `02f7a22e65690e5699d542182e1d633ef8c12d7f` en un checkout de recuperación separado.

**Continuidad de CI:** el Gate previo [51410232024](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/51410232024) terminó `SUCCESS` en el SHA `02f7a22e65690e5699d542182e1d633ef8c12d7f`; ese run no contiene esta corrección de pin exacto. La regresión focal de este residual queda pendiente del nuevo Gate. No se inició otra ejecución mientras el Gate anterior estaba activo.

### Estado de esta continuación

| Campo | Resultado |
|---|---|
| `SOURCE_CODE_SHA` | `41abf73221421cd562401b821c3e6ea6cdb181f6` (corrección de pin exacto; pendiente de incluir en la publicación consolidada de evidencia) |
| `EVIDENCE_COMMIT_SHA` | Pendiente del commit documental consolidado. |
| Gate del SHA `02f7a22e65690e5699d542182e1d633ef8c12d7f` | [51410232024](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/51410232024), `SUCCESS`; no cubre el residual posterior. |
| Gate del delta exacto | Pendiente de la ejecución automática al publicar el SHA final. |
| Pruebas locales | Ninguna; prohibidas por la orden. La prueba focal añadida espera CI. |
| Oracle / datos | Sin conexiones, lecturas, DDL o DML durante este residual. |
| `P14_CLOSED` / `NEXT_POINT` | `NO` / `NOT_AUTHORIZED`. |
| `P15–P17` | No iniciados. |
