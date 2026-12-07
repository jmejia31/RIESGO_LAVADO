# Issue #65 — Nivel 5, recursos de cálculo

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
