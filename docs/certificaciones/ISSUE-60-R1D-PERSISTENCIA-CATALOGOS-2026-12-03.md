# Issue #60 — Evidencia R1-D: persistencia de borradores en biblioteca de catálogos

**Fecha:** 2026-12-03 (America/Tegucigalpa)  
**Agente:** COD  
**Rama:** `desarrollo`  
**Estado de Issue:** OPEN; aceptación del propietario pendiente.

## Identificadores y procedencia

- `SOURCE_CODE_SHA=d794dfd2d03db2a7efffc50a201cbd506819b17f`
- Commit de implementación: [`fd72f8680e1996568ad6f612f29bb24c328c626e`](https://github.com/jmejia31/RIESGO_LAVADO/commit/fd72f8680e1996568ad6f612f29bb24c328c626e)
- Commit de corrección de prueba y SHA funcional certificado: [`d794dfd2d03db2a7efffc50a201cbd506819b17f`](https://github.com/jmejia31/RIESGO_LAVADO/commit/d794dfd2d03db2a7efffc50a201cbd506819b17f)
- `QUALITY_GATE_RUN_ID=47143831277`
- `QUALITY_GATE_SHA=d794dfd2d03db2a7efffc50a201cbd506819b17f`
- `QUALITY_GATE_STATUS=SUCCESS`
- Evidencia primaria: [Quality Gate 47143831277](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/47143831277), [job Oracle XE, prueba de repositorio](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/47143831277/job/144386429464#step:29:1).
- `EVIDENCE_FILE_INTRODUCED_SHA=e4523ad91feb06728fd4197ac38a4d69260018ac` (commit que incorpora este expediente; registrado también en el estado colaborativo y en la Issue #60).
- `GITHUB_REMOTE_VERIFIED=YES`: GitHub API devolvió el SHA certificado como cabeza de `desarrollo` antes de esta actualización documental.

## Cambio ejecutado

El repositorio dejó de tomar `VER_JSON` de la última versión de la misma familia como fuente de biblioteca para una versión nueva. El origen de catálogos elegibles es la biblioteca persistida. Los snapshots que solo existan en JSON histórico no se promueven ni se comparten automáticamente.

El guardado normal de borrador persiste un catálogo nuevo en una transacción coherente con sus registros de cabecera, elementos, revisión y hash, y auditoría. La comparación conserva identidad técnica canónica aunque el formato de snapshot represente la clave en el mapa exterior o dentro del objeto. Guardados repetidos son idempotentes; las definiciones JSON históricas se conservan.

Archivos de código y pruebas del commit de implementación:
- `backend/RL.API/Features/MatricesRiesgos/Domain/CatalogoSnapshotBiblioteca.cs`
- `backend/RL.API/Features/MatricesRiesgos/Persistence/MatricesRiesgosRepository.cs`
- `backend/RL.API.Tests/Features/MatricesRiesgos/CatalogoSnapshotBibliotecaTests.cs`
- `backend/RL.API.Tests/Features/MatricesRiesgos/MatricesRiesgosRepositoryIntegrationTests.cs`
- `backend/RL.API.Tests/Features/MatricesRiesgos/MatricesRiesgosRepositorySqlContractTests.cs`

## Fallo inicial y corrección

El run [47142038302](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/47142038302) falló en la prueba Oracle XE porque el fixture añadía el snapshot histórico en `definicionFormulario.catalogos`, mientras una aserción lo consultaba en la propiedad raíz `catalogos`. Se corrigió únicamente la ruta de esa aserción para validar la forma que el propio fixture escribió. La prueba no se eliminó ni se omitió. El cambio está en el commit `d794dfd2`.

## Verificaciones

- Build/test focal .NET local: compilación correcta; 1 test descubierto y omitido porque este equipo no expone un perfil local `LOCAL_XE` verificado. Esto no se cuenta como ejecución Oracle local.
- En CI, job `Validator, analyzers, build, tests, coverage, E2E and containers`: `SUCCESS`.
- Paso `Certify Matrices repository tests against disposable Oracle XE`: `SUCCESS`, runner de Oracle XE descartable del workflow.
- `Run repository quality gates`: `SUCCESS`.
- Verificaciones posteriores del mismo job: escenarios Oracle XE de matrices, proyecciones, 59 identidades, 30 transiciones, 34 cálculos, 2,006 cálculos con persistencia/API/exportaciones, PDF/Excel, contenedores y npm audit: todas con conclusión `SUCCESS`.
- El commit documental que añade este expediente y actualiza bitácora/estado requiere su propio gate; no se atribuye el resultado de `d794dfd2` a un SHA documental posterior.

## Límites y seguridad

`MP01_REAL_MODIFIED=NO` · `ORACLE_INSTITUTIONAL_MODIFIED=NO` · `PRODUCTION_MODIFIED=NO` · `MAIN_MODIFIED=NO` · `CLIENT_WORKBOOK_MODIFIED=NO` · `FORMULAS_OR_PUBLISHED_CATALOGS_MODIFIED=NO`.

No se interactuó con el runtime local `localhost:4200/5043`. La ejecución Oracle fue únicamente contra el XE descartable de GitHub Actions.

Este expediente no certifica la vinculación física pendiente del campo 25, la aceptación visual/autenticada del propietario ni el cierre integral de Issue #60. Siguen pendientes los remanentes funcionales que no cubre R1-D, la revisión independiente y la aceptación del propietario. No se cierra Issue #60.
