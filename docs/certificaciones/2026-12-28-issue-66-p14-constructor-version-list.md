# Issue #66 P14 — Diagnóstico focal del Constructor y listado de versiones

**Estado:** READY_FOR_GATE_REVIEW (no es cierre de P14).
**Autor:** COD.
**Orden:** [comentario 8154037815](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-8154037815).
**Rama:** desarrollo.
**BASE_CODE_SHA:** db32a79fd01798d16b7fedc7ec0a0ceb8745a2e7.
**SOURCE_CODE_SHA:** se resolverá al commit de código publicado.
**EVIDENCE_COMMIT_SHA:** se resolverá en el readback remoto de esta entrega.
**GITHUB_REMOTE_VERIFIED:** pendiente.
**GITHUB_EVIDENCE_INDEX_URL:** este archivo, bajo docs/certificaciones/.
**GITHUB_SIGNOFF_URL:** no aplica; no se declara certificación ni cierre de fase.
**SECURITY_SCAN:** pendiente del Quality Gate del SHA final.
**REVIEW_READY:** sí para revisión técnica del alcance; revisión CHAT y UAT Javier pendientes.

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
3. Restaurar los grupos de apoyo de la biblioteca canónica (grupoInstitucional, bloqueInstitucional) visibles en el código anterior al commit 96593ea803e8d7be105f9bb75fd176a3407a670b. Son organización de la paleta; no crean ni agregan secciones a formularios.

## Pruebas y alcance

Se agregaron/ajustaron: prueba de integración sintética para preservar al clonar un snapshot divergente no vinculado; también verifica que un enlace de catálogo válido se clone y que un enlace activo con snapshot divergente siga rechazándose. La prueba de componente separa el error POST y mantiene visible la tabla; las pruebas de paleta/registro verifican los grupos canónicos sin imponer secciones. No se ejecutaron tests, builds, instalaciones, Oracle XE ni validaciones visuales localmente.

git diff --check: PASS. El Gate previo [52318719199](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/52318719199) fue SUCCESS sobre la base BASE_CODE_SHA y no constituye evidencia de este cambio. El resultado final se debe asociar solo al nuevo SOURCE_CODE_SHA y registrarse en el informe de entrega.

## Límites y remanentes

- La regresión sintética abarca un snapshot no vinculado. Si la definición real tiene un campo activo que referencia un snapshot sin una revisión válida, el sistema conserva el rechazo seguro; los logs disponibles no permiten demostrar que esa sea la forma del JSON de origen. No se cambia la biblioteca o datos institucionales para eludir esa validación.
- La evidencia histórica del repositorio acredita grupos de campos canónicos dentro de la paleta. No acredita una biblioteca/API/tabla separada de plantillas de bloques guardados. Si se refiere a un objeto persistente distinto, el remanente queda BLOCKED_EVIDENCE hasta obtener una captura anterior o su nombre exacto.
- No se verificó un fallo al crear un borrador vacío; no se deben atribuir a ese flujo los errores observados de clonación.
- Oracle institucional, DNP_IHSS, main, producción, Excel, PDF, cálculos, mitigación y monitoreo permanecieron fuera del alcance.
- P14_CLOSED=NO. P15–P17 no iniciados.
