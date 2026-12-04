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