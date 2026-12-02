# Issue #60 — corrección de regresión del Quality Gate

**Autor:** COD
**Rama:** `desarrollo`
**SHA base:** `555afee69cc6a481d372486af568e191f8bb9568`
**Alcance:** fixture de prueba `CampoCanonicoRegistryTests`; sin cambio de lógica productiva.

## Evidencia primaria

- El Quality Gate [46946410319](https://github.com/jmejia31/RIESGO_LAVADO/actions/runs/46946410319) evaluó el SHA base y falló en la suite backend porque el fixture de la prueba de 82 campos asociaba `CAT_SINTETICO` a `area_principal`, contrario al contrato canónico vigente.
- La prueba ahora usa claves de catálogo canónicas para los campos con catálogo definido por el manifiesto y espera rechazo de publicación exclusivamente para `area_consolidada`, cuyo catálogo/snapshot no está definido en la fuente Excel verificada.
- El Excel usado para la verificación de pruebas fue `docs/0. Documentación del Cliente/Matrices de Riesgos.xlsx`; SHA-256 antes y después: `5C3FC00864947AFE1E34D3D6FFDFC6DA008EAA3C8F1C6C764161014D5EF9A385`.
- El archivo se copió solo a la carpeta ignorada de salida de tests porque la copia rastreada en la raíz del checkout está borrada localmente. La copia temporal se eliminó tras la ejecución; el borrado local y la fuente original se conservaron.

## Verificación ejecutada

`dotnet test backend/RL.API.Tests/RL.API.Tests.csproj --no-restore --configuration Release`: **1411 aprobadas, 20 omitidas, 0 fallidas (1431 total)**. Los tests Oracle XE están omitidos por la configuración local; no se interpretan como aprobados ni se conectó Oracle institucional.

La prueba sintética `CampoCanonicoRegistryTests` también se ejecutó focalizada antes de la suite completa: **5/5 aprobadas**.

## Límites

Este resultado corrige la regresión de CI en la prueba; no certifica la biblioteca versionada de catálogos CAT-01 a CAT-11, la asociación física del campo 25, la publicación gobernada en Oracle XE, ni el recorrido único de seis bloques. La Issue #60 permanece abierta. La lista de un catálogo “Área Consolidada” observada en captura no autoriza a inventar su contenido, ID o snapshot.

`SOURCE_CODE_SHA=555afee69cc6a481d372486af568e191f8bb9568`
`EVIDENCE_COMMIT_SHA=PENDING`
`QUALITY_GATE_FOR_FIX=PENDING_NEW_SHA`
`OWNER_ACCEPTANCE=PENDING`
