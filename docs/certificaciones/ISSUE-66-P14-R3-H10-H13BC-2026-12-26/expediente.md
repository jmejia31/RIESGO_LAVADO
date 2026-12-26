# Issue #66 — P14-R3: H10, H13-B y H13-C

- Fecha/hora local (America/Tegucigalpa): 2026-12-25 20:41 -06:00.
- Autor: COD.
- Órdenes acumulativas: [H10](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-8075066516) y [H13-B/H13-C](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-8080950576).
- Rama: `desarrollo`.
- `BASE_SHA`: `033d7c1a3b6008959d033632724ff9826ece4064`.
- `PRODUCT_SOURCE_SHA`: `435e140fabcd5b46c63e0734aedef1dc0d204558`.
- `SOURCE_CODE_SHA` final evaluado: `0e11f2c4c066615ed97d21a36ba1c076c80ee4d4` (incluye la corrección focal del setup de dos pruebas).
- `EVIDENCE_COMMIT_SHA`: se consignará en el handoff final; por diseño, el commit que contiene el valor no puede incluir su propio SHA sin autorreferencia.
- `GATE`: [Quality Gates 51883289765](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/51883289765), SHA `0e11f2c4c066615ed97d21a36ba1c076c80ee4d4`; `SUCCESS`, job principal 58/58 pasos y job de alcance/control exitosos.

## Respaldo y continuidad

- HEAD local/remoto inicial: `033d7c1a3b6008959d033632724ff9826ece4064`; `git pull --ff-only origin desarrollo` confirmó continuidad sin divergencia.
- No había intervención activa de ANTIG ni run de Actions en progreso antes del cambio; el último Gate de base era el run `51875057418`, `success`.
- Bundle recuperable previo: `%TEMP%/RIESGO_LAVADO-P14-R3-H10-H13-20261226/repo-all-refs.bundle`.
- `git bundle verify`: PASS.
- SHA-256 del bundle: `4A43BBB2BA69520C59D857EC32AE4F97AECA21B363F69791A015AF23D4409BC4`.
- Parche tracked previo: vacío; SHA-256 `E3B0C44298FC1C149AFBF4C8996FB92427AE41E4649B934CA495991B7852B855`.
- Manifiesto de estado previo: SHA-256 `77D5875173C94CE37F7D0D26398E5355C96E2D153A83B91A23B0EB05FB1F1CB8`.
- El respaldo contiene las referencias y el historial del repositorio. Los archivos no rastreados del usuario quedaron fuera del stage y se conservaron.

## Evidencia individual: H10 — eliminación de contratos estáticos

**Causa y alcance.** La remoción de los exportadores/proyector productivos fijos ya estaba en la historia publicada antes de esta intervención (commit antecesor `37aa01a0`, según el expediente P14-R3 anterior). La auditoría focal sobre `backend/RL.API` y `frontend/rl-app/src` no encontró `EsContratoInstitucional82`, `EsContratoInstitucional6Bloques`, `CAMPOS_CANONICOS_82`, `CrearExcelMatrizCompleta`, `CrearPdfMatrizCompleta`, `InstitutionalProjectionService`, `MatrizCompleta82` ni `ContratoInstitucional82`. El único resultado del escaneo de símbolos fue el validador de CI que menciona deliberadamente algunos identificadores para prohibir su reintroducción.

La falla residual era documental: referencias al workbook de 82 encabezados describían su cardinalidad como contrato actual del producto, incluida la antigua proyección Bloque 6 y guías de capacitación. Se marcaron como referencias históricas los documentos de bloques 1–9, el análisis de plan, auditoría Excel, referencia de catálogos y guía H08. La biblioteca canónica queda como fuente de identidades/semánticas reutilizables; no exige que una familia use esos campos.

**Controles.** Se conserva `tools/validate_dynamic_matrices_contract.js` como guardrail negativo. En el Gate final pasaron `Validate dynamic matrices, authorization and Phase 13 UAT contract`, `Validate dynamic matrix forms and export contracts` y `Certify dynamic PDF/Excel export pairs and physical parity` (20 casos físicos reportados). El escaneo focal no encuentra símbolos productivos que impongan 82 campos/seis bloques ni los exportadores fijos enumerados arriba; el único uso de nombres retirados está en el validador negativo. No se restauró contrato de 82 campos, seis bloques, ordinal fijo ni exportador interno.

## Evidencia individual: H13-B — paginación de evaluaciones para selectores

**Causa raíz.** `MatricesRiesgosCicloIntegralComponent` solicitaba solo `{ pagina: 1, registrosPorPagina: 200 }`, entregaba esa página al selector y descartaba `totalPaginas`.

**Corrección.** El componente recorre las páginas secuencialmente con el tamaño existente de 200; no cambia límites ni contratos del API. Valida página esperada, tamaño, total, cardinalidad de cada página y continuidad del contexto resuelto de familia/versión. Deduplica IDs preservando el orden original; si los datos se contradicen o el conjunto está incompleto, descarta todo el resultado y usa la notificación institucional. Así el selector puede buscar elementos que estaban después de la primera página sin mostrar resultados parciales.

**Evidencia CI:** 115 archivos Angular y 1,377 pruebas aprobadas, cero fallidas; las pruebas afectadas confirman 201 elementos con la última página presente, recepción del registro final por ambos selectores, búsqueda por texto/código, rechazo fail-closed de duplicados/conjuntos incompletos, cambio de contexto entre páginas, error en página posterior y resultado vacío. Las pruebas no se ejecutaron localmente.

## Evidencia individual: H13-C — refresco, concurrencia y selección

El cache de una sola carga se retiró. La lista se recarga al entrar/reingresar a Mitigación o Monitoreo y después de cada evento `persisted` de esos componentes. Una carga en curso se reutiliza al alternar entre las dos vistas; varios eventos durante una carga se agrupan en un refresco adicional. Al abandonar las vistas operativas, la suscripción se cancela, se invalida su generación y se limpia el contexto; una respuesta vieja no puede sobrescribir el nuevo estado. Al actualizar la lista, cada selector mantiene la evaluación seleccionada si sigue presente y limpia selección/detalles si dejó de ser elegible. **Evidencia CI:** las pruebas de ambos componentes pasaron dentro de las 1,377 pruebas Angular; no se alteraron sus aserciones. El primer Gate mostró que el único problema era que ambas pruebas omitían el binding inicial del `@Input`; el commit `0e11f2c4` corrigió el setup para enlazar la evaluación primero y retirarla después, acorde al ciclo Angular real.

**Estados visibles:** `loading`, `loaded`, `empty`, `error` e `idle`, con notificación institucional preservada para fallos reales. Las pruebas focales añadidas cubren entrada/reentrada, alternancia con petición activa, invalidación, refresco tras persistencia, coalescencia de cambios y retención/limpieza de selección en ambos selectores.

## Archivos fuente/documentales del cambio

- Código y regresiones: componente de ciclo integral (`.ts`, `.html`, `.spec.ts`); componentes Mitigación y Monitoreo (`.ts`, `.spec.ts`).
- Guías históricas: `MATRICES_RIESGOS_CONTRATO_82_CAMPOS.md`, `MATRIZ_COMPLETA_BLOQUE_1.md` a `MATRIZ_COMPLETA_BLOQUE_9.md`, `BLOQUE_2_AUDITORIA_EXCEL_PRODUCCION.md`, `MATRICES_RIESGOS_CATALOGOS_INSTITUCIONALES.md`, `ANALISIS_PLAN_DEFINITIVO_MATRIZ_RIESGOS.md`, `GUIA_VALIDACION_MANUAL_H08.md` y `Capacitación Institucional/README.md`.
- Sin cambios backend, contratos REST, Oracle, recursos de cálculo, matrices/versions persistidas, exportadores productivos ni permisos.

## Verificación, restricciones y resultado

- `git diff --check`: validación final del expediente pendiente antes del commit documental. Los pushes selectivos del código fueron aceptados; `git ls-remote` confirmó HEAD `0e11f2c4c066615ed97d21a36ba1c076c80ee4d4`.
- Tests/compilaciones/instalaciones locales: NO ejecutados por la orden.
- CI: primer run `51881133550` reportó 1,375/1,377 pruebas Angular aprobadas y dos pruebas de setup fallidas; se corrigió solo su primer binding y se publicó `0e11f2c4`. El Gate final `51883289765` terminó `SUCCESS`, con 58/58 pasos y scope/control en verde.
- Conteos finales CI: Angular 115/115 archivos, 1,377 PASS/0 FAIL; backend 1,685 PASS/19 SKIP/0 FAIL; E2E 111 PASS/7 SKIP más el navegador real Oracle XE 1/1 PASS; validaciones focales de proyección/identidades Oracle XE y exports físicos PDF/XLSX PASS; auditoría completa npm `SECURITY_AUDIT=PASS_FULL_TREE`; construcción de ambos contenedores y verificación non-root PASS.
- El workflow de push ejecutó los controles completos definidos institucionalmente; este alcance no fue elegido como repetición manual. No se ejecutaron pruebas locales ni se inició una ejecución por `workflow_dispatch`.
- Ninguna prueba, compilación o instalación local se ejecutó. El run fallido no se repitió manualmente: la corrección de los dos fixtures se publicó y el evento de push activó el único Gate final.
- `GITHUB_EVIDENCE_INDEX_URL`: `https://github.com/jmejia31/RIESGO_LAVADO/blob/desarrollo/docs/certificaciones/INDEX.json`.
- `GITHUB_SIGNOFF_URL`: `https://github.com/jmejia31/RIESGO_LAVADO/issues/66`.
- `GITHUB_REMOTE_VERIFIED`: source SHA `0e11f2c4c066615ed97d21a36ba1c076c80ee4d4` confirmado por `git ls-remote`; la lectura remota final de evidencia se reporta en el handoff de Issue #66.
- `SECURITY_SCAN`: `PASS_FULL_TREE` en Quality Gate 51883289765.
- `REVIEW_READY`: pendiente de lectura remota final, UAT del propietario y revisión independiente de CHAT; no implica cierre de P14.
- Sin acceso/cambio a Oracle institucional, datos institucionales, `DNP_IHSS`, `main` o producción. P14 queda abierta; P15, P16 y P17 no se inician.

## Criterio de cierre de esta evidencia

El commit documental se registrará en el handoff final para evitar autorreferenciar su propio SHA. Debe verificarse por GitHub API el readback de este expediente, `SHA256SUMS.txt`, `INDEX.json`, bitácora y estado. Gate final asociado a `SOURCE_CODE_SHA=0e11f2c4c066615ed97d21a36ba1c076c80ee4d4`. No se declara P14 cerrada; la decisión final y pruebas manuales corresponden al propietario y CHAT.
