# Issue #66 — P14-R3: eliminación de contratos estáticos residuales

- Fecha/hora local: 2026-12-25 17:26 -06:00 (America/Tegucigalpa)
- Autor: COD
- Orden: https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-8075066516
- Estado: Gate verde del SHA publicado `ee70b341c703511ded3c6deb47eeb8a6cd59a8f8`; H10 resuelto para revisión final; `P14_CLOSED=NO`.
- Rama: `desarrollo`.
- `BASE_SHA`: `5c303a8284c427d398fe1838d54b7dd0143cb769` (HEAD local, referencia `origin/desarrollo` y `git ls-remote` concordaban antes de publicar).
- `SOURCE_CODE_SHA`: `7b5815a6cea44c88a6781763685f19e32f8b4c50` (corrección focal del fixture Block 10; el código de producto permanece en `34e97ec11722446a6144ed20b4a52c41f4aae3ca`). El `EVIDENCE_COMMIT_SHA` se registra en el índice al publicar el expediente actualizado.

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

El primer commit fuente fue `96593ea803e8d7be105f9bb75fd176a3407a670b`; la referencia del fixture backend se corrigió en `4f2097d1d2b6a9e093f21d0cb33ca11edcedb88b`. En el segundo Gate se descubrió una expectativa distinta que también seguía usando la propiedad retirada `grupo.institucional`; el spec ahora verifica agrupación por categorías actuales y cobertura completa de controles canónicos y genéricos. La última corrección de prueba está en `SOURCE_CODE_SHA=34e97ec11722446a6144ed20b4a52c41f4aae3ca`. No se alteró el runtime/exportador ni se debilitaron pruebas funcionales, matemáticas o de seguridad. No se ejecutaron pruebas ni compilaciones locales.

## Seguimiento de Quality Gate

- Primer Gate del push: [51866030739](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/51866030739), resultado `FAILURE`. Clasificación de alcance/controles: PASS. El job principal falló en el build backend con un único error de compilación de prueba, CS0103; los analizadores alcanzaron el paso, pero suites posteriores no se ejecutaron en ese run. Los avisos existentes del analizador no fueron el error fatal.
- Corrección: solo la llamada de fixture en `CampoCanonicoRegistryTests.cs`; se mantienen intactas las aserciones de publicación, fuente vinculada, campos protegidos y fórmulas. No se cambiaron implementaciones de runtime ni pruebas matemáticas/seguridad.
- Segundo Gate: [51866791984](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/51866791984), `FAILURE` en la cobertura frontend. El build Release pasó; backend: 1685 PASS, 19 SKIP, 0 FAIL; E2E: 111 PASS, 7 SKIP; auditorías npm: cero vulnerabilidades; la certificación física PDF/Excel pasó. Angular reportó TS2339 dos veces en `form-builder-palette.component.spec.ts` (líneas 271/280 del checkout de CI): el test consultaba `grupo.institucional`, propiedad que el modelo de grupos ya no expone desde la eliminación del agrupamiento fijo. El error fue de compilación de la prueba, no del componente/runtime.
- Corrección: solo el spec de la paleta. La aserción ahora comprueba claves de categoría, membresía de cada control en su categoría, presencia única de identidades canónicas y conservación de los controles genéricos. Mantiene las comprobaciones del inventario de campos existentes. No restaura bloques institucionales ni cambia comportamiento de producto.
- Pruebas locales prohibidas y no ejecutadas. El nuevo Gate del HEAD publicado está pendiente. No se despacharon workflows manuales ni se cancelaron ejecuciones.
- `SOURCE_CODE_SHA=34e97ec11722446a6144ed20b4a52c41f4aae3ca`; commit de evidencia/index final se registrará en `INDEX.json` después del nuevo push/readback.

## Seguimiento del Gate 51869074979 y corrección de fixture

- Gate observado: [51869074979](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/51869074979), ejecutado sobre `5cf5606665855823941e8a4b0f28492d08d448e9`, terminó `FAILURE`. El control de alcance, build y los pasos previos pasaron; falló únicamente `Run Block 10 latest approved consolidated selection against disposable Oracle XE`.
- Causa demostrada por el registro de xUnit: la aserción funcional se mantuvo y comparó el campo canónico 2 (`Código de Riesgo`) con el código de la fila de consolidado. El fixture insertaba `RL_MR_RIESGOS.RIE_CODIGO = B10-{stamp}-{index}`, pero insertaba `RL_MR_PROYECCIONES_EVALUACION.PROY_CODIGO_RIESGO = B10-{stamp}` para todas las identidades. El resolver dinámico lee correctamente el código de la entidad Riesgo; por eso el test recibió, por ejemplo, `B10-745269488-0` frente a `B10-745269488`. No es una falla de Oracle XE ni una regresión de exportación o de forma dinámica: la prueba creó dos fuentes contradictorias para el mismo riesgo.
- Corrección focal: el fixture ahora deriva cada `riskCode` una sola vez y persiste exactamente ese valor tanto en el maestro como en cada proyección asociada. Se conserva la comparación estricta `field.Value.Value == row.CodigoRiesgo`; no se cambia el runtime, la consulta, la expectativa funcional ni ninguna aserción matemática/de seguridad.
- Archivos de esta corrección: `backend/RL.API.Tests/Features/MatricesRiesgos/InstitutionalProjectionOracleIntegrationTests.cs`; expediente, sidecar SHA-256, índice, bitácora y estado colaborativo.
- Verificación local: no se ejecutaron pruebas, compilaciones ni instalaciones. `git diff --check` PASS antes del commit de la corrección. El siguiente Gate automático en GitHub Actions debe ejecutar de nuevo el test Block 10 y los controles obligatorios para acreditar esta corrección.
- No se tocaron filas reales ni Oracle institucional; Block 10 emplea la base XE desechable de CI. Se preservan datos, historial, estructura dinámica, recursos de cálculo y exportadores. P14 continúa abierta; P15–P17 no iniciados.

## Resultado final del Quality Gate de P14-R3

- Quality Gate [51872375801](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/51872375801), HEAD `ee70b341c703511ded3c6deb47eeb8a6cd59a8f8`: `SUCCESS`. El job principal concluyó 58/58 pasos exitosos; el job de detección/controles concluyó `SUCCESS`.
- Evidencia focal: `Run Block 10 latest approved consolidated selection against disposable Oracle XE` pasó 1/1. Se conservaron las aserciones de selección y del campo canónico; el fixture ahora persiste un mismo código por riesgo en maestro y proyección.
- Evidencia dinámica: validación de contratos dinámicos PASS; exportaciones físicas PDF/XLSX PASS (20/20); backend 1685 PASS, 19 SKIP, 0 FAIL; E2E del flujo Block 7/9 10 PASS, 1 SKIP; auditoría completa de npm PASS. La suite de pruebas locales no se ejecutó.
- Verificación remota: Git `origin/desarrollo` y lectura por GitHub confirmaron el HEAD `ee70b341...`, la corrección del fixture y el expediente. El run anterior `51869074979` permanece documentado como falla histórica de fixture; el resultado final es el run `51872375801`.
- H10 queda resuelto y listo para revisión independiente de CHAT y UAT de exportación del propietario. No se declara P14 cerrada; P15, P16 y P17 no se iniciaron. No se modificaron datos institucionales, Oracle institucional, DNP_IHSS, `main`, producción ni formularios históricos.
