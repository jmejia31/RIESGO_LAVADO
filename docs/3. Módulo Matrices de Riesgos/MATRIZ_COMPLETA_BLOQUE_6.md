# Matriz completa — Bloque 6 (campos 70–82)

> **ARCHIVO HISTÓRICO:** Esta especificación documenta la antigua proyección institucional de campos 70–82 y sus evidencias de implementación. Esos ordinales no definen secciones ni cardinalidad para el runtime dinámico. Las evaluaciones y exportaciones actuales se proyectan desde el JSON de la familia y versión exactas; los servicios y rutas fijas descritos en el historial no son contrato vigente.

## Alcance y contrato

El Bloque 6 completa la proyección institucional de Monitoreo, Efectividad y Observaciones. Sus trece ordinales y etiquetas se mantienen exactamente en el orden 70–82. Matriz completa permanece como superficie de lectura; los cambios de Observaciones se realizan mediante comandos separados y autorizados por el backend.

| Ordinal | Etiqueta contractual | Fuente / persistencia | Cardinalidad |
|---:|---|---|---|
| 70 | Señales de Alerta | `RL_MR_SENALES_ALERTA` (`ALE_EVALUACION_ID`) | Repetible por evaluación |
| 71 | Estado del Riesgo | `RL_MR_AUTOMONITOREO.MON_ESTADO_RIESGO` | Valor del seguimiento más reciente |
| 72 | Estado del Control Preventivo | `RL_MR_CONTROLES_RIESGO.CON_ESTADO_MONITOREO`, controles `PREVENTIVO` | Por control/evaluación |
| 73 | Evaluación de la Efectividad del Control Preventivo | `CON_EFECTIVIDAD_MONITOREO`, controles `PREVENTIVO` | Por control/evaluación |
| 74 | Evidencia(s) del Control Preventivo | `RL_MR_EVIDENCIAS` + `RL_MR_EVIDENCIAS_VINCULOS`, control `PREVENTIVO` | Repetible por control |
| 75 | Estado del Control Detectivo | `CON_ESTADO_MONITOREO`, controles `DETECTIVO` | Por control/evaluación |
| 76 | Evaluación de la Efectividad del Control Detectivo | `CON_EFECTIVIDAD_MONITOREO`, controles `DETECTIVO` | Por control/evaluación |
| 77 | Evidencia(s) del Control Detectivo | `RL_MR_EVIDENCIAS` + `RL_MR_EVIDENCIAS_VINCULOS`, control `DETECTIVO` | Repetible por control |
| 78 | Estado del Control Correctivo | `CON_ESTADO_MONITOREO`, controles `CORRECTIVO` | Por control/evaluación |
| 79 | Evaluación de la Efectividad del Control Correctivo | `CON_EFECTIVIDAD_MONITOREO`, controles `CORRECTIVO` | Por control/evaluación |
| 80 | Evidencia(s) del Control Correctivo | `RL_MR_EVIDENCIAS` + `RL_MR_EVIDENCIAS_VINCULOS`, control `CORRECTIVO` | Repetible por control |
| 81 | Observaciones del Área | `RL_MR_AUTOMONITOREO.MON_OBSERVACIONES_AREA` | Por registro de automonitoreo |
| 82 | Observaciones UGR | `RL_MR_AUTOMONITOREO.MON_OBSERVACIONES_UGR` | Por registro de automonitoreo |

## Decisiones arquitectónicas

### Estado del riesgo y workflow

El campo 71 se proyecta desde `MON_ESTADO_RIESGO`, que describe el estado del riesgo en el automonitoreo. El estado del workflow se conserva en `RL_MR_FLUJOS_EVALUACION.FLU_ESTADO` / la proyección vigente de evaluación y no alimenta el ordinal 71. El E2E usa `ALTO` para el seguimiento y `BORRADOR` para el workflow para comprobar que son valores separados.

### Monitoreo por control

`CON_ESTADO` y `ECO_EFECTIVIDAD` representan los datos operativos/base ya existentes; no se reasignan a monitoreo posterior. Se agregaron `CON_ESTADO_MONITOREO` y `CON_EFECTIVIDAD_MONITOREO` a `RL_MR_CONTROLES_RIESGO`, que ya está asociado a una evaluación (`CON_EVALUACION_ID`) y tiene un tipo canónico de control (`CON_TIPO`). De este modo, el estado y la efectividad posterior son propios del control en esa evaluación, y no alteran el control maestro ni la evaluación base. El tipo determina qué par ordinal se proyecta: Preventivo 72–74, Detectivo 75–77 y Correctivo 78–80.

La efectividad de monitoreo admite `NULL` y, cuando se informa, el backend valida 0–100; la columna usa `NUMBER(5,2)`. El estado admite `NULL` y está limitado a 30 caracteres. No se introdujo un catálogo porque la inspección no encontró catálogo vigente de estado/efectividad de monitoreo que pudiera reutilizarse sin cambiar significado.

### Evidencias

Se reutilizan los objetos existentes `RL_MR_EVIDENCIAS` y `RL_MR_EVIDENCIAS_VINCULOS`, con vínculo genérico `CONTROL` hacia `CON_ID`. Los controles ya pertenecen a una evaluación; la lectura del Bloque 6 filtra primero controles por `CON_EVALUACION_ID` y agrupa los vínculos por control. La familia se deriva de `CON_TIPO`; no se copia una clasificación redundante al vínculo. La Matriz presenta identidad y nombre del archivo; carga y vínculo permanecen en los endpoints existentes de evidencias y no se crea un flujo paralelo.

### Observaciones y permisos

El agregado de automonitoreo ya contiene eventos por evaluación y es la fuente de `MON_ESTADO_RIESGO`; se amplió con dos columnas nullable de 2000 caracteres, una para Área y otra para UGR. Cada endpoint escribe solamente una propiedad, valida su permiso en backend dentro de la misma transacción y registra el cambio en auditoría. El frontend obtiene capacidades de lectura y después de guardar hace un GET nuevo para confirmar la persistencia.

La tabla `RL_USUARIO_CAPACIDADES` proporciona asignación explícita por usuario y códigos de acción independientes. No crea roles, no infiere Área/UGR desde roles existentes y no siembra permisos productivos. La ausencia de una capacidad deniega la escritura por defecto. La asignación productiva queda pendiente de aprobación institucional; `PRODUCTION_PERMISSION_ASSIGNMENTS_CREATED=NO`.

## Esquema

Se requiere una migración aditiva: columnas nullable de monitoreo en controles y observaciones en automonitoreo, más la tabla de capacidades. No se hizo backfill ni se inventaron datos históricos. El esquema de instalación limpia también incluye las mismas columnas. La transición es:

1. [`50_precheck_bloque6_solo_lectura.sql`](../../database/19_matrices_riesgos/transicion/50_precheck_bloque6_solo_lectura.sql)
2. [`51_ddl_bloque6.sql`](../../database/19_matrices_riesgos/transicion/51_ddl_bloque6.sql)
3. [`52_postcheck_bloque6_solo_lectura.sql`](../../database/19_matrices_riesgos/transicion/52_postcheck_bloque6_solo_lectura.sql)
4. [`53_rollback_bloque6.sql`](../../database/19_matrices_riesgos/transicion/53_rollback_bloque6.sql)

La migración no concede capacidades a usuarios ni cambia datos. Los prechecks/postchecks son read-only. Estos scripts no se ejecutaron en Oracle institucional.

## Pruebas y evidencia de esta intervención

Base de trabajo: `ea030a46bdfcd7e3256ba73a8b90f8f75a544be7`. Estado de cierre y SHA final se agregarán cuando estén disponibles. Verificaciones locales ejecutadas en el checkout/copia aislada de frontend:

- Backend Release build: PASS, 0 errores; 1054 warnings de analizadores existentes.
- Backend tests: `753/753`, 0 fallidos, 0 omitidos.
- Backend coverage: líneas 36.85%, ramas 40.21%.
- Frontend unit/coverage: `83/83` archivos, `829/829` pruebas. Cobertura: statements 62.39%, branches 55.92%, functions 58.49%, lines 63.37%.
- Frontend lint, build production y `npm audit`: PASS / 0 vulnerabilidades, en copia aislada con dependencias instaladas.
- E2E Chromium: `45/45` PASS, 0 fallidos, 0 flaky. Incluye el fixture con 2 señales, workflow `BORRADOR` frente a riesgo `ALTO`, tres tipos de control, seis evidencias sin mezcla, y round-trip stateful de las observaciones UI por GET/PUT/GET/reload.
- Matriz completa comprobada en 1280×900 y 390×844; capturas de los controles y observaciones de Bloque 6 conservan el modal dentro del viewport y no muestran overflow horizontal.
- SQL validator: PASS; 4 scripts presentes, pre/post read-only y paridad estática de instalación limpia.
- `tools/run_quality_gates.ps1` completó backend `753/753` y generó cobertura; el paso frontend no pudo arrancar en el checkout principal porque su `node_modules` quedó incompleto cuando `npm ci` no pudo reemplazar un `esbuild.exe` bloqueado por el `ng serve` preexistente. No se detuvo ese proceso. Las suites frontend y E2E se ejecutaron en copia aislada con dependencias instaladas.
- El SQL fue validado estáticamente, no aplicado. `ORACLE_CONNECTION_ATTEMPTED=NO`, `ORACLE_DML_EXECUTED=NO`, `ORACLE_DDL_EXECUTED=NO`.

La interfaz y los contratos están implementados; no se declara round-trip contra almacenamiento Oracle real ni autorización integrada contra una base de pruebas, porque la restricción de esta intervención impide Oracle institucional y el repositorio no provee aquí una instancia Oracle de prueba conectada. El cierre definitivo depende de ejecutar la migración en la infraestructura autorizada y de un Quality Gate remoto exitoso para el SHA final.

## Certificación remota y continuidad

- **Bloqueo de la primera intervención:** la falta inicial de permisos granulares y persistencia de observaciones/monitoreo se resolvió con infraestructura mínima; no se asignaron capacidades a roles ni usuarios productivos. La implementación deny-by-default queda lista para asignación institucional aprobada.
- **Mitigación de advisories:** tras el fallo de audit del run 1684 por advisories publicados en `@angular/router` y `dompurify`, se actualizaron los paquetes Angular alineados a `22.2.0` y se fijó el override transitivo de `dompurify` en `3.4.16`. No se usó `npm audit fix --force`; instalación reproducible y audit remoto reportaron 0 vulnerabilidades.
- **Prueba E2E intermitente:** una corrida local tuvo un timeout aislado en la prueba de preview de exportaciones; la prueba aislada pasó y una corrida completa posterior pasó 45/45. El run remoto final también pasó 45/45, sin flaky.
- **Quality Gate remoto exacto del código:** run `36760578575` (#1685), SHA `8ca9d3c9b49caa7bb6f117f5cd478682a5d99154`, `completed/success`. Conteos: backend 753/753, fallidos 0, omitidos 0; frontend 83 archivos/829 pruebas; E2E 45/45; audit 0. Cobertura backend 36.85% líneas / 40.21% ramas; frontend 63.19% statements / 57.77% branches / 59.41% functions / 63.95% lines.
- **Avisos no bloqueantes del gate:** continúan avisos de analizadores .NET existentes, presupuestos SCSS del inspector y Configuración de cálculo, dependencia CommonJS `exceljs` y aviso de deprecación Node 20 de actions. Los gates completaron correctamente.
- **Alcance de verificación de datos:** las pruebas API/E2E validan contratos y round-trip contra el repositorio/mocks stateful disponible; los scripts de migración pasaron validación estática. No hubo instancia de Oracle de prueba y no se afirma aplicación ni round-trip Oracle real. `ORACLE_CONNECTION_ATTEMPTED=NO`, `ORACLE_DML_EXECUTED=NO`, `ORACLE_DDL_EXECUTED=NO`.
- **Gobernanza:** implementación publicada en `desarrollo`; `MAIN_TOUCHED=NO`, `PRODUCTION_TOUCHED=NO`. Los archivos no rastreados preexistentes se preservaron y no se incluyeron en commits.
- **Pendiente exacto:** publicar esta actualización documental y obtener el Quality Gate `completed/success` correspondiente a su SHA final. La asignación productiva de permisos sigue bajo aprobación institucional; no se inventaron asignaciones.

Aclaración de continuidad: el Quality Gate de desarrollo certifica el código y sus contratos; la migración queda versionada y validada para aplicación posterior bajo el procedimiento institucional autorizado. No se afirma que el esquema se haya aplicado. La ausencia de acceso a Oracle de prueba no impide cerrar la implementación en desarrollo, pero una instalación real debe aplicar y verificar la migración antes de habilitar la función sobre esa base.

## Addendum — certificación en Oracle local no productivo (2026-09-30)

Se ejecutó una verificación en Oracle XE 11.2.0.2 efímero, aislado en Docker y publicado solamente en `127.0.0.1`. Se observó Oracle Database 11g Express Edition 11.2.0.2.0. Esto prueba compatibilidad con Oracle 11g, pero no afirma igualdad de parche o edición con el servicio institucional. El contenedor y sus credenciales fueron exclusivamente de prueba y no se versionaron.

En el esquema `RIESGO_LAVADO`, el modelo de matrices se preparó desde el artefacto pre-Bloque 6 recuperado de Git y se ejecutaron los prechecks, DDL y postchecks versionados en orden. Bloque 4: scripts 46–48 (`BLOCK4_PRECHECK=PASS`, DDL aplicado, `BLOCK4_POSTCHECK=PASS`). Bloque 6: scripts 50–52 (`BLOCK6_PRECHECK=PASS`, `BLOCK6_COLUMNS_ALREADY_PRESENT=NO`, `BLOCK6_POSTCHECK=PASS`). Una consulta de metadata en sesión nueva confirmó `PLA_RECURSOS`, las cuatro columnas de Bloque 6, `RL_USUARIO_CAPACIDADES`, su índice y constraints habilitadas. No se ejecutó rollback.

Se agregó la prueba opt-in `Bloques4y6_ColumnasNuevasPersistenYSeProyectanDesdeOracle`, aprobada `1/1` con `RL_ORACLE_INTEGRATION_REQUIRED=true` y conexión temporal a loopback. Escribe y relee mediante conexiones nuevas los repositorios reales de planes, controles, alertas, evidencias, automonitoreo, capacidades y observaciones; verifica que los campos monitoreados no sobrescriben el estado/efectividad base y limpia sus fixtures. La suite backend local pasó `758/758` (0 fallidos, 0 omitidos). La suite Playwright del proyecto conserva escenarios HTTP stateful; no se presenta como E2E de navegador conectado a Oracle.

La ejecución reprodujo y corrigió dos incompatibilidades del esquema de prueba: `01_create_tables.sql` intentaba crear un índice duplicado para `USR_EMAIL`, ya indexado por su constraint `UNIQUE`; y la migration 51 recreaba `RL_USUARIO_CAPACIDADES`/su índice aunque la instalación general ya los define. El DDL ahora valida y reutiliza la tabla compartida. El rollback conserva esa tabla e índice y retira sólo las columnas/constraint agregadas por Bloque 6. Se añadieron pruebas contractuales y se actualizó el validador SQL.

El flujo completo `00_EJECUCION_PRIMERA_VEZ.sql` no quedó certificado: después de corregir el índice, el seed 02 reportó `ORA-00904: SFS_MAX_INTENTOS` en `RL_CONFIG_SISTEMA`. Para esta certificación se ejecutó `01` en schema recién creado, luego el rebuild manual del modelo de 17 tablas y las transiciones requeridas. El seed no se modificó; el fallo queda como hallazgo separado.

`ORACLE_CONNECTION_ATTEMPTED=YES` sólo hacia Oracle XE local. `ORACLE_DDL_EXECUTED=YES` y `ORACLE_DML_EXECUTED=YES` sólo en el schema descartable para migraciones/fixtures. Producción no fue consultada ni modificada (`PRODUCTION_TOUCHED=NO`); no se crearon asignaciones productivas de capacidades. El rollback 53 se revisó estáticamente, no se ejecutó. SHA base: `9424ea7293c110fd7cec27670f6a9aaa593767fc`; SHA final y Quality Gate se registrarán en el handoff final.

## Certificacion posterior en Oracle desechable (2026-09-30)

Esta nota actualiza las limitaciones de evidencia anteriores para esquema y round-trip. Se aprovisionó Oracle XE 11.2.0.2 efímero en Docker, con listener ligado a `127.0.0.1` y esquema de prueba `RIESGO_LAVADO`. No se usó ni consultó la conexión productiva heredada de `appsettings.json`.

En una reconstrucción pre-Bloque 6 del modelo se ejecutaron en orden los prechecks, DDL y postchecks reales de Bloque 4 (transiciones 46-48) y Bloque 6 (50-52). Ambos pares de pre/postchecks pasaron; metadata Oracle consultada en una sesión nueva confirmó `PLA_RECURSOS`, las columnas de monitoreo/observaciones, `RL_USUARIO_CAPACIDADES`, índice y constraints. El rollback 53 también se ejecutó en el schema desechable: retiró solo las extensiones de Bloque 6 y preservó la tabla/índice compartidos y las tablas históricas. Se volvieron a aplicar 50-52 y se verificó el esquema final migrado.

La prueba opt-in `Bloques4y6_ColumnasNuevasPersistenYSeProyectanDesdeOracle` pasó `1/1` contra Oracle real y repositorios reales. Incluyó tres tipos de control, dos evidencias por tipo (seis en total), dos alertas en la evaluación objetivo y otra alerta en una evaluación distinta, los campos nuevos de plan, estado de riesgo, observaciones y permisos capability-based. Se comprobó aislamiento de alertas entre evaluaciones, ausencia de mezcla de evidencias, conservación de `CON_ESTADO`/`ECO_EFECTIVIDAD`, denegación con cero capacidades, permisos independientes Área/UGR, persistencia separada de cada observación, lectura desde conexiones nuevas y limpieza de fixtures.

La instancia fue Oracle Database 11g XE 11.2.0.2.0. Es evidencia de ejecución compatible con Oracle 11g; no demuestra igualdad de parche/edición con el Oracle institucional. No se ejecutó E2E de navegador conectado a Oracle: Playwright del repositorio usa mocks HTTP. El resultado verificable es integración real de repositorios contra Oracle, no E2E HTTP completo.

Resultados locales finales: build backend Release PASS, 0 advertencias/errores; backend `758/758`, 0 fallidos/omitidos; cobertura backend 36.85% líneas y 40.21% ramas. Frontend lint/build PASS; unit `83/83` archivos y `829/829` pruebas; cobertura 63.18% statements, 57.80% branches, 59.36% functions y 63.93% lines. E2E `45/45` PASS en un worker. `npm audit` reportó cero vulnerabilidades. El build frontend conserva dos advertencias no bloqueantes: budget SCSS del inspector y CommonJS `exceljs`. Los validadores SQL, estructura y enlaces pasaron. Una ejecución paralela anterior tuvo un timeout transitorio; la suite serial final pasó completa.

El bootstrap maestro `00_EJECUCION_PRIMERA_VEZ.sql` sigue teniendo un hallazgo separado: después de completar `01_create_tables.sql`, el seed 02 falla en `SFS_MAX_INTENTOS` sobre `RL_CONFIG_SISTEMA`. Para la certificación se usó 01, el modelo de matrices anterior a Bloque 6 recuperado de Git y las transiciones versionadas. El seed no se cambió.

Todo DDL/DML ejecutado fue únicamente en el contenedor/schema local desechable. `PRODUCTION_TOUCHED=NO`, `MAIN_TOUCHED=NO`; no se crearon permisos productivos. La configuración `Development` que heredaba el target productivo existente no se usó; se recomienda una protección de inicio contra ese riesgo como trabajo separado. El contenedor, password temporal, logs y bootstrap están fuera del repositorio y se eliminarán al concluir.

El cambio de certificación fue publicado en `desarrollo` como `f51b41f0f358e9f291ca31cad627b45c5a0dc338` (`fix(matrices): certify schema transitions against Oracle XE`). Quality Gate remoto `36777987531` (#1687) terminó `completed/success` para ese SHA. Evidencia remota: backend 758/758 (0 fallidos/omitidos), frontend 83 archivos/829 pruebas, E2E 45/45/0 flaky, audit 0; cobertura backend 36.85% líneas/40.21% ramas y frontend 63.19%/57.77%/59.41%/63.95% (sentencias/ramas/funciones/líneas). Validadores y build de contenedores pasaron. La ejecución de CI informa warnings de analizadores preexistentes y deprecación Node 20 en actions; no bloquearon el gate.

## Addendum — Proyección canónica backend 01–82 (2026-10-13)

Se agregó el endpoint de lectura GET /api/matrices-riesgos/evaluaciones/{evaluationId}/proyeccion-institucional, con servicio, DTOs y mapper que produce 82 posiciones ordenadas y valida unicidad/ordinales. La fuente de labels y metadatos es matriz_riesgos_82_campos_manifest.json; el ordinal F01 se deriva de un recurso generado contra la matriz oficial, sin inferirlo por nombre o texto. El mapper consume cálculos backend ya persistidos, controles y las proyecciones existentes de planes, actividades y monitoreo. Las pruebas unitarias cubren orden/cantidad, campos de identidad, ausencia de controles, F33 formula blank, repetidos y respuesta HTTP 404/éxito.

**No se declara completo ni certificado el gate 82/82.** La prueba estructural confirma 82 posiciones, pero la integración completa no se ejecutó. El manifest usa CON_ORDEN, PLA_ORDEN y ACT_ORDEN, que no están en el DDL/modelos versionados; también hay cardinalidad no resuelta para F46/F47/F49, falta EVI_FECHA_CREACION en DTO de evidencia y no existe regla F01 para códigos fuera del workbook. El servicio compone cinco fuentes por conexiones independientes, así que no acredita snapshot consistente. No se realizó DDL ni se inventó un orden alternativo como regla institucional.

Verificación de esta intervención: 9/9 pruebas focalizadas, build Release, backend 945/945, contrato 82/82, catálogo 14/91 con drift 0, validadores de estructura/DB/UTF-8 y hashes de artefactos PASS. Quality Gates local completó backend y se detuvo porque falta el builder `@angular/build:unit-test` en las dependencias compartidas. Oracle XE no se ejecutó por no contar con instancia/conexión local aislada certificada. Producción no se consultó ni modificó; DML=0, DDL=0, apply=NO. Estado BLOCK6_STATUS=BLOCKED_DATA_MODEL_INCONSISTENCY; BLOCK7_STATUS=NOT_STARTED.

Artefactos fuera de Git: %USERPROFILE%\Documents\RIESGO_LAVADO\BLOCK6_BACKEND_PROJECTION\20261013_102047_431.

Quality Gates remoto: run 38430600015, commit 133b6a4621a76561b41397d93d036fe11374c0a9, completed/success. La conclusión CI valida el SHA publicado, no remueve los bloqueos de datos/modelo anteriores.

## Addendum 6B — resolución del modelo y lectura consistente (2026-10-13)

La intervención 6B corrige la proyección previa contra el DDL versionado. Las ordenaciones usan únicamente las identidades persistidas: controles `CON_ID ASC`, planes `PLA_ID ASC` y actividades `PLA_ID ASC, ACT_ID ASC`. No se añadieron columnas ni se modificó el esquema. El validador comprueba que el manifest no vuelva a ordenar por columnas inexistentes y conserva los ordinales de contrato 01–82.

Los campos F40, F44–F49 se proyectan por plan, usando `PLAN_ORDINAL_INDEX` compartido. La API entrega objetos por plan con valor y estado, preserva un elemento vacío como `LEGIT_BLANK` y no cambia de posición los datos de otros planes. F41/F43 siguen siendo contadores; F42 conserva la numeración jerárquica según el mismo orden canónico.

En la implementación histórica, `InstitutionalProjectionService` usaba `InstitutionalProjectionReadRepository` para lecturas agrupadas y de solo lectura. Esa proyección fija fue retirada antes del runtime dinámico actual (commit `37aa01a0`, documentado en el expediente P14-R3); el nombre del servicio se conserva aquí únicamente para explicar la evidencia histórica. No debe usarse como guía de las rutas productivas vigentes.

F01 conserva el mapa histórico completo del workbook (59 códigos y ordinales 1–59). Para códigos nuevos, el read model carga todos los riesgos, incluidos inactivos, y calcula `59 + rango ascendente por RIE_ID` entre los códigos fuera del mapa. La inspección del repositorio no encontró hard-delete de riesgos; la baja es lógica por `RIE_ACTIVO`.

### Verificación local fresca

- `dotnet build RIESGO_LAVADO.sln --configuration Release --no-restore`: PASS, 0 errores (warnings de analizadores existentes).
- `dotnet test backend/RL.API.Tests/RL.API.Tests.csproj --configuration Release --no-build --no-restore`: 949/949, 0 fallos/omitidos.
- Pruebas focalizadas de mapper, endpoint/contrato: 30/30.
- `node tools/validate_contract_82_fields.js`: 82/82; cardinalidad por plan y orden de esquema PASS.
- `node tools/validate_matrices_catalogs.js`: 14 catálogos / 91 elementos, drift 0.
- Validadores de base de datos, estructura del repositorio, encoding UTF-8 y enlaces documentales: PASS.
- No se pudo ejecutar localmente el test Oracle aislado porque Docker XE disponible está ligado a un esquema local existente; no se reutilizó ni alteró ese esquema. El workflow `Quality Gates` incorpora un contenedor Oracle XE desechable y ejecuta por separado `InstitutionalProjectionOracleIntegrationTests` con un esquema de fixture aislado. El resultado de CI aún es pendiente en este handoff; no se debe declarar `ORACLE_INTEGRATION=PASS` hasta recibirlo.

La prueba de integración arranca Kestrel en loopback, llama el GET real, lee por el nuevo repositorio Oracle, serializa/deserializa los 82 campos y comprueba cardinalidad por plan, un blank alineado y orden de evidencias. El host de prueba usa un esquema de autenticación sintético con los claims del módulo, y atraviesa los filtros de autorización del endpoint; no carga ni debilita el middleware de autenticación de producción.

No se consultó ni modificó producción. DML/DDL productivos=0, apply=NO. Esquema requerido=NO. Bloque 7 permanece NOT_STARTED. El estado del bloque se mantendrá pendiente hasta certificar la ejecución Oracle del CI y el SHA final publicado.

La ejecución local de `tools/run_quality_gates.ps1` completó backend y cobertura (`949/949`), pero falló al iniciar Angular porque el `node_modules` compartido no contiene `@angular/build:unit-test`. No se ejecutó `npm install` ni se modificó esa dependencia compartida; el job CI remoto valida el frontend y la suite Oracle aislada.

La primera ejecucion del test Oracle (`38439038061`) alcanzo el servidor XE, pero fallo al abrir la sesion por incompatibilidad de region horaria entre ODP.NET 23.4 y Oracle 11g (`ORA-01882`), antes de cualquier SQL del fixture. El read repository y las conexiones del test configuran `UseHourOffsetForUnsupportedTimezone` antes de abrir; los retries ahora se reservan para codigos de indisponibilidad transitoria. El cambio compila y la suite focal pasa localmente; la siguiente ejecucion CI es necesaria para certificar la integracion Oracle.

La segunda ejecucion de integracion (`38440246626`) no llego a ejecutar SQL de fixture: despues de activar el fallback del provider, ODP.NET termino con `ORA-50000` durante el establecimiento de sesion. El host Linux usa `Etc/UTC`, no disponible en el tzfile del XE 11g. El job de test fija ahora `TZ=UTC`; esta region es compatible con la instancia XE. Se mantiene pendiente la prueba CI posterior.

La tercera prueba Oracle (`38440832394`) ya conecto al XE con la region `UTC`, pero el fixture fallo en su primera insercion por el nombre reservado `:date` (`ORA-01745`). Se renombraron los binds a nombres explicitos no reservados (`:fixtureDate`, `:startDate`, `:finishDate`). La prueba contra el endpoint completo permanece pendiente de la siguiente ejecucion CI.

La cuarta ejecucion (`38441561480`) conecto a Oracle XE; el seed inicial fallo con `ORA-12899` porque el fixture guardaba el nivel residual de 23 caracteres en `PROY_NIVEL_RESIDUAL VARCHAR2(20)`. Se corrigio el dato del fixture a codigos almacenables `BAJO` y `NO SIGNIFICATIVO`, y se agregaron aserciones para asegurar que F13/F38 de la API mantienen las etiquetas completas tomadas del JSON de calculos. La correccion no cambia DDL ni datos productivos. Compilacion/prueba local opt-in 1/1; la ruta Oracle real sigue pendiente del siguiente CI.

La integracion Oracle (`38442658847`) tambien detecto que XE 11g permitio observar en una segunda sentencia un cambio concurrente confirmado pese a `SET TRANSACTION READ ONLY`. La prueba de snapshot fallo con valores mezclados. La frontera de lectura ahora inicia transaccion `SERIALIZABLE` para obtener consistencia entre sentencias; el repositorio solo emite SELECT y usa ROLLBACK. El siguiente CI debe validar el caso concurrente real antes del cierre.

La repeticion `38443154383` mostro que emitir el comando SQL `SET TRANSACTION ISOLATION LEVEL SERIALIZABLE` sin objeto de transaccion asociado seguia leyendo el dato concurrente. La implementacion usa ahora un objeto `OracleTransaction` explicito en nivel `Serializable` y enlaza las nueve consultas a el. El test usa dos transacciones/ conexiones independientes para caracterizarlo. Build y suite local backend PASS; la validacion real depende del siguiente CI XE.

La ejecucion `38443834113` ya paso la prueba de snapshot concurrente en Oracle; el fallo restante fue una etiqueta incorrecta del fixture de calculos (F38 para VRR=1). Se ajusto el expected sintetico a `Riesgo no significativo`. No cambia reglas ni calculadora productiva.

## Cierre verificado 6B

El run `38444275104` termino `completed/success` para el codigo `4c1d30a42bf2f3f6f94b8fa9ebc2d27e55aea769`. Quality Gates incluye una prueba de integracion HTTP real contra Oracle XE desechable. Verifico respuesta 200, 82 campos en orden, cardinalidad/alineacion por plan, evidencia en orden fecha/EVI_ID y snapshot serializable estable ante escritura concurrente en otra sesion. La frontera de lectura tiene nueve consultas parametrizadas por conjuntos, una conexion y una transaccion explicita `Serializable`; solo SELECT y ROLLBACK.

Build Release local sin errores, backend 949/949, contrato 82/82, catalogo 14/91 con drift 0. CI valido frontend, quality gates y ambos contenedores. Los artefactos/hash se encuentran fuera de Git en `%USERPROFILE%\Documents\RIESGO_LAVADO\BLOCK6_BACKEND_PROJECTION\20261013_111324_855`. No se accedio a produccion ni se ejecuto DML/DDL/apply. No se requiere cambio de esquema. Estado: `BLOCK6_STATUS=CLOSED`, `BLOCK7_STATUS=NOT_STARTED`.
