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

## Addendum residual vigente — puntos 09–11 (2026-12-07, COD)

La orden residual actual confirma como aceptados los puntos 06–08 y reutiliza el Nivel 1 como completo. Esta aceptación posterior sustituye el estado histórico `LEVEL_1=PARTIAL` escrito en la sección original; no se repitieron esas verificaciones.

### Puntos 09–10: comprobación de solo lectura

Se preparó un único script, compatible con Oracle 11g y DBeaver en modo **Execute SQL Script**, en `database/19_matrices_riesgos/transicion/62_readonly_level2_delta_integrity.sql`. Identifica sesión/esquema/servicio/instancia; contrasta los nombres esperados de tablas y secuencias; lista tablas extra, columnas, restricciones, índices y atributos de secuencias; muestra conteos de filas sin valores de negocio; y calcula huérfanos de FK y anomalías de revisiones. No contiene DDL/DML, secuencias `NEXTVAL`, `COMMIT` ni cambios de sesión. El SQL se ejecutó en Oracle XE 11.2.0.2 aislado sin errores Oracle/SQL*Plus y el runner lo comprobó.

El XE sintético solo demuestra que el script corre y reporta resultados; sus objetos/filas son fixtures, no evidencia de Oracle institucional. Los conteos no prueban por sí mismos igualdad de contenido. `POINT_09=AWAITING_OWNER_DBEAVER_OUTPUT` y `POINT_10=AWAITING_OWNER_DBEAVER_OUTPUT` hasta comparar una única salida institucional con el baseline custodiado del respaldo FA590. Codex no ejecutó consultas ni escrituras institucionales; el ejecutor institucional vigente es el propietario mediante DBeaver.

**Acción única del propietario:** abrir el archivo indicado en DBeaver contra el esquema ya aprobado, ejecutar como script con DBMS Output habilitado y entregar la salida completa. La salida incluye identidad de sesión y conteos de filas; compartirla solo por el canal autorizado, no versionar datos institucionales.

### Punto 11: precheck fail-closed al ejecutar desde stdin

Se corrigió `59_apply_catalog_revision_history.sql`: el bloque de precheck se incorpora en línea antes del primer DDL, en vez de depender de `@@59_precheck...`. SQL*Plus puede emitir `SP2-0310` por un include ausente sin disparar `WHENEVER SQLERROR`; por ello el bloque obligatorio ahora se evalúa en la propia sesión cliente y el validador asegura que permanezca idéntico al precheck independiente.

Prueba focal ejecutada por `tools/qa/run_issue62_fail_closed_stdin_xe.sh`, dentro de XE 11.2.0.2 descartable limpio, enviando el script de aplicación por stdin:

```text
N2_SP2_0310_STDIN_PRECHECK_FAIL_CLOSED=PASS
N2_VALID_STDIN_APPLY_PRESERVES_FIXTURE=PASS
ISSUE62_READONLY_DELTA_SCRIPT_XE=PASS
ISSUE62_FAIL_CLOSED_STDIN_XE=PASS
```

El caso inválido provocó `ORA-20603` antes de cualquier DDL; no emitió `SP2-0310`; la tabla, secuencia e índice de revisiones siguieron ausentes y la fila fixture de catálogo se conservó. El caso válido sí aplicó el paquete en XE; el postassert verificó tabla, secuencia, índice válido, cinco restricciones habilitadas/validadas y la fila fixture sin cambios. La salida del script read-only fue revisada para rechazar cualquier `ORA-`/`SP2-`.

`tools/validate_database_scripts.ps1`, `git diff --check` y `bash -n tools/qa/run_issue62_fail_closed_stdin_xe.sh` terminaron PASS. El nuevo runner quedó agregado a `quality-gates.yml`; aún no atribuir `QUALITY_GATE=SUCCESS` hasta el resultado terminal del run para el SHA publicado.

El primer Gate remoto del commit `56d21a2759769ca6287dea43213f7749e95cd5b8` (`47856593191`) terminó `FAILURE` antes de las pruebas XE: un validador estático histórico exigía el include `@@` que se retiró para evitar SP2-0310. Se corrigió ese validador para exigir el bloque de precheck idéntico embebido y anterior al primer DDL. Los validadores local y del paquete ahora pasan; el Gate del nuevo SHA queda pendiente, y el fallo anterior no se reporta como Gate verde.

```ini
LEVEL_1=TECHNICALLY_COMPLETE_REUSED
POINT_06=PASS_REUSED
POINT_07=PASS_REUSED
POINT_08=PASS_REUSED
POINT_09=AWAITING_OWNER_DBEAVER_OUTPUT
POINT_10=AWAITING_OWNER_DBEAVER_OUTPUT
POINT_11=PASS_XE
INSTITUTIONAL_SQL_EXECUTOR=OWNER_MANUAL_DBEAVER
CODEX_INSTITUTIONAL_SQL_EXECUTION=0
INSTITUTIONAL_REAPPLY=0
MIGRATION_PACKAGE_FAIL_CLOSED=PASS_XE
QUALITY_GATE=SUCCESS
LEVEL_2=PARTIAL_PENDING_OWNER_READONLY_OUTPUT
ISSUE62=OPEN
LEVEL_3=NOT_STARTED
```

### Cierre técnico del código y Gate remoto — 2026-12-07

El validador corregido se publicó en el SHA `222601b7db32352a2bdc2e98d243ca635a96e388`. GitHub Actions run [`47857839065`](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/47857839065) terminó `SUCCESS` para ese SHA: job de clasificación y job integral, 56 pasos del job integral, incluidos los validadores Oracle y los runners XE de migración y stdin fail-closed. La verificación remota confirmó el SHA; el Gate fallido `47856593191` corresponde al commit anterior y queda supersedido, no oculto.

```ini
SOURCE_CODE_SHA=222601b7db32352a2bdc2e98d243ca635a96e388
QUALITY_GATE_SHA=222601b7db32352a2bdc2e98d243ca635a96e388
QUALITY_GATE_RUN_ID=47857839065
QUALITY_GATE_STATUS=SUCCESS
EVIDENCE_COMMIT_SHA=222601b7db32352a2bdc2e98d243ca635a96e388
GITHUB_REMOTE_VERIFIED=YES
POINT_09=AWAITING_OWNER_DBEAVER_OUTPUT
POINT_10=AWAITING_OWNER_DBEAVER_OUTPUT
POINT_11=PASS_XE
LEVEL_2=PARTIAL_PENDING_OWNER_READONLY_OUTPUT
ISSUE62=OPEN
LEVEL_3=NOT_STARTED
```

**Cierre limitado:** los entregables y pruebas que dependían de COD están completos. La certificación institucional de 09–10 queda abierta hasta recibir la ejecución DBeaver del propietario y cotejarla con el baseline custodiado; este Gate verde no reemplaza ese cotejo.

## Resultado residual — 2026-12-07 (COD)

**Fuente operativa:** descripción vigente de [Issue #62](https://github.com/jmejia31/RIESGO_LAVADO/issues/62), leída el 2026-12-07. Se reutilizan el paquete y las pruebas XE aceptados; no se repitieron la migración, sus pruebas aprobadas ni el Quality Gate.

- `LEVEL_1=TECHNICALLY_COMPLETE_REUSED`: expediente actual registra Punto 05 PASS, restauración XE del snapshot vigente con 0 diferencias de filas y CLOB. No se repitió la captura/restauración.
- `LEVEL_2_XE_PACKAGE=PASS_REUSED`: scripts 59/59/61 y Gate `47803521974=SUCCESS` para `78e0124ff47f2af1f3a23411ec125ae1a69bf6af`, según la Issue vigente. La comparación Git confirma que desde ese SHA a `958acedd2928af63299e2298a8b00a59f5f12847` solo cambiaron expediente, bitácora, estado y herramientas del Punto 05; el código y paquete Nivel 2 no cambiaron.
- `TRANSITION_09=PASS_STATIC_CONTRACT`: inspección de las transiciones 15, 28, 29, 47, 51, 54 y 55 frente a los scripts 59/61 y al código actual. La definición de revisiones en 06/55 coincide con el contrato de siete columnas de 59; las transiciones restantes revisadas afectan fórmulas/argumentos, familia, planes, controles/monitoreo y ciclo de vida, sin redefinir esa tabla. Las ocho columnas CAT_* de gobernanza son opcionales según la orden vigente; no se impusieron ni se cambió el modo base PERSISTED.
- `INSTITUTIONAL_SCHEMA_COMPATIBLE=NOT_VERIFIED`; `ORACLE_POSTCHECK=BLOCKED_EXTERNAL`. La lectura/escritura institucional no se ejecutó. El intento autenticado previamente falló con `ORA-12546: TNS:permission denied`, por lo que no se obtuvo identidad de sesión ni salida del precheck/postcheck en este intento. La evidencia de respaldo vigente satisface la precondición de Nivel 1, pero no acredita acceso/privilegios ni ventana/procedimiento DBA.
- `INSTITUTIONAL_DDL_DML=0`; `DATA_LOSS=0` en esta intervención: no se ejecutó SQL mutante institucional ni se modificaron objetos/datos. No se corrieron de nuevo las pruebas XE ya aceptadas.
- Acción requerida para el DBA/administrador Oracle: habilitar la conexión autenticada de la cuenta de ejecución autorizada al servicio Oracle institucional, o ejecutar bajo su ventana aprobada, en ese orden, `59_precheck_catalog_revision_history.sql`, `59_apply_catalog_revision_history.sql` y `61_postcheck_catalog_revision_history.sql`; devolver la salida de los tres scripts y el conteo/hash de respaldo asociado. No hace falta recrear el paquete ni autorizar otra vez su alcance.

```ini
POINT_01=PASS_REUSED
POINT_02=PASS_REUSED
POINT_03=PASS_REUSED
POINT_04=PASS_REUSED
POINT_05=PASS_REUSED
LEVEL_1=TECHNICALLY_COMPLETE_REUSED
LEVEL_2_XE_PACKAGE=PASS_REUSED
TRANSITION_09=PASS_STATIC_CONTRACT
INSTITUTIONAL_SCHEMA_COMPATIBLE=NOT_VERIFIED
ORACLE_POSTCHECK=BLOCKED_EXTERNAL
DATA_LOSS=0
LEVEL_2=PARTIAL_PENDING_DBA_POSTCHECK
ISSUE62=OPEN
LEVELS_AFTER_2=NOT_STARTED
```

**SHA de fuente:** `78e0124ff47f2af1f3a23411ec125ae1a69bf6af` (código sin cambios desde el Gate aceptado). **HEAD de evidencia al iniciar este addendum:** `958acedd2928af63299e2298a8b00a59f5f12847`. La conexión y el postcheck institucional siguen pendientes; no se certifica aplicación institucional.

## Estado terminal vigente — 2026-12-07 (COD)

Esta sección es la clasificación vigente y supersede los estados parciales históricos anteriores de este expediente. El propietario confirmó Nivel 1 completo, y los puntos 06–08 están aceptados/reutilizados conforme a la orden actual.

```ini
LEVEL_1=TECHNICALLY_COMPLETE_REUSED
POINT_06=PASS_REUSED
POINT_07=PASS_REUSED
POINT_08=PASS_REUSED
POINT_09=AWAITING_OWNER_DBEAVER_OUTPUT
POINT_10=AWAITING_OWNER_DBEAVER_OUTPUT
POINT_11=PASS_XE
MIGRATION_PACKAGE_FAIL_CLOSED=PASS_XE
QUALITY_GATE_SHA=222601b7db32352a2bdc2e98d243ca635a96e388
QUALITY_GATE_RUN_ID=47857839065
QUALITY_GATE=SUCCESS
INSTITUTIONAL_SQL_EXECUTOR=OWNER_MANUAL_DBEAVER
CODEX_INSTITUTIONAL_SQL_EXECUTION=0
INSTITUTIONAL_REAPPLY=0
LEVEL_2=PARTIAL_PENDING_OWNER_READONLY_OUTPUT
ISSUE62=OPEN
LEVEL_3=NOT_STARTED
```

Evidencia primaria: [Quality Gate 47857839065](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/47857839065), SHA exacto `222601b7db32352a2bdc2e98d243ca635a96e388`, `SUCCESS`; commits de código y pruebas `56d21a2759769ca6287dea43213f7749e95cd5b8` y del validador `222601b7db32352a2bdc2e98d243ca635a96e388`. El expediente y este estado terminal están publicados en `desarrollo`.

Acción única pendiente del propietario: ejecutar en DBeaver el script [62_readonly_level2_delta_integrity.sql](../../database/19_matrices_riesgos/transicion/62_readonly_level2_delta_integrity.sql) contra el esquema institucional aprobado y entregar su salida para cotejarla con el baseline custodiado. El script solo lee metadatos, conteos e integridad; el resultado XE no certifica el contenido institucional.

## Addendum residual 09–10 — comparación íntegra del baseline (COD, 2026-12-07)

Se amplió la comprobación existente para que la salida manual de DBeaver permita comparar el contenido contra el snapshot certificado del Nivel 1. El SQL versionado `database/19_matrices_riesgos/transicion/62_readonly_level2_delta_integrity.sql` queda como plantilla estructural. El ejecutable único para esta revisión es el SQL generado en custodia local, que concatena esa plantilla y las comparaciones exactas de contenido.

**Baseline autorizado:** snapshot privado SHA-256 `FA590178E1F28EB208021D4F6E9BF69148F750F80EA07E2EBD10D351AA0672BC`; manifiesto vinculado SHA-256 `1019C321C41875910EC99D55F6AF48C4E5AE39CF485EBFF29EEE18E635371DC7`; 25 tablas previas a la delta Nivel 2, 506 filas y 1.470 comprobaciones de fragmentos/celdas CLOB. Los datos y el SQL derivado contienen valores institucionales y permanecen exclusivamente en custodia local; no se añadieron al repositorio ni a GitHub.

**Archivo definitivo para el propietario:** `C:\Users\francisco.perez\AppData\Local\RIESGO_LAVADO\level1-audit\62_readonly_level2_delta_integrity.sql`, 936.511 bytes, SHA-256 `9919969B976A8404D85B12C96A9B3FA75D0063B83B66F0656558A7FECFEAC40B`. El generador versionado es `tools/phase2/generate_issue62_readonly_delta.ps1`; verifica hashes y asociación del manifiesto antes de generar. El archivo generado comprueba identidad antes de consultar contenido, establece transacción de solo lectura y no emite valores de filas. No moverlo ni adjuntarlo a GitHub.

**Ejecución DBeaver:** abrir una conexión/ventana nueva con el perfil institucional autorizado y ejecutar el archivo anterior como *SQL Script* (no sentencia individual), con DBMS Output habilitado. Detener ante cualquier error `ORA-`/`SP2-`. Exigir `I62_IDENTITY=PASS`, el marcador final `I62_READONLY_DELTA_COMPLETE|BASELINE=FA590...|TABLES=25|ROWS=506|...`, conteo real esperado por tabla, duplicados de clave primaria en cero, todas las filas `DATA_CONTENT_DELTA` en cero, todas las filas `CLOB_CONTENT_DELTA` en cero y sin objetos inválidos o diferencias estructurales inesperadas. Comparar el resultado sanitizado contra la salida de `62_readonly_level2_delta_integrity.sql`; compartir solo marcadores, nombres de objetos/metadatos y conteos, nunca filas ni valores. Si aparece un delta, conservar la salida agregada y no corregir datos desde el script.

**Pruebas ejecutadas en esta intervención:** Oracle XE 11.2 descartable, con fixtures enteramente sintéticos: baseline exacto PASS; `NULL` frente a literal `'<NULL>'` PASS; cambio escalar manteniendo el conteo PASS; cambio CLOB manteniendo el conteo PASS; identidad incorrecta fail-closed PASS. El contenedor efímero fue retirado. Parser PowerShell, `git diff --check`, validador de scripts de base, validador estructural y validador de enlaces PASS. No se ejecutó SQL institucional y no se repitió migración ni gate aceptado.

```ini
POINT_09=READY_FOR_OWNER_DBEAVER_EXECUTION
POINT_10=READY_FOR_OWNER_DBEAVER_EXECUTION
OWNER_INSTITUTIONAL_SQL_EXECUTION=REQUIRED
CODEX_INSTITUTIONAL_SQL_EXECUTION=0
INSTITUTIONAL_DDL_DML=0
LEVEL_3=NOT_STARTED
```

`SOURCE_CODE_SHA=4f9589c67b73ba866812727ec19667a7f2e1ae83`; `EVIDENCE_COMMIT_SHA=a2d380b0449d90818e59440f35754e0c04151449`. El Quality Gate `47857839065=SUCCESS` para `222601b7db32352a2bdc2e98d243ca635a96e388` es evidencia aceptada anterior; no se repetirá. El estado del gate automático del nuevo SHA se consultará una sola vez después del único push y se informará como observado, sin esperar su terminación. `SECURITY_SCAN=NOT_RUN_SEPARATELY`; `REVIEW_READY=READY_FOR_OWNER_DBEAVER_EXECUTION`.

## Addendum correctivo del runner CI — 2026-12-07 (COD)

El run [47875042035](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/47875042035) falló únicamente en el paso de validación de la consulta read-only del Nivel 2 contra XE. El fixture XE usa CODEX62_GOOD@XE, mientras que el SQL de DBeaver exige deliberadamente la identidad institucional RIESGO_LAVADO@hpprod1; esa protección estaba rechazando correctamente la identidad de prueba. El runner además no habilitaba SERVEROUTPUT, por lo que no podía verificar sus marcadores.

Se corrigió 	ools/qa/run_issue62_fail_closed_stdin_xe.sh para preparar fuera del repositorio una copia temporal del script con la identidad sintética del fixture y SET SERVEROUTPUT ON SIZE UNLIMITED. El script versionado de solo lectura y sus guardas institucionales no se alteraron.

Evidencia de esta intervención: ejecución completa del runner en Oracle XE 11.2 descartable PASS. Confirmó el rechazo fail-closed del caso inválido, preservación del fixture en el caso válido, identidad XE, integridad referencial y marcadores de la consulta read-only; el contenedor de prueba se retiró. También pasaron sintaxis Bash, git diff --check y 	ools/validate_database_scripts.ps1. No se ejecutó SQL institucional, migración institucional ni se tocaron datos reales.

`ini
PREVIOUS_GATE_RUN=47875042035
PREVIOUS_GATE_STATUS=FAILURE
FAILURE_CAUSE=CI_READONLY_FIXTURE_USED_INSTITUTIONAL_IDENTITY
FIX=TEMPORARY_SYNTHETIC_IDENTITY_AND_SERVEROUTPUT
LOCAL_XE_RUNNER=PASS
BASH_SYNTAX=PASS
DATABASE_SCRIPT_VALIDATOR=PASS
INSTITUTIONAL_SQL=0
INSTITUTIONAL_DDL_DML=0
SOURCE_FIX_COMMIT=2f921fa747da0cca83b4b2dd4a1a059569a41d35
QUALITY_GATE_FINAL_SHA=PENDING_PUSH
QUALITY_GATE_FINAL_RUN=PENDING
LEVEL_2=PARTIAL_PENDING_OWNER_READONLY_OUTPUT
`

El SHA del commit correctivo de código es 2f921fa7; el SHA completo y el Quality Gate del SHA publicado se registrarán tras el push. Los puntos 09–10 siguen pendientes exclusivamente de la salida institucional sanitizada de DBeaver.

## Segundo ajuste correctivo — ORA-01466 en runner XE (COD, 2026-12-07)

El run [47878650301](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/47878650301) confirmó que el ajuste de identidad resolvió la causa anterior, pero el chequeo read-only falló con ORA-01466. El log de Oracle XE registra que el inicio de la transacción read-only y el último DDL cayeron en el mismo segundo (precisión temporal de Oracle 11g). El SQL read-only exige SET TRANSACTION READ ONLY; el defecto era la secuencia temporal del fixture posterior a la migración, no el contrato de identidad ni la consulta institucional.

Se añadió una espera explícita de dos segundos después de comprobar la migración y antes de abrir la sesión read-only. El SQL de solo lectura y el paquete de migración no cambiaron.

La ejecución completa del runner, contra un contenedor Oracle XE 11.2 creado para esta prueba, terminó con N2_SP2_0310_STDIN_PRECHECK_FAIL_CLOSED=PASS, N2_VALID_STDIN_APPLY_PRESERVES_FIXTURE=PASS, ISSUE62_READONLY_DELTA_SCRIPT_XE=PASS e ISSUE62_FAIL_CLOSED_STDIN_XE=PASS. El contenedor se retiró. Sintaxis Bash y git diff --check: PASS. No se accedió ni escribió Oracle institucional.

`ini
FAILED_RUN=47878650301
FAILED_STEP=Verify Issue 62 apply fails closed when SQL*Plus reads stdin against disposable Oracle XE
FAILED_CAUSE=ORA-01466_READ_ONLY_SNAPSHOT_COLLIDED_WITH_SAME_SECOND_DDL_TIMESTAMP
FIX=WAIT_2_SECONDS_BEFORE_READ_ONLY_SESSION
LOCAL_ORACLE_XE_11G_RUNNER=PASS
TEST_CONTAINER=REMOVED
INSTITUTIONAL_SQL=0
INSTITUTIONAL_DDL_DML=0
SOURCE_FIX_COMMIT=88ab7ce8fa0227942b322699c66029276acd305e
QUALITY_GATE_SHA=AWAITING_PUSH
QUALITY_GATE_STATUS=NOT_WAITED
LEVEL_2=PARTIAL_PENDING_OWNER_READONLY_OUTPUT
`

Esta evidencia supersede la explicación incompleta del addendum anterior: fueron dos causas distintas en el mismo paso, primero la identidad del fixture y luego la colisión temporal DDL/snapshot.
