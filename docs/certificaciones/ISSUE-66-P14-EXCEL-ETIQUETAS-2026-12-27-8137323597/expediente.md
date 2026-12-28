# Issue #66 — P14: etiquetas visibles en exportaciones Excel

**Orden:** [comentario 8137323597](https://github.com/jmejia31/RIESGO_LAVADO/issues/66#issuecomment-8137323597)\
**Autor:** COD\
**Fecha local:** 2026-12-27 (UTC−06:00)\
**Rama:** `desarrollo`\
**BASE_SHA:** `30ea69626311d786c122765bf9f3ab0f067843a8`\
**SOURCE_CODE_SHA:** `fe502536e2156c6ed1ed2e3ef528b63f8b86b6c1`\
**EVIDENCE_COMMIT_SHA:** `RECORDED_IN_FINAL_ISSUE_HANDOFF`

## Alcance y causa raíz

La proyección dinámica ya entregaba tanto el valor persistido tipado como `ValorVisible`, derivado de la versión/snapshot asociado a la evaluación. El exportador Excel escribía el dato persistido en la columna `Valor` y la etiqueta resuelta únicamente en `Presentación`. Así se filtraban claves como `SGRH`, `CUMP` y `RP` en una columna que el usuario interpreta como valor.

La corrección se limita a las dos rutas XLSX dinámicas del módulo: evaluación de matriz y evaluación consolidada. Un helper utiliza `ValorVisible` para campos con estado `VALUE` cuando la representación persistida difiere de la representación visible. Para los demás casos conserva el dato tipado original, incluidos números, fechas, booleanos, cero y valores nulos. No altera el dato almacenado ni contratos, versiones o cálculos.

El helper recibe la etiqueta ya resuelta para la evaluación y revisión exactas. No busca la etiqueta en un catálogo actual, no agrega mapas fijos y devuelve el marcador legible ya previsto por la proyección cuando falta una etiqueta. Las colecciones relacionadas ya utilizan su resolver visible existente; se revisaron y no requirieron cambios para este hallazgo. PDF, APIs, persistencia, filtros, fórmulas, detalle y flujos de mitigación/monitoreo no cambiaron.

## Archivos del delta

- `backend/RL.API/Features/MatricesRiesgos/Application/MatricesRiesgosReportExportService.cs`: ambas exportaciones Excel escriben la etiqueta visible resuelta en la columna dinámica `Valor` cuando corresponde; `Presentación` y `Estado` permanecen.
- `backend/RL.API.Tests/Features/MatricesRiesgos/MatricesRiesgosP12DynamicExportTests.cs`: regresiones que inspeccionan celdas físicas de XLSX para etiquetas de revisiones históricas distintas, selección múltiple, etiqueta faltante, preservación de código de riesgo, cero/booleano y protección de inyección de fórmula.

El ajuste a una expectativa PDF en el mismo test acompaña el fixture sintético de catálogo añadido a la prueba compartida: la función PDF no se modificó. No se tocó lógica exportadora PDF.

## Matriz de evidencia

| Caso | Comprobación incorporada en la suite afectada | Estado de ejecución |
|---|---|---|
| Mismo código con etiquetas distintas en dos revisiones históricas | La celda física `Valor` de cada hoja debe coincidir solo con la etiqueta de su revisión | Pendiente del Gate del SHA final |
| Catálogo de selección múltiple | La celda física `Valor` debe contener las etiquetas visibles y no los códigos | Pendiente del Gate del SHA final |
| Etiqueta ausente | La celda física `Valor` debe usar `Etiqueta no disponible` y no exponer la clave | Pendiente del Gate del SHA final |
| Identidad institucional | El código legítimo del riesgo se conserva en `Código de riesgo` | Pendiente del Gate del SHA final |
| Tipos y seguridad | Las aserciones existentes de cero, booleano y celda de texto de fórmula se conservan | Pendiente del Gate del SHA final |
| Estructuras dinámicas | Las suites existentes verifican campos por esquema/version exactos; los nuevos casos se agregan a esas suites | Pendiente del Gate del SHA final |

Las comprobaciones físicas inspeccionan `xl/worksheets/*.xml` y la intersección de encabezado/columna/registro, no únicamente la presencia textual de la etiqueta en el archivo ZIP.

## Ajustes a partir del primer Gate

El único run automático inicial [52218020168](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/52218020168), para `2d7500decc5e034f0658cfaf996b1a466162afee`, terminó `failure` en el paso de pares PDF/Excel dinámicos. De los 21 casos de `MatricesRiesgosP12DynamicExportTests`, 19 pasaron y 2 fallaron por expectativas de prueba, no por una regresión del exportador:

1. `MixedFamiliesAndHistoricalVersions_AreSeparatedAndPreserveFilteredIdentityAndTypedValues`: dos campos de fixture tenían etiqueta `Área`; el lector físico buscó el primer encabezado coincidente y verificó la columna del campo de texto. Se cambió solo el fixture de texto a `Área descriptiva` para hacer única la etiqueta objetivo.
2. `P13PresentationParity_PhysicalXlsxAndPdfPreserveLabelsDatesWithoutShiftAndPersistedValues`: la prueba todavía esperaba `OPCION_B` en la columna visible `Valor`. Se actualizó a comparar las celdas físicas `Valor` y `Presentación` con `Opción B` y a asegurar que no se expongan la clave conocida ni la clave sin etiqueta.

El segundo cambio refuerza la orden vigente y mantiene los asertos de fecha, cero, nulo, inyección de fórmula y no recálculo. La corrección no modifica código productivo. El Gate final del push de esta corrección focal está pendiente; no se atribuye `SUCCESS` a `52218020168`.

El Gate [52219166795](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/52219166795), en `0981c7e8aea3495853b1e7014b699bc4d97ff721`, pasó la suite focal de exportaciones PDF/Excel y falló después en la certificación Oracle XE de 2,006 resultados. Los valores matemáticos persistidos y los valores de proyección API pasaron. La única aserción fallida comparaba la celda XLSX `Valor` con el objeto tipado crudo (`Riesgo Alto`) y no con la presentación visible que ahora exige el contrato (`ValorVisible`, resuelto para esa versión; el fixture sintético no declara catálogo para ese campo y por ello informa `Etiqueta no disponible`). Se actualizó solo la expectativa del test de integración para comprobar la representación que corresponde a una celda de usuario; se preservaron las comparaciones matemáticas anteriores y la cobertura de exportación. No se modificó el exportador ni ningún otro código productivo. El Gate correctivo de este ajuste de prueba sigue pendiente; no se atribuye éxito al run rojo.

## Verificación y límites

- `git diff --check` desde el baseline hasta el commit de código: **PASS**.
- **No** se ejecutaron pruebas, compilaciones, instalaciones, pruebas visuales ni conexión con Oracle localmente, por instrucción. Los casos automatizados y controles obligatorios quedan a cargo de GitHub Actions.
- Gate de referencia previo al cambio: [52185772779](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/52185772779), `SUCCESS` para el baseline `30ea69626311d786c122765bf9f3ab0f067843a8`. No se atribuye ese resultado al cambio actual.
- Gate final del ajuste de prueba: **pendiente de publicación y verificación**. Los runs `52218020168` y `52219166795` son rojos y no son evidencia de éxito. El primero tuvo dos expectativas obsoletas de la suite focal; el segundo pasó dicha suite y detectó una expectativa obsoleta sobre valor tipado frente a valor visible en la prueba Oracle XE de cálculos. Se registrará el SHA/resultado exactos del Gate correctivo en el comentario de Issue #66 después del push/readback.
- `origin/desarrollo` estaba en `30ea69626311d786c122765bf9f3ab0f067843a8` antes de publicar. La rama de respaldo y su SHA se detallan abajo.
- No se leyeron ni modificaron Oracle institucional, `DNP_IHSS`, `main`, producción, datos persistidos ni versiones históricas. No se reprogramaron workflows.
- UAT visual/funcional de Javier y revisión independiente de CHAT permanecen pendientes. `P14_CLOSED=NO`; P15, P16 y P17 no iniciados.

## Respaldo recuperable anterior al cambio

- Ref remota: `respaldo/issue-66-p14-excel-labels-8137323597-30ea6962-20261227-210440`
- SHA respaldado: `30ea69626311d786c122765bf9f3ab0f067843a8`
- Bundle: `issue66-p14-excel-labels-30ea6962-20261227-210440.bundle`
- SHA-256 del bundle: `1A6A8736F570FAA3918F0466EF215B3DAFDAAB9CB67E42AABB4C43722245F460`
- `git bundle verify` y restauración en espejo: **PASS**, HEAD restaurado igual al baseline.
- Archivo separado de los elementos locales no rastreados: `untracked-20261227-210440.tar.gz`, SHA-256 `BFD77DAB379395F17D1AB979BBBA3CE4477C7DAEDCCF3BA921D7A02A715142D3`.
- Manifiesto de rutas: SHA-256 `E6663139B9A74E72FA831E1056DDAF8E6B350D289BD2ECF514C694EF8A9EAF95`. Se verificaron 69,000 archivos restaurados; los artefactos ajenos permanecieron fuera del stage.
- Custodia local del respaldo: `C:\RIESGO_LAVADO_BACKUPS\issue-66-p14-excel-labels-8137323597-20261227-210440`.

## Estado de certificación

`STATUS=AWAITING_FINAL_GITHUB_ACTIONS_GATE_AND_OWNER_UAT`\
`GITHUB_REMOTE_VERIFIED=POST_PUSH_READBACK_REQUIRED`\
`SECURITY_SCAN=GITHUB_ACTIONS_PENDING`\
`REVIEW_READY=AWAITING_GATE_CHAT_REVIEW_AND_OWNER_UAT`\
`P14_CLOSED=NO`
`NEXT_POINT=NOT_AUTHORIZED`
