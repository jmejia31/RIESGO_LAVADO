# Issue #62 — Nivel 2: historial de revisiones de catálogos

**Autor:** COD (Codex)
**Rama:** `desarrollo`
**BASE_SHA:** `4f4362082fe5ff1e04639a704787b0143e739d70`
**SOURCE_CODE_SHA:** `7fea69b38b9cfa15d5599027e3d8e77e9510862e`
**EVIDENCE_COMMIT_SHA:** `75c2c6e2f3aa2cf44ad30cb435916bc29286dfa2`
**QUALITY_GATE_RUN:** `47759888538` — `SUCCESS`
**QUALITY_GATE_SHA:** `7fea69b38b9cfa15d5599027e3d8e77e9510862e`
**Ámbito:** Issue #62, puntos 06–11; migración manual incremental del historial de revisiones.

## Implementación

Se añadió un paquete Oracle 11g compatible, idempotente y fuera de los maestros automáticos:

1. `59_precheck_catalog_revision_history.sql`: verifica identidad de esquema, `CAT_ID`, forma de la tabla si existe y objetos homónimos; solo lectura.
2. `59_apply_catalog_revision_history.sql`: crea únicamente objetos ausentes, preserva filas, valida duplicados/huérfanos, exige cinco restricciones habilitadas y validadas, comprueba el índice descendente usando los metadatos reales de Oracle 11g y evita colisiones/reinicio de secuencia.
3. `61_postcheck_catalog_revision_history.sql`: acredita tabla, secuencia, índice, cinco restricciones y el inventario exacto de 26 tablas y 26 secuencias de la transición.

El paquete falla cerrado ante columnas, restricciones, índice, secuencia o tabla homónima incompatibles. No cambia catálogos ni datos existentes. Se documentaron los commits implícitos de DDL Oracle y la recuperación por reejecución validada. El script de rollback existente queda limitado a fixtures vacíos en XE y bloquea cuando hay revisiones.

## Evidencia primaria ejecutada

Prueba local real en imagen `gvenzl/oracle-xe:11.2.0.2-faststart` (Oracle XE 11.2.0.2), en un contenedor temporal exclusivo. El contenedor XE del propietario (`rl-oracle-xe-local`) se mantuvo ejecutándose sin modificaciones y la instancia temporal se retiró al finalizar.

```text
ISSUE62_CATALOG_REVISION_PACKAGE_STATIC_VALIDATION=PASS
VALIDATE_DATABASE_SCRIPTS=PASS
VALIDATE_REPOSITORY_STRUCTURE=PASS
VALIDATE_DOCUMENTATION_LINKS=PASS
N2_INITIAL_25_TABLES_25_SEQUENCES_TO_26_26=PASS
N2_REAPPLY_IDEMPOTENCE=PASS
N2_ROLLBACK_WITH_ROWS_BLOCKED_AND_PRESERVED=PASS
N2_ROLLBACK_EMPTY=PASS
N2_PARTIAL_INSTALL_RECOVERY_WITH_DATA=PASS
N2_INCOMPATIBLE_HOMONYM_REJECTED_UNCHANGED=PASS
ISSUE62_CATALOG_REVISION_XE=PASS
```

El fixture sintético comenzó con 25 tablas y 25 secuencias de nombres contractuales, cuatro catálogos y 18 elementos. El postcheck confirmó los 26 nombres de tabla y los 26 nombres de secuencia, las cinco restricciones requeridas y el índice `VALID`. La segunda aplicación no duplicó objetos. Un rollback con una revisión presente fue bloqueado y dejó tabla, secuencia y fila intactas; un rollback vacío en XE fue permitido. La recuperación parcial conservó `CREV_ID=100` y creó una secuencia cuyo siguiente valor no colisiona. Una tabla homónima incompatible fue rechazada sin modificación.

GitHub Actions run `47759888538` ejecutó `quality-gates.yml` para el SHA exacto `7fea69b38b9cfa15d5599027e3d8e77e9510862e`. Los 55 pasos del job concluyeron sin fallos; el paso de migración Issue #62 en Oracle XE y el job integral terminaron `SUCCESS`.

Validaciones locales adicionales: `git diff --check` PASS; `tools/validate_database_scripts.ps1` PASS; `tools/validate_repository_structure.ps1` PASS (118 rutas, 1,384 archivos rastreados); `tools/validate_documentation_links.ps1` PASS (279 Markdown, 296 enlaces); validador específico Issue #62 PASS. El runner XE está integrado al workflow `quality-gates.yml` para repetición en el Gate remoto.

## Límite institucional y Nivel 1 acumulado

No se ejecutó DDL/DML en Oracle institucional. Issue #60 Nivel 1 permanece `PARTIAL`: los antecedentes reportan que no se pudo acreditar la restauración del respaldo actualizado de 506 filas (discrepancias de hash en cinco tablas CLOB), además de remanentes de conciliación/procedencia. No se repitieron actividades L1 aprobadas ni se modificó MP01, el workbook, otros módulos, `main` o producción.

Por tanto, los puntos 06–11 quedan **implementados y probados en XE**, pero la aplicación institucional permanece pendiente de satisfacer respaldo restaurable, identidad/privilegios, ventana y procedimiento DBA descritos por la Issue #62. No se declara la intervención institucional ni la Issue #62 cerrada.

## Trazabilidad remota

- Commit de implementación publicado en `origin/desarrollo`: [7fea69b38b9cfa15d5599027e3d8e77e9510862e](https://github.com/jmejia31/RIESGO_LAVADO/commit/7fea69b38b9cfa15d5599027e3d8e77e9510862e).
- Gate exacto de ese SHA: [run 47759888538](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/47759888538) — `SUCCESS` (55 pasos, 0 fallidos).
- GitHub confirmó el commit de evidencia `75c2c6e2f3aa2cf44ad30cb435916bc29286dfa2` en `origin/desarrollo`. El árbol de trabajo conserva modificaciones y archivos locales preexistentes, sin stage ni commit.
- SHA-256 de este expediente: consta en el archivo sidecar `.sha256` junto a este Markdown.

**Estado:** `LEVEL_1=PARTIAL`; `LEVEL_2_XE_PACKAGE=PASS`; `ISSUE62_XE_CI_STEP=SUCCESS`; `QUALITY_GATE=SUCCESS`; `INSTITUTIONAL_DDL_DML=0`; `ISSUE62=OPEN`; niveles posteriores no iniciados.
