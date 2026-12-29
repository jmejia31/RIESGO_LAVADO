# Expediente Técnico Consolidado — Issue #66 · Punto P14 · Motor Dinámico Universal, Correcciones HTTP 500, Evidencias, Bloque 6 y Generalización

- **Fecha local:** 2026-12-28 19:08 -06:00
- **Autor:** `ANTIG`
- **Rama:** `desarrollo`
- **Órdenes vinculantes acumuladas:**
  - [issuecomment-8164100784](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-8164100784) y [issuecomment-8165113325](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-8165113325) (Motor dinámico universal, recuperación automática y Bloque 6)
  - [issuecomment-8167119986](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-8167119986), [issuecomment-8167161272](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-8167161272) y [issuecomment-8167207226](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-8167207226) (Generalización obligatoria 9/10/15/20 campos, etiquetas/porcentajes, evidencias y HTTP 500)
  - [issuecomment-8167569108](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-8167569108), [issuecomment-8168187769](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-8168187769) y [issuecomment-8168560988](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-8168560988) (Orden correctiva consolidada, ampliación, consistencia de porcentajes en Consulta/Edición, sincronización entre pestañas/sesiones vía `BroadcastChannel` y matriz exhaustiva 82/82)
- **Estado:** `READY_FOR_INDEPENDENT_REVIEW` (`P14_CLOSED=NO`, `NEXT_POINT=NOT_AUTHORIZED`, `DDL=NO`)
- **`BASE_SHA`:** `33df28674496730a855f8fb4e4040a22b3ca06cc`
- **`SOURCE_CODE_SHA`:** `1a4721dfc49e4475107af67cc0e18dfc14eff19e`
  - Cadena de commits de código sobre `33df2867`: `aadbe877` → `f9db34fa` → `9e2dc787` (docs) → `b32d7995` → `4eeb4377` → `d90433eb` → `b79eb47f` → `11f1cff7` → `534591a6` → `f35eb6b9` → `69bda9d3` → `9663c956` → `ec4338f5` (docs) → `1a4721df`.
- **Quality Gate final verificado:** [52423245015](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/52423245015) — **`completed / success`** (**58/58 PASS, 0 FAIL, 0 SKIP**; `Detect CI scope`: 6 PASS / 2 SKIP / 0 FAIL; `SECURITY_SCAN=PASS`)
- **Matriz exhaustiva 82/82 (1 a 1, sin agrupar):** [`ISSUE-66-P14-MATRIZ-82-CAMPOS-MP01-V2-2026-12-28.md`](ISSUE-66-P14-MATRIZ-82-CAMPOS-MP01-V2-2026-12-28.md)

---

## 1. Respaldos verificados antes de cada intervención

| Momento | Ruta local | SHA base | `git bundle verify` | SHA-256 |
| --- | --- | --- | --- | --- |
| Pre-corrida 1 (Definitiva) | `database_custodia_local/Respaldos/Issue-66-Punto-14/issue66-p14-definitiva-33df2867-20261228.bundle` | `33df28674496730a855f8fb4e4040a22b3ca06cc` | PASS (`is okay`) | `55B4626D5F43219E84CA9AAB809BAE1730F58DBB2F8146CD688B60C5D2DA3263` |
| Pre-corrida 2 (Seguimiento) | `database_custodia_local/Respaldos/Issue-66-Punto-14/issue66-p14-seguimiento-aadbe877-20261228.bundle` | `aadbe877105f1649242aab8ea0b2e184d31631b5` | PASS (`is okay`) | `5B6C0914271E1126A6CAF913BFAE0CE32571FE37F1351DD58B0E6C6994CC67DB` |
| Pre-corrida 3 (Generalización) | `database_custodia_local/Respaldos/Issue-66-Punto-14/issue66-p14-generalizacion-9e2dc787-20261228.bundle` | `9e2dc787758101c79a82383610fd952522d2d94c` | PASS (`is okay`) | `8F15B5CE5A4AAA1FC1904D5C3B87EF9C7D8E0ECA39AAF0457FB10649EDDC20E9` |
| Pre-corrida 4 (Consolidada `#8167569108`) | `database_custodia_local/Respaldos/Issue-66-Punto-14/issue66-p14-consolidada-4eeb4377-20261228.bundle` | `4eeb4377d56a3f03d37523a44a652391c074a57e` | PASS (`is okay`) | `661BF192E938FF2B65A8E7D938A4C1037F575F1347A105846034CB84C5017B9A` |
| Pre-corrida 5 (Ampliación `#8168187769`) | `database_custodia_local/Respaldos/Issue-66-Punto-14/issue66-p14-ampliacion-11f1cff7-20261228.bundle` | `11f1cff72730c9b20ee0f167bd7c5621c3c06153` | PASS (`is okay`) | `60724B3444687D90A856ACFFBD3E5028A4B408C15533467591E343C1D64A1370` |
| Pre-corrida 6 (`#8168560988` + ref remota `respaldo/issue-66-p14-8168560988-ec4338f5-20261228`) | `database_custodia_local/Respaldos/Issue-66-Punto-14/issue66-p14-8168560988-ec4338f5-20261228.bundle` | `ec4338f520c3eb37c8efe42ba0925cd78e808341` | PASS (`is okay`) | `B487AFB9994D2349B0CA6D448EB40BA4110938750ABE55868E796E4DA6580A72` |

---

## 2. Causas raíz demostradas y correcciones implementadas

### 2.1 Causas raíz exactas de los dos errores HTTP 500 (evidencia de log local sanitizada)
1. **HTTP 500 al guardar Bloque 1 / Bloque 4 (`Respuesta al riesgo`, ej. «Evitar» en evaluación `#119`):**
   - **Endpoint afectado:** `PUT /api/matrices-riesgos/evaluaciones/{id}/borrador`.
   - **Excepción exacta:** `Oracle.ManagedDataAccess.Client.OracleException: ORA-12899: value too large for column "DNP_IHSS"."RL_MR_PROYECCIONES_EVALUACION"."PROY_NIVEL_RESIDUAL" (actual: 23, maximum: 20)`.
   - **Causa:** El valor calculado `"Riesgo no significativo"` (23 caracteres) excedía `VARCHAR2(20)` en `PROY_NIVEL_RESIDUAL`, provocando rollback transaccional del borrador y dejando sin persistir `Respuesta al riesgo`.
   - **Corrección (`MatricesRiesgosRepository.cs`):** Agregada `NormalizarNivelParaColumnaProyeccion`, que mapea `"Riesgo no significativo"` → `"NO_SIGNIFICATIVO"` (16 caracteres) y acota `PROY_NIVEL_INHERENTE`, `PROY_NIVEL_RESIDUAL` y `PROY_RESPUESTA_RIESGO` a máximo 20 caracteres, preservando íntegro el texto completo `"Riesgo no significativo"` en `EVA_DATA_CALC_JSON` (Bloque 3 intacto). `DDL=NO`.
2. **HTTP 500 al guardar seguimiento de controles (`#17` / `#18`) en Bloque 6:**
   - **Endpoint afectado:** `PUT /api/matrices-riesgos/monitoreo/controles/{controlId}`.
   - **Excepción exacta:** `Oracle.ManagedDataAccess.Client.OracleException: ORA-12899: value too large for column "DNP_IHSS"."RL_AUDITORIA"."AUD_ACCION" (actual: 16, maximum: 10)`.
   - **Causa:** `MatricesRiesgosMonitoreoRepository.ActualizarMonitoreoControlAsync` insertaba la literal `"UPDATE_MONITOREO"` (16 caracteres) en `RL_AUDITORIA.AUD_ACCION VARCHAR2(10)`, provocando rollback de la actualización del control.
   - **Corrección (`MatricesRiesgosMonitoreoRepository.cs`):** Se registra `AUD_ACCION = "UPDATE"` (6 caracteres) conservando `TipoOperacion = "UPDATE_MONITOREO"` en el detalle JSON de auditoría. `DDL=NO`.

### 2.2 Evidencias: separación estricta de `VER`, `DESCARGAR` y `ELIMINAR` + eliminación de error contradictorio
- **Endpoint de streaming seguro:** `GET /api/matrices-riesgos/evidencias/{id:long}/archivo?inline=true|false` (`MatricesRiesgosController.cs`, `IMatricesRiesgosAppService.cs`, `CachedMatricesRiesgosAppService.cs`, `MatricesRiesgosAppService.cs`, `matrices-riesgos.service.ts`), con resolución segura `FileUploadPolicyValidator.ResolveSafePath`, validación MIME, `X-Content-Type-Options: nosniff`, `Content-Disposition: inline` (Ver) o `attachment` (Descargar) y `[AuditRequired]`.
- **Vista previa embebida sin descarga automática (`matrices-riesgos-monitoreo-operativo.component.ts/.html`):** Reemplazado `window.open`/fallback de descarga por un modal institucional `<dialog>` con `<iframe>` (PDF/texto) e `<img>` (imágenes) mediante `DomSanitizer.bypassSecurityTrustResourceUrl` y acción de cierre `action="exit"` en footer (cumple `validate_modal_icon_contrast.test.js`). **Ver** nunca descarga el archivo; **Descargar** y **Desvincular** son acciones completamente independientes.
- **Eliminación de error contradictorio al cargar evidencia:** Si `POST /evidencias/cargar` y `POST /evidencias/vinculos` concluyen en HTTP 200, un fallo o timeout del refresco secundario de proyección ya no dispara un modal de error contradictorio ni oculta el éxito del vínculo guardado.

### 2.3 Efectividad operativa de controles (`RL_MR_EVALUACIONES_CONTROL`) vs. efectividad metodológica (Bloque 2)
- En `MatricesRiesgosMonitoreoRepository.ObtenerBloque6Async` y `InstitutionalProjectionReadRepository` (consultas por lote e individual), la columna `CON_EFECTIVIDAD_MONITOREO` ahora resuelve con sintaxis compatible Oracle 11g:
  ```sql
  COALESCE(
    c.CON_EFECTIVIDAD_MONITOREO,
    (SELECT MAX(ec.ECO_EFECTIVIDAD) KEEP (DENSE_RANK LAST ORDER BY ec.ECO_ID)
       FROM RL_MR_EVALUACIONES_CONTROL ec
      WHERE ec.ECO_CONTROL_ID = c.CON_ID)
  )
  ```
- Con esto, la evaluación operativa de efectividad registrada sobre un control (p. ej. 30 % en control `#18`) se proyecta en el Bloque 6 (campos `73`/`76`/`79`) sin mezclarse ni alterar la efectividad metodológica calculada en el Bloque 2 (90 %).

### 2.4 Motor dinámico universal, etiquetas legibles, fechas humanas y sincronización sin F5
- **Borradores y recuperación no destructiva:** `GuardarBorradorEvaluacionAsync`, `ActualizarBorradorEvaluacionAsync`, `ObtenerEvaluacionAsync` y `DynamicEvaluationProjectionService.TryMergeMissingCalculationsAsync` calculan y recuperan resultados disponibles (incluyendo ceros) sin sobrescribir históricos ni exigir completar campos no dependientes.
- **Etiquetas y porcentajes legibles (`DynamicEvaluationProjectionMapper.cs`):** Los campos numéricos calculados (`22`, `26`, `30`) ya no degradan a `"Etiqueta no disponible"`; porcentajes (`23`, `27`, `31`, `33`) se formatean como `90 %`; estados/efectividades de monitoreo (`71`, `72–80`) conservan texto y porcentaje legibles.
- **Fechas humanas en Bloque 4 (`dynamic-field-renderer.component.ts`):** `plaFechaInicio` y `plaFechaFin` se presentan en formato `dd/MM/yyyy` y `plaPresupuesto` con formato numérico limpio.
- **Sincronización automática entre interfaces sin F5 (`MatricesRiesgosSyncService`):** Bus reactivo compartido entre `MatricesRiesgosComponent`, `MatricesRiesgosMitigacionComponent` y `MatricesRiesgosMonitoreoOperativoComponent` que refresca proyecciones y Bloque 6 automáticamente al persistir controles, evaluaciones de efectividad, planes, actividades, observaciones, automonitoreos o evidencias.
- **Permisos de Observaciones 81–82 (`matrices-riesgos.component.ts`):** Campos `81` y `82` quedan `soloLectura: true, persistirRespuesta: false` dentro del formulario de evaluación, editándose únicamente desde el panel operativo autorizado por capacidades (`MATRICES_RIESGO_OBSERVACIONES_AREA_EDITAR` / `MATRICES_RIESGO_OBSERVACIONES_UGR_EDITAR`).

---

## 3. Matriz de trazabilidad campo por campo (Bloques 1–6 / 82 campos canónicos)

| Bloque | Campos (IDs canónicos) | Tipo / Origen | Quién puede editar | Persistencia / Tabla | Proyección y comportamiento verificado |
| --- | --- | --- | --- | --- | --- |
| **1. Identificación y Riesgo Inherente** | `1–2` (`No.`, `Código de Riesgo`), `8` (`Riesgo Inherente`) | Dato maestro (`RL_MR_RIESGOS`) | Solo lectura (vinculado al riesgo maestro) | `RL_MR_RIESGOS` / `EVA_RIESGO_ID` | Se resuelve dinámicamente del riesgo seleccionado; dispara recálculo al cambiar riesgo |
| **1. Identificación y Riesgo Inherente** | `3–7`, `9–11`, `14–19` (Área, Tipo, Procedimiento, Objetivo, Evaluación, Frecuencia, Impacto, Responsable, Régimen, Transversalidad, GTIC) | Captura editable (`INPUT` / `SELECT`) | Usuario autorizado en borrador/edición | `RL_MR_EVALUACIONES_RIESGO.EVA_DATA_JSON` | Persiste aunque falten otros obligatorios; `AMENAZAS/VULNERABILIDADES/ACTIVOS_GTIC` opcionales por defecto |
| **1. Identificación y Riesgo Inherente** | `12` (`Valor del Riesgo Inherente`), `13` (`Nivel de Riesgo Inherente`) | Calculado (`FORMULA`) | Solo lectura (motor) | `EVA_DATA_CALC_JSON` + `PROY_NIVEL_INHERENTE` (acotado 20 chars) | Recálculo automático en vivo y en guardado de borrador; sin `ORA-12899` |
| **2. Identificación y Evaluación de Controles** | `20`, `24`, `28` (Descripción controles), `21`, `25`, `29` (Escala de efectividad) | Captura editable (`INPUT` / `SELECT`) | Usuario autorizado en edición | `EVA_DATA_JSON` | Alimenta fórmulas de nivel y % de efectividad |
| **2. Identificación y Evaluación de Controles** | `22`, `26`, `30` (Nivel efectividad), `23`, `27`, `31`, `33` (% efectividad y ETP) | Calculado (`FORMULA`) | Solo lectura (motor) | `EVA_DATA_CALC_JSON` + `EVA_ETP` | Corregido mapper: números (`5`) y porcentajes (`90 %`) legibles sin `"Etiqueta no disponible"`; independiente de efectividad operativa Bloque 6 |
| **2. Identificación y Evaluación de Controles** | `32` (`Nivel de Automatización de los Controles`) | Proyección operativa (`RL_MR_CONTROLES_RIESGO`) | Panel Mitigación/Controles embebido | `RL_MR_CONTROLES_RIESGO` | Sincroniza en vivo vía `MatricesRiesgosSyncService` |
| **3. Evaluación del Riesgo Residual** | `34` (`Riesgo Residual`), `35` (`Frecuencia Residual`), `36` (`Impacto Residual`), `37` (`Valor Riesgo Residual`), `38` (`Nivel Riesgo Residual`) | Calculado (`FORMULA`) — **APROBADO / INTACTO** | Solo lectura (motor) | `EVA_DATA_CALC_JSON` + `EVA_VRR` + `PROY_NIVEL_RESIDUAL` (`NO_SIGNIFICATIVO` en columna 20 chars, texto completo en JSON) | Preservado íntegro (`1 / 1 / 1 / Riesgo no significativo`); eliminada causa raíz `ORA-12899` |
| **4. Tratamiento y Mitigación** | `39` (`Respuesta al Riesgo`) | Captura editable (`SELECT`) | Usuario autorizado en edición | `EVA_DATA_JSON` + `PROY_RESPUESTA_RIESGO` | Guardado HTTP 200 verificado tras corregir `ORA-12899` en `PROY_NIVEL_RESIDUAL` |
| **4. Tratamiento y Mitigación** | `40–49` (Planes, cantidad acciones, actividades, presupuesto, fechas inicio/fin, responsables, avance) | Proyección operativa (`RL_MR_PLANES`, `RL_MR_ACTIVIDADES`) | Panel Mitigación embebido / pestaña Mitigación | `RL_MR_PLANES` / `RL_MR_ACTIVIDADES` | Fechas en `dd/MM/yyyy`; contadores exactos por entidad; sincronización sin F5 |
| **5. Cálculos Auxiliares y Verificaciones** | `50–69` (20 campos auxiliares) | Calculado (`FORMULA`) | Solo lectura (motor) | `EVA_DATA_CALC_JSON` | Reconstrucción automática no destructiva en lectura y recálculo en vivo |
| **6. Señales de Alerta y Automonitoreo** | `70` (`Señales de Alerta`), `71` (`Estado del Riesgo`) | `OPERATIONAL` | Solo lectura en formulario; alta/edición en panel Monitoreo embebido | `RL_MR_SENALES_ALERTA`, `RL_MR_AUTOMONITOREO` | Proyectado y sincronizado en vivo sin F5 |
| **6. Señales de Alerta y Automonitoreo** | `72`, `75`, `78` (`Estado Control Prev/Det/Corr`) | `OPERATIONAL` | Panel Monitoreo (`PUT /monitoreo/controles/{id}`) | `RL_MR_CONTROLES_RIESGO.CON_ESTADO_MONITOREO` + `RL_AUDITORIA` (`AUD_ACCION="UPDATE"`) | Eliminado HTTP 500 `ORA-12899`; visible en `<select disabled>` |
| **6. Señales de Alerta y Automonitoreo** | `73`, `76`, `79` (`Evaluación Efectividad Control Prev/Det/Corr`) | `OPERATIONAL` | Panel Monitoreo / Evaluaciones de Control | `COALESCE(CON_EFECTIVIDAD_MONITOREO, última ECO_EFECTIVIDAD)` | Proyecta efectividad operativa real (ej. 30 % control `#18`) sin confundirla con el 90 % metodológico |
| **6. Señales de Alerta y Automonitoreo** | `74`, `77`, `80` (`Evidencia(s) Control Prev/Det/Corr`) | `OPERATIONAL` | Panel Monitoreo (Cargar / Ver / Descargar / Desvincular) | `RL_MR_EVIDENCIAS`, `RL_MR_EVIDENCIAS_VINCULOS` | Modal embebido para Ver (sin auto-descarga); Descargar y Desvincular independientes; sin error contradictorio |
| **6. Señales de Alerta y Automonitoreo** | `81` (`Observaciones del Área`), `82` (`Observaciones UGR`) | `OPERATIONAL` (por capacidad) | Solo panel Monitoreo con `OBSERVACIONES_AREA_EDITAR` / `OBSERVACIONES_UGR_EDITAR` | `RL_MR_AUTOMONITOREO` | Solo lectura en formulario de evaluación; sincronización automática tras guardar |

---

## 4. Prueba obligatoria de generalización (formularios de 9, 10, 15 y 20 campos)

Implementada en `backend/RL.API.Tests/Features/MatricesRiesgos/DynamicFormGeneralizationTests.cs`:
- **`[Theory]` con `InlineData(9)`, `InlineData(10)`, `InlineData(15)`, `InlineData(20)`:** crea definiciones dinámicas sintéticas sin plantilla de 82 campos, evalúa creación, edición, recálculo en cascada entre secciones (incluyendo resultado `0`), recuperación automática no destructiva de cálculos faltantes, proyección dinámica y exportaciones físicas **PDF y Excel** verificando que solo se incluyan los campos exactos del formulario.
- **`DescargarEvidenciaFisica_StreamsPdfSafelyAndRejectsMissingOrTraversal`:** certifica el streaming físico de evidencias PDF con `inline=true/false` y rechazo de rutas inexistentes o *path traversal*.
- **`DynamicProjection_CalculatedNumericLevelsPercentagesAndMonitoringStatuses_RenderReadableValues`:** certifica niveles numéricos (`5`), porcentajes (`90 %`) y estados de monitoreo legibles sin `"Etiqueta no disponible"`.
- **`NormalizarNivelParaColumnaProyeccion` (prueba unitaria):** certifica mapeo `Riesgo no significativo` → `NO_SIGNIFICATIVO` y límite estricto ≤ 20 caracteres.
- **Specs Angular (`matrices-riesgos-monitoreo-operativo.component.spec.ts`):** vista previa embebida sin `window.open`/descarga, sincronización automática vía `MatricesRiesgosSyncService` sin F5 y ausencia de error contradictorio ante fallo del refresco secundario de proyección.

---

## 5. Resultados verificados en Quality Gate final

- **Workflow:** [Quality Gate 52423245015](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/52423245015) sobre `SOURCE_CODE_SHA = 1a4721dfc49e4475107af67cc0e18dfc14eff19e` (precedido por [52418662173](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/52418662173) 58/58 PASS sobre `9663c956`).
- **Resultado:** **`completed / success`** — **58/58 pasos PASS, 0 FAIL, 0 SKIP** (`Detect CI scope`: 6 PASS / 2 SKIP / 0 FAIL; `SECURITY_SCAN=PASS`).
- **Formato humano consistente y sincronización entre sesiones (`1a4721df`):** `evaluacion-detalle-dinamico.component.ts` formatea `Efectividad Total Ponderada` y demás porcentajes persistidos (`0.9` → `90%`) de forma consistente con Edición sin alterar el cálculo; `dynamic-field-renderer.component.ts` resuelve `tipoDato` también por `clave` y muestra guía explícita para crear actividades reales vinculadas en Bloque 4; `MatricesRiesgosSyncService` propaga mutaciones entre pestañas vía `BroadcastChannel` aislado por `sessionEpoch` y `originTabId`.
- **Suites confirmadas en CI:** Analizadores .NET sin advertencias bloqueantes, compilación Release, suite completa backend + generalización 9/10/15/20 campos, Oracle XE (16/16 repositorio + 59 identidades + 30 transiciones + 34 fórmulas + 2,006 cálculos), 1,397/1,397 pruebas unitarias Angular, 111/111 pruebas E2E Playwright, validador de contraste/iconos de modales, auditoría de seguridad npm y construcción de contenedores multistage no-root.
- **Ejecución local:** Cero builds, tests, lint, Docker, Oracle XE ni UAT visual locales (por restricción explícita). `git diff --check` PASS.
- **Nota operativa para UAT local de Javier:** Al reiniciar las pruebas visuales locales, actualizar la copia local (`git pull origin desarrollo`) y recompilar/reiniciar el backend y frontend locales para reemplazar el binario previo a `d90433eb`.
- **Estado de cierre:** **`STATUS=READY_FOR_INDEPENDENT_REVIEW`**, **`P14_CLOSED=NO`** (pendiente UAT visual de Javier y revisión independiente de CHAT), **`NEXT_POINT=NOT_AUTHORIZED`** (`P15–P17` no iniciados).
