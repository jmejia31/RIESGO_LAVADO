# Issue #65 — Nivel 5, recursos de cálculo

## Addendum residual COD — corrección unitaria frontend sobre Gate 48712412704 (2026-12-11)

**BASE_SHA:** `cd83cc0525dcecf6f1b2cb023a8735e6eb5884e5`
**QUALITY_GATE_48712412704:** `COMPLETED / FAILURE`; el paso 32 físico de Nivel 5 fue PASS (`ISSUE65_LEVEL5_ORACLE_XE=PASS`, `ISSUE65_XE_CERTIFICATION=PASS`, `ISSUE65_XE_47_PUBLISHED=47/47`). El paso frontend reportó 1250 PASS y 2 fallos unitarios por colas de mocks pendientes y aislamiento insuficiente del consumidor módulo 10.
**HISTORICAL_GREEN_GATE:** `48684930840` — `SUCCESS`; preservado y no atribuido a este delta.
**FUNCTIONAL_COMMIT_SHA:** `e9e3215c9b1514e3c5daf3384796b7deba8586d1`
**SOURCE_CODE_SHA:** `e9e3215c9b1514e3c5daf3384796b7deba8586d1`
**NEW_QUALITY_GATE:** `PENDING_GITHUB_ACTIONS`
**EVIDENCE_COMMIT_SHA:** `PENDING_DOCUMENTAL_COMMIT`
**FINAL_COMMIT_SHA:** `PENDING_SINGLE_PUSH`
**GITHUB_REMOTE_VERIFIED:** `PENDING_SINGLE_PUSH`
**SECURITY_SCAN:** `PENDING_GITHUB_ACTIONS`

### Correcciones efectuadas

- N5-P28-VISTA: se eliminó la respuesta pendiente de `matrices` del escenario administrativo no-409; la falla de revisiones se simula en `bibliotecaMatrices`, y se verifica que no se activa el fallback `matrices(true, 'local')`.
- Consumidor módulo 10: todos los mocks compartidos se restablecen por caso con implementaciones por defecto; el fixture no administrador se crea con el rol falso antes de `detectChanges`, y se conservan las aserciones de no consulta administrativa/gobernanza.
- No se modificaron backend, scripts DBA, lógica productiva frontend, permisos, workflows, MP01, main ni producción.

No se ejecutaron localmente pruebas, builds, lint, restore, Docker, Oracle XE, SQL*Plus, Playwright ni acceso institucional. Issue #65 permanece abierta; Issue #64 congelada; Issue #66 pausada; Nivel 6 prohibido.

## Addendum residual COD — correcciones R1–R6 sobre Gate 48841780248 (2026-12-11)

**BASE_SHA:** `c3dfc33713342583588bae33d37329a916a053ea`
**QUALITY_GATE_48841780248:** `COMPLETED / FAILURE`; el test de autorización reportó 1 fallo por conteos de rutas obsoletos (34 endpoints, 22 mutaciones, 6 funciones y 6 parámetros). El paso Oracle XE fue superado en ese Gate, pero no se atribuye PASS al nuevo delta.
**HISTORICAL_GREEN_GATE:** `48811431043` — `SUCCESS`; preservado y no atribuido a este cambio.
**FUNCTIONAL_COMMIT_SHA:** `854bfae3101b0a3206ef7b88a3c21d4ef691188d`
**SOURCE_CODE_SHA:** `854bfae3101b0a3206ef7b88a3c21d4ef691188d`
**NEW_QUALITY_GATE:** `PENDING_GITHUB_ACTIONS`
**EVIDENCE_COMMIT_SHA:** `PENDING_DOCUMENTAL_COMMIT`
**FINAL_COMMIT_SHA:** `PENDING_SINGLE_PUSH`
**GITHUB_REMOTE_VERIFIED:** `PENDING_SINGLE_PUSH`
**SECURITY_SCAN:** `PENDING_GITHUB_ACTIONS`

### Correcciones R1–R6

- **R1:** matriz explícita y test HTTP real de autorización para los endpoints de metadatos/estado, incluyendo 401, 403, módulo 10, rol administrador y persistencia.
- **R2:** revisiones históricas solo se aceptan con una sucesora aprobada y activa; el retiro explícito o una sucesión ambigua conserva el rechazo. Las nuevas incorporaciones mantienen validación estricta.
- **R3:** transiciones terminales, dependencias publicadas, auditoría antes/después, identidad y `VersionRow` se revalidan; se reutilizan borradores existentes y se eliminó el editor de parámetros duplicado.
- **R4:** catálogos vigentes preparan o reutilizan el borrador correspondiente, seleccionan la identidad autoritativa y clonan elementos por código estable; no hay autoimportación a formularios.
- **R5:** recargas y confirmaciones descartan respuestas obsoletas y revalidan carga, verificación e identidad preservando selección, borrador y cambios pendientes.
- **R6:** la regresión de autorización permanece como integración HTTP real; persistencia, auditoría, pins, catálogos y usos continúan cubiertos por las suites físicas existentes. Se realizó revisión estática focal y `git diff --check`.

No se ejecutaron localmente pruebas, builds, lint, restore, E2E, Docker, Oracle XE, SQL*Plus, Playwright ni accesos institucionales. Issue #65 permanece abierta; Issue #64 congelada; Issue #66 pausada; Nivel 6 prohibido.

## Addendum residual COD — corrección terminal TS2322 y remanentes R2–R5 (2026-12-11)

**BASE_SHA:** `1b66fe3a2cb1fec82a28a6a9953db6e3ef4e754c`
**QUALITY_GATE_48847369412:** `COMPLETED / FAILURE`; R1 acreditado con backend `1554 PASS, 0 FAIL, 18 SKIP`, Oracle XE PASS y `47/47` recursos publicados. El fallo terminal fue exclusivamente tres TS2322 en `prepararVersionParametro`; los pasos posteriores quedaron omitidos.
**HISTORICAL_GREEN_RESULTS:** preservados; no se atribuyen al nuevo delta.
**FUNCTIONAL_COMMIT_SHA:** `39a77fb89082209a509cf72c6c2a6c17d5afc9e0`
**SOURCE_CODE_SHA:** `39a77fb89082209a509cf72c6c2a6c17d5afc9e0`
**NEW_QUALITY_GATE:** `PENDING_GITHUB_ACTIONS`
**EVIDENCE_COMMIT_SHA:** `PENDING_DOCUMENTAL_COMMIT`
**FINAL_COMMIT_SHA:** `PENDING_SINGLE_PUSH`
**GITHUB_REMOTE_VERIFIED:** `PENDING_SINGLE_PUSH`
**SECURITY_SCAN:** `PENDING_GITHUB_ACTIONS`

### Cumplimiento de la orden residual

- **1:** `prepararVersionParametro` reutiliza `cargarParametroVersion(borrador)`, conserva `?? null`/`?? ''`, identidad del maestro, valores `0`/`false` y no crea versiones duplicadas.
- **2:** la supersesión ya no se infiere por ausencia de retiro. La aprobación registra `supersedesCatalogId`; la guarda exige una sucesora única aprobada/activa, revisión exacta y coincidencia de hashes. La ausencia o ambigüedad mantiene el rechazo.
- **3–4:** acciones de elementos sobre catálogos vigentes preparan/reutilizan un único borrador, resuelven el clon por código estable, recargan autoritativamente ante éxito o fallo y no mutan publicados; la edición administrativa captura payload/identidad y recarga versiones después de publicación.
- **5:** se incorporaron regresiones Angular para borrador de catálogo vigente y contrato tipado de parámetros, regresión Oracle XE diferencial de sucesora durable y contrato de auditoría. Las suites acreditadas previas se preservan.

Se realizó revisión estática de tipos, nullabilidad, DTO, rutas, SQL parametrizado, auditoría, estados, plantillas y pruebas, además de `git diff --check`. No se ejecutaron localmente pruebas, builds, lint, restore, Docker, Oracle XE, SQL*Plus, Playwright ni accesos institucionales. No se declara PASS del nuevo Gate; Issue #65 abierta; Nivel 6 prohibido.

## Addendum residual COD — corrección SQL 69 y restauración de fixtures sobre Gate 48710884975 (2026-12-11)

**BASE_SHA:** `c575f68dee08118f76677f96ad5c6fd8042ae43a`
**QUALITY_GATE_48710884975:** `COMPLETED / FAILURE`; el postcheck 69 rechazó la representación Oracle XE del índice funcional (`CASE"CAT_ACTIVO"WHEN1THENUPPER(TRIM("CAT_CODIGO"))ELSENULLEND`) y la restauración de constraints adversarias dejaba el CHECK alterado en varias ramas.
**HISTORICAL_GREEN_GATE:** `48684930840` — `SUCCESS`; preservado y no atribuido a este delta.
**FUNCTIONAL_COMMIT_SHA:** `b2069ebab679f440af87c39391d64cc1d4abfbf0`
**SOURCE_CODE_SHA:** `b2069ebab679f440af87c39391d64cc1d4abfbf0`
**NEW_QUALITY_GATE:** `PENDING_GITHUB_ACTIONS`
**EVIDENCE_COMMIT_SHA:** `PENDING_DOCUMENTAL_COMMIT`
**FINAL_COMMIT_SHA:** `PENDING_SINGLE_PUSH`
**GITHUB_REMOTE_VERIFIED:** `PENDING_SINGLE_PUSH`
**SECURITY_SCAN:** `PENDING_GITHUB_ACTIONS`

### Correcciones efectuadas

- SQL 69 admite exclusivamente la forma CASE simple exacta que Oracle XE devuelve, conservando las equivalencias estrictas existentes y el rechazo 20722.
- El spec elimina el CHECK adversario si existe en todas las ramas, restaura por ID la fila sintética cuando corresponde, reinstala el CHECK canónico `ENABLE VALIDATE` y ejecuta 69 positivo tras cada restauración.

No se ejecutaron localmente pruebas, builds, lint, restore, Docker, Oracle XE, SQL*Plus, Playwright ni acceso institucional. Issue #65 permanece abierta; Issue #64 congelada; Issue #66 pausada; Nivel 6 prohibido.

## Addendum residual COD — corrección de cuatro defectos Y0–Y4 sobre Gate 48709392122 (2026-12-11)

**BASE_SHA:** `ba068639fa820f45838b97973133bb3e177dd53e`
**QUALITY_GATE_48709392122:** `COMPLETED / FAILURE`; paso 15, dos `CS0103` porque los helpers usaban `seededCatalogIds` fuera de su ámbito. La suite XE posterior quedó omitida. La revisión también corrigió dos bloqueos deterministas de fixture: el wrapper `BEGIN` no debe introducir `DECLARE`, y el caso de espacio debe retirar el CHECK antes de modificar la fila.
**HISTORICAL_GREEN_GATE:** `48684930840` — `SUCCESS`; preservado y no atribuido a este delta.
**FUNCTIONAL_COMMIT_SHA:** `5c678fec7dc7bc3c93f21e8510062d72cbecc290`
**SOURCE_CODE_SHA:** `5c678fec7dc7bc3c93f21e8510062d72cbecc290`
**NEW_QUALITY_GATE:** `PENDING_GITHUB_ACTIONS`
**EVIDENCE_COMMIT_SHA:** `PENDING_DOCUMENTAL_COMMIT`
**FINAL_COMMIT_SHA:** `PENDING_SINGLE_PUSH`
**GITHUB_REMOTE_VERIFIED:** `PENDING_SINGLE_PUSH`
**SECURITY_SCAN:** `PENDING_GITHUB_ACTIONS`

### Correcciones efectuadas

- Firmas y llamadas de ambos helpers reciben IDs explícitos; se eliminaron las referencias fuera de ámbito a `seededCatalogIds`.
- Y0 compara cuerpos completos `BEGIN` y `DECLARE`, con separadores LF/CRLF/CR, dos `UPDATE` independientes, dos `SET` y negativos preservados.
- Y3 prepara el caso de espacio retirando primero el CHECK, cambia solo la fila sintética, exige `ENABLED/VALIDATED` y restaura por ID; el caso `RETIRED` faltante verifica la población antes de instalarse.
- No se modificaron migrador, SQL DBA, frontend, arquitectura ni Quality Gate.

No se ejecutaron localmente pruebas, builds, lint, restore, Docker, Oracle XE, SQL*Plus, Playwright ni acceso institucional. Issue #65 permanece abierta; Issue #64 congelada; Issue #66 pausada; Nivel 6 prohibido.

## Addendum residual COD — corrección Y0–Y4 sobre Gate 48707899383 (2026-12-11)

**BASE_SHA:** `65189603235275cfff9e424683e26bef1e3a6a6b`
**QUALITY_GATE_48707899383:** `COMPLETED / FAILURE`; paso 32: Y0 buscaba una segunda cadena `SET` que no existía en su fixture y Y3 modificaba `CAT_DRAFT_CALC` antes de retirar `CK_RL_MR_CAT_ESTADO`. Los pasos posteriores fueron omitidos por CI; no se atribuyen a este SHA publicaciones, cálculos ni instalación DBA.
**HISTORICAL_GREEN_GATE:** `48684930840` — `SUCCESS`; preservado y no atribuido a este delta.
**FUNCTIONAL_COMMIT_SHA:** `eb94a1482756df6f7cd687d91d366760359c9891`
**SOURCE_CODE_SHA:** `eb94a1482756df6f7cd687d91d366760359c9891`
**NEW_QUALITY_GATE:** `PENDING_GITHUB_ACTIONS`
**EVIDENCE_COMMIT_SHA:** `PENDING_DOCUMENTAL_COMMIT`
**FINAL_COMMIT_SHA:** `PENDING_SINGLE_PUSH`
**GITHUB_REMOTE_VERIFIED:** `PENDING_SINGLE_PUSH`
**SECURITY_SCAN:** `PENDING_GITHUB_ACTIONS`

### Correcciones residuales

- Y0: cuerpo sintético con dos `UPDATE` y dos cláusulas `SET` en líneas independientes; comparación íntegra contra el extractor real compartido, conservando negativos de directiva no autorizada y bloque incompleto.
- Y1: fixture de cuatro catálogos de cálculo y `CAT_DRAFT_CALC` preservado.
- Y2: negativos BasePersisted de JSON inválido, identidad divergente y elemento divergente; cada caso exige CLI exit 1, esquema 0/8, restauración y preflight final exit 0.
- Y3: se guarda estado/ID, se retira primero la restricción, se instala cada adversario `ENABLE VALIDATE`, se comprueba causa 20721/20722 y se restaura por ID; diagnósticos CLI con redacción efectiva y etapa explícita.
- Y4: trazabilidad actualizada sin declarar PASS anticipado.

No se ejecutaron localmente pruebas, builds, lint, restore, Docker, Oracle XE, SQL*Plus, Playwright ni acceso institucional. Issue #65 permanece abierta; Issue #64 congelada; Issue #66 pausada; Nivel 6 prohibido.

## Addendum residual COD — corrección consolidada Y0–Y4 sobre Gate 48705222804 (2026-12-11)

**BASE_SHA:** `ba4a7c35b4716151d9fefe7e060f417a2675dcb9`
**QUALITY_GATE_48705222804:** `COMPLETED / FAILURE`; paso 32 en `VerifyDbaGovernanceScripts67To70FromTrueBasePersistedOnXeAsync`: la aserción esperaba DML de `SET CAT_VERSION` dentro del script 68, aunque 68 quedó correctamente solo DDL. El fixture posterior omitía aprobar físicamente `CAT_EFECTIVIDAD_NIVEL`. No se atribuyen a este SHA las pruebas posteriores no alcanzadas.
**HISTORICAL_GREEN_GATE:** `48684930840` — `SUCCESS`; preservado y no atribuido a este delta.
**FUNCTIONAL_COMMIT_SHA:** `7a608bf366e3d218717f8313d64a0b7aa3719713`
**SOURCE_CODE_SHA:** `7a608bf366e3d218717f8313d64a0b7aa3719713`
**NEW_QUALITY_GATE:** `PENDING_GITHUB_ACTIONS`
**EVIDENCE_COMMIT_SHA:** `PENDING_DOCUMENTAL_COMMIT`
**FINAL_COMMIT_SHA:** `PENDING_SINGLE_PUSH`
**GITHUB_REMOTE_VERIFIED:** `PENDING_SINGLE_PUSH`
**SECURITY_SCAN:** `PENDING_GITHUB_ACTIONS`

### Matriz Y0–Y4

| Frente | Corrección consolidada | Estado COD |
|---|---|---|
| Y0 | Prueba directa del extractor común de producción; preserva `SET` dentro de PL/SQL, acepta solo directivas SQL*Plus externas autorizadas y rechaza bloque incompleto/comando externo no autorizado. SQL 68 permanece solo DDL. | estático; CI pendiente |
| Y1 | Fixture posterior al apply aprueba explícitamente los cuatro catálogos de cálculo, verifica estado `APPROVED` y rol `CALCULO`, y conserva `CAT_DRAFT_CALC` en `DRAFT`. | estático; CI pendiente |
| Y2 | Plan materializado antes de consultar elementos; comparación tipada exacta código/valor/orden/activo, duplicados rechazados y revalidación completa del plan después del DDL antes de la DML parametrizada. | estático; CI pendiente |
| Y3 | Adversarios SQL con restricciones `VALIDATE`, dominio alterado/duplicado/extra, `OR` permisivo e índice funcional incorrecto; diagnósticos CLI redactan efectivamente valores sensibles. | estático; CI pendiente |
| Y4 | Expediente, bitácora, estado y sidecars preparados para el SHA funcional y el nuevo Gate, sin declarar PASS anticipado. | pendiente commit documental |

No se ejecutaron localmente pruebas, builds, lint, restore, Docker, Oracle XE, SQL*Plus, Playwright ni acceso institucional. Issue #65 permanece abierta; Issue #64 congelada; Issue #66 pausada; Nivel 6 prohibido.

## Addendum residual COD — corrección consolidada X0–X5 sobre Gate 48702822721 (2026-12-11)

**BASE_SHA:** `bea35aee3c07ab9938d57ef3b5a116a6aeae627e`
**QUALITY_GATE_48702822721:** `FAILURE`, paso 32, `CalculoConfiguracionPublicationOracleIntegrationTests.cs:1289`; preflight exit 0 pasó y apply exit 1 falló porque el cargador eliminaba `SET` internos de `EXECUTE IMMEDIATE`. Analizadores, compilación Release, seguridad npm, asignaciones XE 2/2, repositorio XE 16/16 y Issue 62 pasaron; pruebas integrales posteriores, publicaciones y cálculos de este SHA no se ejecutaron.
**HISTORICAL_GREEN_GATE:** `48684930840` — `SUCCESS`; cifras históricas preservadas y no atribuidas a este delta.
**FUNCTIONAL_COMMIT_SHA:** `95eedb27dee9772ea42c8ac8d77bd57a521ff9a4`
**SOURCE_CODE_SHA:** `95eedb27dee9772ea42c8ac8d77bd57a521ff9a4`
**NEW_QUALITY_GATE:** `PENDING_GITHUB_ACTIONS`
**EVIDENCE_COMMIT_SHA:** `PENDING_DOCUMENTAL_COMMIT`
**FINAL_COMMIT_SHA:** `PENDING_SINGLE_PUSH`
**GITHUB_REMOTE_VERIFIED:** `PENDING_SINGLE_PUSH`
**SECURITY_SCAN:** `PENDING_GITHUB_ACTIONS`

### Matriz X0–X5

| Frente | Corrección | Evidencia preparada | Estado COD |
|---|---|---|---|
| X0 | extracción PL/SQL por bloque completo, preservando `SET` interno; diagnóstico seguro de stdout/stderr | flujo XE real 67→68→69 usa el mismo cargador y aserción focal del cuerpo | estático; CI pendiente |
| X1 | revisión vigente real, CLOB explícito `OracleDbType.Clob`, igualdad completa/hash/rol/identidad, limpieza FK por `CREV_ID` | snapshot Unicode >32K inactivo y activo con elementos válidos; JSON inválido restaurado por ID | estático; CI pendiente |
| X2 | 8/8 solo idempotente tras 67+69+C#; parcial se recupera a 0/8 antes de apply | apply real después de retirar columna parcial; reejecución y rollback conservados | estático; CI pendiente |
| X3 | comparación de elementos físicos antes del DDL; DML de versión/hash/estado/rol en plan parametrizado posterior al DDL | divergencias, identidad, hash, elementos y revisiones se validan antes de la transición | estático; CI pendiente |
| X4 | literales/OR/índice adversarios físicos y CLI BasePersisted/parcial/JSON/hash/elementos | códigos Oracle esperados, restauración `finally` y marcadores solo tras aserciones | estático; CI pendiente |
| X5 | expediente, bitácora, estado y sidecars actualizados con fallo veraz | checksum se recalculará sobre bytes finales | pendiente commit documental |

No se ejecutaron localmente pruebas, builds, lint, restore, Docker, Oracle XE, SQL*Plus, Playwright ni acceso institucional. Issue #65 permanece abierta; Nivel 6 prohibido.

## Addendum residual COD — reparación íntegra R1–R5 sobre Gate 48696811173 (2026-12-11)

**BASE_SHA:** `c0a319c9f7f60e26fb63886a01abb9ffb7b41cc3`
**PREVIOUS_FAILED_GATE:** `48692326210` — `FAILURE`; no ejecutó las pruebas posteriores.
**QUALITY_GATE_48696811173:** `FAILURE`; paso 15, un error `CS1061` en `CatalogosAuthorizationIntegrationTests.cs:173` por referencia residual a `DeniedServiceCalls`; pasos 16–50 omitidos. No se atribuyen a este Gate resultados backend/frontend/E2E/XE.
**HISTORICAL_GREEN_GATE:** `48684930840` — `SUCCESS`; única fuente de las cifras históricas preservadas.
**FUNCTIONAL_COMMIT_SHA:** `6642e8b62786c9cfc67e49f033e935b3f212af1f`
**SOURCE_CODE_SHA:** `6642e8b62786c9cfc67e49f033e935b3f212af1f`
**NEW_QUALITY_GATE:** `PENDING_GITHUB_ACTIONS`
**EVIDENCE_COMMIT_SHA:** `PENDING_DOCUMENTAL_COMMIT`
**FINAL_COMMIT_SHA:** `PENDING_SINGLE_PUSH`
**GITHUB_REMOTE_VERIFIED:** `PENDING_SINGLE_PUSH`
**SECURITY_SCAN:** `PENDING_GITHUB_ACTIONS`
**REVIEW_READY:** `READY_FOR_INDEPENDENT_REVIEW`

### Matriz de cumplimiento R1–R5

| Requisito | Archivos/símbolos | Implementación | Evidencia CI prevista | Estado local |
|---|---|---|---|---|
| R1 compilación/RBAC | `CatalogosAuthorizationIntegrationTests.cs` | elimina `DeniedServiceCalls`, contabiliza roles/dominos/módulos mediante `Record`, añade 401 inválido/expirado y denegaciones sin llamadas | compilación y host HTTP reales | revisión estática; no ejecutado localmente |
| R2 preflight/roles | `Program.cs`, `CatalogGovernancePostcheckValidator.cs`, SQL 68 | `--preflight-catalog-governance`, `--apply-catalog-governance`, parseo CLOB completo, hash/identidad/nombre/rol, DDL solo bajo identificador de aplicación y UPDATE parametrizado por identidad/revisión/versión/hash | XE 0/8→8/8, rol físico y CLOB Unicode posterior a 32K | revisión estática; no ejecutado localmente |
| R3 SQL/CLI/rollback | SQL 69, suite Oracle | rechazos físicos de restricción/índice, CLI 0/1/2, JSON inválido, divergencia, timeout con árbol de proceso y rollback fail-closed | marcadores solo después de aserciones XE reales | revisión estática; no ejecutado localmente |
| R4 autorización frontend | `configuracion-calculo.component.ts/spec.ts` | no-admin no consulta dependencias administrativas; 403 no degrada a inactivos; regresión focal | Vitest/ESLint CI | revisión estática; no ejecutado localmente |
| R5 veracidad documental | expediente, bitácora, estado y sidecars | Gate fallido separado de Gate histórico; hashes recalculados sobre bytes finales | verificación remota del commit documental | pendiente del commit documental |

Los casos anteriores son código y pruebas preparados para GitHub Actions; ninguno se declara ejecutado por COD. No se ejecutaron tests, builds, restore, lint, Docker, Oracle XE, SQL*Plus, Playwright ni accesos Oracle institucionales. Issue #65 permanece abierta; Issue #66 pausada; Nivel 6 y la instalación DBA institucional no autorizados.

## Addendum residual COD — corrección consolidada P01–P08 sobre Gate 48692326210 (2026-12-10)

**BASE_REMOTE_SHA:** `51f7cc2fd6ba3c8b56b250d4ec7ff251e87c8f9e`
**QUALITY_GATE_48692326210:** `FAILURE` heredado, con cinco errores CS1061 de extensiones DI, un CS0120 de método estático, y remanentes P02–P08 identificados por CHAT. Resultados observados en el Gate: backend `1548 PASS`, E2E `110 PASS`, Oracle XE `16/16`, publicaciones `47/47` y cálculos UI `2006/2006`; no se reinterpretan como aprobación del delta.
**HISTORICAL_GREEN_GATE:** [48684930840](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/48684930840) — `SUCCESS`, preservado y no atribuido a este cambio.
**FUNCTIONAL_COMMIT_SHA:** `6e817bb414188694d89298395109b1afe52162c2`
**SOURCE_CODE_SHA:** `6e817bb414188694d89298395109b1afe52162c2`
**NEW_QUALITY_GATE:** `PENDING_GITHUB_ACTIONS`
**EVIDENCE_COMMIT_SHA:** `PENDING_DOCUMENTAL_COMMIT`
**FINAL_COMMIT_SHA:** `PENDING_SINGLE_PUSH`
**GITHUB_REMOTE_VERIFIED:** `PENDING_SINGLE_PUSH`
**SECURITY_SCAN:** `PENDING_GITHUB_ACTIONS`
**REVIEW_READY:** `READY_FOR_INDEPENDENT_REVIEW`

### Correcciones aplicadas y límites

- P01 importa `Microsoft.Extensions.DependencyInjection` y convierte el helper Oracle que usa `_output` en instancia.
- P02 refuerza la matriz HTTP real para módulos 2/10, roles y denegaciones sin invocar servicio; se conserva la separación entre módulos.
- P03 impide al consumidor no administrador consultar inventario administrativo o dependencias publicables; el fallback solo reconoce explícitamente `BasePersisted` y no intercepta 403.
- P04 elimina del SQL 68 la extracción textual de roles desde CLOB; la interpretación autoritativa queda en el parser .NET y el SQL se limita a la transición estructural ligada por identidad.
- P05 hace fail-closed la ausencia de revisión, detecta propiedades JSON duplicadas recursivas y elimina la dependencia del orden al resolver roles nulos/declarados.
- P07 mantiene salidas CLI 0/1/2 y P08 exige en el paso 32 los marcadores RBAC, CLOB, literales, CLI y rollback.

La validación realizada por COD fue exclusivamente estática focal y `git diff --check`. No se ejecutaron pruebas, builds, lint, Docker, Oracle XE, SQL*Plus, Playwright ni accesos institucionales. Issue #65 permanece abierta; Issue #66 pausada; Nivel 6 y la instalación DBA institucional no autorizados.

## Addendum residual COD — cierre conjunto N5-RBAC-02-10 + N5-DBA-ACCEPTANCE (2026-12-10)

**BASE_SHA:** `ebc8456349dad474c1f91585787dfaaa0567efc4`
**BASELINE_QUALITY_GATE:** [48684930840](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/48684930840) — `SUCCESS`, heredado y no atribuido a este delta.
**SOURCE_CODE_SHA:** `72a717854437065113313e8c4c8ad9f843086441`
**LAST_PRODUCTIVE_SHA_P05R:** `e881e70cddee2b7fffa4c708fa875cf2404ef110`
**LAST_TEST_FIX_SHA:** `8a897ce10b9da17647cc04d977619bb3eb446733`
**NEW_QUALITY_GATE:** `PENDING_GITHUB_ACTIONS`
**EVIDENCE_COMMIT_SHA:** `PENDING_DOCUMENTAL_COMMIT`
**FINAL_COMMIT_SHA:** `PENDING_SINGLE_PUSH`
**GITHUB_REMOTE_VERIFIED:** `PENDING_SINGLE_PUSH`
**REVIEW_READY:** `READY_FOR_INDEPENDENT_REVIEW`
**Estado:** Issue #65 `OPEN`; Issue #64 `CLOSED_FROZEN`; Issue #66 `PAUSED`; Nivel 6 `NOT_AUTHORIZED`; instalación DBA institucional `NOT_AUTHORIZED`.

### Matriz de impacto y archivos exactos

| Frente | Archivo | Símbolo/alcance | Cambio | Invariante preservada |
|---|---|---|---|---|
| RBAC | `backend/RL.API/Features/Catalogos/CatalogosController.cs` | 11 endpoints de matrices | `[ModuloAuthorize(2, 10)]`; `ADMINISTRADOR` en administración/mutaciones; `incluirInactivos=true` devuelve 403 antes del servicio si no es administrador | autorización global, JWT, roles, auditoría, DTO, rutas y endpoints ajenos intactos |
| RBAC | `backend/RL.API.Tests/Features/Catalogos/CatalogosAuthorizationIntegrationTests.cs` | host HTTP real sintético | Regresión de atributos, módulos 2/10, lector, administrador, denegación y cero llamadas denegadas | no reemplaza pruebas existentes |
| RBAC/consumo | `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.ts` | `cargarCatalogosCentrales()` | solo administrador consulta pendientes administrativos | biblioteca verificada y selección voluntaria preservadas |
| RBAC/consumo | `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/configuracion-calculo/configuracion-calculo.component.ts` | `cargarCatalogosBiblioteca()` | módulo 10 sin rol administrador consulta biblioteca verificada; no llama inventario administrativo ni `matrices(true)` | flujo gobernado y controles visuales existentes preservados |
| RBAC/consumo | `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/configuracion-calculo/configuracion-calculo.component.spec.ts` | regresión focal | prueba de no consulta administrativa para no administrador | mocks y aserciones previas preservados |
| DBA | `database/19_matrices_riesgos/transicion/68_ddl_catalogos_gobernanza_propuesta.sql` | backfill legado | localización de token sobre CLOB completo, no prefijo fijo de 32K; validación autoritativa .NET posterior | Oracle 11g, idempotencia, DDL y advertencia de commits implícitos |
| DBA | `database/19_matrices_riesgos/transicion/69_postcheck_catalogos_gobernanza_solo_lectura.sql` | restricciones/índice | normalización solo fuera de literales y conjuntos exactos sin `REGEXP_REPLACE` global | script exclusivamente SELECT/validación |
| DBA | `backend/RL.API/Features/Catalogos/Persistence/CatalogGovernancePostcheckValidator.cs` | CLOB JSON/rol | parseo completo, tipos, aliases duplicados, conflictos, vocabulario, identidad, hash y elementos | validador autoritativo de solo lectura |
| DBA/CLI | `tools/MatricesRiesgosMigrator/Program.cs` | `--verify-catalog-governance-postcheck` | excepciones controladas devuelven salida 1; 0/1/2 no se confunden con texto | no se crea ejecutable ni dependencia paralela |
| DBA/XE | `backend/RL.API.Tests/Features/MatricesRiesgos/CalculoConfiguracionPublicationOracleIntegrationTests.cs` | suite integral existente | helpers de módulos y proceso hijo CLI real; marcadores 10-only y salidas 0/1/2 | fixture XE, publicaciones, rollback, 16 marcadores previos y controles existentes |

### Contrato RBAC implementado

Los tres GET de matrices —listado activo, biblioteca verificada y biblioteca administrativa— y las ocho mutaciones de catálogo aceptan módulo `2 OR 10`. La biblioteca administrativa y las ocho mutaciones conservan `[Authorize(Roles = ADMINISTRADOR)]`. El listado con `incluirInactivos=true` comprueba el rol antes de invocar persistencia y devuelve 403 institucional; no degrada la consulta a activos. Roles/dominios, autorización global, módulo 10 de Matrices y todo endpoint ajeno permanecen sin cambios.

El frontend usa `AuthService` existente únicamente para separar la consulta administrativa. Un consumidor de módulo 10 sin `ADMINISTRADOR` consulta la biblioteca verificada y no obtiene DRAFT/IN_REVIEW por una ruta administrativa ni mediante fallback de inactivos. No se modificaron guards globales, JWT, permisos reales, CSS, HTML, modal, telemetría, constructor FormBuilder ni regresiones P01–P05-R.

### Acreditación automatizada prevista

CI debe ejecutar `CatalogosAuthorizationIntegrationTests` mediante host HTTP real sintético y la suite física `CalculoConfiguracionPublicationOracleIntegrationTests`. Esta intervención no ejecutó pruebas locales por orden expresa. Los marcadores `ISSUE65_XE_RBAC_MODULE10_ONLY`, `ISSUE65_XE_DBA_CLI_EXIT_0`, `ISSUE65_XE_DBA_CLI_EXIT_1` e `ISSUE65_XE_DBA_CLI_EXIT_2` solo podrán declararse PASS cuando GitHub Actions los produzca desde aserciones reales.

### Procedimiento DBA definitivo — entregar, no ejecutar

1. Javier y DBA autorizan formalmente la ventana; se identifica esquema/usuario correcto, respaldo RMAN/Data Pump restaurable y SHA exacto de los scripts. Se bloquean escrituras concurrentes y se registra el punto de no retorno de cada DDL Oracle 11g.
2. En una sesión segura sin secretos en comandos versionados se ejecuta `@67_precheck_catalogos_gobernanza_solo_lectura.sql`. Cualquier esquema parcial, colisión activa, revisión ausente o divergencia aborta.
3. Sobre esquema previamente validado se ejecuta `@68_ddl_catalogos_gobernanza_propuesta.sql`. El script es idempotente, no reescribe revisiones y no se interpreta como transaccional: cada DDL puede confirmar implícitamente.
4. Se ejecuta `@69_postcheck_catalogos_gobernanza_solo_lectura.sql`; después, con `RL_ORACLE_CONNECTION_STRING` resuelta fuera del repositorio y sin imprimirla, se ejecuta `dotnet <ruta>/MatricesRiesgosMigrator.dll --verify-catalog-governance-postcheck`. Solo salida 0 con marcador autoritativo y conteos coherentes habilita revisión humana; salida 1 o 2 aborta.
5. Se reconcilian maestro, revisión, CLOB completo, identidad, versión, hash, rol y elementos activos. Se repite 68/69 para idempotencia únicamente si no existe deriva. No se modifica CLOB, hash, revisión, pin ni recurso institucional para forzar PASS.
6. `@70_rollback_catalogos_gobernanza_propuesta.sql` solo se considera si el pre/postestado documentado permite reversión segura y no existen mutaciones gobernadas, publicaciones, versiones múltiples o dependencias. Ante cualquier duda se restaura el respaldo autorizado; nunca se ejecuta rollback destructivo.

Este procedimiento queda pendiente de decisión y ejecución de Javier/DBA. COD no ejecutó SQL, DDL, DML, CLI contra Oracle, instalación institucional ni despliegue.

## Addendum residual COD — corrección exclusiva TS2304 (2026-12-10)

**BASE_RESIDUAL_SHA:** `d720c191447b14c3fcb0fff60d232172f5b34447`
**SOURCE_CODE_SHA:** `8a897ce10b9da17647cc04d977619bb3eb446733`
**LAST_PRODUCTIVE_SHA:** `e881e70cddee2b7fffa4c708fa875cf2404ef110`
**PREVIOUS_QUALITY_GATE:** [48681842040](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/48681842040) — `FAILURE`, dos `TS2304` por importación ausente de `serializarBuilderModelAJson`; backend `1548 PASS`, E2E `110 PASS`, Oracle XE `16/16`, publicaciones `47/47`, cálculos UI `2006/2006`.
**HISTORICAL_GREEN_GATE:** [48677271567](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/48677271567) — `SUCCESS`, preservado como evidencia histórica y no atribuido a este delta.
**NEW_QUALITY_GATE:** `PENDING_GITHUB_ACTIONS`
**EVIDENCE_COMMIT_SHA:** `PENDING_SINGLE_PUSH`
**FINAL_COMMIT_SHA:** `PENDING_SINGLE_PUSH`
**Estado:** `READY_FOR_INDEPENDENT_REVIEW`; Issue #65 permanece abierta; Nivel 6 prohibido.

### Delta autorizado

Se añadió exclusivamente la importación `serializarBuilderModelAJson` desde `../../models/form-builder.models` en `form-builder.catalog-source-of-truth.spec.ts`. La función está exportada por `form-builder.models.ts`; no se modificaron aserciones, fixtures, helpers, serializador, `form-builder.component.ts` ni ningún otro archivo productivo. La revisión estática confirmó una importación, tres referencias y una exportación; `git diff --check` quedó limpio.

No se ejecutaron pruebas, builds, lint, Docker, Oracle XE, Playwright ni accesos institucionales locales por orden expresa. El nuevo Quality Gate queda pendiente y no se declara aprobado anticipadamente.

## Addendum residual COD — restauración de elegibilidad central (2026-12-10)

**BASE_RESIDUAL_SHA:** `ece60c83343bdb698b9c246ab89ab033490736d1`
**SOURCE_CODE_SHA:** `e881e70cddee2b7fffa4c708fa875cf2404ef110`
**QUALITY_GATE_HISTORICO:** [48677271567](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/48677271567) — `SUCCESS`, preservado como evidencia histórica.
**NEW_QUALITY_GATE:** `PENDING_GITHUB_ACTIONS`
**EVIDENCE_COMMIT_SHA:** `PENDING_SINGLE_PUSH`
**FINAL_COMMIT_SHA:** `PENDING_SINGLE_PUSH`
**Estado:** `READY_FOR_INDEPENDENT_REVIEW`; Issue #65 permanece abierta y Nivel 6 prohibido.

### Corrección P04-R

En `alCambiarPropiedadCampo()`, la elegibilidad central permanece exclusivamente en la rama de catálogos que todavía no existen como snapshots locales: `if (!central || !this.esCatalogoCentralElegibleParaCaptura(central))`. Los snapshots locales compatibles siguen permitidos sin depender de una revisión central homónima; los snapshots locales `CALCULO` continúan bloqueados.

Se añadió la regresión focal `N5-P04R` para rechazar directamente revisiones centrales `DRAFT` e `IN_REVIEW` sin hash cuando no existe snapshot local, preservando campo, JSON y snapshots. Se conservan las pruebas de reutilización local ante DRAFT homónimo, legado, error de biblioteca, `CAT_NIVEL_RIESGO`, asociación elegible y ausencia de duplicados.

No se modificó P05-R ni ningún backend, SQL, base de datos, workflow, seguridad, permiso, motor, fórmula, función, parámetro, publicación, pin, HTML, CSS, renderer, Issue #64/#66, `main`, producción, respaldo o MP01.

## Addendum residual COD — P04-R/P05-R (2026-12-10)

**BASE_CERTIFIED_SHA:** `3c0433d4844357b3c9c616b4c4c996210630d4b3`
**SOURCE_CODE_SHA:** `cbd7179b29bbff07562e85d13d2ec43ef1d932b2`
**PREVIOUS_QUALITY_GATE:** [48677271567](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/48677271567) — `SUCCESS`.
**NEW_QUALITY_GATE:** `PENDING_GITHUB_ACTIONS`
**EVIDENCE_COMMIT_SHA:** `PENDING_SINGLE_PUSH`
**FINAL_COMMIT_SHA:** `PENDING_SINGLE_PUSH`
**Estado:** `READY_FOR_INDEPENDENT_REVIEW`; Issue #65 permanece abierta y Nivel 6 no autorizado.

### P04-R

`alCambiarPropiedadCampo()` separa explícitamente snapshots locales de biblioteca central. Un snapshot local se valida únicamente por su rol semántico: `CALCULO` se rechaza y los snapshots `CAPTURA` compatibles, incluidos los legados sin metadatos modernos, se reutilizan sin que una revisión central `DRAFT`, ausente o una falla de consulta los invalide. Si no existe snapshot local, se conserva el flujo central estricto de biblioteca verificada, elegibilidad, rol y snapshot único.

La regresión `N5-P04R` verifica reutilización local con revisión central `DRAFT`, metadatos legado, error de biblioteca, conservación de elementos/metadatos, ausencia de duplicados y bloqueo de catálogo central no verificado. La prueba existente mantiene el rechazo de snapshot local `CALCULO` y la conservación del JSON/valor anterior.

### P05-R

La trazabilidad funcional queda fijada en `cbd7179b29bbff07562e85d13d2ec43ef1d932b2`; el Gate de este nuevo SHA queda pendiente hasta su ejecución real. El sidecar de metadatos ya no contiene el `SOURCE_CODE_SHA` obsoleto `5353034e...`; el sidecar de bytes se recalcula sobre el expediente final.

No se modificaron backend, base de datos, SQL, workflows, seguridad, permisos, motor, gestor, renderer, HTML/CSS, Issue #64/#66, `main`, producción, respaldo ni MP01.

## Addendum residual COD — corrección consolidada P01–P05 (2026-12-10)

**SOURCE_CODE_SHA:** `a2637312eca8321dcf6672d7382463f50ae25b40`
**QUALITY_GATE_PREVIO:** [48673183215](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/48673183215) — `FAILURE`, paso 37, `1244 PASS / 3 FAIL` frontend; backend `1548 PASS / 0 FAIL`, E2E `110 PASS / 0 FAIL`, Oracle XE `47/47` y `16/16` preservados.
**EVIDENCE_COMMIT_SHA:** `PENDING_SINGLE_PUSH`
**FINAL_COMMIT_SHA:** `PENDING_SINGLE_PUSH`
**Estado:** `READY_FOR_INDEPENDENT_REVIEW`; el Gate del nuevo SHA queda pendiente de GitHub Actions.

### P01–P04 corregidos

- `form-builder.catalog-source-of-truth.spec.ts`: reobtiene el campo activo después de cada confirmación y comprueba inspector/modelo, DRAFT/CALCULO, snapshot individual, cancelación, conflicto de hash y actualización v2.
- `configuracion-calculo.component.spec.ts`: separa falla total de biblioteca administrativa y maestro de fallback exitoso; conserva los escenarios de revisiones, hash, rol, elementos, duplicados, nombre y mensajes.
- `matrices-riesgos.component.formulario-persistencia.spec.ts`: compara JSON estructuralmente y también conserva el contenido textual exacto, hash, snapshots y ausencia de guardado ante error.
- `form-builder.component.ts` y `form-builder.component.spec.ts`: un snapshot local con rol `CALCULO` no puede convertirse en asociación nueva de captura; se conserva el código anterior, JSON y colección de snapshots.

No se modificaron backend, base de datos, SQL, CI/CD, permisos, seguridad, fórmulas, funciones, parámetros, publicaciones, pins, motor, gestor, renderer, visuales, Issue #64/#66, `main`, producción, respaldo ni MP01.

## Addendum residual COD — selección explícita de catálogos (2026-12-10)

**Autor:** COD / CODEX
**Base funcional:** `11a19d016c61b83f5133835358eddcd6a2e7d8e8`
**SOURCE_CODE_SHA:** `583be44cb37a5152a8ac5d3dd90a50658e18e653`
**EVIDENCE_COMMIT_SHA:** `PENDING_SINGLE_PUSH`
**FINAL_COMMIT_SHA:** `PENDING_SINGLE_PUSH`
**QUALITY_GATE:** `PENDING_GITHUB_ACTIONS` — el Gate `48667704531` queda como antecedente fallido exclusivamente por ocho TS2532.
**Estado:** `READY_FOR_INDEPENDENT_REVIEW`; Issue #65 permanece abierta y Nivel 6 no iniciado.

### Cambios estrictamente limitados

- Se aisló el objeto editable del inspector mediante copias tipadas al crear, seleccionar, confirmar y reordenar campos. El modelo persistido conserva el valor anterior hasta que la transición sea validada; rechazos por catálogo incompatible, biblioteca no verificada, cancelación o conflicto preservan campo, snapshot y JSON previo.
- Se corrigieron los ocho accesos opcionales TS2532 en `form-builder.catalog-source-of-truth.spec.ts` con un helper que comprueba existencia real de `catalogos` y falla explícitamente si el contrato no está presente.
- Se mantuvo la incorporación individual del snapshot elegido y se añadió una regresión de identidad de referencia entre inspector y campo almacenado.
- Se alinearon únicamente dos expectativas obsoletas de asociación automática con el contrato vigente de reutilización voluntaria: selector genérico sin catálogo automático.

### Validación de esta intervención

- Revisión estática focal de `FormBuilderComponent`, `FormBuilderInspectorComponent`, plantilla del inspector, modelos y specs directamente afectados: `PASS`.
- `git diff --check` del delta funcional: `PASS`.
- Builds, lint, pruebas Vitest/E2E, Docker, Oracle XE, SQL/HTTP institucional y Playwright locales: `NO EJECUTADOS POR ORDEN EXPRESA`.
- Resultados históricos 16/16 Oracle XE, 47/47 publicaciones, backend 1548 PASS, E2E 110 PASS/0 FAIL/7 SKIP, 59/59 identidades y 2006/2006 resultados: preservados como evidencia heredada, no reejecutados en esta intervención.

### Protección y siguiente paso

No se modificaron backend, SQL/DBA, motor matemático, gestor central, renderer, CSS, HTML visual, permisos, roles, políticas, Issue #64, `main`, producción, MP01 ni recursos institucionales. GitHub Actions debe ejecutar el nuevo SHA; CHAT debe realizar revisión independiente y Javier+CHAT la UAT visual/funcional. No se cierra la Issue #65 por iniciativa de COD.

**Autor:** COD  
**Fecha local:** 2026-12-07 (America/Tegucigalpa)  
**Rama:** `desarrollo`  
**SOURCE_CODE_SHA:** `efbb9c4eee9983acc535d870083eead58a33029d`  
**EVIDENCE_COMMIT_SHA:** `f2bc90c7e96728d6b1f26fcd1ed98c113b6c0503`
**Estado de intervención:** `PARTIAL — no se promovieron recursos`  
**Issue #65:** abierta; el propietario conserva la publicación del formulario, la evaluación integral y la certificación definitiva.

## Índice de certificación

- `GITHUB_EVIDENCE_INDEX_URL`: [expediente publicado en desarrollo](https://github.com/jmejia31/RIESGO_LAVADO/blob/f2bc90c7e96728d6b1f26fcd1ed98c113b6c0503/docs/certificaciones/ISSUE-65-NIVEL-5-RECURSOS-CALCULO-2026-12-07.md)
- `GITHUB_SIGNOFF_URL`: [Issue #65; aceptación del propietario pendiente](https://github.com/jmejia31/RIESGO_LAVADO/issues/65)
- `GITHUB_REMOTE_VERIFIED`: `YES`; GitHub Contents API devolvió el expediente en `desarrollo`.
- `SOURCE_CODE_SHA`: `efbb9c4eee9983acc535d870083eead58a33029d`
- `EVIDENCE_COMMIT_SHA`: `f2bc90c7e96728d6b1f26fcd1ed98c113b6c0503`
- `SECURITY_SCAN`: `PASS` en el Quality Gate `47793487775` del SHA de código; no se alteraron controles.
- `REVIEW_READY`: `NO`; los puntos funcionales no certificados siguen enumerados en este expediente.

## Alcance y protección

Se ejecutó la inspección del flujo de publicación y la prueba independiente contra el Excel institucional en su ubicación vigente. El workbook se leyó sin modificaciones desde `docs/0. Documentación del Cliente/Matrices de Riesgos.xlsx`; SHA-256 verificado localmente: `5C3FC00864947AFE1E34D3D6FFDFC6DA008EAA3C8F1C6C764161014D5EF9A385`. No se incluyen datos, fórmulas fuente ni filas institucionales en este expediente.

No se ejecutaron DDL/DML institucional, no se cambiaron estados, no se publicaron fórmulas, funciones, parámetros ni MP01, y no se modificó el workbook. No se recrearon los 47 recursos registrados. El Gate del formulario continúa cerrado si sus fórmulas/dependencias no están publicadas y fijadas.

## Evidencia primaria de esta intervención

| Comprobación | Resultado | Alcance demostrado |
| --- | --- | --- |
| Excel institucional, ruta vigente | PASS | Archivo presente, 189,226 bytes; SHA-256 arriba. Solo lectura. |
| `Block5WorkbookFormulaParityTests` Release | `22 PASS / 0 FAIL / 0 SKIP` | El oráculo OpenXML encontró las 34 salidas institucionales y cotejó las 2,006 posiciones de cálculo contra el motor. |
| Suite runtime, gobierno, validación y contrato | `110 PASS / 0 FAIL / 0 SKIP` | Incluye pruebas de `PublicationGate`, pins, aridad, ciclo de vida y rechazo de dependencias inválidas. Son pruebas de código, no lectura del Oracle institucional. |
| Calidad de diff | PASS | `git -c core.whitespace=cr-at-eol diff --check`. |
| Rama y publicación | PASS | `HEAD=origin/desarrollo=efbb9c4eee9983acc535d870083eead58a33029d`, divergencia `0/0`. Commit selectivo `efbb9c4e`. |
| Quality Gate integral | `SUCCESS` | [run 47793487775](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/47793487775), SHA exacto `efbb9c4eee9983acc535d870083eead58a33029d`; 2 jobs y 55 pasos completados, incluidas las pruebas Oracle XE sintéticas. |
| Quality Gate integral | `SUCCESS` | [run 47793487775](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/47793487775), SHA exacto `efbb9c4eee9983acc535d870083eead58a33029d`; 2 jobs y 55 pasos completados. El workflow usó Oracle XE descartable. |

La primera ejecución de la suite enfocada en `Debug` no pudo copiar `RL.API.dll` porque el backend local PID 25292 lo mantenía abierto. Se evitó interrumpirlo y la ejecución `Release` aislada pasó. Esa ejecución no cambió ni reinició la API.

## Hallazgo funcional de publicación

El código comprobado no ofrece actualmente una operación administrativa que publique versiones de recursos de cálculo mediante el único `PublicationGate`:

1. `CalculoConfiguracionController` expone `PATCH formulas/{id}/estado` para el estado del maestro, no para publicar una versión de fórmula.
2. No hay ruta `PATCH` para el estado de una versión de fórmula.
3. Las rutas de estado de versiones de función y parámetro terminan en `ChangeVersionState`; este rechaza `PUBLISHED` con el mensaje “La publicación requiere validación del Publication Gate único”.
4. El `PublicationGate` actual valida expresión y dependencias pinneadas. `VersionedCalculationRuntimeService` lo utiliza al validar la publicación del formulario; no existe un flujo administrativo que materialice la publicación de los recursos.
5. `RL_MR_FORMULA_VERSIONES` no contiene columnas de pinning/snapshot de dependencias. La selección explícita de versiones de función/parámetro y los snapshots de catálogo viven en el JSON de la versión del formulario. No se debe elegir “la última” versión ni inventar persistencia de pins.

Por esas razones, los puntos 30–32 no se ejecutaron: cambiar estados mediante SQL, permitir el `PATCH` actual o añadir una promoción sin una representación durable y auditable de las dependencias incumpliría la gobernanza solicitada. El backend se mantiene fail-closed; no se habilitó una ruta de bypass.

## Resultados por punto

| Punto | Estado | Evidencia / pendiente concreto |
| --- | --- | --- |
| 25 — 34 fórmulas y 2,006 referencias | `PARTIAL` | Paridad calculada Excel↔motor: 2,006/2,006. No se certificaron CLOB, IDs, estado, hashes ni metadatos Oracle por versión. |
| 26 — 10 funciones y argumentos | `NOT_VERIFIED` | Sin lectura actual de los registros Oracle ni contraste de las 10 firmas/argumentos. |
| 27 — 3 parámetros | `NOT_VERIFIED` | Sin lectura actual de valores, versión, estado y hashes Oracle. |
| 28 — catálogos y dependencias | `PARTIAL` | Los tests de gobierno prueban pins sintéticos; no acreditan catálogo físico, snapshot/hashes institucionales ni pins de las 47 versiones reales. |
| 29 — persistencia/reutilización DRAFT | `PARTIAL` | Se reutiliza la evidencia de Gates anteriores, no repetida; no se hizo un recorrido nuevo API+Oracle XE en esta intervención. |
| 30 — validación/publicación administrativa | `BLOCKED_BY_MISSING_FLOW` | No existe operación administrativa de publicación versionada integrada con `PublicationGate`. Hallazgo de código directo descrito arriba. |
| 31 — funciones/parámetros elegibles | `NOT_EXECUTED` | No se cambiaron estados ni se publicó mediante SQL. |
| 32 — 34 fórmulas elegibles | `NOT_EXECUTED` | No se publicaron fórmulas. Sigue faltando selección/persistencia gobernada de dependencias exactas. |

## Estado acumulado

Los expedientes y Gates previos se reutilizan como antecedentes, no se vuelven a presentar como pruebas ejecutadas ahora. Issue #60 permanece parcialmente abierta: Nivel 1 y restauración del snapshot actualizado tienen remanentes; nivel 2 no se aplicó en Oracle institucional; nivel 3 no materializó catálogos institucionales; nivel 4 no acreditó el recorrido completo autenticado 11→12→13 con reinicio de API. Los Gates #62 `47759888538`, #63 `47771549100` y #64 `47785889463` constan `SUCCESS` para sus respectivos SHAs, pero no convierten esos criterios funcionales pendientes en PASS.

| Indicador | Resultado |
| --- | --- |
| Niveles 1–4 acumulados | `PARTIAL` |
| Nivel 5 | `PARTIAL` |
| Publicación de recursos institucionales durante esta intervención | `0` |
| DDL/DML Oracle institucional | `0` |
| Publicación de MP01/formulario | `0` |
| Calidad del SHA de esta intervención | `SUCCESS`, run `47793487775`, SHA exacto verificado |
| Docker/XE | Docker Desktop 4.83.0 / Engine 29.6.2 respondió al CLI elevado; el token normal aún deniega `config.json`/`docker_engine`. El workflow remoto sí ejecutó pruebas en XE descartable. No se creó un contenedor local. |

## Punto de continuación seguro

La publicación requiere primero una ruta administrativa de recursos que reutilice `PublicationGate`, autorice explícitamente la identidad y versione de forma inmutable las dependencias seleccionadas (funciones, parámetros y snapshots de catálogo), registre auditoría transaccional y mantenga DRAFT fuera del runtime. El Gate remoto terminó `SUCCESS` e incluyó XE descartable sintético; no se creó contenedor XE local. Hasta implementar y validar el flujo, conservar los 47 recursos y sus estados actuales, mantener las versiones no ejecutables y no publicar el formulario.

## Límites de esta evidencia

Este expediente certifica resultados de pruebas locales reproducibles, no la identidad ni el contenido actual de Oracle institucional, no la elegibilidad individual de 47 versiones, no una publicación gobernada y no un recorrido integrado del sistema. `REVIEW_READY=NO`; `QUALITY_GATE=SUCCESS` para el SHA de código indicado.

## Addendum de cierre residual — flujo administrativo (COD, 2026-12-07 08:50 -06:00)

**SOURCE_CODE_SHA:** `9f8fd679a7f8a69037b9774d68d5d1ce5a1cd2b6`
**EVIDENCE_COMMIT_SHA:** pendiente de publicación de este addendum.
**Estado:** `PARTIAL`; la implementación del flujo está publicada, pero no se completó la certificación API+Oracle XE ni la publicación de los 47 recursos.

### Cambio publicado

Se añadió el endpoint administrativo `POST /api/matrices-riesgos/configuracion-calculo/recursos/{tipo}/{versionId}/publicar`. La operación exige rol Administrador y auditoría; invoca el `PublicationGate`, valida estado APPROVED y hash esperado, valida la selección explícita de versiones y hashes de dependencias directas y transitivas, y persiste pins inmutables en una transacción antes de hacer elegible la versión. Los reintentos solo se aceptan si coinciden exactamente con los hashes ya fijados. Las rutas de cambio de estado existentes no permiten promover directamente una versión a PUBLISHED.

Se publicaron además las migraciones incrementales 62–64 para la tabla de publicación, dependencias y secuencias, con pre/postchecks, rollback que se niega a retirar datos y triggers de inmutabilidad. La migración, repetición idempotente, postcheck, rollback sobre esquema vacío y rechazo de UPDATE/DELETE se verificaron con fixtures sintéticos en Oracle XE descartable. No se afirma que la transacción del servicio/repositorio haya sido ejecutada de extremo a extremo contra esa XE.

### Evidencia ejecutada en esta intervención

| Comprobación | Resultado |
| --- | --- |
| Pruebas backend focalizadas Release | `48 PASS / 0 FAIL / 0 SKIP` |
| Build backend Release | `0 warnings / 0 errors` |
| Build backend Debug para servicio local | `0 errors`; 580 advertencias de analizadores preexistentes |
| Validador de scripts de base de datos | `PASS` |
| `git diff --check` | `PASS` |
| Migración XE sintética | apply/reapply/postcheck/rollback vacío/reapply: `PASS` |
| Inmutabilidad de pins XE | UPDATE de cabecera y DELETE de dependencia rechazados: `PASS` |
| Servicios locales | API `http://localhost:5043/readyz=200`; frontend `http://localhost:4200=200` |
| Git | Código `9f8fd679...` publicado en `origin/desarrollo`; el expediente documental aún requiere su commit final |
| Quality Gate de este SHA | run [47845881475](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/47845881475), `in_progress` al redactar este addendum; no se declara SUCCESS terminal |
| Oracle XE temporal | el contenedor propio `codex-issue65-xe-20261207` no existe al comprobarlo; no se retiró ningún contenedor ajeno |
| Oracle institucional | `INSTITUTIONAL_DDL_DML=0`; no hubo publicación institucional |

Las paridades aprobadas previamente (2,006 posiciones, 22/22) y las pruebas runtime/gobernanza (110/110) se reutilizan como evidencia anterior y no se repitieron.

### Resultados y límites acumulados

- **P25:** `PARTIAL`: se reutiliza la paridad ya aprobada; identidad, versión, hash y contenido actual de las 34 fórmulas no se contrastaron contra Oracle institucional en esta intervención.
- **P26–27:** `NOT_VERIFIED`: las diez funciones, argumentos y tres parámetros físicos no se leyeron/conciliaron en Oracle institucional.
- **P28–29:** `PARTIAL`: los pins sintéticos y el esquema XE están probados; falta ejecutar la transacción del servicio en una instancia XE con datos sintéticos y demostrar lectura/reutilización durable por API.
- **P30:** `IMPLEMENTED_NOT_E2E_CERTIFIED`: existe endpoint administrativo protegido que integra el Gate y el registro transaccional de pins. Falta una prueba integrada API+XE que demuestre permisos, elegibilidad, rollback, auditoría y relectura de la publicación.
- **P31–32:** `NOT_EXECUTED`: cero funciones, parámetros y fórmulas institucionales fueron publicadas por esta intervención. No se recrearon ni alteraron recursos existentes.
- **Conteo de publicación:** `PUBLISHED_FUNCTIONS=0`, `PUBLISHED_PARAMETERS=0`, `PUBLISHED_FORMULAS=0`, `TOTAL_PUBLISHED_RESOURCES=0` en esta intervención. Los 47 recursos reales no se leyeron ni se publicaron.
- **Niveles 1–4:** se conservan los estados y limitaciones documentados en sus expedientes; los bloqueos acumulados (postcheck estructural institucional, materialización de catálogos y E2E global) impiden afirmar que todas las precondiciones de publicación institucional estén satisfechas. No se modificó Oracle institucional.

`LEVEL_5=PARTIAL`; `ISSUE65=OPEN`; no se publicó MP01 ni se iniciaron los niveles 6–8. El siguiente paso técnico es ejecutar la operación administrativa contra XE sintético real a través de API autenticada, validar la lectura de pins y rollback; solo tras evidenciar niveles acumulados y elegibilidad individual podrá considerarse cualquier publicación institucional con el actor autorizado.

## Addendum — Issue #65, ciclo administrativo versionado (COD, 2026-12-09 07:49 -06:00)

```ini
SOURCE_CODE_SHA=be3264720cd9284a6a9644052029a879001a2bbc
EVIDENCE_COMMIT_SHA=se registra en la bitácora después de publicar
BRANCH=desarrollo
ISSUE64_CONTRACT_FIX=PASS_REUSED_FROM_e59a473e
LOCAL_TESTS=NOT_RUN_BY_ORDER
LOCAL_BUILDS=NOT_RUN_BY_ORDER
LOCAL_ENVIRONMENTS=NOT_PREPARED
INSTITUTIONAL_ORACLE_READS=0
INSTITUTIONAL_ORACLE_DDL_DML=0
INSTITUTIONAL_RESOURCE_PUBLICATION=0
QUALITY_GATE=PENDING_GITHUB_ACTIONS
SECURITY_SCAN=NOT_RUN_FOR_THIS_SHA
OWNER_FUNCTIONAL_ACCEPTANCE=PENDING
CHAT_INDEPENDENT_REVIEW=PENDING
LEVEL_5=IMPLEMENTED_PENDING_EVIDENCE_AND_ACCEPTANCE
ISSUE65=OPEN
LEVEL_6=NOT_STARTED
```

El fix residual de Issue #64 no necesitó otro cambio: `origin/desarrollo` ya contiene `df199310` y `e59a473e`; la aserción contractual espera `SELECT VER_ESTADO,VER_JSON ... FOR UPDATE`, y el test conserva las verificaciones de orden de locks, estado DRAFT, campo y fórmula antes del borrado, y commit/rollback/auditoría. La evidencia del Gate `48307852808` se reutiliza como reportada por la Issue; no se repitió.

### Delta técnico de este SHA

- Se incorporó la transición administrativa de versión de fórmula, con rol Administrador y auditoría, manteniendo bloqueada la promoción directa a `PUBLISHED` fuera del Publication Gate.
- Se aplicó el mismo control administrativo a las transiciones versionadas de funciones y parámetros. La aprobación exige creador distinto; además se comprueba que la revisión y la aprobación correspondan a actores distintos mediante la auditoría de la transición previa. La publicación vuelve a comprobar el actor aprobador y continúa por el Gate/repositorio transaccional existente.
- La administración existente obtiene opciones de dependencias publicadas y revisiones persistidas; la selección de fórmula/función/parámetro envía hash, row-version, motivo y pins explícitos por el servicio existente. La selección de otro recurso limpia el contexto anterior. No se agregó otro gate ni se modificó el motor, y no se publicó ningún recurso real.
- El repositorio consulta el esquema físico compatible de catálogos (`CAT_ID`, `CAT_CODIGO`, `CAT_ACTIVO`) y la última revisión persistida; dejó de requerir `CAT_ESTADO='APPROVED'`, columna ausente del esquema institucional observado. La publicación verifica identidad activa, revisión vigente, snapshot y hashes. Pins extra para funciones nativas/parámetros se rechazan.
- Se añadieron contratos backend y specs Angular para rutas de estado de fórmula, rol, opciones de pins y POST de publicación. **Se añadieron, pero no ejecutaron**, conforme a la orden del propietario.

### Estado de evidencia por criterio

| Criterio | Estado de esta entrega | Evidencia y límite |
|---|---|---|
| 25 — fórmulas | `PARTIAL_REUSED` | Se conserva como antecedente la paridad 22/22 y 2,006/2,006 del expediente/Gate `47793487775`; no se leyó Oracle institucional ni se reconciliaron IDs, CLOB, versiones y hashes actuales. |
| 26 — funciones/argumentos | `NOT_VERIFIED` | No se consultaron registros institucionales ni se ejecutó publicación API+XE. |
| 27 — parámetros | `NOT_VERIFIED` | No se consultaron las tres identidades/versiones/valores actuales de Oracle. |
| 28 — catálogos/dependencias | `IMPLEMENTED_NOT_E2E_VERIFIED` | El código propone revisiones persistidas y valida pins; no se certificaron dependencias reales de las 47 versiones. |
| 29 — persistencia/reutilización | `PARTIAL_REUSED` | No se alteró el flujo existente de borradores. No se ejecutó recorrido API+XE, reinicio ni comprobación física en este SHA. |
| 30 — publicación gobernada | `IMPLEMENTED_NOT_E2E_VERIFIED` | Acción administrativa y ciclo versionado conectados al Publication Gate existente; pruebas añadidas, sin ejecución local ni CI observado. |
| 31 — funciones/parámetros | `NOT_PUBLISHED` | No se publicaron recursos institucionales. |
| 32 — fórmulas | `NOT_PUBLISHED` | No se publicaron recursos institucionales. |

### Verificación y límites

Revisión de código/diff únicamente; `git diff --cached --check` pasó sin errores. No se ejecutaron tests, builds, lint, XE, Docker, Playwright ni suites generales por instrucción expresa. No se realizó lectura Oracle institucional. La corrección del repositorio no certifica que la tabla de revisiones esté instalada en el destino institucional ni que los 47 recursos sean elegibles.

El estado máximo de esta entrega es `READY_FOR_INDEPENDENT_REVIEW` del delta de código, no certificación de 25–32. GitHub Actions debe compilar y ejecutar las pruebas añadidas; CHAT debe revisar ese Gate. Javier/DBA debe aportar la conciliación de solo lectura de identidades, hashes, argumentos y valores y confirmar qué versiones son elegibles. Solo el actor autorizado puede efectuar publicaciones institucionales gobernadas. Los Gates anteriores son antecedentes de sus SHAs, no pruebas de `be3264720cd9284a6a9644052029a879001a2bbc`.

---

## Addendum 2026-12-09 (ANTIG) — Remanentes programables 25–32, pruebas físicas XE en CI y paquete de conciliación institucional

```ini
AUTHOR=ANTIG
BRANCH=desarrollo
BASE_REMOTE_SHA=bf920d36f4027a3a4da25900fd3d38a082872a5b
REMOTE_BACKUP_BRANCH=origin/respaldo/nivel-5-pre-antig-20261209-bf920d36
SOURCE_CODE_SHA=5eda391d096a424d7fc4c51410ed8cf8c7e36599
LOCAL_TESTS=NOT_RUN_BY_ORDER
LOCAL_BUILDS=NOT_RUN_BY_ORDER
LOCAL_ENVIRONMENTS=NOT_PREPARED
INSTITUTIONAL_ORACLE_READS=0
INSTITUTIONAL_ORACLE_DDL_DML=0
INSTITUTIONAL_RESOURCE_PUBLICATION=0
QUALITY_GATE=PENDING_GITHUB_ACTIONS
SECURITY_SCAN=NOT_RUN_FOR_THIS_SHA
OWNER_FUNCTIONAL_ACCEPTANCE=PENDING
CHAT_INDEPENDENT_REVIEW=PENDING
LEVEL_5=PROGRAMMABLE_REMNANTS_COMPLETED_PENDING_CI_AND_INSTITUTIONAL_EXECUTION
ISSUE65=OPEN
LEVEL_6=NOT_STARTED
```

### 1. Defectos corregidos en `SOURCE_CODE_SHA=5eda391d096a424d7fc4c51410ed8cf8c7e36599`

1. **P26 — Contrato unificado de las 10 funciones institucionales y 18 argumentos (sin alterar semilla 25):**
   - `CalculoConfiguracionValidation.cs`: habilitado el tipo `VALUE` estrictamente en contextos nativos autorizados (`LOOKUP_V1` resultado y arg 2 `INPUT`; `IF_V1` ramas `TRUE_VALUE`/`FALSE_VALUE`; `IFERROR_V1` ramas `VALUE`/`FALLBACK`) manteniendo rechazo estricto en funciones compuestas o posiciones arbitrarias. Agregada `ValidatePersistedFunctionVersionForPublication` con verificación exacta byte-a-byte (hash completo + firma histórica compacta + 18 argumentos exactos) para las 10 funciones nativas v1 de `25_carga_formula_institucional_315.sql`, exigiendo formato canónico estricto en cualquier versión nueva o compuesta.
   - `CalculationRuntime.cs`: `NativeFunctionCatalog.MatchesContract` acepta el código histórico `"CATALOG"` (junto a `"CATALOG_CODE"`) únicamente en posición 1 de `LOOKUP` (`TEXT`, requerido, no variádico), rechazando alias arbitrarios.
2. **P27 — Normalización decimal determinista y paridad SHA-256 de los 3 parámetros peso:**
   - `CalculoConfiguracionValidation.cs`, `CalculationRuntimeGovernance.cs`, `CalculoConfiguracionRepository.cs`: introducidas `NormalizeDecimal` y `ComputeParameterHash` (`CultureInfo.InvariantCulture`, eliminación determinista de ceros decimales a la derecha). `0.70m` y `0.7m` producen el mismo SHA-256 `143d1489ed404f91b1e986dbe4cfab1deef58d07f03d241c4963e8e6051d4a76` y `0.15m` produce `352c5d8cd8171821e3393510210b47f820673ea6dfb4d9636b37c905a92154ca`, alineando Oracle `NUMBER(28,10)`, semillas, borrador y `PublicationGate`.
3. **P28 — Integración de `CatalogWorkflowSchema` y eliminación de sustitución silenciosa en memoria:**
   - `CalculoConfiguracionRepository.cs`: `ListarRevisionesCatalogoPersistidasAsync`, `ObtenerRevisionCatalogoPorIdAsync` y `ValidatePublicationDependencyAsync` inspeccionan el esquema real con `CatalogWorkflowSchema.InspectAsync` / `EnsureLibraryAvailable` / `EnsureCatalogRevisionsCompleteAsync` / `EnsureCatalogIdentityConsistencyAsync` (fail-closed ante esquema parcial/inconsistente, modo `Governed` con `CAT_ESTADO='APPROVED'` y `CAT_ROL_SEMANTICO`, modo `BasePersisted` sin consultar `CAT_ESTADO`, unicidad canónica `=1` y exclusión de roles de captura y semánticas incompatibles).
   - `DbDrivenCalculationRuntimeFactory.cs`: eliminada la sustitución silenciosa en memoria de `CAT_NIVEL_RIESGO`; todo catálogo fijado se valida con `ValidateCalculationCatalogSnapshot` (1..9 canónico para `CAT_NIVEL_RIESGO`, enteros no negativos en `CAT_EFECTIVIDAD_NIVEL`, proporciones `[0,1]` en `CAT_EFECTIVIDAD_PORCENTAJE`, etiquetas no vacías en `CAT_EFECTIVIDAD_ESCALA`).
4. **P30.A — Reconciliación durable exacta de reintentos sobre versiones ya `PUBLISHED`:**
   - `CalculoConfiguracionService.cs` y `CalculoConfiguracionRepository.cs`: las versiones ya `PUBLISHED` se encaminan a `VerifyDurableExactRetryAsync` sin reejecutar promoción ni exigir última revisión vigente de catálogos. Se acredita identidad, `HashEsperado`, `VersionRow` original (`previousVersionRow` en `RL_AUDITORIA`), actor, motivo normalizado, cabecera `RL_MR_CALC_PUBLICACIONES`, conjunto exacto de pins en `RL_MR_CALC_PUBLICACION_DEPS` y hash recalculado; si coincide exactamente responde `200` con cero escrituras/auditorías; cualquier divergencia o registro incompleto responde `409 Conflict`.
5. **P30.B — Cierre transitivo durable y preservación de revisiones históricas congeladas:**
   - `ICalculoConfiguracionRepository.cs`, `CalculoConfiguracionService.cs`, `CalculoConfiguracionRepository.cs`: cada dependencia `FUNCTION`/`PARAMETER` se contrasta contra su registro físico durable en `RL_MR_CALC_PUBLICACIONES`/`RL_MR_CALC_PUBLICACION_DEPS` (tanto en servicio como bajo bloqueos en transacción), detectando dependencias faltantes, alteradas o conflictos transitivos, y resolviendo revisiones históricas de catálogos transitivamente congelados (`allowFrozenHistoricalRevision`) sin degradar la exigencia de última revisión vigente para selecciones directas nuevas.
   - Corregido `knownFieldKeys` en `CalculoConfiguracionService.cs` para incluir `InstitutionalCalculationContextKeys.Reserved` y `InstitutionalFormulaReferenceResolver.ExpandAllowedNames(...)`, destrabando la validación de las 11 fórmulas oficiales que referencian `frecuencia`, `impacto`, `control_preventivo/detectivo/correctivo` y `riesgo_inherente_descripcion`.
6. **P30.C — Endurecimiento UI existente `configuracion-calculo` (sin rediseño ni wizard nuevo):**
   - `configuracion-calculo.component.ts/.html/.spec.ts`: protegida contra doble clic, respuestas obsoletas de detalle/dependencias (`solicitudDetalleSeq`, `solicitudPublicacionSeq`), cambio de selección o cancelación durante la carga/confirmación (`cancelarPublicacion()`, `cargandoDependencias`) y conservación de estado `APPROVED` ante fallo del servidor.
7. **P30.D / P31 / P32 — Compatibilidad `CK_RL_AUD_ACCION`, precheck de esquema de pins y cobertura CI física:**
   - `CalculoConfiguracionRepository.cs`: corregido `AUD_ACCION` de `"PUBLISH"` (que violaba `CK_RL_AUD_ACCION` en `RL_AUDITORIA`) a `"UPDATE"` registrando `"accionNegocio": "PUBLISH"`, `previousVersionRow`, `versionRow`, `publicationId`, `hash`, `dependencyHash` y `motivo` en `AUD_DATOS_NVO`. Añadido `EnsurePublicationPinsSchemaReadyAsync` de solo lectura (2 tablas, 20 columnas, 2 secuencias, 2 triggers habilitados; cero auto-DDL).
   - Añadidos tests unitarios/contrato (`CalculoConfiguracionContractTests.cs`, `CalculoConfiguracionValidationTests.cs`, `CalculationRuntimeTests.cs`, `CalculoConfiguracionPublicationTests.cs`) y suite física API + Repositorio + Auditoría + Oracle XE aislado (`CalculoConfiguracionPublicationOracleIntegrationTests.cs`) cableada como paso bloqueante en `.github/workflows/quality-gates.yml`.

### 2. Estado de evidencia por criterio (25–32)

| Criterio | Estado tras `5eda391d` | Evidencia y límite real |
|---|---|---|
| 25 — 34 fórmulas | `PROGRAMMABLE_READY_PENDING_CI_AND_ORACLE_CONCILIATION` | Paridad 22/22 y 2,006/2,006 heredada (`47793487775`); paquete de conciliación solo lectura (`65_*.sql`) y prueba XE física listos para CI y ejecución DBA. |
| 26 — 10 funciones / 18 args | `PROGRAMMABLE_READY_PENDING_CI_AND_ORACLE_CONCILIATION` | Compatibilidad exacta de firmas históricas + `VALUE` + `LOOKUP.CATALOG` implementada y cubierta en pruebas unitarias y XE de CI; pendiente ejecución CI y lectura institucional. |
| 27 — 3 parámetros peso | `PROGRAMMABLE_READY_PENDING_CI_AND_ORACLE_CONCILIATION` | Normalización decimal determinista (`0.70`→`0.7`) alineada con semilla 25 y `PublicationGate`; pendiente ejecución CI y conciliación institucional. |
| 28 — catálogos / dependencias | `PROGRAMMABLE_READY_PENDING_CI_AND_INSTITUTIONAL_DECISION` | `CatalogWorkflowSchema` dual (`BasePersisted`/`Governed`, fail-closed parcial), validación semántica estricta y sin sustitución en memoria; pendiente materialización gobernada de los 4 catálogos de cálculo en Oracle institucional. |
| 29 — borradores / persistencia | `PROGRAMMABLE_READY_PENDING_CI` | Flujo de borradores preservado y cubierto en prueba física API+XE de CI (`DRAFT`/`IN_REVIEW`/`APPROVED`/reapertura/`409` concurrencia/auditoría); pendiente corrida CI. |
| 30 — publicación gobernada (A/B/C/D) | `PROGRAMMABLE_READY_PENDING_CI_AND_UAT` | Reintento durable exacto, cierre transitivo con históricos congelados, endurecimiento UI, `CK_RL_AUD_ACCION` (`UPDATE`+`accionNegocio=PUBLISH`) y rollback físico por fallo de auditoría cubiertos para CI; pendiente CI y UAT visual de Javier. |
| 31 — publicación 10 funciones + 3 parámetros | `NOT_PUBLISHED_INSTITUTIONALLY` | Cubierto sintéticamente 13/13 en XE de CI; cero publicaciones institucionales (reservado a Javier/operación autorizada). |
| 32 — publicación 34 fórmulas | `NOT_PUBLISHED_INSTITUTIONALLY` | Cubierto sintéticamente 34/34 (total 47/47) en XE de CI; cero publicaciones institucionales (reservado a Javier/operación autorizada). |

---

### 3. Entregable 4 — Paquete de conciliación institucional, matriz 47 recursos, orden topológico y propuesta P28

#### 3.1 Script único de solo lectura Oracle 11g (Javier/DBA)

- Script versionado: `database/19_matrices_riesgos/transicion/65_conciliacion_y_postcheck_nivel5_solo_lectura.sql` (estrictamente `SELECT` + `DBMS_OUTPUT`, cero DDL/DML/`COMMIT`/`ROLLBACK`/`NEXTVAL`, directivas `WHENEVER SQLERROR EXIT SQL.SQLCODE` y `WHENEVER OSERROR EXIT FAILURE`).
- **Procedimiento de conciliación CLOB y SHA-256 UTF-8 (sin truncamiento):**
  1. Ejecutar el script con `SPOOL conciliacion_nivel5_real.txt` bajo el esquema institucional autorizado (`RIESGO_LAVADO`).
  2. La Sección A verifica el estado real de las 8 tablas de cálculo, el esquema de pins `62–63` (2 tablas, 20 columnas, 2 secuencias, 2 triggers habilitados), el modo de `CatalogWorkflowSchema` (`BASE_PERSISTED`/`GOVERNED`/`INCONSISTENT`), la unicidad canónica de catálogos y `CK_RL_AUD_ACCION`.
  3. Las Secciones B1–B4 exportan los 47 registros y 18 argumentos, fragmentando íntegramente `FUV_SIGNATURE_JSON` (`FN_SIG_BEGIN`/`CHUNK`/`END`) y `FOV_EXPRESION` (`FOR_EXPR_BEGIN`/`CHUNK`/`END`) en bloques de 1,000 caracteres sin truncamiento. Al reconstruir cada CLOB en UTF-8 y calcular:
     - Función: `SHA256(FUV_TIPO + "|" + UPPER(FUV_TIPO_RESULTADO) + "|" + NVL(FUV_HANDLER_KEY,'') + "|" + NVL(FUV_DEFINICION_DSL,'') + "|" + FUV_SIGNATURE_JSON)`
     - Parámetro: `SHA256('{"type":"DECIMAL","ValorEntero":null,"ValorDecimal":' + val_sin_ceros_finales + ',"ValorBooleano":null,"ValorTexto":null,"ValorFecha":null}')`
     - Fórmula: `SHA256(TRIM(FOV_EXPRESION) + "|" + UPPER(FOV_TIPO_RESULTADO))`
     el hash recalculado debe coincidir exactamente con la columna `*_HASH` y con la tabla de la sección 3.3.
  4. La Sección D sirve también como **postcheck post-publicación** sin asumir `DRAFT`: admite `DRAFT`, `IN_REVIEW`, `APPROVED`, `PUBLISHED`, `RETIRED`, `ARCHIVED` y valida que cada versión `PUBLISHED` posea cabecera íntegra en `RL_MR_CALC_PUBLICACIONES`, sus pins en `RL_MR_CALC_PUBLICACION_DEPS` y auditoría `UPDATE`/`accionNegocio="PUBLISH"` en `RL_AUDITORIA`.

#### 3.2 Orden topológico obligatorio de publicación (47 recursos + 4 catálogos P28)

1. **Precondición estructural (DBA autorizado, ventana controlada):** aplicar `database/19_matrices_riesgos/transicion/62_apply_resource_publication_pins.sql` (ejecuta precheck `62` y postcheck `63`) y confirmar `PINS_SCHEMA_READY=YES` en el script `65`.
2. **Precondición P28 (catálogos de cálculo):** materializar/aprobar los 4 catálogos de cálculo (`CAT_NIVEL_RIESGO`, `CAT_EFECTIVIDAD_ESCALA`, `CAT_EFECTIVIDAD_NIVEL`, `CAT_EFECTIVIDAD_PORCENTAJE`) como catálogos activos con revisión persistida íntegra y rol de cálculo, sin alterar los 11 catálogos de captura existentes.
3. **Fase 1 — 13 recursos base sin dependencias (`Dependencias = []`, orden indiferente entre sí):**
   - 10 funciones nativas: `IF`, `IFERROR`, `ROUND`, `ROUNDDOWN`, `MAX`, `MIN`, `MOD`, `OR`, `AND`, `LOOKUP`.
   - 3 parámetros de peso: `PESO_PREVENTIVO` (`0.70`), `PESO_DETECTIVO` (`0.15`), `PESO_CORRECTIVO` (`0.15`).
   - Cada recurso recorre `DRAFT -> IN_REVIEW` (Admin A) `-> APPROVED` (Admin B distinto del creador y de Admin A) `-> PUBLISHED` vía Publication Gate (Admin C distinto de Admin B).
4. **Fase 2 — 34 fórmulas institucionales (`F01`–`F34`, tras completar Fase 1 y P28):**
   - Todas las fórmulas referencian únicamente funciones nativas de Fase 1, parámetros de Fase 1 (`F09`) y catálogos de cálculo P28 (`F02`, `F03`–`F08`, `F14`), más campos/variables de contexto. Pueden publicarse en orden `F01`→`F34` usando exactamente los pins de la tabla 3.3.

#### 3.3 Matriz completa de conciliación de los 47 recursos (semilla 25 vs dato real pendiente de Javier/DBA)

##### A. 10 Funciones nativas (18 argumentos totales)

| # | Tipo | Código | Versión / Handler | Resultado | SHA-256 esperado (semilla 25) | Argumentos esperados (`pos:cod:tipo`) | Dependencias | Orden | Dato real Oracle (Javier/DBA) |
|---|---|---|---|---|---|---|---|---|---|
| F01 | `FUNCTION` | `IF` | v1 (`IF_V1`) | `DECIMAL` | `9f3ed01e28f8a0186af06d4593c547d1fbbf8d5aad7d3715acc47cd4ec74cce5` | `1:CONDITION:BOOLEAN, 2:TRUE_VALUE:DECIMAL, 3:FALSE_VALUE:DECIMAL` | `Ninguna` | `Fase 1` | _Pendiente Oracle (Javier/DBA)_ |
| F02 | `FUNCTION` | `IFERROR` | v1 (`IFERROR_V1`) | `DECIMAL` | `64773a17625b23dd78f0b793870d03bf39b6557b4229421143f34c92373da91e` | `1:VALUE:DECIMAL, 2:FALLBACK:DECIMAL` | `Ninguna` | `Fase 1` | _Pendiente Oracle (Javier/DBA)_ |
| F03 | `FUNCTION` | `ROUND` | v1 (`ROUND_V1`) | `DECIMAL` | `f5f79bf4c6c82242296087f0f380066b0424be21bfb1550f89e412c8af7e7b19` | `1:VALUE:DECIMAL, 2:DIGITS:INTEGER` | `Ninguna` | `Fase 1` | _Pendiente Oracle (Javier/DBA)_ |
| F04 | `FUNCTION` | `ROUNDDOWN` | v1 (`ROUNDDOWN_V1`) | `DECIMAL` | `033e03ffab642f7d213c3222954979f5b9a6870bf345dee0fe90eef1f62fac88` | `1:VALUE:DECIMAL, 2:DIGITS:INTEGER` | `Ninguna` | `Fase 1` | _Pendiente Oracle (Javier/DBA)_ |
| F05 | `FUNCTION` | `MAX` | v1 (`MAX_V1`) | `DECIMAL` | `8330ba1d886ada42be00159254588d383d263bcc78236f49cbaf9deb99a871d0` | `1:VALUES:DECIMAL*` | `Ninguna` | `Fase 1` | _Pendiente Oracle (Javier/DBA)_ |
| F06 | `FUNCTION` | `MIN` | v1 (`MIN_V1`) | `DECIMAL` | `fcdb1eacde731f2e4d15d9f23839a326b20d3ec538dccbcae3083c01eac5143d` | `1:VALUES:DECIMAL*` | `Ninguna` | `Fase 1` | _Pendiente Oracle (Javier/DBA)_ |
| F07 | `FUNCTION` | `MOD` | v1 (`MOD_V1`) | `DECIMAL` | `2b66d28d9d96a66a8514684f0440a3d3335a988d0b3e7fee18fbc96f6e661817` | `1:VALUE:DECIMAL, 2:DIVISOR:DECIMAL` | `Ninguna` | `Fase 1` | _Pendiente Oracle (Javier/DBA)_ |
| F08 | `FUNCTION` | `OR` | v1 (`OR_V1`) | `BOOLEAN` | `f95176a968ca3bb693b978c7a70ace4bd2e8de4d7208eaa073e04b2fe9dd4da0` | `1:VALUES:BOOLEAN*` | `Ninguna` | `Fase 1` | _Pendiente Oracle (Javier/DBA)_ |
| F09 | `FUNCTION` | `AND` | v1 (`AND_V1`) | `BOOLEAN` | `248c542f72b5898e7258fad9239d1a2fcaf8b179100d88d43438ad6951a0523f` | `1:VALUES:BOOLEAN*` | `Ninguna` | `Fase 1` | _Pendiente Oracle (Javier/DBA)_ |
| F10 | `FUNCTION` | `LOOKUP` | v1 (`LOOKUP_V1`) | `VALUE` | `4d8c042bd06b24c8a0e77b394fb8e9dceeabd9ea172dcd83ea03d2679389139b` | `1:CATALOG:TEXT, 2:INPUT:VALUE, 3:RESULT_FIELD:TEXT?` | `Ninguna` | `Fase 1` | _Pendiente Oracle (Javier/DBA)_ |

##### B. 3 Parámetros de cálculo (pesos)

| # | Tipo | Código | Versión / Valor | Tipo dato | SHA-256 esperado (semilla 25) | Valor normalizado | Dependencias | Orden | Dato real Oracle (Javier/DBA) |
|---|---|---|---|---|---|---|---|---|---|
| P01 | `PARAMETER` | `PESO_PREVENTIVO` | v1 (`0.70`) | `DECIMAL` | `143d1489ed404f91b1e986dbe4cfab1deef58d07f03d241c4963e8e6051d4a76` | `DECIMAL=0.70` | `Ninguna` | `Fase 1` | _Pendiente Oracle (Javier/DBA)_ |
| P02 | `PARAMETER` | `PESO_DETECTIVO` | v1 (`0.15`) | `DECIMAL` | `352c5d8cd8171821e3393510210b47f820673ea6dfb4d9636b37c905a92154ca` | `DECIMAL=0.15` | `Ninguna` | `Fase 1` | _Pendiente Oracle (Javier/DBA)_ |
| P03 | `PARAMETER` | `PESO_CORRECTIVO` | v1 (`0.15`) | `DECIMAL` | `352c5d8cd8171821e3393510210b47f820673ea6dfb4d9636b37c905a92154ca` | `DECIMAL=0.15` | `Ninguna` | `Fase 1` | _Pendiente Oracle (Javier/DBA)_ |

##### C. 34 Fórmulas institucionales

| # | Tipo | Código | Celda fuente | Resultado | SHA-256 esperado (semilla 25) | Dependencias directas exactas (pins) | Orden | Dato real Oracle (Javier/DBA) |
|---|---|---|---|---|---|---|---|---|
| 01 | `FORMULA` | `F01_VALOR_RIESGO_INHERENTE` | `Matriz Consolidada!L2` | `DECIMAL` | `4d18e5b0def31fe31cb2a130fd9a6c4987d4622548c3e0c0226e2f9ca3079b76` | `FN: IF` | `Fase 2` | _Pendiente Oracle (Javier/DBA)_ |
| 02 | `FORMULA` | `F02_NIVEL_RIESGO_INHERENTE` | `Matriz Consolidada!M2` | `TEXT` | `e8b622e7a2e9b6aaeeeb4ab6cbbafd2bd4089cb81239a9c5819cfdca799637f4` | `FN: IFERROR, LOOKUP; CAT: CAT_NIVEL_RIESGO` | `Fase 2` | _Pendiente Oracle (Javier/DBA)_ |
| 03 | `FORMULA` | `F03_NIVEL_CONTROL_PREVENTIVO` | `Matriz Consolidada!V2` | `DECIMAL` | `4ab2bb371650334a4a4956ccbafa77c55e3f42ee871744272c0c7077041c1bfc` | `FN: IFERROR, LOOKUP; CAT: CAT_EFECTIVIDAD_NIVEL` | `Fase 2` | _Pendiente Oracle (Javier/DBA)_ |
| 04 | `FORMULA` | `F04_PORCENTAJE_CONTROL_PREVENTIVO` | `Matriz Consolidada!W2` | `DECIMAL` | `df068525ab4d9261cabf30e7e01b078b16ffb51134aba6526bf6e0299c768c76` | `FN: IFERROR, LOOKUP; CAT: CAT_EFECTIVIDAD_PORCENTAJE` | `Fase 2` | _Pendiente Oracle (Javier/DBA)_ |
| 05 | `FORMULA` | `F05_NIVEL_CONTROL_DETECTIVO` | `Matriz Consolidada!Z2` | `DECIMAL` | `aba136e7bd6b10955a29d574d22c96f0737422e73acda2c4b375f07b7f4c4de3` | `FN: IFERROR, LOOKUP; CAT: CAT_EFECTIVIDAD_NIVEL` | `Fase 2` | _Pendiente Oracle (Javier/DBA)_ |
| 06 | `FORMULA` | `F06_PORCENTAJE_CONTROL_DETECTIVO` | `Matriz Consolidada!AA2` | `DECIMAL` | `c4b13375f90d5915c7d5b44df87f7bbf1a475ec2e2bc260b2f95cae8c57facf0` | `FN: IFERROR, LOOKUP; CAT: CAT_EFECTIVIDAD_PORCENTAJE` | `Fase 2` | _Pendiente Oracle (Javier/DBA)_ |
| 07 | `FORMULA` | `F07_NIVEL_CONTROL_CORRECTIVO` | `Matriz Consolidada!AD2` | `DECIMAL` | `6b10a89e4bbd6dd8ee872e0d9e5c3392dbd545b5ef6f41095a32e491941ca26d` | `FN: IFERROR, LOOKUP; CAT: CAT_EFECTIVIDAD_NIVEL` | `Fase 2` | _Pendiente Oracle (Javier/DBA)_ |
| 08 | `FORMULA` | `F08_PORCENTAJE_CONTROL_CORRECTIVO` | `Matriz Consolidada!AE2` | `DECIMAL` | `cb7756582716adee8e61d41af22565d078cc2e57ece722f8b245f6a7f13097fe` | `FN: IFERROR, LOOKUP; CAT: CAT_EFECTIVIDAD_PORCENTAJE` | `Fase 2` | _Pendiente Oracle (Javier/DBA)_ |
| 09 | `FORMULA` | `F09_EFECTIVIDAD_TOTAL_PONDERADA` | `Matriz Consolidada!AG2` | `DECIMAL` | `c6a70b2ef9a27b61bcfff37f730c1ab95b4655b57ef9bb48a9dfbaeeda628ebc` | `FN: AND, IF; PAR: PESO_CORRECTIVO, PESO_DETECTIVO, PESO_PREVENTIVO` | `Fase 2` | _Pendiente Oracle (Javier/DBA)_ |
| 10 | `FORMULA` | `F10_RIESGO_RESIDUAL_DESCRIPCION` | `Matriz Consolidada!AH2` | `TEXT` | `fa18c6ecf6db6a55883c88d3374e7f29609066c6aa7e34b3cb1c3d5dd4d5eb24` | `FN: IF` | `Fase 2` | _Pendiente Oracle (Javier/DBA)_ |
| 11 | `FORMULA` | `F11_FRECUENCIA_RESIDUAL` | `Matriz Consolidada!AI2` | `DECIMAL` | `090bee0e85550f4ce01c60d26082cf87a59f634e317bc7b0767c6ec174136271` | `FN: IF, IFERROR, MIN, OR` | `Fase 2` | _Pendiente Oracle (Javier/DBA)_ |
| 12 | `FORMULA` | `F12_IMPACTO_RESIDUAL` | `Matriz Consolidada!AJ2` | `DECIMAL` | `b4371b28486ad3906890bdb7678ca0d494bdf5e6ab6668c37ce7b05e3a6397b0` | `FN: IF, IFERROR, MIN, OR` | `Fase 2` | _Pendiente Oracle (Javier/DBA)_ |
| 13 | `FORMULA` | `F13_VALOR_RIESGO_RESIDUAL` | `Matriz Consolidada!AK2` | `DECIMAL` | `f6848c9bb59c11c853cd0e592768d4fc4206803d09f80786b7853ac8c4732977` | `FN: IFERROR, MAX, ROUND` | `Fase 2` | _Pendiente Oracle (Javier/DBA)_ |
| 14 | `FORMULA` | `F14_NIVEL_RIESGO_RESIDUAL` | `Matriz Consolidada!AL2` | `TEXT` | `4c60cce6797ede52f926f1508d21dfaa0b326bef9df20464f775d10061f95cae` | `FN: IFERROR, LOOKUP; CAT: CAT_NIVEL_RIESGO` | `Fase 2` | _Pendiente Oracle (Javier/DBA)_ |
| 15 | `FORMULA` | `F15_FRECUENCIA_RESIDUAL_AUX` | `Matriz Consolidada!AX2` | `DECIMAL` | `53c5cdf1f3cb537471f620ffa2ab0820dca063d609586d76b574ffb288517226` | `FN: IFERROR` | `Fase 2` | _Pendiente Oracle (Javier/DBA)_ |
| 16 | `FORMULA` | `F16_IMPACTO_RESIDUAL_AUX` | `Matriz Consolidada!AY2` | `DECIMAL` | `3846ff70e3887a79c2a66b99c9ee731db4aad812f85cc5f0153d18dd3637c6d9` | `FN: IFERROR` | `Fase 2` | _Pendiente Oracle (Javier/DBA)_ |
| 17 | `FORMULA` | `F17_SUMA_RESIDUAL_REDONDEADA_AUX` | `Matriz Consolidada!AZ2` | `DECIMAL` | `29231b5f2060a265fc8e7826bea77c8932aef8caee71477d0a07a2b710b78d3b` | `FN: IFERROR` | `Fase 2` | _Pendiente Oracle (Javier/DBA)_ |
| 18 | `FORMULA` | `F18_F_BASE_AUX` | `Matriz Consolidada!BA2` | `DECIMAL` | `93d3722c8433cecc920df12826e11c2ba336040eb937b80b79ba35e8be06005e` | `FN: IFERROR, MAX, ROUNDDOWN` | `Fase 2` | _Pendiente Oracle (Javier/DBA)_ |
| 19 | `FORMULA` | `F19_I_BASE_AUX` | `Matriz Consolidada!BB2` | `DECIMAL` | `efe5cd2e3a144168da27007151da7bf33beeb7c077fa3e14875e9835cd1d96a9` | `FN: IFERROR, MAX, ROUNDDOWN` | `Fase 2` | _Pendiente Oracle (Javier/DBA)_ |
| 20 | `FORMULA` | `F20_TOPE_F_AUX` | `Matriz Consolidada!BC2` | `DECIMAL` | `a4440bc9fedafbf9d7599e1b8958b6286b50cb672e1e2bab4b9ea550056bb76b` | `FN: IF` | `Fase 2` | _Pendiente Oracle (Javier/DBA)_ |
| 21 | `FORMULA` | `F21_TOPE_I_AUX` | `Matriz Consolidada!BD2` | `DECIMAL` | `c2b5422891e028690d6d965372c3d0b1b70a0dd0c49c6d37003b454eff884982` | `FN: IF` | `Fase 2` | _Pendiente Oracle (Javier/DBA)_ |
| 22 | `FORMULA` | `F22_CAPACIDAD_F_AUX` | `Matriz Consolidada!BE2` | `DECIMAL` | `e17b6e298e6e900bbdff5a87faba5eefcef2f1d64d09d244be8fa6c910dcd871` | `FN: IF, MAX, OR` | `Fase 2` | _Pendiente Oracle (Javier/DBA)_ |
| 23 | `FORMULA` | `F23_CAPACIDAD_I_AUX` | `Matriz Consolidada!BF2` | `DECIMAL` | `6b6043e35ca0df3e54eccad0b931f56a17bf4a79fd819d8a048e6c10a23e6244` | `FN: IF, MAX, OR` | `Fase 2` | _Pendiente Oracle (Javier/DBA)_ |
| 24 | `FORMULA` | `F24_RESTO_AUX` | `Matriz Consolidada!BG2` | `DECIMAL` | `3ce9b2228b152340b86a06fc714feb929496343f2841a38128183349bafce35c` | `FN: IF, MAX, OR` | `Fase 2` | _Pendiente Oracle (Javier/DBA)_ |
| 25 | `FORMULA` | `F25_PREFIERE_I_AUX` | `Matriz Consolidada!BH2` | `DECIMAL` | `bee24640968d48ca2ad88ee9a1701d4147a43b14ce565d25a5171f823c674451` | `FN: IF, MOD, OR` | `Fase 2` | _Pendiente Oracle (Javier/DBA)_ |
| 26 | `FORMULA` | `F26_INCREMENTO_I_AUX` | `Matriz Consolidada!BI2` | `DECIMAL` | `6c56d0746308ce4feb55dce02f89a707778f52b60f9c2c3567ceff53d2ec53a1` | `FN: IF, MIN, OR` | `Fase 2` | _Pendiente Oracle (Javier/DBA)_ |
| 27 | `FORMULA` | `F27_INCREMENTO_F_AUX` | `Matriz Consolidada!BJ2` | `DECIMAL` | `a13de9cd39f2e89f2439a4ff64544d9d747a07c0205831b6085134b267255121` | `FN: IF, MAX, MIN, OR` | `Fase 2` | _Pendiente Oracle (Javier/DBA)_ |
| 28 | `FORMULA` | `F28_VALOR_RIESGO_RESIDUAL_AUX` | `Matriz Consolidada!BK2` | `DECIMAL` | `0cbe76a06c29252c7947fbd004998b92871a85ed612e525b3fe366cdb414bd26` | `FN: IFERROR, MAX, ROUND` | `Fase 2` | _Pendiente Oracle (Javier/DBA)_ |
| 29 | `FORMULA` | `F29_VERIFICACION_RIESGO_RESIDUAL` | `Matriz Consolidada!BL2` | `DECIMAL` | `26458fbc1dbe6213aaf0991d4e94979798c5ed7dd60d2e35e7bfb6b2fd44cd1c` | `FN: IFERROR` | `Fase 2` | _Pendiente Oracle (Javier/DBA)_ |
| 30 | `FORMULA` | `F30_VRR_2` | `Matriz Consolidada!BM2` | `DECIMAL` | `7d5d5f18438b5164beb90e20b71d3d78fd07e28272d6c4b9d546159653978982` | `FN: IFERROR` | `Fase 2` | _Pendiente Oracle (Javier/DBA)_ |
| 31 | `FORMULA` | `F31_VERIFICAR_VRR_2` | `Matriz Consolidada!BN2` | `DECIMAL` | `3987d16696bce41f691c4a52899f1b4b635a4910bc16dd11feade2b5479e07c2` | `FN: IFERROR` | `Fase 2` | _Pendiente Oracle (Javier/DBA)_ |
| 32 | `FORMULA` | `F32_VERIFICAR_FRECUENCIA` | `Matriz Consolidada!BO2` | `DECIMAL` | `6d8e37f04cd007fae24f5ce872d0e5a72ffe42248f2ef04d67a09e4422c850cb` | `FN: IFERROR` | `Fase 2` | _Pendiente Oracle (Javier/DBA)_ |
| 33 | `FORMULA` | `F33_VERIFICAR_IMPACTO` | `Matriz Consolidada!BP2` | `DECIMAL` | `b30444a0cdd1ffaa0b4cde7a1b54e51cba97eccc584104bd42ea51aead6cc6ab` | `FN: IFERROR` | `Fase 2` | _Pendiente Oracle (Javier/DBA)_ |
| 34 | `FORMULA` | `F34_DIFERENCIA_VRI_VRR` | `Matriz Consolidada!BQ2` | `DECIMAL` | `6267d4721727998c131b463adef6a58eafda2e91129b683997cf88fd83310527` | `FN: IFERROR` | `Fase 2` | _Pendiente Oracle (Javier/DBA)_ |

#### 3.4 Propuesta técnica P28 — Materialización controlada de los 4 catálogos de cálculo

Los 11 catálogos de captura recuperados en Nivel 3 (`MR_*`) deben permanecer intactos y excluidos como dependencias de cálculo por rol semántico. Para habilitar `F02`, `F03`–`F08` y `F14` con trazabilidad real y sin sustitución en memoria, se requiere materializar en `RL_MR_CATALOGOS` + `RL_MR_CATALOGOS_REVISIONES` (y sus elementos en `RL_MR_ELEMENTOS_CATALOGO`) exactamente los 4 catálogos canónicos definidos en `backend/RL.API/Features/MatricesRiesgos/Contracts/matriz_riesgos_catalogos_manifest.json` y `MatrizRiesgosCatalogoCanonico`:

- **`CAT_NIVEL_RIESGO`** (`9` elementos activos, rol sugerido `CALCULO`): `1`→`Bajo`, `2`→`Bajo`, `3`→`Bajo`, `4`→`Medio`, `5`→`Medio`, `6`→`Medio`, `7`→`Alto`, `8`→`Alto`, `9`→`Alto`
- **`CAT_EFECTIVIDAD_ESCALA`** (`6` elementos activos, rol sugerido `CALCULO`): `Inexistente`→`Inexistente`, `Inefectivo`→`Inefectivo`, `Razonable`→`Razonable`, `Parcialmente Efectivo`→`Parcialmente Efectivo`, `Moderado`→`Moderado`, `Alta Efectividad`→`Alta Efectividad`
- **`CAT_EFECTIVIDAD_NIVEL`** (`6` elementos activos, rol sugerido `CALCULO`): `Inexistente`→`0`, `Inefectivo`→`1`, `Razonable`→`2`, `Parcialmente Efectivo`→`3`, `Moderado`→`4`, `Alta Efectividad`→`5`
- **`CAT_EFECTIVIDAD_PORCENTAJE`** (`6` elementos activos, rol sugerido `CALCULO`): `Inexistente`→`0`, `Inefectivo`→`0`, `Razonable`→`0.3`, `Parcialmente Efectivo`→`0.5`, `Moderado`→`0.85`, `Alta Efectividad`→`0.9`

- **Restricción de seguridad:** si en Oracle institucional existiera un `CAT_NIVEL_RIESGO` heredado de 4 niveles (`Bajo`/`Medio`/`Alto`/`Crítico`), no debe sobrescribirse silenciosamente ni usarse para cálculo; el código lo excluye/rechaza en modo fail-closed hasta su conciliación gobernada con los 9 niveles canónicos (`1..9`).
- **Precondición operativa:** esta materialización no ha sido ejecutada ni generada como DML automático en esta intervención; requiere validación previa del reporte del script `65` por Javier/DBA y aprobación explícita de CHAT/Javier antes de cualquier escritura en Oracle institucional.

### 4. Acciones institucionales concretas pendientes (Javier / DBA / CHAT)

1. **GitHub Actions (automático sobre `5eda391d`):** verificar compilación Release, suite backend, suite Angular (incluyendo specs endurecidos de `configuracion-calculo`), validadores y el nuevo paso bloqueante `Certify Issue 65 Level 5 calculation governance and 47-resource publication against disposable Oracle XE` (`47/47`, reintento exacto, pin transitivo histórico congelado, rollback por auditoría, triggers de inmutabilidad y modos `BasePersisted`/`Governed`/parcial).
2. **Javier / DBA (solo lectura inmediata):** ejecutar `database/19_matrices_riesgos/transicion/65_conciliacion_y_postcheck_nivel5_solo_lectura.sql` sobre Oracle institucional y adjuntar la salida sanitizada en Issue #65 para llenar la columna `Dato real Oracle` de los 47 recursos, verificar los 4 catálogos P28 y confirmar `PINS_SCHEMA_READY`.
3. **Javier / DBA (tras visto bueno de conciliación):** aplicar en ventana autorizada `62_apply_resource_publication_pins.sql` (con precheck `62` y postcheck `63`) y definir la materialización gobernada de los 4 catálogos de cálculo P28.
4. **Javier (aceptación funcional y visual + publicación real):** con actores administrativos distintos (`creador != revisor != aprobador != publicador`), probar la UI `configuracion-calculo` y ejecutar la publicación gobernada real en orden Fase 1 (13 recursos base) → Fase 2 (34 fórmulas), cerrando con una nueva lectura de la Sección D del script `65`.
5. **CHAT:** realizar revisión independiente del Quality Gate del SHA publicado y del paquete de conciliación antes de certificar Nivel 5 o cerrar Issue #65.

---

## Addendum N5-NOM — Normalización definitiva de nomenclatura en código fuente (2026-12-09 — ANTIG)

- **Base verificada:** `9efe8c8bbec46c6e6c9460914d2ff2cf4d13c376` (Quality Gate `48404802758` `SUCCESS`), respaldo remoto `origin/respaldo/nivel-5-pre-antig-20261209-bf920d36` (`bf920d36`) preservado.
- **Evidencia aportada por Javier (NO repetida ni ejecutada por ANTIG):** 47/47 recursos institucionales publicados, 34 nombres normalizados vía API (`F34 = Diferencia entre el VRI-VRR`), borrador ID 96 normalizado (20/20 campos bloque 5, 6/6 títulos, 80 campos).
- **Commit funcional (`SOURCE_CODE_SHA`):** `664427db028216449467437c82bb3d320582ba11`.

### Matriz por capa (N5.6)

| Capa | Archivo | Origen de nombres | Consumidores | Casos nuevos vs históricos | Pruebas incorporadas |
|---|---|---|---|---|---|
| Seed Oracle | `database/19_matrices_riesgos/transicion/25_carga_formula_institucional_315.sql` | `institutional_formula_name(p_code)` (34/34 N1, fail-closed `-20966` en código desconocido) | Futuras instalaciones / Oracle XE CI | Solo `INSERT` de maestro nuevo (`v_count = 0`); reejecución preserva `FOR_NOMBRE` personalizado y contrato de versión/hash | `CalculoConfiguracionPublicationOracleIntegrationTests.VerifySeed25NomenclatureAndIdempotencyAsync` (`ISSUE65_XE_N5_NOM_SEED_34=PASS`) |
| Resolvedor fórmulas UI | `frontend/rl-app/src/app/features/admin/matrices-riesgos/utils/institutional-formula-label.util.ts` | `INSTITUTIONAL_FORMULA_NAMES` (34/34 N1) + `nombreFormulaLegible` | Biblioteca (`configuracion-calculo`), selector/inspector (`form-builder-inspector`), lienzo (`form-builder-canvas`), búsqueda | Nombre persistido/personalizado prevalece (incluidos guiones/mayúsculas); fallback N1 solo si falta nombre o es placeholder legado inequívoco del mismo código; no institucionales intactas | `institutional-formula-label.util.spec.ts`, `form-builder-canvas.component.spec.ts`, `form-builder-inspector.central-formula.spec.ts` |
| Registro canónico y paleta | `frontend/rl-app/src/app/features/admin/matrices-riesgos/models/campo-canonico-registry.ts` | `ETIQUETAS_VISIBLES_BLOQUE_5` (20/20 N2) + `BLOQUE_TITULOS_VISIBLES_INSTITUCIONALES` (6/6 N3) + `etiquetaVisiblePredeterminada` | Paleta, creación/arrastre, agrupación B1–B6, inspector, resumen y vista previa | Separa `etiquetaVisiblePredeterminada` (N2) de `etiquetaCanonica` (trazabilidad Excel intacta); conserva 82 identidades y configurabilidades | `campo-canonico-registry.spec.ts`, `form-builder-palette.component.spec.ts` |
| Constructor / Roundtrip JSON | `frontend/rl-app/src/app/features/admin/matrices-riesgos/models/form-builder.models.ts` | `descriptor.etiquetaVisiblePredeterminada` en alta/paleta/fallback | Lienzo, inspector, vista previa, serialización/deserialización | Nuevos campos usan N2; etiquetas/títulos explícitos e históricos se preservan en roundtrip sin sobrescritura ni autoagregado | `campo-canonico-registry.spec.ts` (roundtrip anidado, metadatos desconocidos, históricos y defaults) |

- **Contratos preservados:** `matriz-institucional.contract.ts`, `matriz_riesgos_82_campos_manifest.json`, expresiones/hashes/firmas/argumentos/pesos, `PublicationGate`, MP01, borradores 96/151, Oracle institucional, `main`, producción y workflow CI intactos.
- **Pendientes externos:** Quality Gate remoto para este push, revisión independiente de CHAT, UAT visual/funcional de Javier (biblioteca, selector, paleta, lienzo, inspector, vista previa, verificación sin guardado de borrador 96 y flujo de nuevo diseño en entorno permitido). Issue #65 permanece `OPEN`; Nivel 6 no iniciado.

### Cierre de remanentes CHAT #7573836188 (2026-12-09 — ANTIG)

- **Commit funcional (`SOURCE_CODE_SHA`):** `393cde80b02453e70e86d33b51a5b36569dd1e12` (3 archivos, delta real `+132/-4` ignorando normalización CRLF→LF de `.gitattributes`).
- **Remanentes resueltos:**
  1. `matrices-riesgos.component.ts` (`crearNuevaVersionDesdeDetalle`): el título inicial de la sección única pasa de `'Identificación del riesgo'` a `obtenerTituloBloqueInstitucional(1)` (`'1. Identificación y evaluación del riesgo inherente'`), preservando `clave: 'identificacion'`, campos `03`/`14`, `catalogos: []` y `reglas: []`.
  2. `matrices-riesgos.component.ts` (`tituloBloqueEvaluacion`, `etiquetaCampoBloque5Evaluacion`) y `matrices-riesgos.component.html` (bloque 5): resuelven títulos y etiquetas visibles desde la versión aplicable (`seccionesModal()`), respetando primero títulos/etiquetas explícitos (históricos o personalizados por administrador), usando `obtenerTituloBloqueInstitucional` / `etiquetaVisiblePredeterminada` (incluida `F34`/`campo 69 = Diferencia entre el VRI-VRR`) para nuevas definiciones vigentes y preservando `MATRIX_BLOCK_TITLES` / `campo.label` en contexto histórico (`metodologiaHistorica`/`versionHistorica`) o sin versión cargada.
  3. `matrices-riesgos.component.spec.ts`: añadidas pruebas focales de `crearNuevaVersionDesdeDetalle`, versión nueva N5-NOM, versión personalizada y versión histórica (`MP01 v1`), incluida F34/campo 69.
- **Estado Gate anterior (`48463436242`):** continuaba `in_progress` con `0` pasos fallidos al momento de esta publicación; CI evaluará este SHA definitivo.

### Corrección de defectos CHAT #7573978433 (2026-12-09 — ANTIG)

- **Commit funcional (`SOURCE_CODE_SHA`):** `38246895011e6bd55834edf363508fd15d726953` (`2` archivos, `+128/-12`).
- **Correcciones aplicadas:**
  1. `matrices-riesgos.component.ts` (`etiquetaCampoBloque5Evaluacion`): nulabilidad segura `const keyLower = campo.key?.trim().toLowerCase() ?? null;` con coincidencia por `campoCanonicoId` y guarda `keyLower !== null && keyLower.length > 0` (sin `!`, `any` ni casts; `strict: true` preservado).
  2. `matrices-riesgos.component.ts` (`resolverVersionIdAplicablePresentacion`, `seccionesPresentacionAplicables`, `esVersionActualVigenteAcreditada`): resuelve la presentación por identidad real (`verId` + `verVigente`) en lugar de la mera presencia de `versionHistorica`/`metodologiaHistorica`, garantizando nombres idénticos antes y después de guardar/reabrir la misma versión vigente (`recargarBorradorGuardado`) y evitando tomar prestada la definición vigente ajena para una versión histórica distinta.
  3. `matrices-riesgos.component.spec.ts`: regresión focal de estabilidad antes/después de guardar/reabrir la misma versión vigente, tolerancia ante `MatrixFieldContract.key === null` y protección de versión histórica sin JSON histórico cargado.
- **Estado Gate anterior (`48464542809`):** seguía `in_progress` con `0` pasos fallidos al momento de esta publicación; CI validará este SHA definitivo.

### Corrección consolidada Gate 48465297590 — Bloqueantes A y B (2026-12-09 — ANTIG)

- **Commit funcional (`SOURCE_CODE_SHA`):** `486e74f6816a86e22051a72797ceddc7b87926b4` (`7` archivos, `+73/-41`).
- **Bloqueante A (causa real de presentación + 5 E2E + multifamilia):**
  1. `matrices-riesgos.component.ts`: `formatearTituloPasoBloque` preserva la numeración visual de pasos (`1. `–`6. `) en `tituloBloqueEvaluacion` sin duplicar prefijos ni alterar títulos persistidos; `esVersionActualVigenteAcreditada` valida primero `versionHistorica` cuando coincide con `versionIdAplicable`, cubriendo el escenario multifamilia del comentario `#7574083141`.
  2. `matrices-riesgos.component.spec.ts`: actualizada expectativa con prefijo de paso (`'5. Bloque 5 personalizado'`) y añadida regresión focal multifamilia (`verId 400`, `verVigente: true`, distinta familia).
  3. `frontend/rl-app/e2e/login-and-routing.spec.ts`: selector por rol y alcance del modal en L474 (sin `.first()`), expectativas N3/N2 de bloques 1–6 y bloque 5 (`'Frecuencia residual auxiliar'`), y verificación explícita de estabilidad de nombres antes/después de Guardar, recargar y reabrir (`Editar Evaluación #301`), conservando overflow 1280/390 y navegación `/^1\./`–`/^5\./`.
  4. `frontend/rl-app/e2e/modal-shell-lock.spec.ts`: expectativas de nombre de fórmula actualizadas a N1 (`'Valor del riesgo inherente · FI · v1 · Borrador'` y `'Nivel de efectividad del control correctivo · FI · v1 · Borrador'`), preservando etiqueta contractual de campo matriz y etiqueta explícita del campo en el lienzo.
- **Bloqueante B (seguridad npm `css-what` `8.0.0` → `8.1.0`):**
  - `frontend/rl-app/package.json` (`overrides["css-what"] = "8.1.0"`) y `frontend/rl-app/package-lock.json` (`node_modules/css-what` `8.1.0` con `resolved`/`integrity` oficial del registro npm, compatible con `beasties@0.5.4` y `css-select@7.0.0` `^8.0.0`), mitigando `GHSA-4x64-245j-54h4`, `GHSA-2xp8-p559-r942` y `GHSA-9j36-46c5-8qff` sin `npm audit fix --force`.
  - `tools/qa/P06_QA_PACKAGE_MANIFEST.json`: actualizado a `P06-QA-REAL-2026-12-09-01` con hashes SHA-256 LF exactos de `package.json` y `package-lock.json` y `packageSha256 = dad1b029d26fc6410cb0c3219a0367290b74a0cb64320145d09a2c78d5b1e1f8`.

### Cierre de reapertura por identidad exacta — Gate 48468245160 (2026-12-09 — ANTIG)

- **Commit funcional (`SOURCE_CODE_SHA`):** `29b777df064a2f8bb4dce57515e11ba50728f5b0` (`3` archivos, `+162/-6`).
- **Solución aplicada (orden CHAT `#7574857034`):**
  1. `matrices-riesgos.component.ts` (`editarEvaluacion`): recupera el DTO exacto de versión mediante `obtenerVersionFormulario(detalle.evaVersionId)` en `forkJoin` junto con `metodologiaPorVersion(detalle.evaVersionId)`, validando coincidencia estricta `version.verId === detalle.evaVersionId` y `met.versionFormularioId === detalle.evaVersionId`, con protección `catchError(() => of(null))` para no bloquear consulta histórica (fallback seguro sin atribuir vigencia) y guarda `secuenciaEdicionEvaluacion` contra respuestas obsoletas o cierre rápido.
  2. `frontend/rl-app/e2e/login-and-routing.spec.ts` (`stubAuthenticatedMatrices`): responde `GET /formularios/{id}` y `GET /metodologia/version/{id}` exclusivamente para el ID exacto solicitado (`verId` / `versionFormularioId`), devolviendo `404` ante cualquier otro ID.
  3. `matrices-riesgos.component.spec.ts`: regresión focal invocando la ruta real `editarEvaluacion(...)` cubriendo reapertura tras recarga sin familia predeterminada (`versionVigente = null`), escenario multifamilia (`verId 400` vs `versionVigente 100`), versión histórica no vigente (`verVigente = false`), fallo `404` de `obtenerVersionFormulario` y descarte de respuesta obsoleta.
- **Intactos:** `package.json`, `package-lock.json`, `P06_QA_PACKAGE_MANIFEST.json`, `.github/workflows/quality-gates.yml`, motor de cálculo, 47 publicaciones XE y datos institucionales.

### Cierre de última E2E N3 y guarda de identidad en edición/guardado — Gate 48472317529 (2026-12-09 — ANTIG)

- **Commit funcional (`SOURCE_CODE_SHA`):** `7886634fedce84bfe6b8418433b68a238820f921` (`3` archivos, `+81/-17`).
- **Solución aplicada (orden CHAT `#7575506837`):**
  1. `frontend/rl-app/e2e/matrices-uat-integral.spec.ts` (L2194–2255): actualizadas las 5 referencias obsoletas de bloques no declarados en el fixture a sus títulos N3 (`2. Identificación y evaluación de controles`, `4. Planes de mitigación y acciones correctivas`, `5. Cálculos auxiliares y verificaciones matemáticas` en L2196/L2199, `6. Monitoreo del riesgo y efectividad de los controles`) acotadas al `modalEditar`, conservando exactamente el título explícito `'3. Riesgo Residual y Respuesta'`, validando `evaVersionId === 10` y los títulos tras reapertura, y preservando íntegramente campo 39, catálogo canónico, `MITIGAR`, payload, confirmaciones, descarte y contratos de Matriz completa.
  2. `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.ts`: `seccionesModal` exige coincidencia de `evalVersionId` (impidiendo caer a `versionVigente` de otra familia), `editarEvaluacion` falla cerrado cuando tanto metodología como DTO tienen ID discordante/nulo (sin bloquear edición histórica con metodología exacta cuando solo falla el DTO opcional), y `guardarBorradorEvaluacion` bloquea con cero escrituras si no existe definición acreditada para `actual.evaVersionId`.
  3. `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.spec.ts`: añadida regresión focal con metodología y DTO discordantes (`999`/`888` vs `600`) y familia vigente ajena (`verId 100`), verificando `modalEditarAbierto === false`, `seccionesModal === []` y `0` llamadas mutantes al intentar guardar.
- **Intactos:** dependencias npm, `P06_QA_PACKAGE_MANIFEST.json`, workflow CI, motor de cálculo, 47 publicaciones XE, Oracle institucional, MP01, borradores 96/151, `main`, producción y respaldo remoto.

### Orden residual N5-UI-PG — Layout y scroll interno del Publication Gate a 100% zoom (2026-12-10 — ANTIG)

- **Baseline verde preservada:** `247cdb11829bf51e276145a8b6731e1c8d5e0db3` (Quality Gate `48475889299` `SUCCESS`). Respaldo remoto `origin/respaldo/nivel-5-pre-antig-20261209-bf920d36` (`bf920d36`) intacto.
- **Commit funcional (`SOURCE_CODE_SHA`):** `ee36e1de01b6d82630494c9961c0b178ae42f043` (`3` archivos, `+175/-10`, únicamente HTML/SCSS local de `configuracion-calculo` y regresión E2E en `matrices-uat-integral.spec.ts`).
- **Causa corregida:** en desktop (`>= 1280px`), `.calculation-workspace` fija `height: min(64rem, calc(100dvh - 14.75rem)); overflow: hidden` y el panel de Publication Gate era un hermano flex posterior al maestro/detalle sin contrato de altura/overflow, recortando `Motivo de publicación` y los botones `Cancelar` / `Validar y publicar versión` al 100% de zoom.
- **Solución aplicada:**
  1. `configuracion-calculo.component.html`: clase `[class.has-publication-gate]="!!recursoPublicacion()"` en `.calculation-workspace` y estructura `.publication-gate-panel` (`__header`, `__intro`, `__deps` con `data-publication-gate-deps` y `__footer` no comprimible con motivo y botones), preservando íntegros los controles, bindings y confirmaciones institucionales.
  2. `configuracion-calculo.component.scss`: mientras Publication Gate está abierto, prioriza su espacio ocultando el maestro/detalle subyacente (restaurado intacto al cerrar), compacta el encabezado en `>= 1280px`, asigna `flex: 1 1 0; min-height: 5rem; overflow-y: auto` a la lista de dependencias y `flex: 0 0 auto` a cabecera y pie, con fallback de scroll vertical accesible en alturas extremas (`max-height: 660px`) y soporte `< 1280px` sin scroll horizontal.
  3. `frontend/rl-app/e2e/matrices-uat-integral.spec.ts`: añadida regresión focal `N5-UI-PG` sobre recurso `APPROVED` sintético con 30 dependencias verificando geometría real sin auto-scroll en `1280x720`, `1366x768`, `1536x864` y `1920x1080`, scroll interno real de dependencias, ancho `< 1280px` (`1024x768`), foco teclado, cancelación con `0` POSTs, confirmación institucional (`Guardar cambios`) y único `POST` con payload intacto.
- **Pendientes:** Quality Gate remoto de CI para este SHA y aceptación visual de Javier a 100% zoom. Issue #65 permanece `OPEN`; Nivel 6 no iniciado.

### Remediación de seguridad NU1903 — `Microsoft.AspNetCore.Mvc.NewtonsoftJson` `10.0.9` → `10.0.16` (2026-12-10 — ANTIG)

- **Contexto / Orden:** comentario CHAT `#7589257904` en Issue #65. Corrección visual `N5-UI-PG` (`ee36e1de` / `fc10b9f5`) aprobada por el propietario; Quality Gate `48566391329` falló en paso 6 (`Restore backend`) por vulnerabilidad alta `NU1903` (`GHSA-ffhp-5cmr-mj35` / `CVE-2026-133292`, CVSS 7.5) en `Microsoft.AspNetCore.Mvc.NewtonsoftJson` `10.0.9`, afectando `RL.API` y consumidores `RL.API.Tests` y `ReconcileMatricesBaseline`.
- **Commit funcional (`SOURCE_CODE_SHA`):** `7c98b33d1772d72503646b01e740d8fb9165d868` (`1` archivo, `+1/-1`).
- **Cambio aplicado:** actualización quirúrgica en `backend/RL.API/RL.API.csproj` (L36) de `Microsoft.AspNetCore.Mvc.NewtonsoftJson` `10.0.9` a `10.0.16` (parche oficial de la rama `.NET 10`, compatible con `net10.0`). Verificada ausencia de `packages.lock.json`, `Directory.Packages.props` u otras referencias directas a `NewtonsoftJson` en la solución.
- **Controles preservados:** no se desactivaron `NU1903`, `TreatWarningsAsErrors`, auditorías de seguridad ni controles de CI; no se modificaron otros paquetes, código productivo, lógica de cálculo, Publication Gate (`N5-UI-PG`), frontend, `P06_QA_PACKAGE_MANIFEST.json`, Oracle institucional, MP01, `main`, producción ni respaldo remoto (`bf920d36`).
- **Pendientes:** Quality Gate remoto de CI para este SHA (restore, seguridad, build, Oracle XE, E2E `N5-UI-PG` y regresiones completas) y revisión independiente de CHAT. Issue #65 permanece `OPEN`; Nivel 6 no iniciado.

### Orden residual N5-P29-SYNC y ajuste de 24px en `N5-UI-PG` `1280x720` (2026-12-10 — ANTIG)

- **Resultado previo observado tras finalizar Gate `48569114276` (`39347e24`):** `NU1903` quedó resuelto (restore, seguridad, build, backend `1542 PASS / 0 FAIL / 18 SKIP`, Oracle XE `47/47` y `106/107` E2E en `PASS`). El único fallo del run fue la nueva E2E `N5-UI-PG` a `1280x720` por `23.77px` (`743.77px > 720px`) debido a que `.calculation-workspace` usaba `calc(100dvh - 14.75rem)` mientras el shell superior ocupa `~260px`.
- **Commit funcional (`SOURCE_CODE_SHA`):** `54497ca4b31000043d1906e5fb1c9408cfa2643f` (`4` archivos en `configuracion-calculo/`, `+761/-98`).
- **Solución aplicada (`N5-P29-SYNC`, orden CHAT `#7589816353`):**
  1. `configuracion-calculo.component.ts`:
     - Sincronización determinista post-guardado (`refrescarTrasGuardado`) para `FORMULA`, `FUNCTION` y `PARAMETER` (modos `create`, `version` y `edit`): recarga maestro + versiones exactas (+ usos para `FORMULA` y argumentos del `versionId` para `FUNCTION`), actualiza el maestro seleccionado, conserva filtros (`busqueda`, `incluirInactivas`) y cierra coherentemente el editor limpiando el DTO editado.
     - Bloqueo de acciones durante sincronización (`sincronizando` integrado en `operacionEnCurso()`), verificación de identidad y secuencia (`solicitudDetalleSeq`) antes y después de confirmar, y descarte de respuestas tardías al cambiar de recurso o pestaña.
     - Mensajes mutuamente excluyentes (`establecerError`, `establecerMensaje`, `limpiarMensajes`) al iniciar, confirmar, fallar o cancelar, eliminando banners verde y rojo simultáneos.
     - Manejo explícito de conflicto optimista HTTP `409` (`conflictoConcurrencia`): preserva el mensaje real del backend, bloquea reenvíos obsoletos sin reintento automático ni sobrescritura y ofrece acción explícita `recargarTrasConflicto()`.
     - Cancelación limpia (`cancelarEdicionFormula`, `cancelarEdicionFuncion`, `cancelarEdicionParametro`): descarta únicamente cambios no guardados y al reabrir toma el DTO vigente persistido en servidor.
  2. `configuracion-calculo.component.html`: botón explícito `Recargar versión vigente` en el banner de alerta cuando existe `conflictoConcurrencia()`, cableado de métodos `cancelarEdicion*()` y bloqueo de acciones con `operacionEnCurso()` / `conflictoConcurrencia()`.
  3. `configuracion-calculo.component.scss`: ajuste de 1 línea en `@media(min-width:1280px)` (`.calculation-workspace.has-publication-gate{height:min(64rem,calc(100dvh - 16.75rem))}`) para absorber los `23.77px` de `N5-UI-PG` a `1280x720` preservando el layout aprobado y el scroll interno de dependencias.
  4. `configuracion-calculo.component.spec.ts`: tipado explícito de mocks y 5 pruebas de regresión focales `N5-P29-SYNC` cubriendo `FORMULA`, `FUNCTION` (versiones + argumentos) y `PARAMETER` (alta v2, 2 ediciones consecutivas con `versionRow` incrementada, cancelación de 3.ª edición, preservación de v1 `PUBLISHED`), conflicto HTTP `409` genuino sin banners contradictorios ni reenvío obsoleto, y descarte de respuestas tardías al cambiar de selección.
- **Intactos:** control optimista del backend (`CalculoConfiguracionRepository.cs`), motor de cálculo, Publication Gate, 47 recursos institucionales, Oracle institucional, MP01, `main`, producción y respaldo remoto (`bf920d36`).
- **Pendientes:** Quality Gate remoto de CI para este SHA, revisión independiente de CHAT y verificación UAT de Javier. Issue #65 permanece `OPEN`; Nivel 6 no iniciado.

### Cierre residual Issue #65 — Geometría real `N5-UI-PG` `1280x720`, acreditación CI `N5-P29-SYNC` y cálculo conjunto `8.50` (2026-12-10 — ANTIG)

- **Contexto / Orden:** comentario CHAT `#7590906014` sobre Quality Gate `48573739427` (`fef7a123`, `FAILURE` únicamente en `matrices-uat-integral.spec.ts:2294` por `cancelBtn.bottom = 743.765625 > 720`, lo que interrumpió `tools/run_quality_gates.ps1` en línea 183 antes de ejecutar `npm run test:coverage` en línea 191 donde corren las 5 pruebas `N5-P29-SYNC`).
- **Causa raíz real del recorte `743.77px > 720px`:** `.publication-gate-panel__deps` imponía `min-height: 5rem` (`80px`) mientras la cabecera `.calculation-workspace__header`, `xl:p-5` y las regiones no comprimibles (`__header`, `__intro`, `__footer`) fijaban un alto mínimo de contenido (`~394px` + `103px` + `9px` + `~238px` de shell superior = `~744px`), haciendo inefectivo reducir únicamente el alto del contenedor externo.
- **Commit funcional (`SOURCE_CODE_SHA`):** `c86440f2447d548a2a05fe420e3a1ada71e78a2b` (`2` archivos, `+135/-8`).
- **Cambios aplicados:**
  1. `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/configuracion-calculo/configuracion-calculo.component.scss`: `min-height: 0` en `.publication-gate-panel__deps` (permitiendo que el listado desplazable ceda espacio real sin forzar desborde), compactación local de `.calculation-workspace__header`, padding de `.publication-gate-panel`, `__header`, `__intro` y `__footer` (manteniendo `textarea` y botones accesibles `> 20px` y no comprimibles) dentro de `height: min(64rem, calc(100dvh - 16rem))` en `>= 1280px` y fallback accesible en `max-height: 660px`.
  2. `backend/RL.API.Tests/Features/MatricesRiesgos/VersionedCalculationRuntimeServiceTests.cs`: nueva prueba sintética `Calculate_PublishedCompositeFunctionAndDecimalParameterWithPinnedDependenciesReturns8Point50` en el runner obligatorio de backend (`RL.API.Tests`), evaluando la función compuesta `PUBLISHED` `UAT_N5_FUNCION_01` v1 (`x*2`, argumento `X` `DECIMAL`) + parámetro decimal `PUBLISHED` `UAT_N5_PARAMETRO_01` v1 (`0.50`) con pins explícitos (coexistiendo con v2 `DRAFT` sin contaminarse), acreditando `8.50` tanto con literal `4` como con entrada de campo `entrada_base = 4` y rechazo fail-closed al omitir un pin.
  3. **Acreditación `N5-P29-SYNC` en CI:** al destrabar `N5-UI-PG` en el paso 37 (`run_quality_gates.ps1` L183), el runner existente avanza automáticamente a `npm run test:coverage` (L191) y ejecuta las 5 pruebas `N5-P29-SYNC` en `configuracion-calculo.component.spec.ts` sin modificar el workflow ni desactivar controles.
- **Intactos:** `N5-P29-SYNC` (`54497ca4`), backend productivo, Oracle institucional, MP01, 47 recursos institucionales, Publication Gate de negocio, workflow CI, Issue #64, `main`, producción y respaldo remoto (`bf920d36`). Issue #65 permanece `OPEN`; Nivel 6 no iniciado.

### Orden residual N5-CI-850 y N5-P28-VISTA — Aserción fail-closed `8.50` y biblioteca persistida en `Catálogos centrales` (2026-12-10 — ANTIG)

- **Contexto / Orden:** comentario CHAT `#7591666957` tras Quality Gate `48582354190` (`520c0e43`, backend `1542 PASS / 1 FAIL / 18 SKIP` únicamente en `VersionedCalculationRuntimeServiceTests.cs:819` por `InvalidOperationException` esperada del contrato fail-closed; frontend unitario y E2E omitidos por el fallo previo).
- **Commit funcional (`SOURCE_CODE_SHA`):** `425904e59a889a3eb9d8d35ca7f8f37388d40dfa` (`7` archivos, `+377/-27`).
- **Cambios aplicados:**
  1. **`N5-CI-850` (`VersionedCalculationRuntimeServiceTests.cs`):** reemplazado el bloque negativo (L819–821) por `Assert.ThrowsAsync<InvalidOperationException>` verificando el diagnóstico exacto `"resultado_conjunto: Referencia desconocida 'UAT_N5_PARAMETRO_01'."` y aplicando `CultureInfo.InvariantCulture` (CA1305) en las conversiones numéricas, preservando íntegras las dos aserciones `8.50`, coexistencia con v2 `DRAFT` y el motor productivo fail-closed sin cambios.
  2. **`N5-P28-VISTA` — Backend (`CatalogoRepository.cs`):** en `ListarBibliotecaAprobadaAsync()`, cuando `CAT_ROL_SEMANTICO` es nulo/ausente (`BasePersisted`), se lee `rolSemantico` desde `metadatosOriginales.rolSemantico` del snapshot verificado sin inventar columnas ni deducir por prefijo, preservando compatibilidad `Governed` y `BasePersisted`.
  3. **`N5-P28-VISTA` — Frontend (`catalogo.models.ts`, `catalogo.service.ts`, `configuracion-calculo.component.ts/.html/.spec.ts`):**
     - `CatalogoMatrices` alineado con `rolSemantico` y metadatos de `CatalogoMatricesDto`; `CatalogoService.matrices(incluirInactivos, errorScope)` soporta alcance de error `'local'`.
     - La pestaña `Catálogos centrales` consulta dinámicamente la biblioteca institucional persistida en Oracle (`matrices(true, 'local')` + `bibliotecaMatrices()` + `listarDependenciasPublicables()`) de forma independiente de `metodologiaVigente()` (la pestaña `Reglas de cálculo` conserva `metodologiaVigente()` intacta).
     - Diferencia explícitamente `Activos`, `Cálculo` (`rolSemantico === 'CALCULO'`, nunca por prefijo), `Captura y otros` (declarando explícitamente cuando el rol no está declarado) e `Inactivos` (excluidos por defecto del listado activo), mostrando ID físico, revisión, `CREV_ID`, estado, SHA-256, `runtimeHash`, origen y elegibilidad de cálculo, y distinguiendo snapshots exclusivos de metodología (`MR_NIVEL_RIESGO`) sin mezclarlos ni crear alias.
     - Revisión estática de impacto en constructor (`form-builder.component.ts:147–173`): MP01 y borradores históricos permanecen intactos porque leen `this.model().catalogos`; si en el futuro se recupera biblioteca en borradores, `rolSemantico === 'CALCULO'` permite filtrar opciones incompatibles de captura sin tocar `#64` ni MP01.
     - Regresiones focales añadidas en `configuracion-calculo.component.spec.ts` (inventario sintético `15 activos = 11 captura + 4 cálculo [27 elementos]` + `3 inactivos` vs snapshot distinto con `MR_NIVEL_RIESGO`, error explícito de lectura e independencia de `metodologiaVigente()`).
- **Intactos:** `N5-P29-SYNC` (`54497ca4`), geometría `N5-UI-PG` (`c86440f2`), motor matemático, Oracle institucional, MP01, 47 recursos base + UAT (incl. publicación 51), workflow CI, Issue #64, `main`, producción y respaldo remoto (`bf920d36`). Issue #65 permanece `OPEN`; Nivel 6 no iniciado.

### Orden complementaria N5-INTEGRACIÓN-62 + N5-CI-TEMA (2026-12-10 — ANTIG)

- **Contexto / Orden:** comentario CHAT `#7592246670` tras Quality Gate `48586295713` (`78b1d5fa`, `FAILURE` en paso 24 `DYNAMIC_THEME_VALIDATOR=FAIL` por `bg-blue-50` y `text-blue-800` en `configuracion-calculo.component.html:190`; `MODAL_STANDARD_VALIDATOR=PASS`, 31 modales preservados; pasos 25–50 omitidos).
- **Commit funcional (`SOURCE_CODE_SHA`):** `455f71b2da5253a8adc0f3c5cd94d14645fa51c7` (`8` archivos, `+256/-46`).
- **Cambios aplicados:**
  1. **`N5-CI-TEMA` (`configuracion-calculo.component.html`):** sustituidas `bg-blue-50` y `text-blue-800` por tokens institucionales `bg-ihss-50` y `text-ihss-800` (cero clases azules fijas restantes en `configuracion-calculo/`).
  2. **`N5-BIB-15` (`configuracion-calculo.component.ts/.html/.spec.ts`):** eliminada la asignación `?? 1` de versión no acreditada (`version: number | null`), separación explícita de estado maestro vs estado de revisión y conteo de elementos maestro vs revisión, detección de discrepancias de código/versión/hash entre maestro/revisión/dependencia (bloqueando elegibilidad falsa), degradación explícita ante falla parcial de metadatos, botón `Reintentar` en error de lectura y distinción explícita entre elegibilidad de pin y uso efectivo en fórmulas publicadas.
  3. **`N5-BIB-CAP` (`form-builder.component.ts`, `form-builder-inspector.component.ts/.spec.ts`, `FormularioValidador.cs`, `VersionedCalculationRuntimeServiceTests.cs`):** `catalogosDisponiblesParaCampos` proyecta `rolSemantico` desde `metadatosOriginales`; `catalogosCompatibles` excluye catálogos `CALCULO` en campos de captura (canónicos y no canónicos) y `catalogoActualIncompatible` marca cualquier referencia previa `CALCULO` como incompatible; `FormularioValidador.ValidarDefinicionPublicableAsync` rechaza asociar un catálogo `rolSemantico='CALCULO'` a `selector-catalogo`/`catalogo-multiple` preservando su snapshot en `catalogos[]` para `LOOKUP`.
  4. **`N5-BIB-CHAIN` (`VersionedCalculationRuntimeServiceTests.cs`):** prueba `Calculate_HistoricalPinnedResourcesRemainImmutableWhenNewerPublishedVersionsExist` acreditando que publicar versiones v2 más recientes no altera el resultado histórico fijado a v1 (`8.50`).

#### Matriz de trazabilidad verificable (62 recursos base + UAT + inactivos + snapshots históricos)

| Grupo | Cantidad | Identidades / Códigos | Finalidad | Estado / Revisión física | Dependencias / Consumidor | Vinculación en formulario institucional |
| --- | --- | --- | --- | --- | --- | --- |
| Catálogos base captura/monitoreo | 11 (103 elem.) | `MR_AREA_PRINCIPAL` (26, 22, rev1), `MR_AREA_RESPONSABLE` (27, 35, rev1), `MR_AREA_CONSOLIDADA` (28, 1, rev1), `MR_TIPO_RIESGO` (29, 12, rev1), `MR_FRECUENCIA_1_5` (30, 5, rev1), `MR_IMPACTO_1_5` (31, 5, rev1), `MR_REGIMEN_AFECTADO` (32, 7, rev4/CREV 14), `MR_EFECTIVIDAD_CONTROLES` (33, 6, rev1), `MR_RESPUESTA_RIESGO` (34, 4, rev1), `MON_ESTADO_RIESGO` (35, 3, rev1), `MON_ESTADO_CONTROL` (36, 3, rev1) | Captura / Monitoreo (`rolSemantico` no declarado en esquema base) | Activos (`11/11` con revisión persistida) | Selector compatible del constructor (`N5-BIB-CAP`) | Disponible en biblioteca; asociaciones reales del borrador sujetas a lectura SELECT-only del propietario |
| Catálogos base cálculo | 4 (27 elem.) | `CAT_NIVEL_RIESGO` (40, 9, CREV 18 v1), `CAT_EFECTIVIDAD_ESCALA` (41, 6, CREV 19 v1), `CAT_EFECTIVIDAD_NIVEL` (42, 6, CREV 20 v1), `CAT_EFECTIVIDAD_PORCENTAJE` (43, 6, CREV 21 v1) | `CALCULO` (`metadatosOriginales.rolSemantico`) | Activos (`4/4` con revisión persistida y hash verificado) | Pins `CATALOG` (8 pins en publicaciones 1–47: F02/F14 riesgo, F03/F05/F07 nivel, F04/F06/F08 porcentaje; escala sin pin directo) | Excluidos de captura; consumo vía `LOOKUP` + `runtimeCalculo` |
| Fórmulas institucionales | 34 | `F01`–`F34` (nombres N1, `F34 = Diferencia entre el VRI-VRR`) | Cálculo central versionado | `34/34` v1 `PUBLISHED` (publicaciones 1–47) | 81 pins totales (`70 FUNCTION`, `3 PARAMETER`, `8 CATALOG`) | Disponible en selector central; FUS reales del borrador pendientes de lectura SELECT-only |
| Funciones institucionales | 10 | `AND`, `IF`, `IFERROR`, `LOOKUP`, `MAX`, `MIN`, `MOD`, `OR`, `ROUND`, `ROUNDDOWN` (18 argumentos, 10 handlers allowlisted) | Motor DSL nativo | `10/10` v1 `PUBLISHED` | Consumidas por expresiones de fórmulas vía pins exactos | Disponible; sin creación de campos automáticos |
| Parámetros institucionales | 3 | `PESO_PREVENTIVO` (`0.70`), `PESO_DETECTIVO` (`0.15`), `PESO_CORRECTIVO` (`0.15`) | Ponderación decimal | `3/3` v1 `PUBLISHED` | Consumidos por `F09` vía pins exactos | Disponible; resolución estricta por pin |
| Recursos UAT (fuera de base 62) | 4 pubs (48–51) | `UAT_N5_FORMULA_01` (48), `UAT_N5_FUNCION_01` (49, `x*2`), `UAT_N5_PARAMETRO_01` (50, `0.50`), `UAT_N5_FORMULA_02` (51, 2 pins: FUN 41 + PAR 21) | Validación UAT | `PUBLISHED` v1 conservados | Publicación 51 con 2 pins verificados (`PASS`); cálculo conjunto `8.50` acreditado sintéticamente (`N5-CI-850`) | No vinculados a MP01 |
| Catálogos inactivos (fuera de base 62) | 3 (3 elem.) | `37 prue`, `38 PRUE`, `39 prueba` | Pruebas históricas inactivas | Inactivos (`CAT_ACTIVO = 0`), separados en filtro `Inactivos` | No elegibles en biblioteca activa | No vinculados |
| Snapshots exclusivos de metodología | 1 (`MR_NIVEL_RIESGO`) | `MR_NIVEL_RIESGO` en `MATRIZ_RIESGOS_LAFT_V1 v1` | Snapshot histórico embebido | Solo en `VER_JSON` histórico (sin maestro físico) | Distinguido explícitamente de `CAT_NIVEL_RIESGO` (sin alias) | Solo snapshot histórico |

#### Consultas SELECT-only compatibles con Oracle 11g (esquema real verificado — sin DML)

> **Nota contractual:** `RL_MR_FORMULA_USOS` (`FUS`) se materializa al publicar la versión de formulario; un borrador puede declarar fórmulas centrales en `VER_JSON` sin filas previas en `FUS`. Los hashes almacenados en columnas (`VER_HASH`, `CREV_HASH`, `FOV_HASH`, `RCP_HASH`) y el recálculo sobre el CLOB completo son evidencias distintas.

```sql
-- 1. Identificar versiones y borradores de formularios (RL_MR_FAMILIAS_FORMULARIO + RL_MR_VERSIONES_FORMULARIO)
SELECT f.FAM_ID, f.FAM_CODIGO, v.VER_ID, v.VER_VERSION, v.VER_ESTADO,
       v.VER_VIGENTE, v.VER_HASH, DBMS_LOB.GETLENGTH(v.VER_JSON) AS VER_JSON_LEN
  FROM RL_MR_FAMILIAS_FORMULARIO f
  JOIN RL_MR_VERSIONES_FORMULARIO v ON v.VER_FAMILIA_ID = f.FAM_ID
 ORDER BY f.FAM_CODIGO, v.VER_VERSION DESC;

-- 2. Extraer VER_JSON CLOB y VER_HASH completos del borrador objetivo (sustituir :p_ver_id)
SELECT VER_ID, VER_VERSION, VER_ESTADO, VER_HASH, VER_JSON
  FROM RL_MR_VERSIONES_FORMULARIO
 WHERE VER_ID = :p_ver_id;

-- 3. Verificar usos reales de fórmulas (RL_MR_FORMULA_USOS + RL_MR_FORMULA_VERSIONES + RL_MR_FORMULAS)
SELECT u.FUS_ID, u.FUS_VERSION_FORMULARIO_ID, u.FUS_CAMPO_CLAVE,
       fm.FOR_CODIGO, fv.FOV_ID, fv.FOV_VERSION, fv.FOV_ESTADO, fv.FOV_HASH
  FROM RL_MR_FORMULA_USOS u
  JOIN RL_MR_FORMULA_VERSIONES fv ON fv.FOV_ID = u.FUS_FORMULA_VERSION_ID
  JOIN RL_MR_FORMULAS fm ON fm.FOR_ID = fv.FOV_FORMULA_ID
 WHERE u.FUS_VERSION_FORMULARIO_ID = :p_ver_id
 ORDER BY u.FUS_CAMPO_CLAVE;

-- 4. Verificar inventario físico y última revisión de catálogos (Oracle 11g sin subconsulta correlacionada en LEFT JOIN)
SELECT c.CAT_ID, c.CAT_CODIGO, c.CAT_NOMBRE, c.CAT_ACTIVO,
       NVL(e.ELE_ACTIVOS, 0) AS ELE_ACTIVOS,
       r.CREV_ID, r.CREV_VERSION, r.CREV_HASH
  FROM RL_MR_CATALOGOS c
  LEFT JOIN (
        SELECT ELE_CATALOGO_ID, SUM(CASE WHEN ELE_ACTIVO = 1 THEN 1 ELSE 0 END) AS ELE_ACTIVOS
          FROM RL_MR_ELEMENTOS_CATALOGO
         GROUP BY ELE_CATALOGO_ID
       ) e ON e.ELE_CATALOGO_ID = c.CAT_ID
  LEFT JOIN (
        SELECT CREV_CATALOGO_ID, MAX(CREV_VERSION) AS MAX_VER
          FROM RL_MR_CATALOGOS_REVISIONES
         GROUP BY CREV_CATALOGO_ID
       ) rm ON rm.CREV_CATALOGO_ID = c.CAT_ID
  LEFT JOIN RL_MR_CATALOGOS_REVISIONES r
         ON r.CREV_CATALOGO_ID = rm.CREV_CATALOGO_ID AND r.CREV_VERSION = rm.MAX_VER
 ORDER BY c.CAT_ACTIVO DESC, c.CAT_ID;

-- 5. Verificar publicaciones durables y sus dependencias exactas (RL_MR_CALC_PUBLICACIONES + RL_MR_CALC_PUBLICACION_DEPS)
SELECT p.RCP_ID, p.RCP_RECURSO_TIPO, p.RCP_VERSION_ID, p.RCP_CODIGO, p.RCP_VERSION,
       p.RCP_HASH, p.RCP_DEPENDENCIAS_HASH,
       d.RCD_TIPO, d.RCD_CODIGO, d.RCD_VERSION_ID, d.RCD_VERSION, d.RCD_HASH,
       d.RCD_REVISION_ID, d.RCD_RUNTIME_HASH
  FROM RL_MR_CALC_PUBLICACIONES p
  LEFT JOIN RL_MR_CALC_PUBLICACION_DEPS d ON d.RCD_PUBLICACION_ID = p.RCP_ID
 ORDER BY p.RCP_ID, d.RCD_TIPO, d.RCD_CODIGO;
```

### Orden residual consolidada — N5-CI-UX + N5-CAP-ROL + N5-BIB-INTEGRIDAD + N5-SQL + N5-CHAIN (2026-12-10 — ANTIG)

- **Contexto / Orden:** comentario CHAT `#7593097530` sobre Quality Gate `48590300352` (`9dfb53da`): `DYNAMIC_THEME_VALIDATOR=PASS`, 31 modales `PASS`, 47/47 publicaciones XE `PASS`, backend `1545/0/18` `PASS`, E2E `107/0/7` (`N5-UI-PG` `PASS`), `configuracion-calculo.component.spec.ts` `26/26` `PASS` (incl. 5 `N5-P29-SYNC`), inspector `43/43` `PASS`; únicos 2 fallos en `ux-action-icon-only.regression.spec.ts:197` (28 infracciones en 7 controles de `configuracion-calculo.component.html`) y `form-builder.catalog-source-of-truth.spec.ts:36` (`rolSemantico: null`).
- **Commit funcional (`SOURCE_CODE_SHA`):** `c2390b3297fe2adc7ffba1a829f6e6d84216e386` (`9` archivos, `+276/-85`).
- **Cambios aplicados:**
  1. **`N5-CI-UX` (`configuracion-calculo.component.html`, `configuracion-calculo.component.spec.ts`, `form-builder.catalog-source-of-truth.spec.ts`):** los 3 botones de acción (`Recargar versión vigente`, `Recargar biblioteca de catálogos`, `Reintentar carga de catálogos`) pasan a `config-icon-button` con `aria-label`, `title` y `<app-action-icon>` canónico (`refresh`/`retry`); los 4 filtros de estado incorporan `data-ui-control="selection"` y `[attr.aria-pressed]`; actualizado contrato exacto de 4 campos (`rolSemantico: null`) y añadido caso de snapshot `CALCULO` normalizado por el constructor.
  2. **`N5-CAP-ROL` (`CatalogoSnapshotBiblioteca.cs`, `CatalogoRepository.cs`, `MatricesRiesgosRepository.cs`, `CatalogLibraryMerger.cs`):** helper compartido `CatalogoSnapshotBiblioteca.ResolverRolSemanticoAutorizado` usado tanto en `CatalogoRepository.ListarBibliotecaAprobadaAsync` como en `MatricesRiesgosRepository.FusionarBibliotecaAprobadaAsync` (preservando `CALCULO` desde `metadatosOriginales` en `BasePersisted`, rechazando discrepancia entre columna y snapshot en `Governed`, sin tocar `CREV_HASH`); `CatalogLibraryMerger.SnapshotMatches` valida ahora igualdad de `rolSemantico` para detectar pérdida de rol en recuperación idempotente.
  3. **`N5-BIB-INTEGRIDAD` (`configuracion-calculo.component.ts/.html/.spec.ts`):** separación explícita de `elementosMaestro` vs `elementosRevision` sin sustitución silenciosa, detección de duplicados en revisiones/dependencias, detección de discrepancias de rol/elementos/hash/versión, exigencia de conciliación completa (`revisionesDisponibles && dependenciasDisponibles`) para `elegibleCalculo`, y fixture sintético fiel al inventario físico (`MR_AREA_PRINCIPAL`=22, `MR_AREA_RESPONSABLE`=35, ..., `MR_REGIMEN_AFECTADO`=7 rev4, total `103` + `27` canónicos + `3` inactivos).
  4. **`N5-CHAIN` físico en Oracle XE (`CalculoConfiguracionPublicationOracleIntegrationTests.cs`):** `VerifyBasePersistedCatalogRoleAndCaptureExclusionAsync` acredita sobre Oracle XE descartable `BasePersisted` la lectura de `RolSemantico` (`CALCULO`/`CAPTURA`/`null`), preservación tras `CatalogLibraryMerger`, rechazo de captura `CALCULO` en `FormularioValidador`, aceptación de captura válida reteniendo snapshots `LOOKUP`, idempotencia y detección fail-closed al remover `rolSemantico` (`ISSUE65_XE_N5_CAP_ROL_BASEPERSISTED=PASS`).
  5. **`N5-SQL`:** corregidas consultas 1 y 3 contra el esquema real (`RL_MR_FAMILIAS_FORMULARIO`, `RL_MR_FORMULA_VERSIONES`, `FOR_CODIGO`/`FOV_*`) y añadida consulta 5 para `RL_MR_CALC_PUBLICACIONES` y `RL_MR_CALC_PUBLICACION_DEPS`.

#### Trazabilidad individual de catálogos físicos, UAT, inactivos y snapshot histórico (complementa la tabla individual de 47 recursos de cálculo del Entregable 4)

| ID | Código | Tipo / Grupo | Finalidad acreditada | Elementos activos | Revisión física | Vinculación en formulario institucional |
| --- | --- | --- | --- | --- | --- | --- |
| 26 | `MR_AREA_PRINCIPAL` | Base captura | Rol no declarado (esquema base) | 22 | rev1 | Disponible; uso real pendiente SELECT borrador |
| 27 | `MR_AREA_RESPONSABLE` | Base captura | Rol no declarado (esquema base) | 35 | rev1 | Disponible; uso real pendiente SELECT borrador |
| 28 | `MR_AREA_CONSOLIDADA` | Base captura | Rol no declarado (esquema base) | 1 | rev1 | Disponible; uso real pendiente SELECT borrador |
| 29 | `MR_TIPO_RIESGO` | Base captura | Rol no declarado (esquema base) | 12 | rev1 | Disponible; uso real pendiente SELECT borrador |
| 30 | `MR_FRECUENCIA_1_5` | Base captura | Rol no declarado (esquema base) | 5 | rev1 | Disponible; uso real pendiente SELECT borrador |
| 31 | `MR_IMPACTO_1_5` | Base captura | Rol no declarado (esquema base) | 5 | rev1 | Disponible; uso real pendiente SELECT borrador |
| 32 | `MR_REGIMEN_AFECTADO` | Base captura | Rol no declarado (esquema base) | 7 | rev4 (CREV 14) | Disponible; uso real pendiente SELECT borrador |
| 33 | `MR_EFECTIVIDAD_CONTROLES` | Base captura | Rol no declarado (esquema base) | 6 | rev1 | Disponible; uso real pendiente SELECT borrador |
| 34 | `MR_RESPUESTA_RIESGO` | Base captura | Rol no declarado (esquema base) | 4 | rev1 | Disponible; uso real pendiente SELECT borrador |
| 35 | `MON_ESTADO_RIESGO` | Base monitoreo | Rol no declarado (esquema base) | 3 | rev1 | Disponible; uso real pendiente SELECT borrador |
| 36 | `MON_ESTADO_CONTROL` | Base monitoreo | Rol no declarado (esquema base) | 3 | rev1 | Disponible; uso real pendiente SELECT borrador |
| 40 | `CAT_NIVEL_RIESGO` | Base cálculo | `CALCULO` (metadato verificado) | 9 (ELE 216–224) | rev1 (CREV 18) | Excluido de captura; pin en F02/F14 |
| 41 | `CAT_EFECTIVIDAD_ESCALA` | Base cálculo | `CALCULO` (metadato verificado) | 6 (ELE 225–230) | rev1 (CREV 19) | Excluido de captura; contrato consistencia (sin pin directo) |
| 42 | `CAT_EFECTIVIDAD_NIVEL` | Base cálculo | `CALCULO` (metadato verificado) | 6 (ELE 231–236) | rev1 (CREV 20) | Excluido de captura; pin en F03/F05/F07 |
| 43 | `CAT_EFECTIVIDAD_PORCENTAJE` | Base cálculo | `CALCULO` (metadato verificado) | 6 (ELE 237–242) | rev1 (CREV 21) | Excluido de captura; pin en F04/F06/F08 |
| 37 | `prue` | Inactivo (fuera base 62) | Prueba inactiva | 0 activos (1 inact.) | Con revisión | Excluido por defecto; no vinculado |
| 38 | `PRUE` | Inactivo (fuera base 62) | Prueba inactiva | 0 activos (1 inact.) | Con revisión | Excluido por defecto; no vinculado |
| 39 | `prueba` | Inactivo (fuera base 62) | Prueba inactiva | 0 activos (1 inact.) | Con revisión | Excluido por defecto; no vinculado |
| — | `MR_NIVEL_RIESGO` | Snapshot histórico | Solo en `MATRIZ_RIESGOS_LAFT_V1 v1` | N/A (sin maestro) | Snapshot embebido | Distinguido de `CAT_NIVEL_RIESGO`; sin alias |
| Pub 48 | `UAT_N5_FORMULA_01` v1 | UAT (fuera base 62) | Fórmula UAT (`2+3`) | N/A | v1 `PUBLISHED` (0 pins) | No vinculado a MP01 |
| Pub 49 | `UAT_N5_FUNCION_01` v1 | UAT (fuera base 62) | Función UAT (`x*2`, arg `X`) | N/A | v1 `PUBLISHED` (0 pins) | Pin de Pub 51; no vinculado a MP01 |
| Pub 50 | `UAT_N5_PARAMETRO_01` v1 | UAT (fuera base 62) | Parámetro UAT (`0.50`) | N/A | v1 `PUBLISHED` (0 pins) | Pin de Pub 51; no vinculado a MP01 |
| Pub 51 | `UAT_N5_FORMULA_02` v1 | UAT (fuera base 62) | Fórmula conjunta (`8.50`) | N/A | v1 `PUBLISHED` (2 pins: FUN 41 + PAR 21) | No vinculado a MP01 |

- **Pendientes:** Quality Gate remoto de CI para este SHA (acreditando `109/109` suites frontend, `0` infracciones UX, `ISSUE65_XE_N5_CAP_ROL_BASEPERSISTED=PASS`, pasos 38–50 con `34/34` fórmulas y `2,006/2,006` resultados), revisión independiente de CHAT y UAT/consultas SELECT-only de Javier. Issue #65 permanece `OPEN`; Nivel 6 no iniciado.

### Orden residual focal N5-CI-DTO y evidencia física completa N5-CHAIN en XE (2026-12-10 — ANTIG)

- **Contexto / Orden:** comentario CHAT `#7593521548` tras Quality Gate `48596598459` (`40919311`, paso 15 `FAILURE` por colisión `CS0104`/`CS1503` en `CatalogoMatricesDto` entre `Catalogos.Contracts` y `MatricesRiesgos.Contracts` dentro de `CalculoConfiguracionPublicationOracleIntegrationTests.cs`; pasos 16–50 omitidos).
- **Commit funcional (`SOURCE_CODE_SHA`):** `ca1611b10d201f19d0ae20d469d37ba8eec76a8f` (`1` archivo, `+211/-35`).
- **Cambios aplicados (`CalculoConfiguracionPublicationOracleIntegrationTests.cs`):**
  1. **`N5-CI-DTO`:** retirado `using RL.API.Features.Catalogos.Contracts;` y añadido alias explícito `using CatalogLibraryDto = RL.API.Features.Catalogos.Contracts.CatalogoMatricesDto;`, actualizando las declaraciones de `library` y `calc` sin modificar DTOs productivos ni contratos de repositorio.
  2. **`N5-CHAIN` físico completo en Oracle XE descartable (`RL_I65_*`):**
     - `VerifyBasePersistedCatalogRoleAndCaptureExclusionAsync` invoca ahora el camino productivo real `MatricesRiesgosRepository.RecuperarCatalogosAprobadosAsync` (que ejecuta `FusionarBibliotecaAprobadaAsync`) sobre borrador físico `VER_ID = 9901` en `RL_MR_VERSIONES_FORMULARIO` (`BasePersisted` XE), persiste y relee `VER_JSON` y `VER_HASH` desde Oracle XE, verifica preservación de `metadatosOriginales.rolSemantico = "CALCULO"` en los 4 `CAT_*` (y `"CAPTURA"` en `MR_AREA_RESPONSABLE`), acredita exclusión de captura y aceptación válida mediante `FormularioValidador`, idempotencia (`Agregados == 0`) y detección fail-closed al remover `rolSemantico` del `VER_JSON` persistido (`Conflictos` contiene `CAT_NIVEL_RIESGO`).
     - `VerifyPhysicalFormBindingsAndRuntimeOnXeAsync` (`ISSUE65_XE_N5_CHAIN_PHYSICAL=PASS`), tras publicar los `47/47` recursos institucionales en XE, persiste `VER_ID = 9902` y los 7 vínculos reales `RL_MR_FORMULA_USOS` (`F03`–`F09` a sus `FOV_ID` publicados en XE), ejecuta `VersionedCalculationRuntimeService` usando `ICalculoConfiguracionRepository` y `DbDrivenCalculationRuntimeFactory` reales sobre Oracle XE (cero mocks) acreditando `efectividad_total_ponderada = 0.715` para códigos `"4"/"2"/"3"` y rechazo fail-closed (`InvalidOperationException`) al omitir el pin `PESO_PREVENTIVO`.
- **Integraciones físicas complementarias existentes en CI:** `MatricesRiesgosRepositoryIntegrationTests` (paso 28 XE — `RecuperarCatalogosAprobadosAsync` con `11/103`, integridad de hash y auditoría) y `CalculoConfiguracionPublicationOracleIntegrationTests` (paso 32 XE — `47/47`, inmutabilidad, reintento, pins transitivos históricos, rollback de auditoría, `N5-CAP-ROL` físico y `N5-CHAIN` físico).
- **Intactos:** todas las correcciones anteriores (`N5-CI-UX`, `N5-CAP-ROL`, `N5-BIB-INTEGRIDAD`, `N5-SQL`, `N5-CI-TEMA`, `N5-UI-PG`, `N5-P29-SYNC`, `N5-CI-850`), DTOs productivos, Oracle institucional, MP01, 62 recursos base + UAT 48–51, `main`, producción, respaldo remoto (`bf920d36`) e Issue #64 (`CLOSED`). Issue #65 permanece `OPEN`; Nivel 6 no iniciado.

### Orden residual final focal N5-CI-PREFX-SEC + N5-CHAIN-LECTURA (2026-12-10 — ANTIG)

- **Contexto / Orden:** comentario CHAT `#7594124249` tras Quality Gate `48599313663` (`fafe075e`): pasos 1–37 y 51 `SUCCESS` (`1545/0/18` backend, `109/109` suites / `1237/1237` frontend, `107/0/7` E2E, `47/47` XE, `ISSUE65_XE_N5_CAP_ROL_BASEPERSISTED=PASS`, `ISSUE65_XE_N5_CHAIN_PHYSICAL=PASS`, `2006/2006` paridad UI, 31 modales, tema dinámico y seguridad npm `PASS_FULL_TREE`); único fallo en paso 38 (`tools/run_block12_prefx_reproduction.sh`) por `NU1903` sobre `Microsoft.AspNetCore.Mvc.NewtonsoftJson 10.0.9` en el commit histórico `3325778c81dee92853044036945ae16ba0942311`.
- **Commit funcional (`SOURCE_CODE_SHA`):** `bfcae68878536d8d6f4b4f43add06c2eba40ac2a` (`2` archivos, `+119/-33`).
- **Cambios aplicados:**
  1. **`N5-CI-PREFX-SEC` (`tools/run_block12_prefx_reproduction.sh`):** parche temporal acotado dentro del worktree descartable `$prefx_root` antes de `dotnet build`, sustituyendo únicamente la coincidencia exacta (`count == 1`) `<PackageReference Include="Microsoft.AspNetCore.Mvc.NewtonsoftJson" Version="10.0.9" />` por `10.0.16`, con post-check fail-closed, verificación estricta de `git diff --name-only` y trazabilidad `BLOCK12_PREFX_TEMP_SECURITY_OVERLAY=APPLIED`. Conserva intactos ambos SHA históricos, código funcional, harness, `NuGetAudit`/`NU1903` bloqueantes y todos los marcadores de reproducción.
  2. **`N5-CHAIN-LECTURA` (`CalculoConfiguracionPublicationOracleIntegrationTests.cs` — `VerifyPhysicalFormBindingsAndRuntimeOnXeAsync`):** en la fixture publicada sintética controlada (`VER_ID = 9902`, esquema descartable XE), construye la definición completa con las 7 declaraciones centrales exactas (`F03`–`F09`: `formulaModo="central"`, `formulaCodigo`, `formulaVersionId = FOV_ID` real, `formulaVersion = 1`), snapshots y pines `runtimeCalculo`, persiste `VER_JSON` vía `OracleDbType.Clob` + `VER_HASH` y los 7 `RL_MR_FORMULA_USOS` reales, relee físicamente `VER_JSON` (CLOB) y `VER_HASH` desde Oracle XE verificando igualdad y SHA-256, ejecuta el runtime real exclusivamente con el `VER_JSON` releído acreditando paridad 7/7 + `0.715`, y prueba dos rechazos fail-closed sobre copias en memoria sin mutar el registro persistido (omisión de `PESO_PREVENTIVO` y mismatch `formulaVersion=2` contra `RL_MR_FORMULA_USOS`).
- **Pendientes:** Quality Gate remoto integral (pasos 1–51 completos, incluidos 38 reproducción pre-fix, 45 `34/34` + `2006/2006` y 46 cadena API/exportaciones), revisión independiente de CHAT y UAT/aceptación de Javier. Issue #65 permanece `OPEN`; Nivel 6 no iniciado.

### Orden consolidada vigente N5-CI-CSS-BUDGET + N5-UX-CAT-UNICO + N5-V1-CATALOGOS (2026-12-10 — ANTIG)

- **Contexto / Orden:** comentario CHAT `#7595067101` (reasignando íntegramente a `ANTIG` el alcance visual y funcional de `#7594769114` más el bloqueo del paso 49 del Quality Gate `48602638786` en `9f47813d`). En `48602638786` pasaron los pasos 1–48 y 51 (`1,545` backend, `1,237` frontend, `107` E2E, `47/47` XE, paso 38 reproducción histórica con overlay `10.0.16`, paso 45 `34/34` fórmulas y `2,006/2,006` resultados, paso 46 cadena física Oracle XE/API/exportaciones, seguridad npm); único fallo en paso 49 (`Build multistage frontend container`) porque `configuracion-calculo.component.scss` alcanzó `9.76 kB` frente al límite de `8.00 kB` (`+1.75 kB`), dejando paso 50 (no-root) omitido.
- **Commit funcional (`SOURCE_CODE_SHA`):** `7d75b5f3c762b6d63e92fe1d550e207109c6af50` (`14` archivos, `+1098/-195`).
- **Cambios aplicados:**
  1. **`N5-CI-CSS-BUDGET` (`configuracion-calculo.component.scss` + `.html`):** simplificación arquitectónica real eliminando reglas obsoletas, overrides `!important` contra clases Tailwind, bloques `@media` duplicados y estilos de tarjetas/filtros rechazados, conservando intactos `angular.json`, `Dockerfile`, presupuestos `4 kB / 8 kB`, estilos globales, Fórmulas/Funciones/Parámetros/Reglas y la geometría aprobada de Publication Gate (`1280×720`–`1920×1080`, `1024×768` y fallback `max-height:660px`). Estimación estática del stylesheet tras limpieza: `5.42 kB` minificado (frente a `9.63 kB` minificado / `9.76 kB` compilado previos; tamaño real compilado a certificar por CI paso 49).
  2. **`N5-UX-CAT-UNICO` (`configuracion-calculo.component.ts/.html/.scss`, `matrices-riesgos-ciclo-integral.component.html/.scss`, `form-builder.component.html`):**
     - Biblioteca única de catálogos institucionales activos (dinámica desde Oracle; actualmente `15` activos / `130` elementos, sin hardcodear), eliminando definitivamente filtros/agrupaciones visuales `Captura y otros` / `Cálculo`, contadores desglosados, insignias repetitivas, textos genéricos, encabezados duplicados y aviso permanente de metodología.
     - Título único `Catálogos institucionales`, contador dinámico, buscador sin acentos por nombre/código, checkbox compacto `Incluir inactivos` (desactivado por defecto) y recarga institucional (`refresh`).
     - `CAT_NOMBRE` como título principal en lista y detalle de Configuración de cálculo y en la pestaña Catálogos del constructor; `CAT_CODIGO` solo para búsqueda/identidad y desambiguación secundaria; metadatos técnicos (`ID`, código, revisión, `CREV`, rol técnico, elegibilidad, origen, hash SHA-256 y snapshots exclusivos de metodología como `MR_NIVEL_RIESGO`) disponibles bajo demanda en `Información técnica` cerrada por defecto (`aria-expanded`, sin `<details>`/`<summary>`), manteniendo errores y discrepancias visibles directamente sin expandir.
     - Navegación superior del ciclo compactada exclusivamente cuando `vista() === 'configuracion'` (`position: static`, una fila, sin párrafo genérico ni solapamiento), devolviendo `~445 px` de altura útil al panel `.catalog-layout` a `1280×720` con tarjetas de altura natural (`flex: 0 0 auto`) y scroll vertical independiente en lista y detalle.
  3. **`N5-V1-CATALOGOS` (`form-builder.component.ts/.html`, `matrices-riesgos.component.ts/.html`):**
     - Reutiliza el flujo autorizado existente `POST /api/matrices-riesgos/formularios/{id}/recuperar-catalogos` (`MatricesRiesgosService.recuperarCatalogosAprobados` → `MatricesRiesgosRepository.RecuperarCatalogosAprobadosAsync` → `CatalogLibraryMerger.IncludeApproved`), exponiendo el botón canónico `#btn-recuperar-catalogos-biblioteca` (`action="sync"`, confirmación institucional) exclusivamente para borradores editables (`VER_ESTADO='DRAFT'`, `VER_VIGENTE=0`, administrador, con `verHash`), recargando la definición autoritativa persistida (`GET /formularios/{id}`), detectando conflictos sin sobrescribir (p. ej. `MR_REGIMEN_AFECTADO` rev anterior) y bloqueando versiones publicadas/vigentes o `MP01` histórico.
  4. **Pruebas de regresión añadidas/actualizadas (para ejecución en CI):**
     - `configuracion-calculo.component.spec.ts`: contrato de biblioteca única de `15` activos (`130` elem.), `CAT_NOMBRE` principal, búsqueda por nombre/código, inactivos bajo demanda, `Información técnica` cerrada por defecto, `MR_NIVEL_RIESGO` excluido del listado, discrepancias/errores y anomalía de `CAT_NOMBRE` vacío.
     - `form-builder.catalog-source-of-truth.spec.ts`: jerarquía por `CAT_NOMBRE` en constructor y visibilidad/emisión de `#btn-recuperar-catalogos-biblioteca` solo en borradores editables.
     - `matrices-riesgos.component.formulario-persistencia.spec.ts`: incorporación `11 -> 15` persistida en V1 editable, detección de conflicto sin sobrescritura y bloqueo de versiones históricas/vigentes.
     - `CatalogLibraryMergerTests.cs`: prueba sintética `11 + 4 -> 15` (`130` elementos, `rolSemantico="CALCULO"` preservado, asociaciones intactas, idempotencia y rechazo por conflicto `MR_REGIMEN_AFECTADO` rev1 vs rev4).
     - `matrices-uat-integral.spec.ts`: regresión E2E geométrica `N5-UX-CAT-UNICO` en `1280×720`, `1366×768`, `1420×732`, `1440×900`, `1024×768` y `390×844` (altura `>= 300 px`, `>= 4` tarjetas completas sin solape, `>= 3` filas completas de detalle, scroll al 15.º catálogo y al 35.º elemento, cero overflow horizontal), preservando íntegra `N5-UI-PG`.
- **Procedimiento autorizado para Javier (incorporación de los 15 catálogos en V1 editable):**
  1. En **Matrices de Riesgos → Plantillas**, abrir el detalle de la familia del borrador V1 en construcción y verificar que la versión objetivo tenga `Estado = Borrador (DRAFT)` y `Vigencia = NO VIGENTE` (no aplicar sobre `MP01` histórico ni versiones `PUBLISHED`).
  2. Abrir la versión con **Editar definición** y guardar antes cualquier cambio local pendiente.
  3. Ingresar a la pestaña **Catálogos** del constructor y pulsar el botón **Sincronizar catálogos institucionales faltantes** (`#btn-recuperar-catalogos-biblioteca`, icono `sync`).
  4. Confirmar el diálogo institucional: el backend valida `VER_ESTADO='DRAFT'`, `VER_VIGENTE=0` y `VER_HASH`, agrega los 4 catálogos institucionales faltantes sin duplicar ni sobrescribir asociaciones/revisiones existentes, registra auditoría `RECUPERAR_CATALOGOS_APROBADOS` y recarga automáticamente el borrador mostrando los `15` catálogos persistidos en `VER_JSON`. Si alguna revisión previa difiere del maestro vigente (p. ej. `MR_REGIMEN_AFECTADO`), el sistema informa el conflicto exacto sin sobrescribir.
- **Pendientes:** Quality Gate remoto integral del nuevo SHA (acreditando paso 49 `< 8.00 kB`, paso 50 usuarios no-root `app`/`nginx`, y todas las suites backend/frontend/XE/E2E), revisión independiente de CHAT y aceptación visual/funcional expresa de Javier. Issue #65 permanece `OPEN`; Nivel 6 no iniciado.

### Orden residual vigente N5-UX-DEPURACION + N5-SYNC-SEGURIDAD + N5-REV-LOCAL (2026-12-10 — ANTIG)

- **Contexto / Orden:** comentario CHAT `#7596389482` sobre línea base verde `208cf667bfaa9876ab1148d31f24be7e4fdd748c` (Quality Gate `48612077529` `COMPLETED_SUCCESS`: pasos 1–52 en `PASS`, `1,546` backend, `109` suites frontend, `108` E2E, `47/47` XE, paso 49 CSS compilado `5.50 kB <= 8.00 kB`, paso 50 contenedores no-root `PASS`). El propietario rechazó expresamente la compactación especial de la barra superior del ciclo en `Configuración de cálculo`, el apartado `Información técnica` en Catálogos y la jerga técnica expuesta en las cinco pestañas. Intervención exclusiva de `ANTIG`.
- **Commit funcional (`SOURCE_CODE_SHA`):** `5353034eebacb483e41b654b663b2168e9cd15d0` (`13` archivos, `+888/-333`).
- **Cambios aplicados:**
  1. **`N5-UX-NAV` (`matrices-riesgos-ciclo-integral.component.html/.scss`):** restituida byte a byte la barra superior aprobada de `9f47813d` (`position: sticky`, encabezado y subtítulo siempre visibles, 5 botones en posición idéntica en todas las vistas, cero clases `is-compact` condicionales). La altura útil de `Configuración de cálculo` se controla exclusivamente por su layout interno (`configuracion-calculo.component.scss`: `calc(100dvh - 14.75rem)` en workspace y `calc(100dvh - 16.25rem)` con `min-height: 0` en `.has-publication-gate`).
  2. **`N5-UX-TEXTO` (las 5 pestañas de `configuracion-calculo` + listado/detalle de Catálogos en `form-builder.component.html`):**
     - Eliminados subtítulos de códigos técnicos (`F01_*`, `PESO_*`, `MR_*`, `CAT_*`), descripciones técnicas autogeneradas (`Traducción semántica segura...`, referencias Excel `Columna L` / `Matriz Consolidada!L2`, `Sin descripción registrada`), columnas `Hash` y `Contrato` (`MAX_V1`), etiquetas `allowlist`/`DSL`/`Tipo base`/`FUENTE OPERATIVA`/`IDENTIDAD DE REGLA` y cintas genéricas redundantes.
     - Tipos de dato traducidos al español (`Decimal`, `Entero`, `Sí o no`, `Texto`, `Fecha`); funciones nativas con nombres legibles en español; preservados intactos los formularios especializados de creación/edición y el `Publication Gate`.
     - **Reglas de cálculo:** verificada contra backend (`01_semillas_datos_iniciales_modelo_17_tablas.sql:274-279`, `MetodologiaFormularioDtos.cs:9-59`, `MatricesRiesgosRepository.cs:3961-4007, 4488-4565`), presentando ficha funcional comprensible para `CALCULO_VRI_VRR` v`1.0` (`Cálculo del riesgo inherente y residual`, metodología `Matriz de Riesgos LA/FT`, enfoque `Escala aditiva de riesgo (1 a 9) con ponderación de controles`), sin inventar reglas ni alterar el motor matemático.
     - **Catálogos institucionales:** retirado **por completo** el botón y apartado `Información técnica` (sin trasladarlo a modal, tooltip ni acordeón), conservando intactas en memoria todas las validaciones de revisión, conciliación, hashes y discrepancias; conservada la biblioteca única de 15 catálogos activos (dinámica desde Oracle), buscador por nombre o código y `Incluir inactivos`; homónimos de efectividad de controles (`MR_EFECTIVIDAD_CONTROLES` ID 33 vs `CAT_EFECTIVIDAD_ESCALA` ID 41) desambiguados mediante aclaración funcional derivada exclusivamente de `rolSemantico` (`Opciones del formulario` vs `Referencia de cálculo`, sin prefijos ni códigos visibles); tabla de detalle con `Referencia`/`Valor`/`Estado` en catálogos de cálculo con clave matemática y `#`/`Valor`/`Estado` en captura; eliminados subtítulos de código en la lista y encabezado de detalle de Catálogos del Constructor.
     - Presupuesto CSS `configuracion-calculo.component.scss`: `6.00 kB` raw / `4.85 kB` minificado estático (menor aún que la línea base verde `5.50 kB` y muy por debajo de `8.00 kB`), sin modificar `angular.json`, `Dockerfile` ni estilos globales.
  3. **`N5-SYNC-SEGURIDAD` (`form-builder.component.ts`, `matrices-riesgos.component.ts/.html`):**
     - `FormBuilderComponent` mantiene `baselineSerializadoPersistido` y calcula `tieneCambiosLocalesSinGuardar()` (modelo serializado vs baseline, `bajasCatalogoPendientes`, `catalogosNuevosLocales`, edición abierta de catálogo/elemento y edición no aplicada de JSON avanzado). Si existen cambios locales sin guardar, bloquea la sincronización antes de confirmar y antes de emitir `POST`, sin autoguardar ni descartar cambios locales.
     - `MatricesRiesgosComponent.recuperarCatalogosDesdeBuilder` agrega guardia anti doble clic (`confirmandoRecuperacionCatalogos`), exige estado limpio, fija `targetVersionId`/`targetHash` antes de `confirmation.confirm(...)`, revalida identidad/estado/vigencia/hash tras la confirmación y, después de un `POST` con `agregados > 0`, exige coincidencia exacta de `verId` y `verHash` en `GET /formularios/{id}`; ante error de recarga o divergencia de hash aplica **fail-closed** activando `soloLecturaDefinicion.set(true)` con aviso explícito sin reportar éxito.
  4. **Regresiones automatizadas actualizadas/añadidas (para CI):**
     - `configuracion-calculo.component.spec.ts`: actualizada aserción de trazabilidad limpia, cobertura de biblioteca única con homónimos y ausencia total de `Información técnica`, y nuevo caso `N5-UX-DEPURACION` cubriendo las 5 pestañas.
     - `form-builder.catalog-source-of-truth.spec.ts`: verificación de ausencia de códigos visibles, desambiguación humana de homónimos y bloqueo `N5-SYNC-SEGURIDAD` ante cambios locales sin guardar.
     - `matrices-riesgos.component.formulario-persistencia.spec.ts`: nuevo caso `N5-SYNC-SEGURIDAD` cubriendo cambios locales sin guardar, cancelación, mutación de versión/hash durante confirmación, falla de recarga `GET` (fail-closed) y divergencia de hash (fail-closed).
     - `frontend/rl-app/e2e/matrices-uat-integral.spec.ts`: actualizadas selecciones limpias en Fórmulas y `N5-UI-PG`, actualizada `N5-UX-CAT-UNICO` (`1280×720`, `1366×768`, `1420×732`, `1440×900`, `1920×1080`, `1024×768`, `390×844`, homónimos, cero `Información técnica`) y añadida `N5-UX-NAV` validando geometría idéntica de barra y 5 botones en las 5 vistas del ciclo (`<= 1 px`, `position: sticky`, encabezado visible) y ficha limpia de `Reglas de cálculo`.

#### Reconciliación `N5-REV-LOCAL` (auditoría local de solo lectura — cero borrados ni staging de archivos ajenos)

| Hallazgo / Archivo local inspeccionado | Clasificación | Evidencia y tratamiento |
| --- | --- | --- |
| `database/19_matrices_riesgos/transicion/55_precheck_catalogos_versionados_solo_lectura.sql`, `56_ddl_catalogos_versionados.sql`, `57_postcheck_catalogos_versionados_solo_lectura.sql`, `58_rollback_catalogos_versionados.sql` | `CONFIRMADO` / `NO APLICA` | Archivos locales sin seguimiento (`??`) correspondientes a borradores previos para las 8 columnas de gobernanza no autorizadas (el remoto ya posee los scripts oficiales `55_ddl_catalogos_snapshots_persistentes.sql`, `56_rollback_*`, `59_*` y `66_*`). Se confirmaron los defectos técnicos señalados por `COD` (`GROUP BY CAT_CODIGO` sin `UPPER(TRIM(...))`, `57` solo `SELECT` sin `RAISE_APPLICATION_ERROR`, `58` `DROP` destructivo revisando solo `CAT_ESTADO`/`CAT_VERSION`). Conservados intactos fuera de stage; nunca ejecutados ni publicados. |
| `artifacts/qa-final-comprehensive.spec.ts` | `CONFIRMADO` / `NO APLICA` | Archivo local sin seguimiento (`??`) en cuarentena; confirmados la falta de validación de BD destino, fallback silencioso `createdEvaId || 20` (L101) y guardas `if (await ...isVisible())`. Conservado intacto en cuarentena fuera de stage; nunca ejecutado ni eliminado. |
| `frontend/rl-app/scripts/run-e2e.mjs` y `frontend/rl-app/playwright.config.ts` | `NO APLICA` | El ejecutor oficial pasa `E2E_BASE_URL=http://127.0.0.1:${E2E_PORT ?? 4201}` (L9–10, L80) y Playwright consume `process.env['E2E_BASE_URL'] ?? 'http://127.0.0.1:4200'` (L18). Verificado `108 PASS / 7 SKIP` en Quality Gate `48612077529`; el comando oficial es `npm run e2e`. No requiere cambios. |
| 16 archivos rastreados con ediciones locales preexistentes del entorno (`Matrices de Riesgos.xlsx`, `RL.API.csproj`, `InstitutionalProjectionOracleIntegrationTests.cs`, `06_reconstruir_modelo_17_tablas.sql`, `transicion/README.md`, `ISSUE-60-C60-EVIDENCIA-2026-12-02.md`, 7 specs E2E reales, `telemetry-test.ts`, `Block7OracleE2EHost/Program.cs`, `run_block7_oracle_e2e.sh`) + artefactos/worktrees no rastreados | `NO APLICA` | Ajenos al alcance de `#7596389482`; preservados íntegramente fuera del stage selectivo. |

- **Verificación local:** auditoría estática integral (`B01`, `B04`, tema dinámico, `ux-action-icon-only`, contratos DTO/TS, presupuesto SCSS `4.85 kB` minificado estático, paridad byte a byte de `matrices-riesgos-ciclo-integral` contra `9f47813d`, y `git -c core.whitespace=cr-at-eol diff --cached --check` = `PASS`). Cero pruebas, compilaciones, lint, Docker, Oracle XE ni Playwright locales.
- **Pendientes:** Quality Gate remoto del nuevo SHA, revisión independiente de `CHAT` y aceptación visual/funcional expresa de Javier. Issue #65 permanece `OPEN`; Nivel 6 no iniciado.

### Orden consolidada vigente N5-CI-STRICT + N5-DOBLE-PANEL + N5-CAT-GESTOR + N5-CAT-REUTILIZACION (2026-12-10 — ANTIG)

- **Contexto / Orden:** comentario CHAT `#7597646193` sobre `HEAD=55ee0798d174067ad42b537314ac88508a49618c` (código `5353034e`; Quality Gate `48622410025` falló en paso 16 ESLint `eqeqeq` en `configuracion-calculo.component.ts:497`; línea base verde previa `208cf667` / Gate `48612077529` `SUCCESS`, CSS `5.50 kB`). Intervención exclusiva de `ANTIG` (sin edición concurrente de `COD`).
- **Commit funcional (`SOURCE_CODE_SHA`):** `613f5ae091240c0be573f908af899ec82283e584` (`28` archivos, `+2697/-223`).
- **Cambios aplicados:**
  1. **`N5-CI-STRICT`:** reemplazada `version.maxArity == null` por `(version.maxArity === null || version.maxArity === undefined)` en `configuracion-calculo.component.ts` (preservando la distinción entre `0` y sin límite superior) y añadida regresión unitaria para `null`, `undefined`, `0/0`, `1/1` y rango `2..4`.
  2. **`N5-DOBLE-PANEL` (`configuracion-calculo.component.html/.scss/.ts`):** estandarizado un layout permanente de dos tarjetas (`38% / 62%` en `>= 1280px`, apilado en `< 1280px`) para **Fórmulas**, **Funciones**, **Parámetros** y **Catálogos**. Eliminado el ocultamiento condicional de la tarjeta derecha cuando no hay selección y retirada la reducción de altura de Parámetros (`.is-compact-collection`). Buscador, contador, `Incluir inactivos`, recarga, `+ Nuevo catálogo` y navegación anterior/siguiente integrados **dentro** de la tarjeta izquierda de Catálogos. Tarjeta derecha permanentemente visible con mensaje breve sin selección (`Seleccione una fórmula/función/parámetro/catálogo para consultar su información.`). Presupuesto CSS `configuracion-calculo.component.scss`: `5,091` bytes raw / `4,646` bytes minificado estático (`~4.54 kB`, con margen `> 3.4 kB` bajo el límite de `8.00 kB`) sin modificar `angular.json`, `Dockerfile` ni CSS global. Barra superior sticky del ciclo preservada sin cambios.
  3. **`N5-CAT-GESTOR` + compatibilidad real `BasePersisted` vs `Governed`:**
     - **Backend (`CatalogWorkflowSchema.cs`, `ICatalogoRepository.cs`, `CatalogoRepository.cs`, `ICatalogoService.cs`, `CatalogoService.cs`, `CatalogosController.cs`):**
       - `EnsureGovernedWorkflowAvailable` protege las 8 mutaciones de `CatalogoRepository` contra `ORA-00904` en `BasePersisted` (Oracle institucional tiene `0/8` columnas de gobernanza).
       - `CatalogosController.EjecutarMutacionAsync` mapea `ArgumentException`→`400`, `KeyNotFoundException`→`404`, `InvalidOperationException`→`409` (eliminando `HTTP 500` por conflictos de esquema/dominio).
       - Nuevo endpoint seguro `POST /api/catalogos/matrices/{id}/retirar` (`Administrador`, módulo `2`, `[AuditRequired]`) con validación de dependencias activas en `RL_MR_CALC_PUBLICACION_DEPS` y `RL_MR_VERSIONES_FORMULARIO` (`DRAFT`/`VIGENTE`), bloqueo de identidad y auditoría.
       - Corregida `CatalogoRepository.AuditarAsync` para registrar `AUD_ACCION IN ('INSERT','UPDATE')` compatible con `CK_RL_AUD_ACCION` (incluyendo `evento` en `AUD_DATOS_NVO`), y `AprobarCatalogoAsync` para retirar también filas previas `LEGACY_REVIEW` al aprobar una nueva versión.
       - `ICatalogoService.RetirarCatalogoAsync` incorpora implementación por defecto de interfaz para preservar compatibilidad sin editar `tools/Block7OracleE2EHost/Program.cs` (que tiene ediciones locales ajenas).
     - **Paquete DBA de PROPUESTA (Oracle 11g, probado únicamente en XE descartable de CI; NUNCA ejecutado en Oracle institucional):**
       - `database/19_matrices_riesgos/transicion/67_precheck_catalogos_gobernanza_solo_lectura.sql` (solo lectura, `UPPER(TRIM(CAT_CODIGO))`, `ORA-20701..20705`).
       - `database/19_matrices_riesgos/transicion/68_ddl_catalogos_gobernanza_propuesta.sql` (`8` columnas, reemplazo `UQ_RL_MR_CAT_COD`→`UQ_RL_MR_CAT_COD_VER`, `CK_RL_MR_CAT_VER`, `CK_RL_MR_CAT_ESTADO`, `UX_RL_MR_CAT_COD_ACTIVO`, backfill desde últimas revisiones sin alterar snapshots ni `MP01`).
       - `database/19_matrices_riesgos/transicion/69_postcheck_catalogos_gobernanza_solo_lectura.sql` (solo lectura, verifica 8 columnas, restricciones, índice y cero anomalías).
       - `database/19_matrices_riesgos/transicion/70_rollback_catalogos_gobernanza_propuesta.sql` (fail-closed: aborta con `ORA-20741`/`20742` si existen borradores, revisiones, aprobados o multiversión gobernados).
     - **Frontend (`catalogo.models.ts`, `catalogo.service.ts`, `configuracion-calculo.component.ts/.html`):** consume `GET /api/catalogos/matrices/biblioteca/administracion` (`flujoGobernadoDisponible`); en `BasePersisted` conserva consulta limpia de `15` activos + `3` inactivos con aviso explícito de solo lectura y controles de escritura ocultos; en `Governed` habilita crear borrador, editar nombre/finalidad, agregar/editar/reordenar/activar-desactivar elementos, enviar a revisión, aprobar por actor distinto, crear nueva versión preservando histórico y retirar lógicamente; mantiene `DRAFT`/`IN_REVIEW` visibles aun sin marcar `Incluir inactivos`, verifica respuestas `true`/IDs positivos y bloquea escrituras (`catalogosEscrituraBloqueada`) en fail-closed si falla la recarga posterior.
  4. **`N5-CAT-REUTILIZACION` y uso voluntario de recursos (`matrices-riesgos.component.ts/.html`, `form-builder.component.ts/.html`, `form-builder-inspector.component.ts/.html`):**
     - `abrirDefinicion` consulta dinámicamente la biblioteca central (`cargarCatalogosCentrales`) sin mutar ningún borrador abierto ni su `VER_HASH`.
     - El Constructor mantiene `this.model().catalogos` como fuente de verdad de los snapshots persistidos, expone los catálogos centrales aprobados en el Inspector y en la pestaña Catálogos (`Disponible`, `Nueva revisión disponible`, `Pendiente de aprobación` bloqueado para `DRAFT`/`IN_REVIEW`), incorpora **únicamente** el catálogo elegido al asociarlo o solicitarlo, exige confirmación explícita para actualizar una revisión individual sin sobrescribir otros catálogos ni versiones publicadas, y preserva formularios genéricos con `0` catálogos y `0` fórmulas/funciones/parámetros.
     - Refuerzo `N5-SYNC-SEGURIDAD`: revalidación de cambios locales tras confirmación y rechazo fail-closed si `resultado.hash` viene vacío.

#### Matriz `BasePersisted` vs `Governed`

| Capacidad | Esquema actual institucional (`BasePersisted`, 0/8 columnas) | Esquema gobernado (`Governed`, tras aprobación DBA de scripts `67–70`) |
| --- | --- | --- |
| Consulta de biblioteca (`15` activos + `3` inactivos) y elementos | Habilitada (`GET /matrices/biblioteca/administracion` devuelve `flujoGobernadoDisponible=false`) | Habilitada (`flujoGobernadoDisponible=true`, agrupación lógica por `UPPER(TRIM(codigo))` y selector de versiones) |
| Crear/editar borrador, elementos, enviar a revisión, aprobar, nueva versión, retirar | Bloqueada de forma controlada: UI oculta botones de escritura y muestra aviso de solo lectura; API devuelve `HTTP 409` sin `ORA-00904` ni `HTTP 500` | Habilitada end-to-end con separación de actores, `RL_MR_CATALOGOS_REVISIONES` inmutable, validación de dependencias al retirar y auditoría transaccional |
| Reutilización voluntaria en Constructor (múltiples borradores/familias y formularios genéricos con 0 recursos) | Habilitada para los 15 catálogos activos persistidos sin mutar otros borradores ni obligar catálogos | Habilitada de inmediato para todo catálogo aprobado/versionado nuevo sin crear nuevas versiones de formulario ni sobrescribir snapshots existentes |

#### Cobertura de pruebas incorporadas (para ejecución en GitHub Actions)

- **Backend unitarias/contrato:** `CatalogosModuleTests.cs` (`409` esquema/dominio + `200` retiro), `CatalogWorkflowSchemaTests.cs` (`EnsureGovernedWorkflowAvailable`).
- **Backend físicas Oracle XE (`CalculoConfiguracionPublicationOracleIntegrationTests.cs`):**
  - Paso 4c (`ISSUE65_XE_N5_CAT_BASEPERSISTED_GUARD=PASS`): `flujoGobernadoDisponible=false`, rechazo `HTTP 409` en `BasePersisted` y `67_precheck_catalogos_gobernanza_solo_lectura.sql`.
  - Paso 17 (`ISSUE65_XE_N5_CAT_GESTOR_AND_REUSE=PASS`): propuesta DBA `68` + postcheck `69`, `HTTP 403` Analista, ciclo completo CRUD/elementos/duplicado `409`/revisión/autoaprobación `409`/aprobación distinto actor/versión v2 preservando snapshot v1/rollback por falla de auditoría, reutilización voluntaria en dos borradores `9911`/`9912` + validación de formulario genérico con 0 recursos, disponibilidad inmediata de catálogo B, bloqueo de retiro `409` en uso vs retiro `200` sin uso, y rollback `70` fail-closed (`ORA-20741`).
- **Frontend unitarias:** `configuracion-calculo.component.spec.ts` (doble panel permanente en 4 pestañas, `N5-CI-STRICT` 5 casos de aridad, `N5-CAT-GESTOR` `BasePersisted` + ciclo `Governed` + cancelación + rechazo `false` + fail-closed recarga), `form-builder.catalog-source-of-truth.spec.ts` (`N5-CAT-REUTILIZACION` + formulario genérico sin recursos), `matrices-riesgos.component.formulario-persistencia.spec.ts` (carga central sin mutar borrador + error + hash vacío fail-closed).
- **Playwright E2E (`matrices-uat-integral.spec.ts`):** actualización `N5-UX-CAT-UNICO` (buscador dentro de tarjeta izquierda) y nueva prueba `N5-DOBLE-PANEL y N5-CAT-GESTOR` (estabilidad geométrica `<= 1 px` de ambas tarjetas en 4 pestañas y 5 viewports desktop `1280×720`–`1920×1080`, altura completa de Parámetros, responsive `1024×768` y `390×844`, crear/cancelar sin escritura y alta de borrador + elemento en `Governed`).

#### Guía de uso para el propietario (Javier Mejía)

1. **En el esquema institucional actual (`BasePersisted`, sin DDL DBA):**
   - En **Configuración de cálculo**, las pestañas **Fórmulas**, **Funciones**, **Parámetros** y **Catálogos** muestran siempre las dos tarjetas fijas (`38% / 62%`) con búsqueda y navegación integradas dentro de la tarjeta izquierda.
   - En **Catálogos**, se consultan dinámicamente los 15 catálogos activos (y 3 inactivos bajo demanda) en modo solo lectura institucional con aviso explícito; no se producirán errores `HTTP 500`/`ORA-00904`.
   - En el **Constructor de Formularios**, al abrir cualquier borrador se listan dinámicamente los catálogos centrales aprobados para incorporarlos voluntariamente uno por uno sin alterar otros borradores ni exigir recursos en formularios genéricos.
2. **Para habilitar administración completa de catálogos centrales (`Governed`):**
   - Solo mediante canal DBA autorizado, revisar y ejecutar en ventana controlada `67_precheck_catalogos_gobernanza_solo_lectura.sql` → `68_ddl_catalogos_gobernanza_propuesta.sql` → `69_postcheck_catalogos_gobernanza_solo_lectura.sql` (conservando `70_rollback_catalogos_gobernanza_propuesta.sql` para reversión previa a creación de datos gobernados). Al aplicarse, la interfaz habilitará automáticamente `+ Nuevo catálogo`, edición de borrador/elementos, envío a revisión, aprobación por segundo administrador, versionamiento y retiro lógico seguro.

- **Verificación local:** auditoría estática integral (`0` `eqeqeq`, `0` `any` en código nuevo, simulador `ux-action-icon-only` `0` infracciones, `B04` `0` `<details>`, tema dinámico limpio, SCSS `4,646` bytes minificados estáticos `< 8,192` bytes, contratos `CatalogApprovalRevisionContractTests`/`MatricesRiesgosRepositorySqlContractTests` `PASS`, scripts `67`/`69` con `0` tokens DML/DDL/transaccionales, y `git -c core.whitespace=cr-at-eol diff --cached --check` = `PASS`). Cero pruebas, compilaciones, lint, Docker, Oracle XE ni Playwright locales.
- **Pendientes:** Quality Gate remoto del nuevo SHA, revisión independiente de `CHAT`, aceptación visual/funcional expresa de Javier y eventual revisión/aprobación DBA de los scripts propuesta `67–70`. Issue #65 permanece `OPEN`; Nivel 6 no iniciado.

### Orden residual prioritaria N5-CI-XE + N5-CAT-GESTOR + N5-CAT-REUTILIZACION (2026-12-10 — ANTIG)

- **Contexto / Orden:** comentario CHAT `#7599146379` tras revisión independiente del Quality Gate `48634999185` (`COMPLETED/FAILURE`, SHA `fa505f5dd29d509540d5fa5276e14e1c0db51b4e`, código `613f5ae091240c0be573f908af899ec82283e584`). Pasaron seguridad npm, analizadores .NET, ESLint, controles estáticos, build Release, usuarios 2/2, repositorio Matrices XE 16/16, migración 62 y todos los marcadores XE previos al paso 17; falló `VerifyCentralCatalogManagerAndVoluntaryReuseOnXeAsync` (L1356) porque `AddCatalogRevision2Async` insertó v2 con nombre `"Nivel Efectividad v2"` sin actualizar `CAT_NOMBRE` del maestro (`CAT_EFECTIVIDAD_NIVEL`), causando `InvalidOperationException` al leer la biblioteca completa.
- **Commit funcional (`SOURCE_CODE_SHA`):** `2037c6e38ff751aa647d6b33b714ba0d9fb4e049` (`14` archivos, `+690/-171`).
- **Cambios aplicados:**
  1. **P0 — Fallo real Oracle XE y regresión de coherencia maestro/snapshot:**
     - En `CalculoConfiguracionPublicationOracleIntegrationTests.cs` (`AddCatalogRevision2Async`), el snapshot v2 conserva el `CAT_NOMBRE` físico real de `CAT_EFECTIVIDAD_NIVEL` (junto con `rolSemantico: "CALCULO"`), manteniendo intactos el pin histórico v1, los valores v2, hashes y todos los asserts previos.
     - En `CatalogosController.cs` (`BibliotecaAprobada`), los errores de dominio/integridad se mapean vía `EjecutarMutacionAsync` a `HTTP 409` seguro (nunca `HTTP 500`, ni se ocultan con `200`/lista vacía).
     - Añadida regresión física en XE que diverge temporalmente `CAT_NOMBRE`, verifica rechazo `HTTP 409` con mensaje `"no coincide con su identidad"`, restaura el nombre físico y verifica `HTTP 200` con v2 y pin histórico v1 intacto.
  2. **P0 3.1 — Reutilización verdaderamente optativa en backend y exclusión de `DRAFT`:**
     - `CatalogoRepository.cs:134`, `MatricesRiesgosRepository.cs:318` y `CatalogLibraryMerger.cs:57`: retirado `'DRAFT'` de las consultas/filtros de biblioteca elegible (`APPROVED`, `PERSISTED`, `LEGACY_REVIEW` únicamente; ningún `DRAFT`/`IN_REVIEW` es ejecutable por esa vía).
     - `MatricesRiesgosRepository.cs` (`CrearBorradorFormularioAsync` y `ClonarVersionFormularioAsync`): distingue plantillas canónicas (`ContieneCamposCanonicosInstitucionales(jsonConfig)`) de formularios genéricos optativos; los formularios genéricos conservan `catalogos: []` sin materializar automáticamente toda la biblioteca central, y las clonaciones conservan los snapshots de origen sin sobrescribirlos ni inyectar catálogos ajenos (preservando locks, validación de identidad, metadatos persistidos, exclusión de retirados y recuperación explícita `RecuperarCatalogosAprobadosAsync`).
     - Actualizados `CatalogLibraryMergerTests.cs` y `MatricesRiesgosRepositorySqlContractTests.cs` exclusivamente en las expectativas obsoletas sustituidas (`DRAFT` excluido y `ContieneCamposCanonicosInstitucionales`).
  3. **P0 3.2 y 3.3 — Fuente autoritativa, selección explícita y actualización individual blindada:**
     - `matrices-riesgos.component.ts` (`cargarCatalogosCentrales`): usa `bibliotecaMatrices()` como única fuente autoritativa verificada (ID, código, versión, hash 64-hex, rol y elementos del mismo snapshot persistido), consulta `bibliotecaAdministracion()` solo como lectura secundaria para marcar pendientes `DRAFT`/`IN_REVIEW` sin ocultar revisiones aprobadas vigentes del mismo código, no mezcla metadatos/elementos de fuentes distintas, no fabrica `version: 1`/`PERSISTED`/`hash` y bloquea fail-closed la incorporación/actualización central si falla `bibliotecaMatrices()`, preservando los snapshots guardados del borrador.
     - `form-builder.component.ts`: `agregarCampoASeccion` deja `codigoCatalogo: undefined` en selectores genéricos (cero asociación implícita por posición); `alCambiarPropiedadCampo` incorpora un catálogo central únicamente cuando `codigoCatalogo` cambia explícitamente a un catálogo verificado y compatible (rechaza `CALCULO` en captura, pendientes o biblioteca en error); `actualizarRevisionCatalogoDesdeBiblioteca` incorpora guardia anti doble clic, exige borrador limpio (`!tieneCambiosLocalesSinGuardar()`), fija versión/hash/snapshot origen/central antes de confirmar y revalida todo tras confirmar (cancelación y divergencia preservan intacto el snapshot previo; sin autoguardado).
  4. **P0 3.4 y P0 4 — Prueba integral API+XE en dos familias reales y transición verdadera `0→8` de scripts DBA `67–70`:**
     - `68_ddl_catalogos_gobernanza_propuesta.sql` y `70_rollback_catalogos_gobernanza_propuesta.sql`: documentados commits implícitos de DDL en Oracle 11g, respaldo RMAN/DataPump previo obligatorio, puntos de no retorno y recuperación; `68` limita el backfill a `CAT_ESTADO='LEGACY_REVIEW'` (sin sobrescribir metadatos gobernados al reejecutarse); `70` valida `GROUP BY CAT_CODIGO` y `CAT_ESTADO IN ('DRAFT','IN_REVIEW','APPROVED','REJECTED') OR CAT_CREADOR_ID IS NOT NULL OR CAT_APROBADOR_ID IS NOT NULL` para permitir rollback limpio previo a operaciones gobernadas aun existiendo filas legadas inactivas `prue`/`PRUE`.
     - `69_postcheck_catalogos_gobernanza_solo_lectura.sql` (estrictamente solo lectura, `0` tokens DML/DDL/transaccionales): valida restricciones (`UQ_RL_MR_CAT_COD_VER` por columnas `CAT_CODIGO`+`CAT_VERSION`, `CK_RL_MR_CAT_VER`, `CK_RL_MR_CAT_ESTADO`) e índice único funcional (`UX_RL_MR_CAT_COD_ACTIVO` en `USER_IND_EXPRESSIONS`) por definición y unicidad, más concordancia integral de cada catálogo activo contra su última revisión (`version`, `hash`, `codigo`, `nombre` y `rolSemantico`).
     - `CalculoConfiguracionPublicationOracleIntegrationTests.cs`:
       - Nuevo paso `4d` (`ISSUE65_XE_DBA_67_70_TRUE_0_TO_8=PASS`) sobre `BasePersisted` real (`0/8` + filas legadas inactivas `prue`/`PRUE`): ejecuta `67 → 68 (0→8) → 69 → 68 (idempotente) → 69 → 70 (rollback permitido a 0/8 + UQ_RL_MR_CAT_COD)`.
       - Paso 17 (`VerifyCentralCatalogManagerAndVoluntaryReuseOnXeAsync`) sustituido por flujo HTTP API real contra XE (`POST /api/matrices-riesgos/familias`, `POST /api/matrices-riesgos/formularios/borrador`, `PUT /api/matrices-riesgos/formularios/{id}/definicion-v2`, `GET /api/matrices-riesgos/formularios/{id}`) en dos familias sintéticas distintas (`FAM_N5_OPT_1` y `FAM_N5_OPT_2`): acredita creación con `catalogos: []`, consulta sin alterar `VER_HASH`, asociación voluntaria de `CAT_N5_CENTRAL_A` solo en Familia 1, permanencia de Familia 2 en `0` recursos/`0` FUS, visibilidad de `CAT_N5_CENTRAL_B` (`DRAFT` pendiente, excluido de `/biblioteca`) sin nuevas versiones, bloqueo `409` de retiro con referencia real y retiro `200` sin referencia, más rollback `70` bloqueado (`ORA-20741`).
  5. **Pruebas unitarias frontend actualizadas:** `form-builder.catalog-source-of-truth.spec.ts` y `matrices-riesgos.component.formulario-persistencia.spec.ts` amplían cobertura para deduplicación `APPROVED` vs `DRAFT`, cero auto-selección en selector genérico, rechazo de `CALCULO` en captura, bloqueo por cambios sin guardar / cancelación / cambio de hash en actualización individual y fail-closed ante fallo de `bibliotecaMatrices()`.
- **Verificación local:** auditoría estática integral (`0` `eqeqeq`, `0` `any` en código nuevo, `verify_contracts.py` `PASS`, `67`/`69` con `0` tokens DML/DDL/transaccionales, SCSS `4,646` bytes `< 8,192`, `git -c core.whitespace=cr-at-eol diff --cached --check` = `PASS`). Cero pruebas, compilaciones, lint, Docker, XE ni Playwright locales; cero DDL/DML en Oracle institucional.
- **Pendientes:** Quality Gate remoto integral del nuevo SHA, revisión independiente de `CHAT`, aceptación visual/funcional expresa de Javier y decisión separada de Javier/DBA sobre la propuesta `67–70` (aún no autorizada para Oracle institucional). Issue #65 permanece `OPEN`; Nivel 6 no iniciado.

---

### Cierre prioritario de coherencia gobernada, clonación exacta, 16 pruebas XE y postcheck autoritativo (`#7599699633` — 2026-12-10, `ANTIG`)

- **Base evaluada:** `a5d2b6482fcf00c3ae744acf294b39df1b2aec45` (`SOURCE_CODE_SHA` previo `2037c6e38ff751aa647d6b33b714ba0d9fb4e049`, Quality Gate `48640333504` fallido en `Certify Matrices repository tests against disposable Oracle XE`: 12 PASS / 4 FAIL / 0 SKIP por contradicción entre creación `DRAFT` desde formularios en esquema `Governed` y exclusión de `DRAFT` en biblioteca elegible, más fuga de limpieza en `L1475 → L610`).
- **Nuevo `SOURCE_CODE_SHA`:** `aaa2ea1b541d08663d2429844daa87ef184033a6` (6 archivos selectivos: `CatalogLibraryMerger.cs`, `MatricesRiesgosRepository.cs`, `MatricesRiesgosRepositorySqlContractTests.cs`, `MatricesRiesgosRepositoryIntegrationTests.cs`, `CalculoConfiguracionPublicationOracleIntegrationTests.cs`, `69_postcheck_catalogos_gobernanza_solo_lectura.sql`).
- **Correcciones técnicas aplicadas (sin debilitar validaciones ni pruebas):**
  1. **Contrato único de elegibilidad y guarda gobernada de escritura:** se eliminó `"DRAFT"` de `CatalogLibraryMerger.BindInitialCanonicalFields`; en esquema `Governed` (`!fuenteMp01Legada`), `MatricesRiesgosRepository.PersistirCambiosCatalogoAsync` rechaza crear o mutar catálogos centrales desde el guardado de formularios (conservando compatibilidad `BasePersisted` y recuperación autorizada `MP01 v1`); `BloquearAsociacionesCatalogoAsync` exige `CAT_ACTIVO=1`, `CAT_ESTADO IN ('APPROVED','LEGACY_REVIEW')`, revisión coincidente con SHA-256 verificado y compatibilidad de rol (`CALCULO` rechazado en campos de captura no fórmula).
  2. **Separación creación / clon exacto / recuperación explícita y orden común de locks:** `CrearBorradorFormularioAsync` (`esClon: false`) ya no copia automáticamente la biblioteca central; `ClonarVersionFormularioAsync` (`esClon: true`) preserva exactamente los snapshots del origen sin invocar `FusionarBibliotecaAprobadaAsync(..., replaceForNewDraft: true)` y bloquea referencias activas a catálogos retirados; orden común `biblioteca → familia → recursos` cuando existen snapshots/referencias o clonación, ejecutando siempre `BloquearAsociacionesCatalogoAsync` ante referencias incluso si `catalogos` llega vacío, y cero bloqueos/dependencias para formularios genéricos vacíos.
  3. **Alineación integral de las 16 pruebas XE y contratos SQL (escritas/auditadas estáticamente; ejecución pendiente de CI):** `MatricesRiesgosRepositoryIntegrationTests.cs` usa el flujo real gobernado de `CatalogoRepository` (`CrearCatalogoMatricesAsync → CrearElementoCatalogoMatricesAsync → EnviarARevisionAsync → AprobarCatalogoAsync(id, 2)`), verifica creación opt-in (`0` catálogos iniciales), recuperación explícita (`RecuperarCatalogosAprobadosAsync`), exclusión de `DRAFT`, rechazo fail-closed de referencias sin snapshot, clon vacío exacto y limpieza determinista en `finally` por código/prefijo sintético (eliminando la fuga hacia `L610`). `MatricesRiesgosRepositorySqlContractTests.cs` actualizado sin `'DRAFT'` ni autocopia.
  4. **Endurecimiento de postcheck `69` + validador autoritativo C# de solo lectura:** `69_postcheck_catalogos_gobernanza_solo_lectura.sql` (0 tokens DML/DDL/transaccionales verificados) valida ahora el contenido real de `USER_CONSTRAINTS.SEARCH_CONDITION` (`CK_RL_MR_CAT_VER`, `CK_RL_MR_CAT_ESTADO`) y `USER_IND_EXPRESSIONS.COLUMN_EXPRESSION` (`UX_RL_MR_CAT_COD_ACTIVO`); pareado con `VerifyGovernedCatalogPostcheckIntegrityAsync` en `CalculoConfiguracionPublicationOracleIntegrationTests.cs` (invocado tras cada `69`), que parsea el JSON real del CLOB (incluyendo tildes/escapes Unicode `\uXXXX` y espacios), recalcula SHA-256 UTF-8 exacto y valida raíz `codigo`, `nombre`, `rolSemantico` y elementos activos con regresión negativa fail-closed (`Área Divergente Temporal`).
- **Validaciones locales (estáticas únicamente, por restricción expresa):** auditoría Python de tokens prohibidos en `67`/`69` (`0` hallazgos), balance de llaves y revisión de contratos en los 6 archivos y `git -c core.whitespace=cr-at-eol diff --cached --check` (`PASS`). Cero builds, pruebas, lint, Docker, Oracle XE ni Playwright locales; cero consultas o escrituras en Oracle institucional.
- **Pendientes:** Quality Gate remoto integral del SHA publicado (`CI` ejecutará las pruebas escritas), revisión independiente de `CHAT`, aceptación visual/funcional de Javier y decisión separada sobre la propuesta DBA `67–70`. Issue #65 permanece `OPEN`; Nivel 6 no iniciado.

---

### Orden residual definitiva: postcheck `69` (`ORA-20722`), validador autoritativo, fixtures XE y contrato de snapshots (`#7600731621` — 2026-12-10, `ANTIG`)

- **Base evaluada:** `f5842643d2b7691aca4a4781bea291c19ec50546` (Quality Gate `48645134739` — Matrices repository XE **16/16 PASS** preservado; único bloqueo en paso 32 por `ORA-20722` en `69_postcheck_catalogos_gobernanza_solo_lectura.sql`).
- **Nuevo `SOURCE_CODE_SHA`:** `c83212213a51493cbac76e741e7d6e0a9595a067` (7 archivos selectivos: `CatalogGovernancePostcheckValidator.cs`, `CatalogoRepository.cs`, `CatalogoSnapshotBiblioteca.cs`, `MatricesRiesgosRepository.cs`, `CalculoConfiguracionPublicationOracleIntegrationTests.cs`, `69_postcheck_catalogos_gobernanza_solo_lectura.sql`, `form-builder.component.ts`).
- **Matriz de impacto y correcciones aplicadas (sin modificar las 16 pruebas XE aprobadas, 34 fórmulas, 10 funciones, 3 parámetros ni 47/81 recursos institucionales):**
  1. **Postcheck `69` (`ORA-20722`) y contrato estructural SQL:** [69_postcheck_catalogos_gobernanza_solo_lectura.sql](../../database/19_matrices_riesgos/transicion/69_postcheck_catalogos_gobernanza_solo_lectura.sql) valida las 8 columnas con tipo compatible, sustitución de `UQ_RL_MR_CAT_COD`, `UQ_RL_MR_CAT_COD_VER` con exactamente 2 columnas (`ENABLED`/`VALIDATED`), `CK_RL_MR_CAT_VER` y `CK_RL_MR_CAT_ESTADO` exactos (sin `OR` ni estados extra), `UX_RL_MR_CAT_COD_ACTIVO` (`UNIQUE`, `VALID`, `FUNCTION-BASED NORMAL`, 1 componente) con formas canónicas estrictas de Oracle (incluyendo `TRIM(BOTH FROM ...)` / `TRIM(BOTH ' ' FROM ...)` / `CASE CAT_ACTIVO WHEN 1`) e imprime `UX_EXPRESION_FISICA` sanitizada; emite `POSTCHECK_ESTRUCTURAL_SQL_69=PASS` declarando explícitamente el requisito indivisible del validador autoritativo C#.
  2. **Validador autoritativo reutilizable de solo lectura:** [CatalogGovernancePostcheckValidator.cs](../../backend/RL.API/Features/Catalogos/Persistence/CatalogGovernancePostcheckValidator.cs) (`VerifyAsync`, solo `SELECT`) valida esquema `Governed`, `CAT_VERSION=CREV_VERSION`, `CAT_HASH=CREV_HASH`, JSON/CLOB completo (incluyendo escapes `\uXXXX`, tildes y espacios), SHA-256 UTF-8 legítimo (`CatalogoSnapshotBiblioteca.CalcularHash` o raw CLOB), raíz `codigo`/`nombre`, rol efectivo vía `CatalogoSnapshotBiblioteca.LeerRolSemantico` y contenido exacto (código, valor, orden y estado, sin faltantes/extras/duplicados) de todos los elementos activos en `RL_MR_ELEMENTOS_CATALOGO`.
  3. **Fixtures XE y pruebas anticipadas (`4.A`, `4.B`, `4.C`, `P0.5` — escritas/auditadas estáticamente; ejecución en CI):** [CalculoConfiguracionPublicationOracleIntegrationTests.cs](../../backend/RL.API.Tests/Features/MatricesRiesgos/CalculoConfiguracionPublicationOracleIntegrationTests.cs) inserta `RL_MR_ELEMENTOS_CATALOGO` físicos en `SeedOne`, actualiza `ELE_VALOR='6'` en `AddCatalogRevision2Async` (sin alterar v1 ni pins históricos), valida rollback `70` bloqueado (`ORA-20741`) tras mutaciones gobernadas, añade regresiones negativas fail-closed en `CatalogGovernancePostcheckValidator.VerifyAsync` (divergencia de nombre Unicode y de `ELE_VALOR` con mismo conteo), corrige `codigoFormulario` (`GEN_OPT_1`/`GEN_OPT_2`) más caso negativo HTTP `400` para código contradictorio, alinea el payload de `PUT /definicion-v2` al formato exacto de `FormBuilderComponent` y ejecuta publicación real `POST /api/matrices-riesgos/formularios/{form2Id}/publicar` de formulario manual sin recursos (`VER_ESTADO='PUBLISHED'`, `VER_VIGENTE=1`, `0` catálogos, `0` `FUS`).
  4. **Conciliación de contrato de snapshots (`4.C`):** [form-builder.component.ts](../../frontend/rl-app/src/app/features/admin/matrices-riesgos/components/form-builder/form-builder.component.ts) emite en `construirSnapshotDesdeCentral` la estructura canónica exacta compatible con `serializarCatalogo` (`elementos` con `activo: true` y `metadatosOriginales.metadatosOriginales` con las 5 claves canónicas) y lee proyección vía `obtenerMetadatosProyeccion`; [CatalogoSnapshotBiblioteca.cs](../../backend/RL.API/Features/MatricesRiesgos/Domain/CatalogoSnapshotBiblioteca.cs) normaliza únicamente `activo: true` implícito en `SnapshotsEquivalentes`; [CatalogoRepository.cs](../../backend/RL.API/Features/Catalogos/Persistence/CatalogoRepository.cs) valida `CAT_VERSION=CREV_VERSION` y `CAT_HASH=CREV_HASH` en `ListarBibliotecaAprobadaAsync`; [MatricesRiesgosRepository.cs](../../backend/RL.API/Features/MatricesRiesgos/Persistence/MatricesRiesgosRepository.cs) respeta versión/hash explícitos en `LeerRevisionCoincidenteAsync` y falla cerrado en `Governed` si falta revisión persistida.
- **Validaciones locales (estáticas únicamente):** `audit_order4.py` (`0` tokens prohibidos en `67`/`69`, balance de llaves en todos los archivos C#/TS, `0` infracciones `eqeqeq`), `validate_agent_skills.py` (`PASS`) y `git -c core.whitespace=cr-at-eol diff --cached --check` (`PASS`). Cero builds, pruebas, lint, Docker, XE ni Playwright locales; cero consultas/escrituras en Oracle institucional.
- **Guía UAT residual (solo cuando CI esté en verde):** verificar en `Configuración de cálculo` las 4 pestañas estandarizadas (Fórmulas, Funciones, Parámetros, Catálogos), el comportamiento según modo (`BasePersisted` lectura segura / mutaciones `409`; `Governed` solo tras decisión DBA/propietario sobre `67–70` + `CatalogGovernancePostcheckValidator.VerifyAsync`) y en el constructor la selección voluntaria y actualización individual de catálogos.
- **Pendientes:** Quality Gate remoto integral del SHA publicado, revisión independiente de `CHAT`, aceptación visual/funcional de Javier y decisión separada Javier/DBA sobre `67–70`. Issue #65 permanece `OPEN`; Nivel 6 no iniciado.

---

### Cierre quirúrgico de revisión CHAT sobre Gate `48651814790` (2026-12-10, `ANTIG`)

- **Base evaluada:** `2f24906c3fd2b92d17a7cc12f2433c03b958da28` (Quality Gate `48651814790` finalizado `FAILURE` exclusivamente por `CS1503` en `CalculoConfiguracionPublicationOracleIntegrationTests.cs:1308`).
- **Nuevo `SOURCE_CODE_SHA`:** `cb41e4a355a360d2bcabd6aead9cd753f4ca70a2` (4 archivos selectivos):
  1. [CalculoConfiguracionPublicationOracleIntegrationTests.cs](../../backend/RL.API.Tests/Features/MatricesRiesgos/CalculoConfiguracionPublicationOracleIntegrationTests.cs): corregido el orden de argumentos `AssertOracleErrorCode(rollbackBlockedEx, 20741, ...)` en L1308.
  2. [69_postcheck_catalogos_gobernanza_solo_lectura.sql](../../database/19_matrices_riesgos/transicion/69_postcheck_catalogos_gobernanza_solo_lectura.sql): sustituida la validación por `INSTR` de `CK_RL_MR_CAT_ESTADO` por verificación exacta de forma canónica completa `CAT_ESTADOIN(...)` y eliminación uno-a-uno de los 6 estados autorizados (rechaza cualquier condición adicional, operador lógico o estado extra; `0` tokens DML/DDL/transaccionales).
  3. [CatalogGovernancePostcheckValidator.cs](../../backend/RL.API/Features/Catalogos/Persistence/CatalogGovernancePostcheckValidator.cs): exige exclusivamente `CatalogoSnapshotBiblioteca.CalcularHash(root)` (mismo contrato único que `CatalogoRepository.ListarBibliotecaAprobadaAsync`), eliminando el fallback alternativo de hash crudo.
  4. [Program.cs](../../tools/MatricesRiesgosMigrator/Program.cs): añade modo CLI reproducible de solo lectura `--verify-catalog-governance-postcheck` para ejecución DBA mediante `RL_ORACLE_CONNECTION_STRING` por canal seguro y códigos de salida fail-closed (`0` PASS, `2` sin conexión, `1` divergencia/error Oracle), reutilizando `MatricesRiesgosMigrator` sin crear nuevos proyectos ni servicios.
- **Validaciones locales (solo estáticas):** `0` tokens prohibidos en `67`/`69`, balance de llaves en los 3 archivos C#, `validate_agent_skills.py` (`PASS`) y `git -c core.whitespace=cr-at-eol diff --cached --check` (`PASS`). Cero builds, pruebas, lint, Docker, XE ni Playwright locales; cero accesos a Oracle institucional.
- **Pendientes:** Quality Gate remoto del SHA publicado, revisión independiente de `CHAT`, UAT residual de Javier y decisión separada Javier/DBA sobre `67–70` + `--verify-catalog-governance-postcheck`. Issue #65 permanece `OPEN`; Nivel 6 no iniciado.

---

### Corrección quirúrgica de esquema XE descartable (`ORA-00904: FAM_PREDETERMINADA`, Gate `48653109965` — 2026-12-10, `ANTIG`)

- **Base evaluada:** `417b53e94a7576396bb994a4b3f36496fd0df6d7` (Quality Gate `48653109965` aprobó Matrices repository XE **16/16 PASS**, transición DBA `67→68→69+VerifyAsync→68→69+VerifyAsync→70`, 47/47 publicaciones sintéticas, cadena física, inmutabilidad, idempotencia, pins históricos, rollback y gestor central hasta creación de familia sintética; único fallo `ORA-00904: "F"."FAM_PREDETERMINADA": invalid identifier` por columna ausente en `CreatePrerequisiteObjectsAsync`).
- **Nuevo `SOURCE_CODE_SHA`:** `823c7a77b7aee248b53fb02650675c86f7b78cb8` (1 archivo selectivo, `+1` línea): [CalculoConfiguracionPublicationOracleIntegrationTests.cs](../../backend/RL.API.Tests/Features/MatricesRiesgos/CalculoConfiguracionPublicationOracleIntegrationTests.cs) ejecuta el contrato estructural oficial [29_ddl_familia_predeterminada_fp1.sql](../../database/19_matrices_riesgos/transicion/29_ddl_familia_predeterminada_fp1.sql) inmediatamente tras crear `RL_MR_FAMILIAS_FORMULARIO` en `CreatePrerequisiteObjectsAsync` (añadiendo `FAM_PREDETERMINADA NUMBER(1) DEFAULT 0 NOT NULL`, `CK_RL_MR_FAM_PREDET` e índice único `UQ_RL_MR_FAMILIA_DEFAULT`).
- **Auditoría estática previa al push:** verificadas las 8 columnas `FAM_*`, las 12 columnas `VER_*`, las tablas `RL_MR_FAMILIAS_FORMULARIO`, `RL_MR_VERSIONES_FORMULARIO`, `RL_MR_CATALOGOS`, `RL_MR_CALC_PUBLICACION_DEPS`, `RL_MR_FORMULA_USOS` y `RL_AUDITORIA`, los bindings `[FromBody] JToken`, los códigos HTTP `200`/`400`/`409` y el soporte de publicación con `0` fórmulas en `VersionedCalculationRuntimeService` (`L111`/`L138`). Cero cambios al código productivo; `git -c core.whitespace=cr-at-eol diff --cached --check` (`PASS`).
- **Pendientes:** Quality Gate remoto del SHA publicado, revisión independiente de `CHAT`, UAT residual de Javier y decisión separada Javier/DBA sobre `67–70` + `--verify-catalog-governance-postcheck`. Issue #65 permanece `OPEN`; Nivel 6 no iniciado.

---

### Corrección mínima Angular (`TS2339` en `catalogoPosicion`, Gate `48655159704` — 2026-12-10, `ANTIG`)

- **Base evaluada:** `a0c226e1e989aef67ffb8ee9a9cf880f2b613f0d` (Quality Gate `48655159704` acreditó **16/16** Matrices repository XE, **1,548** pruebas generales backend, **`ISSUE65_XE_47_PUBLISHED=47/47`**, **`ISSUE65_XE_N5_CAT_GESTOR_AND_REUSE=PASS`** y **`ISSUE65_XE_CERTIFICATION=PASS`**; único fallo `TS2339: Property 'etiquetaContadorCatalogos' does not exist on type 'ConfiguracionCalculoComponent'` en líneas 508 y 510).
- **Nuevo `SOURCE_CODE_SHA`:** `2f0f4cace6d863548234e06eb3b4774c53516680` (2 archivos frontend selectivos):
  1. [configuracion-calculo.component.ts](../../frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/configuracion-calculo/configuracion-calculo.component.ts): sustituidas ambas llamadas en `catalogoPosicion()` por el método existente `this.catalogosContadorTexto()`, y extraído `catalogosBaseSinBusqueda()` para que `totalBase` en `catalogosContadorTexto()` sea siempre coherente con catálogos agrupados en modo gobernado, pendientes (`DRAFT`/`IN_REVIEW`) e inactivos (`visibles <= totalBase`).
  2. [configuracion-calculo.component.spec.ts](../../frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/configuracion-calculo/configuracion-calculo.component.spec.ts): añadida prueba unitaria focal `N5-CAT-CONTADOR` (tipado estricto con `CatalogoBibliotecaDto`, cubriendo versiones agrupadas v1+v2, pendiente `DRAFT`, búsqueda activa y navegación `1 de 2` → `2 de 2`).
- **Preservación:** cero cambios en backend, SQL, Oracle XE, CSS, HTML, layout, modales ni pruebas aprobadas. `git -c core.whitespace=cr-at-eol diff --cached --check` (`PASS`); cero pruebas o compilaciones locales.
- **Pendientes:** Quality Gate remoto del SHA publicado, revisión independiente de `CHAT`, UAT residual de Javier y decisión separada Javier/DBA sobre `67–70` + `--verify-catalog-governance-postcheck`. Issue #65 permanece `OPEN`; Nivel 6 no iniciado.

---

### Cierre de bloqueos E2E (`P01`, `P02`) y prueba unitaria (`P03`) sobre Gate `48657592643` (2026-12-10, `ANTIG`)

- **Base evaluada:** `1f582246ea05bb0b3b57c18eedc1d63ee1115dfb` (Quality Gate `48657592643` acreditó **`ISSUE65_XE_CERTIFICATION=PASS`**, **`ISSUE65_XE_N5_CAT_GESTOR_AND_REUSE=PASS`**, **`ISSUE65_XE_47_PUBLISHED=47/47`**, Matrices XE **16/16 PASS**, backend general **1,548 PASS / 0 FAIL / 18 SKIP**, compilación Angular `PASS` y limpieza sintética `PASS`; 18 fallos E2E acotados a mocks incompletos y confirmación faltante + defecto en `N5-CAT-CONTADOR`).
- **Nuevo `SOURCE_CODE_SHA`:** `d58d22d9878b9a0bf526aee26b2da53472c05a91` (4 archivos de pruebas frontend, `+24/-1` líneas):
  1. **P01 (17 fallos HTTP 403):** [matrices-familias-detalle.spec.ts](../../frontend/rl-app/e2e/matrices-familias-detalle.spec.ts) y [modal-shell-lock.spec.ts](../../frontend/rl-app/e2e/modal-shell-lock.spec.ts) añaden únicamente los intercepts tipados faltantes para `GET /api/catalogos/matrices/biblioteca` (`[]`) y `GET /api/catalogos/matrices/biblioteca/administracion` (`{ flujoGobernadoDisponible: false, catalogos: [] }`). `telemetry-test.ts` permanece intacto.
  2. **P02 (`N5-DOBLE-PANEL` / `N5-CAT-GESTOR`):** [matrices-uat-integral.spec.ts](../../frontend/rl-app/e2e/matrices-uat-integral.spec.ts) reutiliza `confirmarAccionInstitucional(page, 'Sí, guardar')` (etiqueta real de `confirmacion-cambios.interceptor.ts`) y espera las respuestas HTTP `200` de `POST /api/catalogos/matrices` y `POST /api/catalogos/matrices/{id}/elementos`, preservando la cancelación sin escrituras, conteos exactos de POST y geometría de las 4 pestañas.
  3. **P03 (`N5-CAT-CONTADOR`):** [configuracion-calculo.component.spec.ts](../../frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/configuracion-calculo/configuracion-calculo.component.spec.ts) elimina la invocación inexistente `component.cargarCatalogosCentrales()` aprovechando la carga automática única de `component.seleccionarTab('catalogos')`, preservando todas las aserciones.
- **Discrepancia contractual de autorización documentada (sin modificar permisos por iniciativa propia):** en [CatalogosController.cs](../../backend/RL.API/Features/Catalogos/CatalogosController.cs), todos los endpoints `/api/catalogos/matrices*` (incluidos `GET /biblioteca` y `GET /biblioteca/administracion`) exigen `[ModuloAuthorize(2)]`, mientras que el módulo Matrices de Riesgos corresponde al módulo `10`. En escenarios reales, un usuario con acceso exclusivo al módulo `10` (sin módulo `2`) recibirá HTTP `403` al consultar la biblioteca central desde el constructor o Configuración de cálculo; se deja registrado para decisión expresa de Javier y `CHAT` si debe mantenerse la exigencia conjunta (`2` + `10`) o habilitar una lectura acotada para módulo `10`.
- **Validaciones locales (solo estáticas):** verificación de firmas (`seleccionarTab`, `confirmacion-cambios.interceptor.ts`, `CatalogosController.cs`) y `git -c core.whitespace=cr-at-eol diff --cached --check` (`PASS`). Cero builds, pruebas, lint, Docker, XE ni Playwright locales; cero accesos a Oracle institucional.
- **Pendientes:** Quality Gate remoto del SHA publicado, revisión independiente de `CHAT`, UAT residual de Javier y decisión separada sobre `ModuloAuthorize(2)` vs módulo `10` y paquete DBA `67–70` + `--verify-catalog-governance-postcheck`. Issue #65 permanece `OPEN`; Nivel 6 no iniciado.

---

### Disponibilidad y consulta de biblioteca central en el constructor (`#7624536195` — 2026-12-11, `COD`)

- **Base aprobada:** `9e16e4a303a6bf5f343bdea1ec23762434d32fb6`; Gate `48778869817` `SUCCESS`, preservado como evidencia de la línea base y no atribuido al nuevo código.
- **SOURCE_CODE_SHA:** `453a4e93cd78026c67689e1dac1d57bf6229b394`.
- **Alcance funcional único:** el constructor ahora proyecta en la pestaña Catálogos toda la biblioteca central recibida por el flujo autoritativo, incluso cuando existen snapshots incorporados. La búsqueda por código/nombre aplica también a centrales; la selección abre un detalle de solo consulta con versión, estado, rol y elementos.
- **Preservación:** incorporación y actualización individuales y voluntarias; no se autoimportan catálogos. Snapshots, asociaciones, revisiones históricas, hashes, serialización y modo solo lectura no se mutan al consultar o seleccionar. Los catálogos `CALCULO` se muestran para consulta y no se ofrecen como asociación de captura.
- **Archivos funcionales:** `form-builder.component.ts`, `form-builder.component.html` y `form-builder.catalog-source-of-truth.spec.ts`. No se modificaron backend, Oracle, DBA, permisos, motor, MP01, versiones 96/151, `main` ni producción.
- **Verificación COD:** revisión estática focal, inspección de símbolos/llamadas y `git diff --cached --check` (`PASS`). Por orden expresa no se ejecutaron pruebas, builds, lint, restore, Docker, Oracle XE, SQL*Plus, Playwright ni accesos institucionales. La regresión queda pendiente de GitHub Actions; no se declara PASS nuevo.
- **Trazabilidad:** `QUALITY_GATE=PENDING_GITHUB_ACTIONS`; el enlace se registrará después del push y de la creación real del run. Issue #65 permanece abierta; Nivel 6 no iniciado.

---

### N5-BIBLIOTECA-DINÁMICA: contadores y listado unificado (`#7627061062` — 2026-12-11, `COD`)

- **Base aprobada:** `888a3524248178c3af537d7ff2531b0bdef40f02`; Gate `48811431043` `SUCCESS`, preservado y no repetido.
- **SOURCE_CODE_SHA:** `4552d90371693f7fecc2b225a21b853f42f12473`.
- **Corrección exclusiva:** el constructor usa una única proyección deduplicada por código canónico para snapshots locales y biblioteca central; distingue incorporado, asociado, disponible, nueva revisión, pendiente/no utilizable y snapshot local histórico. El total de biblioteca elegible y verificada es estable frente a búsquedas y se refleja en toolbar, pestaña, panel y statusbar; ante error de fuente se muestra `—` y se conserva el flujo de advertencia/reintento.
- **Dinámica preservada:** la recarga existente al abrir/reabrir una versión continúa consultando la biblioteca y los recursos de cálculo actuales para borradores nuevos y preexistentes. No se añadió polling, no se autoimportan catálogos y no se alteran JSON, dirty state, asociaciones, pins, hashes, revisiones históricas ni modo solo lectura.
- **Regresión CI añadida:** fixture `15` centrales/`11` locales con cuatro `CALCULO`, filtro de cuatro resultados sin alterar el total, crecimiento simulado `15→16→17`, y formulario nuevo con cero snapshots que conserva cero incorporación automática.
- **Archivos:** siete archivos frontend del constructor, toolbar/statusbar y spec focal. Sin cambios backend, Oracle, DBA, permisos, motor, recursos institucionales, MP01, versiones 96/151, `main` o producción.
- **Verificación COD:** revisión estática de símbolos, firmas, consumidores de recarga y `git diff --cached --check` (`PASS`). No se ejecutaron pruebas, builds, lint, restore, Docker, Oracle XE, SQL*Plus, Playwright ni accesos institucionales. Nuevo Gate pendiente; no se declara PASS.
- **Estado:** Issue #65 abierta; Issue #64 congelada; Issue #66 pausada; Nivel 6 no iniciado.

### N5-CIERRE-ADMIN: corrección consolidada de disponibilidad y recarga (`#7628245107` — 2026-12-11, `COD`)

- **Base:** `f96623730cfeb0c69d9b05343725e17ef029f1ba`; Gate verde histórico `48811431043` preservado y no atribuido al delta.
- **SOURCE_CODE_SHA / FUNCTIONAL_COMMIT_SHA:** `3215be11a46dbfb0cc7bdb8bfa364139c0c2c1b5`.
- **N5A/N5B:** consulta central con exactamente un `app-action-icon action="view"`; recarga disponible aun sin resultados; el evento recarga fórmulas y catálogos; respuestas tardías se descartan sin resetear modelo, selección, foco ni cambios pendientes.
- **N5C:** acciones administrativas existentes preservadas. **N5D–N5F:** no se inventaron endpoints, reglas de estado ni semántica histórica no demostrada; quedan para revisión independiente/DBA cuando aplique. **N5G:** regresiones existentes preservadas y ejecución delegada a GitHub Actions.
- **Archivos:** tres archivos frontend del constructor/página de matrices. Sin cambios backend, SQL, DBA, Oracle, permisos, motor, MP01, `main` ni producción.
- **Verificación:** revisión estática focal y `git diff --check` (`PASS`); cero pruebas, builds, lint, restore, Docker, Oracle XE, SQL*Plus, Playwright o accesos institucionales locales.
- **Estado:** `QUALITY_GATE=PENDING_GITHUB_ACTIONS`; Issue #65 abierta; #64 congelada; #66 pausada; Nivel 6 no iniciado.

## N5-CIERRE-ADMIN-FINAL — 2026-12-11 — COD

- `BASELINE_SOURCE_CODE_SHA=14cbf52385e957c12806135efce78bf3ce1449a5`.
- `FUNCTIONAL_COMMIT_SHA=6c4b1796e4a7a3f13f5195d01fc3c9efdd925acb`.
- `QUALITY_GATE_REVIEWED=48834739488`; la API reporta `completed/success` en todos los pasos, aunque la orden lo refería como `FAILURE`; no se inventa causa.
- `QUALITY_GATE_RUN=PENDING_GITHUB_ACTIONS` para el nuevo push; no se declara PASS nuevo.

N5B queda implementado con estados de carga/verificación, recargas monotónicas, descarte de respuestas tardías y protección fail-closed; no se reutilizan respuestas centrales antiguas, no se eliminan snapshots locales y no se autoimportan recursos. N5C/N5D incorporan administración tipada de metadatos y estado maestro con RBAC, auditoría, `VersionRow` y guardia de dependencias. N5E conserva el flujo existente de catálogos y elementos. N5F acepta una revisión histórica únicamente mediante el pin durable exacto de revisión, hash y runtime hash; nuevas incorporaciones siguen exigiendo catálogo activo, APPROVED, latest y hash. N5G añade regresiones contractuales de rutas, autorización, auditoría, concurrencia, dependencias y pin histórico.

La revisión estática cubrió imports, símbolos, firmas, rutas, SQL parametrizado, tipos, bindings y pruebas; `git diff --cached --check` no reportó errores. No se ejecutaron pruebas, compilación, restore, lint, Docker, Oracle XE, SQL*Plus, Playwright ni accesos institucionales. El esquema de pins ausente/incompleto mantiene el fallo cerrado; no se ejecutó DDL. Issue #65 permanece abierta; Nivel 6 prohibido.

## Corrección consolidada A–C sobre Gate 48852855188 — 2026-12-11 — COD

- `BASELINE_SOURCE_CODE_SHA=1dfc870ba5106f6e70b1c7ca46bacf7635f933fe`.
- `FUNCTIONAL_COMMIT_SHA=a6dc8e22e43ac651e79d0246c4730548b8c1aa7c`.
- El Gate `48852855188` se registra como `FAILURE` por los diez errores de compilación reportados en el literal SQL de `CalculoConfiguracionPublicationOracleIntegrationTests.cs`; no se atribuyen resultados nuevos de CI a esta intervención.
- **Backend/Oracle:** la aserción diferencial usa lectura estructurada de `AUD_DATOS_NVO`; el escenario del gestor central queda aislado antes de la mutación diferencial; la auditoría de aprobación conserva `detalle` como objeto JSON; y la guardia de supersesión lee todas las filas sin doble avance del cursor, validando identidad, código, versión, hash y evento exactos, con distinción explícita de `CATALOG_RETIRED`.
- **Frontend:** el borrador devuelto se verifica por identidad, código, rol, estado `DRAFT`, inactividad y selección vigente. Las regresiones cubren selección explícita, edición, reordenamiento y activación/desactivación por IDs clonados. Las versiones nuevas de funciones/parámetros parten de la versión existente cuando no hay DRAFT, sin editar históricos ni permitir operaciones sobre maestros retirados.
- **Archivos funcionales:** `CalculoConfiguracionPublicationOracleIntegrationTests.cs`, `CatalogApprovalRevisionContractTests.cs`, `CatalogoRepository.cs`, `CalculoConfiguracionRepository.cs`, `configuracion-calculo.component.ts` y `configuracion-calculo.component.spec.ts`.
- **Verificación COD:** revisión estática focal de sintaxis C#, lectura Oracle, JSON, DTOs, tipos, mocks, aserciones, dependencias y `git diff --check` (`PASS`). No se ejecutaron pruebas, compilaciones, lint, restore, Docker, Oracle XE, SQL*Plus, Playwright ni accesos institucionales. `QUALITY_GATE=PENDING_GITHUB_ACTIONS`.
- Issue #65 permanece abierta; Issue #64 congelada; Issue #66 pausada; Nivel 6 no iniciado. No se modificaron MP01, históricos, pins, main, producción, scripts DBA, permisos ni módulos ajenos.

## Corrección focal del Gate 48856155681 — 2026-12-11 — COD

- `BASELINE_SOURCE_CODE_SHA=21e719eb26f898a371fab30b80d71872359e0cff`.
- `FUNCTIONAL_COMMIT_SHA=b3124b5c0fca2847cf39fcbdedfb1aa1405cf153`.
- **Corrección 1:** el escenario diferencial deserializa directamente el número JSON devuelto por `POST /api/catalogos/matrices/{id}/versiones`, conservando `ReadDataAsync<T>` para endpoints con envoltorio `datos`.
- **Corrección 2:** revisión y aprobación comprueban HTTP `200` y booleano JSON `true`; la auditoría se lee como CLOB mediante `GetOracleClob`, con `AUD_REGISTRO_ID` textual, evento de aprobación único y coincidencia estructurada de identidad, versión y hash.
- **Corrección 3:** el spec Angular prepara las recargas autoritativas del DRAFT actualizado antes de guardar/reordenar/activar elementos; se preservan las identidades clonadas y se asertan los valores y órdenes persistidos. La guardia backend rechaza explícitamente hash ausente o vacío sin lanzar `NullReferenceException`.
- **Regresión negativa:** evidencia de supersesión malformada sin hash produce respuesta HTTP no exitosa, no crea publicación y restaura el CLOB original en el fixture descartable.
- **Archivos funcionales:** `CalculoConfiguracionPublicationOracleIntegrationTests.cs`, `CalculoConfiguracionRepository.cs` y `configuracion-calculo.component.spec.ts`.
- **Verificación COD:** revisión estática focal, contratos de respuesta, secuencia de mocks, lectura CLOB, auditoría y `git diff --check`. No se ejecutaron pruebas, builds, lint, Docker, Oracle XE, SQL*Plus, Playwright ni accesos institucionales. `QUALITY_GATE=PENDING_GITHUB_ACTIONS`.
- Issue #65 permanece abierta; Nivel 6 no iniciado.

## P29/P30 — N5-CIERRE-ADMIN-FINAL — 2026-12-11 — COD

- `BASELINE_SOURCE_CODE_SHA=fc1290e1be9c3c335f56a3345ee193e6825ade80`.
- `BASELINE_APPROVED_QUALITY_GATE=48859985591 (SUCCESS, evidencia heredada y no repetida)`.
- `SOURCE_CODE_SHA=475e889f3e93ad444a6cbea1471893db12d1c349`.
- `FUNCTIONAL_COMMIT_SHA=475e889f3e93ad444a6cbea1471893db12d1c349`.
- `QUALITY_GATE_RUN=PENDING_GITHUB_ACTIONS`; no se declara PASS del nuevo delta ni se atribuyen a él los resultados verdes heredados de 47/47 recursos, 81 pins ni del Gate base.

### Matriz A01–A13

| Criterio | Estado | Evidencia concreta |
|---|---|---|
| A01 | IMPLEMENTADO_ESTÁTICO | Metadatos de fórmula con identidad `{id, versionRow}`, guardas de administrador/RETIRED, revalidación post-confirmación, bloqueo de fila y comprobación de estado; retiradas sin edición en HTML. |
| A02 | CONSERVADO | Guardas de metadatos de funciones preservadas y reforzadas con estado, rol, selección y secuencia antes de persistir. |
| A03 | CONSERVADO | Guardas de parámetros preservadas y reforzadas; `false` y cero no se sustituyen por valores falsy. |
| A04 | IMPLEMENTADO_ESTÁTICO | Fórmula, función y parámetro reutilizan exactamente un DRAFT; IN_REVIEW, múltiples pendientes y maestros inactivos/retirados quedan bloqueados; backend repite la decisión bajo bloqueo. |
| A05 | IMPLEMENTADO_ESTÁTICO | Endpoint administrativo tipado de usos durables para función, parámetro y catálogo; allowlist, IDs positivos, módulo 10 y rol administrador; errores no producen cero ficticio. |
| A06 | CONSERVADO | `asegurarBorradorCatalogo`, identidad estable y elementos clonados por código/ID preservan el flujo gobernado y no mutan históricos. |
| A07 | CONSERVADO | Creación, edición, activación, desactivación, retiro lógico, usos y dependencias continúan sobre el DRAFT correspondiente sin duplicarlo. |
| A08 | IMPLEMENTADO_ESTÁTICO | Reordenamiento usa un POST transaccional: bloqueo ordenado de ambos elementos, validación de catálogo DRAFT y órdenes esperados, actualización conjunta y auditoría antes/después. |
| A09 | CONSERVADO | Biblioteca dinámica, deduplicación, selección explícita y separación entre catálogo central y snapshots locales permanecen intactas. |
| A10 | CONSERVADO | Recargas de biblioteca, fórmulas, funciones y parámetros mantienen secuencias monotónicas, descarte de respuestas obsoletas y preservación de borrador/selección. |
| A11 | IMPLEMENTADO_ESTÁTICO | Publicación distingue carga, verificación y error; recarga conserva motivo/pins/contexto, compara identidad completa de dependencias, revalida antes del POST y recarga una vez tras éxito. |
| A12 | CONSERVADO | No se modificaron recursos institucionales, MP01, históricos, hashes, pins, motor, permisos fuera de rutas autorizadas, `main` ni producción. |
| A13 | PENDIENTE_CI_UAT | Regresiones de autorización, usos, reordenamiento, versiones pendientes, publicación y recargas incorporadas; CI y UAT de Javier/CHAT pendientes. |

### Archivos funcionales y verificación

Backend: controladores, servicios, contratos, repositorios y pruebas de autorización de `Catalogos` y `MatricesRiesgos`; frontend: servicios, modelos, componente, plantilla y spec de `configuracion-calculo`. La revisión cubrió imports, símbolos, firmas, DTOs, interfaces, rutas, permisos, SQL parametrizado, locks/transacciones, estados, secuencias, mocks y aserciones. Solo se ejecutó `git diff --check`, sin errores. No se ejecutaron pruebas, compilaciones, restore, lint, E2E, Docker, Oracle XE, SQL*Plus, Playwright ni conexiones institucionales. Estado máximo: `READY_FOR_INDEPENDENT_REVIEW`.

Javier y CHAT deben verificar: edición de metadatos y rechazo de retirada/concurrencia; reutilización de DRAFT y bloqueo de IN_REVIEW; usos durables y error fail-closed; administración y reordenamiento de elementos con un único intercambio; recarga de biblioteca durante cambios pendientes; y publicación con dependencias faltantes, duplicadas o modificadas. Issue #65 permanece abierta; Nivel 6 prohibido.

## P29/P30 RESIDUAL R01–R06 — 2026-12-11 — COD

- `BASELINE_SOURCE_CODE_SHA=817a49f40e8a3f99609743163436b0c1fbe9ab2c`.
- `BASELINE_APPROVED_QUALITY_GATE=48874036132 (SUCCESS, evidencia heredada y no repetida)`.
- `SOURCE_CODE_SHA=81d0dbbc7e8b384a0251d8c21c3456d26e0bc35a`.
- `FUNCTIONAL_COMMIT_SHA=81d0dbbc7e8b384a0251d8c21c3456d26e0bc35a`.
- `QUALITY_GATE_RUN=PENDING_GITHUB_ACTIONS`; no se declara PASS del nuevo delta ni se atribuyen resultados heredados al código nuevo.

### Matriz R01–R06

| Bloque | Estado | Evidencia implementada y límite de verificación |
|---|---|---|
| R01 | IMPLEMENTADO_ESTÁTICO | `configuracion-calculo.component.ts` captura una intención inmutable de publicación con código, maestro, versión, hash, row-version, motivo, generación de dependencias y conjunto exacto de claves; la compara después de la confirmación. Las generaciones monotónicas descartan recargas obsoletas y la lista se revalida antes del POST; el backend conserva el Publication Gate y la conciliación parametrizada. |
| R02 | IMPLEMENTADO_ESTÁTICO | `ListarRecursoUsagesAsync` devuelve pins durables para funciones/parámetros y referencias de campos/snapshots de formularios publicados para catálogos, con identidad de versión, hash y relación; Angular limpia la selección anterior, distingue carga/error/vacío verificado y no ejecuta el GET administrativo para usuarios no administradores. |
| R03 | IMPLEMENTADO_ESTÁTICO | Fórmulas, funciones y parámetros comparan el DRAFT completo normalizado y su hash bajo bloqueo; un reintento idéntico devuelve la misma identidad sin INSERT/auditoría y uno divergente devuelve `409` mediante `CalculoConfiguracionConflictException`. IN_REVIEW y múltiples pendientes permanecen bloqueados. |
| R04 | IMPLEMENTADO_ESTÁTICO | Las acciones de metadatos y estado revalidan identidad, `VersionRow`, modo, secuencia, selección, rol y estado antes y después de confirmar; las recargas autoritativas actualizan listado, versión, usos y argumentos sin escribir sobre una selección obsoleta. |
| R05 | IMPLEMENTADO_ESTÁTICO / PENDIENTE_CI | Se ampliaron las regresiones de autorización de rutas nuevas, reordenamiento, usos, idempotencia física y ausencia de escrituras/auditoría en reintentos; no se ejecutaron localmente por orden expresa. GitHub Actions debe ejecutar la suite existente y las nuevas regresiones. |
| R06 | DOCUMENTADO | Este expediente, ambos sidecars, la bitácora y el estado vivo registran el SHA funcional, el delta, los resultados heredados y los pendientes reales. El nuevo Gate y la aceptación UAT permanecen pendientes. |

### Matriz A01–A13 de aceptación

| Criterio | Estado | Referencia |
|---|---|---|
| A01 | UAT_PENDING | Editar metadatos de fórmula mediante la ruta autorizada; regresión administrativa de fórmula; rol administrador, versión DRAFT compatible; verificar identidad/`VersionRow`, auditoría antes/después y relectura; rechazar estado incompatible, cancelar y comprobar que no cambia el histórico. |
| A02 | UAT_PENDING | Editar metadatos de función mediante la ruta autorizada; regresión administrativa de función; rol administrador, versión DRAFT compatible; verificar persistencia y relectura; rechazar RETIRED/concurrencia y comprobar cancelación sin escritura. |
| A03 | UAT_PENDING | Editar metadatos de parámetro mediante la ruta autorizada; regresión administrativa de parámetro; rol administrador, versión DRAFT compatible; verificar valores `false`/`0`, auditoría y relectura; rechazar `VersionRow` obsoleto y cancelar sin mutación. |
| A04 | UAT_PENDING | Crear o reutilizar una versión DRAFT de fórmula, función y parámetro; regresión de idempotencia de versiones; rol administrador, maestro activo y sin pendiente incompatible; verificar una identidad física y cero duplicados; solicitud divergente/conflicto y relectura durable. |
| A05 | UAT_PENDING | Activar, desactivar, retirar y consultar usos por estado; regresiones de ciclo administrativo y usos durables; rol administrador, recurso con dependencias; verificar guardas, auditoría y usos exactos; bloquear dependencias activas y confirmar que no se altera el pin histórico. |
| A06 | UAT_PENDING | Editar el catálogo vigente mediante recuperación de un único DRAFT; regresión de gestor central/reutilización; rol administrador, catálogo aprobado y borrador recuperable; verificar identidad, snapshot y relectura; bloquear duplicado, IN_REVIEW y cancelación sin alterar la revisión publicada. |
| A07 | UAT_PENDING | Añadir y editar elementos activos/inactivos en el DRAFT; regresión física de elementos; rol administrador, DRAFT único; verificar código, valor, orden, estado, auditoría y relectura; rechazar identidad ajena/orden inválido y confirmar rollback. |
| A08 | UAT_PENDING | Activar, desactivar y reordenar elementos con identidades clonadas; regresión transaccional de reordenamiento; rol administrador, dos elementos del mismo DRAFT y órdenes esperados; verificar intercambio atómico; rechazar stale/foreign y fallo de auditoría sin mutación parcial. |
| A09 | UAT_PENDING | Consultar biblioteca dinámica de catálogos desde un constructor de cualquier familia; regresión de biblioteca dinámica; usuario autorizado, borrador genérico y catálogo central aprobado; verificar actualización sin duplicados ni autoimportación; error de biblioteca conserva borrador, selección y JSON. |
| A10 | UAT_PENDING | Consultar biblioteca dinámica de fórmulas; regresión de recarga de fórmulas; usuario autorizado y borrador con cambios pendientes; verificar datos actuales y selección estable; respuesta obsoleta/error no sobreescribe el borrador ni incorpora recursos automáticamente. |
| A11 | UAT_PENDING | Reutilizar nuevas funciones/parámetros y recargar dependencias; regresión de reutilización/recarga segura; usuario autorizado, DRAFT compatible y dependencia aprobada; verificar snapshot/JSON individual y relectura; bloquear IN_REVIEW, divergencia y hash inválido sin perder selección. |
| A12 | UAT_PENDING | Abrir formularios históricos/publicados con pins y asociaciones existentes; regresión de inmutabilidad e integridad; cualquier usuario autorizado en modo lectura; verificar hashes, pins, revisiones y snapshots idénticos; intentos de edición/autoimportación son rechazados y cancelación no escribe. |
| A13 | UAT_PENDING | Registrar aceptación y decidir el cierre de Issue #65; evidencia del Gate, revisión CHAT y UAT de Javier; propietario/Javier y CHAT; verificar expediente, SHA, sidecars y estado remoto; no cerrar ni certificar hasta aceptación expresa y sin iniciar Nivel 6. |

### Archivos y verificación

Archivos funcionales modificados: `CatalogosAuthorizationIntegrationTests.cs`, `CalculoConfiguracionAuthorizationIntegrationTests.cs`, `CalculoConfiguracionPublicationOracleIntegrationTests.cs`, `CalculoConfiguracionDtos.cs`, `CalculoConfiguracionRepository.cs`, `CalculoConfiguracionService.cs`, `MatricesRiesgosRepository.cs`, `calculo-configuracion.models.ts`, `configuracion-calculo.component.ts`, `configuracion-calculo.component.html` y `configuracion-calculo.component.spec.ts`. Se preservaron los cambios ajenos fuera del stage.

La revisión estática focal cubrió imports, símbolos, firmas, DTOs, interfaces, rutas, permisos, SQL parametrizado, tipos nullable, serialización JSON, cursores Oracle, locks, transacciones, estados, mocks y aserciones. `git diff --check` y `git diff --cached --check` no reportaron errores. No se ejecutaron pruebas, compilación, restore, lint, E2E, Docker, Oracle XE, SQL*Plus, Playwright ni accesos institucionales; tampoco se realizaron pruebas visuales. El índice `codex-graph` no estaba disponible en el checkout (`.codex-graph/graph.json` ausente), por lo que la revisión de dependencias se hizo mediante referencias directas y contratos fuente.

Resultados previamente verdes —incluidos Oracle XE, 47/47 publicaciones, pins, backend, E2E y cálculos— se conservan exclusivamente como evidencia heredada del Gate `48874036132`; no fueron reejecutados ni se atribuyen al nuevo SHA. `REVIEW_READY=READY_FOR_INDEPENDENT_REVIEW`. Javier y CHAT deben verificar publicación con recarga concurrente, usos durables, reutilización idempotente de DRAFT, rechazo de IN_REVIEW, reordenamiento/estados de elementos y ausencia de autoimportación. Issue #65 permanece abierta; Issue #64 congelada; Issue #66 pausada; Nivel 6 prohibido.

## C1–C3 — Corrección exclusiva sobre Gate 48883095930 — 2026-12-11 — COD

- **Base y alcance:** `b899633bcdeab28d5b3b962a018eb4f8bf795f30`, rama `desarrollo`, únicamente C1, C2 y C3. No se reimplementaron R01–R04 ni se modificó código productivo.
- **Gate diagnosticado:** `48883095930 FAILURE`; el fallo terminal fue el mock de `ListarRecursoUsagesAsync` devolviendo `200` para `UNKNOWN`. El Gate base verde `48874036132` se conserva como evidencia heredada y no se atribuye al nuevo delta.
- **C1:** el mock de `CalculoConfiguracionAuthorizationIntegrationTests.cs` valida el tipo permitido y `id > 0`, devuelve `BadRequest` para tipo/ID inválidos y conserva el contrato de `OK` para `FUNCTION`, `PARAMETER` y `CATALOG`. La matriz RBAC y sus aserciones no se debilitan; se añadieron los negativos de identificador y se ajustó el conteo real de invocaciones.
- **C2:** `CalculoConfiguracionPublicationOracleIntegrationTests.cs` incorpora regresiones físicas pendientes sobre reintentos equivalentes/divergentes concurrentes, conteo de filas y auditoría, reordenamiento por identidades con órdenes esperados, negativos stale/foreign, rollback por fallo de auditoría y consulta real de uso de catálogo con formulario publicado, revisión, hash, campo y snapshot persistidos. No se fabrican respuestas vacías ni se alteran fixtures institucionales.
- **C3:** la matriz A01–A13 anterior fue corregida para recuperar exactamente su significado original. Todos los criterios quedan `UAT_PENDING` y cada fila contiene método/ruta o acción, regresión, rol, precondición sintética, resultado, negativo/cancelación y relectura o protección histórica. No se declara aceptación humana.
- **SHA:** `SOURCE_CODE_SHA=1011265585a961050ae6065738c7a8d67a106bde`; el commit documental y el SHA final quedan pendientes hasta cerrar los bytes definitivos y realizar el único push.
- **Verificación COD:** revisión estática de firmas, DTOs, contratos de respuesta, mock, SQL de consulta/reordenamiento, transacciones, auditoría, aserciones y stage; `git diff --check` sin errores. No se ejecutaron pruebas, compilación, restore, lint, E2E, Docker, Oracle XE, SQL*Plus, Playwright ni accesos institucionales. `QUALITY_GATE=PENDING_GITHUB_ACTIONS`; `REVIEW_READY=READY_FOR_INDEPENDENT_REVIEW`.
- **Preservación:** no se modificaron backend productivo, scripts DBA, motor, fórmulas, permisos, recursos institucionales, 47 publicaciones, 81 pins, MP01, históricos, `main`, producción, #64, #66 ni Nivel 6. Issue #65 permanece abierta.

## Corrección puntual del Gate 48885884418 — 2026-12-12 — COD

- **Base:** `0aa6824825e3b535832f645beab40590cae47f1a`, rama `desarrollo`; alcance exclusivo de la aserción R02 de `configuracion-calculo.component.spec.ts`. No se reabren C1–C3 ni R01–R06.
- **Evidencia heredada:** Gate `48885884418` terminó `COMPLETED / FAILURE` únicamente por la expectativa de texto en la prueba de usos. El job `150339544357` registró backend `1555 PASS / 0 FAIL / 18 SKIP`, E2E `110 PASS / 0 FAIL / 7 SKIP`, frontend `1257 PASS / 1 FAIL`, pasos 29 y 32 exitosos, Oracle XE `47/47`, analizadores, Release, ESLint y dependencias exitosos. El resultado no se atribuye al nuevo SHA.
- **Corrección:** se sustituyó únicamente `toContain('usos durables')` por `toBe('usos no disponibles')` y se conserva la comprobación de `funcionUsagesCargando() === false`. Se mantienen las aserciones de versiones, usos vacíos y `funcionUsagesVerificadas() === false`. No se modificó código productivo.
- **Trazabilidad:** el asiento histórico que contenía `81d0dbbc7e8b384a0251d8c21c3456d26e0bc35a` queda preservado; esta nota lo rectifica como SHA real `81d0dbbc3dc714180d38636c4767e9caa12d743a`. No se borró evidencia histórica.
- **SHA:** `SOURCE_CODE_SHA=8ab55d0a02fe7e0b716d703cbf82b142dddee6b2`; el SHA documental se fijará después de cerrar los bytes definitivos. El nuevo Gate queda `PENDING_GITHUB_ACTIONS`.
- **Verificación COD:** revisión estática focal y `git diff --check`; no se ejecutaron pruebas, compilaciones, lint, restore, Docker, Oracle XE, Playwright, SQL, servidores ni accesos institucionales. A01–A13 permanecen con significado original y `UAT_PENDING`.
- **Preservación:** no se tocaron componentes productivos, backend, DBA, workflows, permisos, motor, fórmulas, publicaciones, pins, MP01, históricos, Excel, `main`, producción, #64, #66 ni Nivel 6. Issue #65 continúa abierta.

## UAT-UI-02 — confirmaciones diferidas e iconos de versión — 2026-12-13 — COD

- `BASELINE_SOURCE_CODE_SHA=99b4e25da8455af7fb7eed47bdaa5dd5ca0c45ff`.
- `BASELINE_FUNCTIONAL_SHA=df1886a13154d9cf30931eff21a28ef5652cd16a`.
- `BASELINE_QUALITY_GATE=49137000270 (COMPLETED/SUCCESS, heredado y no atribuido al nuevo delta)`.
- `FUNCTIONAL_COMMIT_SHA=780dba87bf6787634def312448d260521018a568`.
- `QUALITY_GATE_RUN=PENDING_GITHUB_ACTIONS`; no se declara PASS ni aceptación UAT anticipada.

### Correcciones UAT-UI-02

- **T01:** los cuatro controles de nueva versión usan el icono institucional `versions`; los controles de alta mantienen `create`, incluidos `Agregar elemento` y los encabezados de recursos. Se preservan etiquetas, colores, orden, permisos y UAT-UI-01.
- **T02:** abrir catálogo aprobado/DRAFT, editar un elemento o preparar uno nuevo solo copia datos locales; no abre confirmación, no crea/reutiliza DRAFT y no escribe. El editor aprobado se habilita localmente sin convertir la revisión publicada en editable.
- **T03:** cancelar un editor limpio cierra directamente; cancelar uno sucio solicita una sola confirmación y respeta rechazo/aceptación sin perder o persistir datos. Cambiar selección, pestaña o cerrar detalle aplica la misma guarda.
- **T04:** guardar cambios confirma una vez, recupera o crea el DRAFT correspondiente y escribe solo allí; el no-op no crea DRAFT. Las mutaciones administrativas pasan el marcador interno del interceptor para evitar una segunda ventana sin deshabilitar la confirmación global.
- **T05–T07:** las operaciones de elementos conservan identidad por código/ID, recargan desde la respuesta autoritativa y mantienen guardas, históricos, dependencias, RBAC y separación de usuarios. Las regresiones de comportamiento y cabeceras fueron incorporadas al spec focal y al spec del servicio.

### Archivos y verificación

- **Archivos funcionales:** `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/configuracion-calculo/configuracion-calculo.component.ts`, `.html`, `.spec.ts`, `frontend/rl-app/src/app/core/configuration/catalogo.service.ts` y `.spec.ts`.
- **No modificados:** backend, base de datos, scripts DBA, permisos, motor, fórmulas, recursos institucionales, versiones publicadas, históricos, MP01, `main`, producción, #64, #66 y Nivel 6.
- **Verificación COD:** revisión estática focal de imports, firmas, tipos, plantillas, contratos de servicio, mocks, aserciones y flujo de confirmación; `git diff --check` y `git diff --cached --check` sin errores. No se ejecutaron pruebas, builds, lint, restore, Docker, Oracle XE, SQL*Plus, Playwright, servidores, HTTP/SQL institucional ni pruebas visuales por orden expresa.
- **Estado de evidencia:** `READY_FOR_INDEPENDENT_REVIEW`; CI queda a cargo de GitHub Actions y la aceptación visual/funcional a Javier y CHAT. Issue #65 permanece abierta; Nivel 6 no iniciado.

## UAT-UI-01 — normalización visual de acciones — 2026-12-13 — COD

- **Base verificada:** rama `desarrollo`, HEAD `0e17cf95ad138ebf089db52a634361bd59b3ed79`; Gate heredado `48945971419 SUCCESS`, ejecutado sobre ese SHA y preservado sin repetición.
- **Defecto:** los encabezados de Funciones y Parámetros usaban la geometría `deactivate` también para Retirar; el encabezado de Catálogos tenía la misma colisión. El orden de acciones de Funciones y Parámetros tampoco coincidía con Fórmulas.
- **Corrección funcional:** commit `df1886a13154d9cf30931eff21a28ef5652cd16a`; en la plantilla focal se homologó el orden `editar / nueva versión / activar o desactivar / retirar`, con `deactivate/warning`, `activate/success` y `delete/danger`. Catálogos usa `delete/danger` para Retirar y conserva `close/muted` para cerrar. No se modificaron handlers, argumentos, confirmaciones, permisos, dependencias, versiones, auditoría ni persistencia.
- **Regresión focal:** `configuracion-calculo.component.spec.ts` comprueba Fórmulas, Funciones y Parámetros en estados ACTIVE, INACTIVE y RETIRED; valida clases semánticas, geometrías SVG del registro institucional, disponibilidad de acciones y la distinción `Retirar catálogo`/`Cerrar detalle del catálogo`.
- **Archivos funcionales:** `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/configuracion-calculo/configuracion-calculo.component.html` y `configuracion-calculo.component.spec.ts`.
- **Verificación COD:** revisión estática focal, dependencias directas y `git diff --check`/`git diff --cached --check` sin errores. No se ejecutaron pruebas, compilaciones, lint, restore, Docker, Oracle XE, Playwright, SQL, servidores ni accesos institucionales por la orden UAT-UI-01. La nueva ejecución de GitHub Actions queda `PENDING_GITHUB_ACTIONS`; no se atribuye el Gate heredado al nuevo SHA.
- **UAT y límites:** A01–A13 conservan su significado; la evidencia UAT previa de Javier/CHAT permanece sin reinicio y la aceptación visual del delta queda pendiente de Javier y CHAT. No se declara aprobación global ni cierre de Issue #65.
- **Preservación:** sin cambios en backend, base de datos, scripts DBA, `main`, producción, MP01, recursos institucionales, pins, históricos, #64, #66, motor de cálculo o Nivel 6. Cambios ajenos permanecen fuera del stage.

## UAT-FUNC-03 — descarte gobernado de borradores — 2026-12-13 — COD

- **Base verificada:** `2c0a3466f3acec7406a83b1b634a71e6e2462af8`, rama `desarrollo`; UAT-UI-02 preservado. El Gate anterior `49137000270` se conserva como evidencia heredada y no se atribuye al nuevo delta.
- **SOURCE_CODE_SHA / FUNCTIONAL_COMMIT_SHA:** `0e109ac0ba7d9b1d71947c7518da93af43839458`.
- **Alcance:** fórmulas, funciones, parámetros y catálogos; acción visible «Descartar borrador» únicamente para DRAFT. No se modifican versiones publicadas, dependencias, históricos, hashes, pins, motor, permisos ni registros institucionales.
- **Backend de cálculo:** tres rutas administrativas explícitas para versiones con intención `ARCHIVED`, `FOR UPDATE`, `VersionRow`, maestro activo, referencias exactas de publicación/dependencia/uso y auditoría `DISCARD_DRAFT`. IN_REVIEW, APPROVED, PUBLISHED, RETIRED, ARCHIVED, fila obsoleta, maestro inconsistente o referencia durable se rechazan sin mutación.
- **Backend de catálogos:** el endpoint existente de retiro recibe la intención estructurada `DISCARD_DRAFT` y la deriva al mismo flujo persistente; solo un catálogo DRAFT/inactivo puede descartarse. Se conserva `RETIRED` por compatibilidad del esquema, se diferencia con `CATALOG_DRAFT_DISCARDED`, se mantienen identidad, elementos e historial y se evita retirar una revisión aprobada por una intención obsoleta.
- **Frontend:** los cuatro componentes muestran el control con icono institucional `reject`, distinto de editar, devolver a borrador y retirar. La confirmación contiene nombre/código y versión, explica la preservación del histórico, se ejecuta una sola vez y revalida selección, estado e identidad antes del POST; cancelación no escribe y un `409` conserva el contexto para recarga autoritativa.
- **Regresiones incorporadas:** matriz RBAC de las tres rutas nuevas, contrato de descarte/auditoría y spec Angular de confirmación única, guardas de versión/fila, llamada específica y descarte de catálogo sin reutilizar retiro ordinario. GitHub Actions debe ejecutar estas pruebas; no fueron ejecutadas localmente por orden expresa.
- **Verificación COD:** revisión estática focal de imports, símbolos, firmas, DTOs, rutas, roles, SQL parametrizado, bloqueos, transacciones, auditoría, tipos Angular, plantillas, mocks y aserciones; `git diff --check` sin errores. No se ejecutaron pruebas, build, restore, lint, E2E, Docker, Oracle XE, SQL*Plus, Playwright, HTTP/SQL institucional ni pruebas visuales.
- **Estado:** `QUALITY_GATE=PENDING_GITHUB_ACTIONS`; `REVIEW_READY=READY_FOR_INDEPENDENT_REVIEW`. Los resultados heredados permanecen distinguidos de la nueva implementación. Issue #65 continúa abierta; Issue #64 congelada; Issue #66 pausada; Nivel 6 prohibido.
- **Punto de continuación:** commit documental y único push selectivo; verificar `origin/desarrollo` y entregar el enlace del nuevo Quality Gate sin esperar su conclusión.

## UAT-FUNC-03-R1 — corrección de selectores de confirmación E2E — 2026-12-13 — COD

- **Base verificada:** `58af96b08ddf5e3cab5c56ea575cabea1655b6bb`, rama `desarrollo`. Los Quality Gates fallidos `49141175114` y `49142983765` identificaron la misma incompatibilidad en `matrices-uat-integral.spec.ts`; sus resultados no se atribuyen a la corrección nueva.
- **Corrección exclusiva:** en el escenario `N5-DOBLE-PANEL`/`N5-CAT-GESTOR`, la creación del catálogo usa `Guardar cambios` y la creación del elemento usa `Guardar elemento`, que son las etiquetas reales de las confirmaciones institucionales actuales. No se modificaron componentes, contratos, permisos, persistencia, datos, versiones ni aserciones funcionales.
- **Revisión relacionada:** las demás confirmaciones del archivo fueron contrastadas con sus flujos reales; `Sí, guardar borrador` pertenece al guardado de evaluación y permanece intacto. No se detectaron incompatibilidades adicionales comprobadas.
- **SOURCE_CODE_SHA / FUNCTIONAL_COMMIT_SHA:** `5ab31f85` (`test(issue-65): actualizar selectores de confirmacion UAT`).
- **Archivo funcional:** `frontend/rl-app/e2e/matrices-uat-integral.spec.ts`.
- **Verificación COD:** revisión estática focal y `git diff --check`/`git diff --cached --check` sin errores. No se ejecutaron pruebas, builds, lint, Docker, Oracle XE, Playwright ni accesos institucionales; GitHub Actions debe ejecutar la validación.
- **Estado:** `QUALITY_GATE=PENDING_GITHUB_ACTIONS`; `REVIEW_READY=READY_FOR_INDEPENDENT_REVIEW`. Issue #65 continúa abierta y Nivel 6 no iniciado.

## UAT-FUNC-03-R2 — contrato institucional de auditoría del descarte — 2026-12-13 — COD

- **Base verificada:** `b78a631af8cdb5b131d8006019966c56616f6532`, rama `desarrollo`; el Gate `49145549211` quedó `COMPLETED/FAILURE` con las dos correcciones E2E ya publicadas. Esta intervención atiende exclusivamente el error adicional de descarte detectado en UAT; F1/F2 se mantienen como alcance separado y no se modifican concurrentemente.
- **Causa:** `DiscardVersionState` enviaba `DISCARD_DRAFT` a `AUD_ACCION`, incompatible con el contrato institucional de acciones permitidas. El flujo de catálogos traducía a `UPDATE`, pero conservaba un evento distinto al contrato común.
- **Corrección:** cálculo y catálogo persisten `AUD_ACCION='UPDATE'`; `DISCARD_DRAFT` queda como evento explícito en `AUD_DATOS_NVO`. Se preservan `DRAFT→ARCHIVED` para versiones de cálculo y `DRAFT/inactivo→RETIRED` para el estado físico vigente de catálogos, sin ampliar columnas ni eliminar restricciones.
- **Atomicidad y preservación:** permanecen los bloqueos `FOR UPDATE`, `VersionRow`, validación de usos/dependencias, transacción única, rollback ante fallo de auditoría, hashes, argumentos/valores, elementos, IDs, revisiones históricas y publicaciones intactos.
- **Regresiones físicas incorporadas:** el escenario Oracle XE crea y descarta fórmula, función, parámetro y catálogo mediante HTTP real; verifica RBAC, transición, fila/hash/valor/elemento/revisión, acción `UPDATE`, evento JSON `DISCARD_DRAFT`, rollback por fallo de auditoría y concurrencia de descarte. La tabla de auditoría de este fixture usa `VARCHAR2(10)` y la restricción institucional de acciones permitidas.
- **SOURCE_CODE_SHA / FUNCTIONAL_COMMIT_SHA:** `e4427312` (`fix(issue-65): conciliar auditoria de descarte de borradores`).
- **Verificación COD:** revisión estática focal, contratos, SQL parametrizado y `git diff --check`/`git diff --cached --check` sin errores. No se ejecutaron pruebas, builds, lint, Docker, Oracle XE, Playwright ni accesos institucionales; CI debe ejecutar la certificación física.
- **Estado:** `QUALITY_GATE=PENDING_GITHUB_ACTIONS`; `REVIEW_READY=READY_FOR_INDEPENDENT_REVIEW`. Issue #65 permanece abierta; Nivel 6 no iniciado.

## UAT-FUNC-03-R3 — bind Oracle y regresiones F1/F2 — 2026-12-13 — COD

- **Base verificada:** `5bc7ad58e4de9019f2fcb8fd6b9e0d0d4adce973`, rama `desarrollo`. El Gate `49153816323` terminó `COMPLETED / FAILURE` por `ORA-01745` en el descarte de borradores; ese resultado no se atribuye al nuevo delta.
- **Corrección backend:** `DiscardVersionState` usa `:p_version_row` y `P("p_version_row", dto.VersionRow)`, alineado con el estándar parametrizado existente. Se preservan `UPDATE` + evento JSON `DISCARD_DRAFT`, `DRAFT→ARCHIVED`, bloqueos, transacciones, rollback, permisos, concurrencia y preservación histórica.
- **F1 — regresión global de iconos:** el clasificador de `ux-action-icon-only.regression.spec.ts` reconoce `Nueva versión`/`Crear nueva versión` como `versions` antes de la regla genérica de alta `create`. Se incorporan comprobaciones positivas y negativas para alta, nueva versión y agregar elemento. No se modificó la plantilla productiva ni el registro institucional de iconos.
- **F2 — fixture de biblioteca:** el spec focal modela las recargas autoritativas posteriores a crear el borrador, guardar el elemento, reordenar y cambiar su estado. Se preservan 510 publicado, 520 DRAFT, elementos 521/522, el valor actualizado, el orden intercambiado y el estado inactivo final; se verifica la selección recuperada antes de continuar.
- **Archivos funcionales:** `backend/RL.API/Features/MatricesRiesgos/Persistence/CalculoConfiguracionRepository.cs`, `frontend/rl-app/src/app/ux-action-icon-only.regression.spec.ts` y `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/configuracion-calculo/configuracion-calculo.component.spec.ts`.
- **SOURCE_CODE_SHA / FUNCTIONAL_COMMIT_SHA:** `e03190d6` (`fix(issue-65): corregir descarte y regresiones de biblioteca`).
- **Verificación COD:** revisión estática de consultas y binds afectados, contratos de auditoría, clasificador semántico, identidades/estados/órdenes de fixtures y dependencias directas; `git diff --check` y `git diff --cached --check` sin errores. No se ejecutaron pruebas, builds, lint, restore, Docker, Oracle XE, SQL*Plus, Playwright, HTTP/SQL institucional ni pruebas visuales por orden expresa.
- **Estado:** `QUALITY_GATE=PENDING_GITHUB_ACTIONS`; `REVIEW_READY=READY_FOR_INDEPENDENT_REVIEW`. Los resultados heredados, incluidos Oracle XE y los recursos publicados, permanecen distinguidos y no se declaran nuevamente aprobados. Issue #65 permanece abierta; Nivel 6 no iniciado.

## UAT-FUNC-03-R4 — lectura numérica directa del catálogo — 2026-12-13 — COD

- **Base verificada:** `655cb8ae8019a482fa9239cde2907f79cbef5b0c`, rama `desarrollo`. El Gate `49162975096` terminó `COMPLETED / FAILURE` por interpretar la respuesta numérica directa de creación de catálogo con `ReadDataAsync<long>`.
- **Corrección exclusiva:** `VerifyDraftDiscardPhysicalAsync` utiliza `JsonSerializer.Deserialize<long>(..., WebJson)` para `catalogCreate`, igual que el patrón ya existente para elementos y operaciones de la biblioteca. Las respuestas envelopadas de fórmulas, funciones, parámetros y rollback permanecen con `ReadDataAsync<T>`.
- **Revisión estática:** se revisaron el método completo, `SendCatalogoJsonAsync`, `ReadDataAsync<T>`, lecturas numéricas directas, consultas, aserciones de RBAC, descarte de los cuatro recursos, auditoría `UPDATE` + `DISCARD_DRAFT`, rollback, concurrencia y preservación histórica. No se modificó código productivo.
- **SOURCE_CODE_SHA / FUNCTIONAL_COMMIT_SHA:** `aa262102` (`test(issue-65): corregir lectura numerica de catalogo`).
- **Verificación COD:** revisión estática focal y `git diff --check`/`git diff --cached --check` sin errores. No se ejecutaron pruebas, builds, lint, restore, Docker, Oracle XE, SQL*Plus, Playwright, HTTP/SQL institucional ni pruebas visuales por orden expresa.
- **Estado:** `QUALITY_GATE=PENDING_GITHUB_ACTIONS`; `REVIEW_READY=READY_FOR_INDEPENDENT_REVIEW`. F1/F2, auditoría, SQL, seguridad, concurrencia, rollback y preservación histórica quedan intactos. Issue #65 permanece abierta; Nivel 6 no iniciado.

## UAT-FUNC-03-R5 — aislamiento de escenarios físicos de descarte — 2026-12-13 — COD

- **Base verificada:** `9d2ccfccf965797ef1a55c919e3f574745eb08f3`, rama `desarrollo`. El Gate `49168444203` terminó `COMPLETED / FAILURE` en el paso físico 32 por interferencia de escenarios que compartían el esquema; el resultado no se atribuye al nuevo delta.
- **Corrección exclusiva:** se retiró la invocación de `VerifyDraftDiscardPhysicalAsync` de la fase intermedia posterior a `47/47` y se reubicó, con su marcador `ISSUE65_XE_DRAFT_DISCARD=4/4`, al final de la prueba integral, después de `ISSUE65_XE_AUDIT_ROLLBACK=PASS` y antes de `ISSUE65_XE_CERTIFICATION=PASS`.
- **Preservación:** el método, sus cuatro descartes físicos, consultas, aserciones RBAC, auditoría, rollback, concurrencia, históricos, F1 y F2 no fueron modificados. No se eliminan registros ni se debilita ningún control.
- **SOURCE_CODE_SHA / FUNCTIONAL_COMMIT_SHA:** `abf671d39539cba78fbcd0b28258997884c6204e` (`test(issue-65): aislar descarte al cierre de certificacion`).
- **Verificación COD:** revisión estática de la secuencia completa, marcadores únicos, precondiciones de `verifyConn`/`auditToggle`, dependencia del rollback y orden final de certificación; `git diff --check` y `git diff --cached --check` sin errores. No se ejecutaron pruebas, builds, lint, restore, Docker, Oracle XE, SQL*Plus, Playwright, HTTP/SQL institucional ni pruebas visuales.
- **Estado:** `QUALITY_GATE=PENDING_GITHUB_ACTIONS`; `REVIEW_READY=READY_FOR_INDEPENDENT_REVIEW`. Issue #65 permanece abierta; Nivel 6 no iniciado.

## A05 — eliminación física gobernada de borradores y ciclo reversible de catálogos — 2026-12-14 — COD

- **Base verificada:** `6ed39f157bf53409c47928be0113a57424b07561`, rama `desarrollo`; Gate heredado `49170831125 COMPLETED/SUCCESS`. Ese Gate y las tres UAT visuales previas del descarte lógico se preservan como evidencia histórica y no se atribuyen al delta A05.
- **Alcance exclusivo:** eliminación física individual de versiones `DRAFT` elegibles de fórmulas, funciones y parámetros; eliminación física de borradores de catálogos y sus elementos propios; activación/desactivación reversible de catálogos aprobados o `LEGACY_REVIEW`; regresiones A05-E01–A05-E10. No se purgan `ARCHIVED`, `PUBLISHED`, `RETIRED`, pins, snapshots, revisiones ni datos institucionales.
- **Causa confirmada del error anterior:** el flujo UAT disponible antes de A05 solo derivaba `DISCARD_DRAFT` a la transición lógica compartida; no existía una ruta física de borrado para los cuatro recursos. El backend devolvía el resultado genérico del flujo lógico cuando el estado/maestro no coincidía, por lo que el borrador permanecía. La revisión estática vinculó el síntoma a esa ruta y a sus guardas; no se inventa ni se atribuye un log institucional no reproducido por COD.
- **Cálculo:** DTO, contratos de servicio/repositorio, rutas administrativas con rol administrador, `VersionRow`, locks `FOR UPDATE`, guardas de maestro `RETIRED`, usos/pins/dependencias exactos, borrado de argumentos de función, auditoría `DELETE` con evento JSON `DELETE_DRAFT`, transacción única y rollback. La numeración siguiente usa `MAX` físico más el tombstone durable de `RL_AUDITORIA`, por lo que un número eliminado no se reutiliza.
- **Catálogos:** endpoint físico separado del retiro lógico, solo `DRAFT` inactivo y sin dependencia durable; hijos se eliminan en la misma transacción y la auditoría conserva identidad, código, versión, hash y evento. Activar/desactivar solo opera sobre `APPROVED`/`LEGACY_REVIEW`, conserva `CAT_ID`, código, versión, hash, elementos y revisiones, protege dependencias y no usa `RETIRED` como estado reversible. La UI ya no ofrece retiro ordinario para un borrador y separa eliminar, retirar, activar y desactivar.
- **Regresiones CI preparadas:** `A05-E01` multiversión/preservación de hashes y publicaciones; `E02` maestros inactivos y rechazo terminal `RETIRED`; `E03` argumentos y valores históricos de función/parámetro; `E04` primer borrador, reintento y reserva de numeración; `E05` catálogo v1/v2/v3, elementos y revisiones; `E06` desactivación, inventario con inactivos, reactivación y retiro; `E07` RBAC, publicados y estados incompatibles; `E08` fila obsoleta y doble solicitud concurrente; `E09` rollback físico de catálogo e hijos ante fallo de auditoría; `E10` relectura autoritativa sin borrador ni archivo espurio. Specs de servicios y componente cubren las rutas y separación visual/operativa.
- **Archivos funcionales:** `backend/RL.API/Features/MatricesRiesgos/Contracts/Configuracion/CalculoConfiguracionDtos.cs`, `Application/ICalculoConfiguracionService.cs`, `Application/CalculoConfiguracionService.cs`, `CalculoConfiguracionController.cs`, `Persistence/ICalculoConfiguracionRepository.cs`, `Persistence/CalculoConfiguracionRepository.cs`; `backend/RL.API/Features/Catalogos/Application/ICatalogoService.cs`, `Application/CatalogoService.cs`, `CatalogosController.cs`, `Persistence/ICatalogoRepository.cs`, `Persistence/CatalogoRepository.cs`; `backend/RL.API.Tests/Features/MatricesRiesgos/CalculoConfiguracionPublicationOracleIntegrationTests.cs`; y los servicios/specs/plantilla/componente focales de configuración Angular.
- **Verificación COD:** revisión estática de firmas, DTOs, imports, rutas, permisos, estados, consultas parametrizadas, JSON de auditoría, locks, transacciones, mocks, fixtures y aserciones; `git diff --check` sin errores. No se ejecutaron pruebas, builds, restore, lint, Docker, Oracle XE, SQL*Plus, Playwright, servidores, HTTP/SQL institucional ni pruebas visuales por orden expresa.
- **Estado real:** `SOURCE_CODE_SHA=bc09ec940cb5bb61fd4c4cacb02ed91f1d10e762`; `FUNCTIONAL_COMMIT_SHA=bc09ec940cb5bb61fd4c4cacb02ed91f1d10e762`; `QUALITY_GATE_RUN=PENDING_GITHUB_ACTIONS`; `QUALITY_GATE=PENDING`; `REVIEW_READY=READY_FOR_INDEPENDENT_REVIEW`. A05 no se declara aprobado hasta CI y UAT de Javier/CHAT. Issue #65 permanece abierta; Issue #64 congelada; Issue #66 pausada; Nivel 6 prohibido.

## A05-R1 — autorización, dependencias exactas, precondiciones y revisiones históricas — 2026-12-14 — COD

- **Base verificada:** `f6db960f6194703d2444e10cb8c64cdaf2ea2b78`, rama `desarrollo`; Quality Gate `49315603953` terminó `COMPLETED/FAILURE` con ocho `CS0535` y contratos de autorización desactualizados. El Gate verde histórico `49170831125` se preserva y no se atribuye al nuevo código.
- **R1 — interfaces y dobles:** `CatalogoRepositoryFake`, `CatalogoServiceFake`, `CatalogoServiceBasePersistedStub` y `CatalogoAuthorizationStub` conservan las firmas reales de eliminación física y activación; los endpoints autorizados invocan el contador/mutador del stub sin bypass productivo.
- **R2 — RBAC:** el inventario de cálculo queda en 41 endpoints, 28 mutaciones y 13 consultas; se agregan las tres rutas POST de eliminación física. El inventario de catálogos cubre 12 mutaciones, incluyendo eliminar borrador, activar y desactivar, con matrices 401/403/administrador y cero invocaciones del servicio en accesos denegados.
- **R3 — persistencia:** las mutaciones de catálogo reciben `Version` y `RevisionToken` derivados del contenido persistido bajo lock. Se rechaza una confirmación obsoleta con `409` antes de borrar/cambiar estado; el borrado protege referencias por versión exacta y solo bloquea pins por código cuando son nulos, huérfanos o inconsistentes. La auditoría conserva elementos/argumentos/contenido durable dentro de la transacción y la numeración sigue usando tombstones.
- **R3 — supersesión:** la aprobación distingue sucesor durable de retiro explícito: solo una revisión previa `APPROVED`/`LEGACY_REVIEW` compatible puede ser supersedida; filas `DRAFT`, `IN_REVIEW`, `REJECTED` o colisiones ambiguas bloquean sin mutación. Se conserva la evidencia `CATALOG_APPROVED` y la guarda histórica fail-closed.
- **R4 — frontend y pruebas:** la biblioteca administrativa expone el token autoritativo, las acciones lo reenvían y la plantilla deja una sola acción física para un DRAFT. Se incorporan regresiones de tokens obsoletos, preservación del borrador, rutas RBAC, auditoría, referencias por versión y recarga. El origen de un 500 institucional anterior queda `BLOCKED_EVIDENCE`: no se inventan logs ni se declara resuelto por suposición.
- **Archivos funcionales:** contratos/servicio/repositorio de catálogos; repositorio de cálculo para lectura estructurada de auditoría y contenido durable; pruebas RBAC de cálculo/catálogos, integración Oracle XE A05, modelos/servicio/spec Angular y plantilla/componente de Configuración de cálculo.
- **SOURCE_CODE_SHA / FUNCTIONAL_COMMIT_SHA:** `69a2a8264398a599d2e0c3be880c1a8f256dcf13` (`fix(issue-65): complete A05 catalog governance residuals`).
- **Matriz R1–R4:** R1 `IMPLEMENTADO — contratos y dobles revisados`; R2 `IMPLEMENTADO — 41/28 cálculo y 12 catálogo en specs`; R3 `IMPLEMENTADO — token, lock, referencias, auditoría y supersesión`; R4 `IMPLEMENTADO EN CÓDIGO / PENDIENTE CI — frontend y regresiones preparadas; diagnóstico de 500 pendiente de evidencia primaria`.
- **Verificación COD:** revisión estática de imports, símbolos, firmas, DTOs, contratos REST, SQL parametrizado, cursores, locks, transacciones, JSON, permisos, mocks, fixtures, plantillas y aserciones; `git diff --check` y `git diff --cached --check` sin errores. No se ejecutaron pruebas, builds, restore, lint, Docker, Oracle XE, SQL*Plus, Playwright, servidores, HTTP/SQL institucional ni UAT visual por orden expresa.
- **Estado:** `QUALITY_GATE_RUN=49315603953 FAILURE`; `QUALITY_GATE=PENDING_GITHUB_ACTIONS`; `REVIEW_READY=READY_FOR_INDEPENDENT_REVIEW`. No se declara PASS ni certificación final. Issue #65 permanece abierta; Issue #64 congelada; Issue #66 pausada; Nivel 6 prohibido.

## 2026-12-14 — Complemento A05-R1 — COD

- La [orden complementaria](https://github.com/jmejia31/RIESGO_LAVADO/issues/65#issuecomment-7704024315) se aplicó sobre `b8861d877abb66d81aaf2930e4d3aa1faa41adf2`, ya publicado cuando llegó la instrucción. El [Gate 49323192360](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/49323192360) aprobó los analizadores .NET y falló en ESLint por tres comparaciones `!= null` de las rutas de catálogo incorporadas en R1. Se corrigieron las tres con comparaciones estrictas.
- En registros existentes del backend del 14 de diciembre, las solicitudes POST de creación de versión de catálogo terminaron en `ORA-00907`, con `NextCatalogVersionAsync` en la línea 1001 del fuente informado por la traza y `CrearVersionCatalogoAsync` en la misma pila. La ejecución falló al reservar el número antes de insertar o clonar. El registro disponible no identifica el SHA del binario ni la intención de UI de cada POST. Guardar un vigente sin borrador y crear una versión explícita comparten esa llamada. Las trazas sin sanitizar permanecen bajo custodia local.
- Los dos repositorios usan la cláusula Oracle 19c `NULL ON ERROR` en `JSON_VALUE`. Se mantienen los binds, la transacción y el mayor número entre filas y reservas `DELETE_DRAFT` de `RL_AUDITORIA`. El contrato versionado DB-01 prohíbe borrar la fuente de auditoría. Una política futura que retire esas filas requeriría preservar las reservas en una fuente durable antes de aplicarse.
- Las mutaciones de catálogo comparten el diálogo institucional y bloquean reentradas durante el diálogo, la escritura y las recargas. El POST de preparación y el PUT consumen la misma autorización de UI. Se valida la selección al confirmar y el borrador autoritativo antes del PUT. Un fallo posterior a la preparación conserva el borrador y permite reintentar sobre el mismo candidato.
- Regresiones preparadas en Oracle XE y Playwright. A05-E04 ejecuta las tres altas de versión después de comprobar la eliminación física. El catálogo prueba clonación, dos ediciones del mismo borrador, versión y hash previo preservados y rechazo del token capturado antes de editar. Playwright conserva el interceptor activo y comprueba cancelación, clic repetido y la secuencia POST y PUT con una confirmación. CI y UAT pendientes.
- `SOURCE_CODE_SHA=65c76300b9ef62446defdff15a3f3da1cbadcf85`. `EVIDENCE_COMMIT_SHA=SELF_COMMIT_SHA`. `SECURITY_SCAN=PENDING_GITHUB_ACTIONS`. `REVIEW_READY=READY_FOR_INDEPENDENT_REVIEW`. El antecedente de descarte de otro flujo sigue sujeto a su propia evidencia. Issue #65 abierta.

## A05-R3 — guardas de reservas y regresión de concurrencia — 2026-12-14 — COD

- Gate `49328166390` FAILURE por CS0105 de import duplicado en `CatalogoRepository.cs`. Gate `49328080509` CANCELLED durante inicialización. Ninguno ejecutó el bloque completo de A05.
- Se eliminó una sola importación `System.Text.Json` duplicada. Las reservas `DELETE_DRAFT` ahora exigen objeto, evento y campos de identidad/versionado únicos; códigos vacíos, masterId no positivo, versión no positiva y propiedades duplicadas producen error explícito. Se ignoran eventos DELETE que no son DELETE_DRAFT. La lectura continúa usando CLOB íntegro.
- La prueba concurrente mantiene exactamente una alta exitosa y ahora reporta la excepción real de cada tarea si falla. Los escenarios físicos previos de E01–E10 se preservan; los casos de gran CLOB, reservas ambiguas, pines/supersesión adicionales y E2E completo siguen pendientes de ejecución CI y aceptación Javier/CHAT.
- La auditoría existente enlaza datos como parámetros Oracle sin especificar OracleDbType.Clob. La ruta física con CLOB mayor de 32K queda pendiente de evidencia CI, no se declara compatible por inspección.
- `SOURCE_CODE_SHA / FUNCTIONAL_COMMIT_SHA=8567acb94808151023b73058d7a512b8965606af`. Incluye regresión de diagnóstico concurrente y guardas JSON estrictas.

## A05-R4 — auditoría legada, CLOB y acciones de catálogo — 2026-12-14 — COD

- Base remota comprobada: `0f2db5a7cda83bcf74512d137d69e1b73fbb2249`. Gate base [49329667503](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/49329667503): FAILURE, paso 29 con 15 PASS/1 FAIL. La traza registró `evento` ausente al reservar versión durante `CrearCatalogoMatricesAsync`. El fixture histórico legítimo conserva `AUD_DATOS_ANT={"codigo":...,"activo":false}`, `AUD_DATOS_NVO=NULL`; no fue alterado.
- Se acotó la lectura de reservas de catálogo a la forma exacta de ese retiro legado sin evento. Reservas `DELETE_DRAFT` requieren auditoría estructurada anterior/posterior, identidad coincidente, código y versión positiva; JSON ambiguo, malformado, contradictorio o con reserva parcial bloquea la operación. `MaxDeletedVersionAsync` mantiene la lectura completa del CLOB y comprobaciones equivalentes para las familias de cálculo. No se encontró otro productor real de `AUD_ACCION=DELETE` para esas tablas distinto del descarte gobernado; no se añadieron eventos históricos inventados.
- `AuditoriaRepository` tipa explícitamente `AUD_DATOS_ANT` y `AUD_DATOS_NVO` como CLOB. Las regresiones XE añadidas cubren numeración tras borrar primera y máxima versión de fórmulas, funciones, parámetros y catálogos; rechazo de auditoría >32 KiB malformada, evento duplicado, identidad inválida y snapshots contradictorios; reserva válida ajena; lectura de CLOB >32 KiB por la ruta de eliminación; consumidor publicado fijado a catálogo v1, bloqueo de desactivación por dependencia y eliminación independiente de v2 conservando hash/pin.
- Las regresiones frontend/E2E verifican el icono `reject` del descarte frente a `cancel` del botón secundario, cancelación sin mutaciones, continuidad al elegir «Continuar editando», descarte local sin borrar el borrador persistido, reordenamiento/activación con consentimiento, POST preparatorio posterior al consentimiento y reutilización del mismo borrador después de un PUT fallido. El interceptor permanece activo.
- Se revisaron estáticamente las consultas, binds, modelos de auditoría y DTO, contratos de publicación, rutas, secuencia de estados y fixtures directamente afectados. `git diff --check` y `git diff --cached --check` pasaron. No se ejecutaron pruebas, compilaciones, restore, lint, Docker, Oracle XE, SQL*Plus ni Playwright locales, por instrucción expresa. El test histórico y los conteos de CI previos no se atribuyen a este nuevo código.
- **Evidencia local incompleta:** los logs locales disponibles no abarcan ni correlacionan la captura del error 500 de guardado de catálogo; no permiten identificar método, TraceId ni excepción de esa operación. El flujo sintético comprueba POST/PUT, fallo controlado del PUT, conservación y reintento, pero la causa del 500 observado por Javier queda `BLOCKED_EVIDENCE`, pendiente de diagnóstico correlacionado por CHAT/Javier. No se atribuye el error a la clasificación de auditoría sin evidencia.
- `SOURCE_CODE_SHA=0fa67ef7f3f983900fa8de5a7447d91cb07385d7`; `FUNCTIONAL_COMMIT_SHA=0fa67ef7f3f983900fa8de5a7447d91cb07385d7`; `BASELINE_SOURCE_CODE_SHA=0f2db5a7cda83bcf74512d137d69e1b73fbb2249`; `QUALITY_GATE_RUN=49329667503 FAILURE`; `NEXT_QUALITY_GATE_RUN=PENDING_GITHUB_ACTIONS`; `GITHUB_REMOTE_VERIFIED=PENDING_SINGLE_PUSH`; UAT visual y CI pendientes. `ISSUE65_XE_A05_T03_T04_T05=IMPLEMENTED_NOT_EXECUTED`; no se declara certificación ni cierre. Issue #65 permanece abierta; A06/Nivel 6 no iniciado.

## A05-R4-CI — corrección de contrato fuente tras Gate 49338258173 — 2026-12-14

- **HEAD fallido:** `96aa7b46202986756904ff439adc41bfbf51c46c`; Gate [49338258173](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/49338258173), job `151826137973`, paso 37 `Run repository quality gates`.
- **Causa demostrada:** el test backend `CatalogApprovalRevisionContractTests.Approval_RejectsCanonicalCollisionWithoutRewritingHistoricalIdentity`, `backend/RL.API.Tests/Features/Catalogos/CatalogApprovalRevisionContractTests.cs:62`, falló `Assert.Contains`: esperaba `activeCanonicalRows.Any(row => !string.Equals(...))`. La siguiente aserción del mismo test esperaba `canonicalRows.Any(row => row.Id != catalogoId)`. El método `AprobarCatalogoAsync` usa `priorRows = canonicalRows.Where(row => row.Id != catalogoId)` y después `priorRows.Any(row => !string.Equals(row.Code, codigo, StringComparison.Ordinal))`, además de guardas sobre estados elegibles y cantidad de identidades activas. La falla es una expectativa textual obsoleta; el paso 32 físico de Issue 65 XE terminó SUCCESS.
- **Ejecución comprobada:** pasos 1–36 del job integral SUCCESS (incluidos build Release, analizadores, ESLint, XE de matrices paso 29, Oracle Issue 62 pasos 30–31, Issue 65 XE y 47 recursos paso 32, y certificaciones XE 33–36). Paso 37 falló con backend **1554 PASS, 1 FAIL, 18 SKIP, 1573 total**. Pasos 38–50 quedaron SKIPPED por el fallo previo. Paso 51 auditoría npm y paso 52 carga de evidencia SUCCESS. No se atribuyen fallos a Oracle, frontend, E2E ni A05 físico. Estos resultados corresponden a `96aa7b46`, no al próximo SHA.
- **Corrección:** se actualizaron únicamente las aserciones textuales obsoletas para exigir filtro por identidad en `priorRows`, límite de filas elegibles/activas y rechazo de código canónico distinto. No se alteró lógica productiva, fixtures, seguridad ni workflows. La descripción de Issue #65 se sincronizó con esta corrección vigente y el texto previo quedó preservado como historial plegado.
- `ERROR_HTTP_500_GUARDADO_CATALOGO=BLOCKED_EVIDENCE`; no se obtuvo correlación de ruta, TraceId y excepción. El test se corrigió únicamente en su contrato fuente; no hay cambio productivo. `SOURCE_CODE_SHA=b4e54693ae66c54f2c2a6b8f43653f0bf815ecc3`. Revisión estática focal y `git diff --check` PASS; no se ejecutaron pruebas ni compilaciones locales por orden. `NEXT_QUALITY_GATE_RUN=PENDING_GITHUB_ACTIONS`; no se declara aprobación. Issue #65 description updated; historial previo preservado.

## A05-R2 — Oracle 11g y confirmación única — 2026-12-14 — COD

- Gate base [49324963080](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/49324963080): 12 PASS/4 FAIL en paso 29. Este resultado es heredado.
- Las trazas existentes confirman ORA-00907 al ejecutar NextCatalogVersionAsync antes de insertar/clonar un borrador. Se eliminó SQL/JSON de NextCatalogVersionAsync y NextVersion. Consultas relacionales parametrizadas obtienen el máximo físico y un lector procesa CLOB de auditoría DELETE completo con JsonDocument, comprobando evento, identidad y versión positiva. Datos ilegibles o ambiguos bloquean la numeración. Se conserva max(físico, reserva)+1 y el contrato de Oracle 11g.
- Se corrigieron los binds de ValidarSinDependenciasActivasParaRetiroAsync con BindByName y tipos correctos. Reordenar y alternar estado transmiten la confirmación aceptada al preparador de borrador.
- Regresiones de CI agregadas para numeración tras borrar primeros borradores de las tres familias, clonación/edición repetida de catálogo, token obsoleto y publicación sintética de función con dependencias reales. Tests locales prohibidos y pendientes de GitHub Actions. A05/A06 siguen pendientes de CI y UAT.
- `SOURCE_CODE_SHA / FUNCTIONAL_COMMIT_SHA=1405a407721d51cbee3435140e2a22b0027fb3de`. Los casos físicos restantes de pines, supercesión y CLOB grande permanecen pendientes de ejecución CI y deben distinguirse como tales.

## A05-R4-CI — miembros faltantes en el host E2E del Bloque 7 — 2026-12-14 — COD

- **Base verificada:** rama `desarrollo`, HEAD `08718df249b112eb684c18e873b69e2368ce0e64`. El [Quality Gate 49344027664](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/49344027664) terminó `COMPLETED/FAILURE`; job integral `151846976114`, paso 37 `Run repository quality gates`.
- **Causa exacta del registro:** la compilación de `tools/Block7OracleE2EHost/Program.cs`, clase `E2ECatalogoService` (línea 1297 del SHA evaluado), produjo dos `CS0535`: faltaban `ICatalogoService.EliminarBorradorCatalogoAsync(long,long,CatalogoAprobacionDto)` y `ICatalogoService.CambiarActivacionCatalogoAsync(long,long,bool,CatalogoAprobacionDto)`. No se atribuye el fallo a Oracle, al frontend ni a pruebas funcionales.
- **Ejecución observada:** la clasificación de alcance terminó SUCCESS; Release principal, paso 26, SUCCESS; certificación Issue 65/Oracle XE, paso 32, SUCCESS, con `ISSUE65_XE_47_PUBLISHED=47/47` y marcadores A05 observados en el log; compilación dentro del paso 37 FAILURE por los dos errores indicados. El registro de CI reporta 1555 pruebas backend PASS, 0 FAIL y 18 SKIP. No se completó el gate integral.
- **Corrección:** commit funcional `3faa92e938d59186876aae697201378dfa9714f3` añade las dos firmas exactamente como `Task<bool>` en `E2ECatalogoService`. Ambas devuelven `false`, igual que las demás mutaciones simuladas del host; no fabrican éxito. La interfaz institucional no se modificó.
- **Revisión de consumidores:** se encontraron cinco clases que implementan `ICatalogoService`: `CatalogoService`, dos dobles en `CatalogosModuleTests`, `CatalogoAuthorizationStub` y `E2ECatalogoService`. Las otras cuatro implementaciones ya tenían ambos miembros. Las implementaciones productiva y de pruebas ya tenían las firmas requeridas; el host era el único incompleto. Tipos de retorno y parámetros se compararon con la interfaz.
- **Archivos funcionales:** solo el hunk selectivo de dos métodos en `tools/Block7OracleE2EHost/Program.cs`. El archivo tenía otros cambios locales sin stagear; se preservaron y quedaron fuera del commit funcional. Sin cambios en producción, fixtures, workflows ni pruebas funcionales.
- **Verificación COD:** revisión estática de contrato, implementaciones, tipos y respuestas simuladas; `git diff --check` y `git diff --cached --check` sin errores. No se ejecutaron pruebas, compilaciones, Docker, Oracle XE, Playwright ni lint localmente, por instrucción expresa.
- **Estado y límites:** `ERROR_HTTP_500_GUARDADO_CATALOGO=BLOCKED_EVIDENCE`; esta corrección no diagnostica ni declara resuelto ese síntoma. `QUALITY_GATE_RUN=49344027664 FAILURE`; el gate del nuevo SHA queda pendiente de GitHub Actions. No se declara certificación A05. Issue #65 permanece abierta; A06 y Nivel 6 no iniciados.
- `SOURCE_CODE_SHA=3faa92e938d59186876aae697201378dfa9714f3`; `FUNCTIONAL_COMMIT_SHA=3faa92e938d59186876aae697201378dfa9714f3`; el commit documental posterior queda sujeto al push único selectivo.

## A05-R4-CI — clasificación focal del 500 sintético de recuperación E2E — 2026-12-14 — COD

- **Base verificada:** rama `desarrollo`, HEAD `dc448b18bc930267b5757133f73177b3b226be24`; Gate [49347228335](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/49347228335), job integral `151858480650`, paso 37 `Run repository quality gates` FAILURE.
- **Causa comprobada en el job:** Playwright ejecutó `N5-DOBLE-PANEL y N5-CAT-GESTOR` (intento 87 y retry 88). El flujo de la prueba inyectó deliberadamente un HTTP 500 mediante `route.fulfill` en `PUT /api/catalogos/matrices/201`, mantuvo y reutilizó el borrador, y finalizó con una aserción local que exigía cero errores de consola. La respuesta no tenía anotación `expected-http-response`, por lo que el control global de telemetría la rechazó también. No es una excepción productiva ni evidencia del 500 institucional de guardado.
- **Ejecución previa al fallo:** detector de alcance SUCCESS; build Release principal paso 26 SUCCESS; backend `1555 PASS, 0 FAIL, 18 SKIP`; certificación Oracle XE/Issue 65 paso 32 SUCCESS con `ISSUE65_LEVEL5_ORACLE_XE=PASS` y `ISSUE65_XE_47_PUBLISHED=47/47`. Paso 37 FAILURE; pasos 38–50 SKIPPED; pasos 51–52 SUCCESS. El run integral queda FAILURE y no certifica el delta siguiente.
- **Corrección:** commit funcional `d813587da23d999d8c61e65e4c9acfb46f719fc7`. El escenario llama `expectHttpResponse` antes de confirmar el guardado, declarando `status=500`, `method=PUT`, la ruta exacta construida con el ID dinámico esperado del borrador, `count=1` y motivo explícito de recuperación/reintento. Después compara ese ID con el ID del borrador creado. Se conservan la inyección del primer error y las aserciones de borrador único, catálogo publicado inmutable, cancelación sin escrituras, primer PUT fallido, permanencia/segundo PUT exitoso, reutilización, nombre/finalidad, elementos, confirmaciones y errores de página.
- **Consola y controles:** la aserción local acepta exactamente una línea `Failed to load resource: the server responded with a status of 500 (Internal Server Error)` y exige cero mensajes distintos. El fixture `telemetry-test.ts` y sus límites globales no se modificaron: respuestas inesperadas, exceso de ocurrencias, respuesta esperada ausente, errores de recurso adicionales, errores de consola y errores de página continúan bloqueando.
- **Archivos funcionales:** solo `frontend/rl-app/e2e/matrices-uat-integral.spec.ts`. No se modificaron backend, interfaz, Oracle, workflows, datos publicados ni `telemetry-test.ts`; los cambios locales preexistentes de ese soporte y de otros archivos quedaron fuera del stage.
- **Verificación COD:** inspección estática del escenario completo, anotación, ruta dinámica, control global y expectativas relacionadas; `git diff --check` sin errores. No se ejecutaron pruebas, builds, lint, Docker, Oracle XE ni Playwright localmente por instrucción expresa.
- **Distinción de incidentes:** `ERROR_HTTP_500_SINTETICO_E2E=CONTROLADO_Y_ESPERADO`; el HTTP 500 observado por el propietario en su instalación permanece `ERROR_HTTP_500_GUARDADO_CATALOGO=BLOCKED_EVIDENCE`, sin correlación nueva ni afirmación de resolución.
- `SOURCE_CODE_SHA=d813587da23d999d8c61e65e4c9acfb46f719fc7`; `FUNCTIONAL_COMMIT_SHA=d813587da23d999d8c61e65e4c9acfb46f719fc7`; Gate siguiente pendiente de GitHub Actions. Issue #65 permanece abierta; A06/Nivel 6 no iniciado.

## A05-R4-CI — normalización del contrato de catálogos en la prueba Angular — 2026-12-14 — COD

- **Base verificada:** `desarrollo` en `eb5c4c105478051b95db082b6d60204953ecec85`. El [Quality Gate 49353598689](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/49353598689), job integral `151881378645`, falló en el paso 37 `Run repository quality gates`.
- **Causa comprobada en el log:** la compilación frontend detuvo `ng test --watch=false --coverage` con 10 diagnósticos en `configuracion-calculo.component.spec.ts` (líneas 417–435 del SHA evaluado): dos `TS2353` porque se añadía `estadoCodigo` al DTO `CatalogoMatrices`; `TS2740` al asignar el DTO crudo a `signal<CatalogoBibliotecaCentralItem[]>`; y `TS2345` al pasar ese DTO a métodos que exigen el modelo normalizado. La causa estaba aislada al escenario A05 del spec; no requiere cambios productivos.
- **Corrección funcional:** commit `70edd745267c820193a15f6213657510b8b04c5c`. A05 ahora configura respuestas consistentes de `bibliotecaAdministracion`, `bibliotecaMatrices` y dependencias, y ejecuta `cargarCatalogosBiblioteca()` para obtener los elementos normalizados por ID. Conserva identidades 810 (aprobado), 811 (elemento), 812 (borrador), versiones, estados, activación/desactivación y eliminación física. Las expectativas de `revisionToken` usan `null`, que es el valor establecido por el normalizador cuando el DTO lo omite.
- **Revisión de integración:** se revisaron las 1678 líneas del spec mediante inventario de usos de `catalogosBiblioteca`, asignaciones `.set`, selecciones, guardas y acciones de borrador/activación. Las otras dos escrituras directas al signal parten de elementos previamente producidos por la biblioteca normalizada y no ocasionan el desajuste A05. Se cotejaron contratos de `CatalogoMatrices`, `CatalogoBibliotecaCentralItem`, `CatalogoBibliotecaAdministracionDto`, `bibliotecaAdministracion`, `bibliotecaMatrices`, `listarDependenciasPublicables` y los argumentos de los servicios de eliminación/activación con la implementación vigente.
- **Resultados observados en el Gate base:** backend `1555 PASS, 0 FAIL, 18 SKIP`; certificación Oracle XE `ISSUE65_LEVEL5_ORACLE_XE=PASS`, `ISSUE65_XE_47_PUBLISHED=47/47`; E2E `110 PASS, 0 FAIL, 7 SKIP`. El paso 37 falló por la compilación del spec; pasos posteriores 38–50 fueron omitidos. Estos resultados pertenecen a `eb5c4c...`, no certifican el cambio `70edd...`.
- **Archivos:** funcionalmente solo `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/configuracion-calculo/configuracion-calculo.component.spec.ts`; sin modificaciones productivas, backend, E2E, Oracle ni workflows. La bitácora, estado, expediente y checksums reflejan esta corrección.
- **Verificación COD:** revisión estática y `git diff --check` PASS. No se ejecutaron pruebas, compilaciones, lint, Docker, XE ni Playwright localmente por instrucción expresa. El Gate del nuevo SHA queda pendiente de GitHub Actions; no se declara certificación.
- **Bloqueos y continuidad:** el HTTP 500 de guardado observado por el propietario sigue `BLOCKED_EVIDENCE`; el fallo de CI descrito aquí fue TypeScript y no constituye evidencia sobre ese incidente. Issue #65 abierta; A06/Nivel 6 no iniciado.
- `SOURCE_CODE_SHA=70edd745267c820193a15f6213657510b8b04c5c`; `FUNCTIONAL_COMMIT_SHA=70edd745267c820193a15f6213657510b8b04c5c`; evidencia y commit documental pendientes del único push selectivo.
## A05-R4 — integración de regresiones Angular — 2026-12-14 — COD

- **Gate revisado:** [49360014865](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/49360014865), job `151904420600`, paso 37 `Run repository quality gates`, FAILURE. La compilación Angular superó los diez diagnósticos TypeScript del gate anterior. El runner informó 1266 PASS y 2 FAIL de 1268 en el spec `configuracion-calculo.component.spec.ts`; el resto del gate posterior al fallo no se ejecutó.
- **Fallo T06-UI-01:** el test cambiaba a Catálogos, cuyo mock por defecto declara `flujoGobernadoDisponible=false`; por ello `prepararNuevoCatalogo()` retornaba antes de abrir el editor y la confirmación no podía invocarse. Además, la ruta de creación no guardaba el formulario vacío como estado inicial, por lo que los cambios del catálogo nuevo no se detectaban al descartar. El test ahora carga las respuestas tipadas del inventario y las revisiones con flujo gobernado habilitado; la ruta productiva conserva el formulario inicial para detectar cambios y pedir confirmación solo si existen.
- **Fallo N5-CAT-GESTOR:** el escenario esperaba retirar ID `201`, cuya fixture `draftV2` estaba en estado `DRAFT`; la guarda `catalogoAdmiteRetiro` correctamente bloquea borradores. Se preservó esa guarda y se añadieron aserciones explícitas de rechazo para DRAFT y aceptación para la revisión aprobada ID `200`; la prueba de recarga fallida comprueba el retiro de la revisión publicada y el bloqueo fail-closed posterior.
- **Cambios funcionales:** commit `da94d13816b9007a0b4f67c3c42335b46e96acb8` modifica únicamente la inicialización de la línea base del editor de catálogo nuevo. No se altera la autorización, la persistencia, la guarda de retiro, ni recursos publicados.
- **Cambios de prueba:** el spec ahora prepara la biblioteca con sus contratos de servicio actuales en T06 y corrige el escenario de retiro para usar una revisión elegible; no se elimina ni reduce ninguna aserción.
- **Evidencia de la corrida base evaluada:** backend 1555 PASS, 0 FAIL, 18 SKIP; Oracle XE PASS, publicaciones 47/47; E2E 110 PASS, 0 FAIL, 7 SKIP. El fallo global ocurrió en frontend unitario. Estas cifras corresponden al SHA `e1e2eaf85fe5d2971ac69ff64bc94c41ff944f8e`, no al nuevo código.
- **Verificación COD:** revisión estática de los escenarios, guards, contratos de biblioteca normalizada y mocks de recarga; `git diff --check` PASS. No se ejecutaron pruebas, builds, lint, Docker, Oracle XE ni Playwright localmente. El nuevo Gate sigue pendiente de CI; no se declara aprobación.
- **Límites:** el HTTP 500 real observado por el propietario al guardar catálogos sigue `BLOCKED_EVIDENCE`; no se relaciona causalmente con estos fallos de tests. Issue #65 continúa abierta; no se inicia A06 ni Nivel 6.
- `SOURCE_CODE_SHA=da94d13816b9007a0b4f67c3c42335b46e96acb8`; `FUNCTIONAL_COMMIT_SHA=da94d13816b9007a0b4f67c3c42335b46e96acb8`; `BASELINE_SOURCE_CODE_SHA=e1e2eaf85fe5d2971ac69ff64bc94c41ff944f8e`; `BASELINE_QUALITY_GATE=49360014865 FAILURE`; `NEXT_QUALITY_GATE_RUN=PENDING_GITHUB_ACTIONS`; `LOCAL_TESTS=NOT_RUN_BY_ORDER`; `LOCAL_SAVE_ERROR=BLOCKED_EVIDENCE`.

## A05-R4 — Ajuste de integración E2E por CHAT (2026-12-14)

- **Concurrencia controlada:** durante la intervención CHAT se publicó en paralelo la corrección de COD en `desarrollo` HEAD `8a429e8fa6e216d7d04382c33dec1524ca11f354` (funcional `da94d13816b9007a0b4f67c3c42335b46e96acb8`). El cambio de CHAT se reaplicó sobre ese HEAD real; no se sobrescribieron los cambios de COD. No se publicaron commits huérfanos preparados sobre la base anterior.
- **Revisión del fallo previo:** Gate [49360014865](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/49360014865), 1266 tests Angular aprobados y 2 fallidos. El HEAD base ya corrige la detección de cambios al crear catálogo y reconcilia el retiro lógico de v1 APPROVED frente a v2 DRAFT.
- **Fallo E2E anticipado y corregido:** la prueba `N5-DOBLE-PANEL y N5-CAT-GESTOR` cancelaba una creación de catálogo después de modificar código y nombre sin atender la nueva confirmación institucional. `frontend/rl-app/e2e/matrices-uat-integral.spec.ts` ahora exige el diálogo «Descartar cambios pendientes», comprueba «Continuar editando» y confirma «Descartar cambios», verifica cierre del editor y cero POST.
- **Commit funcional CHAT:** `cf9d35f3df913320fda5cfc5a3310ba2590f91b0`. Archivo funcional intervenido: solo el spec E2E. La implementación productiva y el spec Angular de COD quedan preservados.
- **Evidencia heredada:** backend 1555 PASS, Oracle XE 47/47 y E2E 110 PASS pertenecen al SHA del Gate anterior; la certificación del nuevo HEAD es PENDING_GITHUB_ACTIONS. No se ejecutaron pruebas/build/lint/Docker/Oracle/Playwright locales por la instrucción vigente.
- **Integridad documental:** checksum del expediente recalculado sobre el contenido Git real. SHA-256 anterior registrado en el sidecar: `376F10FCC4835C5F7BB5354E2AB0EFEE341EC931AD01A9EC8473580042F6B7E7`; SHA-256 observado del blob anterior: `119BB82D83E03DE09FBB0E123A85AC685EAC11D2A290BCD84016A616A76C8E55`. La discrepancia previa no se oculta ni se presenta como validación.
- **Restricciones:** Issue #65 OPEN, guardado HTTP 500 real del propietario BLOCKED_EVIDENCE, UAT visual pendiente, no A06, no Nivel 6, no `main`/PROD ni Oracle institucional.

## A05-R5 — Administración de catálogos sin versionamiento automático, edición directa protegida, guardado en lote, salida segura y diagnóstico/control de HTTP 500 (2026-12-14 — ANTIG)

- **Base verificada:** rama `desarrollo`, `HEAD == origin/desarrollo == 71db1f473bb838527b8a910ffe640f26f73fa6da` (Quality Gate heredado [49366058475](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/49366058475) aprobado; no atribuido al nuevo código). Orden vigente: Issue #65 / comentario CHAT `#7712089334`.
- **Commit funcional (`SOURCE_CODE_SHA`):** `75d87c1a55d22dc50f932789cabdf4264fdb0106` (`17` archivos selectivos, `+1225/-435`).
- **R5-01 — Eliminación de versionamiento automático:** retirada completamente `asegurarBorradorCatalogo()` de `configuracion-calculo.component.ts` (`0` referencias restantes en `frontend/rl-app`). Guardar nombre/finalidad, agregar/editar elementos, reordenar y activar/desactivar elementos nunca invocan `POST /api/catalogos/matrices/{id}/versiones`. Únicamente la acción explícita `Crear nueva versión` (`crearVersionCatalogo`) invoca `/versiones`.
- **R5-02 — Edición directa de catálogos vigentes con protección histórica:**
  - `CatalogoRepository.GuardarCambiosCatalogoMatricesAsync` permite editar catálogos activos (`APPROVED` / `LEGACY_REVIEW`) conservando `CAT_ID` y `CAT_VERSION`, bloqueando con HTTP `409` cualquier catálogo con pins activos en `RL_MR_CALC_PUBLICACION_DEPS` (`ValidarSinPinsCalculoParaEdicionDirectaAsync`), bloqueando borrado físico de elementos en catálogos vigentes (`409`), exigiendo al menos `1` elemento activo, e insertando una fila inmutable (`CREV_VERSION = MAX + 1`) en `RL_MR_CATALOGOS_REVISIONES` sin sobrescribir revisiones históricas previas.
  - Alineados `CatalogoRepository.ListarBibliotecaAprobadaAsync`, `CatalogGovernancePostcheckValidator.cs` y `database/19_matrices_riesgos/transicion/69_postcheck_catalogos_gobernanza_solo_lectura.sql` (solo lectura, `0` tokens prohibidos) para aceptar `CREV_VERSION >= CAT_VERSION` manteniendo estrictamente `CAT_HASH == CREV_HASH` e integridad de JSON/elementos.
- **R5-03 — Reordenamiento sin confirmaciones:** `reordenarElementoCatalogo` actualiza únicamente el borrador local en memoria (`catalogoEdicionLocal`), reasigna `orden` secuencial `1..N` sin duplicados, ejecuta `0` llamadas HTTP, `0` confirmaciones y `0` versiones nuevas, marcando cambios pendientes.
- **R5-04 — Guardado transaccional en lote:**
  - Nuevo endpoint `PUT /api/catalogos/matrices/{id}/guardar-cambios` (`CatalogosController`, `[Authorize(Roles = SystemRoles.Administrador)]`, `[ModuloAuthorize(2, 10)]`, `[AuditRequired(...)]`), `GuardarCambiosCatalogoMatricesDto` / `ElementoCatalogoCambioDto`, validación previa en `CatalogoService` y persistencia atómica en una sola transacción Oracle (`FOR UPDATE`, concurrencia optimista por `VersionEsperada` y `RevisionTokenEsperado`, auditoría antes/después completa, rollback total ante error).
  - Frontend (`catalogo.service.ts`, `configuracion-calculo.component.ts/.html`) consolida cambios locales en `#btn-guardar-cambios-catalogo` / `#btn-descartar-cambios-catalogo` y recarga estado autoritativo del backend tras HTTP `200`, preservando el estado local ante error para reintento.
- **R5-05 — Control de cambios pendientes (diálogo institucional de 3 acciones):** agregado `confirmThreeActions(...)` en `InstitutionalConfirmationService` reutilizando SweetAlert2 institucional (`Guardar cambios` / `Descartar cambios` / `Continuar editando`). Sin cambios pendientes no se muestra confirmación; con cambios pendientes, cambiar de catálogo/pestaña o cerrar protege el trabajo del administrador más `@HostListener('window:beforeunload')`.
- **R5-06 — Diagnóstico con evidencia primaria y remediación de HTTP 500 (`POST /api/catalogos/matrices/44/versiones`):**
  - Evidencia primaria verificada en registro local `backend/RL.API/logs/rl-20261214.log` (líneas 7938–7950, `2026-12-14 13:43:16.721 -06:00`, `TraceId: 0HNQQ38VS9003:0000001C`): `Oracle.ManagedDataAccess.Client.OracleException (0x80004005): ORA-00001: restricción única (RIESGO_LAVADO.UQ_RL_MR_CAT_COD) violada` en `CatalogoRepository.CrearVersionCatalogoAsync` (línea 457).
  - Causa raíz: la base Oracle institucional conserva la restricción legada `UQ_RL_MR_CAT_COD UNIQUE (CAT_CODIGO)` pendiente de la transición DBA autorizada (`68_ddl_catalogos_gobernanza_propuesta.sql`).
  - Remediación en aplicación: `CrearVersionCatalogoAsync` verifica proactivamente si `UQ_RL_MR_CAT_COD` sigue activa en `USER_CONSTRAINTS` y captura `ORA-00001` sobre `UQ_RL_MR_CAT_COD`, devolviendo HTTP `409 Conflict` con diagnóstico institucional claro para el DBA en lugar de HTTP `500`, mientras mantiene operativo el versionamiento explícito cuando el esquema está migrado a `Governed`. Nota: la edición directa cotidiana (`R5-02`/`R5-04`) funciona sin requerir nuevas filas en `RL_MR_CATALOGOS` incluso antes de ejecutar el script `68`.
- **Pruebas escritas y auditadas estáticamente (pendientes de ejecución en GitHub Actions):**
  - `CatalogosModuleTests.cs`: validación de duplicados/órdenes/rol y atributos de seguridad/auditoría de `GuardarCambios`.
  - `CalculoConfiguracionPublicationOracleIntegrationTests.cs`: `VerifyA05R5DirectEditBatchConcurrencyRollbackAndPinsAsync` (`ISSUE65_XE_A05_R5=PASS`) cubriendo edición directa sin cambiar `CAT_ID`/`CAT_VERSION` + `CREV_VERSION=2` + `CatalogGovernancePostcheckValidator.VerifyAsync`, concurrencia `409`, bloqueo de borrado físico `409`, rollback total por fallo de auditoría, bloqueo `409` en catálogo fijado `CAT_EFECTIVIDAD_NIVEL` y versionamiento explícito `POST /versiones` (`200`).
  - `configuracion-calculo.component.spec.ts` y `matrices-uat-integral.spec.ts`: cero versionamiento automático, reordenamiento/toggle local sin confirmaciones ni HTTP, guardado único en lote con recuperación ante `500` y diálogo institucional de 3 acciones.
- **Validaciones ejecutadas en esta intervención:** únicamente revisión estática de sintaxis/llaves/tipos, `0` referencias a `asegurarBorradorCatalogo`, `0` infracciones `eqeqeq`, revisión de tokens de tema dinámico y estándar institucional de botones, y `git -c core.whitespace=cr-at-eol diff --check` (`PASS`). No se ejecutaron builds, tests, lint, Docker, Oracle XE ni Playwright localmente por restricción expresa. Cero consultas o escrituras en Oracle institucional.
- **Estado y pendientes:** Quality Gate remoto del nuevo SHA `PENDING_GITHUB_ACTIONS`; revisión independiente de `CHAT`; UAT manual/visual de Javier; decisión DBA sobre `67–70` para habilitar versionamiento explícito multi-fila en Oracle institucional. `ISSUE_65=OPEN`, `LEVEL_6=NOT_AUTHORIZED`.
