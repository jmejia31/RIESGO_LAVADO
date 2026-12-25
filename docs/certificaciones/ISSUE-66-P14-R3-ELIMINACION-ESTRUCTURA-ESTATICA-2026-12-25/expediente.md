# Issue #66 — P14-R3: eliminación de contratos estáticos residuales

- Fecha/hora local: 2026-12-25 17:26 -06:00 (America/Tegucigalpa)
- Autor: COD
- Orden: https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-8075066516
- Estado: implementación lista para publicación; Quality Gate del nuevo SHA pendiente; `P14_CLOSED=NO`.
- Rama: `desarrollo`.
- `BASE_SHA`: `5c303a8284c427d398fe1838d54b7dd0143cb769` (HEAD local, referencia `origin/desarrollo` y `git ls-remote` concordaban antes de publicar).
- `SOURCE_CODE_SHA` y `EVIDENCE_COMMIT_SHA`: se registran en el comentario final de la Issue tras el push/readback.

## Respaldo recuperable previo a documentación y publicación

Se verificó el bundle Git del historial completo y se generó un diff binario contra el HEAD que contiene el estado de trabajo rastreado existente antes de los cambios documentales de cierre.

- Bundle: `%TEMP%/RIESGO_LAVADO-P14-R3-pre-evidence-20261225/repo.bundle`.
- `git bundle verify`: PASS; contiene el historial y las referencias locales incluidas.
- SHA-256 bundle: `F7E7FAAACD3F2092FB41D3D0ABBB1671D5D0EEAF00EC1408F21C370F5CA50837`.
- Parche de trabajo: `%TEMP%/RIESGO_LAVADO-P14-R3-pre-evidence-20261225/tracked-working-tree.patch` (119208 bytes).
- SHA-256 parche: `53DF49D4148720871DF80413ACE37F9C2596CDA90298EC53F48AA9062E725011`.
- La recuperación consiste en clonar el bundle y aplicar el parche sobre `5c303a8284c427d398fe1838d54b7dd0143cb769`. Los no rastreados ajenos al alcance se dejaron intactos y fuera del stage.

## Hallazgos y corrección

La raíz de los residuos era que la biblioteca canónica aún exponía metadatos de bloque como si describieran la estructura del formulario; la paleta agrupaba por ese metadato y el alta de una familia sin versión fuente sembraba una sección institucional y dos campos. Además, la normalización reemplazaba una lista explícita de secciones vacía por una sección “Datos Generales”. Esos comportamientos podían volver a imponer estructura por omisión aunque el editor y las vistas ya leyeran JSON dinámico.

- Se quitaron `bloque`, `bloqueEtiqueta`, `bloqueInstitucional`, `grupoInstitucional` y la función de título institucional de la metadata consumida por el constructor/runtime. La selección de secciones y campos se conserva en el JSON explícito de la familia/versión.
- El borrador inicial de una familia sin versión publicada comienza sin secciones ni campos. Si sí hay versión publicada, el alta clona la versión fuente exacta elegida y valida su familia/estado.
- La normalización preserva `secciones: []` cuando aparece explícitamente; no crea una sección por defecto. El guardado de borrador puede aceptar esta condición; la validación de publicación sigue exigiendo estructura válida.
- Los fixtures de backend dejaron de construir seis secciones a partir de grupos canónicos. Ahora agrupan el fixture sintético en una sección propia y localizan campos por identidad canónica, sin convertir esa forma en un contrato de producto.
- El validador estático cubre en fuentes productivas predicados/rangos/listas/exports fijos, metadata de bloque en el builder, preservación de la definición vacía y rutas dinámicas exactas. También exige la cobertura física de estructuras variables.
- Se eliminaron 82 propiedades `bloque` redundantes del manifest. Permanecen identidades y semánticas canónicas reutilizables. `functionalBlock`/`bloqueNum` son datos de auditoría histórica consumidos únicamente por el auditor offline del libro de origen; no entran al registro de runtime ni definen secciones, campos, orden ni cantidad de formularios. El validador offline de Excel usa encabezados reales. La reconciliación histórica conocida se mantiene como evidencia del archivo histórico, no como requisito productivo.

## Exportaciones y proyección exacta

El exportador de producto `CrearExcelMatrizCompleta*`/`CrearPdfMatrizCompleta*`, el viejo servicio `InstitutionalProjectionService` y sus DTO/manifest de proyección fija ya no existían en `desarrollo` antes de este delta (ver antecesor `37aa01a0`, “refactor(matrices): remove fixed form export contracts”). Este cambio no los reintroduce. El servicio vigente entrega las secciones/campos de la versión persistida exacta y las rutas de Excel/PDF de matriz/consolidado usan el exportador dinámico por firma de esquema. El mapeador canónico enriquece solo los IDs que sí están declarados en el JSON consultado.

El Gate observado sobre el baseline `5c303a8` fue [51858709211](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/51858709211), `failure`: backend 1685 PASS/19 SKIP/0 FAIL; E2E 111 PASS/7 SKIP; Angular 1361 PASS/2 FAIL. Las dos fallas fueron expectativas heredadas de títulos/bloques por defecto en `campo-canonico-registry.spec.ts` y `matrices-riesgos.component.spec.ts`; las pruebas se cambiaron para comprobar metadata canónica sin agrupación estática, clon exacto y borrador vacío. En ese mismo Gate pasó la etapa de exportación física dinámica; la salida roja total correspondió a esas dos aserciones Angular. La corrección se valida por el nuevo Gate remoto, todavía pendiente en el momento de crear este expediente.

La cobertura de exportación ya existente prueba archivos físicos PDF/XLSX para definiciones variables de 10, 15, 25 y 150 campos; también cubre 1, 19 y 83 en escenarios de integración, versiones/familias históricas separadas, orden, etiquetas, filtros, valores tipados, nulos, cero y falsos, y formularios sin cálculos. Son datos de prueba, no cardinalidades del contrato. La suite/runner de CI (no el entorno local) verifica contenido persistido y exportado.

## Archivos en el alcance

- Backend/runtime: `CampoCanonicoRegistry.cs`, `matriz_riesgos_campos_canonicos_manifest.json`, comentario operativo en `MatricesRiesgosRepository.cs`.
- Backend pruebas: `CampoCanonicoRegistryTests.cs`, `InstitutionalProjectionOracleIntegrationTests.cs`.
- Angular constructor/modelos: `campo-canonico-registry.ts`, `form-builder.models.ts`, `form-builder-validator.util.ts`, inspector/paleta del builder y sus specs.
- Angular ciclo integral: `familia-detalle-modal.component.{ts,html,spec.ts}`, `matrices-riesgos.component.{ts,spec.ts}`, `matrices-riesgos-monitoreo-operativo.component.ts`, `excel-export.util.ts`.
- Guardrail: `tools/validate_dynamic_matrices_contract.js`.
- Evidencia y continuidad: este expediente, `INDEX.json`, `BITACORA_COLABORACION.md`, `docs/0.0 Documentación/ESTADO_COLABORACION.md` y su manifiesto SHA-256.

## Verificación y límites

- Respaldo: verificado; hashes arriba.
- HEAD remoto/local: iguales al baseline `5c303a8` al comenzar esta intervención.
- Revisión estática de fuentes y referencias directas: las rutas actuales no usan los exportadores fijos; no se encuentra predicado `EsContratoInstitucional82*`, selector fijo de seis secciones ni agrupación de bloques en la lógica del builder; `git diff --check` terminó sin errores (solo avisos informativos de normalización CRLF).
- Pruebas/build/instalaciones locales: NO ejecutados por instrucción.
- Gate del SHA publicado y lectura remota final: pendientes de GitHub Actions; el resultado exacto se añadirá al comentario final de la Issue #66.
- Oracle institucional: sin consultas ni escrituras; sin DDL/DML. `DNP_IHSS`, `main`, producción, datos y versiones históricas no se modificaron.
- Archivos locales no rastreados ajenos: preservados fuera del stage.
- Seguridad/aceptación: depende del Gate requerido. UAT visual/funcional corresponde a Javier; revisión independiente a CHAT. `P14_CLOSED=NO`; no se inicia P15, P16 ni P17.

## Resultado y continuación

Esta intervención prepara H10 para la verificación final de CI; no declara P14 completo ni cerrado. El comentario final de la Issue #66 registra `SOURCE_CODE_SHA`, `EVIDENCE_COMMIT_SHA`, el Gate del SHA efectivo, resultados exactos, límites y enlaces de evidencia después de la lectura remota.

## Auditoría final de código y trazabilidad

La revisión estática del código productivo del módulo se hizo después de las correcciones. No aparecen `EsContratoInstitucional82`, `EsContratoInstitucional82Acreditado`, `CAMPOS_CANONICOS_82`, iteraciones/rangos de 82, validaciones de cardinalidad 82/seis, agrupación del builder por bloque canónico ni los símbolos `CrearExcelMatrizCompleta`/`CrearPdfMatrizCompleta`. El exportador de matriz completa y el proyector fijo citados por la historia se retiraron antes de esta intervención en `37aa01a0`; no se encontraron en el árbol actual.

La ruta histórica `/evaluaciones/{id}/proyeccion-institucional` es un alias de compatibilidad que llama exactamente al servicio dinámico utilizado por `/proyeccion`; ambos cargan la definición enlazada a la evaluación. `DynamicCanonicalFieldProjectionService` recibe y resuelve únicamente los IDs canónicos declarados por esa definición; el resolver conserva la semántica de esos IDs y no genera secciones ni completa campos ausentes. Se mantiene por ese motivo.

`functionalBlock`/`bloqueNum` se conservan como metadata del contrato canónico para el auditor histórico `tools/AuditMatricesExcelVsProduction`; el registro frontend/backend de ejecución no los consume. El extractor `tools/export_excel_matrix.js` lee las cabeceras reales del libro histórico y no genera el PDF/XLSX del producto. Se distinguen explícitamente de los exports de producto dinámicos; no se presentan como prueba de exportación de runtime.

Las referencias `Bloque4` y `Bloque6` restantes pertenecen a los servicios de datos relacionales de mitigación y monitoreo. No seleccionan ni crean secciones del formulario. Se preservaron porque el alcance de esta corrección es la cardinalidad/estructura de formularios y no una reconstrucción de los contratos operativos ya aprobados.

El código de esta intervención quedó en `SOURCE_CODE_SHA=96593ea803e8d7be105f9bb75fd176a3407a670b`. La evidencia y bitácora se preparan para un push selectivo único; su SHA remoto y el Quality Gate de GitHub Actions se reportarán tras lectura del remoto. No se ejecutaron pruebas ni compilaciones locales. El cambio toca builder/registry/normalización y expectativas de esas pruebas; por eso el workflow remoto completo es necesario. La etapa previa de exportación física dinámica ya había pasado en el Gate `51858709211`; no se afirma un nuevo resultado hasta que corra el Gate del push.
