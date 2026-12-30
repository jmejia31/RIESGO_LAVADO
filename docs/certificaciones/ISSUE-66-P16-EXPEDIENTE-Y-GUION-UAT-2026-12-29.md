# Expediente Técnico y Guion de UAT — Issue #66 | P16 (Módulo Matrices de Riesgos)

- **Proyecto:** SGRLA-IHSS / `jmejia31/RIESGO_LAVADO`
- **Rama de trabajo:** `desarrollo`
- **Responsable técnico:** `ANTIG`
- **Responsable de UAT funcional/visual y aprobación final:** Javier Mejía (`jmejia31`)
- **Fecha local:** `2026-12-29 22:30 -06:00`
- **Estado de P15:** `P15: CERRADO — PASS` (certificación histórica `18d3794be912892b55204ca162e514249efe8136` / Quality Gate `52595604172` intacta).
- **Estado de P16:** **`P16 — PREPARADO PARA UAT DEL PROPIETARIO`** *(no cerrado ni certificado; el cierre requiere aprobación expresa del propietario tras ejecutar la UAT).*

---

## 1. Fase 0 — Respaldos y Trazabilidad Verificados

| Tipo de respaldo | Identificador / Ruta | SHA / Hash verificado | Estado |
|---|---|---|---|
| **Rama GitHub (nuevo respaldo P16)** | `backup/desarrollo-pre-p16-20261229` | `a2c4eebc1a830fd072c742ae4e428a59688c905e` | Verificado remotamente (`git ls-remote`) |
| Rama GitHub (respaldo previo Gestor de Roles) | `backup/desarrollo-pre-gestor-roles-20261229` | `8951fb60efeb7bcff3886a30bfd77dec54021c2c` | Intacto |
| Rama GitHub (respaldo previo Menú Jerárquico) | `backup/desarrollo-pre-menu-jerarquico-20261229` | `d0cbdac308a8cce96ff4c16afc28400c5481ab89` | Intacto |
| **Código certificado (`SOURCE_CODE_SHA`)** | `origin/desarrollo` (`07b48298` → `a2c4eebc` solo doc) | `07b48298373d64a9655497c40d26a76405ce20fd` | `0` archivos de código modificados desde el Gate verde |
| **Quality Gate vigente en GitHub Actions** | [Run 52672878660](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/52672878660) | `07b48298373d64a9655497c40d26a76405ce20fd` | **`completed / success`** |
| **Oracle `HIHSS / RIESGO_LAVADO`** | Solo lectura durante P16 (`0` DDL, `0` DML) | `SERVICE=HIHSS`, `INSTANCE=HIHSS2` | Intacto (sin intervenciones de escritura) |

---

## 2. Fase 1 — Auditoría Técnica de Dependencias (12 Dominios)

Auditoria ejecutada sobre el código actual (`07b48298373d64a9655497c40d26a76405ce20fd`, idéntico al `HEAD` funcional) y mediante consulta de **solo lectura** en Oracle institucional `HIHSS / HIHSS2 / RIESGO_LAVADO`.

### 2.1 Estado físico real verificado en Oracle `HIHSS / RIESGO_LAVADO`

- **Tablas operativas de Matrices de Riesgos (`13/13` limpias en `0`):**
  - `RL_MR_FAMILIAS_FORMULARIO = 0`, `RL_MR_VERSIONES_FORMULARIO = 0`, `RL_MR_EVALUACIONES_RIESGO = 0`, `RL_MR_RIESGOS = 0`, `RL_MR_CONTROLES_RIESGO = 0`, `RL_MR_EVALUACIONES_CONTROL = 0`, `RL_MR_PLANES = 0`, `RL_MR_ACTIVIDADES = 0`, `RL_MR_SENALES_ALERTA = 0`, `RL_MR_AUTOMONITOREO = 0`, `RL_MR_EVIDENCIAS = 0`, `RL_MR_PROYECCIONES_EVALUACION = 0`, `RL_MR_FLUJOS_EVALUACION = 0`.
- **Bibliotecas administrativas y motor de cálculo (100 % intactas e independientes de matrices):**
  - `RL_MR_CATALOGOS = 16` registros (`15` activos: `1` en `APPROVED` — `CAT_ID=64 MR_AREA_RESPONSABLE v2` con `19` elementos normalizados — y `14` en `LEGACY_REVIEW` activos; `1` `RETIRED` — `MR_AREA_RESPONSABLE v1`).
  - `RL_MR_FORMULAS = 34`, `RL_MR_FUNCIONES = 10`, `RL_MR_PARAMETROS_CALCULO = 3`, `RL_MR_REGLAS_CALCULO = 1`, `RL_MR_CALC_PUBLICACIONES = 47`, `RL_MR_CALC_PUBLICACION_DEPS = 81`.
- **Salud estructural y secuencias:**
  - `DISABLED_CONSTRAINTS = 0`, `DISABLED_TRIGGERS = 0`, `INVALID_MR_OBJECTS = 0`.
  - Las `11` secuencias `SEQ_RL_MR_*` verificadas con `CACHE_SIZE = 0` y `LAST_NUMBER` adelantado (`FAMILIAS=48`, `VERSIONES=167`, `EVALUACIONES=115`, `RIESGOS=113`, `CONTROLES=10053`, `PLANES=11`, `ACTIVIDADES=11`, `SENALES=154`, `AUTOMONITOREO=5`, `EVIDENCIAS=42`, `FLUJOS=81`).
- **Módulo y roles:**
  - `RL_MODULOS`: `MOD_ID = 10 | Matrices de Riesgos | /matrices-riesgos | ACTIVO = 1`.
  - `RL_ROLES`: `4` roles activos (`1=ADMINISTRADOR`, `2=SUPERVISOR DE CUMPLIMIENTO`, `3=ANALISTA`, `4=SECCION DE CUMPLIMIENTO`).

### 2.2 Dictamen técnico por dominio

| # | Dominio | Componentes clave (Backend / Frontend) | Estado técnico | Observaciones / Dependencias |
|---|---|---|---|---|
| 1 | **Familias de matrices** | `FamiliasFormularioLifecycleController`, `MatricesRiesgosGestionController`, `matrices-riesgos-gestion` | **LISTO PARA UAT** | `HIHSS` inicia limpio (`0` matrices). Terminología UI unificada a `Matriz de Riesgo` / `Matrices de Riesgos`. |
| 2 | **Versiones y estados de formularios** | `MatricesRiesgosFormulariosController`, `matrices-riesgos.service.ts` | **LISTO PARA UAT** | Flujo Borrador → Publicada → Histórica validado por pruebas Oracle XE (H08/P0). |
| 3 | **Configuración de campos y secciones** | `form-builder-canvas`, `form-builder-inspector`, `dynamic-field-renderer` | **LISTO PARA UAT** | Soporta 1..4 columnas dinámicas, cualquier cantidad de secciones/campos, y GTIC opcionales por defecto. |
| 4 | **Asociaciones con catálogos institucionales** | `CalculoConfiguracionController`, `RL_MR_CATALOGOS` | **LISTO PARA UAT** | `15` catálogos activos (`MR_AREA_RESPONSABLE` v2 `APPROVED` con 19 áreas + `14` `LEGACY_REVIEW` activos). |
| 5 | **Fórmulas, funciones y parámetros** | `CalculoConfiguracionController`, `configuracion-calculo` | **LISTO PARA UAT** | Desacoplados de `metodologiaVigente()` (`0e239238`): muestran `34`/`10`/`3` incluso con `0` matrices. |
| 6 | **Reglas de cálculo y dependencias** | `CalculoConfiguracionController`, `RL_MR_CALC_PUBLICACIONES`, `RL_MR_CALC_PUBLICACION_DEPS` | **LISTO PARA UAT** | `47` publicaciones y `81` pins intactos; con `0` matrices muestra aviso informativo limpio sin error técnico. |
| 7 | **Publicación y utilización de formularios** | `FamiliasFormularioLifecycleController`, `MatricesRiesgosFormulariosController` | **LISTO PARA UAT** | Publicación directa y con cambios certificadas (P0/G02/H08). |
| 8 | **Registro y modificación de evaluaciones** | `MatricesRiesgosController`, `matrices-riesgos.component` | **LISTO PARA UAT** | Soporta formularios con y sin cálculos, borradores, reapertura y paridad de columnas en Crear/Editar/Ver. |
| 9 | **Cálculos de riesgo inherente y residual** | `FormulaEngine.cs`, motor reactivo frontend | **LISTO PARA UAT** | Recálculo automático en tiempo real en UI al modificar dependencias + persistencia/validación en backend. |
| 10 | **Controles, mitigación y monitoreo** | `MatricesRiesgosMitigacionController`, `MatricesRiesgosMonitoreoController`, `matrices-riesgos-mitigacion`, `matrices-riesgos-monitoreo-operativo` | **LISTO PARA UAT** | Incluye controles, efectividad, planes, actividades (`RL_MR_ACTIVIDADES`), señales, automonitoreo, evidencias (Ver/Descargar/Eliminar independientes) y Observaciones Área/UGR sin concatenación. |
| 11 | **Evaluaciones consolidadas** | `InstitutionalProjectionController`, `MatricesRiesgosReportesController`, `evaluacion-detalle-dinamico` | **LISTO PARA UAT** | Filtros homologados, acción «Ver» 100 % dinámica y exportaciones PDF/Excel fieles a filtros y versión histórica. |
| 12 | **Historial, trazabilidad, permisos y persistencia** | `ModuloAuthorize(10)`, `moduloGuard(10)`, `sidebar-menu.models.ts`, `RL_AUDITORIA` | **LISTO PARA UAT** | Menú jerárquico 4 niveles (`?vista=...&seccion=...`), permisos por `MOD_ID=10` efectivos (independientes del nombre de rol) y auditoría en `RL_AUDITORIA`. |

**Defectos técnicos bloqueantes detectados en Fase 1/3:** **`0`**. No se requirieron cambios de código ni nuevas migraciones.

---

## 3. Fase 3 — Verificación Técnica Automatizada

- **Correspondencia de código:** `git diff --stat 07b48298373d64a9655497c40d26a76405ce20fd..a2c4eebc1a830fd072c742ae4e428a59688c905e` confirma `0` cambios en código fuente (solo actualizaciones en `BITACORA_COLABORACION.md` y `ESTADO_COLABORACION.md`).
- **Inventario de pruebas automatizadas del módulo:** `89` archivos de prueba en `backend/RL.API.Tests/Features/MatricesRiesgos` y `65` archivos `.spec.ts` en `frontend/rl-app/src/app/features/admin/matrices-riesgos`.
- **Quality Gate integral certificado:** [Run 52672878660](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/52672878660) — **`completed / success`** sobre `07b48298373d64a9655497c40d26a76405ce20fd`:
  - `Detect CI scope and validate control files`: `PASS`
  - `Verify P06 QA package integrity and test discovery`: `PASS` (`P06_PREFLIGHT=PASS`)
  - `Audit production & full npm dependencies`: `PASS` (`0` vulnerabilidades con `minimatch@11.0.31`)
  - Backend build, analizadores, pruebas unitarias y suites Oracle XE (Block 7, TX12, G02, H08, P0): `PASS`
  - Frontend ESLint, build, pruebas unitarias (`1,419/1,419`), cobertura y Playwright E2E: `PASS`
  - Validadores institucionales (Modales, Contraste, Sin confirmaciones paralelas, B01, B04, FE-03/FE-04) y contenedores non-root: `PASS`

---

## 4. Fase 2 — Matriz Maestra de Escenarios UAT (Ordenada por Dependencias)

> [!IMPORTANT]
> **Regla de datos de prueba:** Utilizar exclusivamente prefijo **`UAT-P16-`** en códigos y nombres de matrices, riesgos, evaluaciones, controles, planes y evidencias para permitir su identificación inequívoca y limpieza controlada posterior (escenario `UAT-P16-18`). No ejecutar pruebas destructivas sobre catálogos, fórmulas, funciones o parámetros institucionales.

| Código | Nombre del escenario | Depende de | Tipo | Pantalla / Ruta |
|---|---|---|---|---|
| `UAT-P16-01` | Navegación jerárquica 4 niveles y bibliotecas administrativas con 0 matrices | Ninguna | Positivo / Navegación | `/matrices-riesgos?vista=configuracion&seccion=*` |
| `UAT-P16-02` | Creación y administración de Matriz de Riesgo sintética simple (`UAT-P16-SIMPLE`) | `UAT-P16-01` | Positivo / Persistencia | `/matrices-riesgos?vista=matriz` |
| `UAT-P16-03` | Constructor dinámico sin cálculos (2 secciones, columnas dinámicas, `MR_AREA_RESPONSABLE` v2) y publicación `v1` | `UAT-P16-02` | Positivo / Versiones | `/matrices-riesgos?vista=matriz` (Constructor) |
| `UAT-P16-04` | Alta de riesgo sintético y evaluación borrador en formulario sin cálculos | `UAT-P16-03` | Positivo / Persistencia | `/matrices-riesgos?vista=riesgos` y `?vista=matriz` |
| `UAT-P16-05` | Matriz sintética con cálculos (`UAT-P16-CALC`), catálogos, GTIC opcionales y fórmulas encadenadas `v1` | `UAT-P16-01` | Positivo / Cálculos | `/matrices-riesgos?vista=matriz` (Constructor) |
| `UAT-P16-06` | Motor de cálculo en tiempo real (riesgo inherente y residual) sin F5 | `UAT-P16-05` | Positivo / Cálculos | `/matrices-riesgos?vista=matriz` (Crear/Editar) |
| `UAT-P16-07` | Observaciones del Área / UGR y paridad de columnas (Crear, Editar, Ver) | `UAT-P16-06` | Positivo / UI / Persistencia | `/matrices-riesgos?vista=matriz` (Editar/Ver) |
| `UAT-P16-08` | Controles (Preventivo/Detectivo/Correctivo) y efectividad en Mitigación + sincronización sin F5 | `UAT-P16-06` | Positivo / Mitigación | `/matrices-riesgos?vista=mitigacion` |
| `UAT-P16-09` | Planes de mitigación y Actividades (`RL_MR_ACTIVIDADES`): estado vacío coherente y registro real | `UAT-P16-08` | Positivo / Mitigación | `/matrices-riesgos?vista=mitigacion` y Ver/Editar |
| `UAT-P16-10` | Señales de alerta, automonitoreo y Evidencias (Ver / Descargar / Eliminar independientes) | `UAT-P16-08` | Positivo / Monitoreo | `/matrices-riesgos?vista=monitoreo` |
| `UAT-P16-11` | Evolución de versión `v1` → `v2` e inmutabilidad histórica de evaluaciones en `v1` | `UAT-P16-06` | Positivo / Versiones | `/matrices-riesgos?vista=matriz` |
| `UAT-P16-12` | Filtros homologados en pestaña Evaluaciones y en Evaluaciones Consolidadas | `UAT-P16-04`, `UAT-P16-11` | Positivo / Filtros | `/matrices-riesgos?vista=matriz` (Consolidadas) |
| `UAT-P16-13` | Acción «Ver» dinámica en Evaluaciones Consolidadas (`v1` sin cálculos y `v1`/`v2` con cálculos) | `UAT-P16-12` | Positivo / Proyección | `/matrices-riesgos?vista=matriz` (Consolidadas) |
| `UAT-P16-14` | Exportaciones PDF y Excel dinámicas fieles a filtros y versión histórica | `UAT-P16-12` | Positivo / Reportes | `/matrices-riesgos?vista=matriz` (Consolidadas) |
| `UAT-P16-15` | Escenarios negativos: validaciones obligatorias, códigos duplicados y errores controlados sin 500 | `UAT-P16-03`, `UAT-P16-05` | Negativo / Validación | `/matrices-riesgos?vista=matriz` |
| `UAT-P16-16` | Permisos efectivos (`MOD_ID = 10`), acceso con rol no-administrador y revocación con F5 | `UAT-P16-12` | Seguridad / Permisos | `/usuarios`, `/matrices-riesgos` |
| `UAT-P16-17` | Navegación directa por URL, F5 y trazabilidad en Bitácora (`RL_AUDITORIA`) | `UAT-P16-06`..`10` | Navegación / Auditoría | `/matrices-riesgos?...`, `/bitacora` |
| `UAT-P16-18` | Cierre de datos sintéticos `UAT-P16-*` (opcional, bajo autorización expresa) | `UAT-P16-01`..`17` | Gobierno / Limpieza | Solo tras aprobación del propietario |

---

## 5. Guion Paso a Paso para la UAT del Propietario

### Prerrequisitos antes de iniciar
1. Confirmar que el backend `RL.API` esté compilado y ejecutándose desde `desarrollo` (`HEAD >= 07b48298`) apuntando exclusivamente a Oracle `HIHSS / RIESGO_LAVADO`.
2. Confirmar que el frontend Angular esté ejecutándose desde `desarrollo` y conectado a esa API.
3. Iniciar sesión como usuario `ADMINISTRADOR` con módulo `10` (`Matrices de Riesgos`) asignado.
4. *(Para `UAT-P16-16`)* Contar con una segunda cuenta activa no-administradora (por ejemplo `ANALISTA` o `SECCION DE CUMPLIMIENTO`) a la que se le pueda asignar/revocar temporalmente el módulo `10` desde `/usuarios`.

---

### `UAT-P16-01` — Navegación jerárquica 4 niveles y bibliotecas administrativas con 0 matrices
- **Objetivo:** Verificar la navegación multinivel sin barras duplicadas y la disponibilidad independiente de catálogos, fórmulas, funciones y parámetros aun con `0` matrices.
- **Requisitos previos:** `HIHSS` en estado inicial limpio (`0` matrices).
- **Pantalla y ruta:** Menú lateral `Riesgos LA/FT → Matrices de Riesgos → Configuración de cálculo → Fórmulas / Funciones / Parámetros / Reglas de cálculo / Catálogos` (`/matrices-riesgos?vista=configuracion&seccion=*`).
- **Acciones exactas:**
  1. Expandir `Riesgos LA/FT` → `Matrices de Riesgos` → `Configuración de cálculo`.
  2. Abrir secuencialmente `Fórmulas`, `Funciones`, `Parámetros`, `Reglas de cálculo` y `Catálogos`.
  3. En `Catálogos`, consultar el catálogo **Áreas responsables** (`MR_AREA_RESPONSABLE`).
- **Resultado esperado:**
  - Sin barras de navegación duplicadas; antecesores del menú abiertos automáticamente.
  - `Fórmulas` muestra `34`, `Funciones` muestra `10`, `Parámetros` muestra `3`, `Catálogos` muestra `15` vigentes.
  - `Reglas de cálculo` muestra estado informativo limpio indicando que aún no existe una matriz de riesgo predeterminada con versión publicada y vigente (sin error rojo).
  - **Áreas responsables** muestra la `v2` aprobada con exactamente **19 áreas institucionales normalizadas**.
- **Validación de persistencia:** Recargar con `F5` en `?vista=configuracion&seccion=catalogos` y verificar que se mantiene la misma sección y el menú permanece desplegado en 4 niveles.
- **Evidencia requerida:** Captura de `Fórmulas`, `Catálogos` (`MR_AREA_RESPONSABLE` v2) y `Reglas de cálculo`.
- **Criterio:** `PASS` si todos los conteos, navegación y mensaje informativo coinciden; `FAIL` si alguna biblioteca aparece vacía o con error HTTP; `BLOQUEADO` si la API no responde.
- **Dependencia:** Ninguna.

---

### `UAT-P16-02` — Creación de Matriz de Riesgo sintética simple (`UAT-P16-SIMPLE`)
- **Objetivo:** Validar el alta y listado de una matriz de riesgo desde estado vacío.
- **Requisitos previos:** `UAT-P16-01` = `PASS`.
- **Pantalla y ruta:** `Riesgos LA/FT → Matrices de Riesgos → Matriz y evaluaciones` (`/matrices-riesgos?vista=matriz`).
- **Acciones exactas:**
  1. Abrir la gestión de matrices y pulsar crear nueva matriz.
  2. Registrar código `UAT-P16-SIMPLE`, nombre `Matriz UAT P16 Sin Cálculos`, descripción sintética.
  3. Confirmar en el diálogo institucional único y guardar.
- **Resultado esperado:** La matriz `UAT-P16-SIMPLE` se crea con una sola confirmación institucional, notificación de éxito y aparece en el listado.
- **Validación de persistencia:** Presionar `F5` y confirmar que `UAT-P16-SIMPLE` permanece listada con sus datos exactos.
- **Evidencia requerida:** Captura de la matriz creada en el listado.
- **Criterio:** `PASS` / `FAIL` / `BLOQUEADO`.
- **Dependencia:** `UAT-P16-01`.

---

### `UAT-P16-03` — Constructor dinámico sin cálculos y publicación `v1`
- **Objetivo:** Confirmar que el constructor permite crear y publicar un formulario dinámico pequeño (sin fórmulas) usando columnas configurables y el catálogo `MR_AREA_RESPONSABLE` v2.
- **Requisitos previos:** `UAT-P16-02` = `PASS`.
- **Pantalla y ruta:** Constructor de formulario de `UAT-P16-SIMPLE` (`/matrices-riesgos?vista=matriz`).
- **Acciones exactas:**
  1. Crear 2 secciones: `Sección 1 — Identificación` (configurada en **3 columnas**) y `Sección 2 — Seguimiento` (configurada en **2 columnas**).
  2. En Sección 1 agregar: campo texto `Descripción del caso` (obligatorio), campo selector vinculado al catálogo `Áreas responsables` (`MR_AREA_RESPONSABLE` v2, obligatorio) y campo fecha `Fecha de registro` (opcional).
  3. En Sección 2 agregar: campo texto largo `Notas operativas` (opcional).
  4. Guardar borrador, abrir vista previa y confirmar que respeta 3 y 2 columnas y despliega las 19 áreas normalizadas.
  5. Publicar versión `v1`.
- **Resultado esperado:** Publicación exitosa (`HTTP 200`, sin error 400 ni exigencia de campos de cálculo). La versión queda `PUBLICADA` / `v1`.
- **Validación de persistencia:** Cerrar constructor, presionar `F5` y verificar que `UAT-P16-SIMPLE v1` figura como publicada.
- **Evidencia requerida:** Captura de la vista previa (3 columnas + desplegable de 19 áreas) y del estado `v1` publicada.
- **Criterio:** `PASS` / `FAIL` / `BLOQUEADO`.
- **Dependencia:** `UAT-P16-02`.

---

### `UAT-P16-04` — Alta de riesgo sintético y evaluación borrador en formulario sin cálculos
- **Objetivo:** Verificar que un formulario sin cálculos guarda, reabre y consulta evaluaciones sin exigir frecuencia ni impacto inherente.
- **Requisitos previos:** `UAT-P16-03` = `PASS`.
- **Pantalla y ruta:** `/matrices-riesgos?vista=riesgos` y `/matrices-riesgos?vista=matriz`.
- **Acciones exactas:**
  1. En `Riesgos`, crear riesgo sintético `UAT-P16-R01` asociado a un área del catálogo normalizado.
  2. En `Matriz y evaluaciones`, pulsar `Crear evaluación`, seleccionar matriz `UAT-P16-SIMPLE v1` y riesgo `UAT-P16-R01`.
  3. Verificar que aparecen exactamente 2 pestañas dinámicas (Sección 1 con 3 columnas y Sección 2 con 2 columnas).
  4. Completar los campos, guardar como borrador, cerrar el modal y volver a abrirlo en `Editar` y luego en `Ver`.
- **Resultado esperado:** Guardado sin error de frecuencia/impacto; reapertura fiel en `Editar` y `Ver` respetando exactamente las 3 y 2 columnas y los valores guardados.
- **Validación de persistencia:** Recargar con `F5` y reabrir la evaluación en `Ver`.
- **Evidencia requerida:** Captura del modal `Editar` y del modal `Ver` mostrando las 2 pestañas y valores persistidos.
- **Criterio:** `PASS` / `FAIL` / `BLOQUEADO`.
- **Dependencia:** `UAT-P16-03`.

---

### `UAT-P16-05` — Matriz sintética con cálculos (`UAT-P16-CALC`), catálogos, GTIC opcionales y publicación `v1`
- **Objetivo:** Verificar la configuración y publicación de una matriz con fórmulas matemáticas encadenadas (inherente y residual), catálogos institucionales y campos GTIC opcionales por defecto.
- **Requisitos previos:** `UAT-P16-01` = `PASS`.
- **Pantalla y ruta:** `/matrices-riesgos?vista=matriz` (Constructor).
- **Acciones exactas:**
  1. Crear matriz `UAT-P16-CALC` (`Matriz UAT P16 Con Cálculos`).
  2. Configurar secciones (ej. Bloque 1 Identificación en 3 columnas, Bloque 2 Controles, Bloque 3 Riesgo Residual, Bloque 4 Tratamiento/Mitigación, Bloque 6 Señales y Automonitoreo) incorporando:
     - Catálogos `MR_AREA_RESPONSABLE` v2, `MR_TIPO_RIESGO`, `MR_FRECUENCIA_1_5`, `MR_IMPACTO_1_5`, `MR_EFECTIVIDAD_CONTROLES`, `MR_RESPUESTA_RIESGO`.
     - Campos `AMENAZAS_GTIC`, `VULNERABILIDADES_GTIC`, `ACTIVOS_INFORMACION_GTIC` verificando que se agreguen como **opcionales por defecto**.
     - Campos calculados vinculados a las fórmulas institucionales vigentes de Valor y Nivel de Riesgo Inherente y Residual.
     - Campos `Observaciones del Área` y `Observaciones UGR`.
  3. Publicar versión `v1` y marcar `UAT-P16-CALC` como matriz predeterminada (si se desea verificar `Reglas de cálculo` con metodología vigente).
- **Resultado esperado:** Publicación exitosa con `runtimeCalculo` persistido; GTIC opcionales por defecto; `Reglas de cálculo` reconoce la matriz predeterminada publicada.
- **Validación de persistencia:** `F5` y revisión de `UAT-P16-CALC v1` publicada.
- **Evidencia requerida:** Captura del constructor con campos GTIC opcionales y de la versión `v1` publicada.
- **Criterio:** `PASS` / `FAIL` / `BLOQUEADO`.
- **Dependencia:** `UAT-P16-01`.

---

### `UAT-P16-06` — Motor de cálculo dinámico en tiempo real (inherente y residual)
- **Objetivo:** Comprobar que todas las fórmulas dependientes se calculan automáticamente al cambiar sus entradas, sin guardar, cerrar ni presionar F5.
- **Requisitos previos:** `UAT-P16-05` = `PASS`.
- **Pantalla y ruta:** `/matrices-riesgos?vista=matriz` (Crear / Editar evaluación).
- **Acciones exactas:**
  1. Crear evaluación para `UAT-P16-CALC v1` asociada al riesgo `UAT-P16-R01` dejando los 3 campos GTIC vacíos (comprobando que no bloquean el guardado).
  2. Seleccionar `Frecuencia = 4` e `Impacto = 5`; observar el recálculo inmediato de `Valor del Riesgo Inherente` y `Nivel de Riesgo Inherente`.
  3. Cambiar `Frecuencia = 2` e `Impacto = 2`; observar la actualización inmediata en Bloque 1 y en los campos dependientes de Bloque 3 (Riesgo Residual).
  4. Seleccionar `Respuesta al riesgo = Evitar` y guardar la evaluación.
- **Resultado esperado:** Recálculo instantáneo en cada cambio; guardado exitoso (`HTTP 200`, sin error interno); `Respuesta al riesgo = Evitar` y valores calculados conservados.
- **Validación de persistencia:** `F5` → abrir la evaluación en `Editar` y `Ver` y confirmar los mismos valores calculados y `Evitar` persistido.
- **Evidencia requerida:** Capturas antes/después del cambio de Frecuencia/Impacto y tras `F5`.
- **Criterio:** `PASS` / `FAIL` / `BLOQUEADO`.
- **Dependencia:** `UAT-P16-05`.

---

### `UAT-P16-07` — Observaciones del Área / UGR y paridad de columnas (Crear, Editar, Ver)
- **Objetivo:** Verificar que `Observaciones del Área` y `Observaciones UGR` aceptan escritura normal, persisten de forma independiente sin concatenarse y que Crear, Editar y Ver respetan la misma grilla de columnas configurada.
- **Requisitos previos:** `UAT-P16-06` = `PASS`.
- **Pantalla y ruta:** `/matrices-riesgos?vista=matriz` (Editar / Ver).
- **Acciones exactas:**
  1. Abrir la evaluación `UAT-P16-CALC` en `Editar`.
  2. Verificar que Bloque 1 despliega exactamente **3 columnas** (idéntico a Crear).
  3. Ir al bloque de observaciones, escribir `Observación área UAT-P16` en **Observaciones del Área** y `Observación UGR UAT-P16` en **Observaciones UGR**, guardar.
  4. Reabrir en `Editar`, modificar ligeramente ambos textos, guardar y consultar en `Ver`.
- **Resultado esperado:** Ambos campos aceptan texto sin bloqueo; tras guardar y reabrir NO se concatenan ni duplican textos; las columnas coinciden en Crear, Editar y Ver.
- **Validación de persistencia:** `F5` → verificar ambos campos en `Ver` y `Editar`.
- **Evidencia requerida:** Captura de Bloque 1 (3 columnas en Editar y Ver) y de ambos campos de observaciones limpios.
- **Criterio:** `PASS` / `FAIL` / `BLOQUEADO`.
- **Dependencia:** `UAT-P16-06`.

---

### `UAT-P16-08` — Controles y evaluación de efectividad en Mitigación + sincronización sin F5
- **Objetivo:** Validar el alta de controles (Preventivo/Detectivo/Correctivo), su evaluación de efectividad y la actualización automática en la evaluación sin requerir F5.
- **Requisitos previos:** `UAT-P16-06` = `PASS`.
- **Pantalla y ruta:** `Riesgos LA/FT → Matrices de Riesgos → Mitigación` (`/matrices-riesgos?vista=mitigacion`) y `Matriz y evaluaciones`.
- **Acciones exactas:**
  1. En `Mitigación`, seleccionar la evaluación `UAT-P16-CALC`.
  2. Crear un control `Preventivo` (`UAT-P16-CTRL-01`, estado `Activo`) y registrar su evaluación de efectividad (ej. `70 %`).
  3. Sin presionar F5, regresar a `Matriz y evaluaciones` y abrir `Ver`/`Editar` de la evaluación.
- **Resultado esperado:** El control y su efectividad se guardan sin HTTP 500 y se proyectan inmediatamente en los bloques correspondientes (Controles / Riesgo Residual / Automonitoreo) sin recargar la página.
- **Validación de persistencia:** `F5` → verificar que el control y su efectividad permanecen vinculados.
- **Evidencia requerida:** Captura del control creado en `Mitigación` y de su proyección inmediata en la evaluación.
- **Criterio:** `PASS` / `FAIL` / `BLOQUEADO`.
- **Dependencia:** `UAT-P16-06`.

---

### `UAT-P16-09` — Planes de mitigación y Actividades (`RL_MR_ACTIVIDADES`)
- **Objetivo:** Confirmar consistencia del campo `Actividades` y `Cantidad de Actividades` tanto sin actividades como con actividades reales registradas.
- **Requisitos previos:** `UAT-P16-08` = `PASS`.
- **Pantalla y ruta:** `/matrices-riesgos?vista=mitigacion` y modales `Editar` / `Ver` de la evaluación.
- **Acciones exactas:**
  1. Crear un plan de mitigación `UAT-P16-PLAN-01` sin actividades todavía.
  2. Abrir `Editar` y `Ver` de la evaluación y revisar el bloque de Tratamiento/Mitigación.
  3. Volver a `Mitigación` y registrar 1 actividad real (`UAT-P16-ACT-01`) dentro de `UAT-P16-PLAN-01`.
  4. Reabrir `Editar` y `Ver`.
- **Resultado esperado:**
  - Sin actividades: tanto `Editar` como `Ver` muestran coherentemente «Sin actividades registradas» y `Cantidad de Actividades = 0`.
  - Con 1 actividad real: tanto `Editar` como `Ver` proyectan `UAT-P16-ACT-01` y `Cantidad de Actividades = 1`.
- **Validación de persistencia:** `F5` → reabrir `Ver` y confirmar persistencia de plan y actividad.
- **Evidencia requerida:** Capturas comparativas de `Ver` antes (0 actividades) y después (1 actividad).
- **Criterio:** `PASS` / `FAIL` / `BLOQUEADO`.
- **Dependencia:** `UAT-P16-08`.

---

### `UAT-P16-10` — Señales de alerta, automonitoreo y Evidencias (Ver / Descargar / Eliminar)
- **Objetivo:** Verificar el registro de señales de alerta, automonitoreo y la independencia real de las acciones `Ver`, `Descargar` y `Eliminar` sobre evidencias.
- **Requisitos previos:** `UAT-P16-08` = `PASS`.
- **Pantalla y ruta:** `Riesgos LA/FT → Matrices de Riesgos → Monitoreo` (`/matrices-riesgos?vista=monitoreo`).
- **Acciones exactas:**
  1. Registrar una señal de alerta sintética (`UAT-P16-SENAL-01`) sobre la evaluación `UAT-P16-CALC`.
  2. Registrar un seguimiento de automonitoreo incluyendo Observaciones del Área y Observaciones UGR.
  3. Adjuntar un archivo PDF/imagen sintético pequeño (`uat-p16-evidencia.pdf`).
  4. Probar **Ver** evidencia (debe previsualizar/abrir sin disparar descarga automática).
  5. Probar **Descargar** evidencia (debe descargar el archivo).
  6. Probar **Eliminar** evidencia con confirmación institucional.
- **Resultado esperado:** Ningún error falso al subir; `Ver`, `Descargar` y `Eliminar` funcionan como tres operaciones independientes; señal y automonitoreo persisten correctamente.
- **Validación de persistencia:** `F5` → verificar señal, automonitoreo y estado final de evidencias.
- **Evidencia requerida:** Captura de señal registrada, vista previa de `Ver` evidencia y confirmación de eliminación.
- **Criterio:** `PASS` / `FAIL` / `BLOQUEADO`.
- **Dependencia:** `UAT-P16-08`.

---

### `UAT-P16-11` — Evolución de versión `v1` → `v2` e inmutabilidad histórica
- **Objetivo:** Confirmar que publicar una nueva versión `v2` no altera ni corrompe las evaluaciones creadas bajo `v1`.
- **Requisitos previos:** `UAT-P16-06` = `PASS`.
- **Pantalla y ruta:** `/matrices-riesgos?vista=matriz`.
- **Acciones exactas:**
  1. Sobre `UAT-P16-CALC`, crear nueva versión `v2` agregando un campo adicional `Campo Nuevo v2 UAT-P16` y publicarla.
  2. Crear una nueva evaluación bajo `v2`.
  3. Abrir en `Ver` la evaluación original creada en `v1` y la nueva creada en `v2`.
- **Resultado esperado:** La evaluación `v1` conserva su estructura histórica exacta (sin el campo de `v2`), mientras la evaluación `v2` muestra el campo nuevo.
- **Validación de persistencia:** `F5` → comprobar ambos registros y sus versiones asociadas.
- **Evidencia requerida:** Capturas de `Ver` en `v1` histórica y `v2` vigente.
- **Criterio:** `PASS` / `FAIL` / `BLOQUEADO`.
- **Dependencia:** `UAT-P16-06`.

---

### `UAT-P16-12` — Filtros homologados en Evaluaciones y Evaluaciones Consolidadas
- **Objetivo:** Verificar que los filtros (matriz, versión vigente/histórica, registrador, estado, período y búsqueda) funcionan de forma homogénea en ambas pestañas sin mezclar matrices.
- **Requisitos previos:** `UAT-P16-04` y `UAT-P16-11` = `PASS`.
- **Pantalla y ruta:** `/matrices-riesgos?vista=matriz` (pestaña `Evaluaciones` y pestaña `Evaluaciones Consolidadas`).
- **Acciones exactas:**
  1. Filtrar por matriz `UAT-P16-SIMPLE` → debe mostrar únicamente evaluaciones de esa matriz.
  2. Filtrar por matriz `UAT-P16-CALC` y versión histórica `v1` → debe mostrar solo evaluaciones de `v1`.
  3. Combinar filtro de búsqueda por `UAT-P16-R01`, estado y rango de fechas; limpiar filtros.
- **Resultado esperado:** Resultados exactos sin mezclar matrices ni versiones en ambas vistas; contadores y paginación coherentes.
- **Validación de persistencia:** Repetir la consulta tras `F5`.
- **Evidencia requerida:** Capturas de los filtros aplicados en ambas pestañas.
- **Criterio:** `PASS` / `FAIL` / `BLOQUEADO`.
- **Dependencia:** `UAT-P16-04`, `UAT-P16-11`.

---

### `UAT-P16-13` — Acción «Ver» dinámica en Evaluaciones Consolidadas
- **Objetivo:** Verificar que la acción «Ver» en Consolidadas proyecta dinámicamente cualquier versión (`v1` sin cálculos de 4 campos y `v1`/`v2` con cálculos) con sus columnas reales.
- **Requisitos previos:** `UAT-P16-12` = `PASS`.
- **Pantalla y ruta:** `/matrices-riesgos?vista=matriz` (Evaluaciones Consolidadas).
- **Acciones exactas:**
  1. Pulsar «Ver» sobre la evaluación de `UAT-P16-SIMPLE v1`.
  2. Pulsar «Ver» sobre la evaluación de `UAT-P16-CALC v1` y luego sobre `v2`.
- **Resultado esperado:** Cada evaluación muestra exclusivamente sus secciones, columnas configuradas, valores persistidos, cálculos y relaciones vinculadas (nunca una plantilla fija de 82 campos para formularios pequeños).
- **Validación de persistencia:** Comprobar que los valores coinciden 1:1 con `Editar`.
- **Evidencia requerida:** Capturas del detalle dinámico en Consolidadas para `UAT-P16-SIMPLE` y `UAT-P16-CALC`.
- **Criterio:** `PASS` / `FAIL` / `BLOQUEADO`.
- **Dependencia:** `UAT-P16-12`.

---

### `UAT-P16-14` — Exportaciones PDF y Excel dinámicas fieles a filtros
- **Objetivo:** Confirmar que PDF y Excel exportan exclusivamente el universo filtrado (sin importar paginación) y con la estructura dinámica de la matriz/versión seleccionada.
- **Requisitos previos:** `UAT-P16-12` = `PASS`.
- **Pantalla y ruta:** `/matrices-riesgos?vista=matriz` (Evaluaciones Consolidadas).
- **Acciones exactas:**
  1. Filtrar por `UAT-P16-SIMPLE v1` (1 evaluación) y exportar **PDF** y **Excel**.
  2. Abrir ambos archivos y verificar columnas, valores y cantidad de registros.
  3. Crear una matriz vacía `UAT-P16-VACIA` (o filtrar por un término inexistente `NO-EXISTE-UAT-P16`) y validar que no se exporten registros de otras matrices.
- **Resultado esperado:** PDF y Excel contienen exactamente 1 evaluación de `UAT-P16-SIMPLE v1` con sus campos dinámicos reales (NO 82 campos fijos) y paridad de encabezados/fechas institucionales; filtro vacío no fuga registros ajenos.
- **Validación de persistencia:** Contrastar los valores exportados contra la acción «Ver».
- **Evidencia requerida:** Archivos PDF y Excel generados (o capturas de su vista previa/contenido).
- **Criterio:** `PASS` / `FAIL` / `BLOQUEADO`.
- **Dependencia:** `UAT-P16-12`.

---

### `UAT-P16-15` — Escenarios negativos y validaciones de negocio
- **Objetivo:** Confirmar respuestas limpias (`400`/`409`) y mensajes institucionales claros sin errores `500`.
- **Requisitos previos:** `UAT-P16-03`, `UAT-P16-05` = `PASS`.
- **Pantalla y ruta:** `/matrices-riesgos?vista=matriz`.
- **Acciones exactas:**
  1. Intentar crear una matriz con el código duplicado `UAT-P16-SIMPLE`.
  2. Intentar guardar una evaluación dejando un campo obligatorio vacío.
  3. Intentar registrar un código excediendo la longitud máxima permitida.
- **Resultado esperado:** El sistema bloquea cada operación con mensaje institucional comprensible (`400` o `409`), sin `HTTP 500` ni pérdida de datos del formulario.
- **Validación de persistencia:** Confirmar que no se crearon registros duplicados o corruptos.
- **Evidencia requerida:** Capturas de los mensajes de validación mostrados.
- **Criterio:** `PASS` / `FAIL` / `BLOQUEADO`.
- **Dependencia:** `UAT-P16-03`, `UAT-P16-05`.

---

### `UAT-P16-16` — Permisos efectivos (`MOD_ID = 10`), roles no-administradores y revocación con F5
- **Objetivo:** Comprobar que el acceso a Matrices de Riesgos depende del acceso efectivo al módulo `10` (no del nombre del rol) y que revocar el módulo surte efecto al presionar F5.
- **Requisitos previos:** `UAT-P16-12` = `PASS` + cuenta activa no-administradora.
- **Pantalla y ruta:** `/usuarios` y `/matrices-riesgos`.
- **Acciones exactas:**
  1. Como `ADMINISTRADOR`, asignar el módulo `10` (`Matrices de Riesgos`) a un usuario con rol `ANALISTA` o `SECCION DE CUMPLIMIENTO`.
  2. En otra ventana/navegador, iniciar sesión con ese usuario y consultar `Evaluaciones Consolidadas` y `Ver` de `UAT-P16-CALC`.
  3. Como `ADMINISTRADOR`, revocar el módulo `10` a ese usuario.
  4. En la sesión del segundo usuario, presionar `F5` e intentar navegar a `/matrices-riesgos`.
- **Resultado esperado:** Con módulo `10` asignado, accede y consulta normalmente; al revocarlo y presionar `F5`, `Matrices de Riesgos` desaparece del menú lateral y el acceso directo a `/matrices-riesgos` redirige a `/sin-acceso` (API retorna `403`).
- **Validación de persistencia:** Confirmar en `/usuarios` que el permiso quedó revocado y luego restaurarlo si corresponde.
- **Evidencia requerida:** Captura del acceso con rol no-administrador y captura tras revocación + `F5`.
- **Criterio:** `PASS` / `FAIL` / `BLOQUEADO`.
- **Dependencia:** `UAT-P16-12`.

---

### `UAT-P16-17` — Navegación directa por URL, F5 y trazabilidad en Bitácora (`RL_AUDITORIA`)
- **Objetivo:** Confirmar sincronización de rutas profundas y registro auditable de las operaciones ejecutadas.
- **Requisitos previos:** `UAT-P16-06`..`UAT-P16-10` = `PASS`.
- **Pantalla y ruta:** `/matrices-riesgos?vista=mitigacion`, `/matrices-riesgos?vista=monitoreo`, `/bitacora`.
- **Acciones exactas:**
  1. Pegar directamente `/matrices-riesgos?vista=mitigacion` en el navegador y presionar `F5`.
  2. Navegar a `/bitacora` y filtrar por las operaciones recientes del módulo Matrices de Riesgos.
- **Resultado esperado:** La URL profunda abre exactamente la vista solicitada con el menú jerárquico sincronizado; `Bitácora` muestra trazabilidad de las altas/modificaciones realizadas durante la UAT.
- **Validación de persistencia:** Registros visibles en `RL_AUDITORIA` vía `/bitacora`.
- **Evidencia requerida:** Captura de `/bitacora` con los registros de la sesión UAT.
- **Criterio:** `PASS` / `FAIL` / `BLOQUEADO`.
- **Dependencia:** `UAT-P16-06`..`UAT-P16-10`.

---

### `UAT-P16-18` — Limpieza controlada post-UAT (Opcional / Bajo autorización expresa)
- **Objetivo:** Retirar exclusivamente los registros sintéticos con prefijo `UAT-P16-*` al concluir la UAT, dejando `HIHSS` limpio para operación institucional.
- **Requisitos previos:** Aprobación expresa del propietario tras completar `UAT-P16-01`..`UAT-P16-17`.
- **Acciones exactas:** Solicitar a `ANTIG` la preparación de respaldo previo + script de limpieza selectiva exclusivamente para `UAT-P16-*` (o ejecutar borrado controlado desde la interfaz donde aplique).
- **Resultado esperado:** `0` registros sintéticos `UAT-P16-*`, preservando intactos los `15` catálogos, `34` fórmulas, `10` funciones, `3` parámetros y `1` regla de cálculo.
- **Criterio:** `PASS` / `NO APLICA` (si el propietario decide conservar alguna matriz).
- **Dependencia:** `UAT-P16-01`..`UAT-P16-17`.

---

## 6. Riesgos, Restricciones y Prerrequisitos Operativos

1. **Reinicio del backend local antes de iniciar la UAT:** Verificar que el proceso `RL.API` esté compilado y ejecutándose desde `desarrollo` (`HEAD >= 07b48298`) y conectado a `HIHSS / RIESGO_LAVADO`.
2. **Espacio libre en disco `C:` local:** Durante la validación técnica previa, la unidad `C:` reportó `0 bytes` libres; se recomienda liberar espacio antes de compilar localmente `RL.API` o `rl-app`.
3. **Catálogos en estado `LEGACY_REVIEW`:** En `HIHSS`, `14` catálogos institucionales están activos en estado `LEGACY_REVIEW` y `1` (`MR_AREA_RESPONSABLE` v2) en `APPROVED`. Durante `UAT-P16-05`, verificar que los selectores del constructor consumen normalmente ambos estados; si alguno exigiera transición a `APPROVED`, se documentará como hallazgo UAT sin ejecutar DML sin autorización.
4. **Regla de cierre de P16:** Ningún agente puede declarar `P16` cerrado ni certificado. El cierre formal procederá únicamente cuando el propietario (`jmejia31`) ejecute la UAT y emita su aprobación expresa.

---

## 7. Registro de Corrección Urgente durante UAT — `UAT-P16-02` (`2026-12-29 23:44 -06:00`)

- **Defecto reproducido por el propietario:** Al intentar guardar una evaluación de la matriz publicada `MR01 v1` (12 campos, 1 sección, 2 columnas, con `frecuencia_inherente = 3` e `impacto_inherente = 4`, pero **sin fórmulas ni campos residuales**), el sistema bloqueaba el guardado con `HTTP 400`: *«La Frecuencia y el Impacto residual deben estar en el rango de 1 a 5.»*
- **Respaldo previo verificado:** rama remota `backup/desarrollo-pre-p16-fix-residual-20261229` → `93a7fa95bc065f7c1e2512e5c3adc80374f64bd4` (conservando intacto `backup/desarrollo-pre-p16-20261229` en `a2c4eebc...`).
- **Causa raíz demostrada:** En `backend/RL.API/Features/MatricesRiesgos/Domain/EvaluationCalculationContract.cs`, `EvaluationCalculationContractClassifier.Classify()` clasificaba como `EvaluationCalculationMode.InstitucionalLegacy` cualquier formulario sin fórmulas que declarara `frecuencia_inherente` e `impacto_inherente`, sin verificar si declaraba `frecuencia_residual` e `impacto_residual`. Como consecuencia, `MatricesRiesgosAppService` invocaba `MatricesRiesgoService.CalcularYValidarRiesgo(...)` con `frecResidual = 0` e `impResidual = 0`. En Oracle `HIHSS`, `RL_MR_EVALUACIONES_RIESGO` no exige columnas residuales (`0` DDL y `0` DML requeridos).
- **Corrección quirúrgica aplicada (`SOURCE_CODE_SHA = 09167a617d212f078a3f28d88b7dbe4d4e76b002`):**
  - `backend/RL.API/Features/MatricesRiesgos/Domain/EvaluationCalculationContract.cs`: `InstitucionalLegacy` requiere ahora la presencia de los cuatro campos de su contrato (`frecuencia_inherente`, `impacto_inherente`, `frecuencia_residual` e `impacto_residual`) o `declaredFieldCount == 0`. Un formulario sin fórmulas ni campos residuales como `MR01 v1` clasifica correctamente como `EvaluationCalculationMode.SinCalculo`, preservando intactas las validaciones de catálogo `1..5` de los campos inherentes declarados y conservando íntegro el modo `InstitucionalLegacy` para matrices que sí declaran campos residuales.
  - `backend/RL.API.Tests/Features/MatricesRiesgos/DynamicEvaluationWithoutCalculationTests.cs`: añadidas pruebas focalizadas para formulario sin cálculos residuales (`MR01`), rechazo de valor inherente fuera de rango `1..5`, y conservación del rechazo `400` en `InstitucionalLegacy` cuando faltan o están fuera de rango `1..5` los campos residuales.
- **Verificación:** Pruebas focalizadas `82/82 PASS`; **Quality Gate integral en GitHub Actions:** [Run 52685751992](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/52685751992) — **`completed / success` (`58/58 PASS, 0 FAIL`)**.
- **Estado de `UAT-P16-02`:** **`PENDIENTE DE REPETICIÓN VISUAL/FUNCIONAL POR EL PROPIETARIO`** *(no declarado `PASS` hasta verificación directa de `jmejia31` sobre `MR01 v1` tras reiniciar `RL.API` con el nuevo código).*

---

## 8. Auditoría Integral y Corrección Quirúrgica de Dependencias y Validaciones Dinámicas (`VD-01`..`VD-30`, `2026-12-30 00:14 -06:00`)

- **Respaldo previo verificado en GitHub:** `backup/desarrollo-pre-p16-validaciones-dinamicas-20261229` → `b5f4085901f00a577c0677bf02f7dde1e39fd767`.
- **SHA de código certificado (`SOURCE_CODE_SHA`):** `295ab2e6e321ddf17e696e84196d6d8d21d35a4e`.
- **Quality Gate integral en GitHub Actions:** [Run 52689677866](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/52689677866) — **`completed / success` (`58/58 PASS, 0 FAIL`)**.
- **Defectos confirmados y corregidos quirúrgicamente:**
  1. **Defecto #1 (Frecuencia/Impacto Residual indebidos — `09167a61`):** `EvaluationCalculationContractClassifier.Classify()` en `EvaluationCalculationContract.cs` clasificaba como `InstitucionalLegacy` formularios sin fórmulas ni campos residuales por tener `frecuencia_inherente` e `impacto_inherente`. Corregido exigiendo los 4 campos para `InstitucionalLegacy`.
  2. **Defecto #2 (Campos condicionales ocultos exigidos como obligatorios — `295ab2e6`):** `FormularioValidador.ValidarRespuestasAsync()` en `FormularioValidador.cs` no evaluaba las condiciones de visibilidad (`condiciones` / `mostrarSi`) que ya soportaba `DynamicEvaluationProjectionMapper.cs`, exigiendo obligatoriedad a campos ocultos. Corregido evaluando `EsCampoVisible()` antes de exigir `Obligatorio` y reevaluando al cambiar visibilidad (`VD-12`, `VD-13`).
- **Integridad Oracle `HIHSS` confirmada (solo lectura, `0` DDL, `0` DML):** `FOR:34 | FUN:10 | PAR:3 | CAT_ACT:15 | MR01_VER:1` intactos.
- **Pruebas focalizadas ejecutadas (`Release`):** **`130/130 PASS`** (`DynamicFormValidationsMatrixTests`, `DynamicEvaluationWithoutCalculationTests`, `FormularioValidadorTests`, `FormulaEngineTests`, `MatricesRiesgosP12DynamicExportTests`, `MatricesRiesgosRepositorySqlContractTests`).
- **Matriz `VD-01`..`VD-30`:** `30/30` escenarios verificados con estado **`PASS`** en las suites automatizadas (`DynamicFormValidationsMatrixTests`, `DynamicEvaluationWithoutCalculationTests`, `FormulaEngineTests`, `MatricesRiesgosP12DynamicExportTests`, `InstitutionalProjectionOracleIntegrationTests`, `UsuariosModuleAuthorizationIntegrationTests` y Quality Gate `52689677866`), quedando la validación visual y funcional final en manos del propietario (`P16 — EN UAT DEL PROPIETARIO`).
