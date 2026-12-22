# Issue #66 — P11-R12: usos de recursos en consulta de versión exacta

- **Autor:** COD
- **Fecha local:** 2026-12-21 19:07 -06:00
- **Rama:** `desarrollo`
- **SHA base:** `a67de3dca4db54afb59a95a648b4217164fa1fa4`
- **SOURCE_CODE_SHA:** `707e061e953412b1a1d7941e0d50a52029276054`
- **EVIDENCE_COMMIT_SHA:** registrado en el comentario de cierre de la Issue #66 tras el push.
- **Issue y orden:** [Issue #66, orden 7932015616](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-7932015616).
- **Estado de revisión:** Quality Gate correctivo PASS; pendiente UAT de Javier y revisión independiente de CHAT. P11 no está cerrado ni certificado; P12 no está autorizado.

## Alcance y cambios

Se retiraron los listados duplicados de usos del panel principal para fórmulas, funciones y parámetros. Las listas de versiones, acciones, estados y demás controles permanecen. La vista existente de consulta de versión exacta presenta al final del cuerpo desplazable los usos/dependencias y los usos en formularios, con contadores por categoría.

Las relaciones se restringen a la versión persistida que abrió el modal: `formulaVersionId` para usos en formularios y `recursoVersionId` para referencias a funciones o parámetros. Las dependencias directas provienen de la publicación de esa versión. Para llegar desde funciones/parámetros hasta formularios, se recorren los pins de recursos consumidores y se consultan los usos de las versiones exactas de fórmula. Los resultados se deduplican por el identificador existente de uso.

Los contadores cero y los mensajes de ausencia solo aparecen después de verificar las respuestas. Los fallos de consulta conservan sus estados de error y no se presentan como cero. Se conserva la protección contra respuestas tardías al cambiar la selección o cerrar el modal.

No se modificaron endpoints, DTO/API, servicios backend, persistencia, motor de cálculo, permisos ni formularios de creación. Catálogos no se cambiaron: su panel no presentaba una duplicación equivalente en el alcance examinado. Oracle institucional, `main` y producción no fueron modificados.

## Evidencia y respaldo

- Ref remota preintervención `respaldo/issue-66-usos-modal-20261221` verificada en `a67de3dca4db54afb59a95a648b4217164fa1fa4`; `HEAD` local y remoto coincidían con ese SHA.
- Bundle íntegro: `database_custodia_local/Respaldos/Issue-66-Punto-11/issue66-p11-r12-baseline-a67de3dca4db54afb59a95a648b4217164fa1fa4.bundle`; `git bundle verify` informó historial completo. SHA-256: `872538D66EF0F5AC78DD4CD8F5B0CE51CEFB117BC5DCB7FEF9EE8E6DE2F33181`.
- Bundle de continuidad tras la corrección de pruebas: `database_custodia_local/Respaldos/Issue-66-Punto-11/issue66-p11-r12-ci-correction-707e061e953412b1a1d7941e0d50a52029276054.bundle`; `git bundle verify` confirmó historial completo y HEAD recuperable `707e061e953412b1a1d7941e0d50a52029276054`. SHA-256: `4CE484C79A30353C7AF28E8EBD74BF030A643D8F3C97664F38CC8E3FA46DF4A6`.
- El diff local de código se custodió antes de modificar documentación en `database_custodia_local/Respaldos/Issue-66-Punto-11/issue66-p11-r12-local-delta-pre-docs.patch`. `git apply --check --reverse` verificó que puede revertirse sobre el estado de trabajo. SHA-256 al cerrar el delta de código: `731E7E157B9552A74801486047A6467CDF6A0270340A5D83575ECAF4628DF301`.
- Se preservaron fuera del stage todos los archivos locales ajenos/no rastreados. `git pull --ff-only origin desarrollo` terminó `Already up to date`.

## Archivos fuente del delta

1. `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/configuracion-calculo/configuracion-calculo.component.html`
2. `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/configuracion-calculo/configuracion-calculo.component.ts`
3. `frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/configuracion-calculo/configuracion-calculo.component.spec.ts`

## Verificación y límites

- **Inspección estática:** revisión del diff y de las rutas/contratos existentes; `git diff --check` y `git diff --cached --check` sin errores.
- **Regresiones añadidas/actualizadas para CI:** ausencia de duplicados en el panel principal; relación exacta histórica; contadores de dependencias/usos/formularios; estado de cero únicamente tras verificación; respuesta tardía tras cambio rápido de versión y tras cerrar el modal; campos de consulta de solo lectura.
- **Pruebas locales:** no ejecutadas conforme a la orden vigente. No se ejecutaron build, lint, Docker, Playwright ni Oracle local.
- **Quality Gate:** pendiente de lectura para el SHA publicado. Este expediente no anticipa PASS.
- **Datos reales:** el comentario de la Issue reporta 23 usos para IFERROR v1. No se consultó Oracle ni se ejecutó una petición contra datos institucionales; por ello el total actual de 23 queda reportado, no reproducido. El filtro conserva todas las filas que el endpoint existente devuelve para el `recursoVersionId` exacto; no hay cifra codificada.
- **UAT:** Javier debe verificar visualmente las vistas y el dato observado de IFERROR v1. CHAT debe realizar su revisión independiente.

## Procedencia

- **Primaria:** orden publicada por el propietario en la Issue #66; commit fuente y diff versionados en este repositorio.
- **Interpretación técnica:** los criterios de filtrado y las condiciones de presentación se derivan de los DTO y servicios existentes, sin introducir contratos nuevos.
- **No incluidos:** datos personales, secretos, credenciales, dumps, trazas operativas o conexiones.

## Estado de publicación

El commit fuente inicial `9716a799b03d862e0ead0cbcd3d96b9407196dd3` se publicó, pero su Quality Gate asociado quedó rojo. La corrección de expectativas de CI está en `707e061e953412b1a1d7941e0d50a52029276054`; el resultado de su Gate se debe leer antes de atribuir PASS.

## Seguimiento del Quality Gate y corrección de pruebas

- **Ejecución primaria:** [Quality Gate 50942139676](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50942139676), SHA `687dce11531f40310a609169af17bc4021938ead`, terminó `FAILURE` en `Run repository quality gates`. La suite Angular informó 1.354 PASS y 2 FAIL (1.356 total) en `configuracion-calculo.component.spec.ts`; backend informó 1.695 PASS, 19 SKIP y 0 FAIL. El build Release, ESLint y los controles anteriores a la suite Angular pasaron. Los controles posteriores quedaron omitidos por el fallo.
- **Fallo 1, recorrido asíncrono:** el caso que abre la versión de función comprobaba los campos inmediatamente, aunque la carga de usos en formularios recorre relaciones asíncronas. El spec ahora espera `fixture.whenStable()` antes de inspeccionar función y parámetro. Se conserva la aserción completa de argumentos, datos y contador.
- **Fallo 2, fixture técnico irreal:** `ORA-technical-detail` no coincide con el patrón Oracle real que cubre el sanitizador compartido. El fixture se cambió a `ORA-00942: table or view does not exist`; la prueba mantiene y fortalece la aserción de que el detalle técnico no se renderiza y exige el mensaje seguro. No se debilitó la política ni se cambió el producto.
- **Alcance de la reparación:** solo `configuracion-calculo.component.spec.ts`; no cambia plantilla, componente, servicios, API, backend, base de datos, recursos ni datos institucionales. Catálogos y demás casos permanecen intactos.
- **Verificación local:** no se ejecutaron tests ni builds por instrucción. Se revisó el diff y `git diff --check` pasó. El Gate nuevo para el SHA de corrección está pendiente al momento de este expediente.
- **Estado registrado antes de consultar el Gate correctivo:** pendiente de ejecución y lectura remota; ese estado queda supersedido por el resultado que se documenta abajo.

### Resultado remoto de la corrección

- **Quality Gate:** [50946234924](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/50946234924) terminó `SUCCESS` en el commit publicado `acbc4fc64e5973b9db8cf2621424f1ba2b39cc74`, que contiene el delta fuente `707e061e953412b1a1d7941e0d50a52029276054`.
- **Pruebas del gate:** Angular 115 archivos / 1.356 PASS / 0 FAIL; `configuracion-calculo.component.spec.ts` 55 PASS. Backend: 1.695 PASS / 19 SKIP / 0 FAIL. E2E: 111 PASS. Los pasos bloqueantes del workflow, incluyendo build Release, ESLint, controles Oracle XE aislados, contenedores y auditoría npm, terminaron satisfactoriamente.
- **Alcance de evidencia:** conteos y resultado obtenidos de los logs de GitHub Actions; no son pruebas locales. No se ejecutaron tests/build/lint/Docker/Playwright/Oracle local conforme a la orden.
- **Estado actualizado:** `QUALITY_GATE=SUCCESS`; `GITHUB_REMOTE_VERIFIED=YES_FOR_SOURCE_AND_EVIDENCE_COMMIT`; `SECURITY_SCAN=PASS_BY_QUALITY_GATE`. UAT de Javier y revisión independiente CHAT siguen pendientes. P11 no está certificado/cerrado y P12 continúa `NOT_AUTHORIZED`.
