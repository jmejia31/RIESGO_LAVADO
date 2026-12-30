using System.Text.Json;
using RL.API.Features.Auditoria.Persistence;
using RL.API.Features.MatricesRiesgos.Application;
using RL.API.Features.MatricesRiesgos.Contracts;
using RL.API.Features.MatricesRiesgos.Domain;
using RL.API.Features.MatricesRiesgos.Persistence;
using RL.API.Shared.Results;
using RL.API.Tests.Support;
using Xunit;

namespace RL.API.Tests.Features.MatricesRiesgos;

public sealed class DynamicEvaluationWithoutCalculationTests
{
    private const string PruebaV1TwoSectionsEightFieldsJson = """
    {
      "codigoFormulario": "PRUEBA",
      "nombreFormulario": "Prueba",
      "secciones": [
        {
          "clave": "identificacion",
          "titulo": "Identificación del riesgo",
          "orden": 1,
          "columnasPorFila": 2,
          "campos": [
            { "clave": "area_principal", "etiqueta": "Área", "tipo": "texto", "obligatorio": true, "soloLectura": false },
            { "clave": "dueno_riesgo", "etiqueta": "Responsable o dueño del riesgo", "tipo": "texto", "obligatorio": true, "soloLectura": false }
          ]
        },
        {
          "clave": "datos_prueba",
          "titulo": "Datos adicionales de prueba",
          "orden": 2,
          "columnasPorFila": 2,
          "campos": [
            { "clave": "nombre", "etiqueta": "Nombre", "tipo": "texto", "obligatorio": true, "soloLectura": false },
            { "clave": "apellido", "etiqueta": "Apellido", "tipo": "numero", "obligatorio": true, "soloLectura": false },
            { "clave": "fecha", "etiqueta": "Fecha", "tipo": "fecha", "obligatorio": true, "soloLectura": false },
            { "clave": "ubicacion", "etiqueta": "Ubicación", "tipo": "texto", "obligatorio": false, "soloLectura": false },
            { "clave": "informacion", "etiqueta": "Información", "tipo": "texto-largo", "obligatorio": false, "soloLectura": false },
            { "clave": "celular", "etiqueta": "Celular", "tipo": "texto", "obligatorio": false, "soloLectura": false }
          ]
        }
      ],
      "catalogos": []
    }
    """;

    private const string InstitutionalLegacyFormJson = """
    {
      "codigoFormulario": "MATRIZ_LEGACY",
      "secciones": [
        {
          "clave": "bloque_1",
          "titulo": "Identificación",
          "orden": 1,
          "campos": [
            { "clave": "frecuencia_inherente", "etiqueta": "Frecuencia inherente", "tipo": "numero", "obligatorio": true, "soloLectura": false },
            { "clave": "impacto_inherente", "etiqueta": "Impacto inherente", "tipo": "numero", "obligatorio": true, "soloLectura": false },
            { "clave": "frecuencia_residual", "etiqueta": "Frecuencia residual", "tipo": "numero", "obligatorio": true, "soloLectura": false },
            { "clave": "impacto_residual", "etiqueta": "Impacto residual", "tipo": "numero", "obligatorio": true, "soloLectura": false }
          ]
        }
      ]
    }
    """;

    private const string InlineFormulaFormJson = """
    {
      "codigoFormulario": "FORM_INLINE",
      "secciones": [
        {
          "clave": "datos",
          "titulo": "Datos",
          "orden": 1,
          "campos": [
            { "clave": "base", "etiqueta": "Base", "tipo": "numero", "obligatorio": true, "soloLectura": false },
            { "clave": "doble", "etiqueta": "Doble", "tipo": "formula", "formula": "base * 2", "obligatorio": false, "soloLectura": true }
          ]
        }
      ]
    }
    """;

    [Fact]
    public void Classifier_IdentifiesExplicitContractsWithoutInferringFromFamilyOrSectionNames()
    {
        Assert.Equal(
            EvaluationCalculationMode.SinCalculo,
            EvaluationCalculationContractClassifier.Classify(PruebaV1TwoSectionsEightFieldsJson, false).Mode);

        Assert.Equal(
            EvaluationCalculationMode.InstitucionalLegacy,
            EvaluationCalculationContractClassifier.Classify(InstitutionalLegacyFormJson, false).Mode);

        Assert.Equal(
            EvaluationCalculationMode.InlineDsl,
            EvaluationCalculationContractClassifier.Classify(InlineFormulaFormJson, false).Mode);

        Assert.Equal(
            EvaluationCalculationMode.Gobernado,
            EvaluationCalculationContractClassifier.Classify(PruebaV1TwoSectionsEightFieldsJson, true).Mode);

        const string centralFormulaWithoutLegacyRule = """
        {"secciones":[{"clave":"calculo","campos":[{"clave":"resultado","tipo":"formula","formulaModo":"central","formulaCodigo":"F01","formulaVersionId":12}]}]}
        """;
        Assert.Equal(
            EvaluationCalculationMode.Gobernado,
            EvaluationCalculationContractClassifier.Classify(centralFormulaWithoutLegacyRule, hasGovernedBindings: true).Mode);
        Assert.Equal(
            EvaluationCalculationMode.Inconsistente,
            EvaluationCalculationContractClassifier.Classify(centralFormulaWithoutLegacyRule, hasGovernedBindings: false).Mode);

        string brokenFormulaField = """{"secciones":[{"clave":"s1","campos":[{"clave":"calc","tipo":"formula"}]}]}""";
        Assert.Equal(
            EvaluationCalculationMode.Inconsistente,
            EvaluationCalculationContractClassifier.Classify(brokenFormulaField, false).Mode);

        string incompleteRule = """{"reglaCalculo":{"codigo":"CALC_MATRIZ_RIESGO_V1"},"secciones":[]}""";
        Assert.Equal(
            EvaluationCalculationMode.Inconsistente,
            EvaluationCalculationContractClassifier.Classify(incompleteRule, false).Mode);
    }

    [Fact]
    public async Task GuardarYActualizarBorrador_PruebaV1SinCalculo_SucceedsWithoutFrecuenciaOrImpacto()
    {
        (MatricesRiesgosAppService app, Dictionary<long, EvaluacionRiesgoDto> store) =
            CreateAppService(PruebaV1TwoSectionsEightFieldsJson, verId: 401);

        var answers = new
        {
            area_principal = "Cumplimiento",
            dueno_riesgo = "Gerencia de Cumplimiento",
            nombre = "Carlos",
            apellido = 0,
            fecha = "2026-12-17",
            ubicacion = "Tegucigalpa",
            informacion = "Detalle de prueba sin cálculos",
            celular = "99887766"
        };

        var createDto = new EvaluacionRiesgoDto
        {
            EvaRiesgoId = 10,
            EvaVersionId = 401,
            EvaEstado = "BORRADOR",
            EvaDataJson = JsonSerializer.Serialize(answers),
            EvaDataCalcJson = "{}",
            EvaVersionRow = 1,
            EvaActivo = true
        };

        ServiceResult<long> draftResult = await app.GuardarBorradorEvaluacionAsync(createDto, usuarioId: 7, ip: "127.0.0.1");

        Assert.True(draftResult.Success, draftResult.Message);
        Assert.True(draftResult.Data > 0);
        Assert.Equal("{}", createDto.EvaDataCalcJson);
        Assert.Null(createDto.EvaVri);
        Assert.Null(createDto.EvaEtp);
        Assert.Null(createDto.EvaVrr);

        EvaluacionRiesgoDto reopened = store[draftResult.Data];
        Assert.Equal(401, reopened.EvaVersionId);

        var updatedAnswers = new
        {
            area_principal = "Cumplimiento",
            dueno_riesgo = "Gerencia de Cumplimiento",
            nombre = "Carlos Editado",
            apellido = 42,
            fecha = "2026-12-17",
            ubicacion = "San Pedro Sula",
            informacion = "Editado en borrador",
            celular = "99001122"
        };

        var updateDto = new EvaluacionRiesgoDto
        {
            EvaId = reopened.EvaId,
            EvaRiesgoId = reopened.EvaRiesgoId,
            EvaVersionId = reopened.EvaVersionId,
            EvaEstado = "BORRADOR",
            EvaDataJson = JsonSerializer.Serialize(updatedAnswers),
            EvaDataCalcJson = "{}",
            EvaVersionRow = reopened.EvaVersionRow,
            EvaActivo = true
        };

        ServiceResult updateResult = await app.ActualizarBorradorEvaluacionAsync(updateDto, usuarioId: 7, ip: "127.0.0.1");
        Assert.True(updateResult.Success, updateResult.Message);
        Assert.Equal("{}", updateDto.EvaDataCalcJson);
        Assert.Null(updateDto.EvaVri);
        Assert.Null(updateDto.EvaVrr);

        ServiceResult<CalculoPreviewEvaluacionDto> preview = await app.PrevisualizarCalculoEvaluacionAsync(updateDto);
        Assert.True(preview.Success, preview.Message);
        Assert.NotNull(preview.Data);
        Assert.True(preview.Data!.Listo);
        Assert.Equal("{}", preview.Data.EvaDataCalcJson);
        Assert.Null(preview.Data.EvaVri);
    }

    [Fact]
    public async Task CrearEvaluacion_InstitucionalLegacy_StillEnforcesFrecuenciaAndImpactoRange1To5()
    {
        (MatricesRiesgosAppService app, _) = CreateAppService(InstitutionalLegacyFormJson, verId: 402);

        var dto = new EvaluacionRiesgoDto
        {
            EvaRiesgoId = 10,
            EvaVersionId = 402,
            EvaEstado = "BORRADOR",
            EvaDataJson = JsonSerializer.Serialize(new
            {
                frecuencia_inherente = 0,
                impacto_inherente = 0,
                frecuencia_residual = 1,
                impacto_residual = 1
            }),
            EvaDataCalcJson = "{}",
            EvaVersionRow = 1,
            EvaActivo = true
        };

        ServiceResult<long> result = await app.CrearEvaluacionAsync(dto, usuarioId: 7, ip: "127.0.0.1");

        Assert.False(result.Success);
        Assert.Equal(400, result.StatusCode);
        Assert.Contains("Frecuencia y el Impacto inherente", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CrearEvaluacion_FormularioConInherentesSinCamposResidualesNiFormulas_GuardaCorrectamenteSinExigirResidual()
    {
        const string mr01SinResidualesJson = """
        {
          "codigoFormulario": "MR01",
          "nombreFormulario": "Matriz de Identificación de Riesgos Operativos",
          "secciones": [
            {
              "clave": "seccion_1",
              "titulo": "Identificación y evaluación del riesgo inherente",
              "orden": 1,
              "columnasPorFila": 2,
              "campos": [
                { "clave": "area_principal", "etiqueta": "Área", "tipo": "texto", "obligatorio": true, "soloLectura": false },
                { "clave": "tipo_riesgo", "etiqueta": "Tipo de Riesgo", "tipo": "selector-catalogo", "obligatorio": true, "soloLectura": false, "codigoCatalogo": "MR_TIPO_RIESGO" },
                { "clave": "frecuencia_inherente", "etiqueta": "Frecuencia", "tipo": "selector-catalogo", "obligatorio": true, "soloLectura": false, "codigoCatalogo": "MR_FRECUENCIA_1_5" },
                { "clave": "impacto_inherente", "etiqueta": "Impacto", "tipo": "selector-catalogo", "obligatorio": true, "soloLectura": false, "codigoCatalogo": "MR_IMPACTO_1_5" },
                { "clave": "dueno_riesgo", "etiqueta": "Responsable o dueño del riesgo", "tipo": "texto", "obligatorio": true, "soloLectura": false }
              ]
            }
          ],
          "catalogos": [
            { "codigo": "MR_TIPO_RIESGO", "elementos": [{ "codigo": "OP", "valor": "Operativo" }] },
            { "codigo": "MR_FRECUENCIA_1_5", "elementos": [{ "codigo": "1", "valor": "1" }, { "codigo": "2", "valor": "2" }, { "codigo": "3", "valor": "3" }, { "codigo": "4", "valor": "4" }, { "codigo": "5", "valor": "5" }] },
            { "codigo": "MR_IMPACTO_1_5", "elementos": [{ "codigo": "1", "valor": "1" }, { "codigo": "2", "valor": "2" }, { "codigo": "3", "valor": "3" }, { "codigo": "4", "valor": "4" }, { "codigo": "5", "valor": "5" }] }
          ],
          "reglas": []
        }
        """;

        Assert.Equal(
            EvaluationCalculationMode.SinCalculo,
            EvaluationCalculationContractClassifier.Classify(mr01SinResidualesJson, hasGovernedBindings: false).Mode);

        (MatricesRiesgosAppService app, Dictionary<long, EvaluacionRiesgoDto> store) =
            CreateAppService(mr01SinResidualesJson, verId: 410);

        var dto = new EvaluacionRiesgoDto
        {
            EvaRiesgoId = 10,
            EvaVersionId = 410,
            EvaEstado = "BORRADOR",
            EvaDataJson = JsonSerializer.Serialize(new
            {
                area_principal = "Sección de Cumplimiento",
                tipo_riesgo = "OP",
                frecuencia_inherente = "3",
                impacto_inherente = "4",
                dueno_riesgo = "Sección de Cumplimiento"
            }),
            EvaDataCalcJson = "{}",
            EvaVersionRow = 1,
            EvaActivo = true
        };

        ServiceResult<long> createResult = await app.CrearEvaluacionAsync(dto, usuarioId: 7, ip: "127.0.0.1");

        Assert.True(createResult.Success, createResult.Message);
        Assert.True(createResult.Data > 0);
        Assert.Equal("{}", dto.EvaDataCalcJson);
        Assert.Null(dto.EvaVri);
        Assert.Null(dto.EvaEtp);
        Assert.Null(dto.EvaVrr);

        EvaluacionRiesgoDto persisted = store[createResult.Data];
        Assert.Equal(410, persisted.EvaVersionId);
        Assert.Equal("{}", persisted.EvaDataCalcJson);
        Assert.Null(persisted.EvaVrr);

        // Si envía frecuencia fuera del catálogo 1..5, sigue siendo rechazado
        var invalidDto = new EvaluacionRiesgoDto
        {
            EvaRiesgoId = 10,
            EvaVersionId = 410,
            EvaEstado = "BORRADOR",
            EvaDataJson = JsonSerializer.Serialize(new
            {
                area_principal = "Sección de Cumplimiento",
                tipo_riesgo = "OP",
                frecuencia_inherente = "9",
                impacto_inherente = "4",
                dueno_riesgo = "Sección de Cumplimiento"
            }),
            EvaDataCalcJson = "{}",
            EvaVersionRow = 1,
            EvaActivo = true
        };
        ServiceResult<long> invalidResult = await app.CrearEvaluacionAsync(invalidDto, usuarioId: 7, ip: "127.0.0.1");
        Assert.False(invalidResult.Success);
        Assert.Equal(400, invalidResult.StatusCode);
    }

    [Fact]
    public async Task CrearEvaluacion_InstitucionalLegacy_RechazaResidualFueraDeRangoOAusente()
    {
        (MatricesRiesgosAppService app, _) = CreateAppService(InstitutionalLegacyFormJson, verId: 411);

        var fueraDeRango = new EvaluacionRiesgoDto
        {
            EvaRiesgoId = 10,
            EvaVersionId = 411,
            EvaEstado = "BORRADOR",
            EvaDataJson = JsonSerializer.Serialize(new
            {
                frecuencia_inherente = 3,
                impacto_inherente = 4,
                frecuencia_residual = 6,
                impacto_residual = 2
            }),
            EvaDataCalcJson = "{}",
            EvaVersionRow = 1,
            EvaActivo = true
        };

        ServiceResult<long> result = await app.CrearEvaluacionAsync(fueraDeRango, usuarioId: 7, ip: "127.0.0.1");

        Assert.False(result.Success);
        Assert.Equal(400, result.StatusCode);
        Assert.Contains("Frecuencia y el Impacto residual deben estar en el rango de 1 a 5", result.Message, StringComparison.OrdinalIgnoreCase);

        var sinResidual = new EvaluacionRiesgoDto
        {
            EvaRiesgoId = 10,
            EvaVersionId = 411,
            EvaEstado = "BORRADOR",
            EvaDataJson = JsonSerializer.Serialize(new
            {
                frecuencia_inherente = 3,
                impacto_inherente = 4
            }),
            EvaDataCalcJson = "{}",
            EvaVersionRow = 1,
            EvaActivo = true
        };

        ServiceResult<long> missingResult = await app.CrearEvaluacionAsync(sinResidual, usuarioId: 7, ip: "127.0.0.1");

        Assert.False(missingResult.Success);
        Assert.Equal(400, missingResult.StatusCode);
    }

    [Fact]
    public async Task GuardarBorrador_InconsistentFormulaDeclaration_FailsClosedAndNeverDegradesToSinCalculo()
    {
        string brokenJson = """
        {
          "codigoFormulario": "ROTO",
          "secciones": [
            {
              "clave": "s1",
              "titulo": "Sección 1",
              "campos": [
                { "clave": "nombre", "etiqueta": "Nombre", "tipo": "texto", "obligatorio": true, "soloLectura": false },
                { "clave": "total", "etiqueta": "Total", "tipo": "formula", "obligatorio": false, "soloLectura": true }
              ]
            }
          ]
        }
        """;
        (MatricesRiesgosAppService app, _) = CreateAppService(brokenJson, verId: 403);

        var dto = new EvaluacionRiesgoDto
        {
            EvaRiesgoId = 10,
            EvaVersionId = 403,
            EvaEstado = "BORRADOR",
            EvaDataJson = JsonSerializer.Serialize(new { nombre = "Dato válido" }),
            EvaDataCalcJson = "{}",
            EvaVersionRow = 1,
            EvaActivo = true
        };

        ServiceResult<long> result = await app.GuardarBorradorEvaluacionAsync(dto, usuarioId: 7, ip: "127.0.0.1");

        Assert.False(result.Success);
        Assert.Equal(400, result.StatusCode);
        Assert.Contains("fórmula", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CrearEvaluacion_InlineDslForm_StillEvaluatesInlineFormula()
    {
        (MatricesRiesgosAppService app, _) = CreateAppService(InlineFormulaFormJson, verId: 404);

        var dto = new EvaluacionRiesgoDto
        {
            EvaRiesgoId = 10,
            EvaVersionId = 404,
            EvaEstado = "BORRADOR",
            EvaDataJson = JsonSerializer.Serialize(new Dictionary<string, object> { ["base"] = 5 }),
            EvaDataCalcJson = "{}",
            EvaVersionRow = 1,
            EvaActivo = true
        };

        ServiceResult<long> result = await app.CrearEvaluacionAsync(dto, usuarioId: 7, ip: "127.0.0.1");

        Assert.True(result.Success, result.Message);
        using JsonDocument calc = JsonDocument.Parse(dto.EvaDataCalcJson);
        Assert.Equal(10, calc.RootElement.GetProperty("doble").GetInt32());
    }

    [Fact]
    public async Task DefinicionFormularioEnvuelta_PruebaV2SinCalculo_ClasificaGuardaEditaYProyectaP07()
    {
        string wrappedPruebaV2Json = $$"""{"definicionFormulario":{{PruebaV1TwoSectionsEightFieldsJson}}}""";

        Assert.Equal(
            EvaluationCalculationMode.SinCalculo,
            EvaluationCalculationContractClassifier.Classify(wrappedPruebaV2Json, false).Mode);

        (MatricesRiesgosAppService app, Dictionary<long, EvaluacionRiesgoDto> store) =
            CreateAppService(wrappedPruebaV2Json, verId: 405);

        var createDto = new EvaluacionRiesgoDto
        {
            EvaRiesgoId = 10,
            EvaVersionId = 405,
            EvaEstado = "BORRADOR",
            EvaDataJson = JsonSerializer.Serialize(new
            {
                area_principal = "Cumplimiento",
                dueno_riesgo = "Gerencia",
                nombre = "Ana",
                apellido = 55,
                fecha = "2026-12-17",
                ubicacion = "Tegucigalpa",
                informacion = "Prueba v2 envuelta",
                celular = "99112233"
            }),
            EvaDataCalcJson = "{}",
            EvaVersionRow = 1,
            EvaActivo = true
        };

        ServiceResult<long> draftResult = await app.GuardarBorradorEvaluacionAsync(createDto, usuarioId: 7, ip: "127.0.0.1");
        Assert.True(draftResult.Success, draftResult.Message);
        Assert.Equal("{}", createDto.EvaDataCalcJson);
        Assert.Null(createDto.EvaVri);

        EvaluacionRiesgoDto persisted = store[draftResult.Data];
        var editDto = new EvaluacionRiesgoDto
        {
            EvaId = persisted.EvaId,
            EvaRiesgoId = persisted.EvaRiesgoId,
            EvaVersionId = persisted.EvaVersionId,
            EvaEstado = "BORRADOR",
            EvaDataJson = JsonSerializer.Serialize(new
            {
                area_principal = "Cumplimiento",
                dueno_riesgo = "Gerencia",
                nombre = "Ana Editada",
                apellido = 0,
                fecha = "2026-12-17",
                ubicacion = "La Ceiba",
                informacion = "Actualizada en borrador",
                celular = "99112233"
            }),
            EvaDataCalcJson = "{}",
            EvaVersionRow = persisted.EvaVersionRow,
            EvaActivo = true
        };

        ServiceResult editResult = await app.ActualizarBorradorEvaluacionAsync(editDto, usuarioId: 7, ip: "127.0.0.1");
        Assert.True(editResult.Success, editResult.Message);

        string hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(wrappedPruebaV2Json))).ToLowerInvariant();
        var mapper = new DynamicEvaluationProjectionMapper();
        DynamicEvaluationProjectionDto p07 = mapper.Map(new DynamicEvaluationSnapshot(
            EvaluationId: persisted.EvaId,
            RiskId: 10,
            RiskCode: "ROTR-AFIL-1",
            RiskName: "Riesgo Prueba",
            RiskDescription: "Desc",
            FamilyId: 99,
            FamilyCode: "PRUEBA",
            FamilyName: "Prueba",
            FamilyActive: true,
            FamilyArchived: false,
            VersionId: 405,
            VersionCode: "PRUEBA",
            VersionNumber: 2,
            VersionState: "PUBLISHED",
            VersionHash: hash,
            VersionCurrent: true,
            VersionJson: wrappedPruebaV2Json,
            RegistradorId: 7,
            RegistradorNombre: "Usuario Prueba",
            RegistradorEmail: "usuario@prueba.local",
            Estado: "BORRADOR",
            FechaRegistro: DateTime.UtcNow,
            VersionRow: 2,
            EvaluationDataJson: editDto.EvaDataJson,
            EvaluationCalcJson: "{}",
            ControlesCount: 0,
            PlanesCount: 0,
            TieneProyeccionInstitucional: false,
            QueryCount: 1));

        Assert.Equal(2, p07.Secciones.Count);
        Assert.Equal(8, p07.TotalCampos);
    }

    private static (MatricesRiesgosAppService App, Dictionary<long, EvaluacionRiesgoDto> Store) CreateAppService(
        string verJson,
        long verId)
    {
        var store = new Dictionary<long, EvaluacionRiesgoDto>();
        long nextId = 900;
        var version = new VersionFormularioDto
        {
            VerId = verId,
            VerFamiliaId = 99,
            VerCodigo = "PRUEBA",
            VerVersion = 1,
            VerJson = verJson,
            VerHash = "synthetic-hash",
            VerEstado = "PUBLISHED",
            VerVigente = true,
            VerFechaCreacion = DateTime.UtcNow,
            VerUsrCreacion = 1
        };

        var configuration = InterfaceStub.Create<ICalculoConfiguracionRepository>(out InterfaceStub config);
        config.On(nameof(ICalculoConfiguracionRepository.ListarFormulaBindingsPorVersionFormularioAsync), _ =>
            Task.FromResult<IReadOnlyList<FormulaBindingDto>>(Array.Empty<FormulaBindingDto>()));

        var evaluations = InterfaceStub.Create<IMatricesRiesgosRepository>(out InterfaceStub repoStub);
        repoStub.On(nameof(IMatricesRiesgosRepository.ObtenerVersionFormularioAsync), args =>
            Task.FromResult<VersionFormularioDto?>((long)args[0]! == verId ? version : null));
        repoStub.On(nameof(IMatricesRiesgosRepository.ObtenerEvaluacionAsync), args =>
            Task.FromResult(store.TryGetValue((long)args[0]!, out EvaluacionRiesgoDto? found) ? found : null));
        repoStub.On(nameof(IMatricesRiesgosRepository.CrearEvaluacionAsync), args =>
        {
            var dto = (EvaluacionRiesgoDto)args[0]!;
            long id = ++nextId;
            store[id] = new EvaluacionRiesgoDto
            {
                EvaId = id,
                EvaRiesgoId = dto.EvaRiesgoId,
                EvaVersionId = dto.EvaVersionId,
                EvaEstado = "BORRADOR",
                EvaDataJson = dto.EvaDataJson,
                EvaDataCalcJson = dto.EvaDataCalcJson,
                EvaVri = dto.EvaVri,
                EvaEtp = dto.EvaEtp,
                EvaVrr = dto.EvaVrr,
                EvaFechaEval = DateTime.UtcNow,
                EvaUsrEval = (long)args[1]!,
                EvaVersionRow = 1,
                EvaActivo = true
            };
            return Task.FromResult(id);
        });
        repoStub.On(nameof(IMatricesRiesgosRepository.ActualizarEvaluacionAsync), args =>
        {
            var dto = (EvaluacionRiesgoDto)args[0]!;
            if (!store.TryGetValue(dto.EvaId, out EvaluacionRiesgoDto? existing)) return Task.FromResult(false);
            existing.EvaDataJson = dto.EvaDataJson;
            existing.EvaDataCalcJson = dto.EvaDataCalcJson;
            existing.EvaVri = dto.EvaVri;
            existing.EvaEtp = dto.EvaEtp;
            existing.EvaVrr = dto.EvaVrr;
            existing.EvaVersionRow += 1;
            return Task.FromResult(true);
        });
        var controls = InterfaceStub.Create<IMatricesRiesgosMitigacionRepository>(out InterfaceStub controlsStub);
        controlsStub.On(nameof(IMatricesRiesgosMitigacionRepository.ListarControlesAsync), _ =>
            Task.FromResult<IReadOnlyList<ControlRiesgoDto>>(Array.Empty<ControlRiesgoDto>()));

        var runtime = new VersionedCalculationRuntimeService(
            configuration,
            new DbDrivenCalculationRuntimeFactory(configuration));

        var app = new MatricesRiesgosAppService(
            evaluations,
            new FormularioValidador(),
            new MatricesRiesgoService(),
            InterfaceStub.Create<IAuditoriaRepository>(out _),
            runtime,
            controls,
            riskRepository: InterfaceStub.Create<IMatricesRiesgosGestionRepository>(out _));

        return (app, store);
    }
}
