# Expediente de Certificación — Issue #66, P06-R4: Reconciliación de Autorización en Oracle XE Aislado y Verificación HTTP Real de P06 (2026-12-17)

- **Autor:** `ANTIG`
- **Orden ejecutiva:** [Issue #66 `#7808751366`](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-7808751366) (continuación directa de P06-R3 [`#7807650344`](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-7807650344) / [`#7808522648`](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-7808522648))
- **Rama:** `desarrollo`
- **Código fuente (sin cambios):** `SOURCE_CODE_SHA=d23bc2b6f274bbbe26670a7a278e54c69f0ece52`
- **Quality Gate vigente aprobado (sin re-ejecución innecesaria):** [50065891167](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50065891167) — `completed / success` (**58/58 pasos PASS, 0 FAIL**)
- **Estados acreditados:**
  - `P06_LOCAL_XE_AUTH_SCHEMA=PASS`
  - `P06_LOCAL_XE_AUTH_HTTP=PASS`
  - `P06_TX12_GATE=PASS` (heredado y vigente desde Gate `50065891167`)
  - `P06_OWNER_UAT=PENDING` (aceptación visual y funcional exclusiva de Javier)
  - `P05=FORMALLY_CLOSED_BACKEND`
  - `USUARIOS_POINT1=FINAL_CLOSED`
  - `P07+=NOT_AUTHORIZED`
  - `ORACLE_INSTITUCIONAL/MAIN/PROD=UNTOUCHED`

---

## 1. Preflight, aislamiento y mapa canónico de objetos

### 1.1 Aislamiento verificado de `rl-oracle-xe-local` (solo lectura previo)
- **Contenedor:** `/rl-oracle-xe-local` (`riesgo-lavado-oracle-xe:local`, `Status=running`)
- **Red y puertos:** `NetworkMode=bridge`, `127.0.0.1:1521->1521/tcp`
- **Identidad de instancia:** `INSTANCE=XE`, `HOST=39cf1a6a5a6f`, `VERSION=11.2.0.2.0`, `DB_LINKS=0`
- **Instancias activas preservadas (verificadas antes y después):**
  - API `PRODUCTION`: puerto `5043`, PID `12192` (`dotnet`, inicio `12/17/2026 07:23:18`) — **intacta**.
  - Frontend Angular: puerto `4200`, PID `46260` (`node`, inicio `12/16/2026 17:58:42`) — **intacto**.

### 1.2 Mapa `objeto -> fuente canónica -> dependencia -> acción mínima -> verificación`
| Objeto | Estado previo en XE local | Fuente canónica versionada | Dependencias | Acción mínima aplicada en XE local | Verificación |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `RL_USUARIO_CAPACIDADES` | **Ya existía** (`5` columnas canónicas, `PK_RL_USUARIO_CAP`, `FK_RL_UCP_ASIG`, `CK_RL_UCP_CAP`, `CK_RL_UCP_ACTIVO`, `IDX_RL_UCP_CAP`, `0` filas) | `database/01_create_tables.sql` y `database/19_matrices_riesgos/transicion/51_ddl_bloque6.sql` | `RL_USUARIOS(USR_ID)` | **Ninguna** (preservada intacta) | `POST_UCP_ROWS=0` |
| `SEQ_RL_MODULOS` | Ausente (`0`) | `database/03_create_modules_table.sql` | Esquema `RIESGO_LAVADO` | `CREATE SEQUENCE RIESGO_LAVADO.SEQ_RL_MODULOS START WITH 10 INCREMENT BY 1 NOCACHE` | Creada, reversible e idempotente |
| `RL_MODULOS` | Ausente (`0`) | `database/03_create_modules_table.sql` (DDL + semilla módulo `2`) y `database/19_matrices_riesgos/02_register_modulo_matrices_riesgos.sql` (semilla módulo `10`) | `PK_RL_MODULOS`, `UQ_RL_MOD_RUTA`, `CK_RL_MOD_ACTIVO` | Tabla oficial + registros canónicos `MOD_ID=2` (`/usuarios`) y `MOD_ID=10` (`/matrices-riesgos`) | `POST_MOD_ROWS=2` |
| `RL_USUARIO_MODULOS` (nombre oficial singular) | Ausente (`0`) | `database/03_create_modules_table.sql` (consumida por `UsuarioRepository.GetCurrentAsync` / `ModuloAuthorizeAttribute`) | `RL_USUARIOS(USR_ID)` (`PK_RL_USUARIOS` habilitada) y `RL_MODULOS(MOD_ID)` (`ON DELETE CASCADE`) | Tabla oficial + asignación mínima de prueba: `(USR_ID=1, MOD_ID=10)` y `(USR_ID=2, MOD_ID=2)` (sin módulo `10` para `USR_ID=2`) | `POST_USM_ROWS=2` |

---

## 2. Respaldo restaurable de Oracle XE local y prueba de reversión

- **Mecanismo de respaldo (Oracle Data Pump `expdp` + verificación `impdp sqlfile`):**
  - Exportación completa del esquema `RIESGO_LAVADO` antes de cualquier DDL: `Job "SYS"."SYS_EXPORT_SCHEMA_01" successfully completed`.
  - Verificación de integridad y restaurabilidad sin escrituras (`impdp ... sqlfile=...`): `Job "SYS"."SYS_SQL_FILE_FULL_01" successfully completed`.
  - Custodia local segura (fuera de Git): `database_custodia_local/Respaldos/Issue-66-Punto-6/issue66_p06_r4_xe_pre_20261217.dmp`
  - Tamaño: `2,154,496` bytes (`2.05 MiB`)
  - SHA-256: `271E5488D728290059B76F76AE2B6DB0BDF58CAEE1754CCCEC7E0C5E9DFBDC84`
- **Guarda de identidad ejecutada en cada script:** `INSTANCE_NAME='XE'`, `HOST_NAME='39cf1a6a5a6f'`, `DBA_DB_LINKS=0` (`IDENTITY_GUARD=PASS`).
- **Ciclo verificado (4 pasos reales en `rl-oracle-xe-local`):**
  1. **Aplicación inicial:** `POST_MOD_ROWS=2`, `POST_USM_ROWS=2`, `POST_FAM_ROWS=4`, `POST_VER_ROWS=2`, `POST_EVA_ROWS=59`, `POST_USR_ROWS=2`, `POST_UCP_ROWS=0`.
  2. **Rollback completo:** `DROP TABLE RL_USUARIO_MODULOS`, `DROP TABLE RL_MODULOS`, `DROP SEQUENCE SEQ_RL_MODULOS` → `RB_MOD_EXISTS=0`, `RB_USM_EXISTS=0`, `RB_SEQ_EXISTS=0`, `RB_FAM_ROWS=4`, `RB_EVA_ROWS=59` (reversibilidad 100 % acreditada sin alterar datos existentes).
  3. **Re-aplicación:** estado idéntico al paso 1.
  4. **Re-ejecución idempotente:** `0` errores, conteos inalterados.

---

## 3. Hallazgo secundario de conexión local (`user-secrets`) y aislamiento de prueba HTTP

Durante el primer intento con la API temporal en `http://127.0.0.1:5045` (`Database__Profile=LOCAL_XE`), `ModuloAuthorizeAttribute` devolvió `503` tras exactamente `10.0s` por petición. El diagnóstico de solo lectura en `rl-oracle-xe-local` demostró:
- `listener.log` registró `establish * XE * 0` desde `RL.API.dll` (conectividad TCP y servicio `XE` correctos).
- `SYS.USER$` registró `RIESGO_LAVADO|LCOUNT=19|ASTATUS=0`, acreditando que la contraseña configurada en `dotnet user-secrets` (`ConnectionStrings:OracleDB_LocalXE`) no coincidía con la contraseña del usuario `RIESGO_LAVADO` dentro del contenedor local, activando el retardo de 10 segundos de `ORA-01017` de Oracle 11g.

Para completar la certificación HTTP **sin modificar `dotnet user-secrets` ni la contraseña de `RIESGO_LAVADO`**, el script temporal creó una cuenta de solo lectura efímera `RL_P06R4_RO` exclusivamente dentro de `rl-oracle-xe-local` (con `CREATE SESSION`, `SELECT` sobre tablas de `RIESGO_LAVADO` y trigger de sesión `CURRENT_SCHEMA=RIESGO_LAVADO`) y la eliminó automáticamente al terminar (`TEMP_USER_EXISTS=0`, `TEMP_TRG_EXISTS=0`).

---

## 4. Resultados HTTP reales en API temporal separada (`http://127.0.0.1:5045`, `Database__Profile=LOCAL_XE`)

| Escenario | Solicitud / Condición | Resultado HTTP | Evidencia verificada |
| :--- | :--- | :--- | :--- |
| **T1 — Swagger** | `GET /swagger/v1/swagger.json` | **200** | Endpoint `/api/matrices-riesgos/evaluaciones/consolidadas` registrado (`true`), `DatabaseProfile=LOCAL_XE`, puerto `5045` |
| **T2 — Sin token** | `GET /api/matrices-riesgos/evaluaciones/consolidadas` | **401** | Rechazo `Bearer` anónimo (`DenyAnonymousAuthorizationRequirement`) |
| **T3 — Sin módulo 10** | JWT activo `USR_ID=2` (solo `MOD_ID=2`) | **403** | `{"success":false,"mensaje":"No tiene permiso para acceder a este módulo."}` |
| **T4 — Modo `PREDETERMINADA`** | JWT activo `USR_ID=1` (`MOD_ID=10`), `?modo=PREDETERMINADA` | **200** | `modoAplicado="PREDETERMINADA"`, `sinFamiliaPredeterminada=false`, `familiaResueltaId=1` (`BLOCK7_FAMILIA`), `totalEvaluaciones=0`, `totalRiesgos=0`, `opciones.familias=4` (entorno XE; distinto de las 2 familias reportadas en entorno institucional), `opciones.versiones=1` |
| **T5 — Modo `FAMILIA` (`familiaId=3`)** | `?modo=FAMILIA&familiaId=3&pagina=1&registrosPorPagina=10` | **200** | `totalEvaluaciones=59`, `totalRiesgos=59`, `pagina=1`, `registrosPorPagina=10`, `totalPaginas=6`, `items=10` (1 fila única por `evaId`), `versiones=[verId:61 v1 PUBLISHED totalEvaluaciones:59]`, `registradores=1` |
| **T6 — Modo `TODAS_AUTORIZADAS` pág. 2** | `?modo=TODAS_AUTORIZADAS&pagina=2&registrosPorPagina=10` | **200** | `totalEvaluaciones=59`, `totalRiesgos=59`, `pagina=2`, `totalPaginas=6`, `items=10`, conjunto de `evaId` completamente disjunto de la página 1 |
| **T7a — Filtros combinados + `H04=A`** | `familiaId=3&versionId=61&registradorId=1&fechaRegistroDesde=2026-09-17&fechaRegistroHasta=2026-09-17` | **200** | `totalEvaluaciones=59`, `items=10` (rango calendario inclusivo operativo) |
| **T7b — Rango vacío (sin error)** | `familiaId=3&fechaRegistroDesde=2099-01-01&fechaRegistroHasta=2099-01-02` | **200** | `totalEvaluaciones=0`, `items=0` (estado vacío excluyente sin error) |
| **T8a — Revocación en caliente** | `DELETE (USR_ID=1, MOD_ID=10)` y reenvío del **mismo JWT** | **403** | Rechazo inmediato (`No tiene permiso para acceder a este módulo.`) sin esperar expiración de JWT |
| **T8b — Restauración de permiso** | `INSERT (USR_ID=1, MOD_ID=10)` y reenvío del **mismo JWT** | **200** | Acceso restaurado inmediatamente |

---

## 5. Límites, preservación y siguiente paso

- **Diferencia de datos XE vs institucional:** Las `4` familias (`BLOCK7_FAMILIA`, `MATRIZ_RIESGOS_LAFT` y `2` sintéticas `H02_*`) y `59` evaluaciones probadas pertenecen exclusivamente a `rl-oracle-xe-local` y no equivalen a los datos ni a las `2` familias del entorno institucional.
- **Sin cambios de código ni CI redundante:** No se modificó ningún archivo de código fuente ni de pruebas; el Quality Gate [50065891167](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50065891167) (`58/58 PASS`) sobre `d23bc2b6f274bbbe26670a7a278e54c69f0ece52` permanece vigente.
- **Siguiente paso exclusivo del propietario:** UAT visual y funcional personal de Javier sobre su sesión protegida (`http://localhost:4200`), tras la cual podrá decidir el cierre de P06. No se inicia P07.
