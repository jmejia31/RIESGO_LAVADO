# Guía DBA — Matrices de Riesgos

## Conexión y orden

Conectarse mediante el alias institucional `hpprod1` al esquema `RIESGO_LAVADO` sin registrar credenciales. Orden: backup autorizado, `oracle/01_preflight_release.sql`, install/upgrade controlado, seeds autorizados, postflight. El entrypoint destructivo de transición no forma parte de una ejecución automática.

## Queries read-only esenciales

```sql
SELECT SYS_CONTEXT('USERENV','CURRENT_SCHEMA') FROM DUAL;
SELECT VER_ID, VER_CODIGO, VER_VERSION, VER_ESTADO, VER_VIGENTE, VER_HASH
  FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID IN (61,63);
SELECT COUNT(*) FROM RL_MR_RIESGOS;
SELECT COUNT(*) FROM RL_MR_EVALUACIONES_RIESGO WHERE EVA_VERSION_ID=61;
SELECT COUNT(*) FROM USER_OBJECTS WHERE OBJECT_NAME LIKE 'RL_MR_%' AND STATUS <> 'VALID';
SELECT TABLE_NAME, CONSTRAINT_NAME, STATUS FROM USER_CONSTRAINTS
 WHERE TABLE_NAME LIKE 'RL_MR_%' AND STATUS <> 'ENABLED';
```

## Preflight/postflight

Los scripts de deployment detienen la ejecución ante schema incorrecto, objeto faltante, V1 alterada, V2 publicada, duplicados, huérfanos, JSON inválido u objetos inválidos. No contienen DML.

## Seeds y migración

Las semillas institucionales son distintas de `TEST_DATA`. Los placeholders `GTIC`/`MITIGAR` no deben entrar en un seed productivo. La utilidad aprobada es `tools/MatricesRiesgosMigrator`; usar dry-run, backup previo, `ENRICH_EXISTING` e idempotencia. No remigrar los 59 históricos durante Fase 7.

## Gobernanza de versiones de catálogos — Issue #65, transición 67–70

La configuración de catálogos admite dos estados que no deben confundirse:
`BasePersisted` (sin columnas de gobernanza) y `Governed` (ocho columnas).
La presencia de ocho columnas **no garantiza** que Oracle haya sustituido la
restricción heredada `UQ_RL_MR_CAT_COD`. En estado híbrido `Governed` con
restricción antigua, los cambios directos funcionan, pero «Crear nueva versión»
no puede insertar la v2.

El migrador comprueba adicionalmente las restricciones y el índice de unicidad:
`BaseUpgrade`, `HybridConstraintUpgrade` o `AlreadyApplied`. Los esquemas
parciales/desconocidos **se bloquean** para reconciliación DBA. En estado híbrido
se completa la transición **sin retransferir roles ni modificar CAT_VERSION o
hashes ya gobernados**. Para comparar la última revisión gobernada con el
catálogo maestro, el preflight usa solo elementos activos; los inactivos
permanecen en el maestro y en la administración cotidiana.

Secuencia obligatoria para el propietario y DBA autorizados:

1. Confirmar entorno, esquema y conexión, establecer una ventana sin escritores,
   obtener respaldo restaurable DataPump/RMAN, checksum, inventario de constraints,
   conteos, hashes y prueba de restauración en un objetivo aislado. **CI verde
   no autoriza por sí solo ejecutar DDL institucional.**
2. En Oracle XE **aislado**, probar preflight, apply, postcheck, repetición idempotente,
   creación v2 DRAFT, verificación de v1/hashes/dependencias y restauración.
   Usar `RL_ORACLE_CONNECTION_STRING` de forma segura, sin imprimir credenciales.
3. Preflight solo lectura:
   `dotnet run --project tools/MatricesRiesgosMigrator -- --preflight-catalog-governance`
   Debe mostrar `PASS_NEEDS_DDL_68` y la etapa reconocida, o
   `PASS_IDEMPOTENT` con postcheck completo. Cualquier FAIL bloquea apply.
4. Solo con autorización DBA y respaldo comprobado:
   `dotnet run --project tools/MatricesRiesgosMigrator -- --apply-catalog-governance`
   El migrador verifica 67, aplica 68 mediante identificador de sesión
   controlado, ejecuta 69 y validador autoritativo .NET. No ejecutar 68 manualmente.
5. Repetir preflight y
   `dotnet run --project tools/MatricesRiesgosMigrator -- --verify-catalog-governance-postcheck`.
   Verificar constraints, índices, datos, revisiones, hashes y dependencias.
   Si falla, **detener escrituras** y activar plan DBA. El DDL Oracle hace
   COMMIT implícito: `ROLLBACK` no recupera todos los cambios; el script 70
   **no es** un rollback universal.
6. Con esquema certificado, el propietario prueba voluntariamente v2 de
   «Catálogo de prueba Nivel 5», borrador, revisión, aprobación, publicación,
   historia v1 y hashes. No cerrar Nivel 5 por el solo cambio estructural.

**Restricciones:** no tocar producción, `main`, MP01, ni fórmulas,
funciones o parámetros ya publicados. No eliminar restricciones sin instalar
y verificar las nuevas. No sobrescribir revisiones, hashes ni dependencias
existentes para hacer pasar las pruebas.

## Backup/restore

Usar Data Pump o mecanismo institucional con `CONTENT=ALL`, incluyendo metadatos y datos del esquema autorizado. Verificar archivo, checksum, log de exportación, tamaño y fecha. Restaurar únicamente en un objetivo aislado, validar objetos/constraints/versiones/conteos y ejecutar smoke. No se incluyen passwords ni wallets en el repositorio.

## Rollback

El rollback normal es lógico y conserva V1, sus 59 evaluaciones y los riesgos. `05_rollback_v2_draft_guarded.sql` solo puede retirar V2 si permanece DRAFT, vigente 0, hash esperado y sin bindings; requiere el argumento explícito y debe ejecutarse con respaldo validado.
