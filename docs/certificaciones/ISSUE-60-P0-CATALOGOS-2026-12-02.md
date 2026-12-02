# ISSUE #60 — P0 creación de versiones con los snapshots de MP01 v1

Fecha: 2026-12-02 (America/Tegucigalpa)  
Agente: COD  
Rama: desarrollo  
Base: `882c93a47845fc2c512c5191438dcb6fb00f819e`  
SOURCE_CODE_SHA: pendiente al commit  
EVIDENCE_COMMIT_SHA: pendiente al commit documental

## Cambio comprobable

La creación de borrador consulta la versión exacta 1 de la familia MP01 como fuente de recuperación de solo lectura. Comprueba `VER_HASH`, los nueve códigos institucionales y sus cantidades autorizadas (97 elementos en total), luego copia los objetos JSON completos dentro del borrador destino. Códigos, nombres, elementos, orden y metadatos proceden de ese snapshot leído; el código no fabrica los valores. Después de guardar, cada versión contiene sus propios snapshots: abrir, guardar o reabrirla lee su propio `VER_JSON` y no depende de volver a consultar MP01 v1. Si la fuente falta, no es única, el hash no coincide, el inventario está incompleto o hay una colisión distinta, la transacción falla sin insertar el borrador ni sobrescribir contenido. La clonación conserva su snapshot histórico y no vuelve a ejecutar la recuperación.

El campo 03 queda asociado a `MR_AREA_PRINCIPAL`; el campo 14 mantiene la representación canónica de texto. El constructor sigue usando la pestaña Catálogos existente. No se incorpora panel, selector, aprobación manual ni API nueva de biblioteca. El panel de prueba local se retiró y dejó de disparar su GET; el código de la rama remota base nunca lo incluía.

## Evidencia sintética fresca

- `CatalogosPlantillaInstitucionalTests`: 3 pruebas; valida copia de los nueve snapshots sintéticos (97 filas), preservación de propiedades y origen, idempotencia, rechazo de hash/inventario inválido.
- `MatricesRiesgosRepositorySqlContractTests` focal: el seed lee MP01 v1 y ocurre antes del INSERT; el clonado omite el seed.
- Pruebas backend completas: 1,415 PASS / 0 FAIL / 20 SKIP.
- Angular matrices focal: 36 PASS / 0 FAIL.
- Build Angular: PASS; advertencias conocidas de presupuesto SCSS y CommonJS.
- `git diff --check`: PASS.

Fixture sintético: el test genera valores `SYN_*` temporales en memoria; no reproduce ni publica elementos institucionales. No hay datos de usuario ni secretos en este expediente.

## Límites y estado

No se ejecutaron contra Oracle XE: petición API autenticada, persistencia/reapertura de una versión, UI en navegador real ni prueba de no mutación del MP01 persistido. El hash y contenido reales serán validados por el flujo cuando se ejecute en Oracle XE descartable; no se invocó Oracle institucional. Quality Gate del SHA definitivo: pendiente. `OWNER_ACCEPTANCE=PENDING`. `ISSUE60=OPEN`.

No se modifican MP01 v1, Oracle institucional, `main`, producción, fórmulas, valores de catálogo ni Issue #61. Los registros del catálogo original se copian a una versión nueva solamente.
