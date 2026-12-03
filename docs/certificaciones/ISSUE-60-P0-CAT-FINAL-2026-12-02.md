# Issue #60 — P0-CAT-FINAL: evidencia de selector de snapshot

**Autor:** COD (CODEX)
**Fecha local:** 2026-12-02 19:38 -06:00
**Rama objetivo:** `desarrollo`
**SOURCE_CODE_SHA:** `b2bcd783a8f4f7b1aa462e55b5de4c8a119fd54d`
**EVIDENCE_COMMIT_SHA:** pendiente del commit documental
**Estado:** `PARTIAL_CORRECTION_READY_FOR_REVIEW`; Issue #60 continúa abierta.

## Alcance de esta evidencia

La creación de una versión leía una sola fila MP01 v1 y respondía error si aparecía otra. El selector actualizado verifica hash e inventario canónico de cada candidata, omite candidatas inválidas, acepta filas duplicadas solo cuando sus snapshots coinciden y rechaza snapshots canónicos conflictivos sin escoger arbitrariamente.

La prueba unitaria usa fixtures sintéticos; no lee ni publica datos de MP01 real.

## Verificación ejecutada

- `dotnet test backend/RL.API.Tests/RL.API.Tests.csproj --configuration Release --no-restore`: **1417 PASS, 0 FAIL, 20 SKIP**.
- Angular unit tests: **1202 PASS / 109 archivos**.
- `npm run build`: **PASS**, con warnings existentes de presupuesto SCSS y dependencia CommonJS.
- `npm run lint`: **PASS**.
- `git diff --check` con `core.whitespace=cr-at-eol`: **PASS**.
- Las pruebas XE fueron omitidas/no ejecutadas en esta máquina; no se declara validación física de base de datos.

## Límites

Este cambio corrige la selección ambigua de MP01 v1. No certifica una biblioteca institucional independiente, persistencia global, crecimiento dinámico 9→10→11, escrituras transaccionales de catálogos, recuperación de borradores, eliminación segura entre dependencias, validación navegador/API/Oracle XE ni la evaluación de seis bloques y trazabilidad 82/34. Esos remanentes requieren implementación adicional y prueba con Oracle XE descartable.

El árbol limpio objetivo no contiene el panel visual “Biblioteca institucional” ni controles de propuesta/revisión. La inspección de navegador no pudo autenticarse: localhost estaba en login por renovación rechazada. No se afirma una verificación visual autenticada.

## Restricciones observadas

No se modificaron MP01 real, Oracle institucional, Excel original, `main`, producción, fórmulas, catálogos institucionales ni Issue #61. No se ejecutó ni se propuso ejecutar DDL contra Oracle institucional.

## Procedencia y hashes

La fuente del cambio es el código versionado de la rama `desarrollo`; los fixtures de pruebas son sintéticos. Los SHA de fuente y evidencia se completarán tras commit y publicación. No se incluyen datos de clientes, dumps, secretos ni logs operativos.
