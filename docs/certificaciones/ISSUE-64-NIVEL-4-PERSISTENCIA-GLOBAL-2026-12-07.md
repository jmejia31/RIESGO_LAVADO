# Issue #64 — Nivel 4: persistencia global y reutilización institucional

**Estado:** `PARTIAL — READY_FOR_INDEPENDENT_REVIEW`
**Autor:** COD
**Rama:** `desarrollo`
**SOURCE_CODE_SHA:** `73ea9944f8bdaf47103a23f95f18c1e6eddfa182`
**Issue:** [#64](https://github.com/jmejia31/RIESGO_LAVADO/issues/64)
**Quality Gate del SHA fuente:** `SUCCESS`, run [47785889463](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/47785889463).
**Oracle institucional:** solo lectura; `INSTITUTIONAL_DDL_DML=0`.
**Oracle XE:** solo esquema descartable/sintético.
**MP01 real/formulario publicado:** no modificado; `FORM_PUBLICATION=0`.

## Resultado ejecutivo

Se corrigió un caso de falso éxito al cargar la biblioteca de catálogos. La API ahora rechaza la creación del borrador cuando faltan las revisiones o las columnas de gobernanza del catálogo, informa que el borrador no fue creado y no usa una consulta de compatibilidad que podía tratar un esquema incompleto como una biblioteca vacía. Se actualizaron las pruebas de esquema y su bootstrap Oracle para representar las columnas de gobernanza versionada.

El cambio no acredita el cierre del Nivel 4. La prueba de crecimiento física disponible opera a nivel repositorio; no se ejecutó el recorrido autenticado Chromium + API real + XE, ni el reinicio de un proceso API conectado al mismo XE, ni la recuperación real de MP01 v2. Se conservan como parciales los criterios que exigen esas comprobaciones.

## Evidencia ejecutada

| Comprobación | Resultado y límite |
|---|---|
| Pruebas focales `CatalogWorkflowSchemaTests`, `MatricesRiesgosRepositorySqlContractTests`, `CatalogLibraryMergerTests` después del ajuste | `29 PASS / 0 FAIL / 0 SKIP`, salida local del 2026-12-07, build aislado para no sobrescribir el DLL que mantenía abierto la API local. |
| Validador de scripts de base de datos | `PASS`; 19 scripts activos, 16 alcanzables desde actualización segura. |
| Validador del paquete de revisiones de Issue #62 | `ISSUE62_CATALOG_REVISION_PACKAGE_STATIC_VALIDATION=PASS`; pre/postchecks y compatibilidad Oracle 11g revisados estáticamente. |
| Git diff check | `PASS` para el stage propio. |
| Suite backend amplia anterior a la corrección final del bootstrap | `1459 PASS / 0 FAIL / 23 SKIP`; Oracle integration omitida en esa ejecución sin la variable requerida. No sustituye la suite XE actual. |
| Integración contra XE descartable | En el run [47785889463](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/47785889463), el paso “Certify Matrices repository tests against disposable Oracle XE” terminó `11 PASS / 0 FAIL / 0 SKIP` usando el bootstrap corregido en el SHA fuente. El run también pasó las suites XE #62, purge sintético, coexistencia, integridad física B3, proyección, 30 transiciones, recuperación tras terminación de proceso y cálculos/exportaciones según los pasos del workflow. Esto no equivale al escenario específico UI autenticada + API de catálogo + esa misma XE con 11→12→13 y reinicio aislado de API. |
| GitHub Actions del commit anterior `ea80007bc5e821486c42c874d2ec4e3109150973` | Run [47784162885](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/47784162885) terminó `FAIL`: 9/11 tests Oracle; falló el fixture de gobernanza. La corrección del bootstrap se publicó en `73ea9944`. El run final [47785889463](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/47785889463) para SHA exacto `73ea9944f8bdaf47103a23f95f18c1e6eddfa182` terminó `SUCCESS`; sus dos jobs finalizaron correctamente, incluido el Gate integral y Oracle XE. |
| API local | Se verificó que PID 16352 ejecutaba `C:\RIESGO_LAVADO\backend\RL.API\bin\Debug\net10.0\RL.API.dll`; se reconstruyó y reinició en perfil `http`. Resultado observado: `/readyz=200`; DLL SHA-256 `93450A91C14393D6A21B8EF1BFC7D6F771662513792958A8B473C4EE2C2EB142`. Esta API no se usó para escritura de prueba y no se afirma que su Oracle sea XE. |
| Frontend local | `/main.js=200`. No hubo cambios de frontend, por lo que no se reinició el servidor 4200. Esto solo acredita disponibilidad HTTP, no prueba E2E. |
| Acceso Docker local | El CLI en `C:\Program Files\Docker\Docker\resources\bin\docker.exe` informa acceso denegado a `C:\Users\francisco.perez\.docker\config.json` y al pipe `npipe:////./pipe/docker_engine`. No se pudo ejecutar la prueba XE local en esta continuación. No se modificaron permisos. |

## Estado de criterios 18–24

| ID | Estado | Evidencia / remanente |
|---|---|---|
| 18 — Persistencia física al guardar borrador | `PARTIAL` | La transacción de persistencia existente fue ejercitada en tests de repositorio. Falta repetir la creación/edición por API autenticada y comprobar cabecera, elementos, revisión, hash, auditoría y `VER_JSON` en la misma conexión XE. |
| 19 — Disponibilidad global | `PARTIAL` | El escenario sintético de repositorio cruza familias y verifica lectura después de crear otra instancia de repositorio. Falta prueba de navegador y API real en el mismo fixture. |
| 20 — Recuperación de MP01 v2 | `BLOCKED_EXTERNAL` | No se recuperó ni modificó la versión real. Los requisitos acumulativos de identidad/respaldo/restaurabilidad institucional siguen parciales según expedientes #60–#63; no se ejecutó escritura institucional. |
| 21 — Sin falsos mensajes de éxito | `PARTIAL` | Ahora se falla cerrado ante esquema/revisiones incompletos; pruebas unitarias/contrato focales verdes. Falta verificar la respuesta HTTP y el mensaje en navegador ante biblioteca no disponible y vacío legítimo. |
| 22 — Asociaciones compatibles | `PARTIAL` | Las pruebas existentes de catálogo/compatibilidad no acreditan el recorrido completo de las asociaciones de los 82 campos contra los snapshots del mismo XE. |
| 23 — Transacción, concurrencia, cancelación, rollback y reintento | `PARTIAL` | Se reutiliza evidencia de rollback y concurrencia del conjunto Oracle anterior. Falta el escenario API completo de doble alta, cancelación, error precommit, respuesta perdida postcommit, reintento idempotente y versión obsoleta. |
| 24 — Eliminar, clonar, reabrir e historial tras reinicio | `PARTIAL` | El test del repositorio anterior recreó el repositorio y encontró datos persistidos. No se terminó la prueba requerida de API aislada tras reinicio, Chromium, clonación ni origen ausente. |

## Niveles acumulados y límites

- `LEVEL_1=PARTIAL`, `LEVEL_2=PARTIAL`, `LEVEL_3=PARTIAL`: se reutiliza el estado documentado; esta intervención no repitió sus auditorías ni aplicó escrituras institucionales.
- `LEVEL_4=PARTIAL`; `ISSUE64=OPEN`; ningún formulario fue publicado y no se iniciaron niveles posteriores.
- `INSTITUTIONAL_DDL_DML=0`; `OTHER_MODULE_WRITES=0`; `FORM_PUBLICATION=0`.
- No se tocaron MP01 real, datos Oracle institucionales, Excel original, `main` ni producción.
- Los cambios de la intervención se limitaron al control de esquema, pruebas/fixture Oracle y este expediente con sus índices de colaboración.

## Commits y publicación

- Corrección fail-closed: `ea80007bc5e821486c42c874d2ec4e3109150973`.
- Alineación del bootstrap Oracle y conversión invariante: `73ea9944f8bdaf47103a23f95f18c1e6eddfa182`.
- `LOCAL_REMOTE_SYNC=PASS` al verificar `HEAD=origin/desarrollo=73ea9944f8bdaf47103a23f95f18c1e6eddfa182` después del push.
- `GITHUB_REMOTE_VERIFIED=PASS`: la API de GitHub devolvió el expediente y sidecar desde `desarrollo`, y la ref remota coincide con `865bf4d50dd6cb9dd7c16083605f569834d0143f`.
- `GITHUB_EVIDENCE_INDEX_URL=https://github.com/jmejia31/RIESGO_LAVADO/blob/865bf4d50dd6cb9dd7c16083605f569834d0143f/docs/certificaciones/ISSUE-64-NIVEL-4-PERSISTENCIA-GLOBAL-2026-12-07.md`.
- `EVIDENCE_COMMIT_SHA=865bf4d50dd6cb9dd7c16083605f569834d0143f` (commit documental verificado por API; esta actualización deja registrada la lectura remota).
- `EVIDENCE_SHA256=40b9ec2f0750b725d7a1b56872a9ef9748b67551f548a55182430176a20bbfc5`, cotejado localmente con el sidecar publicado.
- `GITHUB_SIGNOFF_URL=NOT_AVAILABLE`; no se emitió una aprobación independiente de CHAT ni aceptación del propietario.
- `REVIEW_READY=READY_FOR_INDEPENDENT_REVIEW`; `SECURITY_SCAN=PASS` dentro del run `47785889463`.
- `SECURITY_SCAN`: auditorías npm productiva y completa finalizaron con éxito dentro de `47785889463`.

## Siguiente punto exacto

El Quality Gate del SHA `73ea9944f8bdaf47103a23f95f18c1e6eddfa182` terminó `SUCCESS` en run `47785889463`; la suite de repositorio de catálogos pasó 11/11 en XE descartable. El Nivel 4 permanece parcial hasta ejecutar el escenario autenticado Chromium + API + Oracle XE, incluyendo las altas 11→12→13 y el reinicio aislado; recuperar MP01 v2 real solo después de acreditar las precondiciones institucionales acumuladas.

## Addendum de verificación del Quality Gate — 2026-12-07

- Run del SHA exacto: [47785889463](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/47785889463), commit `73ea9944f8bdaf47103a23f95f18c1e6eddfa182`.
- Ambos jobs terminaron `SUCCESS`. El job integral concluyó instalación reproducible, auditorías npm, analizadores, ESLint, validadores, build Release, suites Oracle XE, cálculos y exportaciones, contenedores y publicación de capturas/trazas del navegador.
- El paso “Certify Matrices repository tests against disposable Oracle XE” pasó `11/11`, sin fallos ni omisiones. El workflow incluye pruebas XE adicionales del repositorio, pero no acredita el recorrido de aceptación Level 4 11→12→13 mediante el flujo autenticado exacto ni reinicio de API conectado al mismo fixture.
- Resultado terminal: `QUALITY_GATE=SUCCESS` para `SOURCE_CODE_SHA=73ea9944f8bdaf47103a23f95f18c1e6eddfa182`. La evidencia primaria es el run enlazado arriba; la clasificación de los criterios es la evaluación de este expediente, no una certificación independiente.
- Validación documental local: `tools/validate_documentation_links.ps1` revisó 281 Markdown y 297 enlaces locales, `PASS`; `git -c core.whitespace=cr-at-eol diff --check`, `PASS`.
- Limitación funcional no resuelta por el Gate: no está probado el recorrido autenticado de UI + API + misma XE con crecimiento 11→12→13 ni el reinicio de API aislada en la misma fixture. MP01 v2 tampoco fue recuperada. El Nivel 4 sigue `PARTIAL`; no se publicó formulario ni se ejecutaron escrituras institucionales.
- El sidecar publicado declara el SHA-256 del expediente. El commit documental `865bf4d50dd6cb9dd7c16083605f569834d0143f` y la lectura remota quedan registrados en `Commits y publicación`. Cambios locales ajenos continúan fuera del stage.
