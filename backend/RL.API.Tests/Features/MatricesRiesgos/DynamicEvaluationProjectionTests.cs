using System.Reflection;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using RL.API.Core.Security;
using RL.API.Features.MatricesRiesgos;
using RL.API.Features.MatricesRiesgos.Application;
using RL.API.Features.MatricesRiesgos.Contracts;
using RL.API.Features.MatricesRiesgos.Persistence;
using RL.API.Shared.Results;
using Xunit;

namespace RL.API.Tests.Features.MatricesRiesgos;

public sealed class DynamicEvaluationProjectionTests
{
    private readonly DynamicEvaluationProjectionMapper _mapper = new();

    [Theory]
    [InlineData(10, 1, "FAM_A", 1)]
    [InlineData(15, 2, "FAM_A", 2)]
    [InlineData(25, 3, "FAM_B", 1)]
    [InlineData(150, 4, "FAM_C", 1)]
    public void Map_DynamicFormsOf10_15_25_150Fields_PreservesExactStructureWithoutTruncation(
        int fieldCount,
        long versionId,
        string familyCode,
        int versionNumber)
    {
        (string verJson, string dataJson) = BuildDynamicForm(fieldCount, familyCode);
        DynamicEvaluationSnapshot snapshot = CreateSnapshot(
            evaluationId: 1000 + fieldCount,
            familyId: versionId,
            familyCode: familyCode,
            versionId: versionId,
            versionNumber: versionNumber,
            versionJson: verJson,
            dataJson: dataJson,
            calcJson: "{\"puntaje_total\":42.5}");

        DynamicEvaluationProjectionDto dto = _mapper.Map(snapshot);

        Assert.Equal(1000 + fieldCount, dto.EvaluationId);
        Assert.Equal(versionId, dto.VersionId);
        Assert.Equal(versionNumber, dto.VersionNumber);
        Assert.Equal(fieldCount, dto.TotalCampos);
        Assert.Equal(fieldCount, dto.Secciones.Sum(s => s.Campos.Count));
        Assert.Equal($"valor_{familyCode}_1", dto.Secciones[0].Campos[0].ValorVisible);
        Assert.Equal($"valor_{familyCode}_{fieldCount}", dto.Secciones[^1].Campos[^1].ValorVisible);
        Assert.Equal(42.5m, Convert.ToDecimal(dto.ResumenCalculosPersistidos["puntaje_total"]));
    }

    [Fact]
    public void Map_HistoricalVersionV1AfterV2Exists_AndHomonymousLabelsAcrossFamilies_NeverMixesData()
    {
        const string verJsonFamA = """
        {
          "secciones": [{
            "id": "s1", "orden": 1, "titulo": "Datos A",
            "campos": [{ "id": "c_monto_a", "clave": "monto_operativo", "etiqueta": "Monto", "tipo": "numero", "orden": 1 }]
          }]
        }
        """;
        const string verJsonFamB = """
        {
          "secciones": [{
            "id": "s1", "orden": 1, "titulo": "Datos B",
            "campos": [{ "id": "c_monto_b", "clave": "monto_patrimonial", "etiqueta": "Monto", "tipo": "numero", "orden": 1 }]
          }]
        }
        """;

        DynamicEvaluationProjectionDto projA = _mapper.Map(CreateSnapshot(
            evaluationId: 201, familyId: 10, familyCode: "FAM_A", versionId: 101, versionNumber: 1,
            versionJson: verJsonFamA,
            dataJson: "{\"monto_operativo\":1250,\"monto_patrimonial\":99999,\"clave_extra_desconocida\":\"no_fabricar\"}"));

        DynamicEvaluationProjectionDto projB = _mapper.Map(CreateSnapshot(
            evaluationId: 202, familyId: 20, familyCode: "FAM_B", versionId: 201, versionNumber: 1,
            versionJson: verJsonFamB,
            dataJson: "{\"monto_patrimonial\":8800}"));

        Assert.Single(projA.Secciones[0].Campos);
        Assert.Equal("monto_operativo", projA.Secciones[0].Campos[0].Clave);
        Assert.Equal(1250L, projA.Secciones[0].Campos[0].Valor);
        Assert.DoesNotContain(projA.Secciones[0].Campos, c => c.Clave == "clave_extra_desconocida");

        Assert.Single(projB.Secciones[0].Campos);
        Assert.Equal("monto_patrimonial", projB.Secciones[0].Campos[0].Clave);
        Assert.Equal(8800L, projB.Secciones[0].Campos[0].Valor);
    }

    [Fact]
    public void Map_PersistedCalculationLabelsComeFromExactHistoricalVersionOrGovernedCanonicalMetadata()
    {
        const string versionV1 = """
        {"secciones":[{"id":"historical","orden":1,"titulo":"Histórica","campos":[
          {"id":"calc-personalizado","clave":"resultado_personalizado","etiqueta":"Resultado visible histórico","tipo":"formula","orden":1}
        ]}]}
        """;
        const string versionV2 = """
        {"secciones":[{"id":"current","orden":1,"titulo":"Actual","campos":[
          {"id":"calc-personalizado","clave":"resultado_personalizado","etiqueta":"Resultado visible actual","tipo":"formula","orden":1}
        ]}]}
        """;
        const string canonicalVersion = """
        {"secciones":[{"id":"canonical","orden":1,"titulo":"Canónica","campos":[
          {"id":"nivel_riesgo_inherente","clave":"nivel_riesgo_inherente","etiqueta":"nivel_riesgo_inherente","campoCanonicoId":13,"tipo":"formula","orden":1}
        ]}]}
        """;

        DynamicEvaluationProjectionDto historical = _mapper.Map(CreateSnapshot(
            810, 80, "FAM_LABELS", 801, 1, versionV1, "{}", "{\"resultado_personalizado\":4}"));
        DynamicEvaluationProjectionDto current = _mapper.Map(CreateSnapshot(
            811, 80, "FAM_LABELS", 802, 2, versionV2, "{}", "{\"resultado_personalizado\":5}"));
        DynamicEvaluationProjectionDto canonical = _mapper.Map(CreateSnapshot(
            812, 81, "FAM_CANONICAL", 803, 1, canonicalVersion, "{}", "{\"nivel_riesgo_inherente\":\"ALTO\"}"));

        Assert.Equal("Resultado visible histórico", Assert.Single(historical.Secciones[0].Campos).Etiqueta);
        Assert.Equal("Resultado visible actual", Assert.Single(current.Secciones[0].Campos).Etiqueta);
        Assert.Equal("Resultado visible histórico", historical.Secciones[0].Campos[0].Etiqueta);
        Assert.Equal("Resultado visible actual", current.Secciones[0].Campos[0].Etiqueta);
        Assert.Equal("nivel_riesgo_inherente", Assert.Single(canonical.ResumenCalculosPersistidos).Key);
        Assert.NotEqual("nivel_riesgo_inherente", canonical.Secciones[0].Campos[0].Etiqueta);
        Assert.False(canonical.Secciones[0].Campos[0].Etiqueta.Contains('_'));
    }

    [Fact]
    public void Map_SameFamilyV1AfterDefaultMovesToV2_UsesEachVersionCatalogAndFieldContract()
    {
        const string versionV1 = """
        {
          "catalogos": [{"codigo":"CAT_ESTADO","revisionId":31,"nombre":"Estados V1","elementos":[{"codigo":"A","etiqueta":"Activo V1"}]}],
          "secciones": [{"id":"s1","orden":1,"titulo":"Versión 1","campos":[
            {"id":"f_estado_v1","clave":"estado_v1","etiqueta":"Estado V1","tipo":"select","catalogoCodigo":"CAT_ESTADO","orden":1}
          ]}]
        }
        """;
        const string versionV2 = """
        {
          "catalogos": [{"codigo":"CAT_ESTADO","revisionId":32,"nombre":"Estados V2","elementos":[{"codigo":"B","etiqueta":"En revisión V2"},{"codigo":"C","etiqueta":"Cerrado V2"}]}],
          "secciones": [{"id":"s1","orden":1,"titulo":"Versión 2","campos":[
            {"id":"f_estados_v2","clave":"estados_v2","etiqueta":"Estados nuevos","tipo":"multiselect","catalogoCodigo":"CAT_ESTADO","orden":1}
          ]}]
        }
        """;

        DynamicEvaluationProjectionDto historicalV1 = _mapper.Map(CreateSnapshot(
            601, 77, "FAM_HIST", 701, 1, versionV1, "{\"estado_v1\":\"A\"}", "{\"resultado\":1}"));
        DynamicEvaluationProjectionDto currentV2 = _mapper.Map(CreateSnapshot(
            602, 77, "FAM_HIST", 702, 2, versionV2, "{\"estados_v2\":[\"B\",\"C\"]}", "{\"resultado\":2}"));

        DynamicEvaluationFieldDto oldField = Assert.Single(historicalV1.Secciones[0].Campos);
        DynamicEvaluationFieldDto currentField = Assert.Single(currentV2.Secciones[0].Campos);
        Assert.Equal(701L, historicalV1.VersionId);
        Assert.Equal("estado_v1", oldField.Clave);
        Assert.Equal("select", oldField.Tipo);
        Assert.Equal("Activo V1", oldField.ValorVisible);
        Assert.Equal((long?)31, oldField.CatalogoRevisionId);
        Assert.Equal(702L, currentV2.VersionId);
        Assert.Equal("estados_v2", currentField.Clave);
        Assert.Equal("multiselect", currentField.Tipo);
        Assert.Equal("En revisión V2, Cerrado V2", currentField.ValorVisible);
        Assert.Equal((long?)32, currentField.CatalogoRevisionId);
        Assert.Equal(1L, Convert.ToInt64(historicalV1.ResumenCalculosPersistidos["resultado"]));
        Assert.Equal(2L, Convert.ToInt64(currentV2.ResumenCalculosPersistidos["resultado"]));
    }

    [Fact]
    public void Map_DistinguishesZeroFalseNullEmptyPendingNotCapturedNotApplicableAndHistoricalCatalogs()
    {
        const string verJson = """
        {
          "catalogos": [{
            "codigo": "CAT_HIST_NIVEL",
            "nombre": "Escala Histórica V1",
            "revisionId": 77,
            "elementos": [
              { "codigo": "H1", "etiqueta": "Nivel Histórico Uno (ÁÉÍÓÚ)" },
              { "codigo": "H2", "etiqueta": "Nivel Histórico Dos" }
            ]
          }],
          "secciones": [{
            "id": "s1", "orden": 1, "titulo": "Validación de tipos",
            "campos": [
              { "id": "f_zero", "clave": "campo_cero", "etiqueta": "Valor cero", "tipo": "numero", "orden": 1 },
              { "id": "f_false", "clave": "campo_falso", "etiqueta": "Bandera falsa", "tipo": "booleano", "orden": 2 },
              { "id": "f_null", "clave": "campo_nulo", "etiqueta": "Campo nulo", "tipo": "texto", "orden": 3 },
              { "id": "f_empty", "clave": "campo_vacio", "etiqueta": "Campo vacío", "tipo": "texto", "orden": 4 },
              { "id": "f_absent", "clave": "campo_no_capturado", "etiqueta": "No capturado", "tipo": "texto", "orden": 5 },
              { "id": "f_calc_ok", "clave": "calculo_persistido", "etiqueta": "Resultado persistido", "tipo": "formula", "orden": 6 },
              { "id": "f_calc_pend", "clave": "calculo_pendiente", "etiqueta": "Cálculo pendiente", "tipo": "formula", "orden": 7 },
              { "id": "f_cat", "clave": "nivel_cat", "etiqueta": "Nivel catálogo", "tipo": "select", "catalogoCodigo": "CAT_HIST_NIVEL", "orden": 8 },
              { "id": "f_multi", "clave": "lista_multi", "etiqueta": "Selección múltiple", "tipo": "multiselect", "catalogoCodigo": "CAT_HIST_NIVEL", "orden": 9 },
              { "id": "f_cond", "clave": "detalle_condicional", "etiqueta": "Solo si bandera es true", "tipo": "texto", "orden": 10,
                "condiciones": [{ "campo": "campo_falso", "operador": "igual", "valor": "true" }] },
              { "id": "f_xss", "clave": "texto_xss", "etiqueta": "Texto seguro", "tipo": "texto", "orden": 11 }
            ]
          }]
        }
        """;

        const string dataJson = """
        {
          "campo_cero": 0,
          "campo_falso": false,
          "campo_nulo": null,
          "campo_vacio": "",
          "nivel_cat": "H1",
          "lista_multi": ["H1", "H2"],
          "detalle_condicional": "no debe mostrarse porque es condicional",
          "texto_xss": "<script>alert('xss')</script> Ñandú"
        }
        """;

        DynamicEvaluationProjectionDto dto = _mapper.Map(CreateSnapshot(
            evaluationId: 301, familyId: 30, familyCode: "FAM_TYPES", versionId: 301, versionNumber: 1,
            versionJson: verJson,
            dataJson: dataJson,
            calcJson: "{\"calculo_persistido\": 0}"));

        Dictionary<string, DynamicEvaluationFieldDto> byKey = dto.Secciones[0].Campos.ToDictionary(c => c.Clave);

        Assert.Equal("VALUE", byKey["campo_cero"].Estado);
        Assert.Equal(0L, byKey["campo_cero"].Valor);
        Assert.Equal("0", byKey["campo_cero"].ValorVisible);

        Assert.Equal("VALUE", byKey["campo_falso"].Estado);
        Assert.Equal(false, byKey["campo_falso"].Valor);
        Assert.Equal("No", byKey["campo_falso"].ValorVisible);

        Assert.Equal("NULL", byKey["campo_nulo"].Estado);
        Assert.Equal("EMPTY", byKey["campo_vacio"].Estado);
        Assert.Equal("NOT_CAPTURED", byKey["campo_no_capturado"].Estado);

        Assert.Equal("VALUE", byKey["calculo_persistido"].Estado);
        Assert.Equal("0", byKey["calculo_persistido"].ValorVisible);
        Assert.Equal("CALCULATED", byKey["calculo_persistido"].Origen);

        Assert.Equal("PENDING", byKey["calculo_pendiente"].Estado);

        Assert.Equal("Nivel Histórico Uno (ÁÉÍÓÚ)", byKey["nivel_cat"].ValorVisible);
        Assert.Equal(77L, byKey["nivel_cat"].CatalogoRevisionId);

        Assert.Equal("MULTIPLE", byKey["lista_multi"].Cardinalidad);
        Assert.Equal("Nivel Histórico Uno (ÁÉÍÓÚ), Nivel Histórico Dos", byKey["lista_multi"].ValorVisible);

        Assert.False(byKey["detalle_condicional"].Visible);
        Assert.Equal("NOT_APPLICABLE", byKey["detalle_condicional"].Estado);
        Assert.Equal(10, dto.TotalCamposVisibles);

        Assert.Equal("<script>alert('xss')</script> Ñandú", byKey["texto_xss"].ValorVisible);
    }

    [Fact]
    public void Map_P13Presentation_ResolvesLocalOptionsHistoricalCatalogsUnknownCodesDatesZeroAndNoCalc()
    {
        const string verV1Json = """
        {
          "catalogos": {
            "CAT_LOCAL_CERT": {
              "codigo": "CAT_LOCAL_CERT",
              "nombre": "Opciones Locales Certificación",
              "elementos": [
                { "codigo": "OPCION_A", "valor": "Opción A", "orden": 1 },
                { "codigo": "OPCION_B", "valor": "Opción B", "orden": 2 }
              ]
            },
            "CAT_CENTRAL_HIST": {
              "codigo": "CAT_CENTRAL_HIST",
              "nombre": "Catálogo Central Histórico",
              "revisionId": 101,
              "elementos": [
                { "codigo": "ESTADO_1", "valor": "Etiqueta Histórica V1", "orden": 1 }
              ]
            }
          },
          "definicionFormulario": {
            "secciones": [{
              "id": "sec_cert",
              "orden": 1,
              "titulo": "Certificación sin cálculo",
              "campos": [
                { "id": "c_local_cat", "clave": "opcion_local_cat", "etiqueta": "Opción local catálogo", "tipo": "selector-catalogo", "codigoCatalogo": "CAT_LOCAL_CERT", "orden": 1 },
                { "id": "c_local_inline", "clave": "opcion_inline", "etiqueta": "Opción inline", "tipo": "select", "opciones": [
                  { "codigo": "OPCION_A", "valor": "Opción A" },
                  { "codigo": "OPCION_B", "valor": "Opción B" }
                ], "orden": 2 },
                { "id": "c_central", "clave": "estado_central", "etiqueta": "Estado central", "tipo": "selector-catalogo", "codigoCatalogo": "CAT_CENTRAL_HIST", "orden": 3 },
                { "id": "c_unknown", "clave": "codigo_desconocido", "etiqueta": "Código desconocido", "tipo": "selector-catalogo", "codigoCatalogo": "CAT_LOCAL_CERT", "orden": 4 },
                { "id": "c_fecha", "clave": "fecha_captura", "etiqueta": "Fecha de captura", "tipo": "fecha", "orden": 5 },
                { "id": "c_fecha_iso", "clave": "fecha_iso_utc", "etiqueta": "Fecha ISO sin desfase", "tipo": "date", "orden": 6 },
                { "id": "c_fecha_null", "clave": "fecha_nula", "etiqueta": "Fecha nula", "tipo": "fecha", "orden": 7 },
                { "id": "c_cero", "clave": "monto_cero", "etiqueta": "Monto cero", "tipo": "numero", "orden": 8 }
              ]
            }]
          }
        }
        """;

        const string verV2Json = """
        {
          "catalogos": [
            {
              "codigo": "CAT_CENTRAL_HIST",
              "nombre": "Catálogo Central Vigente",
              "revisionId": 102,
              "elementos": [
                { "codigo": "ESTADO_1", "valor": "Etiqueta Modificada V2", "orden": 1 }
              ]
            }
          ],
          "secciones": [{
            "id": "sec_cert",
            "orden": 1,
            "titulo": "Certificación v2",
            "campos": [
              { "id": "c_central", "clave": "estado_central", "etiqueta": "Estado central", "tipo": "selector-catalogo", "codigoCatalogo": "CAT_CENTRAL_HIST", "orden": 1 }
            ]
          }]
        }
        """;

        const string dataV1Json = """
        {
          "opcion_local_cat": "OPCION_B",
          "opcion_inline": "OPCION_B",
          "estado_central": "ESTADO_1",
          "codigo_desconocido": "COD_INEXISTENTE",
          "fecha_captura": "2026-12-22",
          "fecha_iso_utc": "2026-12-22T00:00:00Z",
          "fecha_nula": null,
          "monto_cero": 0
        }
        """;

        DynamicEvaluationProjectionDto projV1 = _mapper.Map(CreateSnapshot(
            evaluationId: 916, familyId: 49, familyCode: "CERTIFICACION", versionId: 173, versionNumber: 1,
            versionJson: verV1Json, dataJson: dataV1Json, calcJson: "{}"));

        DynamicEvaluationProjectionDto projV2 = _mapper.Map(CreateSnapshot(
            evaluationId: 917, familyId: 49, familyCode: "CERTIFICACION", versionId: 174, versionNumber: 2,
            versionJson: verV2Json, dataJson: "{\"estado_central\":\"ESTADO_1\"}", calcJson: "{}"));

        Dictionary<string, DynamicEvaluationFieldDto> byKeyV1 = projV1.Secciones[0].Campos.ToDictionary(c => c.Clave);
        DynamicEvaluationFieldDto centralV2 = Assert.Single(projV2.Secciones[0].Campos);

        Assert.Empty(projV1.ResumenCalculosPersistidos);

        // Local catalog option & inline option resolve code -> label while preserving persisted code
        Assert.Equal("OPCION_B", byKeyV1["opcion_local_cat"].Valor);
        Assert.Equal("Opción B", byKeyV1["opcion_local_cat"].ValorVisible);
        Assert.Equal("OPCION_B", byKeyV1["opcion_inline"].Valor);
        Assert.Equal("Opción B", byKeyV1["opcion_inline"].ValorVisible);

        // Historical central catalog in v1 is NOT overwritten by label modified in v2
        Assert.Equal("ESTADO_1", byKeyV1["estado_central"].Valor);
        Assert.Equal("Etiqueta Histórica V1", byKeyV1["estado_central"].ValorVisible);
        Assert.Equal(101L, byKeyV1["estado_central"].CatalogoRevisionId);
        Assert.Equal("Etiqueta Modificada V2", centralV2.ValorVisible);
        Assert.Equal(102L, centralV2.CatalogoRevisionId);

        // Unknown code is preserved with controlled indication (never fabricated or substituted)
        Assert.Equal("COD_INEXISTENTE", byKeyV1["codigo_desconocido"].Valor);
        Assert.Equal("Etiqueta no disponible", byKeyV1["codigo_desconocido"].ValorVisible);
        Assert.DoesNotContain("COD_INEXISTENTE", byKeyV1["codigo_desconocido"].ValorVisible ?? string.Empty, StringComparison.Ordinal);

        // Capture dates format as dd/MM/yyyy without timezone/day shift; persisted ISO value remains intact
        Assert.Equal("2026-12-22", byKeyV1["fecha_captura"].Valor);
        Assert.Equal("22/12/2026", byKeyV1["fecha_captura"].ValorVisible);
        Assert.Equal("2026-12-22T00:00:00Z", byKeyV1["fecha_iso_utc"].Valor);
        Assert.Equal("22/12/2026", byKeyV1["fecha_iso_utc"].ValorVisible);

        // Null date stays NULL
        Assert.Equal("NULL", byKeyV1["fecha_nula"].Estado);
        Assert.Null(byKeyV1["fecha_nula"].Valor);
        Assert.Null(byKeyV1["fecha_nula"].ValorVisible);

        // Numeric zero stays 0 with VALUE state
        Assert.Equal("VALUE", byKeyV1["monto_cero"].Estado);
        Assert.Equal(0L, byKeyV1["monto_cero"].Valor);
        Assert.Equal("0", byKeyV1["monto_cero"].ValorVisible);
    }

    [Fact]
    public void Map_CanonicalCatalogFields_ResolvesHistoricalVisibleLabelsWithoutReplacingStoredKeys()
    {
        const string versionJson = """
        {
          "catalogos": [
            { "codigo": "MR_AREA_PRINCIPAL", "nombre": "Áreas institucionales", "revisionId": 51,
              "elementos": [{ "codigo": "SGRH", "etiquetaVisible": "Sub Gerencia de Recursos Humanos" }] },
            { "codigo": "MR_AREA_CONSOLIDADA", "nombre": "Áreas consolidadas", "revisionId": 52,
              "elementos": [{ "codigo": "CUMP", "valor": "Sección de Cumplimiento" }] },
            { "codigo": "MR_TIPO_RIESGO", "nombre": "Tipos de riesgo", "revisionId": 53,
              "elementos": [{ "codigo": "CUMP", "valor": "Cumplimiento" }] },
            { "codigo": "MR_AREA_RESPONSABLE", "nombre": "Áreas responsables", "revisionId": 54,
              "elementos": [{ "codigo": "SGRH", "valor": "Subgerencia de Recursos Humanos" }] },
            { "codigo": "MR_REGIMEN_AFECTADO", "nombre": "Regímenes afectados", "revisionId": 55,
              "elementos": [{ "codigo": "RP", "valor": "Régimen de Riesgos Profesionales" }] }
          ],
          "secciones": [{ "id": "identificacion", "orden": 1, "titulo": "Identificación",
            "campos": [
              { "campoCanonicoId": 3, "clave": "area_principal", "etiqueta": "Área", "tipo": "texto", "orden": 1 },
              { "campoCanonicoId": 4, "clave": "area_consolidada", "etiqueta": "Área Consolidada", "tipo": "selector-catalogo", "orden": 2 },
              { "campoCanonicoId": 5, "clave": "tipo_riesgo", "etiqueta": "Tipo de Riesgo", "tipo": "selector-catalogo", "orden": 3 },
              { "campoCanonicoId": 14, "clave": "responsable_riesgo", "etiqueta": "Responsable", "tipo": "texto", "orden": 4 },
              { "clave": "regimen_afectado", "etiqueta": "Régimen afectado", "tipo": "selector-catalogo", "orden": 5 }
            ]
          }]
        }
        """;

        DynamicEvaluationProjectionDto projection = _mapper.Map(CreateSnapshot(
            evaluationId: 918,
            familyId: 49,
            familyCode: "MATRIZ_RRHH",
            versionId: 175,
            versionNumber: 2,
            versionJson: versionJson,
            dataJson: """{"area_principal":"SGRH","area_consolidada":"CUMP","tipo_riesgo":"CUMP","responsable_riesgo":"SGRH","regimen_afectado":"RP"}""",
            calcJson: "{}"));

        Dictionary<string, DynamicEvaluationFieldDto> fields = projection.Secciones[0].Campos.ToDictionary(campo => campo.Clave);

        Assert.Equal("SGRH", fields["area_principal"].Valor);
        Assert.Equal("Sub Gerencia de Recursos Humanos", fields["area_principal"].ValorVisible);
        Assert.Equal("MR_AREA_PRINCIPAL", fields["area_principal"].CatalogoCodigo);
        Assert.Equal(51L, fields["area_principal"].CatalogoRevisionId);

        Assert.Equal("CUMP", fields["area_consolidada"].Valor);
        Assert.Equal("Sección de Cumplimiento", fields["area_consolidada"].ValorVisible);
        Assert.Equal("CUMP", fields["tipo_riesgo"].Valor);
        Assert.Equal("Cumplimiento", fields["tipo_riesgo"].ValorVisible);

        Assert.Equal("SGRH", fields["responsable_riesgo"].Valor);
        Assert.Equal("Subgerencia de Recursos Humanos", fields["responsable_riesgo"].ValorVisible);
        Assert.Equal("RP", fields["regimen_afectado"].Valor);
        Assert.Equal("Régimen de Riesgos Profesionales", fields["regimen_afectado"].ValorVisible);
        Assert.All(fields.Values, field => Assert.DoesNotContain(field.Valor?.ToString() ?? string.Empty, field.ValorVisible ?? string.Empty, StringComparison.Ordinal));
    }

    [Fact]
    public void Map_UsesOnlyPersistedSectionsAndFieldsForAnyFormShape()
    {
        const string persistedDefinition = """
        {
          "secciones": [
            { "id": "identidad", "orden": 1, "titulo": "Identidad", "campos": [
              { "id": "codigo", "clave": "codigo_riesgo", "campoCanonicoId": 2, "etiqueta": "Código de riesgo", "tipo": "texto", "orden": 1 },
              { "id": "factor", "clave": "factor_local", "etiqueta": "Factor local", "tipo": "numero", "orden": 2 }
            ] },
            { "id": "respuesta", "orden": 2, "titulo": "Respuesta", "campos": [
              { "id": "nota", "clave": "nota", "etiqueta": "Nota", "tipo": "texto", "orden": 1 }
            ] }
          ]
        }
        """;
        DynamicEvaluationSnapshot snapshot = CreateSnapshot(
            evaluationId: 824, familyId: 99, familyCode: "FAM_CUSTOM_CODE", versionId: 65, versionNumber: 7,
            versionJson: persistedDefinition,
            dataJson: "{\"codigo_riesgo\":\"R-7\",\"factor_local\":0,\"nota\":\"\"}",
            tieneProyeccionInstitucional: false);

        DynamicEvaluationProjectionDto projection = _mapper.Map(snapshot);

        Assert.Equal(2, projection.TotalSecciones);
        Assert.Equal(3, projection.TotalCampos);
        Assert.Equal(["Identidad", "Respuesta"], projection.Secciones.Select(section => section.Titulo));
        Assert.Equal(["codigo_riesgo", "factor_local", "nota"],
            projection.Secciones.SelectMany(section => section.Campos).Select(field => field.Clave));
        Assert.Equal(2L, projection.Secciones[0].Campos[0].CampoCanonicoId);
    }

    [Fact]
    public void ApplyCanonicalFields_EnrichesOnlyFieldsDeclaredByThePersistedDynamicForm()
    {
        const string persistedDefinition = """
        {
          "secciones": [{ "id": "operacion", "orden": 4, "titulo": "Operación", "campos": [
            { "id": "risk-code", "clave": "codigo", "campoCanonicoId": 2, "etiqueta": "Código de riesgo", "tipo": "texto", "orden": 1 },
            { "id": "plan-description", "clave": "plan", "campoCanonicoId": 40, "etiqueta": "Plan", "tipo": "texto", "orden": 2 },
            { "id": "custom-note", "clave": "nota_local", "etiqueta": "Nota local", "tipo": "texto", "orden": 3 }
          ] }]
        }
        """;
        DynamicEvaluationProjectionDto original = _mapper.Map(CreateSnapshot(
            evaluationId: 825,
            familyId: 100,
            familyCode: "FAM_OPERATIVA",
            versionId: 66,
            versionNumber: 1,
            versionJson: persistedDefinition,
            dataJson: "{\"nota_local\":\"capturada\"}"));

        DynamicEvaluationProjectionDto enriched = _mapper.ApplyCanonicalFields(original,
            new Dictionary<long, DynamicCanonicalFieldValue>
            {
                [2] = new("ROT-TEST-1", "VALUE", "SYSTEM"),
                [40] = new(new[] { new InstitutionalPlanProjectionValueDto(1, "Plan persistido", "VALUE") }, "VALUE", "MITIGATION_PLAN"),
                [999] = new("No declarado", "VALUE", "SYSTEM")
            });

        Assert.Equal(original.TotalSecciones, enriched.TotalSecciones);
        Assert.Equal(original.TotalCampos, enriched.TotalCampos);
        Assert.Equal(original.Secciones.SelectMany(section => section.Campos).Select(field => field.Clave),
            enriched.Secciones.SelectMany(section => section.Campos).Select(field => field.Clave));
        Assert.Equal("ROT-TEST-1", enriched.Secciones[0].Campos[0].Valor);
        Assert.Equal("Plan persistido", Assert.IsType<InstitutionalPlanProjectionValueDto[]>(enriched.Secciones[0].Campos[1].Valor)[0].Value);
        Assert.Equal("capturada", enriched.Secciones[0].Campos[2].Valor);
    }

    [Fact]
    public void OperationalEnrichmentPreservesHistoricalInputAndCalculatedZero()
    {
        const string definition = """
        {
          "catalogos":[{"codigo":"ESC","revisionId":12,"elementos":[{"codigo":"A","etiqueta":"Alta histórica"}]}],
          "secciones":[{"id":"s","titulo":"Controles","orden":1,"campos":[
            {"id":"a","clave":"esc","tipo":"select","codigoCatalogo":"ESC","campoCanonicoId":21,"etiqueta":"Escala","orden":1},
            {"id":"b","clave":"total","tipo":"formula","campoCanonicoId":33,"etiqueta":"Total","orden":2},
            {"id":"c","clave":"estado","tipo":"select","campoCanonicoId":71,"etiqueta":"Estado","orden":3}
          ]}]
        }
        """;
        var original = _mapper.Map(CreateSnapshot(825, 100, "FAM", 66, 2, definition,
            """{"esc":"A"}""", calcJson: """{"total":0}"""));
        var fields = _mapper.ApplyCanonicalFields(original, new Dictionary<long, DynamicCanonicalFieldValue>
        {
            [21] = new("Inexistente", "ABSENT_CONTROL_PROJECTED", "CONTROLS"),
            [33] = new(null, "PENDING", "DERIVED_AGGREGATE"),
            [71] = new("Pendiente de monitoreo", "OPERATIONAL_PENDING", "MONITORING")
        }).Secciones[0].Campos;
        Assert.Equal("Alta histórica", fields[0].ValorVisible);
        Assert.Equal("A", fields[0].Valor);
        Assert.Equal("VALUE", fields[1].Estado);
        Assert.Equal(0m, Convert.ToDecimal(fields[1].Valor, System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal("Pendiente de monitoreo", fields[2].ValorVisible);
        Assert.True(fields[2].SoloLectura);
    }

    [Fact]
    public void OperationalEnrichmentDoesNotReplacePendingCalculatedValue()
    {
        const string definition = """
        {"secciones":[{"id":"risk","titulo":"Risk","orden":1,"campos":[
          {"id":"inherent-level","clave":"nivel_dinamico","campoCanonicoId":13,"etiqueta":"Nivel de riesgo inherente","tipo":"formula","formula":"valor_dinamico","orden":1},
          {"id":"value","clave":"valor_dinamico","etiqueta":"Valor dinámico","tipo":"formula","formula":"entrada","orden":2},
          {"id":"entry","clave":"entrada","etiqueta":"Entrada","tipo":"numero","orden":3}
        ]}]}
        """;
        DynamicEvaluationProjectionDto original = _mapper.Map(CreateSnapshot(
            826, 100, "FAM", 67, 3, definition, "{\"entrada\":3}", calcJson: "{}"));

        DynamicEvaluationProjectionDto enriched = _mapper.ApplyCanonicalFields(original,
            new Dictionary<long, DynamicCanonicalFieldValue>
            {
                [13] = new("Valor operativo ajeno al resultado versionado", "VALUE", "OPERATIONAL")
            });

        DynamicEvaluationFieldDto level = enriched.Secciones.SelectMany(section => section.Campos)
            .Single(field => field.Clave == "nivel_dinamico");
        Assert.Equal("PENDING", level.Estado);
        Assert.Null(level.Valor);
    }

    [Fact]
    public void OperationalEnrichmentUsesCanonicalIdentityAndPreservesTheVersionFieldKeyAndCapturedInputs()
    {
        const string definition = """
        {"secciones":[{"id":"monitoreo_v2","titulo":"Monitoreo versión 2","orden":1,"campos":[
          {"id":"estado_v2","clave":"estado_riesgo_version_dos","campoCanonicoId":71,"etiqueta":"Estado visible de esta versión","tipo":"selector-catalogo","orden":1},
          {"id":"area_v2","clave":"area_version_dos","campoCanonicoId":3,"etiqueta":"Área visible","tipo":"texto","orden":2}
        ]}]}
        """;
        DynamicEvaluationProjectionDto original = _mapper.Map(CreateSnapshot(
            827, 101, "FAM", 68, 3, definition, "{\"estado_riesgo_version_dos\":\"ANTERIOR\",\"area_version_dos\":\"Afiliación\"}"));

        DynamicEvaluationProjectionDto enriched = _mapper.ApplyCanonicalFields(original,
            new Dictionary<long, DynamicCanonicalFieldValue>
            {
                [71] = new("MITIGADO", "VALUE", "MONITORING"),
                [3] = new("Otra área", "VALUE", "RISK_MASTER")
            });

        DynamicEvaluationFieldDto monitoringField = enriched.Secciones.SelectMany(section => section.Campos)
            .Single(field => field.CampoCanonicoId == 71);
        DynamicEvaluationFieldDto capturedField = enriched.Secciones.SelectMany(section => section.Campos)
            .Single(field => field.CampoCanonicoId == 3);
        Assert.Equal("estado_riesgo_version_dos", monitoringField.Clave);
        Assert.Equal("Estado visible de esta versión", monitoringField.Etiqueta);
        Assert.Equal("MITIGADO", monitoringField.Valor);
        Assert.Equal("MONITORING", monitoringField.Origen);
        Assert.Equal("Afiliación", capturedField.Valor);
    }

    [Fact]
    public async Task Service_FailsClosedOnCorruptHashCorruptJsonAndMissingEvaluation_AndControllerEnforcesModulo10()
    {
        (string verJson, string dataJson) = BuildDynamicForm(10, "FAM_ERR");
        DynamicEvaluationSnapshot badHashSnapshot = CreateSnapshot(
            evaluationId: 401, familyId: 1, familyCode: "FAM_ERR", versionId: 11, versionNumber: 1,
            versionJson: verJson, dataJson: dataJson, overrideHash: "deadbeef00000000");

        var repo = new StubDynamicRepo(new Dictionary<long, DynamicEvaluationSnapshot>
        {
            [401] = badHashSnapshot,
            [402] = CreateSnapshot(
                402, 1, "FAM_ERR", 12, 1, "{corrupt json", dataJson,
                overrideHash: DynamicEvaluationProjectionMapper.ComputeCanonicalSha256("{corrupt json")),
            [403] = CreateSnapshot(403, 1, "FAM_ERR", 13, 1, verJson, dataJson, overrideHash: string.Empty)
        });
        var service = new DynamicEvaluationProjectionService(repo, _mapper, NullLogger<DynamicEvaluationProjectionService>.Instance);

        ServiceResult<DynamicEvaluationProjectionDto> hashRes = await service.GetAsync(401, 1, CancellationToken.None);
        Assert.False(hashRes.Success);
        Assert.Equal(409, hashRes.StatusCode);
        Assert.Contains("VER_HASH", hashRes.Message, StringComparison.OrdinalIgnoreCase);

        ServiceResult<DynamicEvaluationProjectionDto> missingHashRes = await service.GetAsync(403, 1, CancellationToken.None);
        Assert.False(missingHashRes.Success);
        Assert.Equal(409, missingHashRes.StatusCode);
        Assert.Contains("VER_HASH", missingHashRes.Message, StringComparison.OrdinalIgnoreCase);

        ServiceResult<DynamicEvaluationProjectionDto> jsonRes = await service.GetAsync(402, 1, CancellationToken.None);
        Assert.False(jsonRes.Success);
        Assert.Equal(409, jsonRes.StatusCode);

        ServiceResult<DynamicEvaluationProjectionDto> notFoundRes = await service.GetAsync(99999, 1, CancellationToken.None);
        Assert.False(notFoundRes.Success);
        Assert.Equal(404, notFoundRes.StatusCode);

        // Verify authorization attributes on controller
        Type controllerType = typeof(InstitutionalProjectionController);
        Assert.NotNull(controllerType.GetCustomAttribute<AuthorizeAttribute>());
        ModuloAuthorizeAttribute? modAttr = controllerType.GetCustomAttribute<ModuloAuthorizeAttribute>();
        Assert.NotNull(modAttr);

        var controller = new InstitutionalProjectionController(service)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "9001")], "Test"))
                }
            }
        };
        ObjectResult conflictAction = Assert.IsType<ObjectResult>(await controller.GetDynamic(401, CancellationToken.None));
        Assert.Equal(409, conflictAction.StatusCode);
    }

    [Fact]
    public async Task Service_ReturnsExplicitConflictWhenHistoricalAncestorCannotBeResolved()
    {
        var service = new DynamicEvaluationProjectionService(
            new IntegrityFailureDynamicRepo(),
            _mapper,
            NullLogger<DynamicEvaluationProjectionService>.Instance);

        ServiceResult<DynamicEvaluationProjectionDto> one = await service.GetAsync(701, 1, CancellationToken.None);
        Assert.False(one.Success);
        Assert.Equal(409, one.StatusCode);
        Assert.Contains("relaciones históricas incompletas", one.Message, StringComparison.OrdinalIgnoreCase);

        ServiceResult<IReadOnlyDictionary<long, DynamicEvaluationProjectionDto>> many =
            await service.GetManyAsync([701], 1, CancellationToken.None);
        Assert.False(many.Success);
        Assert.Equal(409, many.StatusCode);
        Assert.Contains("relaciones históricas incompletas", many.Message, StringComparison.OrdinalIgnoreCase);
    }

    private static (string VerJson, string DataJson) BuildDynamicForm(int fieldCount, string familyCode)
    {
        var campos = Enumerable.Range(1, fieldCount)
            .Select(i => new
            {
                id = $"cmp_{i}",
                clave = $"campo_{i}",
                etiqueta = $"Campo {i} ({familyCode})",
                tipo = "texto",
                orden = i,
                requerido = i == 1
            })
            .ToArray();
        string verJson = JsonSerializer.Serialize(new
        {
            secciones = new[]
            {
                new { id = "sec_1", orden = 1, titulo = $"Sección única {familyCode}", campos }
            }
        });
        var data = Enumerable.Range(1, fieldCount)
            .ToDictionary(i => $"campo_{i}", i => (object)$"valor_{familyCode}_{i}");
        return (verJson, JsonSerializer.Serialize(data));
    }

    private static DynamicEvaluationSnapshot CreateSnapshot(
        long evaluationId,
        long familyId,
        string familyCode,
        long versionId,
        int versionNumber,
        string versionJson,
        string dataJson,
        string? calcJson = null,
        bool tieneProyeccionInstitucional = false,
        string? overrideHash = null)
    {
        string hash = overrideHash ?? DynamicEvaluationProjectionMapper.ComputeCanonicalSha256(versionJson);
        return new DynamicEvaluationSnapshot(
            EvaluationId: evaluationId,
            RiskId: 500 + evaluationId,
            RiskCode: $"R-{evaluationId}",
            RiskName: $"Riesgo {evaluationId}",
            RiskDescription: "Descripción de prueba",
            FamilyId: familyId,
            FamilyCode: familyCode,
            FamilyName: $"Familia {familyCode}",
            FamilyActive: true,
            FamilyArchived: false,
            VersionId: versionId,
            VersionCode: $"{familyCode}_V{versionNumber}",
            VersionNumber: versionNumber,
            VersionState: "PUBLISHED",
            VersionHash: hash,
            VersionCurrent: true,
            VersionJson: versionJson,
            RegistradorId: 9001,
            RegistradorNombre: "UAT Local XE",
            RegistradorEmail: "uat.p06@xe.local",
            Estado: "APROBADA",
            FechaRegistro: new DateTime(2026, 12, 17, 10, 0, 0),
            VersionRow: 1,
            EvaluationDataJson: dataJson,
            EvaluationCalcJson: calcJson,
            ControlesCount: 0,
            PlanesCount: 0,
            TieneProyeccionInstitucional: tieneProyeccionInstitucional,
            QueryCount: 3);
    }

    [Fact]
    public async Task DynamicProjectionService_ReconstructsMissingCalculationsForExistingEvaluation_WithoutOverwritingPersistedHistoricalValues()
    {
        const string arbitraryDynamicVersion = """
        {
          "codigoFormulario": "FORM_DINAMICO_ARBITRARIO",
          "nombreFormulario": "Formulario Dinámico Arbitrario",
          "secciones": [{
            "clave": "bloque_unico",
            "titulo": "Datos y Fórmulas",
            "orden": 1,
            "campos": [
              {"clave":"entrada_a","etiqueta":"Entrada A","tipo":"numero","orden":1},
              {"clave":"entrada_b","etiqueta":"Entrada B","tipo":"numero","orden":2},
              {"clave":"suma_dinamica","etiqueta":"Suma Dinámica","tipo":"formula","formula":"entrada_a + entrada_b","orden":3},
              {"clave":"doble_dinamico","etiqueta":"Doble en Cascada","tipo":"formula","formula":"suma_dinamica * 2","orden":4},
              {"clave":"diferencia_cero","etiqueta":"Diferencia Cero","tipo":"formula","formula":"entrada_a - entrada_a","orden":5}
            ]
          }],
          "catalogos": []
        }
        """;

        DynamicEvaluationSnapshot existingWithoutCalc = CreateSnapshot(
            evaluationId: 701,
            familyId: 70,
            familyCode: "FAM_DIN",
            versionId: 7001,
            versionNumber: 1,
            versionJson: arbitraryDynamicVersion,
            dataJson: """{"entrada_a":4,"entrada_b":6}""",
            calcJson: "{}");
        DynamicEvaluationSnapshot historicalWithPersistedValue = CreateSnapshot(
            evaluationId: 702,
            familyId: 70,
            familyCode: "FAM_DIN",
            versionId: 7001,
            versionNumber: 1,
            versionJson: arbitraryDynamicVersion,
            dataJson: """{"entrada_a":4,"entrada_b":6}""",
            calcJson: """{"suma_dinamica":99}""");

        var service = new DynamicEvaluationProjectionService(
            new StubDynamicRepo(new Dictionary<long, DynamicEvaluationSnapshot>
            {
                [701] = existingWithoutCalc,
                [702] = historicalWithPersistedValue
            }),
            new DynamicEvaluationProjectionMapper(),
            NullLogger<DynamicEvaluationProjectionService>.Instance);

        ServiceResult<DynamicEvaluationProjectionDto> recovered =
            await service.GetAsync(701, 1, CancellationToken.None);
        Assert.True(recovered.Success, recovered.Message);
        IReadOnlyList<DynamicEvaluationFieldDto> campos701 = recovered.Data!.Secciones[0].Campos;
        Assert.Equal("VALUE", campos701.Single(c => c.Clave == "suma_dinamica").Estado);
        Assert.Equal(10d, Convert.ToDouble(campos701.Single(c => c.Clave == "suma_dinamica").Valor, System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(20d, Convert.ToDouble(campos701.Single(c => c.Clave == "doble_dinamico").Valor, System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(0d, Convert.ToDouble(campos701.Single(c => c.Clave == "diferencia_cero").Valor, System.Globalization.CultureInfo.InvariantCulture));

        // Historical persisted value (99) MUST NOT be overwritten; only missing formulas are reconstructed
        ServiceResult<DynamicEvaluationProjectionDto> historical =
            await service.GetAsync(702, 1, CancellationToken.None);
        Assert.True(historical.Success, historical.Message);
        IReadOnlyList<DynamicEvaluationFieldDto> campos702 = historical.Data!.Secciones[0].Campos;
        Assert.Equal(99d, Convert.ToDouble(campos702.Single(c => c.Clave == "suma_dinamica").Valor, System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(20d, Convert.ToDouble(campos702.Single(c => c.Clave == "doble_dinamico").Valor, System.Globalization.CultureInfo.InvariantCulture));
    }

    private sealed class StubDynamicRepo(Dictionary<long, DynamicEvaluationSnapshot> data)
        : IDynamicEvaluationProjectionReadRepository
    {
        public Task<DynamicEvaluationSnapshot?> ReadAsync(long evaluationId, long userId, CancellationToken cancellationToken) =>
            Task.FromResult(data.GetValueOrDefault(evaluationId));

        public Task<IReadOnlyDictionary<long, DynamicEvaluationSnapshot>> ReadManyAsync(
            IReadOnlyCollection<long> evaluationIds, long userId, CancellationToken cancellationToken)
        {
            IReadOnlyDictionary<long, DynamicEvaluationSnapshot> result = evaluationIds
                .Where(data.ContainsKey)
                .ToDictionary(id => id, id => data[id]);
            return Task.FromResult(result);
        }
    }

    private sealed class IntegrityFailureDynamicRepo : IDynamicEvaluationProjectionReadRepository
    {
        public Task<DynamicEvaluationSnapshot?> ReadAsync(long evaluationId, long userId, CancellationToken cancellationToken) =>
            throw new DynamicEvaluationProjectionIntegrityException("La versión histórica no existe.");

        public Task<IReadOnlyDictionary<long, DynamicEvaluationSnapshot>> ReadManyAsync(
            IReadOnlyCollection<long> evaluationIds, long userId, CancellationToken cancellationToken) =>
            throw new DynamicEvaluationProjectionIntegrityException("La versión histórica no existe.");
    }
}
