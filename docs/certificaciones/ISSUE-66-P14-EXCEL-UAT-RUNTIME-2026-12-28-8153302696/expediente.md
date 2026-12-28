# Issue #66 — P14 Excel labels: stale local runtime

- **Orden:** [comment 8153302696](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-8153302696)
- **Autor:** COD
- **Fecha local:** 2026-12-28 08:41 -06:00
- **Estado:** `SOURCE_GATE_SUCCESS;LOCAL_UAT_BLOCKED_BY_STALE_API_DLL;P14_NOT_CLOSED`
- **Rama:** `desarrollo`
- **HEAD inicial/remoto:** `cd0f4b5b670af9a9630c52381450f134557ce399`
- **SOURCE_CODE_SHA:** `cd0f4b5b670af9a9630c52381450f134557ce399` (sin cambios de producto en esta intervención)
- **EVIDENCE_COMMIT_SHA:** se registrará en el handoff final de Issue #66 después del push/readback.

## Hallazgo y causa raíz

La orden reporta que los XLSX de Evaluaciones Consolidadas para MR_RH01 v2, evaluaciones #117 y #118, muestran `SGRH`, `CUMP` y `RP` en «Valor» y las etiquetas resueltas en «Presentación». La observación UAT se conserva como evidencia reportada por Javier; COD no leyó datos de Oracle institucional ni recibió esos XLSX.

El código vigente ya contiene la traducción para las dos rutas de XLSX de Matrices de Riesgos en `MatricesRiesgosReportExportService.ObtenerValorExcelVisible`. Ambos endpoints usan ese servicio. La prueba física de exportación comprueba la etiqueta tanto en «Valor» como en «Presentación» y rechaza la clave técnica.

La causa de la diferencia observada es que la API local que alimenta Angular está ejecutando una DLL anterior al cambio productivo:

- `frontend/rl-app/src/environments/environment.ts` configura la API local en `http://localhost:5043/api`.
- El proceso que escucha en 5043 ejecuta `backend/RL.API/bin/Debug/net10.0/RL.API.dll`.
- La DLL local tiene fecha de modificación **2026-12-27 20:45:58 -06:00** y su proceso inició **20:46:01 -06:00**.
- El cambio de código que implementa «Valor» con etiqueta visible está en `fe502536e2156c6ed1ed2e3ef528b63f8b86b6c1`, confirmado **2026-12-27 21:25:33 -06:00**, posterior a la DLL cargada.

Así, el navegador local no está ejecutando el código presente en `desarrollo`; el resultado UAT no se corrige con otro cambio de fuente. No se sustituyó ni reinició el backend porque la orden vigente prohíbe builds locales, y el Gate existente no publica un artefacto de backend utilizable para actualizar este proceso.

## Evidencia primaria y verificaciones

1. **Repositorio:** HEAD local, `origin/desarrollo` y lectura `git ls-remote` coincidían en `cd0f4b5b670af9a9630c52381450f134557ce399`. No había cambios tracked al iniciar; todos los archivos untracked preexistentes permanecieron fuera del stage.
2. **Código:** el helper de valores de campos devuelve `ValorVisible` para una cadena persistida distinta; `CrearExcelMatrizDinamicaAsync` y `CrearExcelEvaluacionesConsolidadasCore` lo invocan en sus hojas dinámicas. La hoja de resultados calculados y las relaciones conservan sus contratos separados; no se alteraron.
3. **CI ya existente:** [Quality Gate 52223451457](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/52223451457), `SUCCESS` en el SHA exacto `cd0f4b5b670af9a9630c52381450f134557ce399`. La lectura de jobs/steps confirmó PASS en `Validate dynamic matrix forms and export contracts` y `Certify dynamic PDF/Excel export pairs and physical parity`.
4. **Ejecución local:** solo se leyeron configuración, proceso y metadatos de la DLL. No se descargó un XLSX con datos institucionales, no se ejecutó ninguna prueba, build, instalación, Playwright o consulta/escritura de Oracle.
5. **Gate artifacts:** el run 52223451457 solo expone `block7-browser-evidence-52223451457`; no contiene un artefacto de backend para reemplazar la DLL local.

## Respaldo previo verificado

- Ref remota creada para esta orden: [`respaldo/issue-66-p14-excel-visible-8153302696-cd0f4b5b-20261228-082425`](https://github.com/jmejia31/RIESGO_LAVADO/tree/respaldo/issue-66-p14-excel-visible-8153302696-cd0f4b5b-20261228-082425)
- SHA anclado: `cd0f4b5b670af9a9630c52381450f134557ce399`
- Bundle recuperable: `C:\RIESGO_LAVADO_BACKUPS\issue66-p14-excel-visible-8153302696-cd0f4b5b-20261228-082425.bundle`
- `git bundle verify`: PASS; bundle incluye historial y referencias Git.
- SHA-256: `E0C22AF984FDF40D5AEAC9CE7C70EE88FF5D4EF1DAEE46972E225281F392D33E`
- Readback de la ref con `git ls-remote`: coincide con el SHA anclado.

## Alcance y pendientes

- No hubo cambio de producto: la corrección de etiqueta ya está en el SHA de `desarrollo` y el Gate de ese SHA está verde. No se creó commit de código ni se repitieron pruebas.
- No se declara que la UAT de #117/#118 haya pasado. La prueba física sintética y el Gate son evidencia del contrato de fuente; no sustituyen la validación del XLSX descargado desde el proceso local.
- Para que el UAT local use el código ya publicado, falta reconstruir y reiniciar de forma controlada la API local, o suministrar un artefacto backend aprobado del mismo SHA. Esto excede la restricción actual de no hacer builds locales. **Autorización pendiente:** permitir explícitamente el rebuild/restart de la API local de desarrollo desde `cd0f4b5b670af9a9630c52381450f134557ce399`, o proporcionar el artefacto exacto ya construido.
- No se tocó Oracle institucional, `DNP_IHSS`, `main`, producción, datos, PDF, cálculos, formularios ni permisos.
- `P14_CLOSED=NO`; P15, P16 y P17 `NOT_STARTED`.

## Procedencia y límites

Evidencia primaria: lectura local de Git/configuración/proceso y respuestas de GitHub Actions para el run arriba enlazado. Interpretación: la DLL se compiló antes del commit de la corrección y el servicio activo conserva ese binario. El contenido específico de los XLSX de Javier no fue reproducido por COD.
