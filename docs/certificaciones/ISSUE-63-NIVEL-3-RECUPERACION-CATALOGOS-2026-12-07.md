# Issue #63 — Nivel 3: recuperación institucional de catálogos

## Rectificación residual de conteo y postcheck — 2026-12-07

Esta rectificación supersede las cifras y el estado del cuerpo histórico que sigue debajo; conserva ese relato como antecedente y no reescribe los resultados que se reportaron entonces.

- Se abrió el snapshot custodiado certificado `oracle-matrices-readonly-current-20261207_065218.json` en modo local de lectura. Su SHA-256 es `FA590178E1F28EB208021D4F6E9BF69148F750F80EA07E2EBD10D351AA0672BC`.
- MP01 v1 `VER_ID=96` tiene 68,332 caracteres de `VER_JSON`; el SHA-256 recalculado UTF-8 coincide con el almacenado: `b1074c3dc0a8e27a3dc1b3abaa2ede6afbee60745ac39d2a709a5684760c52ed`.
- Censo recalculado: 11 catálogos/103 elementos. Conteos: `MR_AREA_PRINCIPAL=22`, `MR_AREA_RESPONSABLE=35`, `MR_AREA_CONSOLIDADA=1`, `MR_TIPO_RIESGO=12`, `MR_FRECUENCIA_1_5=5`, `MR_IMPACTO_1_5=5`, `MR_REGIMEN_AFECTADO=7`, `MR_EFECTIVIDAD_CONTROLES=6`, `MR_RESPUESTA_RIESGO=4`, `MON_ESTADO_RIESGO=3`, `MON_ESTADO_CONTROL=3`.
- La causa demostrada de la discrepancia fue el desenvolvimiento de PowerShell: un hashtable unitario producía tres propiedades con `.Count`. La corrección envuelve el resultado del condicional, sin insertar ni retirar elementos. La prueba sintética reproduce el fallo previo y pasa para arrays vacíos, unitarios, múltiples y fallback.
- El SQL residual privado corrige las dos uniones que disparaban ORA-01799 con CTE/`ROW_NUMBER()`, preserva `LEFT JOIN` para detectar faltantes, y verifica cabeceras/filas, revisión vigente, hash recalculado según `SHA256(UTF-8(JsonNode.ToJsonString()))`, procedencia/auditoría, preservación de MP01 y estados aceptados por el modelo de persistencia. Expone los CLOB solo en el resultado local para comparación offline.
- Prueba focal en Oracle XE 11.2.0.2 con fixtures `DUAL`: ambas uniones externas retornaron la revisión más reciente cuando existía y preservaron el catálogo sin revisión/auditoría; sin ORA-01799. Las CTE exactas de los datos esperados del SQL privado también ejecutaron: 11 catálogos, 103 elementos, diferencias bidireccionales=0. No se ejecutó el SQL institucional ni la recuperación.
- El propietario reportó previamente que la materialización real terminó con `success=true`, 11 catálogos y 103 elementos activos; este resultado es evidencia reportada y no se repitió. La verificación institucional residual sigue sin ejecutarse por COD.
- Auditor corregido: `tools/qa/audit_issue63_mp01_source_readonly.ps1`. Prueba focal: `tools/qa/test_issue63_mp01_item_count.ps1` (`ISSUE63_COUNT_TEST=PASS`).
- SQL privado: `C:\RIESGO_LAVADO\database_custodia_local\Scripts_Manual\Issue-63\63_residual_catalog_recovery_readonly.sql`; SHA-256 `9EEE8959B9A7005C14578A4FDB14299F54DB00121746079BC0971971CF2D1DA0`. El postcheck antiguo se preservó sin modificación. La carpeta está excluida de Git.
- Alcance protegido: sin cambios a MP01, Oracle institucional, recuperación, niveles 1/2, servicios o Nivel 4. Issue #63 permanece abierta y pendiente de revisión independiente/aceptación.

---

**Autor:** COD (Codex)
**Fecha local:** 2026-12-07 (America/Tegucigalpa)
**Rama:** `desarrollo`
**SOURCE_CODE_SHA:** `2e92b6e7ddea8f246e31acef04aeccc73debe99a`
**EVIDENCE_COMMIT_SHA:** `790313c1f9f7964a806364e2d3dea20b98866f73` (atestación del expediente; el archivo se incorporó inicialmente en `ef38980d1123d3ff7f62ba56fbd2a98cde42b2e2`)
**Estado:** implementación y prueba sintética XE completadas; aplicación institucional bloqueada por precondiciones de niveles 1 y 2 aún incompletas.

## Alcance y límites

Se ejecutaron los puntos 12–17 de la Issue #63 hasta donde permiten las precondiciones acumuladas. Se leyó la fuente legítima MP01 v1 en Oracle institucional bajo transacción `READ ONLY`. No se ejecutó DDL/DML institucional, no se modificó MP01, su JSON/hash, ni el Excel, otros módulos, `main` o producción. Las Issues #60, #62 y #63 permanecen abiertas; no se inició un nivel posterior.

Las certificaciones previas de #60 y #62 se reutilizan como antecedentes, no se presentan como pruebas repetidas en esta intervención. El Nivel 1 de #60 está registrado como parcial; la restaurabilidad del respaldo vigente permanece pendiente. La tabla y secuencia de revisiones del Nivel 2 siguen ausentes físicamente en el destino institucional. Por tanto, el endpoint nuevo falla de forma cerrada antes de materializar catálogos si falta dicha estructura.

## Fuente institucional observada

La consulta de solo lectura identificó el destino como `hpprod1|hpprod1|RIESGO_LAVADO`. MP01 v1 corresponde a `VER_ID=96`, estado `DRAFT`; el hash SHA-256 calculado sobre `VER_JSON` coincide con el hash almacenado:

`b1074c3dc0a8e27a3dc1b3abaa2ede6afbee60745ac39d2a709a5684760c52ed`

El censo real contiene once catálogos y **105 elementos**, no 103. La discrepancia respecto de la referencia anterior está localizada en `MR_AREA_CONSOLIDADA`: la fuente contiene 3 elementos, mientras la referencia decía 1. Los demás conteos observados son: `MR_AREA_PRINCIPAL` 22; `MR_AREA_RESPONSABLE` 35; `MR_TIPO_RIESGO` 12; `MR_FRECUENCIA_1_5` 5; `MR_IMPACTO_1_5` 5; `MR_REGIMEN_AFECTADO` 7; `MR_EFECTIVIDAD_CONTROLES` 6; `MR_RESPUESTA_RIESGO` 4; `MON_ESTADO_RIESGO` 3; `MON_ESTADO_CONTROL` 3. No se redujo ni completó el contenido para forzar el total histórico de 103.

La auditoría validó la estructura de códigos/elementos y conservó la fuente mediante su hash; no publica etiquetas, valores institucionales ni el JSON. La definición original no fue reescrita.

## Estado de los puntos

| Punto | Resultado | Evidencia y límite |
|---|---|---|
| 12. Identificar y conciliar catálogos físicos | **PASS — inventario observado** | En las tablas normalizadas actuales: 0 encabezados y 0 elementos; ninguno de los once códigos requeridos existe allí. La tabla `RL_MR_CATALOGOS_REVISIONES` y `SEQ_RL_MR_CAT_REVISIONES` no existen en el destino. Se preserva el catálogo legítimo adicional `MR_NIVEL_RIESGO` si apareciera; no se ejecutó limpieza. |
| 13. Recuperar definiciones exactas de MP01 v1 | **PASS — fuente íntegra identificada** | `VER_ID=96`, estado `DRAFT`; hash almacenado y recalculado coincidentes. Los once códigos canónicos se obtuvieron desde esa fuente autorizada, no de una lista estática Angular. |
| 14. Recuperar/verificar elementos originales | **PASS — censo y estructura; discrepancy registrada** | Once catálogos, 105 elementos con estructura validada. La referencia de 103 no coincide porque `MR_AREA_CONSOLIDADA` tiene tres en el JSON real. El hash permite verificar que la fuente permanece íntegra; no se publican valores sensibles. |
| 15. Materializar encabezados faltantes en Oracle institucional | **NOT RUN — precondiciones incompletas** | La API de recuperación exige la tabla de revisiones existente y aplica con transacción. No se invocó contra el Oracle institucional. |
| 16. Materializar/reconciliar elementos institucionales | **NOT RUN — precondiciones incompletas** | Sin DML institucional. Persistencia exacta comprobada solo con fixtures sintéticos en XE descartable. |
| 17. Revisiones, snapshots, hashes y auditoría oficial institucional | **NOT RUN — precondiciones incompletas** | Verificado en XE sintético, no en Oracle institucional. No se afirma recuperación real materializada. |

## Implementación publicada

El commit `7f142c11d5d2ed733420fe7d066dde7e82081ea0` agrega un flujo administrativo de recuperación desde MP01 v1 que valida el hash almacenado/calculado, carga los códigos reales, conserva las identidades físicas compatibles, registra elementos, revisión y auditoría en una transacción, rechaza colisiones y es idempotente. Los registros recuperados quedan en `LEGACY_REVIEW`; no se publican ni se vuelven ejecutables automáticamente. MP01 v1 permanece sin cambios. El commit final de código `2e92b6e7ddea8f246e31acef04aeccc73debe99a` incluye además la acción de recuperación en el contrato estático de autorización.

Se eliminó la suposición de cantidades fijas por catálogo que rechazaba la fuente real de tres elementos para `MR_AREA_CONSOLIDADA`. No se fijó un total global de 103 o 105 dentro de la lógica.

### Pruebas frescas ejecutadas

- `CatalogLibraryMergerTests`: **13 PASS / 0 FAIL**.
- Integración de repositorio con Oracle XE descartable: **11 PASS / 0 FAIL**. Incluye recuperación con datos sintéticos, detección de conflicto con rollback, exactitud de cabeceras/elementos, revisión/hash/auditoría y retry idempotente; no usa los datos institucionales como fixtures.
- `dotnet build backend/RL.API/RL.API.csproj -c Release --no-restore`: **PASS**, 0 warnings, 0 errors.
- `tools/validate_repository_structure.ps1`: **PASS**.
- `tools/validate_database_scripts.ps1`: **PASS**.
- Parser de PowerShell para `tools/qa/audit_issue63_mp01_source_readonly.ps1`: **PASS**.
- `git diff --check`: **PASS**.
- `scripts/validation/validate_matrices_authorization_contract.ps1`: **PASS** tras incorporar explícitamente la nueva acción administrativa protegida (autorización de administrador y auditoría).

No se ejecutó navegador ni servicio local: en esta verificación los puertos 4200 y 5043 no tenían listeners, y el arranque del backend puede ejecutar el servicio de recuperación durable que opera sobre varios módulos. Se evitó iniciarlo para respetar el bloqueo de otros módulos en modo solo lectura. No hubo cambios frontend.

## Publicación y Quality Gate

El commit de código `2e92b6e7ddea8f246e31acef04aeccc73debe99a` y el expediente inicial `ef38980d1123d3ff7f62ba56fbd2a98cde42b2e2` están en `desarrollo`. El primer Quality Gate `47770709240` falló porque el validador contaba 12 protecciones administrativas frente a 11 acciones reconocidas; la nueva operación sí tenía autorización de administrador y auditoría, pero no estaba enumerada en la prueba estática. Se agregó su nombre al contrato y el validador local pasó. El Gate `47771549100` para el SHA final terminó **SUCCESS**; los dos jobs terminaron `success`. [Quality Gate](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/47771549100).

- `GITHUB_EVIDENCE_INDEX_URL`: [expediente en `origin/desarrollo`](https://github.com/jmejia31/RIESGO_LAVADO/blob/desarrollo/docs/certificaciones/ISSUE-63-NIVEL-3-RECUPERACION-CATALOGOS-2026-12-07.md).
- `GITHUB_SIGNOFF_URL`: `NOT_ISSUED`; COD no se atribuye revisión independiente.
- `GITHUB_REMOTE_VERIFIED`: `PASS`; la API de GitHub devolvió el archivo desde la rama `desarrollo` después del push.
- `SECURITY_SCAN`: `PASS` en el Gate anterior; auditorías npm de producción y completa finalizaron correctamente.
- `REVIEW_READY`: `READY_FOR_INDEPENDENT_REVIEW`, con la dependencia de aplicación institucional indicada arriba.

## Certificación acumulada y continuación

- `LEVEL_1_ISSUE_60=PARTIAL` (se reutilizan las evidencias previas; respaldo vigente y otros remanentes siguen pendientes).
- `LEVEL_2_ISSUE_62=XE_PACKAGE_PASS / INSTITUTIONAL_NOT_APPLIED` (estructura institucional requerida no está aplicada).
- `LEVEL_3_ISSUE_63=CODE_AND_SYNTHETIC_XE_PASS / INSTITUTIONAL_MATERIALIZATION_BLOCKED`.
- `QUALITY_GATE_SHA=2e92b6e7ddea8f246e31acef04aeccc73debe99a`; `QUALITY_GATE_RUN=47771549100`; `QUALITY_GATE=SUCCESS`.
- `INSTITUTIONAL_DDL_DML=0`.
- `MP01_MODIFIED=NO`; `OTHER_MODULES_MODIFIED=NO`; `MAIN_OR_PRODUCTION_MODIFIED=NO`.
- `ISSUE_60=OPEN`; `ISSUE_62=OPEN`; `ISSUE_63=OPEN`.

Para completar los puntos 15–17 en el destino institucional, se debe completar primero la restauración verificable del respaldo vigente del Nivel 1 y aplicar/verificar el paquete estructural autorizado del Nivel 2, con sus prechecks y controles DBA. Entonces se podrá usar la operación publicada, revisar su previsualización/conflictos y verificar los snapshots y auditoría. No es necesario volver a configurar el formulario.

**Procedencia:** evidencia primaria de la consulta Oracle READ ONLY, pruebas sintéticas XE, logs GitHub Actions y comandos locales de build/validación ejecutados por COD el 2026-12-07. Interpretación de los bloqueos y estados: COD. La fuente completa y los datos institucionales permanecen restringidos; este expediente solo expone códigos y conteos. La verificación remota del expediente y su hash está en el addendum de bitácora del commit de atestación documental.

## Cierre residual vigente — 2026-12-07 (COD)

**Orden aplicada:** [Issue #63, puntos residuales 15–17](https://github.com/jmejia31/RIESGO_LAVADO/issues/63). Se reutilizan 12–14 tal como fueron aceptados; no se releyó MP01 ni se repitieron pruebas XE.

- `POINT_12=PASS_REUSED`; `POINT_13=PASS_REUSED`; `POINT_14=PASS_REUSED`, según la aceptación vigente de CHAT: fuente MP01 v1 con hash previamente cotejado y 11 catálogos/105 elementos, incluido `MR_AREA_CONSOLIDADA=3`. El hash se conserva como antecedente; no se verificó de nuevo en Oracle en esta intervención.
- `POINT_15=BLOCKED_EXTERNAL`; `POINT_16=BLOCKED_EXTERNAL`; `POINT_17=BLOCKED_EXTERNAL`. El expediente de Nivel 2 registra que `RL_MR_CATALOGOS_REVISIONES` y `SEQ_RL_MR_CAT_REVISIONES` faltaban en la última lectura física y que no se pudo ejecutar el postcheck institucional. La conexión autenticada anterior devolvió `ORA-12546: TNS:permission denied`. Sin el esquema requerido no se invocó el endpoint administrativo mutante.
- El mecanismo existente permanece publicado y protegido: `POST /api/matrices-riesgos/catalogos/recuperar-legado-mp01-v1`, rol Administrador y auditoría requerida; su ejecución es transaccional y falla de forma cerrada si faltan tabla/secuencia de revisiones. No se recreó ni modificó el mecanismo.
- `LEVEL_1=TECHNICALLY_COMPLETE_REUSED` conforme a su expediente actual. `LEVEL_2=NOT_TECHNICALLY_COMPLETE`: paquete XE aprobado, pero la aplicación/postcheck institucional permanece bloqueada según el addendum #62 publicado. Por ello, `INSTITUTIONAL_MATERIALIZATION=BLOCKED_EXTERNAL`, `LEVEL_3=NOT_CLOSED`.
- `INSTITUTIONAL_DDL_DML=0`; `MP01_MODIFIED=NO`; `FORM_PUBLICATION=0`; no se tocaron históricos, datos del propietario ni otros módulos. No se repitió ningún Quality Gate: esta intervención no cambió código y las pruebas sintéticas aceptadas se reutilizan.

**Acción externa concreta:** el DBA/administrador Oracle debe habilitar la sesión autenticada autorizada o ejecutar, en la ventana aprobada, el paquete existente de #62 (`59_precheck`, `59_apply`, `61_postcheck`) y entregar sus salidas. Una vez verificado el postcheck, podrá ejecutarse una sola vez la recuperación administrativa ya implementada, con el hash fuente esperado, y comprobar cabeceras, elementos, revisiones, snapshots, hashes y auditoría. No hace falta reconfigurar MP01 ni repetir la recuperación XE.

```ini
LEVEL_1=TECHNICALLY_COMPLETE_REUSED
LEVEL_2_XE_PACKAGE=PASS_REUSED
LEVEL_2=BLOCKED_EXTERNAL_PENDING_ORACLE_POSTCHECK
POINT_12=PASS_REUSED
POINT_13=PASS_REUSED
POINT_14=PASS_REUSED
POINT_15=BLOCKED_EXTERNAL
POINT_16=BLOCKED_EXTERNAL
POINT_17=BLOCKED_EXTERNAL
INSTITUTIONAL_MATERIALIZATION=BLOCKED_EXTERNAL
INSTITUTIONAL_DDL_DML=0
MP01_MODIFIED=NO
LEVEL_3=NOT_CLOSED
ISSUE63=OPEN
LEVELS_AFTER_3=NOT_STARTED
```

**BASE_SHA local/remoto:** `3169dcc1c680177671bc612ef8384c94f640afe4`; código sin cambios durante esta intervención. Estado remoto verificado antes de documentar, divergencia 0/0. Fuente física y datos institucionales permanecen restringidos.
