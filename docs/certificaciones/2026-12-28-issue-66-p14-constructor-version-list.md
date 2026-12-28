# Issue #66 P14 — Diagnóstico focal del Constructor y listado de versiones

**Estado:** INTERVENCIÓN PARCIAL; corrección de fixture publicada pendiente de Gate; bloques auxiliares `BLOCKED_EVIDENCE` (no es cierre de P14).
**Autor:** COD.
**Orden:** [comentario 8154037815](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-8154037815).
**Rama:** desarrollo.
**BASE_CODE_SHA:** db32a79fd01798d16b7fedc7ec0a0ceb8745a2e7.
**SOURCE_CODE_SHA:** pendiente del commit de seguimiento; `5de20b389c391d5f082e61dcf891b6fbabff021b` fue rechazado por el validador dinámico y `310ec41297d4058e83594e47882ca1d36874c2be` pasó ese validador pero su Gate falló en un fixture de prueba Oracle XE.
**EVIDENCE_COMMIT_SHA:** pendiente del readback remoto final.
**GITHUB_REMOTE_VERIFIED:** el commit inicial fue verificado; seguimiento pendiente.
**GITHUB_EVIDENCE_INDEX_URL:** este archivo, bajo docs/certificaciones/.
**GITHUB_SIGNOFF_URL:** no aplica; no se declara certificación ni cierre de fase.
**SECURITY_SCAN:** pendiente del Quality Gate del SHA final.
**REVIEW_READY:** no; Gate final y evidencia concreta de los bloques auxiliares pendientes.

## Respaldo

- Ref remota: respaldo/issue-66-p14-constructor-8154037815-db32a79f-20261228-0845.
- SHA de la ref: db32a79fd01798d16b7fedc7ec0a0ceb8745a2e7.
- Bundle fuera del repositorio: C:\RIESGO_LAVADO_BACKUPS\issue66-p14-constructor-8154037815-db32a79f-20261228-0845\repository.bundle.
- SHA-256: F6CC5DC30D69C5A8B8531957C4956D398C05A69B30E4C72B0362CAADBAA87038.
- Procedencia: export del historial Git local en la base indicada. git bundle verify confirmó refs e historial completos; la recuperación de la base y el readback remoto de la ref verificaron el SHA.

## Evidencia primaria y causa

Los registros locales del servidor de desarrollo, inspeccionados sin publicar su contenido operacional, muestran una respuesta 200 de GET /api/matrices-riesgos/formularios/historial y respuestas 500 de POST /api/matrices-riesgos/formularios/{versionId}/clonar. La excepción señala que un snapshot de catálogo no coincide con una revisión íntegra persistida. El stack ubica el fallo en la reconciliación general de snapshots que se invoca al crear un clon. Los registros brutos no se incluyen en Git.

La llamada que lista versiones no aparece fallando en esa evidencia. En la interfaz, sin embargo, el error del POST de clonación se escribía en la misma señal errorVersiones que gobierna la tabla. Esto producía la apariencia de consulta fallida y ocultaba un historial que el GET sí había devuelto.

El botón de nueva versión de una versión publicada llama al endpoint de clonación. No se encontró una respuesta fallida de la ruta que crea un borrador vacío; por tanto, no se afirma que esa ruta esté rota ni se altera su contrato.

## Correcciones

1. Para clonación exacta, conservar los snapshots fuente y omitir la reconciliación contra la biblioteca actual que afecta también a snapshots no vinculados. Las referencias de campos activos siguen pasando por la validación existente de identidad física, elegibilidad y revisión íntegra; guardado ordinario no-clon conserva su reconciliación.
2. Mantener separado el error de clonación del error del GET de historial, de modo que el fallo de una acción no suprima la tabla.
3. El intento inicial de restaurar en la biblioteca global los grupos `grupoInstitucional`/`bloqueInstitucional` fue rechazado por CI: el validador dinámico confirmó que dichos metadatos vuelven a asignar campos canónicos a bloques predeterminados. Se revirtió esa reintroducción. El commit `96593ea803e8d7be105f9bb75fd176a3407a670b` eliminó precisamente esos metadatos y el agrupamiento de la paleta; ese historial solo demuestra la existencia de agrupación de campos por los seis bloques institucionales, no una biblioteca independiente de plantillas/bloques auxiliares guardados. No se va a restaurar un contrato estático bajo otro nombre.

## Pruebas y alcance

Se agregaron/ajustaron: prueba de integración sintética para preservar al clonar un snapshot divergente no vinculado; también verifica que un enlace de catálogo válido se clone y que un enlace activo con snapshot divergente siga rechazándose. La prueba de componente separa el error POST y mantiene visible la tabla. Las pruebas de paleta/registro continúan verificando agrupación por categorías y ausencia de bloques predeterminados; el intento de afirmar la agrupación histórica fija fue retirado después de que CI lo rechazara. No se ejecutaron tests, builds, instalaciones, Oracle XE ni validaciones visuales localmente.

`git diff --check` se verificará antes de publicar el seguimiento siguiente. El Gate previo [52318719199](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/52318719199) fue SUCCESS sobre la base BASE_CODE_SHA y no constituye evidencia de este cambio. El Gate [52326785188](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/52326785188), SHA `5de20b389c391d5f082e61dcf891b6fbabff021b`, terminó FAILURE en `Validate dynamic matrix forms and export contracts`: `Canonical field metadata still assigns fields to a preset form section or block.` La causa fue la reintroducción de agrupación estática en el modelo global. El seguimiento `310ec41297d4058e83594e47882ca1d36874c2be` retiró ese mapeo y pasó el validador, pero [Gate 52329039790](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/52329039790) terminó FAILURE en `Certify Matrices repository tests against disposable Oracle XE`: 15/16 pruebas PASS. La prueba de retiro de catálogo observó una asociación activa porque la regresión de clonado había creado un borrador sintético referenciado y lo dejó en la misma prueba. Se limpia ahora ese fixture después de verificar clonado válido y rechazo fail-closed. Es una corrección de aislamiento del test; se conservan sus aserciones y el guard de producto.

## Límites y remanentes

- La regresión sintética abarca un snapshot no vinculado. Si la definición real tiene un campo activo que referencia un snapshot sin una revisión válida, el sistema conserva el rechazo seguro; los logs disponibles no permiten demostrar que esa sea la forma del JSON de origen. No se cambia la biblioteca o datos institucionales para eludir esa validación.
- **BLOCKED_EVIDENCE — bloques auxiliares preguardados:** el historial inspeccionado no contiene una entidad, API, persistencia ni flujo de permisos de presets/bloques guardados del Constructor. El único dato histórico encontrado es el mapeo global a seis bloques que se retiró para mantener formularios dinámicos, y no es una fuente válida para recrear estructuras o presets. Para continuar este punto hace falta una captura anterior que muestre el bloque/preset y su nombre o la ruta/acción concreta donde se seleccionaba; no se inventan ni se consultan/crean datos institucionales.
- No se verificó un fallo al crear un borrador vacío; no se deben atribuir a ese flujo los errores observados de clonación.
- Oracle institucional, DNP_IHSS, main, producción, Excel, PDF, cálculos, mitigación y monitoreo permanecieron fuera del alcance.
- P14_CLOSED=NO. P15–P17 no iniciados.
