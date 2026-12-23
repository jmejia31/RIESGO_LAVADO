# Issue #66 — P14-R2: publicación de formularios, GTIC y compilación Angular

**Autor:** COD
**Rama:** `desarrollo`
**Orden:** [P14-R2](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-8003568787)
**Estado actual:** `AWAITING_FINAL_SHA_QUALITY_GATE`; no declarar `READY_FOR_INDEPENDENT_REVIEW` ni P14 cerrado antes de verificar CI y revisión independiente. `P14_CLOSED=NO`; `NEXT_POINT=NOT_AUTHORIZED`.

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

## Continuación — H09 JSON exacto y Código de Riesgo (2026-12-23 15:38 -06:00)

### Formulario sin estructuras estáticas

La causa de la regresión reportada fue el fallback histórico `esContratoInstitucional6Bloques`, añadido en `c1e27cc71f82c8bff0aa7740188439b0c179309e`. El flujo de evaluación podía seleccionar esa plantilla por reconocimiento institucional, aunque la familia/version elegida tuviera una definición JSON más pequeña. El cambio en `4682630dac5094fa2d463e1ecc5e351f9ce3081b` retiró ese selector y la ruta fija del flujo de crear/editar. `seccionesModal` toma `secciones` únicamente del JSON exacto de la versión seleccionada (y para una evaluación histórica, de la metodología/version ID coincidente); la plantilla recorre cada sección y campo declarados en ese JSON. Navegación, validación, conteo y respuestas persistibles usan ese mismo conjunto. Si el JSON tiene un bloque se renderiza ese bloque; si tiene seis se renderizan seis; otras cantidades se recorren sin completar ni insertar bloques.

El registro canónico de 82 campos permanece como metadatos para identificar campos institucionales. **No se usa como definición del formulario, fallback ni conjunto de obligatoriedad. No se exige el contrato completo de 82 campos ni seis bloques.** Si un campo no está en el JSON de la versión, no se añade por el registro canónico. Se agregaron casos de regresión para 19 campos/una sección, seis secciones declaradas, cantidad personalizada y aislamiento de versión histórica; son cobertura destinada al Gate, no pruebas que COD haya ejecutado localmente.

### Código de Riesgo

El campo canónico ID 2 tiene la clave `rieCodigo`, fuente institucional `RL_MR_RIESGOS.RIE_CODIGO` y modo `READ_ONLY`. El renderer reconocía los campos maestros IDs 8 y 9, pero no ID 2, por lo que presentaba el control vacío como campo ordinario. Ahora ID 2 se reconoce como maestro de riesgo de solo lectura y recibe el `rieCodigo` del riesgo cuyo ID está seleccionado. En una edición, el resumen previo solo sirve si su `evaRiesgoId` coincide con la selección. El valor no se duplica en las respuestas editables persistidas: la relación de evaluación al riesgo sigue siendo el identificador existente `evaRiesgoId`. Se añadieron regresiones del utilitario y del componente para campo sin selección, valor tras seleccionar y clasificación read-only.

### Gate de la base y resultado pendiente

No había ejecuciones activas de Quality Gates en `desarrollo` durante la lectura previa a publicación. El último Gate disponible del BASE_SHA, [51432790457](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/51432790457), había fallado antes de este delta en `VerifyCentralCatalogManagerAndVoluntaryReuseOnXeAsync`: el PUT de un borrador con una referencia de catálogo central devolvió `409 Conflict` donde el escenario esperaba `200 OK` (aserción en `CalculoConfiguracionPublicationOracleIntegrationTests.cs:3502`). El caso es parte del alcance de asociación sin mutar el catálogo; en este delta se corrigió la resolución del snapshot envolvente y se agregó su regresión. Las auditorías `npm audit` completa y de producción terminaron con cero vulnerabilidades. Este resultado del BASE_SHA no se atribuye al SHA de esta continuación. Pruebas, compilaciones y verificaciones automatizadas del `SOURCE_CODE_SHA=4682630dac5094fa2d463e1ecc5e351f9ce3081b` permanecen pendientes de GitHub Actions.

### Estado y límites

`SOURCE_CODE_SHA=4682630dac5094fa2d463e1ecc5e351f9ce3081b`. Bundle de recuperación `%TEMP%/issue66-p14-r2-baseline-eb71ebdb9adbe0d2376b4904.bundle` verificado, SHA-256 `7540C13C8F69002CADB509EA15BD8407CDFFF69B02D5BF2CF70E5B39FFCA9399`. Patch de recuperación del checkout anterior al commit verificado con `git apply --reverse --check`, SHA-256 `3A45F5F43774E5CB01DF1CBD17987C4AC391563384EFD0E1E8E2B77006C3B720`. No se hicieron pruebas locales ni operaciones HTTP/Oracle; no se cambiaron datos institucionales, DNP_IHSS, formularios históricos, `main` o producción. `P14_CLOSED=NO`; UAT Javier y revisión CHAT pendientes; P15–P17 no iniciados; `NEXT_POINT=NOT_AUTHORIZED`.

## Continuación final COD — H08/H09 y Código de Riesgo automático (2026-12-23 15:30 -06:00)

Esta actualización complementa las órdenes acumulativas [P14-R2 principal](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-8003568787), [H04–H06](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-8005636861), [H07](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-8006410545) y [H08/H09](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-8008048037). No reabre decisiones previamente aprobadas ni declara UAT/Gate certificados.

### Base y recuperación

- `BASE_SHA=eb71ebdb9adbe0d2376b490419e753151a7cf6f9`, rama local `desarrollo`; `git ls-remote origin refs/heads/desarrollo` devolvió el mismo SHA antes de editar. ANTIG no tenía cambios remotos posteriores en el punto de inicio.
- Bundle completo del HEAD en `%TEMP%/issue66-p14-r2-baseline-eb71ebdb9adbe0d2376b4904.bundle`: `git bundle verify=PASS`, incluye historia completa y ref `desarrollo`; SHA-256 `7540C13C8F69002CADB509EA15BD8407CDFFF69B02D5BF2CF70E5B39FFCA9399`.
- Respaldo adicional del checkout con cambios locales previos al commit en `%TEMP%/issue66-p14-r2-worktree-eb71ebdb-before-commit.patch`: `git apply --reverse --check=PASS`; SHA-256 `3A45F5F43774E5CB01DF1CBD17987C4AC391563384EFD0E1E8E2B77006C3B720`. Los elementos no rastreados ajenos permanecieron intactos y fuera del stage.

### H08 — código y versión de regla legacy

`ResolverReglaVersionFormularioAsync` consulta la definición exacta y sus usos de fórmula persistidos. Si hay vinculaciones gobernadas, la clasificación es `Gobernado` y no exige además `reglaCalculo.codigo/version` legacy. Una definición clasificada como `SinCalculo` tampoco requiere esa referencia. La ruta legacy conserva su resolución y las declaraciones incompletas/inconsistentes continúan fallando de forma cerrada. Esto evita exigir dos contratos de cálculo incompatibles al mismo formulario y no fabrica metadatos ni altera versiones publicadas.

La regresión de `DynamicEvaluationWithoutCalculationTests` afirma que una fórmula central con bindings queda `Gobernado`, mientras la misma definición sin bindings no se acepta como gobernada. Es prueba añadida para CI; no ejecutada localmente. La vinculación y publicación del formulario real MR_RH01 v2 no se inspeccionó en Oracle institucional.

### H09 — secciones dinámicas y eliminación del requisito 82/seis bloques

**Causa raíz:** el commit `c1e27cc71f82c8bff0aa7740188439b0c179309e` añadió `esContratoInstitucional6Bloques` y un fallback que elegía el flujo de seis bloques según el código/campos del contrato institucional. Ese predicado tenía precedencia sobre las secciones JSON y explicaba que un formulario MR_RH01 v2 configurado con B1 presentara B1–B6. No fue causado por el conteo de campos almacenados ni se demuestra una modificación a los datos de MR_RH01.

**Corrección:** se retiraron la detección por familia/campos, el agrupamiento por bloques canónicos y sus rutas de navegación del formulario activo. Crear y editar usan `seccionesModal()` derivada de `verJson` de la familia/versión exacta; la pestaña actual, campos, validación y acciones anterior/siguiente usan esa misma colección. La proyección de controles/mitigación aparece solo cuando la sección JSON declara esos tipos. Una sección definida muestra una sección; seis aparecen únicamente si el JSON de esa versión define seis; un número personalizado se trata de igual forma. El registro canónico sigue describiendo metadatos de campos disponibles y **no es una plantilla ni una exigencia de 82 campos**.

Las pruebas frontend actualizadas cubren 19 campos en una sección, seis secciones personalizadas definidas por JSON, cantidad variable, datos históricos y aislamiento de familia/versión. Las aserciones no consideran que estas pruebas estén ejecutadas hasta que GitHub Actions publique resultados para el SHA fuente.

### Campo «Código de Riesgo»

El registro canónico ya define ID 2 como `READ_ONLY`, clave actual `rieCodigo` y fuente `RL_MR_RIESGOS.RIE_CODIGO`. El renderer dinámico reconocía como valores maestros solo ID 8 (nombre) e ID 9 (descripción); el ID 2 pasaba como campo normal y no tenía respuesta proyectada. Se añadió el ID 2 a la resolución de campos maestros, se normaliza como texto de solo lectura y `valorRespuesta` obtiene el `rieCodigo` del `RIE_ID` seleccionado. Para evaluaciones existentes, el resumen sirve de respaldo solo cuando su `evaRiesgoId` coincide con el riesgo seleccionado. El serializador de respuestas reutilizado excluye los campos maestros, por lo que el identificador relacional sigue siendo `evaRiesgoId` y no se duplica un código manipulable dentro de `evaDataJson`.

La regresión del componente comprueba ausencia de código antes de elegir riesgo, carga de `R-005` tras seleccionar el registro sintético y validez del campo requerido para guardado. El test del renderer verifica ID 2, modo de solo lectura y exclusión de la serialización. Son pruebas pendientes de CI.

### H04–H07 — protección de referencia central preservada

El unwrap de snapshot ahora requiere coincidencia de código, nombre y elementos entre envelope y contenido fuente. Un nombre de envelope alterado no se reconoce como referencia intacta al catálogo central. La prueba sintética verifica la identidad exacta y rechaza equivalencia cuando cambia ese nombre; no se accedió ni modificó Oracle institucional. Las demás correcciones de runtime, dependencias, pins, estados y el manejo de catálogo descritas en las secciones anteriores permanecen en el cambio consolidado.

### Archivos funcionales del commit fuente

- Backend: `CatalogLibraryMerger.cs`, `CatalogoSnapshotBiblioteca.cs`, `MatricesRiesgosRepository.cs`.
- Pruebas backend para CI: `CatalogoSnapshotBibliotecaTests.cs`, `DynamicEvaluationWithoutCalculationTests.cs`.
- Frontend: `matrices-riesgos.component.ts`, `matrices-riesgos.component.html`, `dynamic-form-renderer.util.ts`.
- Pruebas frontend para CI: `matrices-riesgos.component.spec.ts`, `matrices-riesgos.component.p13-modales-dinamicos.spec.ts`, `dynamic-form-renderer.util.spec.ts`.
- `SOURCE_CODE_SHA=4682630dac5094fa2d463e1ecc5e351f9ce3081b` (commit local creado; push pendiente al momento de redactar esta sección).

### Validación y estado

- No se ejecutaron pruebas, build, instalación, lint, Docker, Oracle XE, HTTP o Playwright localmente, según la restricción vigente. Las regresiones afectadas y controles obligatorios esperan GitHub Actions.
- `git -c core.whitespace=cr-at-eol diff --check` pasó; Git mostró avisos de normalización LF/CRLF. El escaneo estático de `esContratoInstitucional6Bloques`, `bloqueEvaluacionActual`, `bloquesEvaluacion`, `camposDeBloqueActual`, `seccionesDelBloqueActual` y métodos de navegación por bloque no encontró coincidencias en el componente/plantilla de evaluaciones.
- `main`, producción, DNP_IHSS y Oracle institucional no fueron modificados. No se crearon ni publicaron datos o recursos institucionales.
- `EVIDENCE_COMMIT_SHA`, verificación remota de la documentación y resultado del Gate se completarán con la publicación/readback. `JAVIER_UAT=PENDING`; `CHAT_INDEPENDENT_REVIEW=PENDING`; `P14_CLOSED=NO`; `P15–P17=NOT_STARTED`; `NEXT_POINT=NOT_AUTHORIZED`.

## Continuación acumulativa COD — H04–H07 (2026-12-23 14:04 -06:00)

Esta sección complementa las órdenes [P14-R2 principal](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-8003568787), [H04–H06](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-8005636861) y [H07](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-8006410545). No reemplaza ni reinterpreta los antecedentes anteriores.

### Preparación y respaldo de esta continuación

- `BASE_SHA=bd0cebb1bda6c81a2b925e84691fb63c76c29e95`; `desarrollo` local y `origin/desarrollo` se verificaron iguales antes de esta edición. No se detectó un commit concurrente que debiera integrarse.
- Respaldo completo y recuperable: `%TEMP%/issue66-p14-r2-before-h04-h06-bd0cebb1.bundle`; `git bundle verify` confirmó historia completa y `refs/heads/desarrollo` en el `BASE_SHA`; SHA-256 `4F64F92722D22E9923DC8292E97294755DFE385280612D3C6BFDE7DEEE063EF6`. Restauración en checkout de recuperación: importar la ref `refs/heads/desarrollo` del bundle con `git fetch <ruta-del-bundle> refs/heads/desarrollo`, comprobar que apunta al `BASE_SHA` y crear un checkout separado desde esa ref. El respaldo no contiene los archivos no rastreados ajenos, que permanecen sin modificar y fuera del stage.
- Gate heredado [51416532654](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/51416532654) se reportó verde para el `BASE_SHA`; no cubre este delta. No se accedió ni se escribió Oracle institucional.

### H04 — incorporación de recursos centrales sin escritura de su fuente

**Causa:** la biblioteca proyectaba identidad, elementos activos y hash, pero no entregaba el snapshot íntegro que se necesita para una referencia exacta. Al incorporar el recurso, el constructor reconstruía una forma reducida y filtraba elementos inactivos/atributos del snapshot. El guardado del borrador podía entonces comparar esa referencia incompleta con la revisión central y clasificarla como una edición del catálogo.

**Corrección:** `CatalogoMatricesDto.Snapshot` se emite únicamente en la respuesta de biblioteca; `CatalogoRepository.ListarBibliotecaAprobadaAsync` lo clona desde la revisión persistida después de verificar identidad, versión/hash y contenido. El constructor conserva el snapshot y sus elementos íntegros, anota la identidad de origen ya verificada y bloquea edición/reordenamiento de esa referencia. Quitarla ahora desvincula la referencia solamente del borrador, no envía `CatalogosRetirar` ni solicita baja de la fuente global. El repositorio de formularios existente compara la referencia con la revisión persistida y no escribe una revisión cuando son equivalentes; las validaciones de asociación, integridad y usos continúan vigentes.

**Regresión añadida para CI:** el escenario de integración con Oracle XE incorpora una revisión central mediante el PUT real del borrador y comprueba que sobrevivan los elementos y metadatos; compara snapshot CLOB, hash y cantidad de revisiones centrales antes/después. Las pruebas Angular verifican preservación de atributos desconocidos y elementos inactivos, bloqueo de mutación y desvinculación local sin llamadas de baja. No se ejecutaron localmente.

### H05 — usos y dependencias

Los pins de publicaciones de cálculo permanecen en el registro versionado `RL_MR_CALC_PUBLICACION_DEPS`; la consulta existente de usos de recursos (`ListarRecursoUsagesAsync`) los presenta por publicación/revisión. El runtime existente vuelve a recorrer vinculaciones y dependencias publicadas directas/transitivas y materializa `runtimeCalculo` con los pins exactos; el consumidor no debe volver a registrar manualmente una dependencia ya declarada por el recurso. La verificación XE añadida compara para la identidad y revisión sintéticas el número de usos devueltos con los pins `RCD` persistidos. No se alteraron la fórmula, el motor ni publicaciones institucionales.

**Límite:** la evidencia del propietario identifica RCP_ID 15 y 27 y otros IDs físicos; COD no consultó Oracle institucional y no verificó la correspondencia de esos IDs con códigos concretos de fórmula. Esa asignación queda `NO VERIFICADA`; no se infiere a partir de fixtures XE.

### H06 — runtime, pines exactos y compilación estricta

Se preserva el materializador de runtime ya incorporado: recompone un runtime ausente o incompleto a partir de vinculaciones persistidas y de la clausura de dependencias; persiste la definición efectiva durante publicación. Un formulario válido sin cálculos conserva una definición sin un runtime artificial. Los pines identifican versiones/revisiones exactas y las validaciones permanecen fail-closed ante faltantes o hashes divergentes. También se conserva la guarda explícita que resuelve TS18048 sin desactivar `strict`.

Las regresiones existentes cubren runtime ausente/incompleto, formulario sin cálculo y bindings/dependencias fijados; la integración XE añadida vuelve a materializar runtime desde pines durables y verifica hashes. Estas pruebas quedan pendientes de la ejecución CI del delta. GTIC y TS18048 son correcciones previas preservadas, no cambios reimplementados en esta continuación.

### H07 — estado de catálogo y elegibilidad según cada contrato

**Evidencia primaria versionada revisada:** `database/19_matrices_riesgos/transicion/68_ddl_catalogos_gobernanza_propuesta.sql` define estados de catálogo `DRAFT`, `IN_REVIEW`, `APPROVED`, `REJECTED`, `RETIRED` y `LEGACY_REVIEW`; no define `PUBLISHED` para catálogos. El repositorio de cálculo, en cambio, usa `PUBLISHED` para publicaciones de fórmulas/funciones/parámetros. Por tanto, trasladar el nombre `PUBLISHED` al catálogo sería incompatible con el CHECK y el ciclo real de ese recurso.

**Evidencia Oracle reportada por el propietario, no consultada por COD:** el comentario H07 informa 15 catálogos activos en `LEGACY_REVIEW`, con revisiones/hash y dependencias; incluye CAT_NIVEL_RIESGO (ID 40, versión 1, revisión 18) y referencias RCD en publicaciones 15 y 27. La lectura del código demuestra la semántica de estado, no confirma esas filas remotas. La correlación de RCP_ID 15/27 con un código de fórmula concreto queda `NO VERIFICADA`.

**Contrato observado:** la biblioteca de formularios proyecta catálogos activos `APPROVED` y `LEGACY_REVIEW` con su estado real, identidad y revisión íntegra. El guardado y protección de asociaciones de formularios admite esas dos categorías. Una publicación de cálculo nueva, sin embargo, exige que una nueva dependencia de catálogo sea `APPROVED`. Una publicación de cálculo ya existente puede leer la revisión exacta durable fijada por ID/revisión/hash/runtime hash, incluso cuando su catálogo pasó a `LEGACY_REVIEW`; ese estado no autoriza sustituir el pin por “latest”. `LEGACY_REVIEW` significa disponible para consulta y asociaciones compatibles/históricas, no que la definición central deba reescribirse a `PUBLISHED`.

La regresión sintética XE cambia temporalmente una fila del fixture de `APPROVED` a `LEGACY_REVIEW`, dentro del entorno desechable de CI, y la restaura en `finally`; verifica biblioteca/estado/snapshot, lectura del pin exacto, conteos de uso, exclusión del catálogo de candidatos para dependencias nuevas y rechazo HTTP 400 de una fórmula nueva que intenta fijarlo. No altera Oracle institucional ni usa los IDs de la evidencia institucional.

**Procedimiento gobernado si el propietario necesita una nueva dependencia de cálculo:** crear una versión candidata mediante el endpoint existente de versionado desde la fila elegible, completar y enviar la candidata por el flujo `DRAFT → IN_REVIEW → APPROVED`; la aprobación institucional activa la nueva versión y retira lógicamente la anterior conforme a la política ya implementada. Ese flujo crea/autoriza una versión, no corrige el hash ni cambia en sitio una revisión histórica. No fue ejecutado. La orden actual prohíbe modificar los datos institucionales; iniciar tal operación requiere autorización expresa del propietario y operación institucional autorizada. No se solicita ni se propone un `UPDATE` manual de estado.

### Inventario de cambios de esta continuación

- Backend: `CatalogoMatricesDtos.cs`, `CatalogoRepository.cs`.
- Frontend: `catalogo.models.ts`, `form-builder.component.ts`, `form-builder.component.html`.
- Regresiones CI añadidas/actualizadas: `form-builder-catalog-management.spec.ts`, `form-builder.catalog-source-of-truth.spec.ts`, `configuracion-calculo.component.spec.ts`, `CalculoConfiguracionPublicationOracleIntegrationTests.cs`.
- H01–H03 se mantienen según las secciones previas; no se revirtieron ni se volvieron a implementar.
- El ajuste de biblioteca es aditivo para la respuesta de lectura (`snapshot` omitido cuando no está disponible). No modifica las rutas de formulario ni requiere DDL. No cambia contratos del motor ni modelos de persistencia Oracle.

### Validación, límites y estado

- No se ejecutaron pruebas, compilación, instalación, Docker, Oracle XE ni Playwright localmente, conforme a la orden. El código de pruebas agregadas es evidencia de cobertura prevista, no resultado de ejecución. `git diff --check` es la única comprobación local del delta y pasó; CI debe ejecutar las pruebas impactadas y el Quality Gate obligatorio en el SHA final.
- H01–H07: implementación/cobertura incorporadas a la rama de trabajo; `CI= PENDING`. No afirmar PASS de una prueba que aún no corrió. El estado institucional de cada ID/revisión referido por el propietario y su correspondencia con publicaciones de fórmula permanecen `NO VERIFICADOS` por COD.
- No se tocaron datos Oracle institucionales, DNP_IHSS, formularios históricos, `main` ni producción. No se cambiaron estados, hashes o revisiones de recursos centrales.
- `P14_CLOSED=NO`; `P15/P16/P17=NOT_STARTED`; `NEXT_POINT=NOT_AUTHORIZED`. La aceptación funcional y visual corresponde a Javier; la revisión independiente, a CHAT. Si la UAT requiere crear nuevas dependencias de cálculo sobre una fila `LEGACY_REVIEW`, se necesita aprobación expresa para el flujo gobernado de una nueva versión, antes de cualquier operación institucional.
- Trazabilidad de esta continuación: `BASE_SHA=bd0cebb1bda6c81a2b925e84691fb63c76c29e95`; `SOURCE_CODE_SHA=980bb5908c2f54ddf0202c180cdfd828d6e5c6ce`; `EVIDENCE_COMMIT_SHA=8e88b06904fdad6320655c729e3198b3c728965d` (commit que incorpora el expediente sustantivo); `GITHUB_REMOTE_VERIFIED=PENDING_PUSH_READBACK`; Gate del SHA final `PENDING`.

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
