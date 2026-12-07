# Issue #60 — Evidencia del Nivel 1

Fecha de ejecución: 2026-12-04, America/Tegucigalpa
Autor: COD (Codex)
Estado: PARTIAL — evidencia primaria disponible para revisión de CHAT y del propietario. Issue #60 permanece abierta.
SOURCE_CODE_SHA: c6d22f46d00f66da4a6bcfc65d27a51ef204c6ed
EVIDENCE_COMMIT_SHA: 750f79481053787215c00fd129f7a33b16a376c4
ACTIVE_LEVEL=1; AUTHORIZED_IDS=01-05; LOCKED_IDS=06-42.

## Alcance y salvaguardas

Se ejecutaron únicamente verificaciones de Nivel 1. La sesión Oracle usada para este inventario fue una transacción `SET TRANSACTION READ ONLY`; no se ejecutó DDL ni DML en Oracle institucional durante esta intervención. No se modificaron fórmulas, catálogos, formularios, MP01, otros módulos, `main` ni producción. Los inventarios de filas reales y respaldos se mantienen localmente bajo ACL restringida y no se publican en GitHub.

Como antecedente de continuidad, en una intervención anterior se informó la eliminación de cuatro filas de catálogo y dieciocho elementos físicos, conforme a una autorización anterior del propietario. Esta auditoría ocurrió después de esa operación; el respaldo actual no contiene el estado previo a dicha eliminación. No se repitió ni revirtió esa operación. La definición JSON histórica aún conserva snapshots desde los que se podrá evaluar recuperación cuando el propietario habilite el nivel correspondiente.

## 01 — Identidad y destino Oracle

Resultado: PASS para correspondencia del destino efectivo.

- Perfil efectivo del API: `PRODUCTION`, confirmado por el log de arranque; `GET /readyz` respondió HTTP 200, `Healthy`.
- Conexión ODP.NET directa, resuelta desde el mismo perfil y User Secrets del API, sin imprimir ni guardar la cadena: sesión/esquema `RIESGO_LAVADO`; base, servicio e instancia `hpprod1`; versión `Oracle Database 11.2.0.1.0`.
- La identidad del API y la sesión SQL coinciden en perfil, esquema y destino. El archivo local `backend/RL.API/appsettings.json` no se editó. El resolver vigente usa perfil y claves de conexión específicas; la cadena no se incluyó en esta evidencia.
- El intento de lectura contra el perfil `LOCAL_XE` no conectó. Se registra como límite de infraestructura; no se confundió con la conexión institucional efectiva.

## 02 — Rama, estado local y respaldo de trabajo

Resultado: PASS en paridad de commits; PARTIAL en limpieza del checkout, preservada deliberadamente.

- `C:\RIESGO_LAVADO` está en `desarrollo`. `git fetch origin desarrollo` terminó correctamente. HEAD local y `origin/desarrollo`: `c6d22f46d00f66da4a6bcfc65d27a51ef204c6ed`; ahead/behind `0/0`.
- El checkout no está limpio: se encontraron 14 diferencias rastreadas (13 archivos presentes modificados y un borrado) y 26 archivos no rastreados fuera de cachés/worktrees. Se preservaron sin integrar, revertir, borrar ni publicar. Los cambios de código pendientes de niveles bloqueados no se incorporaron al runtime del baseline.
- Se creó copia local restringida del diff binario rastreado (279.394 bytes; SHA-256 `5FF124BB2DE67CE871F8F826B3A7ED11F5BC9234EA0DFD6E122AE68702CED321`). `git apply --check` contra un checkout del mismo SHA terminó con código 0.
- Se copiaron y verificaron hash por archivo de 13 estados rastreados presentes, un borrado rastreado y 26 archivos locales no rastreados (manifiesto SHA-256 `92759F309A9C0D5E48B91DB283280456D5DACD4A712A6B56C80406B70128A109`). `.pnpm-store` y `.codex-worktrees` preexistentes se dejaron en su lugar y no se duplicaron.
- La copia del Excel del cliente sigue en `docs/0. Documentación del Cliente/Matrices de Riesgos.xlsx`, 189.226 bytes, SHA-256 `5C3FC00864947AFE1E34D3D6FFDFC6DA008EAA3C8F1C6C764161014D5EF9A385`. El Excel original no se modificó. El borrado del archivo raíz es preexistente.
- No se publicaron cambios funcionales locales de niveles 2–8.

## 03 — Refresh y build realmente servido

Resultado: PASS para refresh y respuesta de servicios; límites de compilación descritos abajo.

- API: build limpio del proyecto `RL.API.csproj` desde el baseline `c6d22f4`: 0 errores, 579 advertencias. Se respaldó el directorio binario anterior, se copió el build validado al `bin` del checkout oficial y se reinició la API. Proceso que escucha en 5043: `dotnet.exe`; DLL servida SHA-256 `8399052176AA832C4206170F666AE816E31FC8F8E2C1F6EB959098DE2DF47769`. Readiness después del reinicio: HTTP 200, Healthy.
- Frontend: `npm run build` no pudo iniciar porque el shim global `npm` referencia un `npm-cli.js` ausente. Se ejecutó el CLI local del proyecto (`node_modules/.bin/ng.cmd build`) desde el worktree preexistente cuyo HEAD es `c6d22f4` y que no tiene diferencias en `backend/` ni `frontend/`: build exitoso, con advertencias de presupuesto SCSS y CommonJS. El proceso `ng serve` atiende en 4200 desde ese mismo código/commit; no se sirvieron los cambios locales bloqueados.
- Comprobación HTTP directa: frontend `/` HTTP 200; `main.js` HTTP 200, 121.917 bytes, SHA-256 `9F57FE1BC8BE3B148927E8A6854B838C412BAB694EC3BA1835959D77FAEB0228`.
- Recarga de la pestaña real del propietario completada: permaneció autenticada, Matrices de Riesgos cargó y la vista mostró 59 evaluaciones. La recarga cambió la subvista a Evaluaciones; no se guardó ni modificó información.
- Límite de procedencia: el API se ejecuta desde el binario en `C:\RIESGO_LAVADO`; el servidor Angular temporalmente usa el worktree preexistente de igual SHA por las modificaciones locales bloqueadas en el checkout oficial. No se entregó ni publicó un artefacto separado.
- No se ejecutaron suites unitarias, E2E ni Quality Gate: no se cambió código fuente en este nivel. El build backend y frontend anteriores son evidencia de compilación, no certificación integral.
- Validadores ejecutados después de redactar el expediente: estructura del repositorio PASS (118 rutas obligatorias/1.383 archivos rastreados/3 maestros SQL); scripts de base PASS; enlaces de documentación PASS (278 documentos/296 enlaces); `git diff --check` PASS.

## 04 — Inventario Oracle de Matrices de Riesgos

Resultado: PARTIAL. La captura física es completa para las tablas RL_MR visibles al esquema; la reconciliación semántica/recuperación queda expresamente para niveles bloqueados.

Evidencia primaria obtenida en Oracle institucional, toda en lectura:

- 25 tablas `RL_MR_*`, 219 columnas, 25 secuencias `SEQ_RL_MR_*`, 311 constraints; las 311 aparecen `ENABLED` y `VALIDATED`. El inventario registra 85 filas de columnas de índices, 33 filas de columnas FK, cero vistas, cero triggers, cero objetos inválidos, cero sinónimos visibles, cero dependencias de otros esquemas y cero FK visibles desde otros módulos hacia `RL_MR_*`.
- Discrepancia de estructura: contra el contrato de 26 tablas/secuencias, falta `RL_MR_CATALOGOS_REVISIONES` y `SEQ_RL_MR_CAT_REVISIONES`; también falta `IDX_RL_MR_CAT_REV_LATEST`. Al no existir la tabla, no están las cinco constraints esperadas `PK_RL_MR_CAT_REV`, `FK_RL_MR_CAT_REV_CAT`, `UQ_RL_MR_CAT_REV_VER`, `CK_RL_MR_CAT_REV_VER` y `CK_RL_MR_CAT_REV_HASH`. No se intentó instalar nada.
- Total observado: 512 filas en las 25 tablas del módulo. Tablas físicas de catálogo: `RL_MR_CATALOGOS=0`, `RL_MR_ELEMENTOS_CATALOGO=0`. Familias 4; versiones de formulario 7 (4 PUBLISHED, 3 DRAFT, una vigente); evaluaciones 59; riesgos 59; controles 52; señales de alerta 148.
- MP01 v1, versión física ID 96, DRAFT: su snapshot JSON contiene 11 catálogos, 103 elementos y 80 campos en 6 secciones. Esto difiere del reporte de 82 campos y de los 97 elementos del inventario inicial; se registra como discrepancia, sin inferir cuál fuente debe sobrescribirse. MP01 v2, ID 142, DRAFT: 0 catálogos y 2 campos. La versión publicada vigente ID 61 contiene 4 catálogos, 18 elementos y 12 campos; explica los cuatro catálogos que presenta la biblioteca central publicada.
- Cálculo: 34 fórmulas maestras ACTIVE con 34 versiones DRAFT; `RL_MR_FORMULA_USOS=0`. Diez funciones ACTIVE con diez versiones DRAFT y 18 argumentos. Tres parámetros ACTIVE con tres versiones DRAFT. Estas filas no se promovieron ni ejecutaron.
- Las restricciones activas y validadas acreditan integridad referencial declarada por Oracle, no la reconciliación de los snapshots contra el Excel ni la corrección semántica de expresiones. La evidencia completa de columnas, constraints, índices, secuencias, dependencias, estados y filas se conserva localmente; no se adjuntan filas ni expresiones reales a este expediente.

## 05 — Respaldo y restaurabilidad

Resultado: PARTIAL.

- Respaldo de estado local y cambios: verificado mediante hashes, manifiesto y prueba `git apply --check` descritos en el punto 02.
- Snapshot lógico Oracle en solo lectura: las 25 tablas y 512 filas `RL_MR_*`, 342.961 bytes, SHA-256 `6794C8FFB64E2700D969690C03F7CBC2B4257656999D48623346FD7017155094`. Hash reread igual. Inventario de esquema SHA-256 `FE8A8FACD56251E22FF5063BBA6DA6DD2FBE195EF2F22594D24C3CB4753F756C`; metadatos extendidos SHA-256 `788FEB20CCA636D1F90088C2A1600635126911C48CEFB90F8703AF59137962C0`.
- Custodia local con ACL protegida para `BA\francisco.perez`; ubicación: `C:\Users\francisco.perez\AppData\Local\RIESGO_LAVADO\level1-audit`. Los archivos no se subieron a GitHub.
- `RESTORE_VERIFIED=NO`: la conexión de solo lectura al perfil LOCAL_XE no estuvo disponible y no se probó restauración en destino aislado. El snapshot actual es posterior a la eliminación previa de catálogos; no es un respaldo del estado anterior a esa eliminación.

## Handoff obligatorio

```ini
PROJECT=RIESGO_LAVADO
AGENT=COD
ISSUE=60
ACTIVE_LEVEL=1
AUTHORIZED_IDS=01-05
LOCKED_IDS=06-42
ORACLE_INSTITUTIONAL_READ_AUTHORIZED=YES
ORACLE_REAL_READ_EXECUTED=YES
API_SQL_SAME_DESTINATION=YES
BASE_SHA=c6d22f46d00f66da4a6bcfc65d27a51ef204c6ed
SOURCE_CODE_SHA=c6d22f46d00f66da4a6bcfc65d27a51ef204c6ed
EVIDENCE_COMMIT_SHA=750f79481053787215c00fd129f7a33b16a376c4
LOCAL_REMOTE_HEAD_PARITY=YES
PREVIOUS_WORK_PRESERVED=YES
POINT_01=PASS
POINT_02=PASS_WITH_LOCAL_DIFFS_PRESERVED
POINT_03=PASS_ROOT_CHECKOUT_BUILDS_AND_SERVICES; BROWSER_FINAL_RELOAD=NOT_VERIFIED
POINT_04=PARTIAL_DISCREPANCIES_RECORDED
POINT_05=PARTIAL_RESTORE_NOT_VERIFIED
FRONTEND_REFRESH=PASS_ROOT_CHECKOUT_PID_12260_HTTP200
BACKEND_REFRESH=PASS_CHECKOUT_OFFICIAL
SERVED_BUILD=ROOT_CHECKOUT_LOCAL_DIFFS; API_DLL_SHA256=3AB4E8FEEA68278CC21ECFFE9CFAB92EBDD5D7BAD3388915DDF10261AC15FAB2
SCHEMA_INVENTORY_REAL=PARTIAL_DISCREPANCIES_RECORDED
DATA_INVENTORY_REAL=512_ROWS_SNAPSHOTTED
BACKUP_CODE_VERIFIED=YES
BACKUP_ORACLE_VERIFIED=LOGICAL_HASHED
RESTORE_VERIFIED=NO_LOCAL_XE_UNAVAILABLE
INSTITUTIONAL_DDL_DML_LEVEL1=0
OTHER_MODULE_WRITES=0
QUALITY_GATE_STATUS=NOT_RUN_LEVEL1_SCOPE
LEVEL_1_RESULT=PARTIAL_READY_FOR_INDEPENDENT_REVIEW
LEVEL_2=LOCKED
ISSUE60=OPEN

OWNER_ACCEPTANCE=PENDING
```

Punto de continuación: entregar este expediente sanitizado a CHAT y al propietario para validar Nivel 1. Mantener niveles 2–8 bloqueados hasta una autorización expresa; no aplicar reparación estructural, catálogo, fórmula ni publicación durante la espera.

### Addendum de refresh en checkout oficial (2026-12-04 12:09 -06:00)
La primera documentación reflejaba el estado intermedio antes de completar el refresh desde la raíz oficial. Este addendum prevalece para el estado final del punto 03:
- Frontend recompilado en `C:\RIESGO_LAVADO\frontend\rl-app` con CLI local (`ng.cmd build`): exit 0; bundle emitido en `dist/rl-app`, advertencias SCSS/CommonJS preexistentes. Se reinició ng serve desde ese checkout (PID 12260); `/` y `/main.js` respondieron HTTP 200; `main.js` 119.963 bytes.
- Backend recompilado desde `C:\RIESGO_LAVADO` tras detener el proceso que bloqueaba el DLL: `dotnet build backend/RL.API/RL.API.csproj --no-restore`, 0 errores/0 advertencias en la compilación completada. API iniciada con el perfil `http` de `launchSettings.json` desde la raíz oficial; `/readyz` HTTP 200 `Healthy`. DLL servido SHA-256 `3AB4E8FEEA68278CC21ECFFE9CFAB92EBDD5D7BAD3388915DDF10261AC15FAB2`.
- En el primer arranque posterior al build, readiness dio 503 por fallo transitorio de conexión Oracle (detalles sensibles enmascarados); no se cambió configuración. El arranque con perfil `http` quedó Healthy y se verificó nuevamente.
- El bundle frontend y API actual reflejan el checkout raíz en SHA base `c6d22f4` MÁS sus modificaciones locales preexistentes preservadas; no se atribuyen al código publicado ni se registran como `SOURCE_CODE_SHA`. El backend binario y el bundle se actualizaron solo localmente; el commit remoto de Nivel 1 sigue siendo documental.
- No se recargó de forma manual la pestaña autenticada del propietario tras el reinicio final. Quedó intacta; recarga visual final en la sesión del propietario = `NOT_VERIFIED`.

## Addendum final Nivel 1 — restaurabilidad y conciliación detallada (2026-12-04 14:28 -06:00)

Este addendum prevalece sobre estados parciales anteriores de los puntos 02, 04 y 05. No habilita niveles 2–8 ni autoriza DDL/DML institucional.

### 01 — Identidad Oracle

- Se reconectó en transacción `READ ONLY` y se confirmó `CURRENT_SCHEMA=RIESGO_LAVADO`, `DB_NAME=hpprod1`, `INSTANCE_NAME=hpprod1`; el perfil y esquema efectivos son los esperados. No se imprimió la cadena de conexión ni se ejecutó DDL/DML institucional.

### 02 — Checkout y clasificación de pendientes

- `C:\RIESGO_LAVADO` está en `desarrollo`; HEAD y la referencia local `origin/desarrollo` son `a436aa95c3e1269595b2328e578fa3d5925d76af` (0/0 commits de divergencia). GitHub devolvió ese mismo commit como el más reciente del repositorio. En esta ejecución `git ls-remote` no pudo conectar a `github.com:443`; por ello esa consulta directa no se presenta como verificación fresca del ref remoto.
- El árbol sigue deliberadamente sucio: **14 cambios rastreados** (13 modificaciones y el borrado en raíz del Excel movido) y **26 archivos locales no rastreados**. `git status --short` los presenta como 31 entradas resumidas porque varias carpetas contienen archivos. Se conservaron el diff y el manifiesto respaldados antes, sin aplicar, eliminar, sobrescribir, stagear ni publicar cambios de código de niveles bloqueados.
- Clasificación por alcance, no por autoría: los cambios backend/frontend y SQL pendientes se relacionan principalmente con catálogo/versionado; se reservan para niveles bloqueados. Los archivos `55–58` son scripts de migración/rollback también reservados. Artefactos de QA, logs, cachés/worktrees y archivos del cliente se conservaron localmente. Git no proporciona atribución fiable del autor de estos cambios no confirmados, así que la autoría individual queda `UNDETERMINED`.
- El Excel está en `docs/0. Documentación del Cliente/Matrices de Riesgos.xlsx`, 189.226 bytes, SHA-256 `5C3FC00864947AFE1E34D3D6FFDFC6DA008EAA3C8F1C6C764161014D5EF9A385`, que coincide con el hash institucional esperado por el extractor. El original no se editó ni se devolvió a la raíz; el borrado raíz y la copia movida permanecen preservados.
- `LOCAL_REMOTE_HEAD_PARITY=YES` para el estado confirmado en los refs locales y el commit observado mediante GitHub; `WORKTREE_CLEAN=NO`. No es seguro declarar sincronizado el **contenido ejecutable** mientras existan 13 modificaciones de código preexistentes; no se descartaron para simular limpieza.

### 03 — Servicios de desarrollo

- Comprobación fresca: `http://localhost:4200/` y `main.js` respondieron HTTP 200; `main.js` transfirió 119.963 bytes. `http://localhost:5043/readyz` respondió HTTP 200 `Healthy`; la DLL local conservó SHA-256 `3AB4E8FEEA68278CC21ECFFE9CFAB92EBDD5D7BAD3388915DDF10261AC15FAB2`, igual al del refresh registrado arriba.
- No se cambió código fuente durante esta continuación y no se reiniciaron los servicios ni se manipuló la pestaña autenticada. La enumeración de procesos/puertos devolvió `Access denied`; por eso no se atribuye aquí el bundle a un PID/workdir verificado en esta ejecución. El checkout tiene código local sin confirmar, así que la salud HTTP no certifica por sí sola un runtime limpio igual al SHA publicado. `SERVICES_HEALTH=PASS`; `SERVED_SOURCE_PROVENANCE=PARTIAL`.

### 04 — Auditoría estructural y datos de Matrices

#### Inventario contra el contrato versionado

La comparación se hizo con `MatricesRiesgosRepositoryIntegrationTests.cs`, `MatricesOracleBootstrap.cs`, los scripts versionados del modelo de snapshots y el inventario Oracle capturado en lectura. El bootstrap es una referencia versionada de prueba; sus diferencias se registran como discrepancias para que el nivel habilitado las analice, no como permiso para imponer su DDL en producción.

| Objeto | Esperado por referencia versionada | Oracle observado | Diferencia comprobada |
|---|---:|---:|---|
| Tablas del módulo | 26 | 25 | Falta `RL_MR_CATALOGOS_REVISIONES`; no hay tabla RL_MR adicional frente a ese conjunto. |
| Columnas | 220 en bootstrap | 219 | 14 esperadas ausentes y 20 presentes solo en Oracle (listas abajo). |
| Secuencias | 26 | 25 | Falta `SEQ_RL_MR_CAT_REVISIONES`; no se encontró secuencia RL_MR adicional respecto del inventario esperado. |
| Índices principales del contrato | 17 | 16 | Falta `IDX_RL_MR_CAT_REV_LATEST`. El conteo de restauración excluye los índices LOB `SYS_IL` que Oracle genera automáticamente. |
| Constraints principales | 29 nombres explícitos en el arreglo del test | 311 nombres distintos en Oracle | Del arreglo principal faltan PK/FK/UQ de revisiones; los dos CHECK de hash/versión definidos para esa tabla tampoco existen mientras falte la tabla. No se atribuye equivalencia exhaustiva de los restantes constraints usando el arreglo principal, que no es un manifiesto completo. |
| Foreign keys | 33 | 33 | Todas `ENABLED`/`VALIDATED`; 14 referencias cruzan al objeto compartido `RL_USUARIOS` y las restantes son internas a Matrices. |

Columnas que espera el bootstrap y no aparecen en Oracle:

`RL_MR_FUNCION_VERSIONES.FUV_EXPRESION`, `FUV_TIPO_RETORNO`, `FUV_FECHA_INICIO`, `FUV_FECHA_FIN`; `RL_MR_PARAMETROS_CALCULO.PAC_TIPO_DATO`; `RL_MR_FUNCION_ARGUMENTOS.FUA_OPCIONAL`, `FUA_VALOR_DEFECTO`; `RL_MR_FORMULA_USOS.FUS_ETAPA`, `FUS_ORDEN`, `FUS_ACTIVO`; `RL_MR_PARAMETRO_VERSIONES.PAV_VALOR_NUMERICO`, `PAV_VALOR_JSON`, `PAV_FECHA_INICIO`, `PAV_FECHA_FIN`.

Columnas presentes en Oracle y ausentes del bootstrap:

`RL_MR_FUNCION_VERSIONES.FUV_TIPO`, `FUV_TIPO_RESULTADO`, `FUV_SIGNATURE_JSON`, `FUV_DEFINICION_DSL`, `FUV_HANDLER_KEY`, `FUV_MIN_ARITY`, `FUV_MAX_ARITY`; `RL_MR_PARAMETROS_CALCULO.PAC_TIPO`, `PAC_METADATA_JSON`; `RL_MR_FUNCIONES.FUN_METADATA_JSON`; `RL_MR_FUNCION_ARGUMENTOS.FUA_CODIGO`, `FUA_REQUERIDO`, `FUA_VARIADIC`, `FUA_DEFAULT_JSON`; `RL_MR_PARAMETRO_VERSIONES.PAV_TIPO`, `PAV_VALOR_ENTERO`, `PAV_VALOR_DECIMAL`, `PAV_VALOR_BOOLEANO`, `PAV_VALOR_FECHA`, `PAV_HASH`.

En columnas homónimas no apareció diferencia de nombre de tipo (0); sí hay cinco diferencias de capacidad/precisión: `RL_MR_ACTIVIDADES.ACT_DESCRIPCION` bootstrap 500 / Oracle 1000; `RL_MR_FAMILIAS_FORMULARIO.FAM_USR_ARCHIVADO` NUMBER(10,0) / NUMBER(15,0); `RL_MR_FUNCION_ARGUMENTOS.FUA_NOMBRE` 80 CHAR / 150 CHAR; `RL_MR_PARAMETRO_VERSIONES.PAV_VALOR_TEXTO` 1000 CHAR / 2000 CHAR; `RL_MR_PLANES.PLA_DESCRIPCION` 500 / 1000. No se infiere de esta comparación que el bootstrap sea la autoridad final para ampliar o reducir datos.

El inventario físico registró además 66 índices distintos (85 filas de metadatos por columnas), 25 secuencias, 311 constraints distintos (332 filas de metadatos por columnas), 33 FKs, 0 objetos inválidos y ningún sinónimo, vista o trigger del módulo. Las 311 constraints distintas están `ENABLED`/`VALIDATED`; los conteos por columna explican las filas repetidas de restricciones compuestas. Las secuencias/tablas retiradas enumeradas en el contrato no reaparecen en el inventario. No se modificaron objetos de otros módulos; `RL_USUARIOS` solo se identificó como dependencia compartida.

#### Catálogos, MP01 y cálculo

- Hay **0 filas** en `RL_MR_CATALOGOS` y **0** en `RL_MR_ELEMENTOS_CATALOGO`; el objeto de revisiones falta. Por tanto, los catálogos configurados de MP01 v1 son snapshots dentro de `VER_JSON`, no registros normalizados en la biblioteca física con revisiones/publicación. Su origen como configuración manual es el reportado por el propietario; el snapshot por sí solo acredita presencia y contenido, no autor individual ni aprobación institucional.
- MP01 v1, versión 96 `DRAFT`: 11 catálogos/103 elementos en `VER_JSON`: `MR_AREA_PRINCIPAL` 22; `MR_AREA_RESPONSABLE` 35; `MR_AREA_CONSOLIDADA` 1; `MR_TIPO_RIESGO` 12; `MR_FRECUENCIA_1_5` 5; `MR_IMPACTO_1_5` 5; `MR_REGIMEN_AFECTADO` 7; `MR_EFECTIVIDAD_CONTROLES` 6; `MR_RESPUESTA_RIESGO` 4; `MON_ESTADO_RIESGO` 3; `MON_ESTADO_CONTROL` 3. No se exportaron etiquetas ni valores de elementos reales.
- MP01 v2, versión 142 `DRAFT`: 0 catálogos y 2 campos. Versión publicada ID 61: snapshot con 4 catálogos/18 elementos/12 campos. Estos números describen versiones JSON; no contradicen el cero de las tablas normalizadas.
- El Excel local (hash arriba), su JSON extraído preexistente y el manifiesto canónico versionado coinciden exactamente en 82/82 encabezados; el JSON tiene 59 filas de riesgos. MP01 v1 guarda 80 campos en seis secciones con conteos `17,14,6,10,20,13`. De las 82 entradas del manifiesto, #1 `No.` y #2 `Código de Riesgo` están declaradas `SYSTEM` y se proyectan desde ordinal/identidad maestra, no como controles configurables dentro de `VER_JSON`. Las 78 etiquetas restantes coinciden literalmente; #27 y #31 usan en el borrador las etiquetas históricas de porcentaje detectivo/correctivo, cuyos keys aparecen en F06/F08 de `InstitutionalFormulaDataset.cs`. Con esa conciliación, **80 son configurables y 2 son proyecciones del sistema**; no hay evidencia de dos campos configurables perdidos. La equivalencia de esos dos aliases se respalda en labels y claves funcionales; no implica aprobar ni publicar fórmulas.
- Cálculo: 34 fórmulas, 10 funciones, 3 parámetros y 18 argumentos existen en sus tablas/versiones; las versiones consultadas son `DRAFT`, FUS tiene 0 filas. No se alteraron estados ni se ejecutaron fórmulas.
- El respaldo de 512 filas refleja el estado posterior a una eliminación previa comunicada en el expediente; no permite reconstruir el estado anterior de catálogos. El inventario del momento es verificable; autoría histórica individual de filas sin auditoría legible queda `UNDETERMINED`.

### 05 — Restaurabilidad demostrada en Oracle XE aislado

- El snapshot lógico capturado en lectura tiene 342.961 bytes y SHA-256 `6794C8FFB64E2700D969690C03F7CBC2B4257656999D48623346FD7017155094`; al terminar el restore se recalculó el hash y permaneció idéntico.
- Se obtuvo DDL mediante `DBMS_METADATA` bajo sesión institucional de solo lectura, se creó un esquema temporal en el contenedor Oracle XE local, se restauraron los datos RL_MR y se verificaron conteos de fila, estructura y FKs. Para aislar las 14 FKs que apuntan a `RL_USUARIOS`, XE tuvo una tabla auxiliar temporal con únicamente las identidades referenciadas por el snapshot; no se restauraron datos de otros módulos.
- Resultado final: `RESTORE_RESULT=PASS`, 25 tablas RL_MR, 512 filas, 219 columnas, 311 constraints, 66 índices no-LOB, 25 secuencias, 33 FKs `ENABLED/VALIDATED` y 244 valores CLOB comparados por SHA-256. Hash agregado privado de CLOB: `42705FABE6310E159A9A40CF5D15712B9F778420791D34C0FC33A3790883865C`. Reporte restringido (no subido) SHA-256 `495FFE74DF3D71E29CD508A95D210CF4E4FA70985AD64404F97BB1C5F850FBD6` bajo `%LOCALAPPDATA%\RIESGO_LAVADO\level1-audit`.
- El esquema de restore (`CODL1R1204`) y la tabla auxiliar se eliminaron; una consulta a XE confirmó 0 usuarios temporales restantes. La copia original del snapshot quedó intacta. Este PASS demuestra restauración del snapshot **del esquema real existente** en XE, no corrección de las diferencias del contrato ni recuperación del estado anterior a la eliminación mencionada.

### CI, límites y resultado actualizado

- Quality Gate base `47394979034`: los dos jobs fueron revisados nuevamente mediante GitHub y concluyeron `SUCCESS`; el registro previo de revisión independiente de CHAT atribuye este gate al SHA de código `a436aa95c3e1269595b2328e578fa3d5925d76af`. No se repitió la suite por esta continuación de auditoría/documentación. El gate acredita CI del SHA base, no limpieza del worktree ni resolución de discrepancias Oracle.
- Sin cambios al código fuente, MP01, datos institucionales, Excel original, otros módulos, `main`, producción o Issue #61. Nivel 1 permanece `PARTIAL_READY_FOR_INDEPENDENT_REVIEW`: restaurabilidad pasa; diferencias estructurales quedan inventariadas; el árbol sucio y la procedencia del runtime impiden declarar un baseline local limpio. Niveles 2–8 continúan bloqueados; Issue #60 sigue OPEN.

```ini
SOURCE_CODE_SHA=a436aa95c3e1269595b2328e578fa3d5925d76af
QUALITY_GATE_RUN_ID=47394979034
QUALITY_GATE_STATUS=SUCCESS (CHAT VERIFIED FOR SOURCE SHA)
POINT_01=PASS
POINT_02=PARTIAL (14 TRACKED + 26 UNTRACKED PRESERVED; AUTHORSHIP NOT FULLY ATTRIBUTABLE)
POINT_03=PARTIAL (HTTP HEALTH PASS; RUNTIME SOURCE PROVENANCE NOT FULLY VERIFIED)
POINT_04=PARTIAL (ALL OBSERVED DISCREPANCIES LISTED; NO DDL/DML)
POINT_05=PASS (RESTORE VERIFIED IN ISOLATED XE; SNAPSHOT HASH UNCHANGED)
LOCAL_REMOTE_COMMIT_PARITY=YES (REFS OBSERVED; DIRECT LS-REMOTE NETWORK CHECK FAILED)
INSTITUTIONAL_DDL_DML=0
LEVEL_1=PARTIAL_READY_FOR_INDEPENDENT_REVIEW
LEVEL_2=LOCKED
ISSUE60=OPEN
OWNER_ACCEPTANCE=PENDING
EVIDENCE_COMMIT_SHA=c3efc1ede9d383464bf26fc8d6ee4c64487a6102
GITHUB_EVIDENCE_INDEX_URL=https://github.com/jmejia31/RIESGO_LAVADO/commit/c3efc1ede9d383464bf26fc8d6ee4c64487a6102
GITHUB_REMOTE_VERIFIED=YES
SECURITY_SCAN=BASE_SHA_GATE_47394979034_SUCCESS; NO_CODE_CHANGE_IN_THIS_CONTINUATION
REVIEW_READY=READY_FOR_INDEPENDENT_REVIEW
```

## Addendum de cierre residual Nivel 1 (2026-12-04 15:15 -06:00)

Este addendum prevalece sobre las comparaciones del bootstrap de pruebas y los estados previos de sincronización, intervención manual, runtime y CI. Mantiene el Nivel 2 bloqueado.

### Puntos 01–03 — identidad, sincronización y runtime

- **Oracle:** se reutiliza la verificación READ ONLY ya registrada: esquema `RIESGO_LAVADO`, destino `hpprod1`, Oracle 11g. No se ejecutó DDL ni DML institucional en esta continuación.
- **Checkout:** `C:\RIESGO_LAVADO`, rama `desarrollo`, `HEAD=origin/desarrollo=759f06c588dfd80e951cd5d479e710576a7dd4e8` (0/0 commits). El manifiesto privado de continuidad confirmó que las 14 diferencias rastreadas y 26 archivos no rastreados conservan sus hashes respaldados; no fueron editados, stageados ni descartados. El árbol sigue sucio y la autoría individual no se atribuye sin evidencia. El Excel permanece en `docs/0. Documentación del Cliente/Matrices de Riesgos.xlsx`, SHA-256 `5C3FC00864947AFE1E34D3D6FFDFC6DA008EAA3C8F1C6C764161014D5EF9A385`; no se editó.
- **Servicios:** observación HTTP reciente: `4200/main.js` HTTP 200, 119.963 bytes, SHA-256 `220637524D63294A6C94489F88A9A887F3CA20659271CA8185B86CF1BE821A90`; `5043/readyz` HTTP 200 `Healthy`. La enumeración de procesos fue denegada por Windows y el directorio de la evidencia de runtime tiene ACL que impide su lectura en esta ejecución. Por eso `RUNTIME_PROVENANCE=PARTIAL`: salud confirmada, proceso/binario cargado y checkout exacto no atribuibles de forma independiente. No se reiniciaron los servicios ni se manipuló la sesión autenticada.

### Punto 04 — rectificación estructural y cambios del propietario

- La comparación anterior de `26 tablas/220 columnas` describía el bootstrap de integración, no el modelo físico objetivo. Se retira como criterio estructural institucional. El DDL versionado en `HEAD` `database/19_matrices_riesgos/transicion/06_reconstruir_modelo_17_tablas.sql` declara 18 tablas, 18 secuencias, 17 índices nombrados y 69 restricciones nombradas. El manifiesto aprobado clasifica ese script como manual y destructivo, fuera de los maestros automáticos; no se ejecutó.
- Contra el inventario Oracle de solo lectura conservado (25 tablas, 25 secuencias, 66 índices, 311 constraints distintos, 33 FKs), están confirmadas las ausencias de `RL_MR_CATALOGOS_REVISIONES`, `SEQ_RL_MR_CAT_REVISIONES` e `IDX_RL_MR_CAT_REV_LATEST`. La tabla faltante explica la ausencia de sus restricciones dependientes. El conteo muestra además objetos físicos fuera del objetivo reducido, pero la evidencia de inventario con nombres y definiciones está bajo ACL restringida y no estuvo accesible para reconciliar cada tabla, índice, constraint, columna y privilegio por nombre en esta continuación. Por tanto la comparación semántica completa queda `PARTIAL`; no se atribuyen como defectos las diferencias del bootstrap ni se declara equivalencia de constraints por conteo. Las 311 constraints físicas observadas estaban `ENABLED/VALIDATED`; las 33 FKs también. No se instaló ni alteró objeto alguno.
- La lectura posterior a la intervención manual confirma FAM_ID `19` y `45` ausentes y VER_ID `24`, `88` y `91` ausentes. `MP01`, `MATRIZ_RIESGOS_LAFT` y las 59 evaluaciones permanecen. El snapshot actual difiere del original en seis filas y solo dos tablas: familias (-2) y versiones (-4); todas las demás tablas, incluidas evaluaciones, conservaron sus filas/hashes. Apareció también ausente VER_ID `95`, cuyo padre FAM_ID `22` sigue existiendo y conserva VER_ID `61`; esto excede la lista de tres versiones indicada por el propietario y queda como discrepancia no explicada. No se restauró ni corrigió ninguna fila. Los FKs observados habilitados/validados y la comprobación de huérfanos registrada no muestran huérfanos derivados.
- Se capturó un nuevo snapshot lógico READ ONLY posterior a esa intervención para fijar la línea base, preservando el original: 328.923 bytes, SHA-256 `E81C7882380215A6C8CD836B78DBD7394D6DBFC17C817FFBB2F3F1B38BFAC6A7`, 25 tablas, 506 filas y 240 CLOB; hash agregado CLOB `C31AA4D9801C543B78E3C689771131D8998DDD5E43F65B2B20C9E0D16DC27FD2`. El snapshot original conserva SHA `6794C8FFB64E2700D969690C03F7CBC2B4257656999D48623346FD7017155094` y su restauración XE PASS se reutiliza. La copia nueva tiene hash verificado, pero no fue restaurada en XE; no se afirma restaurabilidad de esa copia nueva. Ambos archivos permanecen en custodia local ACL restringida y no se publican.
- Otros chequeos READ ONLY ya registrados: cero códigos de familia duplicados, cero versiones duplicadas por familia, cero FKs deshabilitadas/no validadas y cero objetos RL_MR inválidos. No se ejecutaron escrituras institucionales ni consultas de otros módulos fuera de las dependencias compartidas necesarias.

### Punto 05 — expediente, validación y estado

- Se reutiliza la restauración original verificada en Oracle XE: 25 tablas, 512 filas, 219 columnas, 311 constraints, 66 índices, 25 secuencias, 33 FKs y 244 CLOB con hashes; no se repitió.
- El CI existente `47421143964` terminó `completed/success` para SHA exacto `759f06c588dfd80e951cd5d479e710576a7dd4e8`. No se repitió suite completa. La documentación de cierre se publica selectivamente en un commit posterior y su CI exacto se verificará antes del handoff.
- Handoff residual: puntos 01 y 05 PASS por evidencia reutilizada; puntos 02 y 03 PARTIAL por árbol sucio/procedencia de runtime; punto 04 PARTIAL por revisión semántica de metadatos bajo ACL y por VER_ID 95 inexplicado. `LEVEL_1=PARTIAL_READY_FOR_INDEPENDENT_REVIEW`; `LEVEL_2=LOCKED`; `ISSUE60=OPEN`. `INSTITUTIONAL_DDL_DML=0`.

```ini
POINT_01=PASS_READ_ONLY_IDENTITY_REUSED
POINT_02=PARTIAL_14_TRACKED_26_UNTRACKED_HASHES_PRESERVED; REFS_0_0
POINT_03=PARTIAL_HTTP_HEALTH_OK_RUNTIME_PROVENANCE_UNVERIFIED
POINT_04=PARTIAL_VER_95_UNEXPLAINED; FULL_OBJECT_NAME_RECONCILIATION_RESTRICTED
POINT_05=PASS_ORIGINAL_XE_RESTORE_REUSED; NEW_SNAPSHOT_HASHED_NOT_RESTORED
LOCAL_REMOTE_SYNC=COMMIT_REFS_MATCH; WORKTREE_DIRTY_PRESERVED
ORACLE_BASELINE_UPDATED=YES_READ_ONLY_SNAPSHOT_SHA256_E81C7882380215A6C8CD836B78DBD7394D6DBFC17C817FFBB2F3F1B38BFAC6A7
OWNER_MANUAL_INTERVENTION_VERIFIED=TARGET_IDS_ABSENT; EXTRA_VER_95_REQUIRES_RECONCILIATION
MP01_PRESERVED=YES
INSTITUTIONAL_DDL_DML=0
ORIGINAL_RESTORE_EVIDENCE_REUSED=YES
QUALITY_GATE_RUN_ID=47421143964
QUALITY_GATE_STATUS=SUCCESS_FOR_SHA_759f06c588dfd80e951cd5d479e710576a7dd4e8
FINAL_SHA=759f06c588dfd80e951cd5d479e710576a7dd4e8
LEVEL_1_RESULT=PARTIAL_READY_FOR_INDEPENDENT_REVIEW
LEVEL_2=LOCKED
ISSUE60=OPEN
```

## Addendum residual Nivel 1 — procedencia, metadatos y respaldo nuevo (2026-12-04 16:02 -06:00)

Alcance limitado a los cuatro remanentes ordenados en la sección 0.A vigente. No se repitieron Quality Gates, inventarios de filas, comprobaciones HTTP ni la restauración anterior. No se cambió código funcional, Oracle institucional, MP01, Excel, otros módulos, `main` ni producción. La Issue #60 sigue abierta y el Nivel 2 bloqueado.

### 1. Checkout y procedencia ejecutable

- Checkout local: `C:\RIESGO_LAVADO`, rama `desarrollo`, `HEAD=origin/desarrollo=2d762d19ad10082dd8697df8b08e7bfa3a0b3b9b`, sin divergencia de commits. La rama remota fue contrastada por API de GitHub y devolvió el mismo SHA.
- El árbol continúa con 14 cambios rastreados y archivos no rastreados preexistentes. Se preservaron; no se intentó clasificar autoría por inferencia ni limpiar el árbol.
- El proceso backend identificado como PID 27220 es `dotnet`; la DLL de API del checkout tiene SHA-256 `3AB4E8FEEA68278CC21ECFFE9CFAB92EBDD5D7BAD3388915DDF10261AC15FAB2`, igual al binario de refresh ya registrado. La evidencia de módulos cargados ubicó `RL.API.dll` bajo `C:\RIESGO_LAVADO\backend\RL.API\bin\Debug\net10.0`.
- El proceso frontend identificado como PID 12260 es `node`; sus módulos Angular/Vite se resolvieron desde `C:\RIESGO_LAVADO\frontend\rl-app\node_modules`. Esto acredita el entorno de dependencias, pero no el argumento/carpeta de ejecución ni el archivo de entrada exacto servido.
- Windows denegó `Get-CimInstance Win32_Process` con `CimException: Acceso denegado`; por ello la procedencia total de ambos comandos y del bundle queda `PARTIAL`. No se reiniciaron servicios ni se tocó la sesión del propietario.
- Acción mínima para cerrar este punto: desde la sesión interactiva del propietario ejecutar `Get-CimInstance Win32_Process -Filter "ProcessId=12260 OR ProcessId=27220" | Select-Object ProcessId,ExecutablePath,CommandLine` y compartir únicamente las rutas y argumentos no sensibles; redactar cualquier token o secreto que pudiera aparecer. No hace falta elevar permisos.

### 2. Conciliación nominal Oracle (solo lectura)

- Referencia estructural vigente confirmada por CHAT: 26 tablas y 26 secuencias del conjunto combinado de scripts 06 y 15; los objetos del script 55 no se cuentan dos veces.
- La evidencia de diccionario Oracle ya capturada en la sesión de lectura muestra 25 tablas y 25 secuencias del módulo, sin objetos adicionales fuera del conjunto esperado. La diferencia nominal común es `RL_MR_CATALOGOS_REVISIONES` y `SEQ_RL_MR_CAT_REVISIONES`, ambas ausentes.
- El índice explícito esperado para revisiones `IDX_RL_MR_CAT_REV_LATEST` también está ausente. Se observaron 22 índices explícitos `IDX_RL_MR_*`, todos `VALID`; no se contaron como sobrantes los índices auxiliares de PK/UQ.
- La falta de la tabla de revisiones explica los cinco nombres de constraint no encontrados: `PK_RL_MR_CAT_REV`, `FK_RL_MR_CAT_REV_CAT`, `UQ_RL_MR_CAT_REV_VER`, `CK_RL_MR_CAT_REV_VER` y `CK_RL_MR_CAT_REV_HASH`.
- Los seis checks físicos adicionales no son sobrantes sin fuente: están definidos en scripts de evolución versionados 10, 29 y 54: `CK_RL_MR_EVA_VERSION_ROW`, `CK_RL_MR_FAM_ARCHIVADA`, `CK_RL_MR_FAM_PREDET`, `CK_RL_MR_VER_FECHAS`, `CK_RL_MR_VER_HASH_FMT`, `CK_RL_MR_VER_VIG_PUB`. Las 311 constraints observadas están habilitadas y validadas. La lectura previa también registró cero dependencias de otros esquemas y cero grants directos de objetos `RL_MR_*`.
- Un intento fresco de conexión para ampliar la extracción nominal terminó en `ORA-50000: Connection request timed out` antes de abrir sesión; no se ejecutó consulta ni escritura en ese intento. Por tanto no se presenta como completada una comparación adicional de definiciones de columnas, condiciones SQL o auditoría Oracle. No se hizo DDL/DML.

### 3. VER_ID 95

- La comparación de snapshots ya registrada confirma que `VER_ID=95` falta en el snapshot posterior, mientras `FAM_ID=22` permanece y conserva `VER_ID=61`. No aparece como huérfano: la fila de versión está ausente.
- La tabla de auditoría de aplicación no se encontró en el esquema observado. No hay evidencia primaria disponible en esta ejecución para atribuir actor, hora o causa del borrado; el intento de consultar otra vista Oracle quedó bloqueado por el timeout de conexión. El estado correcto es `ABSENCE_CONFIRMED_CAUSE_UNDETERMINED`; no se modificó ni restauró información.
- La comparación de contenido de los snapshots depende de lectura ACL del propietario. Habilitar lectura de los JSON listados abajo permitirá comprobar el delta exacto; si no existe auditoría Oracle habilitada para el evento, la causa histórica no puede inferirse de la ausencia.

### 4. Restaurabilidad del snapshot nuevo de 506 filas

- Archivo identificado: `C:\Users\francisco.perez\AppData\Local\RIESGO_LAVADO\level1-audit\oracle-matrices-readonly-snapshot-post-owner-20261204_150428.json`; metadatos accesibles indican 328.923 bytes. La captura anterior documenta 506 filas, 25 tablas, 240 CLOB, SHA-256 `E81C7882380215A6C8CD836B78DBD7394D6DBFC17C817FFBB2F3F1B38BFAC6A7` y hash agregado CLOB `C31AA4D9801C543B78E3C689771131D8998DDD5E43F65B2B20C9E0D16DC27FD2`. El archivo original no se alteró.
- En esta ejecución `Get-Item` pudo leer metadatos, pero `Get-FileHash` y `Get-Content` devolvieron `Access is denied`. No fue posible cargar el contenido ni ejecutar la restauración en Oracle XE; el resultado nuevo queda `RESTORE_NEW_SNAPSHOT=BLOCKED_ACL`, sin reutilizar indebidamente el PASS del snapshot anterior.
- Acción mínima del propietario: conceder lectura —sin cambiar el archivo— al principal del proceso `DESKTOP-LIIEAMD\CodexSandboxOffline` para el snapshot nuevo y el snapshot anterior necesario para el diff. Localizar primero solo esos JSON con:
  `Get-ChildItem -LiteralPath "$env:LOCALAPPDATA\RIESGO_LAVADO\level1-audit" -Filter "oracle-matrices-readonly-snapshot*.json" -File | Select-Object -ExpandProperty FullName`
  Luego, desde la cuenta propietaria, aplicar a cada una de esas dos rutas exactas:
  `icacls "<ruta exacta del JSON>" /grant "DESKTOP-LIIEAMD\CodexSandboxOffline:(R)"`
  No se requiere elevar permisos ni cambiar ACL de la carpeta completa. Después de la lectura/restauración se puede retirar esa ACE si el propietario lo desea.

### Estado de los remanentes y gates

Los Quality Gates previamente verificados por CHAT permanecen reutilizados; no se relanzaron. No se presenta la tarea residual como completa: faltan la atribución de la línea de comandos, la extracción Oracle de definiciones/auditoría tras recuperar conexión y la restauración XE de este snapshot. Se requiere primero la lectura de los JSON protegidos y disponibilidad de la conexión Oracle de solo lectura.

```ini
LOCAL_REMOTE_SHA=2d762d19ad10082dd8697df8b08e7bfa3a0b3b9b
LOCAL_REMOTE_COMMIT_PARITY=YES
WORKTREE_CLEAN=NO; PREEXISTING_CHANGES_PRESERVED
BACKEND_RUNTIME_PROVENANCE=PARTIAL; DLL_SHA256=3AB4E8FEEA68278CC21ECFFE9CFAB92EBDD5D7BAD3388915DDF10261AC15FAB2
FRONTEND_RUNTIME_PROVENANCE=PARTIAL; NODE_MODULES_FROM_OFFICIAL_CHECKOUT; COMMAND_LINE_DENIED
ORACLE_READ_ONLY=PREVIOUS_METADATA_EVIDENCE_REUSED; FRESH_CONNECTION=TIMEOUT
SCHEMA_TARGET=26_TABLES_26_SEQUENCES_FROM_SCRIPTS_06_AND_15
SCHEMA_OBSERVED=25_TABLES_25_SEQUENCES
REVISION_TABLE=RL_MR_CATALOGOS_REVISIONES_MISSING
REVISION_SEQUENCE=SEQ_RL_MR_CAT_REVISIONES_MISSING
REVISION_INDEX=IDX_RL_MR_CAT_REV_LATEST_MISSING
REVISION_CONSTRAINTS=5_EXPECTED_MISSING
VER_ID_95=ABSENT; FAMILY_22_REMAINS_WITH_VER_61; CAUSE_UNDETERMINED
NEW_SNAPSHOT_506=ACCESS_RESTRICTED; RESTORE_NOT_EXECUTED
QUALITY_GATES=CHAT_VERIFIED; NOT_REPEATED
INSTITUTIONAL_DDL_DML=0
LEVEL_1=PARTIAL; LEVEL_2=LOCKED
ISSUE60=OPEN
```

## Adenda — ejecución residual y vulnerabilidad glob (2026-12-06)

Base local al iniciar: `0e4278f5074401f544d373abd31d261318752cb9`, rama `desarrollo`, igual a `origin/desarrollo`. Se ejecutó una validación aislada en snapshot de esa base con los manifiestos npm modificados, sin copiar el Excel del cliente ni datos Oracle.

`GHSA-c6wh-w8c3-cv3g` afectaba el `glob@7.2.3` heredado por ExcelJS. La remediación probada actualiza los consumidores de `glob.sync` a `glob@14.0.6` y ExcelJS a `unzipper@0.12.5`, eliminando `fstream`/`rimraf` sin romper lectura/escritura XLSX. El override directo de rimraf se rechazó porque rompió la API callback para wildcard. El cambio de lock es incremental: 30 rutas de paquete relacionadas únicamente con glob/unzipper y sus dependencias; no se movieron las demás versiones del lock original.

Evidencia de la copia aislada: `npm ci` PASS (503 paquetes); auditorías npm completa y de producción, 0 vulnerabilidades; `npm ls` verifica `glob@14.0.6`, `unzipper@0.12.5`, `cross-spawn@7.1.1`; round-trip ExcelJS XLSX PASS; lint PASS; build PASS con advertencias preexistentes SCSS/CommonJS; 109 archivos Angular y 1.203 pruebas PASS; mitigación picomatch 5/5 PASS; P06 preflight (6 pruebas descubiertas) y contratos PASS. No se ejecutó la certificación P06 real, E2E autenticada ni Oracle XE.

Se verificó frontend HTTP 200 y API `/readyz` HTTP 200/Healthy. Los procesos de desarrollo no se reiniciaron ni se cambió la sesión del propietario. Hay dos procesos Angular en el puerto 4200; no se probó la procedencia completa del servidor que usa la pestaña. La consulta del snapshot reciente de 506 filas sigue bloqueada por ACL de lectura del directorio de custodia y el restore no se repitió. `VER_ID=95` permanece ausente con causa indeterminada; se reutilizó la evidencia estructural previa, sin DDL/DML Oracle institucional.

Estado de certificación: `SECURITY_AUDIT=PASS` para el candidato aislado; el Quality Gate del SHA final y los puntos 02–05 no pueden marcarse PASS en esta adenda. `LEVEL_1=PARTIAL`, `LEVEL_2=LOCKED`, `ISSUE60=OPEN`. El detalle cronológico está en `BITACORA_COLABORACION.md`.

## Addendum final — Quality Gate del SHA publicado (2026-12-06)

- SOURCE_CODE_SHA: 6a3ce51ac809b7cd6cfeb1975c72ef2bc640354c.
- QUALITY_GATE: [run 47706360380](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/47706360380) = SUCCESS para el SHA exacto anterior. Jobs de detección/control y validación integral completados. Incluyó npm ci reproducible, P06, auditorías npm de producción/completa, análisis .NET, ESLint, flujos DB, validadores de estructuras, solución Release, suites contra Oracle XE descartable, pruebas Excel/PDF y contenedores. No se usó Oracle institucional en el workflow.
- Cambio de seguridad: cross-spawn 7.1.1, glob 14.0.6 para archiver-utils y unzipper 0.12.5 debajo de ExcelJS. Auditorías npm completa y de producción sin vulnerabilidades en la validación local aislada; el Gate remoto también pasó auditoría de producción y completa. Los otros resultados locales constan en la entrada COD del 2026-12-06.
- Git: el commit 6a3ce51ac809b7cd6cfeb1975c72ef2bc640354c está en desarrollo y origin/desarrollo; divergencia observada 0/0. Persisten cambios locales ajenos/no rastreados y el borrado preexistente del workbook en raíz; se conservaron, por lo que no se declara WORKTREE_CLEAN ni una conciliación completa del punto 02.
- Runtime: respuestas previas verificadas 4200 /main.js=200 y 5043 /readyz=200 Healthy. En la verificación residual, Windows devolvió Acceso denegado para lectura de procesos y listeners. No se forzó ACL ni se reinició a ciegas. La relación entre ambos procesos servidos y el mismo baseline/destino Oracle sigue sin acreditarse; punto 03 parcial.
- Oracle y respaldo: sin nuevas consultas ni escrituras institucionales. Se reutiliza la evidencia previa de inventario/identidad y del restore XE del snapshot original. La conciliación nominal completa de metadatos sigue restringida y el snapshot de 506 filas no se restauró porque la copia no es legible en la sesión; no se afirma RESTORE_VERIFIED para ese respaldo. Causa de la ausencia de VER_ID=95 permanece indeterminada.
- Resultado de alcance: POINT_01=PARTIAL, POINT_02=PARTIAL, POINT_03=PARTIAL, POINT_04=PARTIAL, POINT_05=PARTIAL; LOCAL_REMOTE_COMMIT_PARITY=PASS; QUALITY_GATE=SUCCESS; INSTITUTIONAL_DDL_DML=0; LEVEL_1=PARTIAL; LEVEL_2=LOCKED; ISSUE60=OPEN. El Gate verde no sustituye las evidencias de identidad Oracle, runtime, inventario ni restauración aún pendientes.
- EVIDENCE_UPDATED_AT_LOCAL: 2026-12-06 16:14:03 -06:00. Sin cambios en MP01, workbook original, datos Oracle, otros módulos, main o producción. Sin manipular sesión del propietario.

## Cierre residual Nivel 1 — verificación continua (2026-12-06 22:41 -06:00, COD)

Alcance exclusivo: Issue #60, puntos originales 01–05. Se reutilizaron los Quality Gates 47706360380 y 47708963137, ambos verificados previamente por CHAT como SUCCESS; no se repitieron. Base de código observada: rama desarrollo, HEAD y origin/desarrollo fc9d343292b2a905a6cd6da7a857d4beebe4e1e1, divergencia 0/0.

### Resultado por punto

- **01 — PASS, identidad Oracle.** El diagnóstico P06 temporal ejecutado por la API mostró SESSION_USER y CURRENT_SCHEMA RIESGO_LAVADO, SERVICE_NAME e INSTANCE_NAME hpprod1. Se contrastó con la evidencia ya registrada del cliente SQL (mismo esquema, servicio/instancia y Oracle 11.2.0.1.0). La configuración de diagnóstico local quedó restaurada; el endpoint volvió a responder 404. Transacción institucional de solo lectura; DDL/DML=0.
- **02 — PARTIAL, checkout preservado.** Las diez rutas ejecutables Angular/backend/pruebas afectadas por el trabajo bloqueado se restauraron contra HEAD y se confirmó igualdad con origin/desarrollo. No se tocaron el Excel movido, los otros archivos ni las modificaciones preexistentes. El checkout conserva 4 rutas rastreadas modificadas/eliminadas y 31 entradas no rastreadas de alto volumen; no fue seguro atribuir todas ni integrarlas. La copia protegida del diff local existe en custodia temporal; el acceso actual a su hash fue denegado por ACL. No se declara conciliación completa ni árbol limpio.
- **03 — PASS, servicios locales.** Frontend de este checkout: PID 23116, puerto 4200; GET / y /main.js respondieron 200, main.js 119963 bytes, SHA-256 74A00382039454B92B46E52853A26A62DBCFE745137EBA054B2D79B66A23363D. Backend de este checkout: PID 7940, puerto 5043; GET /readyz respondió 200 Healthy; RL.API.dll SHA-256 250AB35852E387E13A3472D5B4E304D3784A1EBEE7207EFD6663FDED2A4E8F8F. El build Angular y el build API finalizaron correctamente. No se manipuló la sesión autenticada del propietario.
- **04 — PASS, inventario físico de solo lectura.** Comparación aplicada al contrato acumulado de los scripts 06+15: se esperan 26 tablas y 26 secuencias; existen 25 de cada clase. Faltan RL_MR_CATALOGOS_REVISIONES, SEQ_RL_MR_CAT_REVISIONES e IDX_RL_MR_CAT_REV_LATEST. El inventario encontró 219 columnas, 311 restricciones habilitadas/validadas (33 FK), y 66 índices no-LOB. Entre las restricciones nombradas faltan CK_RL_MR_CAT_REV_HASH, CK_RL_MR_CAT_REV_VER, FK_RL_MR_CAT_REV_CAT, PK_RL_MR_CAT_REV y UQ_RL_MR_CAT_REV_VER. Se verificaron además cero vistas, triggers, dependencias, objetos inválidos o grants de tablas RL_MR; secuencias sin desviaciones de min/incremento/ciclo/orden. Los objetos no se corrigieron. El artefacto privado de metadatos contiene las definiciones leídas; SHA-256 F8333806B456F9F8AEB0C64522450897EF116BF8B8E01D95101CA5AF98B6D20B.
- **05 — PARTIAL, respaldos.** La copia de recuperación del código y el parche selectivo se generaron sin alterar los originales; el hash conocido del parche es 50B97A4F2B4DB11E93248DD9AFACA5D014ED4338C3820E7A3350D404FABDB491. La ACL impidió verificar de nuevo su acceso desde esta sesión, por lo que la custodia/restaurabilidad local no queda certificada como PASS. Se capturó un snapshot institucional nuevo bajo una sola transacción READ ONLY: 25 tablas, 506 filas, 240 slots CLOB y 199 CLOB no nulos; 337822 bytes, SHA-256 CFFD0A889D8C075DC0256BA5CC137EAFA9D26E64CF8FAF7B40F881CE068421CE. En Oracle XE descartable se restauraron 25 tablas, 219 columnas, 25 secuencias, 66 índices, 311 constraints, 33 FK validadas y 506 filas. La comparación final de hashes no pasó en cinco tablas con contenido CLOB: RL_MR_EVALUACIONES_RIESGO, RL_MR_FORMULAS, RL_MR_FORMULA_VERSIONES, RL_MR_FUNCION_VERSIONES y RL_MR_VERSIONES_FORMULARIO. No se declara restaurabilidad del snapshot nuevo. El esquema temporal fue eliminado. El respaldo original de 512 filas conserva su evidencia anterior RESTORE PASS y no se repitió.

### Verificaciones y límites

- Los artefactos actuales de snapshot y metadatos permanecen en custodia local restringida, no se añadieron al repositorio ni se enviaron a GitHub. El Excel original permanece en docs/0. Documentación del Cliente; no se editó. El borrado preexistente de la ruta raíz se preservó.
- No se ejecutó DDL ni DML institucional; no se modificó MP01, otros módulos, main, producción, fórmulas o catálogos. Los servicios locales quedaron ejecutando desde C:\RIESGO_LAVADO; API y frontend siguen saludables.
- Resultado: POINT_01=PASS; POINT_02=PARTIAL; POINT_03=PASS; POINT_04=PASS; POINT_05=PARTIAL. LEVEL_1=PARTIAL, LEVEL_2=LOCKED, ISSUE60=OPEN. Los gates previamente aprobados se reutilizaron; un nuevo Gate no se atribuye a este SHA.
- Pendiente técnico exacto para cerrar el Nivel 1: explicar/resolver la discrepancia de hashes en las cinco tablas CLOB del snapshot nuevo y obtener lectura verificable de la copia protegida del diff de código para cerrar custodia/conciliación. No afirmar certificación integral hasta completar esas dos comprobaciones.

SOURCE_CODE_SHA=fc9d343292b2a905a6cd6da7a857d4beebe4e1e1
QUALITY_GATE_RUNS=47706360380,47708963137 (SUCCESS verificado previamente por CHAT; no repetidos)
LOCAL_REMOTE_COMMIT_PARITY=PASS (0/0)
INSTITUTIONAL_DDL_DML=0
LEVEL_1=PARTIAL
LEVEL_2=LOCKED
ISSUE60=OPEN

## Addendum residual 02/05 — verificación de custodia y CLOB (COD, 2026-12-07 04:35 -06:00)

Alcance exclusivo de la orden residual vigente. No se repitieron los puntos aceptados 01/03/04 ni las restauraciones anteriores de 512 filas.

### Punto 02 — PASS

- Checkout oficial `C:\RIESGO_LAVADO`, rama `desarrollo`: `HEAD=origin/desarrollo=375767d92f0c10420d16d7bfb5c51ce5c03dcedb`, divergencia `0/0`. Se preservaron las cuatro rutas rastreadas modificadas/eliminadas y las 31 entradas no rastreadas.
- El parche custodiado contiene 14 rutas y tiene SHA-256 actual `5FF124BB2DE67CE871F8F826B3A7ED11F5BC9234EA0DFD6E122AE68702CED321`. En una copia Git aislada se aplicó desde la base exacta `c6d22f46d00f66da4a6bcfc65d27a51ef204c6ed`; los 14 estados/hash de archivos rastreados coincidieron con `checkout-state-c6d22f4/manifest.json` (`0` discrepancias). La huella histórica anotada `50B97A4F2B4DB11E93248DD9AFACA5D014ED4338C3820E7A3350D404FABDB491` no coincide con los bytes actuales y se trata como registro obsoleto, no como huella verificada.
- Los 26 archivos listados en el manifiesto de respaldo existen y sus SHA-256 coinciden con el manifiesto. Las entradas actuales se clasificaron por impacto, sin atribuir autoría: cuatro rastreadas = una migración SQL ejecutable bajo invocación explícita, documentación y movimiento del Excel; 31 no rastreadas = cuatro scripts SQL de operación, una prueba Playwright y dos archivos de tooling ejecutables solo al invocarlos; el resto corresponde a documentos/datos institucionales, recursos fuera de los globs de Angular/MSBuild, cachés, worktrees, resultados, respaldos y logs. `angular.json` incluye solo `frontend/rl-app/public`; `RL.API.csproj` no incluye el directorio raíz `assets/`. No se stageó ni publicó ninguna de estas rutas.

### Punto 05 — BLOCKED_EXTERNAL

- La orden exige el snapshot de 506 filas con SHA-256 `CFFD0A889D8C075DC0256BA5CC137EAFA9D26E64CF8FAF7B40F881CE068421CE`. La búsqueda de solo lectura en toda la custodia `AppData/Local/RIESGO_LAVADO` no encontró ningún JSON con esa huella.
- El archivo disponible `oracle-matrices-readonly-snapshot-post-owner-20261204_150428.json` mide 328,923 bytes, contiene 506 filas, pero su hash es `E81C7882380215A6C8CD836B78DBD7394D6DBFC17C817FFBB2F3F1B38BFAC6A7`; se excluyó como sustituto conforme a la orden. El snapshot anterior tiene SHA-256 `6794C8FFB64E2700D969690C03F7CBC2B4257656999D48623346FD7017155094` y corresponde a la restauración ya aprobada de 512 filas.
- Causa raíz demostrada del impedimento de reproducción: el único restaurador custodiado (`restore_snapshot_xe.ps1`, SHA-256 `595F432D5B5F09A27FAA2356AEC4E5D299F74E1AF11AC359ABB5EB8B9F3845CD`) selecciona `oracle-matrices-readonly-snapshot.json` y exige 512 filas. No corresponde al snapshot `CFFD…` ni acredita la restauración de 506 filas descrita en el expediente anterior. Por falta del artefacto exacto y de un ejecutor asociado no se pueden identificar por PK/columna ni atribuir pérdida real a los cinco grupos CLOB; las discrepancias anteriores siguen sin causa de contenido demostrada y no se cambió ningún hash.
- Prueba focal nueva en XE efímero, con parámetros ODP.NET CLOB: cuatro valores sintéticos `NULL`, CLOB vacío no nulo, Unicode + CR/LF + espacios finales y 6,304 caracteres. `4/4` contenidos se recuperaron exactamente; no hubo mismatch. Se eliminó la tabla fixture y se retiró solo el contenedor XE creado para esta prueba; los dos contenedores previos permanecieron activos. Esta prueba valida el binding probado, no sustituye el snapshot institucional ni explica sus cinco discrepancias.
- Acción mínima del custodio: restaurar o localizar el archivo original exacto de 337,822 bytes con SHA-256 `CFFD…` y proporcionar su ruta local de solo lectura. No se necesita cambiar ACL si se entrega una ruta ya legible. Entonces se ejecutará el diagnóstico por PK/columna y una única restauración integral en XE descartable.

### Resultado residual

```ini
POINT_01=PASS_REUSED
POINT_02=PASS
POINT_03=PASS_REUSED
POINT_04=PASS_REUSED
POINT_05=BLOCKED_EXTERNAL
CODE_BACKUP_HASH_VERIFIED=YES; CURRENT_SHA256=5FF124BB2DE67CE871F8F826B3A7ED11F5BC9234EA0DFD6E122AE68702CED321; RECORDED_SHA_STALE
CODE_BACKUP_RECOVERY_TEST=PASS; BASE=c6d22f46d00f66da4a6bcfc65d27a51ef204c6ed; 14_TRACKED_HASH_MISMATCHES=0
EXECUTABLE_DIFFS_RECONCILED=PASS; 4_TRACKED_AND_31_UNTRACKED_CLASSIFIED; PRESERVED
LOCAL_REMOTE_HEAD_PARITY=PASS; SHA=375767d92f0c10420d16d7bfb5c51ce5c03dcedb
SNAPSHOT_SOURCE_SHA256=EXPECTED_CFFD_NOT_PRESENT; AVAILABLE_E81_NOT_USED
CLOB_MISMATCH_ROOT_CAUSE=NOT_DETERMINABLE_WITHOUT_EXACT_CFFD_SNAPSHOT; CURRENT_RESTORER_TARGETS_512_ROW_BACKUP
RESTORED_ROW_MISMATCHES=UNKNOWN
RESTORED_CLOB_MISMATCHES=UNKNOWN
RESTORE_CURRENT_XE=BLOCKED_EXTERNAL
SOURCE_CODE_SHA=375767d92f0c10420d16d7bfb5c51ce5c03dcedb
EVIDENCE_COMMIT_SHA=5f45d1c6
GITHUB_EVIDENCE_INDEX_URL=https://github.com/jmejia31/RIESGO_LAVADO/blob/5f45d1c6/docs/certificaciones/ISSUE-60-NIVEL-1-AUDITORIA-2026-12-04.md
GITHUB_SIGNOFF_URL=PENDING_CHAT_AND_OWNER_ACCEPTANCE; https://github.com/jmejia31/RIESGO_LAVADO/issues/60
GITHUB_REMOTE_VERIFIED=YES; CONTENTS_API_READ_AT=5f45d1c6
QUALITY_GATE_RUN_ID=47798807949
QUALITY_GATE_STATUS=SUCCESS
SECURITY_SCAN=PASS_WITH_QUALITY_GATE_47798807949
REVIEW_READY=NO; POINT_05_BLOCKED_EXTERNAL
INSTITUTIONAL_DDL_DML=0
LEVEL_1=PARTIAL; LEVEL_2=LOCKED; ISSUE60=OPEN
```

## Cierre residual definitivo del Punto 05 — respaldo actual restaurado (COD, 2026-12-07)

Esta adenda reemplaza exclusivamente el resultado anterior del Punto 05. Los puntos 01–04 se reutilizan como `PASS_REUSED` por aceptación expresa de CHAT; no se repitieron sus consultas, inventarios ni pruebas. El snapshot CFFD anterior no se localizó y no se continuó buscándolo: según la orden, se generó una captura nueva, consistente y de solo lectura del Oracle actual.

### Captura y custodia

- Capturador versionado: [`capture_issue60_readonly_snapshot.ps1`](../../tools/phase1/capture_issue60_readonly_snapshot.ps1). Restaurador asociado al artefacto y su manifiesto: [`restore_issue60_snapshot_to_local_xe.ps1`](../../tools/phase1/restore_issue60_snapshot_to_local_xe.ps1).
- El capturador obtiene la conexión desde la configuración de usuario en memoria, inicia `SET TRANSACTION READ ONLY` antes de leer y valida el destino permitido. No imprime credenciales. La copia y su manifiesto permanecen en custodia local restringida (`ACCESS_RESTRICTED`); no se publicaron dumps, datos ni secretos.
- Archivo de snapshot: `oracle-matrices-readonly-current-20261207_065218.json`; longitud `588158` bytes; SHA-256 `FA590178E1F28EB208021D4F6E9BF69148F750F80EA07E2EBD10D351AA0672BC`.
- Manifiesto asociado: `oracle-matrices-readonly-current-20261207_065218.json.manifest.json`; SHA-256 `1019C321C41875910EC99D55F6AF48C4E5AE39CF485EBFF29EEE18E635371DC7`. El restaurador verifica el nombre del snapshot, longitud y hash del archivo contra este manifiesto antes de cualquier restauración.
- Inventario capturado en la transacción de solo lectura: 25 tablas, 219 columnas, 311 restricciones, 66 índices no-LOB, 25 secuencias, 506 filas y 240 celdas CLOB (199 valores CLOB no nulos). No se incluyó contenido de filas en este expediente.

### Restauración y comparación en Oracle XE aislado

- Restauración ejecutada desde el snapshot exacto anterior en un contenedor XE temporal etiquetado para esta prueba y con un esquema aleatorio efímero. El restaurador no acepta contenedores existentes: exige el prefijo, imagen y etiqueta de aislamiento; no contiene ni utiliza una conexión a Oracle institucional.
- Resultado observado: `25` tablas, `219` columnas, `311` restricciones, `66` índices, `25` secuencias, `506` filas, `33` claves foráneas validadas; `RESTORED_ROW_MISMATCHES=0` y `RESTORED_CLOB_MISMATCHES=0`.
- La comparación incluye definiciones de columnas, restricciones/checks, índices y expresiones, propiedades de secuencias, filas completas y hashes de contenido CLOB. También se corrigió la serialización de `NUMBER` de precisión alta, que anteriormente podía redondear `MAX_VALUE` al convertirlo por `System.Decimal`; ahora se conserva el valor decimal invariante exacto.
- El charset del origen es `WE8MSWIN1252` y el de XE `AL32UTF8`. Por ello, 42 columnas con semántica `CHAR` presentan `DATA_LENGTH` en bytes derivado diferente; la comparación confirma el mismo tipo, `CHAR_LENGTH` y semántica de caracteres. No se reporta igualdad byte-por-byte de esa métrica dependiente del charset.
- La restauración limpió su esquema temporal (`TEMP_SCHEMA_DROPPED`). El contenedor efímero ya no figura entre los contenedores activos; los contenedores preexistentes se dejaron intactos. La captura original y su manifiesto no se modificaron.

### Validación del paquete y publicación

- PowerShell parser de ambos scripts: PASS. `git diff --check`: PASS. `validate_repository_structure.ps1`: PASS (118 rutas requeridas; 1,400 archivos rastreados). `validate_documentation_links.ps1`: PASS (283 Markdown; 297 enlaces). `validate_database_scripts.ps1`: PASS.
- Captura y restauración integral XE: PASS. Esta es evidencia primaria de ejecución local; no equivale a un Quality Gate remoto ni a aprobación independiente. No se repitió un Gate ya aprobado ni se declara un Gate para este SHA.
- Commit fuente: `f7010d0c572cd2005b352b13446341aa305d49bf`. Los cambios de documentación de esta adenda se registrarán en un commit de evidencia separado. El checkout conserva modificaciones locales preexistentes y entradas no rastreadas; no se limpiaron ni stagearon.
- Sin DDL/DML institucional (`INSTITUTIONAL_DDL_DML=0`); sin cambios a MP01, Excel original, otros módulos, `main` o producción.

```ini
POINT_01=PASS_REUSED
POINT_02=PASS_REUSED
POINT_03=PASS_REUSED
POINT_04=PASS_REUSED
POINT_05=PASS
RESTORED_ROW_MISMATCHES=0
RESTORED_CLOB_MISMATCHES=0
RESTORE_CURRENT_XE=PASS
SNAPSHOT_SHA256=FA590178E1F28EB208021D4F6E9BF69148F750F80EA07E2EBD10D351AA0672BC
MANIFEST_SHA256=1019C321C41875910EC99D55F6AF48C4E5AE39CF485EBFF29EEE18E635371DC7
INSTITUTIONAL_DDL_DML=0
LEVEL_1=TECHNICALLY_COMPLETE
LEVEL_2=LOCKED
ISSUE60=OPEN
QUALITY_GATE=NOT_RUN_FOR_THIS_SHA
REVIEW_READY=READY_FOR_INDEPENDENT_REVIEW
```

```ini
SOURCE_CODE_SHA=f7010d0c572cd2005b352b13446341aa305d49bf
EVIDENCE_COMMIT_SHA=c329db35512e5393a8ef0b8d676a27ed3e0b2c92
GITHUB_EVIDENCE_INDEX_URL=https://github.com/jmejia31/RIESGO_LAVADO/blob/desarrollo/docs/certificaciones/ISSUE-60-NIVEL-1-AUDITORIA-2026-12-04.md
GITHUB_SIGNOFF_URL=PENDING_INDEPENDENT_CHAT_REVIEW_AND_OWNER_ACCEPTANCE
GITHUB_REMOTE_VERIFIED=YES; origin/desarrollo=c329db35512e5393a8ef0b8d676a27ed3e0b2c92
SECURITY_SCAN=NOT_RUN_FOR_THIS_RESIDUAL_CHANGE
```
