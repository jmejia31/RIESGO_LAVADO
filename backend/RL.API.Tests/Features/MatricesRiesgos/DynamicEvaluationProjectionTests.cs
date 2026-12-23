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
        Assert.False(dto.EsContratoInstitucional82);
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

        Assert.False(projV1.EsContratoInstitucional82);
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
    public void Map_Institutional82FieldsWithProjection_FlagsEsContratoInstitucional82True()
    {
        string verJson = BuildAccreditedInstitutionalFormJson();
        const string dataJson = "{\"area_principal\":\"Cumplimiento\",\"tipo_riesgo\":\"Operativo\",\"frecuencia_inherente\":2,\"impacto_inherente\":2,\"dueno_riesgo\":\"UGR\",\"respuesta_riesgo\":\"Aceptar\"}";
        DynamicEvaluationSnapshot snapshot = CreateSnapshot(
            evaluationId: 820, familyId: 3, familyCode: "MATRIZ_RIESGOS_LAFT", versionId: 61, versionNumber: 1,
            versionJson: verJson, dataJson: dataJson, tieneProyeccionInstitucional: true);

        DynamicEvaluationProjectionDto dto = _mapper.Map(snapshot);
        Assert.True(dto.EsContratoInstitucional82);
    }

    [Fact]
    public void Map_ContractSelection_RejectsGenericOrPartialFormsAndAcceptsInstitutionalDraftByExactVersionMetadata()
    {
        // 1. Generic 82-field form even with institutional family name and projection row -> MUST NOT be institutional 82
        (string generic82VerJson, string generic82DataJson) = BuildDynamicForm(82, "MATRIZ_RIESGOS_LAFT");
        DynamicEvaluationProjectionDto generic82 = _mapper.Map(CreateSnapshot(
            evaluationId: 821, familyId: 1, familyCode: "MATRIZ_RIESGOS_LAFT", versionId: 62, versionNumber: 1,
            versionJson: generic82VerJson, dataJson: generic82DataJson, tieneProyeccionInstitucional: true));
        Assert.False(generic82.EsContratoInstitucional82);
        Assert.Equal(82, generic82.TotalCampos);

        // 2. Partial custom form reusing only 2 canonical keys -> MUST NOT be institutional 82
        const string partialVerJson = """
        {
          "secciones": [{
            "id": "s1", "orden": 1, "titulo": "Parcial",
            "campos": [
              { "id": "c1", "clave": "area_principal", "etiqueta": "Área", "tipo": "texto", "orden": 1 },
              { "id": "c2", "clave": "dueno_riesgo", "etiqueta": "Responsable", "tipo": "texto", "orden": 2 }
            ]
          }]
        }
        """;
        DynamicEvaluationProjectionDto partial = _mapper.Map(CreateSnapshot(
            evaluationId: 822, familyId: 2, familyCode: "PARCIAL", versionId: 63, versionNumber: 1,
            versionJson: partialVerJson, dataJson: "{\"area_principal\":\"UGR\",\"dueno_riesgo\":\"Ana\"}",
            tieneProyeccionInstitucional: true));
        Assert.False(partial.EsContratoInstitucional82);
        Assert.Equal(2, partial.TotalCampos);

        // 3. Authentic institutional draft without RL_MR_PROYECCIONES_EVALUACION row -> MUST be institutional 82
        DynamicEvaluationProjectionDto institutionalDraft = _mapper.Map(CreateSnapshot(
            evaluationId: 823, familyId: 99, familyCode: "FAM_CUSTOM_CODE", versionId: 64, versionNumber: 1,
            versionJson: BuildAccreditedInstitutionalFormJson(),
            dataJson: "{\"area_principal\":\"Cumplimiento\"}",
            tieneProyeccionInstitucional: false));
        Assert.True(institutionalDraft.EsContratoInstitucional82);
    }

    private static string BuildAccreditedInstitutionalFormJson() => """
        {
          "secciones": [{
            "id": "bloque_1", "orden": 1, "titulo": "1. Identificación y Riesgo Inherente",
            "campos": [
              { "id": "c_area", "clave": "area_principal", "etiqueta": "Área", "tipo": "texto", "orden": 1 },
              { "id": "c_tipo", "clave": "tipo_riesgo", "etiqueta": "Tipo de riesgo", "tipo": "texto", "orden": 2 },
              { "id": "c_frec", "clave": "frecuencia_inherente", "etiqueta": "Frecuencia inherente", "tipo": "numero", "orden": 3 },
              { "id": "c_imp", "clave": "impacto_inherente", "etiqueta": "Impacto inherente", "tipo": "numero", "orden": 4 },
              { "id": "c_dueno", "clave": "dueno_riesgo", "etiqueta": "Dueño del riesgo", "tipo": "texto", "orden": 5 },
              { "id": "c_resp", "clave": "respuesta_riesgo", "etiqueta": "Respuesta al riesgo", "tipo": "texto", "orden": 6 }
            ]
          }]
        }
        """;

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

        var controller = new InstitutionalProjectionController(null!, service)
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
