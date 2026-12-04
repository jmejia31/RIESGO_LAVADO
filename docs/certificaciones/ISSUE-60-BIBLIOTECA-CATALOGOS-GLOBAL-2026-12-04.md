# Issue #60 — biblioteca global de catálogos (COD)

**Fecha local:** 2026-12-04 08:45 -06:00

**Base:** `origin/desarrollo` = `2c56993fd4be4757e39936d78d4ca1928eaa60f9`
**Estado:** implementación y pruebas automatizadas locales; Oracle XE remoto y Quality Gate del SHA final pendientes.

## Cambio realizado

- La creación de versiones consulta `RL_MR_CATALOGOS` y sus revisiones físicas. Se eliminó el inventario fijo de nueve y la dependencia recurrente de MP01 v1.
- Se incluyen únicamente catálogos activos en estado `APPROVED`, `LEGACY_REVIEW` o `DRAFT` cuando existe el esquema gobernado. El esquema legado usa snapshots físicos verificados. Cada revisión valida hash e identidad código/nombre antes de incorporarse.
- El guardado ordinario del borrador ya persistía encabezado, elementos, revisión y auditoría junto con el JSON. Se amplió el alta para escribir versión/hash/estado DRAFT/creador si están presentes las columnas de workflow. El guardado no cambia el estado DRAFT ni crea usos ejecutables de fórmula.
- Se preservan las asociaciones existentes; el autoenlace de campos canónicos acepta rol semántico ausente solo cuando código y compatibilidad coinciden exactamente. Un rol explícitamente incompatible no se enlaza.
- La edición conserva control de hash, concurrencia por revisión, rollback transaccional e idempotencia. El borrado de un catálogo del JSON de una versión no borra el recurso global.

## Evidencia ejecutada en esta intervención

- `dotnet test ... --filter "FullyQualifiedName~CatalogLibraryMergerTests|FullyQualifiedName~MatricesRiesgosRepositorySqlContractTests"`: **22 PASS / 0 FAIL / 0 SKIP**.
- `dotnet test backend/RL.API.Tests/RL.API.Tests.csproj --configuration Release --no-build`: **1450 PASS / 0 FAIL / 22 SKIP**. Las pruebas omitidas requieren infraestructura externa; no se atribuye PASS XE a esos escenarios.
- La compilación backend y de pruebas se completó mediante el test Release. Se observaron advertencias de analizadores existentes.
- Se agregó el test `BibliotecaGlobal_CreceDeOnceATreceEntreFamiliasYSobreviveNuevoRepositorio`, con fixtures únicos de Oracle XE, guardados normales, lecturas desde familias distintas, identidad, elementos, revisión, hash y auditoría. En este equipo quedó **omitido** porque no hay listener Oracle en 1521, cadena `RL_ORACLE_INTEGRATION_REQUIRED` ni daemon XE disponible. Por ello no se afirma recorrido 11→12→13 ejecutado.
- No se usó navegador ni API locales: los puertos 4200/5043 pertenecen al entorno en uso por el propietario y este trabajo no debe mutarlo ni conectarlo a una base institucional.

## Recuperación de los 11 catálogos reales — límite y consultas de solo lectura

No se abrió conexión a Oracle institucional y no se ejecutaron escrituras reales. El inventario real (11) y su ubicación física no se confirmaron desde este checkout. Ejecutar estas consultas en una sesión **solo lectura** autorizada. En SQL*Plus/SQLcl, aumentar primero el límite de CLOB:

```sql
SET PAGESIZE 500
SET LINESIZE 32767
SET LONG 2000000
SET LONGCHUNKSIZE 32767
SET TRIMSPOOL ON

-- Identidad, estado y cantidad física actual de cada catálogo.
SELECT c.CAT_ID,
       c.CAT_CODIGO,
       c.CAT_NOMBRE,
       c.CAT_ACTIVO,
       (SELECT COUNT(*) FROM RL_MR_ELEMENTOS_CATALOGO e
         WHERE e.ELE_CATALOGO_ID = c.CAT_ID AND e.ELE_ACTIVO = 1) AS ELEMENTOS_ACTIVOS,
       (SELECT MAX(r.CREV_VERSION) FROM RL_MR_CATALOGOS_REVISIONES r
         WHERE r.CREV_CATALOGO_ID = c.CAT_ID) AS ULTIMA_REVISION
  FROM RL_MR_CATALOGOS c
 ORDER BY c.CAT_CODIGO, c.CAT_ID;

-- Valores, orden y claves persistentes registrados físicamente.
SELECT c.CAT_CODIGO, c.CAT_NOMBRE, e.ELE_ID, e.ELE_CODIGO,
       e.ELE_VALOR, e.ELE_ORDEN, e.ELE_ACTIVO
  FROM RL_MR_CATALOGOS c
  JOIN RL_MR_ELEMENTOS_CATALOGO e ON e.ELE_CATALOGO_ID = c.CAT_ID
 ORDER BY c.CAT_CODIGO, e.ELE_ORDEN, e.ELE_ID;

-- Snapshot/hash de cada revisión física para reconciliación fuera de Oracle.
SELECT c.CAT_ID, c.CAT_CODIGO, c.CAT_NOMBRE,
       r.CREV_VERSION, r.CREV_HASH, r.CREV_SNAPSHOT_JSON, r.CREV_USR_ID, r.CREV_FECHA
  FROM RL_MR_CATALOGOS c
  JOIN RL_MR_CATALOGOS_REVISIONES r ON r.CREV_CATALOGO_ID = c.CAT_ID
 ORDER BY c.CAT_CODIGO, r.CREV_VERSION;

-- Fuente JSON histórica de solo lectura para detectar catálogos aún no físicos.
-- El CLOB se entrega completo; no filtrar exclusivamente por MP01 ni asumir que
-- toda versión histórica es vigente. VER_HASH permite verificar el documento.
SELECT f.FAM_ID, f.FAM_CODIGO, v.VER_ID, v.VER_CODIGO, v.VER_VERSION,
       v.VER_ESTADO, v.VER_VIGENTE, v.VER_HASH, v.VER_JSON
  FROM RL_MR_FAMILIAS_FORMULARIO f
  JOIN RL_MR_VERSIONES_FORMULARIO v ON v.VER_FAMILIA_ID = f.FAM_ID
 ORDER BY f.FAM_CODIGO, v.VER_VERSION, v.VER_ID;

-- Eventos de creación/edición para determinar procedencia, sin exponer datos
-- de auditoría a canales no autorizados.
SELECT a.AUD_REGISTRO_ID, a.AUD_ACCION, a.AUD_USR_ID, a.AUD_FECHA,
       a.AUD_DATOS_ANT, a.AUD_DATOS_NVO
  FROM RL_AUDITORIA a
 WHERE a.AUD_TABLA = 'RL_MR_CATALOGOS'
 ORDER BY a.AUD_FECHA, a.AUD_ID;
```

Estas consultas no modifican datos. Para recuperar JSON legado se debe comparar código, nombre, los 97/actuales elementos (incluyendo orden, claves y metadatos), `VER_HASH`, auditoría, revisiones y cualquier versión física; las discrepancias se aíslan y no se sobreescriben. No se declara que la consulta institucional haya sido ejecutada ni que esos 11 catálogos estén recuperados. El test XE de crecimiento deberá completarse en el runner descartable antes de certificar el recorrido.

## Fuera de alcance / no verificado

- No se alteró MP01 real, Oracle institucional, Excel del cliente, `main`, producción ni Issue #61.
- El recorrido de navegador, reinicio de API aislada, Oracle XE, la persistencia de fórmulas/funciones/parámetros en tablas específicas y la prueba completa 11→12→13 siguen pendientes de runner XE con API aislada.
- SHA de código, commit de evidencia, sincronización y Quality Gate: pendientes de publicación/verificación.
- Issue #60 continúa abierta; aceptación funcional del propietario pendiente.

## Seguimiento del Quality Gate — 2026-12-04

- El primer push, `a5b8c6319ef08c3c4a2cdf791f2588c43bff3b41`, fue evaluado por el run `47358679797` y terminó rojo únicamente en la comprobación de conteo del paso Oracle XE de Matrices. El log demuestra `10/10 PASS` en `MatricesRiesgosRepositoryIntegrationTests`, incluido el escenario sintético 11→12→13; el script del workflow aún exigía 9/9 y registraba 10 como total incluyendo la purga. No hubo fallo de una prueba Oracle.
- Corrección del workflow: actualizar la expectativa de repositorio a 10/10, renombrar la prueba de purga como la décima y el total combinado a 11. No se cambió ni omitió ninguna prueba, ni se relajó el requisito de cero skips.
- `QUALITY_GATE_RUN_47358679797=FAIL_EXPECTATION_MISMATCH`; `QUALITY_GATE_SHA=a5b8c6319ef08c3c4a2cdf791f2588c43bff3b41`. El nuevo SHA y su Quality Gate quedan pendientes de publicación/verificación; no se declara verde todavía.
- El proceso XE de GitHub sí ejecutó y aprobó el crecimiento físico 11→12→13, identidades, elementos, revisión/hash, auditoría y recuperación entre familias mediante repositorio nuevo. Esto no equivale a reiniciar un proceso API real ni a una prueba de navegador/API.
- Persisten pendientes: recuperación de los 11 catálogos reales desde fuente institucional con lectura autorizada; API aislada reiniciada; DRAFT de fórmulas/funciones/parámetros físicamente verificado; recorrido integral con navegador/API. No se accedió ni escribió Oracle institucional.
