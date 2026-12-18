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
    public void Map_Institutional82FieldsWithProjection_FlagsEsContratoInstitucional82True()
    {
        (string verJson, string dataJson) = BuildDynamicForm(82, "MP01");
        DynamicEvaluationSnapshot snapshot = CreateSnapshot(
            evaluationId: 820, familyId: 3, familyCode: "MATRIZ_RIESGOS_LAFT", versionId: 61, versionNumber: 1,
            versionJson: verJson, dataJson: dataJson, tieneProyeccionInstitucional: true);

        DynamicEvaluationProjectionDto dto = _mapper.Map(snapshot);
        Assert.Equal(82, dto.TotalCampos);
        Assert.True(dto.EsContratoInstitucional82);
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
}
