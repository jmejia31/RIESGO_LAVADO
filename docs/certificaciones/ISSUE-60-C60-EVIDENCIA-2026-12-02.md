# Issue 60 Certificación focalizada de Matrices de Riesgos

COD, 2 de diciembre de 2026. Rama `desarrollo`. Base de la intervención `cec6a70352e9ae41e8dd295f3b2f89fc7c441cbe`. Código funcional `SOURCE_CODE_SHA=4c8b02afb1df9c2cfdf0a97e9ad9fbc5a83f3e9f`. El avance de evidencia para el escenario Oracle del Bloque 9 queda en el commit de esta actualización. La confirmación remota y el run exacto se registran en la [Issue 60](https://github.com/jmejia31/RIESGO_LAVADO/issues/60).

- [Matrices A y B en JSON](ISSUE-60-C60-MATRICES-2026-12-02.json). SHA-256 `927053101678769882e282080b42a60df9ab88d94defc586be79d25e89b59f8f`. Contienen las 82 identidades, las 34 fórmulas, dependencias, reglas, resultados y procedencia. Los valores publicados corresponden al caso sintético. Del workbook se publican conteos de coincidencias.
- [Expediente Word existente](../3.%20M%C3%B3dulo%20Matrices%20de%20Riesgos/Fase%208%20-%20Construccion%20frontend%20Angular/Evidencia_Funcional/Expediente_Issue_58_Constructor_Universal_82_Campos.docx). SHA-256 `4a4bc9a54e1d2894c467bda200306c75c1e03751a82f195efd2621493531dd8e`. Se verificó la conservación de los párrafos y tablas anteriores y la incorporación de 82 y 34 filas de datos. Word 2013 exportó 29 páginas a PDF y se revisó el render de todas ellas, incluidos los encabezados repetidos y la continuidad de las dos matrices.
- [CI base, job integral y log primario](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/46821291224/job/143255462029). SHA `5fcdbeee27d372729612e1a869af0be0c2d42b10`, `COMPLETED / SUCCESS`. En esta intervención se leyó el log de GitHub. En la base posterior de la #61, [run 46901059946](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/46901059946), GitHub también confirmó `SUCCESS`.

## Resultados y controles pendientes

| Control | Resultado comprobado y límite |
| --- | --- |
| C60-00 | `PASS` en sincronización inicial y fuente. Se usó la copia versionada del workbook en un checkout descartable con SHA-256 `5c3fc00864947afe1e34d3d6ffdfc6da008eaa3c8f1c6c764161014d5ef9a385`. El workbook del checkout de trabajo y los archivos ajenos quedaron fuera del stage. |
| C60-01 | `PASS` de trazabilidad estática 82/82, incluidos los encabezados A1:CD1. `PASS` de cálculo 2.006/2.006, 59/59 comparaciones para cada fórmula, y 34 destinos exactos. Cada fila indica por separado la cobertura integral pendiente. |
| C60-02 | `PASS` focal backend. El cálculo y la publicación rechazan declaraciones incompletas, FUS ausente y versión divergente, además de alias ambiguos y un destino institucional incompatible. El servicio de previsualización devuelve el nombre del maestro sintético asociado usando F10 sin expresión embebida. Queda pendiente la prueba específica de F10 central sobre todas las rutas de escritura con Oracle XE. |
| C60-03 | `PASS` focal en versión y hash fijados, catálogo sin pin rechazado y cálculo manual conservado. `NOT_EXECUTED` en el recorrido específico de publicación autorizada de función, parámetro y fórmula en una misma familia XE. El seed 315 conserva sus versiones DRAFT. |
| C60-04 | `PASS` focal en lectura de campos calculados y trazabilidad maestra. El proyector acredita GTIC desde área o tipo y los casos existentes de ausencia de controles. El campo 25 es `BLOCKED_CONTRACT`. La escala oficial de nivel/porcentaje y la prueba del cálculo F05/F06 no establecen cuál código liga el selector a un snapshot autorizado. |
| C60-05 | `PASS` focal para los tres tipos de control en la proyección 72–80. Los registros en posiciones 2 y 4 retienen su ordinal, 0% se distingue de vacío y los nombres de archivo permanecen con su control. El CI base acredita mitigación, monitoreo y aislamiento Área/UGR en sus casos. Pendiente comprobar la nueva proyección relacional hasta PDF/Excel en un mismo escenario con varios controles y observaciones. |
| C60-06 | El CI base acredita cinco pares PDF/Excel, publicación directa, Matriz Completa y cadena Oracle XE de los 2.006 resultados. El recorrido específico de seis bloques que combine todos los contratos nuevos en una única evaluación sigue `NOT_EXECUTED`. El Playwright local registra `net::ERR_NETWORK_ACCESS_DENIED` en el navegador administrado. Los casos reales requieren el runner XE descartable. |
| C60-07 | `PASS` estructural y visual para el expediente existente. Word 2013, 29 páginas en la exportación PDF. La revisión independiente y la aceptación del propietario siguen pendientes. |

## Evidencia primaria y reproducción

- `dotnet test backend/RL.API.Tests/RL.API.Tests.csproj -c Release --no-restore --filter 'FullyQualifiedName~VersionedCalculationRuntimeServiceTests|FullyQualifiedName~InstitutionalProjectionMapperTests'`. La reproducción registró fallos para declaraciones centrales sin uso, posición de controles, pin ausente y colisión de alias. La regresión posterior pasó **47/47**. Los fixtures de previsualización usan el ID sintético 22 y distinguen el nombre del maestro de su narrativa.
- `dotnet test backend/RL.API.Tests/bin/Release/net10.0/RL.API.Tests.dll` en checkout aislado. **1.399 PASS, 19 SKIP y 0 FAIL**. El fixture V2 se probó con los bytes LF validados por su SHA-256 contractual. Los 19 SKIP requieren Oracle XE. La prueba `IndependentOpenXmlFormulaOracle_MatchesBackendAcrossAllWorkbookPositions` comparó 2.006 valores y `InstitutionalFormulas_MatchExcelReferenceCaseThroughTheSingleEngine` comprobó un valor sintético por fórmula.
- `npm test -- --no-progress` con Node 24.18.0 y npm 11.16.0. Angular 108 archivos / 1.179 PASS, incluido el nuevo caso de cálculo protegido. `npm run lint` y `npm run build` PASS. El build conserva advertencias de presupuesto CSS y dependencias CommonJS.
- `dotnet build RIESGO_LAVADO.sln -c Release --no-restore` PASS. `validate_contract_82_fields.js` PASS con el workbook aislado. `validate_block7_ui_contract.js` PASS, 82 etiquetas. `validate_block9_mitigation_monitoring_contract.js` PASS, 12 comprobaciones. `validate_institutional_modal_standard.js` PASS, 31 modales.
- El log del CI base contiene `PDF_EXCEL_PAIRS_PASSED=5`, `BLOCK12_ORACLE_XE_FULL_MATRIX_UI_CALCULATIONS=2006/2006`, `BLOCK12_FORMULA_RESULTS=2006/2006`, `BLOCK12_FORMULA_FULL_CHAIN_ORACLE_XE=PASS`, `BLOCK9_PROJECTION_70_82=PASS`, `BLOCK9_MITIGATION_ORACLE_INTEGRATION=PASS`, `BLOCK9_AREA_UGR_ISOLATION=PASS`, `BLOCK9_EVIDENCE=PASS`, `BLOCK9_RBAC=PASS`, `BLOCK10_BATCH_82_PROJECTION=PASS`, `P0_DIRECT_PUBLICATION_ORACLE_E2E=PASS`, `P0_DELETE_REAL_ORACLE_XE=PASS` y `SECURITY_AUDIT=PASS_FULL_TREE`. Corresponden al SHA base con su propio alcance.
- El [primer gate de la intervención](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/46907906075/job/143555171593) observó en el Bloque 9 `1. 30%\n2. 50%` donde la aserción histórica esperaba números sin unidad. La prueba conserva las aserciones de los campos 70–82, RBAC y concurrencia. Ahora verifica el estado y porcentaje escalares de un único control y agrega el caso físico de primer control vacío, 0 % en la posición 2 y dos evidencias asociadas al primer control.
- El [segundo gate](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/46909968016/job/143562552302) alcanzó la comprobación de vacío, donde el host de Oracle XE omitió la propiedad nula por `NullValueHandling.Ignore`. La aserción ahora exige que exista la fila del control, que las dos propiedades vacías se omitan y que la efectividad del segundo se devuelva como cero numérico. La proyección debe conservar `2. 0%` y agrupar ambos archivos del primer control.
- Playwright local con red de loopback autorizada pasó **3/3** en observaciones Área/UGR, dos planes con tres actividades y roundtrip visual central a 1280/390. El intento integral bajo el sandbox registró 1 PASS, 15 SKIP y 87 FAIL, con `ERR_NETWORK_ACCESS_DENIED` observado. La repetición integral local fuera del sandbox quedó bloqueada al detectar otro API escuchando en 5043. El run integral del SHA nuevo se verifica en GitHub.

## Activación gobernada en un futuro entorno autorizado

El precheck debe identificar ambiente, roles, versiones activas y publicadas, hash de cada snapshot, FOV_ID exacto y diferencias VER_JSON/FUS. Si falta una dependencia, se conserva el borrador y se registra qué función, parámetro o catálogo falta. En Oracle XE descartable, se usa el flujo vigente con auditoría. El postcheck compara estado, IDs, hashes y todas las proyecciones del fixture. Una repetición debe reconocer los IDs exactos y la versión publicada, sin duplicar el registro. Para revertir se usa el ciclo de vida de versiones autorizado y se conserva el histórico. La intervención actual no habilita este procedimiento en el ambiente institucional.

## Comprobaciones reservadas al propietario

1. Confirmar por el contrato autorizado si el selector 25 utiliza `MR_EFECTIVIDAD_CONTROLES` o cuál es la vinculación oficial a la escala, nivel y porcentaje. Indicar el código y versión del snapshot autorizados.
2. Registrar la aceptación expresa del expediente después de la revisión independiente y de las pruebas sintéticas pendientes. La eliminación de formularios, la paridad del workbook y el render del expediente ya cuentan con evidencia.

## Reanudación focal de remanentes — 2026-12-02 10:52 -06:00

Esta comprobación se ejecutó sobre `desarrollo`, base local/remota `aa0f7c21de6b8b0cf74a8b51d95a935af632e39e`. No se modificó código, MP01 ni datos institucionales. La Issue #61 y sus archivos se preservaron.

| Remanente | Estado de esta intervención | Evidencia / límite |
| --- | --- | --- |
| Campo 25: catálogo y enlace a F05/F06 | `BLOCKED_CONTRACT` | La fuente canónica declara `CONTROL_EFFECTIVENESS` y códigos `0..5`; el manifiesto de campos 21/25/29, que comparten `t_efectividad`, define captura `1..5`. Los campos 26/27 se derivan mediante F05/F06 y snapshots de nivel/porcentaje; el runtime exige hashes y paridad de `CAT_EFECTIVIDAD_ESCALA`, `_NIVEL` y `_PORCENTAJE`. El seed físico solo registra `CAT_EFECTIVIDAD_CONTROL`, sin sembrar elementos. No hay una fuente versionada que demuestre que ese código físico, el catálogo canónico y los tres snapshots publicados sean la misma versión autorizada; por ello no se añadió un alias ni se fabricó un pin. |
| Códigos, nombres y ausencia de controles | `CONTRACT_DISCREPANCY_CONFIRMED` | La proyección define `Inexistente`/nivel 0/porcentaje 0 cuando no hay controles de ese tipo (`NO_CONTROLS_OF_TYPE`). Esto no es una opción de captura: el campo 25 admite 1..5 cuando existe control. También se observó que el normalizador reconoce `MR_EFECTIVIDAD_CONTROL` singular, mientras el handoff previo usa `MR_EFECTIVIDAD_CONTROLES` plural. Ninguno prueba identidad física ni autorización de snapshot. No se cambió ningún catálogo. |
| Publicación gobernada de funciones/parámetros/fórmulas en XE | `NOT_EXECUTED` | Docker no pudo iniciarse en el entorno local (acceso denegado al ejecutable). El puerto loopback 1521 respondió, pero no se estableció que el servicio/sesión existente fuera el XE descartable dedicado; no se usó ni se modificó. |
| Evaluación sintética única de seis bloques, con roundtrip y PDF/Excel | `NOT_EXECUTED` | Requiere fixture Oracle XE descartable y runner API/browser conectado. La suite aprobada previa cubre etapas y escenarios separados; no se contabiliza como este recorrido integrado. |
| Evidencia individual de 82 campos/34 fórmulas | `PARTIAL_REUSED_NOT_RECERTIFIED` | Se conserva el JSON histórico de trazabilidad y los resultados CI aprobados que figuran arriba. En esta reanudación solo se reprodujeron las pruebas focales disponibles; no se convierte la evidencia anterior en ejecución nueva. |

### Verificaciones ejecutadas en esta reanudación

- Backend focal `VersionedCalculationRuntimeServiceTests` + `InstitutionalProjectionMapperTests`: **47/47 PASS**.
- Suite Angular completa: **108 archivos / 1,182 PASS**. Prueba focal del normalizador: **16/16 PASS**.
- ESLint directo (`node node_modules/eslint/bin/eslint.js src e2e scripts`): **PASS**. Build Angular: **PASS**, con warnings de presupuesto SCSS/CommonJS ya conocidos.
- Validador contractual Bloque 9: **12/12 PASS**.
- Una corrida backend más amplia de 84 pruebas terminó **80 PASS / 4 FAIL**; las cuatro fallas `Block5WorkbookFormulaParityTests` no encontraron el workbook oficial en la raíz porque `Matrices de Riesgos.xlsx` ya está eliminado en el checkout. `validate_contract_82_fields.js` tuvo la misma precondición ausente. El archivo del cliente sin seguimiento y el borrado preexistente no se alteraron ni se sustituyeron.
- `ng lint` no es un target de este workspace; ESLint sí se ejecutó directamente y pasó. `npm` wrapper tampoco está disponible por ruta global rota; se usó el CLI local de Angular y el binario local de ESLint.
- No se ejecutaron E2E conectadas, SQL/DDL, pruebas de Oracle, publicación de configuración, ni exportaciones de la misma evaluación sintética.

**Dictamen de esta reanudación:** remanentes funcionales **NO COMPLETADOS**; `FIELD25=BLOCKED_CONTRACT`, `GOVERNED_PUBLICATION_XE=NOT_EXECUTED`, `SIX_BLOCK_SINGLE_EVALUATION=NOT_EXECUTED`. No se atribuye PASS a la publicación ni a la evaluación integral. No se modificó `main`, producción, Oracle institucional, MP01, fórmulas, catálogos ni Issue #61. Issue #60 sigue abierta.

## Corrección funcional P0 de catálogos y guardado de borradores — 2026-12-02 11:52 -06:00

**Base:** `892fe5bcefd061062f4bee868ce0de217aea2cca`, `desarrollo`, sincronizada con `origin/desarrollo` antes de editar. **SOURCE_CODE_SHA:** se registrará tras el commit funcional. **EVIDENCE_COMMIT_SHA:** se registrará en el comentario de cierre de la Issue después de publicar. El Excel de origen aportado por el propietario, en la carpeta de documentación del cliente, se verificó de solo lectura en copia descartable; SHA-256 `5c3fc00864947afe1e34d3d6ffdfc6da008eaa3c8f1c6c764161014d5ef9a385`. El archivo original no se modificó. La copia Excel estaba abierta por otra aplicación al repetir el chequeo y no se intentó cerrar ni sobrescribir.

### Cambios y resultados comprobados

- **P0-A catálogo:** se incorporó una lista de compatibilidad semántica común al inspector y al validador backend. Los campos canónicos 21, 25 y 29 rechazan `AREA`; solo aceptan códigos existentes del conjunto institucional `CONTROL_EFFECTIVENESS`. La validación también se aplica aunque el JSON manipulado incluya un snapshot físicamente existente. El inspector filtra las opciones incompatibles, conserva visible una asociación antigua incompatible como no seleccionable y muestra la dependencia pendiente; no crea ni asigna catálogos. Los campos 3/4 siguen usando AREA.
- **P0-B borradores:** Guardar valida la estructura, identidad, claves y sintaxis que sí se proporcionó, pero permite conservar dependencias de catálogo o fórmula central aún no configuradas. Publicar sigue ejecutando la validación completa. El frontend excluye del conjunto FUS toda fórmula central que no sea versión `ACTIVE` y `PUBLISHED`. Ante error de sincronización FUS, consulta la definición persistida; si coincide, conserva el borrador y muestra el fallo de sincronización sin publicar ni declarar éxito total.
- **Pruebas ejecutadas:** Angular completa `109 archivos / 1200 PASS / 0 FAIL`; suites focalizadas `5 archivos / 137 PASS`; .NET `FormularioValidadorTests=44/44 PASS`; pruebas de paridad del workbook y contrato 82 campos en checkout descartable `41/41 PASS`; ESLint (`src`) PASS; build Angular PASS; `git diff --check` PASS antes del stage. El build mantiene avisos preexistentes de presupuesto SCSS y dependencia CommonJS `exceljs`.
- La suite completa inicialmente tuvo dos fallos: un test esperaba el error FUS sin servir el JSON actualizado en el mock de recuperación, y otro agotó el timeout de 5 s durante la corrida completa. Se corrigió el fixture para simular la respuesta persistida real; la repetición focal pasó y la corrida integral posterior pasó `1200/1200`. No se aumentó el timeout ni se redujeron aserciones.

### Límites y estado de certificación

- `FIELD25_PHYSICAL_BINDING=BLOCKED_CONTRACT`: la semántica autorizada es `CONTROL_EFFECTIVENESS`, pero no se demostró todavía el vínculo físico exacto de campo 25 con snapshot publicado y versión/hash autorizados. No se inventó ni modificó catálogo.
- `GOVERNED_PUBLICATION_XE=NOT_EXECUTED_LOCAL`; `SIX_BLOCK_SINGLE_EVALUATION=NOT_EXECUTED`; no se usó Oracle institucional ni el servicio local no identificado. Deben ejecutarse en runner Oracle XE descartable con la configuración sintética autorizada. Las pruebas locales anteriores del workbook no sustituyen estos controles.
- `MP01_MODIFIED=NO`; `ORACLE_INSTITUTIONAL_MODIFIED=NO`; `PRODUCTION_MODIFIED=NO`; `MAIN_MODIFIED=NO`; `FORMULAS_MODIFIED=NO`; `CATALOGS_MODIFIED=NO`; `WORKBOOK_ORIGINAL_MODIFIED=NO`.
- `QUALITY_GATE_SHA=PENDING_COMMIT`; `QUALITY_GATE_RUN_ID=PENDING_PUSH`; `QUALITY_GATE_STATUS=PENDING_CI`. La aceptación independiente CHAT y la aceptación funcional del propietario permanecen pendientes.

- WORD_UPDATE=BLOCKED_FILE_IN_USE; WORD_RENDER_ALL_PAGES=NOT_EXECUTED_THIS_UPDATE. Word 2013 está instalado, pero el documento seguía bloqueado por un proceso existente; una instancia aislada no pudo guardar cambios y el hash permaneció idéntico al original. No se alteró el documento ni se cerró la sesión preexistente.

## CAT-01 a CAT-11 — biblioteca reutilizable y verificación aislada (COD, 2026-12-02 12:52 -06:00)

**Base local y remota verificada:** `b640e4b15eb9e58d8da5c933c335cfddf5219541`, rama `desarrollo`. Se preservaron la eliminación rastreada del workbook en la raíz y los archivos locales sin seguimiento.

### Cambios funcionales y regresiones frescas

- La compatibilidad canónica se distingue por significado: `MR_AREA_PRINCIPAL` solo es semánticamente compatible con campo 03; `MR_AREA_CONSOLIDADA` con campo 04; y `MR_EFECTIVIDAD_CONTROLES` con los campos 21/25/29. El código genérico `AREA` dejó de ser compatible con el campo 04 y permanece rechazado para 21/25/29. El campo 14 no se reinterpretó como catálogo de áreas responsables.
- Se retiró de `crearNuevaVersionDesdeDetalle` el snapshot estático `AREA` fabricado desde el manifiesto Angular. La nueva versión borrador conserva sección y campos semilla 03/14, sin insertar los 82 campos ni afirmar que un catálogo está aprobado. Informa que la vinculación de Área queda pendiente porque el servicio existente no expone versión ni aprobación.
- Angular focal: **55/55 PASS** en tres suites; ESLint focal de los cuatro archivos TypeScript modificados: **PASS**; build Angular: **PASS** con warnings existentes de presupuesto/CommonJS.
- Backend `FormularioValidadorTests`: **52/52 PASS**; subconjunto de compatibilidad canónica: **11/11 PASS**. `git diff --check`: **PASS**.
- En directorio temporal aislado, con copia de solo lectura del Excel del propietario: `Block5WorkbookFormulaParityTests=22/22 PASS`; `tools/validate_contract_82_fields.js=82/82 PASS`. La primera ejecución aislada del validador no incluyó dos archivos de apoyo y falló por `ENOENT`; se completó la copia aislada y la repetición final pasó. No se alteró ni se restauró el archivo borrado en el checkout activo.

### Reconciliación del workbook

El archivo `docs/0. Documentación del Cliente/Matrices de Riesgos.xlsx` se leyó sin modificarlo; SHA-256 `5c3fc00864947afe1e34d3d6ffdfc6da008eaa3c8f1c6c764161014d5ef9a385`, igual al hash contractual. La hoja `Listas` contiene tablas con conteos verificables `t_areas=22`, `t_tipos_riesgos=12`, `t_valores_frec_imp=5`, `t_regimenes=7`, `t_efectividad=6`, `t_resp_riesgo=4`, además de niveles, pesos y automatización. Frecuencia e impacto comparten la tabla de cinco valores. El workbook no acredita tablas separadas/versionadas para 35 áreas responsables ni una tabla de un elemento para área consolidada. La igualdad de valores de catálogo y sus códigos/IDs físicos autorizados tampoco se infiere solo de la hoja. No se publicaron valores de las listas ni copias del workbook.

### Estado honesto de microfases y dependencias

| Resultado | Estado de esta intervención | Evidencia/límite |
| --- | --- | --- |
| CAT-01/CAT-02 recuperación y conciliación | `PARTIAL` | Hash, hojas, tablas y conteos anteriores verificados; las 35 áreas responsables y el catálogo separado de área consolidada no se acreditan en el workbook aportado. |
| CAT-03 biblioteca versionada aprobada | `NOT_IMPLEMENTED` | Las tablas existentes `RL_MR_CATALOGOS` y `RL_MR_ELEMENTOS_CATALOGO` solo tienen estado activo; no tienen versiones, aprobación ni snapshots. No se interpretó `CAT_ACTIVO=1` como aprobación. |
| CAT-04 reutilización automática al crear versión/familia | `NOT_IMPLEMENTED` | El flujo no consume un endpoint de catálogos aprobados/versionados porque no existe ese contrato. Se evitó agregar snapshots estáticos o no aprobados. |
| CAT-05/CAT-06 asociación y rechazo incompatible | `SEMANTIC_VALIDATION_PASS; APPROVED_VERSION_BINDING_PENDING` | Compatibilidad frontend/backend probada para los códigos declarados y rechazo de incompatibles; identidad física, versión aprobada y pin no demostrados. Campo 25 permanece `BLOCKED_CONTRACT`. |
| CAT-07/CAT-08 borrador→aprobación→publicación y décimo catálogo | `NOT_IMPLEMENTED` | CRUD actual muta catálogos activos sin ciclo gobernado; no hay protocolo institucional de aprobación o roles específico que permita inferirlo con seguridad. |
| CAT-09 inmutabilidad histórica / clonación exacta | `NOT_RECERTIFIED` | No se modificó lógica de snapshots o clonación en este cambio; las pruebas de esta intervención no recorrieron estos escenarios. |
| CAT-10 runtime y paridad | `PARTIAL_INHERITED; NOT_RECERTIFIED` | Se reutilizan resultados previos documentados, pero esta intervención no ejecutó publicación de dependencias ni runtime Oracle XE. |
| CAT-11 navegador real + Oracle XE | `NOT_EXECUTED` | La intervención no obtuvo runner Oracle XE ni navegador conectado. No se usó el Oracle local no identificado ni Oracle institucional. |
| Publicación gobernada XE / evaluación única seis bloques | `NOT_EXECUTED` | Requiere el runner XE desechable; el gate de unit/build no se considerará sustituto. |
| Evidencia 82 campos/34 fórmulas | `82/82 CONTRACT VALIDATOR PASS; RUNTIME TRACEABILITY PARTIAL` | Se ejecutó el validador estructural; el recorrido de cada campo y fórmula en una evaluación de seis bloques no se ejecutó. |
| P0-A | `PASS_FOCAL` | Backend y Angular focales de compatibilidad canónica aprobados; no equivale a integración Oracle. |
| P0-B guardado/readback y FUS solo publicado | `PRESERVED; NOT_FULLY_RECERTIFIED_THIS_UPDATE` | Se preservó el cambio previamente publicado; la regresión actual no repitió la matriz completa P0-B. |

Archivos de código de esta reanudación: `backend/RL.API/Features/MatricesRiesgos/Domain/MatrizRiesgosCatalogoCanonico.cs`, `backend/RL.API.Tests/Features/MatricesRiesgos/FormularioValidadorTests.cs`, `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.ts`, su `.spec.ts`, y los dos archivos `matrices-riesgos-catalogos-canonicos.ts`/`.spec.ts`. No se modificaron tablas, seeds ni datos institucionales. MP01, Oracle institucional, main, producción y el Excel original permanecen sin modificación.

`FINAL_SHA=PENDING_PUBLICATION`; `QUALITY_GATE_SHA=PENDING_PUBLICATION`; `QUALITY_GATE_RUN_ID=PENDING`; `QUALITY_GATE_STATUS=PENDING_CI`. Issue #60 permanece abierta para revisión CHAT y aceptación del propietario. La continuación requiere diseñar e implementar el ciclo versionado de catálogos con roles/auditoría autorizados y ejecutar sus migraciones/pruebas en XE descartable; resolver por fuente autorizada los catálogos físicos pendientes y completar CAT-07 a CAT-11. Estos pendientes no invalidan las pruebas focales recién aprobadas.
