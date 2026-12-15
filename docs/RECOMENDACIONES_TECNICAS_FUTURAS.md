# RIESGO_LAVADO — Recomendaciones técnicas para versiones futuras

**Registro:** RT-001  |  **Fecha:** 15 de diciembre de 2026  
**Tema:** Evolución del versionamiento de catálogos del módulo Matrices de Riesgos (Nivel 5)  
**Clasificación:** MEJORA FUTURA — NO AUTORIZADA PARA IMPLEMENTACIÓN ACTUAL  
**Decisión vigente:** continuar con la **opción B** (versiones físicas del catálogo en `RL_MR_CATALOGOS`).  
**Referencia:** [Issue #65](https://github.com/jmejia31/RIESGO_LAVADO/issues/65).  
**Evidencia funcional disponible al registrar:** [Quality Gate #49585836103](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/49585836103), `SUCCESS`, SHA `a396966922138b5776b2e2715d283b46c36f7b87`. Este resultado prueba la suite de CI del commit indicado, **no** autoriza DDL en Oracle institucional ni reemplaza la aceptación visual/funcional del propietario.

## RT-001 — Separar el catálogo maestro de sus versiones (alternativa A)

### Contexto y problema

El modelo vigente crea una versión nueva insertando otra fila en `RL_MR_CATALOGOS`, conservando el mismo código canónico, con diferente `CAT_ID` y `CAT_VERSION`. Esto exige que las restricciones físicas admitan múltiples filas del mismo código y que exista exactamente un estado activo válido según la gobernanza. La restricción histórica `UQ_RL_MR_CAT_COD`, si sigue presente, impide la inserción de una v2 aun cuando existan las ocho columnas de gobernanza. La corrección inmediata está orientada a reconocer y completar de forma controlada la transición de restricciones de Oracle (scripts 67–70).

La estructura no es necesariamente incorrecta; sí aumenta el acoplamiento entre **identidad del catálogo**, **identidad de una versión** y **estado administrativo**. Al ampliarse las funcionalidades podría resultar menos uniforme que el tratamiento de Fórmulas, Funciones y Parámetros.

### Alternativa A — propuesta para estudiar después de la entrega

Adoptar conceptualmente un esquema de dos niveles:

- **`RL_MR_CATALOGOS`:** una sola identidad lógica por código institucional; descripción/metadatos estables.
- **`RL_MR_CATALOGO_VERSIONES` (nombre propuesto, no aprobado):** una fila por versión física, vinculada al catálogo maestro, con versión, estado, hash, actor, fechas, aprobación, actividad y reglas de concurrencia.
- **Elementos y revisiones:** asociar inequívocamente los elementos/snapshots a la versión correspondiente, sin confundir **versión publicada** con **revisión interna del snapshot**. La tabla existente `RL_MR_CATALOGOS_REVISIONES` debe inventariarse antes de decidir si se conserva, adapta o migra.
- **Referencias publicadas:** migrar o adaptar de forma explícita `RCD_VERSION_ID`, `RCD_REVISION_ID`, hashes, dependencias y pines históricos del motor de cálculo. Ninguna fórmula o evaluación histórica puede quedar apuntando a una versión equivocada.
- **API/UI:** revisar `/api/catalogos/matrices/{id}/versiones`, gestión de elementos, borradores, revisión, aprobación, retiro, activación, lectura de biblioteca y edición, garantizando compatibilidad de contratos o una transición versionada.

**Beneficio esperado:** separación clara entre identidad y versión, estructura conceptual homogénea con otros recursos, unicidad más sencilla para el catálogo maestro y extensibilidad administrativa. **No implica** que el comportamiento actual de la opción B sea incapaz de cumplir los requerimientos; la opción A sería una refactorización arquitectónica, no un arreglo rápido de HTTP 500.

### Alcance y riesgos que requieren análisis previo

1. Inventariar todas las consultas, FKs, servicios, repositorios, DTO, controladores, validadores, vistas, procesos de cálculo, auditoría, pruebas y procedimientos que referencian `CAT_ID`, `CAT_VERSION`, `CREV_CATALOGO_ID`, `RCD_VERSION_ID` o `RCD_REVISION_ID`.
2. Diseñar reglas de unicidad, estados, transiciones y bloqueo transaccional; prevenir versiones duplicadas, borradores simultáneos, aprobaciones contradictorias y carreras entre escritores.
3. Preparar migración sin pérdida de datos para catálogos vigentes, inactivos, retirados y borradores; conservar identificadores heredados mediante correspondencias verificables y pines históricos.
4. Reconciliar registros institucionales existentes, datos con variaciones de mayúsculas, snapshots CLOB, hashes SHA-256, auditoría y dependencias de publicaciones.
5. Preparar estrategia de coexistencia o corte controlado, respaldo restaurable, plan de reversión realista (DDL Oracle hace COMMIT implícito) y aprobación expresa del DBA.
6. Ejecutar regresiones físicas en Oracle XE aislado, pruebas API/UI, roles y autorización, integración de cálculos, dependencias, idempotencia y UAT del propietario.
7. Evitar modificaciones a `main`/PROD/MP01 y a recursos institucionales publicados sin una orden específica posterior.

### Estimación preliminar de esfuerzo (no es compromiso de entrega)

Para **un desarrollador dedicado con apoyo puntual DBA y UAT**, y siempre que el inventario no revele incompatibilidades mayores:

| Actividad | Días hábiles aproximados |
| --- | ---: |
| Inventario de dependencias y diseño detallado | 2–3 |
| Modelo Oracle, scripts y migración de datos | 3–5 |
| Refactor backend, repositorios, contratos, pines, auditoría | 5–8 |
| Ajustes de frontend y flujos administrativos | 2–4 |
| Pruebas automatizadas, Oracle XE y regresión | 3–5 |
| Preparación DBA, restauración, validación institucional y UAT | 2–4 |

**Rango de planeación:** aproximadamente **3 a 5 semanas de trabajo** en condiciones favorables (unas **15–25 jornadas**, con algunas actividades solapadas). El esfuerzo puede superar ese rango si hay dependencias históricas no documentadas, datos institucionales divergentes o fallos de regresión. Refinar la estimación después de un inventario de impacto en la rama vigente, **sin empezar la refactorización**.

### Decisión actual: continuar con la opción B

**Aprobado para continuidad funcional:** conservar el diseño actual en el que cada versión del catálogo tiene su propia fila de `RL_MR_CATALOGOS`, con unicidad gobernada por `CAT_CODIGO` + `CAT_VERSION` y controles sobre la versión activa. Completar la solución existente de la Issue #65, no reemplazarla.

**Condiciones obligatorias antes de aplicar la transición institucional:** último Quality Gate verde para el SHA de código, preflight de solo lectura sobre la BD correcta, respaldo comprobado y restaurable, autorización del propietario/DBA, prueba aislada y postcheck. La suite CI verde **no significa** que la BD institucional ya haya sido migrada. La validación manual desde la interfaz es responsabilidad del propietario.

**No hacer ahora:** crear `RL_MR_CATALOGO_VERSIONES`, migrar FKs/pines, rehacer APIs o iniciar trabajo de la alternativa A. No abrir una intervención funcional paralela por este registro documental.

### Criterio para reconsiderar RT-001

Reabrir el análisis **después** de estabilizar y entregar el Nivel 5, o si aparecen requisitos reales que la opción B no pueda satisfacer de manera sostenible (histórico complejo, escalabilidad operativa, fuerte convergencia contractual entre recursos o problemas de mantenimiento verificados). Requerirá una Issue independiente, análisis de impacto, estimación refinada, respaldo probado, autorización del propietario y plan de migración/rollback.

## Registro de decisiones

| ID | Propuesta | Prioridad | Decisión | Estado |
| --- | --- | --- | --- | --- |
| RT-001 | Separar catálogo maestro y versiones en tablas distintas (alternativa A) | Futura / no urgente | Diferida; no implementar durante Nivel 5 | PENDIENTE DE EVALUACIÓN FUTURA |

> **Nota de gobierno:** Este documento registra una recomendación; no es una orden de desarrollo, despliegue, cambio de base de datos ni cierre de la Issue #65.
