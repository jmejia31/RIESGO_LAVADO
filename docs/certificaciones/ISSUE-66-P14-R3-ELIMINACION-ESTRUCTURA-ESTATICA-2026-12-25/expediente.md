# Issue #66 — P14-R3: eliminación de contratos estáticos residuales

- Fecha de registro: 2026-12-25 15:00:33 -06:00
- Autor: COD
- Orden: https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-8075066516
- Estado: SOURCE_COMMITTED_GATE_PENDING; P14_NOT_CLOSED
- Rama: desarrollo
- BASE_SHA: b83ff93236b99203540e472fb9ded9ea657e9647
- SOURCE_CODE_SHA: 03c0bb1d619e06a3c4ae4d6aacd3d3644b312c08
- EVIDENCE_COMMIT_SHA: se registrará en el comentario final de la Issue tras la lectura remota del push.
- Quality Gate final: pendiente de GitHub Actions para el SHA publicado.

## Respaldo recuperable

Antes de modificar archivos se verificó el bundle Git del baseline con git bundle verify y se creó un snapshot del estado de trabajo: bundle de historia, diff binario contra HEAD y los siete archivos fuente nuevos del alcance P14-R3.

- Bundle: RIESGO_LAVADO-P14-R3-pre-8075066516-b83ff932.bundle
- SHA-256 del bundle: 3FB9330A9C3E3B5DA5AD1CD4FB86C651FC781E58FF87CFF708BDAAAE6D452279
- Snapshot de trabajo: RIESGO_LAVADO-P14-R3-working-a55ab223426b4e1d928d0ba366aa54ba.zip
- SHA-256 del snapshot ZIP: 8596674EFD231F47F6A9C66451FCBAB813F9CDF66900161799941140994BE78E
- El snapshot contiene el bundle, el parche binario de los cambios rastreados y los archivos fuente nuevos. Los artefactos no rastreados ajenos al alcance se conservaron sin cambios y fuera del stage.

## Causa raíz y corrección

La aplicación conservaba una ruta de proyección heredada que cargaba un catálogo completo fijo, junto con exportadores de matriz completa que validaban exactamente 82 campos. El contrato se propagaba a DTO, registro de campos, formularios, controladores/DI, pruebas, scripts y validaciones del workflow; por ello un formulario publicado con una estructura válida podía verse dinámico en captura y volver a una salida fija en proyección/exportación.

La corrección retira InstitutionalProjectionService, sus DTO heredados y las APIs CrearExcelMatrizCompleta* / CrearPdfMatrizCompleta*, además del selector EsContratoInstitucional82Acreditado, EsContratoInstitucional82, CAMPOS_CANONICOS_82, el contrato frontend y los validadores/manifest/exportador dedicados al esquema fijo. Se elimina la ruta de fallback en las interfaces de evaluación y se conectan las salidas PDF/XLSX a la proyección dinámica de evaluación.

La lectura dinámica conserva la relación histórica exacta EVA_ID → EVA_VERSION_ID → VER_ID → VER_JSON, valida el hash de la definición persistida y proyecta secciones, campos, etiquetas, orden, tipos, estados y valores desde esa versión. El exportador agrupa por familia, versión y firma de esquema; no combina como si fueran equivalentes versiones con estructuras distintas y falla cerrado si la proyección no coincide con la evaluación seleccionada.

Los metadatos canónicos siguen disponibles como una biblioteca reutilizable de identidades y semánticas de campo. El manifest contiene los 82 identificadores canónicos actualmente catalogados, pero no impone que una familia o versión los incluya ni limita cantidades, secciones o bloques. Cada formulario usa solamente los elementos presentes en su VER_JSON persistido. El mapeo canónico solo enriquece los IDs declarados en esa definición.

## Cobertura preparada para GitHub Actions

- Control de fuentes productivas para detectar el retorno de predicados/identificadores 82, rangos, conteos fijos, seis secciones o exportadores de matriz completa.
- Control de integración del constructor y detalle dinámicos; el detalle se enlaza con la proyección de la evaluación/version exacta y el repositorio verifica el VER_ID unido a EVA_VERSION_ID.
- Pruebas físicas de Excel y PDF para estructuras variables con 10, 15, 25 y 150 campos; otra matriz recorre 1, 19 y 83 campos. Son tamaños de escenarios de prueba, no límites del contrato.
- Prueba de familias/versiones históricas mezcladas, identidad y filtros, valores tipados/null/cero/false/fecha, orden y etiquetas; falta de proyección histórica y versión incorrecta fallan cerrado.
- Pruebas de caracteres XML, texto extenso, cancelación y temas institucionales.
- Ciclo persistido P13 en el runner XE de CI genera físicamente PDF/XLSX desde JSON de formulario sin cálculo y compara sus campos contra la propia definición guardada.
- Se conserva la prueba de consolidado para registros filtrados y evaluación de familia sin registros; el cambio no reemplaza ni relaja sus aserciones.

Estas son pruebas configuradas para CI, todavía no resultados. No se ejecutaron pruebas, compilaciones, instalaciones ni herramientas de base de datos localmente, conforme a la orden. El Gate base 51566679769 pertenece al baseline y no certifica este delta.

## Quality Gates y corrección de integridad P06

El Gate 51847716266, sobre el SHA bb4fada0b971007c453c3d64a5572776bf5f5fc0, terminó FAILURE en el preflight P06 con PACKAGE_HASH_MISMATCH. El control de auditoría npm quedó skipped por el bloqueo; build y suites no comenzaron.

Tras actualizar el digest global del paquete, el Gate 51848370318, sobre ccc0d23901bc115149baef58a2d3f5cf230b99b9, también terminó FAILURE en el preflight P06. El mensaje exacto fue PACKAGE_HASH_MISMATCH. La inspección identificó que la fila individual de backend/RL.API/Program.cs todavía declaraba 0db901f605f68dd2ab8014620b6fc6406adc91d5f565506141c87a2219b54237, pero el hash real es 71d4db461c12897c8c3c77992bb99f53a9e50ecb1ca818851b629a3e0d6b1f57. El digest global 0a9e2a83d0eb9a367e0803f741a0cf53b08ad1546e2914289ba75994f6d67b43 sí coincide al recalcularlo sobre las 13 rutas reales.

La corrección actualiza únicamente el checksum individual de Program.cs en tools/qa/P06_QA_PACKAGE_MANIFEST.json. Se mantienen sin cambios la lista de 13 rutas, los otros 12 hashes, las pruebas P06 y el digest global. La política fail-closed permanece activa. En el Gate 51848370318 npm audit completa, build, tests y E2E no comenzaron porque el runner detuvo el job en P06. No se reportan como aprobados.

## Alcance y límites

Los formatos 59×82 que permanecen en la reconciliación histórica del libro de origen y sus fixtures forenses describen ese artefacto histórico de auditoría; no se usan como esquema de formulario ni como ruta de exportación de producto. La evidencia del Gate distinguirá estos fixtures de los contratos productivos. Los endpoints especializados de mitigación/monitoreo y sus modelos operativos se conservan porque representan operaciones de dominio, no una cantidad requerida de campos del formulario.

No se ejecutó ni se escribe Oracle institucional; no se tocaron datos, DDL, versiones históricas, DNP_IHSS, main ni producción. La evidencia disponible para H10 es revisión de fuentes y pruebas preparadas; no se afirma todavía un resultado automatizado, físico o funcional hasta leer el Gate del SHA publicado. La aceptación visual/funcional final corresponde a Javier y la revisión independiente a CHAT. P14 no se declara cerrada y P15–P17 no se inician.

## Verificación ejecutada en esta intervención

- Respaldo: bundle verificado; snapshot ZIP creado y hash calculado.
- Continuidad: desarrollo local/remota sincronizadas en b83ff93236b99203540e472fb9ded9ea657e9647 antes del cambio.
- Auditoría estática de lectura: no quedaron referencias productivas a los nombres de contrato/exportador retirados; las rutas de reportes apuntan a los exportadores dinámicos y la consulta histórica conserva el VER_ID exacto.
- git diff --check: PASS; advertencias observadas únicamente sobre normalización CRLF de archivos modificados.
- Pruebas/build locales: no ejecutados por orden.
- Publicación y Quality Gate del SHA final: pendientes.

## Archivos del commit fuente

- `.github/workflows/quality-gates.yml`
- `backend/RL.API.Tests/Features/MatricesRiesgos/CampoCanonicoRegistryTests.cs`
- `backend/RL.API.Tests/Features/MatricesRiesgos/InstitutionalProjectionBatchServiceTests.cs`
- `backend/RL.API.Tests/Features/MatricesRiesgos/InstitutionalProjectionMapperTests.cs`
- `backend/RL.API.Tests/Features/MatricesRiesgos/InstitutionalProjectionOracleIntegrationTests.cs`
- `backend/RL.API.Tests/Features/MatricesRiesgos/InstitutionalProjectionTestData.cs`
- `backend/RL.API.Tests/Features/MatricesRiesgos/MatricesReportParityPhysicalExtractionTests.cs`
- `backend/RL.API.Tests/Features/MatricesRiesgos/MatricesRiesgosBatchExportTests.cs`
- `backend/RL.API.Tests/Features/MatricesRiesgos/MatricesRiesgosCanonicalMetadataTests.cs`
- `backend/RL.API.Tests/Features/MatricesRiesgos/MatricesRiesgosNewCodeCoverageP3P4Tests.cs`
- `backend/RL.API.Tests/Features/MatricesRiesgos/MatricesRiesgosP12DynamicExportTests.cs`
- `backend/RL.API.Tests/Features/MatricesRiesgos/MatricesRiesgosPhase11ReportExportTests.cs`
- `backend/RL.API.Tests/Features/MatricesRiesgos/MatrizRiesgosBlock2ForensicAuditTests.cs`
- `backend/RL.API.Tests/Features/MatricesRiesgos/MatrizRiesgosContract82FieldsTests.cs`
- `backend/RL.API.Tests/Infrastructure/Reporting/InstitutionalColorIndependenceTests.cs`
- `backend/RL.API/Features/MatricesRiesgos/Application/InstitutionalProjectionMapper.cs`
- `backend/RL.API/Features/MatricesRiesgos/Application/InstitutionalProjectionService.cs`
- `backend/RL.API/Features/MatricesRiesgos/Application/MatricesRiesgosReportExportService.cs`
- `backend/RL.API/Features/MatricesRiesgos/Contracts/InstitutionalProjectionDtos.cs`
- `backend/RL.API/Features/MatricesRiesgos/Contracts/matriz_riesgos_82_campos_manifest.json`
- `backend/RL.API/Features/MatricesRiesgos/Contracts/matriz_riesgos_campos_canonicos_manifest.json`
- `backend/RL.API/Features/MatricesRiesgos/Contracts/matriz_riesgos_catalogos_manifest.json`
- `backend/RL.API/Features/MatricesRiesgos/Domain/CampoCanonicoRegistry.cs`
- `backend/RL.API/Features/MatricesRiesgos/Domain/FormularioValidador.cs`
- `backend/RL.API/Program.cs`
- `backend/RL.API/RL.API.csproj`
- `frontend/rl-app/e2e/matrices-uat-integral.spec.ts`
- `frontend/rl-app/src/app/core/reporting/institutional-report.util.spec.ts`
- `frontend/rl-app/src/app/features/admin/matrices-riesgos/components/form-builder/form-builder.component.ts`
- `frontend/rl-app/src/app/features/admin/matrices-riesgos/components/form-builder/palette/form-builder-palette.component.spec.ts`
- `frontend/rl-app/src/app/features/admin/matrices-riesgos/models/campo-canonico-registry.spec.ts`
- `frontend/rl-app/src/app/features/admin/matrices-riesgos/models/campo-canonico-registry.ts`
- `frontend/rl-app/src/app/features/admin/matrices-riesgos/models/canonical-field-metadata.spec.ts`
- `frontend/rl-app/src/app/features/admin/matrices-riesgos/models/canonical-field-metadata.ts`
- `frontend/rl-app/src/app/features/admin/matrices-riesgos/models/form-builder.models.ts`
- `frontend/rl-app/src/app/features/admin/matrices-riesgos/models/institutional-formula-matrix-traceability.spec.ts`
- `frontend/rl-app/src/app/features/admin/matrices-riesgos/models/matriz-institucional.contract.spec.ts`
- `frontend/rl-app/src/app/features/admin/matrices-riesgos/models/matriz-institucional.contract.ts`
- `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/configuracion-calculo/configuracion-calculo.component.ts`
- `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.p13-modales-dinamicos.spec.ts`
- `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.spec.ts`
- `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.ts`
- `frontend/rl-app/src/app/features/admin/matrices-riesgos/utils/form-builder-validator.util.ts`
- `frontend/rl-app/src/app/features/admin/matrices-riesgos/utils/institutional-formula-label.util.ts`
- `tools/AuditMatricesExcelVsProduction/Program.cs`
- `tools/Block7OracleE2EHost/Program.cs`
- `tools/ReconcileMatricesBaseline/Program.cs`
- `tools/export_excel_matrix.js`
- `tools/export_excel_matrix_82.js`
- `tools/validate_block7_ui_contract.js`
- `tools/validate_contract_82_fields.js`
- `tools/validate_dynamic_matrices_contract.js`
- `tools/validate_matrices_catalogs.js`

## Punto de continuación

Publicar los commits selectivos en origin/desarrollo; leer desde GitHub el SHA efectivo y el resultado del Quality Gate, anotar el run y sus conteos en el comentario final de la Issue #66, sin repetir jobs aprobados salvo que un fallo nuevo demuestre impacto. Mantener P14 abierta para CHAT/Javier.
