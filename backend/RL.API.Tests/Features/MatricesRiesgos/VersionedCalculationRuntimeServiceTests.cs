using System.Globalization;
using System.Text.Json;
using RL.API.Features.Auditoria.Persistence;
using RL.API.Features.MatricesRiesgos.Application;
using RL.API.Features.MatricesRiesgos.Contracts;
using RL.API.Features.MatricesRiesgos.Domain;
using RL.API.Features.MatricesRiesgos.Persistence;
using RL.API.Tests.Support;
using Xunit;
using CatalogElement = RL.API.Features.Catalogos.Contracts.ElementoCatalogoMatricesDto;

namespace RL.API.Tests.Features.MatricesRiesgos;

public sealed class VersionedCalculationRuntimeServiceTests
{
    [Theory]
    [InlineData("\"formulaModo\":\"central\"")]
    [InlineData("\"formulaVersionId\":10,\"formulaCodigo\":\"F_TEST\"")]
    [InlineData("\"formulaVersionId\":\"10\",\"formulaCodigo\":\"F_TEST\",\"formulaVersion\":1")]
    [InlineData("\"formulaVersionId\":10,\"formulaCodigo\":\"F_TEST\",\"formulaVersion\":1")]
    public async Task CentralDeclarationsWithoutUsableBindingsRejectPublicationAndCalculation(string metadata)
    {
        ICalculoConfiguracionRepository repository = InterfaceStub.Create<ICalculoConfiguracionRepository>(out InterfaceStub stub);
        stub.On(nameof(ICalculoConfiguracionRepository.ListarFormulaBindingsPorVersionFormularioAsync), _ =>
            Task.FromResult<IReadOnlyList<FormulaBindingDto>>([]));
        var service = new VersionedCalculationRuntimeService(repository, new DbDrivenCalculationRuntimeFactory(repository));
        string definition = $$"""{"secciones":[{"campos":[{"clave":"resultado",{{metadata}} }]}]}""";

        Assert.NotEmpty(await service.ValidateForPublicationAsync(63, definition));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CalculateAsync(63, definition, "{}"));

        const string manual = """{"secciones":[{"campos":[{"clave":"resultado","formulaModo":"manual","formula":"1+1"}]}]}""";
        Assert.Empty(await service.ValidateForPublicationAsync(63, manual));
        Assert.False((await service.CalculateAsync(63, manual, "{}")).IsGoverned);
    }

    [Fact]
    public async Task ValidateForPublication_RejectsCentralFormulaWithoutPersistedUsage()
    {
        ICalculoConfiguracionRepository repository = InterfaceStub.Create<ICalculoConfiguracionRepository>(out InterfaceStub stub);
        stub.On(nameof(ICalculoConfiguracionRepository.ListarFormulaBindingsPorVersionFormularioAsync), _ =>
            Task.FromResult<IReadOnlyList<FormulaBindingDto>>(Array.Empty<FormulaBindingDto>()));
        var service = new VersionedCalculationRuntimeService(repository, new DbDrivenCalculationRuntimeFactory(repository));

        IReadOnlyList<FormulaDiagnostic> diagnostics = await service.ValidateForPublicationAsync(
            63,
            """{"secciones":[{"campos":[{"clave":"resultado","formulaVersionId":10,"formulaCodigo":"F01_TEST","formulaVersion":1}]}]}""");

        Assert.Contains(diagnostics, diagnostic => diagnostic.Field.Equals("RL_MR_FORMULA_USOS", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ExplicitPublication_ReconcilesMissingUsagesFromUnchangedCentralDeclarations()
    {
        const string definition = """{"secciones":[{"campos":[{"clave":"resultado","formulaVersionId":10,"formulaCodigo":"F01_TEST","formulaVersion":1}]}]}""";
        IReadOnlyList<FormulaBindingDto> persisted = [];
        ICalculoConfiguracionRepository repository = InterfaceStub.Create<ICalculoConfiguracionRepository>(out InterfaceStub stub);
        stub.On(nameof(ICalculoConfiguracionRepository.ListarFormulaBindingsPorVersionFormularioAsync), _ =>
            Task.FromResult(persisted));
        stub.On(nameof(ICalculoConfiguracionRepository.ReemplazarFormulaUsosAsync), args =>
        {
            Assert.Equal(63L, args[0]);
            var usage = Assert.Single(Assert.IsAssignableFrom<IReadOnlyList<CrearFormulaUsoDto>>(args[1]));
            Assert.Equal("resultado", usage.CampoClave);
            Assert.Equal(10L, usage.FormulaVersionId);
            persisted = [new FormulaBindingDto
            {
                VersionFormularioId = 63, CampoClave = usage.CampoClave, FormulaVersionId = usage.FormulaVersionId,
                FormulaCodigo = "F01_TEST", FormulaVersion = 1, EstadoVersion = "PUBLISHED", EstadoFormula = "ACTIVE", Hash = Hash()
            }];
            return Task.FromResult(true);
        });

        var service = new VersionedCalculationRuntimeService(repository, new DbDrivenCalculationRuntimeFactory(repository));
        IReadOnlyList<FormulaDiagnostic> errors = await service.ReconcileFormulaUsagesForPublicationAsync(63, definition, 9, "127.0.0.1");

        Assert.Empty(errors);
        Assert.Single(stub.CallsTo(nameof(ICalculoConfiguracionRepository.ReemplazarFormulaUsosAsync)));
        Assert.Equal(2, stub.CallsTo(nameof(ICalculoConfiguracionRepository.ListarFormulaBindingsPorVersionFormularioAsync)).Count);
    }

    [Fact]
    public async Task ExplicitPublication_DoesNotCreateExecutableUsageForDraftFormula()
    {
        const string definition = """{"secciones":[{"campos":[{"clave":"resultado","formulaVersionId":10,"formulaCodigo":"F01_TEST","formulaVersion":1}]}]}""";
        ICalculoConfiguracionRepository repository = InterfaceStub.Create<ICalculoConfiguracionRepository>(out InterfaceStub stub);
        stub.On(nameof(ICalculoConfiguracionRepository.ListarFormulaBindingsPorVersionFormularioAsync), _ =>
            Task.FromResult<IReadOnlyList<FormulaBindingDto>>([]));
        stub.On(nameof(ICalculoConfiguracionRepository.ReemplazarFormulaUsosAsync), _ =>
            throw new InvalidOperationException("Solo se pueden vincular versiones de fórmula PUBLICADAS y activas.") );

        var service = new VersionedCalculationRuntimeService(repository, new DbDrivenCalculationRuntimeFactory(repository));
        IReadOnlyList<FormulaDiagnostic> errors = await service.ReconcileFormulaUsagesForPublicationAsync(63, definition, 9, null);

        FormulaDiagnostic diagnostic = Assert.Single(errors);
        Assert.Equal("RL_MR_FORMULA_USOS", diagnostic.Field);
        Assert.Contains("no se publicaron fórmulas en borrador", diagnostic.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Single(stub.CallsTo(nameof(ICalculoConfiguracionRepository.ReemplazarFormulaUsosAsync)));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public async Task Preview_UsesOfficialF10FromPersistedBindingWithoutInlineExpression(int declaredVersion, bool expectedSuccess)
    {
        var official = InstitutionalFormulaDataset.All.Single(formula => formula.Number == 10);
        string definition = $$$"""
            {"secciones":[{"campos":[{"clave":"{{{official.TargetField}}}","campoCanonicoId":34,
            "tipo":"formula","formulaModo":"central","formulaVersionId":10,"formulaCodigo":"{{{official.Code}}}","formulaVersion":{{{declaredVersion}}} }]}],
            "runtimeCalculo":{"funciones":{"IF":1},"parametros":{},"catalogos":{}},"catalogos":[]}
            """;
        var configuration = InterfaceStub.Create<ICalculoConfiguracionRepository>(out InterfaceStub config);
        config.On(nameof(ICalculoConfiguracionRepository.ListarFormulaBindingsPorVersionFormularioAsync), _ =>
            Task.FromResult<IReadOnlyList<FormulaBindingDto>>([new()
            {
                VersionFormularioId = 63, CampoClave = official.TargetField, FormulaVersionId = 10,
                FormulaCodigo = official.Code, FormulaVersion = 1, Expresion = official.SemanticExpression,
                TipoResultado = official.ResultType, EstadoVersion = "PUBLISHED", EstadoFormula = "ACTIVE", Hash = Hash()
            }]));
        config.On(nameof(ICalculoConfiguracionRepository.ObtenerSnapshotRuntimeAsync), _ =>
            Task.FromResult(FullEffectivenessSnapshot()));
        var evaluations = InterfaceStub.Create<IMatricesRiesgosRepository>(out InterfaceStub evaluation);
        evaluation.On(nameof(IMatricesRiesgosRepository.ObtenerVersionFormularioAsync), _ =>
            Task.FromResult<VersionFormularioDto?>(new() { VerId = 63, VerJson = definition }));
        var risks = InterfaceStub.Create<IMatricesRiesgosGestionRepository>(out InterfaceStub risk);
        risk.On(nameof(IMatricesRiesgosGestionRepository.ObtenerRiesgoAsync), _ =>
            Task.FromResult<RiesgoDto?>(new() { RieId = 22, RieNombre = "Nombre oficial sintético", RieDescripcion = "Narrativa distinta" }));
        var validator = InterfaceStub.Create<IFormularioValidador>(out InterfaceStub validation);
        validation.On(nameof(IFormularioValidador.ValidarRespuestasAsync), _ => Task.FromResult(new FormularioValidationResult()));
        var runtime = new VersionedCalculationRuntimeService(configuration, new DbDrivenCalculationRuntimeFactory(configuration));
        var app = new MatricesRiesgosAppService(evaluations, validator, InterfaceStub.Create<IMatricesRiesgoService>(out _),
            InterfaceStub.Create<IAuditoriaRepository>(out _), runtime, InterfaceStub.Create<IMatricesRiesgosMitigacionRepository>(out _),
            riskRepository: risks);

        var result = await app.PrevisualizarCalculoEvaluacionAsync(new() { EvaVersionId = 63, EvaRiesgoId = 22, EvaDataJson = "{}" });

        Assert.Equal(expectedSuccess, result.Success);
        Assert.Empty(evaluation.CallsTo(nameof(IMatricesRiesgosRepository.CrearEvaluacionAsync)));
        if (!expectedSuccess)
        {
            Assert.Equal(400, result.StatusCode);
            Assert.Empty(risk.CallsTo(nameof(IMatricesRiesgosGestionRepository.ObtenerRiesgoAsync)));
            return;
        }
        using JsonDocument calculated = JsonDocument.Parse(result.Data!.EvaDataCalcJson!);
        Assert.Equal("Nombre oficial sintético", calculated.RootElement.GetProperty(official.TargetField).GetString());
        Assert.Equal(22L, Assert.Single(risk.CallsTo(nameof(IMatricesRiesgosGestionRepository.ObtenerRiesgoAsync))).Arguments[0]);
    }

    [Fact]
    public async Task Calculate_ResolvesRiskMasterNameOnlyFromServerContext()
    {
        ICalculoConfiguracionRepository repository = InterfaceStub.Create<ICalculoConfiguracionRepository>(out InterfaceStub stub);
        stub.On(nameof(ICalculoConfiguracionRepository.ListarFormulaBindingsPorVersionFormularioAsync), _ =>
            Task.FromResult<IReadOnlyList<FormulaBindingDto>>(
            [new FormulaBindingDto
            {
                VersionFormularioId = 63, CampoClave = "resultado", FormulaVersionId = 10,
                FormulaCodigo = "F10_TEST", FormulaVersion = 1,
                Expresion = "riesgo_inherente_descripcion", TipoResultado = "TEXT",
                EstadoVersion = "PUBLISHED", EstadoFormula = "ACTIVE", Hash = Hash()
            }]));
        stub.On(nameof(ICalculoConfiguracionRepository.ObtenerSnapshotRuntimeAsync), _ =>
            Task.FromResult(new CalculationConfigurationSnapshotDto()));
        var service = new VersionedCalculationRuntimeService(repository, new DbDrivenCalculationRuntimeFactory(repository));
        string definition = """{"secciones":[{"campos":[{"clave":"resultado"}]}],"runtimeCalculo":{"funciones":{},"parametros":{},"catalogos":{}},"catalogos":[]}""";

        GovernedCalculationResult result = await service.CalculateAsync(
            63,
            definition,
            "{}",
            supplementalContext: new Dictionary<string, FormulaValue>
            {
                [InstitutionalCalculationContextKeys.RiskMasterName] = FormulaValue.TextValue("Riesgo oficial")
            });

        Assert.True(result.Evaluation!.Success, string.Join("; ", result.Evaluation.Errors.Select(error => error.Message)));
        Assert.Equal("Riesgo oficial", result.Evaluation.Values["resultado"]);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CalculateAsync(
            63,
            definition,
            "{\"riesgo_inherente_descripcion\":\"spoof\"}"));
    }

    [Theory]
    [InlineData(1, "frecuencia", "valor_riesgo_inherente", "alias")]
    [InlineData(20, "manual", "tope_i", "destino")]
    public async Task Calculate_RejectsIncompatibleInstitutionalBindingOrAliasCollision(
        int number, string manualKey, string target, string diagnostic)
    {
        var official = InstitutionalFormulaDataset.All.Single(formula => formula.Number == number);
        string definition = $$$"""
            {"secciones":[{"campos":[{"clave":"{{{manualKey}}}"},{"clave":"frecuencia_inherente"},
            {"clave":"impacto_inherente","tipo":"numero"},{"clave":"{{{target}}}","formulaModo":"central",
            "formulaVersionId":10,"formulaCodigo":"{{{official.Code}}}","formulaVersion":1}]}],
            "runtimeCalculo":{"funciones":{"IF":1},"parametros":{},"catalogos":{}},"catalogos":[]}
            """;
        var repository = InterfaceStub.Create<ICalculoConfiguracionRepository>(out InterfaceStub stub);
        stub.On(nameof(ICalculoConfiguracionRepository.ListarFormulaBindingsPorVersionFormularioAsync), _ =>
            Task.FromResult<IReadOnlyList<FormulaBindingDto>>([new()
            {
                VersionFormularioId = 63, CampoClave = target, FormulaVersionId = 10,
                FormulaCodigo = official.Code, FormulaVersion = 1, Expresion = official.SemanticExpression,
                TipoResultado = official.ResultType, EstadoVersion = "PUBLISHED", EstadoFormula = "ACTIVE", Hash = Hash()
            }]));
        stub.On(nameof(ICalculoConfiguracionRepository.ObtenerSnapshotRuntimeAsync), _ =>
            Task.FromResult(FullEffectivenessSnapshot()));
        var service = new VersionedCalculationRuntimeService(repository, new DbDrivenCalculationRuntimeFactory(repository));

        Assert.Contains(await service.ValidateForPublicationAsync(63, definition),
            result => result.Message.Contains(diagnostic, StringComparison.Ordinal));
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => service.CalculateAsync(63, definition, "{}"));
        Assert.Contains(diagnostic, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Calculate_UsesFormulaUsageAndCatalogSnapshotFromRequestedVersion()
    {
        CatalogSnapshot catalog = new("CAT_VERSION_A", true,
        [new CatalogElement(1, "SCALE_A", "0.3", 1, true)]);
        ICalculoConfiguracionRepository repository = InterfaceStub.Create<ICalculoConfiguracionRepository>(out InterfaceStub stub);
        stub.On(nameof(ICalculoConfiguracionRepository.ListarFormulaBindingsPorVersionFormularioAsync), _ =>
            Task.FromResult<IReadOnlyList<FormulaBindingDto>>(
            [new FormulaBindingDto
            {
                VersionFormularioId = 63, CampoClave = "resultado", FormulaVersionId = 10,
                FormulaCodigo = "F_VERSION_A", FormulaVersion = 1,
                Expresion = "LOOKUP(\"CAT_VERSION_A\", escala, \"NUMBER\")", TipoResultado = "DECIMAL",
                EstadoVersion = "PUBLISHED", EstadoFormula = "ACTIVE", Hash = Hash()
            }]));
        stub.On(nameof(ICalculoConfiguracionRepository.ObtenerSnapshotRuntimeAsync), _ => Task.FromResult(SnapshotWithLookup()));

        var service = new VersionedCalculationRuntimeService(repository, new DbDrivenCalculationRuntimeFactory(repository));
        string definition = JsonSerializer.Serialize(new
        {
            secciones = new[] { new { campos = new[] { new { clave = "escala" }, new { clave = "resultado" } } } },
            catalogos = new[]
            {
                new { codigo = catalog.Code, activo = catalog.Active, elementos = catalog.Elements.Select(element => new { codigo = element.Codigo, valor = element.Valor, orden = element.Orden, activo = element.Activo }) }
            },
            runtimeCalculo = new
            {
                funciones = new Dictionary<string, int> { ["LOOKUP"] = 1 },
                parametros = new Dictionary<string, int>(),
                catalogos = new Dictionary<string, string> { [catalog.Code] = CatalogSnapshotHasher.Compute(catalog) }
            }
        });

        GovernedCalculationResult result = await service.CalculateAsync(63, definition, "{\"escala\":\"SCALE_A\"}");

        Assert.True(result.IsGoverned);
        Assert.True(result.Evaluation!.Success, string.Join("; ", result.Evaluation.Errors.Select(error => error.Message)));
        Assert.Equal(0.3d, result.Evaluation.Values["resultado"]);
        Assert.Empty(await service.ValidateForPublicationAsync(63, definition));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CalculateAsync(63, definition,
            "{\"escala\":\"SCALE_A\",\"resultado\":999}"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CalculateAsync(63, definition,
            "{\"escala\":\"SCALE_A\",\"control_preventivo\":\"spoof\"}"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CalculateAsync(63, definition,
            "{\"escala\":\"SCALE_A\",\"frecuencia\":5}"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CalculateAsync(64, definition,
            "{\"escala\":\"SCALE_A\"}"));
        string tamperedDefinition = definition.Replace(CatalogSnapshotHasher.Compute(catalog), new string('0', 64), StringComparison.Ordinal);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CalculateAsync(63, tamperedDefinition,
            "{\"escala\":\"SCALE_A\"}"));
        System.Text.Json.Nodes.JsonNode unpinned = System.Text.Json.Nodes.JsonNode.Parse(definition)!;
        unpinned["runtimeCalculo"]!["catalogos"] = new System.Text.Json.Nodes.JsonObject();
        string unpinnedDefinition = unpinned.ToJsonString();
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CalculateAsync(63, unpinnedDefinition,
            "{\"escala\":\"SCALE_A\"}"));
        Assert.NotEmpty(await service.ValidateForPublicationAsync(63, unpinnedDefinition));
        Assert.Contains(stub.CallsTo(nameof(ICalculoConfiguracionRepository.ListarFormulaBindingsPorVersionFormularioAsync)),
            call => (long)call.Arguments[0]! == 63);
    }

    [Fact]
    public async Task Calculate_FailsClosedWhenGovernedVersionHasNoRuntimePins()
    {
        ICalculoConfiguracionRepository repository = InterfaceStub.Create<ICalculoConfiguracionRepository>(out InterfaceStub stub);
        stub.On(nameof(ICalculoConfiguracionRepository.ListarFormulaBindingsPorVersionFormularioAsync), _ =>
            Task.FromResult<IReadOnlyList<FormulaBindingDto>>(
            [new FormulaBindingDto
            {
                VersionFormularioId = 63, CampoClave = "resultado", FormulaVersionId = 10,
                FormulaCodigo = "F_VERSION_A", FormulaVersion = 1, Expresion = "1+1", TipoResultado = "DECIMAL",
                EstadoVersion = "PUBLISHED", EstadoFormula = "ACTIVE", Hash = Hash()
            }]));

        var service = new VersionedCalculationRuntimeService(repository, new DbDrivenCalculationRuntimeFactory(repository));

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CalculateAsync(63,
            """{"secciones":[{"campos":[{"clave":"resultado"}]}]}""", "{}"));
    }

    [Fact]
    public async Task Calculate_FailsClosedWhenVersionedEffectivenessCatalogCodesDiverge()
    {
        CatalogSnapshot labels = EffectivenessCatalog("CAT_EFECTIVIDAD_ESCALA", includeNumericValues: null);
        CatalogSnapshot levels = EffectivenessCatalog("CAT_EFECTIVIDAD_NIVEL", includeNumericValues: true);
        CatalogSnapshot percentageSource = EffectivenessCatalog("CAT_EFECTIVIDAD_PORCENTAJE", includeNumericValues: false);
        CatalogSnapshot percentages = percentageSource with
        {
            Elements = percentageSource.Elements.Select(element => element.Codigo == "Razonable"
                ? new CatalogElement(element.Id, "Razonable v2", element.Valor, element.Orden, element.Activo)
                : element).ToArray()
        };
        CatalogSnapshot[] catalogs = [labels, levels, percentages];
        ICalculoConfiguracionRepository repository = InterfaceStub.Create<ICalculoConfiguracionRepository>(out InterfaceStub stub);
        stub.On(nameof(ICalculoConfiguracionRepository.ListarFormulaBindingsPorVersionFormularioAsync), _ =>
            Task.FromResult<IReadOnlyList<FormulaBindingDto>>(EffectivenessBindings()));
        stub.On(nameof(ICalculoConfiguracionRepository.ObtenerSnapshotRuntimeAsync), _ => Task.FromResult(FullEffectivenessSnapshot()));
        var service = new VersionedCalculationRuntimeService(repository, new DbDrivenCalculationRuntimeFactory(repository));

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CalculateAsync(63,
            EffectivenessDefinition(catalogs), "{}"));
    }

    [Fact]
    public void GovernedControlRecalculation_PreservesExistingCalculationMetadata()
    {
        string merged = MatricesRiesgosMitigacionService.MergeCalculatedJson(
            """{"reglaCodigo":"BASE","reglaVersion":"1","valor_anterior":4}""",
            new Dictionary<string, object?> { ["efectividad_total_ponderada"] = 0.9d });
        using JsonDocument result = JsonDocument.Parse(merged);

        Assert.Equal("BASE", result.RootElement.GetProperty("reglaCodigo").GetString());
        Assert.Equal("1", result.RootElement.GetProperty("reglaVersion").GetString());
        Assert.Equal(4, result.RootElement.GetProperty("valor_anterior").GetInt32());
        Assert.Equal(0.9, result.RootElement.GetProperty("efectividad_total_ponderada").GetDouble());
    }

    [Fact]
    public void GovernedControlRepository_UsesOneOptimisticDraftTransactionForMutationAndCalculation()
    {
        string repository = ReadRepositorySource("MatricesRiesgosMitigacionRepository.cs");
        Assert.Contains("_governedMutations.CreateAsync", repository, StringComparison.Ordinal);
        Assert.Contains("_governedMutations.UpdateAsync", repository, StringComparison.Ordinal);
        Assert.Contains("OracleGovernedControlMutationSession", repository, StringComparison.Ordinal);
        Assert.Contains("connection.BeginTransaction()", repository, StringComparison.Ordinal);
        Assert.Contains("LockGovernedDraftEvaluationAsync", repository, StringComparison.Ordinal);
        Assert.Contains("UpdateGovernedCalculationAsync", repository, StringComparison.Ordinal);
        Assert.Contains("public Task CommitAsync() => _transaction.CommitAsync()", repository, StringComparison.Ordinal);
        Assert.Contains("public Task RollbackAsync() => _transaction.RollbackAsync()", repository, StringComparison.Ordinal);
        Assert.Contains("RL_MR_CONTROLES_RIESGO", repository, StringComparison.Ordinal);
        Assert.Contains("RL_MR_EVALUACIONES_RIESGO", repository, StringComparison.Ordinal);
        Assert.Contains("EVA_VERSION_ROW=EVA_VERSION_ROW+1", repository, StringComparison.Ordinal);
        Assert.Contains("expectedVersionRow", repository, StringComparison.Ordinal);
        Assert.Contains("RL_MR_FLUJOS_EVALUACION", repository, StringComparison.Ordinal);
        Assert.Contains("BORRADOR", repository, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Inexistente", 0d, 0d)]
    [InlineData("Inefectivo", 1d, 0d)]
    [InlineData("Razonable", 2d, 0.3d)]
    [InlineData("Parcialmente Efectivo", 3d, 0.5d)]
    [InlineData("Moderado", 4d, 0.85d)]
    [InlineData("Alta Efectividad", 5d, 0.9d)]
    public async Task Calculate_F03ThroughF09UsesEveryPinnedInstitutionalScale(string scale, double expectedLevel, double expectedPercentage)
    {
        CatalogSnapshot levels = EffectivenessCatalog("CAT_EFECTIVIDAD_NIVEL", includeNumericValues: true);
        CatalogSnapshot percentages = EffectivenessCatalog("CAT_EFECTIVIDAD_PORCENTAJE", includeNumericValues: false);
        CatalogSnapshot labels = EffectivenessCatalog("CAT_EFECTIVIDAD_ESCALA", includeNumericValues: null);
        CatalogSnapshot[] catalogs = [labels, levels, percentages];
        ICalculoConfiguracionRepository repository = InterfaceStub.Create<ICalculoConfiguracionRepository>(out InterfaceStub stub);
        stub.On(nameof(ICalculoConfiguracionRepository.ListarFormulaBindingsPorVersionFormularioAsync), _ =>
            Task.FromResult<IReadOnlyList<FormulaBindingDto>>(EffectivenessBindings()));
        stub.On(nameof(ICalculoConfiguracionRepository.ObtenerSnapshotRuntimeAsync), _ => Task.FromResult(FullEffectivenessSnapshot()));
        var service = new VersionedCalculationRuntimeService(repository, new DbDrivenCalculationRuntimeFactory(repository));
        string definition = EffectivenessDefinition(catalogs);
        string answers = JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["escala_preventivo"] = scale, ["escala_detectivo"] = scale, ["escala_correctivo"] = scale
        });
        IReadOnlyDictionary<string, bool> presence = new Dictionary<string, bool>
        {
            [InstitutionalCalculationContextKeys.PreventiveControl] = true,
            [InstitutionalCalculationContextKeys.DetectiveControl] = true,
            [InstitutionalCalculationContextKeys.CorrectiveControl] = true
        };

        GovernedCalculationResult result = await service.CalculateAsync(63, definition, answers, presence);

        Assert.True(result.IsGoverned);
        Assert.True(result.Evaluation!.Success, string.Join("; ", result.Evaluation.Errors.Select(error => error.Message)));
        Assert.Equal(expectedLevel, result.Evaluation.Values["nivel_control_preventivo"]);
        Assert.Equal(expectedLevel, result.Evaluation.Values["nivel_control_detectivo"]);
        Assert.Equal(expectedLevel, result.Evaluation.Values["nivel_control_correctivo"]);
        Assert.Equal(expectedPercentage, Convert.ToDouble(result.Evaluation.Values["porcentaje_control_preventivo"]), 10);
        Assert.Equal(expectedPercentage, Convert.ToDouble(result.Evaluation.Values["porcentaje_control_detectivo"]), 10);
        Assert.Equal(expectedPercentage, Convert.ToDouble(result.Evaluation.Values["porcentaje_control_correctivo"]), 10);
        Assert.Equal(expectedPercentage, Convert.ToDouble(result.Evaluation.Values["efectividad_total_ponderada"]), 10);

        GovernedCalculationResult mixed = await service.CalculateAsync(63, definition,
            """{"escala_preventivo":"Moderado","escala_detectivo":"Razonable","escala_correctivo":"Parcialmente Efectivo"}""", presence);
        Assert.True(mixed.Evaluation!.Success, string.Join("; ", mixed.Evaluation.Errors.Select(error => error.Message)));
        Assert.Equal(0.715d, Convert.ToDouble(mixed.Evaluation.Values["efectividad_total_ponderada"]), 10);

        IReadOnlyDictionary<string, bool> noControls = new Dictionary<string, bool>
        {
            [InstitutionalCalculationContextKeys.PreventiveControl] = false,
            [InstitutionalCalculationContextKeys.DetectiveControl] = false,
            [InstitutionalCalculationContextKeys.CorrectiveControl] = false
        };
        GovernedCalculationResult empty = await service.CalculateAsync(63, definition,
            """{"escala_preventivo":"","escala_detectivo":"","escala_correctivo":""}""", noControls);
        Assert.True(empty.Evaluation!.Success, string.Join("; ", empty.Evaluation.Errors.Select(error => error.Message)));
        Assert.Equal(string.Empty, empty.Evaluation.Values["efectividad_total_ponderada"]);
    }

    [Theory]
    [InlineData("0", 0d, 0d)]
    [InlineData("1", 1d, 0d)]
    [InlineData("2", 2d, 0.3d)]
    [InlineData("3", 3d, 0.5d)]
    [InlineData("4", 4d, 0.85d)]
    [InlineData("5", 5d, 0.9d)]
    [InlineData("INEXISTENTE", 0d, 0d)]
    [InlineData("INEFECTIVO", 1d, 0d)]
    [InlineData("RAZONABLE", 2d, 0.3d)]
    [InlineData("PARCIALMENTE_EFECTIVO", 3d, 0.5d)]
    [InlineData("MODERADO", 4d, 0.85d)]
    [InlineData("ALTA_EFECTIVIDAD", 5d, 0.9d)]
    [InlineData("Es inefectivo", 1d, 0d)]
    public async Task Calculate_F03ThroughF09NormalizesCaptureCodesCanonicalKeysAndAuthorizedAlias(
        string inputValue, double expectedLevel, double expectedPercentage)
    {
        CatalogSnapshot[] catalogs =
        [
            EffectivenessCatalog("CAT_EFECTIVIDAD_ESCALA", includeNumericValues: null),
            EffectivenessCatalog("CAT_EFECTIVIDAD_NIVEL", includeNumericValues: true),
            EffectivenessCatalog("CAT_EFECTIVIDAD_PORCENTAJE", includeNumericValues: false)
        ];
        ICalculoConfiguracionRepository repository = InterfaceStub.Create<ICalculoConfiguracionRepository>(out InterfaceStub stub);
        stub.On(nameof(ICalculoConfiguracionRepository.ListarFormulaBindingsPorVersionFormularioAsync), _ =>
            Task.FromResult<IReadOnlyList<FormulaBindingDto>>(EffectivenessBindings()));
        stub.On(nameof(ICalculoConfiguracionRepository.ObtenerSnapshotRuntimeAsync), _ => Task.FromResult(FullEffectivenessSnapshot()));
        var service = new VersionedCalculationRuntimeService(repository, new DbDrivenCalculationRuntimeFactory(repository));
        string definition = EffectivenessDefinition(catalogs);
        string answers = JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["escala_preventivo"] = inputValue,
            ["escala_detectivo"] = inputValue,
            ["escala_correctivo"] = inputValue
        });
        IReadOnlyDictionary<string, bool> allPresent = new Dictionary<string, bool>
        {
            [InstitutionalCalculationContextKeys.PreventiveControl] = true,
            [InstitutionalCalculationContextKeys.DetectiveControl] = true,
            [InstitutionalCalculationContextKeys.CorrectiveControl] = true
        };

        GovernedCalculationResult result = await service.CalculateAsync(63, definition, answers, allPresent);

        Assert.True(result.IsGoverned);
        Assert.True(result.Evaluation!.Success, string.Join("; ", result.Evaluation.Errors.Select(error => error.Message)));
        Assert.Equal(expectedLevel, result.Evaluation.Values["nivel_control_preventivo"]);
        Assert.Equal(expectedLevel, result.Evaluation.Values["nivel_control_detectivo"]);
        Assert.Equal(expectedLevel, result.Evaluation.Values["nivel_control_correctivo"]);
        Assert.Equal(expectedPercentage, Convert.ToDouble(result.Evaluation.Values["porcentaje_control_preventivo"]), 10);
        Assert.Equal(expectedPercentage, Convert.ToDouble(result.Evaluation.Values["porcentaje_control_detectivo"]), 10);
        Assert.Equal(expectedPercentage, Convert.ToDouble(result.Evaluation.Values["porcentaje_control_correctivo"]), 10);
        Assert.Equal(expectedPercentage, Convert.ToDouble(result.Evaluation.Values["efectividad_total_ponderada"]), 10);
    }

    [Fact]
    public async Task Calculate_F03ThroughF09HandlesCombinedCaptureCodesAndControlStateDistinction()
    {
        CatalogSnapshot[] catalogs =
        [
            EffectivenessCatalog("CAT_EFECTIVIDAD_ESCALA", includeNumericValues: null),
            EffectivenessCatalog("CAT_EFECTIVIDAD_NIVEL", includeNumericValues: true),
            EffectivenessCatalog("CAT_EFECTIVIDAD_PORCENTAJE", includeNumericValues: false)
        ];
        ICalculoConfiguracionRepository repository = InterfaceStub.Create<ICalculoConfiguracionRepository>(out InterfaceStub stub);
        stub.On(nameof(ICalculoConfiguracionRepository.ListarFormulaBindingsPorVersionFormularioAsync), _ =>
            Task.FromResult<IReadOnlyList<FormulaBindingDto>>(EffectivenessBindings()));
        stub.On(nameof(ICalculoConfiguracionRepository.ObtenerSnapshotRuntimeAsync), _ => Task.FromResult(FullEffectivenessSnapshot()));
        var service = new VersionedCalculationRuntimeService(repository, new DbDrivenCalculationRuntimeFactory(repository));
        string definition = EffectivenessDefinition(catalogs);
        IReadOnlyDictionary<string, bool> allPresent = new Dictionary<string, bool>
        {
            [InstitutionalCalculationContextKeys.PreventiveControl] = true,
            [InstitutionalCalculationContextKeys.DetectiveControl] = true,
            [InstitutionalCalculationContextKeys.CorrectiveControl] = true
        };
        IReadOnlyDictionary<string, bool> nonePresent = new Dictionary<string, bool>
        {
            [InstitutionalCalculationContextKeys.PreventiveControl] = false,
            [InstitutionalCalculationContextKeys.DetectiveControl] = false,
            [InstitutionalCalculationContextKeys.CorrectiveControl] = false
        };

        // Combined real capture codes: preventivo="4" (0.85), detectivo="2" (0.30), correctivo="3" (0.50) => 0.715
        GovernedCalculationResult combined = await service.CalculateAsync(
            63, definition, """{"escala_preventivo":"4","escala_detectivo":"2","escala_correctivo":"3"}""", allPresent);
        Assert.True(combined.Evaluation!.Success, string.Join("; ", combined.Evaluation.Errors.Select(error => error.Message)));
        Assert.Equal(4d, combined.Evaluation.Values["nivel_control_preventivo"]);
        Assert.Equal(2d, combined.Evaluation.Values["nivel_control_detectivo"]);
        Assert.Equal(3d, combined.Evaluation.Values["nivel_control_correctivo"]);
        Assert.Equal(0.85d, Convert.ToDouble(combined.Evaluation.Values["porcentaje_control_preventivo"]), 10);
        Assert.Equal(0.30d, Convert.ToDouble(combined.Evaluation.Values["porcentaje_control_detectivo"]), 10);
        Assert.Equal(0.50d, Convert.ToDouble(combined.Evaluation.Values["porcentaje_control_correctivo"]), 10);
        Assert.Equal(0.715d, Convert.ToDouble(combined.Evaluation.Values["efectividad_total_ponderada"]), 10);

        // Absent control => F03/F04="" and F09="" (NOT numeric 0)
        GovernedCalculationResult absentControl = await service.CalculateAsync(
            63, definition, """{"escala_preventivo":"","escala_detectivo":"","escala_correctivo":""}""", nonePresent);
        Assert.True(absentControl.Evaluation!.Success);
        Assert.Equal(string.Empty, absentControl.Evaluation.Values["nivel_control_preventivo"]);
        Assert.Equal(string.Empty, absentControl.Evaluation.Values["porcentaje_control_preventivo"]);
        Assert.Equal(string.Empty, absentControl.Evaluation.Values["efectividad_total_ponderada"]);

        // Present control with scale "0" (Inexistente) => numeric 0 for F03, F04 and F09 (NOT "")
        GovernedCalculationResult inexistentControl = await service.CalculateAsync(
            63, definition, """{"escala_preventivo":"0","escala_detectivo":"","escala_correctivo":""}""",
            new Dictionary<string, bool>
            {
                [InstitutionalCalculationContextKeys.PreventiveControl] = true,
                [InstitutionalCalculationContextKeys.DetectiveControl] = false,
                [InstitutionalCalculationContextKeys.CorrectiveControl] = false
            });
        Assert.True(inexistentControl.Evaluation!.Success);
        Assert.Equal(0d, inexistentControl.Evaluation.Values["nivel_control_preventivo"]);
        Assert.Equal(0d, inexistentControl.Evaluation.Values["porcentaje_control_preventivo"]);
        Assert.Equal(0d, inexistentControl.Evaluation.Values["efectividad_total_ponderada"]);

        // Present control with empty scale "" => F03/F04 remain "" (NOT converted to 0), F09 evaluates to numeric 0
        GovernedCalculationResult presentWithEmptyScale = await service.CalculateAsync(
            63, definition, """{"escala_preventivo":"","escala_detectivo":"","escala_correctivo":""}""",
            new Dictionary<string, bool>
            {
                [InstitutionalCalculationContextKeys.PreventiveControl] = true,
                [InstitutionalCalculationContextKeys.DetectiveControl] = false,
                [InstitutionalCalculationContextKeys.CorrectiveControl] = false
            });
        Assert.True(presentWithEmptyScale.Evaluation!.Success);
        Assert.Equal(string.Empty, presentWithEmptyScale.Evaluation.Values["nivel_control_preventivo"]);
        Assert.Equal(string.Empty, presentWithEmptyScale.Evaluation.Values["porcentaje_control_preventivo"]);
        Assert.Equal(0d, presentWithEmptyScale.Evaluation.Values["efectividad_total_ponderada"]);
    }

    [Theory]
    [InlineData("6")]
    [InlineData("99")]
    [InlineData("Desconocido")]
    [InlineData("es inefectivo")]
    public async Task Calculate_F03ThroughF09RejectsUnknownEffectivenessInputsBeforeIfError(string invalidValue)
    {
        CatalogSnapshot[] catalogs =
        [
            EffectivenessCatalog("CAT_EFECTIVIDAD_ESCALA", includeNumericValues: null),
            EffectivenessCatalog("CAT_EFECTIVIDAD_NIVEL", includeNumericValues: true),
            EffectivenessCatalog("CAT_EFECTIVIDAD_PORCENTAJE", includeNumericValues: false)
        ];
        ICalculoConfiguracionRepository repository = InterfaceStub.Create<ICalculoConfiguracionRepository>(out InterfaceStub stub);
        stub.On(nameof(ICalculoConfiguracionRepository.ListarFormulaBindingsPorVersionFormularioAsync), _ =>
            Task.FromResult<IReadOnlyList<FormulaBindingDto>>(EffectivenessBindings()));
        stub.On(nameof(ICalculoConfiguracionRepository.ObtenerSnapshotRuntimeAsync), _ => Task.FromResult(FullEffectivenessSnapshot()));
        var service = new VersionedCalculationRuntimeService(repository, new DbDrivenCalculationRuntimeFactory(repository));
        string definition = EffectivenessDefinition(catalogs);
        string answers = JsonSerializer.Serialize(new Dictionary<string, string> { ["escala_preventivo"] = invalidValue });

        GovernedCalculationResult result = await service.CalculateAsync(63, definition, answers);

        Assert.True(result.IsGoverned);
        Assert.False(result.Evaluation!.Success);
        Assert.Contains(result.Evaluation.Errors, e => e.Field == "escala_preventivo" && e.Code == FormulaErrorCode.FORMULA_REFERENCE_UNKNOWN);
    }

    [Fact]
    public void EvaluateGoverned_FailsClosedOnMissingOrAmbiguousRequiredEffectivenessCatalogAndPreservesNonEffectivenessFormulas()
    {
        var engine = new FormulaEngine();
        var registry = new InMemoryFunctionRegistry(NativeFunctionCatalog.CreateDefaultDefinitions());
        var f03Binding = new GovernedFormulaBinding(
            "nivel_control_preventivo", "F03", 1,
            "IFERROR(LOOKUP(\"CAT_EFECTIVIDAD_NIVEL\",escala_preventivo,\"NUMBER\"),\"\")",
            "DECIMAL", "PUBLISHED", "ACTIVE", Hash());
        const string f03Def = """{"secciones":[{"campos":[{"clave":"escala_preventivo"},{"clave":"nivel_control_preventivo"}]}]}""";

        // Missing required effectiveness catalog in lookup => fails closed BEFORE IFERROR!
        var missingOptions = new FormulaRuntimeOptions(registry, Lookup: new CatalogCalculationLookup([]));
        FormulaEvaluationResult missing = engine.EvaluateGoverned(f03Def, """{"escala_preventivo":"2"}""", [f03Binding], missingOptions);
        Assert.False(missing.Success);
        Assert.Contains(missing.Errors, e => e.Field == "escala_preventivo" && e.Code == FormulaErrorCode.FORMULA_REFERENCE_UNKNOWN);

        // Ambiguous required effectiveness catalog => fails closed BEFORE IFERROR!
        var ambiguousCatalog = new CatalogSnapshot("CAT_EFECTIVIDAD_NIVEL", true,
        [
            new CatalogElement(1, "Razonable", "2", 1, true),
            new CatalogElement(2, "RAZONABLE", "2", 2, true)
        ]);
        var ambiguousOptions = new FormulaRuntimeOptions(registry, Lookup: new CatalogCalculationLookup([ambiguousCatalog]));
        FormulaEvaluationResult ambiguous = engine.EvaluateGoverned(f03Def, """{"escala_preventivo":"2"}""", [f03Binding], ambiguousOptions);
        Assert.False(ambiguous.Success);
        Assert.Contains(ambiguous.Errors, e => e.Field == "escala_preventivo" && e.Code == FormulaErrorCode.FORMULA_REFERENCE_UNKNOWN);

        // Non-effectiveness governed formula (F01) without any CAT_EFECTIVIDAD_* catalog => succeeds cleanly!
        var f01Binding = new GovernedFormulaBinding(
            "valor_riesgo_inherente", "F01", 1,
            "IF((frecuencia+impacto-1)=-1,\"\",frecuencia+impacto-1)",
            "DECIMAL", "PUBLISHED", "ACTIVE", Hash());
        const string f01Def = """{"secciones":[{"campos":[{"clave":"frecuencia_inherente"},{"clave":"impacto_inherente"},{"clave":"valor_riesgo_inherente"}]}]}""";
        FormulaEvaluationResult f01Result = engine.EvaluateGoverned(
            f01Def, """{"frecuencia_inherente":4,"impacto_inherente":3}""", [f01Binding], missingOptions);
        Assert.True(f01Result.Success, string.Join("; ", f01Result.Errors.Select(e => e.Message)));
        Assert.Equal(6d, f01Result.Values["valor_riesgo_inherente"]);
    }

    [Theory]
    [InlineData(0, 0d, 0d)]
    [InlineData(1, 1d, 0d)]
    [InlineData(2, 2d, 0.30d)]
    [InlineData(3, 3d, 0.50d)]
    [InlineData(4, 4d, 0.85d)]
    [InlineData(5, 5d, 0.90d)]
    public async Task Calculate_F03ThroughF09NormalizesNumericCaptureCodesIdenticallyToTextualCodes(
        int numericCode, double expectedLevel, double expectedPercent)
    {
        CatalogSnapshot[] catalogs =
        [
            EffectivenessCatalog("CAT_EFECTIVIDAD_ESCALA", includeNumericValues: null),
            EffectivenessCatalog("CAT_EFECTIVIDAD_NIVEL", includeNumericValues: true),
            EffectivenessCatalog("CAT_EFECTIVIDAD_PORCENTAJE", includeNumericValues: false)
        ];
        ICalculoConfiguracionRepository repository = InterfaceStub.Create<ICalculoConfiguracionRepository>(out InterfaceStub stub);
        stub.On(nameof(ICalculoConfiguracionRepository.ListarFormulaBindingsPorVersionFormularioAsync), _ =>
            Task.FromResult<IReadOnlyList<FormulaBindingDto>>(EffectivenessBindings()));
        stub.On(nameof(ICalculoConfiguracionRepository.ObtenerSnapshotRuntimeAsync), _ => Task.FromResult(FullEffectivenessSnapshot()));
        var service = new VersionedCalculationRuntimeService(repository, new DbDrivenCalculationRuntimeFactory(repository));
        string definition = EffectivenessDefinition(catalogs);
        string numericJson = $"{{\"escala_preventivo\":{numericCode},\"escala_detectivo\":{numericCode},\"escala_correctivo\":{numericCode}}}";
        string textualJson = $"{{\"escala_preventivo\":\"{numericCode}\",\"escala_detectivo\":\"{numericCode}\",\"escala_correctivo\":\"{numericCode}\"}}";
        IReadOnlyDictionary<string, bool> allPresent = new Dictionary<string, bool>
        {
            [InstitutionalCalculationContextKeys.PreventiveControl] = true,
            [InstitutionalCalculationContextKeys.DetectiveControl] = true,
            [InstitutionalCalculationContextKeys.CorrectiveControl] = true
        };

        GovernedCalculationResult numericResult = await service.CalculateAsync(63, definition, numericJson, allPresent);
        GovernedCalculationResult textualResult = await service.CalculateAsync(63, definition, textualJson, allPresent);

        Assert.True(numericResult.IsGoverned);
        Assert.True(textualResult.IsGoverned);
        Assert.True(numericResult.Evaluation!.Success, string.Join("; ", numericResult.Evaluation.Errors.Select(e => e.Message)));
        Assert.True(textualResult.Evaluation!.Success, string.Join("; ", textualResult.Evaluation.Errors.Select(e => e.Message)));
        Assert.Equal(expectedLevel, Convert.ToDouble(numericResult.Evaluation.Values["nivel_control_preventivo"]));
        Assert.Equal(expectedPercent, Convert.ToDouble(numericResult.Evaluation.Values["porcentaje_control_preventivo"]), 10);
        Assert.Equal(expectedLevel, Convert.ToDouble(numericResult.Evaluation.Values["nivel_control_detectivo"]));
        Assert.Equal(expectedPercent, Convert.ToDouble(numericResult.Evaluation.Values["porcentaje_control_detectivo"]), 10);
        Assert.Equal(expectedLevel, Convert.ToDouble(numericResult.Evaluation.Values["nivel_control_correctivo"]));
        Assert.Equal(expectedPercent, Convert.ToDouble(numericResult.Evaluation.Values["porcentaje_control_correctivo"]), 10);
        Assert.Equal(expectedPercent, Convert.ToDouble(numericResult.Evaluation.Values["efectividad_total_ponderada"]), 10);
        Assert.Equal(textualResult.Evaluation.Values["efectividad_total_ponderada"], numericResult.Evaluation.Values["efectividad_total_ponderada"]);
    }

    [Fact]
    public async Task Calculate_F03ThroughF09CombinedNumericCodesAndOutOfContractNumericRejection()
    {
        CatalogSnapshot[] catalogs =
        [
            EffectivenessCatalog("CAT_EFECTIVIDAD_ESCALA", includeNumericValues: null),
            EffectivenessCatalog("CAT_EFECTIVIDAD_NIVEL", includeNumericValues: true),
            EffectivenessCatalog("CAT_EFECTIVIDAD_PORCENTAJE", includeNumericValues: false)
        ];
        ICalculoConfiguracionRepository repository = InterfaceStub.Create<ICalculoConfiguracionRepository>(out InterfaceStub stub);
        stub.On(nameof(ICalculoConfiguracionRepository.ListarFormulaBindingsPorVersionFormularioAsync), _ =>
            Task.FromResult<IReadOnlyList<FormulaBindingDto>>(EffectivenessBindings()));
        stub.On(nameof(ICalculoConfiguracionRepository.ObtenerSnapshotRuntimeAsync), _ => Task.FromResult(FullEffectivenessSnapshot()));
        var service = new VersionedCalculationRuntimeService(repository, new DbDrivenCalculationRuntimeFactory(repository));
        string definition = EffectivenessDefinition(catalogs);
        IReadOnlyDictionary<string, bool> allPresent = new Dictionary<string, bool>
        {
            [InstitutionalCalculationContextKeys.PreventiveControl] = true,
            [InstitutionalCalculationContextKeys.DetectiveControl] = true,
            [InstitutionalCalculationContextKeys.CorrectiveControl] = true
        };

        // Combined numeric capture codes 4 / 2 / 3 -> 0.85*0.70 + 0.30*0.15 + 0.50*0.15 = 0.715
        const string originalJson = """{"escala_preventivo":4,"escala_detectivo":2,"escala_correctivo":3}""";
        GovernedCalculationResult combined = await service.CalculateAsync(63, definition, originalJson, allPresent);
        Assert.True(combined.IsGoverned);
        Assert.True(combined.Evaluation!.Success, string.Join("; ", combined.Evaluation.Errors.Select(e => e.Message)));
        Assert.Equal(4d, Convert.ToDouble(combined.Evaluation.Values["nivel_control_preventivo"]));
        Assert.Equal(0.85d, Convert.ToDouble(combined.Evaluation.Values["porcentaje_control_preventivo"]), 10);
        Assert.Equal(2d, Convert.ToDouble(combined.Evaluation.Values["nivel_control_detectivo"]));
        Assert.Equal(0.30d, Convert.ToDouble(combined.Evaluation.Values["porcentaje_control_detectivo"]), 10);
        Assert.Equal(3d, Convert.ToDouble(combined.Evaluation.Values["nivel_control_correctivo"]));
        Assert.Equal(0.50d, Convert.ToDouble(combined.Evaluation.Values["porcentaje_control_correctivo"]), 10);
        Assert.Equal(0.715d, Convert.ToDouble(combined.Evaluation.Values["efectividad_total_ponderada"]), 10);
        // Original JSON string is preserved untouched
        Assert.Equal("""{"escala_preventivo":4,"escala_detectivo":2,"escala_correctivo":3}""", originalJson);

        // Out-of-contract numeric values MUST fail closed BEFORE IFERROR
        foreach (string rawInvalid in new[] { "-1", "6", "99", "2.5", "2.0" })
        {
            GovernedCalculationResult invalid = await service.CalculateAsync(
                63, definition, $"{{\"escala_preventivo\":{rawInvalid}}}");
            Assert.True(invalid.IsGoverned);
            Assert.False(invalid.Evaluation!.Success, $"Expected numeric input {rawInvalid} to fail closed.");
            Assert.Contains(invalid.Evaluation.Errors, e => e.Field == "escala_preventivo" && e.Code == FormulaErrorCode.FORMULA_REFERENCE_UNKNOWN);
        }
    }

    [Fact]
    public async Task Calculate_PublishedCompositeFunctionAndDecimalParameterWithPinnedDependenciesReturns8Point50()
    {
        const string definitionWithLiteral = """
            {
              "secciones":[{"campos":[{"clave":"resultado_conjunto","tipo":"formula","formulaModo":"central","formulaVersionId":51,"formulaCodigo":"UAT_N5_FORMULA_02","formulaVersion":1}]}],
              "runtimeCalculo":{"funciones":{"UAT_N5_FUNCION_01":1},"parametros":{"UAT_N5_PARAMETRO_01":1},"catalogos":{}},
              "catalogos":[]
            }
            """;
        const string definitionWithFieldInput = """
            {
              "secciones":[{"campos":[{"clave":"entrada_base","tipo":"numero"},{"clave":"resultado_conjunto","tipo":"formula","formulaModo":"central","formulaVersionId":52,"formulaCodigo":"UAT_N5_FORMULA_02_INPUT","formulaVersion":1}]}],
              "runtimeCalculo":{"funciones":{"UAT_N5_FUNCION_01":1},"parametros":{"UAT_N5_PARAMETRO_01":1},"catalogos":{}},
              "catalogos":[]
            }
            """;
        const string definitionMissingParameterPin = """
            {
              "secciones":[{"campos":[{"clave":"resultado_conjunto","tipo":"formula","formulaModo":"central","formulaVersionId":51,"formulaCodigo":"UAT_N5_FORMULA_02","formulaVersion":1}]}],
              "runtimeCalculo":{"funciones":{"UAT_N5_FUNCION_01":1},"parametros":{},"catalogos":{}},
              "catalogos":[]
            }
            """;

        var snapshot = new CalculationConfigurationSnapshotDto
        {
            Funciones =
            [
                new FuncionDto { Id = 41, Codigo = "UAT_N5_FUNCION_01", Nombre = "Doble de un valor", Categoria = "CALCULO", Estado = "ACTIVE", VersionRow = 4 }
            ],
            VersionesFuncion =
            [
                new FuncionVersionDto
                {
                    Id = 41, FuncionId = 41, Version = 1, Tipo = "COMPOSITE", TipoResultado = "DECIMAL",
                    DefinicionDsl = "x*2", HandlerKey = null, MinArity = 1, MaxArity = 1,
                    Estado = "PUBLISHED", Hash = "1baefa8f0fe75321676325b177fff85b9cb9f6d882be3b6a7c97557efdb492c4", VersionRow = 4
                },
                new FuncionVersionDto
                {
                    Id = 42, FuncionId = 41, Version = 2, Tipo = "COMPOSITE", TipoResultado = "DECIMAL",
                    DefinicionDsl = "x*5", HandlerKey = null, MinArity = 1, MaxArity = 1,
                    Estado = "DRAFT", Hash = Hash(), VersionRow = 1
                }
            ],
            ArgumentosFuncion =
            [
                new FuncionArgumentoDto
                {
                    Id = 4101, FuncionVersionId = 41, Posicion = 1, Codigo = "X", Nombre = "X",
                    Tipo = "DECIMAL", Requerido = true, Variadic = false
                },
                new FuncionArgumentoDto
                {
                    Id = 4201, FuncionVersionId = 42, Posicion = 1, Codigo = "X", Nombre = "X",
                    Tipo = "DECIMAL", Requerido = true, Variadic = false
                }
            ],
            Parametros =
            [
                new ParametroDto { Id = 21, Codigo = "UAT_N5_PARAMETRO_01", Nombre = "Parámetro UAT", Tipo = "DECIMAL", Estado = "ACTIVE", VersionRow = 5 }
            ],
            VersionesParametro =
            [
                new ParametroVersionDto
                {
                    Id = 21, ParametroId = 21, Version = 1, Tipo = "DECIMAL", ValorDecimal = 0.50m,
                    Estado = "PUBLISHED", Hash = "d4743c321bd1f7551f3fef4e75835292c3605185ddbdb526c307a0a646bf7455", VersionRow = 5
                },
                new ParametroVersionDto
                {
                    Id = 22, ParametroId = 21, Version = 2, Tipo = "DECIMAL", ValorDecimal = 0.99m,
                    Estado = "DRAFT", Hash = Hash(), VersionRow = 1
                }
            ]
        };

        ICalculoConfiguracionRepository repository = InterfaceStub.Create<ICalculoConfiguracionRepository>(out InterfaceStub stub);
        stub.On(nameof(ICalculoConfiguracionRepository.ListarFormulaBindingsPorVersionFormularioAsync), args =>
        {
            long versionFormularioId = (long)args[0]!;
            FormulaBindingDto binding = versionFormularioId == 902
                ? new FormulaBindingDto
                {
                    VersionFormularioId = 902, CampoClave = "resultado_conjunto", FormulaVersionId = 52,
                    FormulaCodigo = "UAT_N5_FORMULA_02_INPUT", FormulaVersion = 1,
                    Expresion = "UAT_N5_FUNCION_01(entrada_base)+UAT_N5_PARAMETRO_01", TipoResultado = "DECIMAL",
                    EstadoVersion = "PUBLISHED", EstadoFormula = "ACTIVE", Hash = Hash()
                }
                : new FormulaBindingDto
                {
                    VersionFormularioId = 901, CampoClave = "resultado_conjunto", FormulaVersionId = 51,
                    FormulaCodigo = "UAT_N5_FORMULA_02", FormulaVersion = 1,
                    Expresion = "UAT_N5_FUNCION_01(4)+UAT_N5_PARAMETRO_01", TipoResultado = "DECIMAL",
                    EstadoVersion = "PUBLISHED", EstadoFormula = "ACTIVE", Hash = Hash()
                };
            return Task.FromResult<IReadOnlyList<FormulaBindingDto>>([binding]);
        });
        stub.On(nameof(ICalculoConfiguracionRepository.ObtenerSnapshotRuntimeAsync), _ => Task.FromResult(snapshot));

        var service = new VersionedCalculationRuntimeService(repository, new DbDrivenCalculationRuntimeFactory(repository));

        GovernedCalculationResult literalResult = await service.CalculateAsync(901, definitionWithLiteral, "{}");
        Assert.True(literalResult.IsGoverned);
        Assert.True(literalResult.Evaluation!.Success, string.Join("; ", literalResult.Evaluation.Errors.Select(e => e.Message)));
        Assert.Equal(8.50d, Convert.ToDouble(literalResult.Evaluation.Values["resultado_conjunto"], CultureInfo.InvariantCulture), 10);

        GovernedCalculationResult inputResult = await service.CalculateAsync(902, definitionWithFieldInput, """{"entrada_base":4}""");
        Assert.True(inputResult.IsGoverned);
        Assert.True(inputResult.Evaluation!.Success, string.Join("; ", inputResult.Evaluation.Errors.Select(e => e.Message)));
        Assert.Equal(8.50d, Convert.ToDouble(inputResult.Evaluation.Values["resultado_conjunto"], CultureInfo.InvariantCulture), 10);

        InvalidOperationException unpinnedError = await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.CalculateAsync(901, definitionMissingParameterPin, "{}"));
        Assert.Equal("resultado_conjunto: Referencia desconocida 'UAT_N5_PARAMETRO_01'.", unpinnedError.Message);
    }

    [Fact]
    public async Task FormularioValidador_RejectsCalculationCatalogOnCaptureFieldWhilePreservingRuntimeSnapshot()
    {
        var validador = new FormularioValidador();
        const string invalidCaptureBinding = """
            {
              "secciones":[{"clave":"s1","titulo":"Sección 1","campos":[{"clave":"campo_custom","etiqueta":"Campo","tipo":"selector-catalogo","codigoCatalogo":"CAT_NIVEL_RIESGO"}]}],
              "catalogos":[{"codigo":"CAT_NIVEL_RIESGO","nombre":"Nivel de Riesgo","elementos":[{"codigo":"1","valor":"Riesgo no significativo","orden":1}],"metadatosOriginales":{"rolSemantico":"CALCULO"}}]
            }
            """;
        const string validCaptureWithCalculationSnapshot = """
            {
              "secciones":[{"clave":"s1","titulo":"Sección 1","campos":[{"clave":"campo_custom","etiqueta":"Campo","tipo":"selector-catalogo","codigoCatalogo":"MR_TIPO_RIESGO"}]}],
              "catalogos":[
                {"codigo":"MR_TIPO_RIESGO","nombre":"Tipo de riesgo","elementos":[{"codigo":"1","valor":"Operativo","orden":1}]},
                {"codigo":"CAT_NIVEL_RIESGO","nombre":"Nivel de Riesgo","elementos":[{"codigo":"1","valor":"Riesgo no significativo","orden":1}],"metadatosOriginales":{"rolSemantico":"CALCULO"}}
              ]
            }
            """;

        FormularioDefinitionValidationResult invalid = await validador.ValidarDefinicionPublicableAsync(invalidCaptureBinding);
        Assert.False(invalid.Valido);
        Assert.Contains(invalid.Errores, e => e.Campo == "campo_custom" && e.Mensaje.Contains("rol semántico de cálculo", StringComparison.OrdinalIgnoreCase));

        FormularioDefinitionValidationResult valid = await validador.ValidarDefinicionPublicableAsync(validCaptureWithCalculationSnapshot);
        Assert.True(valid.Valido, string.Join("; ", valid.Errores.Select(e => $"{e.Campo}: {e.Mensaje}")));
    }

    [Fact]
    public async Task Calculate_HistoricalPinnedResourcesRemainImmutableWhenNewerPublishedVersionsExist()
    {
        const string definitionPinnedToV1 = """
            {
              "secciones":[{"campos":[{"clave":"entrada_base","tipo":"numero"},{"clave":"resultado_historico","tipo":"formula","formulaModo":"central","formulaVersionId":51,"formulaCodigo":"UAT_N5_FORMULA_02","formulaVersion":1}]}],
              "runtimeCalculo":{"funciones":{"UAT_N5_FUNCION_01":1},"parametros":{"UAT_N5_PARAMETRO_01":1},"catalogos":{}},
              "catalogos":[]
            }
            """;
        var snapshotWithNewerPublishedV2 = new CalculationConfigurationSnapshotDto
        {
            Funciones =
            [
                new FuncionDto { Id = 41, Codigo = "UAT_N5_FUNCION_01", Nombre = "Doble de un valor", Categoria = "CALCULO", Estado = "ACTIVE", VersionRow = 5 }
            ],
            VersionesFuncion =
            [
                new FuncionVersionDto { Id = 41, FuncionId = 41, Version = 1, Tipo = "COMPOSITE", TipoResultado = "DECIMAL", DefinicionDsl = "x*2", MinArity = 1, MaxArity = 1, Estado = "PUBLISHED", Hash = Hash(), VersionRow = 4 },
                new FuncionVersionDto { Id = 42, FuncionId = 41, Version = 2, Tipo = "COMPOSITE", TipoResultado = "DECIMAL", DefinicionDsl = "x*10", MinArity = 1, MaxArity = 1, Estado = "PUBLISHED", Hash = Hash(), VersionRow = 2 }
            ],
            ArgumentosFuncion =
            [
                new FuncionArgumentoDto { Id = 4101, FuncionVersionId = 41, Posicion = 1, Codigo = "X", Nombre = "X", Tipo = "DECIMAL", Requerido = true, Variadic = false },
                new FuncionArgumentoDto { Id = 4201, FuncionVersionId = 42, Posicion = 1, Codigo = "X", Nombre = "X", Tipo = "DECIMAL", Requerido = true, Variadic = false }
            ],
            Parametros =
            [
                new ParametroDto { Id = 21, Codigo = "UAT_N5_PARAMETRO_01", Nombre = "Parámetro UAT", Tipo = "DECIMAL", Estado = "ACTIVE", VersionRow = 6 }
            ],
            VersionesParametro =
            [
                new ParametroVersionDto { Id = 21, ParametroId = 21, Version = 1, Tipo = "DECIMAL", ValorDecimal = 0.50m, Estado = "PUBLISHED", Hash = Hash(), VersionRow = 5 },
                new ParametroVersionDto { Id = 22, ParametroId = 21, Version = 2, Tipo = "DECIMAL", ValorDecimal = 9.00m, Estado = "PUBLISHED", Hash = Hash(), VersionRow = 2 }
            ]
        };

        ICalculoConfiguracionRepository repository = InterfaceStub.Create<ICalculoConfiguracionRepository>(out InterfaceStub stub);
        stub.On(nameof(ICalculoConfiguracionRepository.ListarFormulaBindingsPorVersionFormularioAsync), _ =>
            Task.FromResult<IReadOnlyList<FormulaBindingDto>>([new()
            {
                VersionFormularioId = 905, CampoClave = "resultado_historico", FormulaVersionId = 51,
                FormulaCodigo = "UAT_N5_FORMULA_02", FormulaVersion = 1,
                Expresion = "UAT_N5_FUNCION_01(entrada_base)+UAT_N5_PARAMETRO_01", TipoResultado = "DECIMAL",
                EstadoVersion = "PUBLISHED", EstadoFormula = "ACTIVE", Hash = Hash()
            }]));
        stub.On(nameof(ICalculoConfiguracionRepository.ObtenerSnapshotRuntimeAsync), _ => Task.FromResult(snapshotWithNewerPublishedV2));

        var service = new VersionedCalculationRuntimeService(repository, new DbDrivenCalculationRuntimeFactory(repository));
        GovernedCalculationResult result = await service.CalculateAsync(905, definitionPinnedToV1, """{"entrada_base":4}""");

        Assert.True(result.IsGoverned);
        Assert.True(result.Evaluation!.Success, string.Join("; ", result.Evaluation.Errors.Select(e => e.Message)));
        // Must still evaluate v1 (4*2 + 0.50 = 8.50), NOT v2 (4*10 + 9.00 = 49.00)
        Assert.Equal(8.50d, Convert.ToDouble(result.Evaluation.Values["resultado_historico"], CultureInfo.InvariantCulture), 10);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EnsureRuntimeCalculoForPublication_Block1OnlyFormWithInherentFormulas_MaterializesOrRepairsPinsPassesValidationAndEvaluates(
        bool includesIncompleteRuntime)
    {
        const string block1OnlyWithoutRuntime = """
            {
              "codigoFormulario": "MR_RH01",
              "nombreFormulario": "Formulario Bloque 1",
              "secciones": [{
                "clave": "bloque_1",
                "titulo": "1. Identificación y Riesgo Inherente",
                "campos": [
                  {"clave":"frecuencia_inherente","etiqueta":"Frecuencia inherente","tipo":"numero","obligatorio":true},
                  {"clave":"impacto_inherente","etiqueta":"Impacto inherente","tipo":"numero","obligatorio":true},
                  {"clave":"valor_riesgo_inherente","etiqueta":"Valor Riesgo Inherente","tipo":"formula","formulaModo":"central","formulaVersionId":101,"formulaCodigo":"F01_VRI","formulaVersion":1},
                  {"clave":"nivel_riesgo_inherente","etiqueta":"Nivel Riesgo Inherente","tipo":"formula","formulaModo":"central","formulaVersionId":102,"formulaCodigo":"F02_NIVEL_RI","formulaVersion":1}
                ]
              }],
              "catalogos": []
            }
            """;

        string definitionToPublish = includesIncompleteRuntime
            ? block1OnlyWithoutRuntime.Replace(
                "\"catalogos\": []",
                "\"runtimeCalculo\": {\"funciones\":{},\"parametros\":{},\"catalogos\":{}},\n              \"catalogos\": []",
                StringComparison.Ordinal)
            : block1OnlyWithoutRuntime;
        Assert.Equal(
            includesIncompleteRuntime,
            definitionToPublish.Contains("\"runtimeCalculo\"", StringComparison.Ordinal));

        CatalogSnapshot nivelRiesgoSnapshot = MatrizRiesgosCatalogoCanonico.CrearSnapshotNivelRiesgo();
        string expectedLevel7 = nivelRiesgoSnapshot.Elements.Single(e => e.Codigo == "7").Valor;
        string nivelHash = CatalogSnapshotHasher.Compute(nivelRiesgoSnapshot);

        CalculationConfigurationSnapshotDto snapshot = SnapshotWithLookup();
        IReadOnlyList<FormulaBindingDto> bindings =
        [
            new()
            {
                VersionFormularioId = 179, CampoClave = "valor_riesgo_inherente", FormulaVersionId = 101,
                FormulaCodigo = "F01_VRI", FormulaVersion = 1, Expresion = "frecuencia_inherente+impacto_inherente",
                TipoResultado = "INTEGER", EstadoVersion = "PUBLISHED", EstadoFormula = "ACTIVE", Hash = Hash()
            },
            new()
            {
                VersionFormularioId = 179, CampoClave = "nivel_riesgo_inherente", FormulaVersionId = 102,
                FormulaCodigo = "F02_NIVEL_RI", FormulaVersion = 1, Expresion = "LOOKUP(\"CAT_NIVEL_RIESGO\",valor_riesgo_inherente)",
                TipoResultado = "TEXT", EstadoVersion = "PUBLISHED", EstadoFormula = "ACTIVE", Hash = Hash()
            }
        ];

        ICalculoConfiguracionRepository repository = InterfaceStub.Create<ICalculoConfiguracionRepository>(out InterfaceStub stub);
        stub.On(nameof(ICalculoConfiguracionRepository.ListarFormulaBindingsPorVersionFormularioAsync), args =>
            Task.FromResult<IReadOnlyList<FormulaBindingDto>>((long)args[0]! == 179L ? bindings : []));
        stub.On(nameof(ICalculoConfiguracionRepository.ObtenerSnapshotRuntimeAsync), _ => Task.FromResult(snapshot));
        stub.On(nameof(ICalculoConfiguracionRepository.ObtenerPublicacionRecursoAsync), args =>
        {
            long versionId = (long)args[1]!;
            PersistedResourcePublication? pub = versionId == 102L
                ? new PersistedResourcePublication(202, "FORMULA", 102, "F02_NIVEL_RI", 1, Hash(), Hash(), [])
                : null;
            return Task.FromResult(pub);
        });
        stub.On(nameof(ICalculoConfiguracionRepository.ListarDependenciasPublicacionAsync), args =>
        {
            IReadOnlyList<DependenciaPublicadaDetalleDto> deps = (long)args[0]! == 202L
                ? [
                    new() { Tipo = "FUNCTION", Codigo = "LOOKUP", VersionId = 11, Version = 1, Hash = Hash() },
                    new() { Tipo = "CATALOG", Codigo = "CAT_NIVEL_RIESGO", VersionId = 50, Version = 1, Hash = nivelHash, RevisionCatalogoId = 501, RuntimeHash = nivelHash }
                  ]
                : [];
            return Task.FromResult(deps);
        });
        CatalogRevisionSnapshot exactNivelRevision = new(50, 501, 1, "CAT_NIVEL_RIESGO", nivelHash, nivelHash, nivelRiesgoSnapshot);
        stub.On(nameof(ICalculoConfiguracionRepository.ObtenerRevisionCatalogoPorIdAsync), args =>
            Task.FromResult<CatalogRevisionSnapshot?>(
                (long)args[0]! == exactNivelRevision.CatalogId && (long)args[1]! == exactNivelRevision.RevisionId
                    ? exactNivelRevision
                    : null));
        stub.On(nameof(ICalculoConfiguracionRepository.ListarRevisionesCatalogoPersistidasAsync), _ =>
            Task.FromResult<IReadOnlyList<CatalogRevisionSnapshot>>([]));

        var service = new VersionedCalculationRuntimeService(repository, new DbDrivenCalculationRuntimeFactory(repository));

        (string materializedJson, IReadOnlyList<FormulaDiagnostic> matErrors) =
            await service.EnsureRuntimeCalculoForPublicationAsync(179, definitionToPublish);

        Assert.Empty(matErrors);
        Assert.Single(stub.CallsTo(nameof(ICalculoConfiguracionRepository.ObtenerRevisionCatalogoPorIdAsync)));
        Assert.Empty(stub.CallsTo(nameof(ICalculoConfiguracionRepository.ListarRevisionesCatalogoPersistidasAsync)));
        Assert.Contains("\"runtimeCalculo\"", materializedJson, StringComparison.Ordinal);
        Assert.Contains("\"LOOKUP\":1", materializedJson, StringComparison.Ordinal);
        Assert.Contains("\"CAT_NIVEL_RIESGO\"", materializedJson, StringComparison.Ordinal);

        IReadOnlyList<FormulaDiagnostic> pubErrors = await service.ValidateForPublicationAsync(179, materializedJson);
        Assert.Empty(pubErrors);

        GovernedCalculationResult evalResult = await service.CalculateAsync(
            179,
            materializedJson,
            """{"frecuencia_inherente":3,"impacto_inherente":4}""");
        Assert.True(evalResult.IsGoverned);
        Assert.True(evalResult.Evaluation!.Success, string.Join("; ", evalResult.Evaluation.Errors.Select(e => e.Message)));
        Assert.Equal(7d, Convert.ToDouble(evalResult.Evaluation.Values["valor_riesgo_inherente"], CultureInfo.InvariantCulture), 10);
        Assert.Equal(expectedLevel7, evalResult.Evaluation.Values["nivel_riesgo_inherente"]?.ToString());

        // No-calculation form must NOT receive runtimeCalculo
        const string noCalcDefinition = """{"secciones":[{"clave":"s1","titulo":"S1","campos":[{"clave":"campo_libre","tipo":"texto"}]}],"catalogos":[]}""";
        (string unchangedJson, IReadOnlyList<FormulaDiagnostic> noCalcErrors) =
            await service.EnsureRuntimeCalculoForPublicationAsync(999, noCalcDefinition);
        Assert.Empty(noCalcErrors);
        Assert.Equal(noCalcDefinition, unchangedJson);
    }

    [Fact]
    public async Task EnsureRuntimeCalculoForPublication_RejectsMissingFieldDependencyAndUnpublishedFunction()
    {
        const string missingFieldDef = """
            {
              "secciones":[{"clave":"bloque_1","titulo":"Bloque 1","campos":[
                {"clave":"impacto_inherente","tipo":"numero"},
                {"clave":"valor_riesgo_inherente","tipo":"formula","formulaModo":"central","formulaVersionId":101,"formulaCodigo":"F01_VRI","formulaVersion":1}
              ]}],
              "catalogos":[]
            }
            """;
        const string unpublishedFnDef = """
            {
              "secciones":[{"clave":"bloque_1","titulo":"Bloque 1","campos":[
                {"clave":"entrada","tipo":"numero"},
                {"clave":"salida","tipo":"formula","formulaModo":"central","formulaVersionId":103,"formulaCodigo":"F_CUSTOM","formulaVersion":1}
              ]}],
              "catalogos":[]
            }
            """;

        var snapshotWithDraftFn = new CalculationConfigurationSnapshotDto
        {
            Funciones = [new FuncionDto { Id = 88, Codigo = "FN_DRAFT", Estado = "ACTIVE" }],
            VersionesFuncion = [new FuncionVersionDto
            {
                Id = 881, FuncionId = 88, Version = 1, Tipo = "COMPOSITE", TipoResultado = "DECIMAL",
                DefinicionDsl = "x*2", MinArity = 1, MaxArity = 1, Estado = "DRAFT", Hash = Hash()
            }],
            ArgumentosFuncion = [new FuncionArgumentoDto
            {
                Id = 8811, FuncionVersionId = 881, Posicion = 1, Codigo = "X", Nombre = "X", Tipo = "DECIMAL", Requerido = true
            }]
        };

        ICalculoConfiguracionRepository repository = InterfaceStub.Create<ICalculoConfiguracionRepository>(out InterfaceStub stub);
        stub.On(nameof(ICalculoConfiguracionRepository.ListarFormulaBindingsPorVersionFormularioAsync), args =>
        {
            long id = (long)args[0]!;
            IReadOnlyList<FormulaBindingDto> result = id == 180L
                ? [new()
                {
                    VersionFormularioId = 180, CampoClave = "valor_riesgo_inherente", FormulaVersionId = 101,
                    FormulaCodigo = "F01_VRI", FormulaVersion = 1, Expresion = "frecuencia_inherente+impacto_inherente",
                    TipoResultado = "INTEGER", EstadoVersion = "PUBLISHED", EstadoFormula = "ACTIVE", Hash = Hash()
                }]
                : [new()
                {
                    VersionFormularioId = 181, CampoClave = "salida", FormulaVersionId = 103,
                    FormulaCodigo = "F_CUSTOM", FormulaVersion = 1, Expresion = "FN_DRAFT(entrada)",
                    TipoResultado = "DECIMAL", EstadoVersion = "PUBLISHED", EstadoFormula = "ACTIVE", Hash = Hash()
                }];
            return Task.FromResult(result);
        });
        stub.On(nameof(ICalculoConfiguracionRepository.ObtenerSnapshotRuntimeAsync), _ => Task.FromResult(snapshotWithDraftFn));
        stub.On(nameof(ICalculoConfiguracionRepository.ObtenerPublicacionRecursoAsync), _ => Task.FromResult<PersistedResourcePublication?>(null));

        var service = new VersionedCalculationRuntimeService(repository, new DbDrivenCalculationRuntimeFactory(repository));

        (string mat180, IReadOnlyList<FormulaDiagnostic> mat180Errors) =
            await service.EnsureRuntimeCalculoForPublicationAsync(180, missingFieldDef);
        Assert.Empty(mat180Errors);
        IReadOnlyList<FormulaDiagnostic> pub180Errors = await service.ValidateForPublicationAsync(180, mat180);
        Assert.NotEmpty(pub180Errors);
        Assert.Contains(pub180Errors, e => e.Message.Contains("frecuencia_inherente", StringComparison.OrdinalIgnoreCase));

        (_, IReadOnlyList<FormulaDiagnostic> mat181Errors) =
            await service.EnsureRuntimeCalculoForPublicationAsync(181, unpublishedFnDef);
        Assert.NotEmpty(mat181Errors);
        Assert.Contains(mat181Errors, e => e.Message.Contains("FN_DRAFT", StringComparison.OrdinalIgnoreCase));
    }

    private static CalculationConfigurationSnapshotDto SnapshotWithLookup()
    {
        FunctionVersionDefinition lookup = NativeFunctionCatalog.CreateDefaultDefinitions().Single(function => function.Code == "LOOKUP");
        return new CalculationConfigurationSnapshotDto
        {
            Funciones = [new FuncionDto { Id = 1, Codigo = "LOOKUP", Estado = "ACTIVE" }],
            VersionesFuncion = [new FuncionVersionDto
            {
                Id = 11, FuncionId = 1, Version = 1, Tipo = lookup.Type, TipoResultado = lookup.ResultType,
                HandlerKey = lookup.HandlerKey, MinArity = lookup.MinArity, MaxArity = lookup.MaxArity, Estado = "PUBLISHED", Hash = Hash()
            }],
            ArgumentosFuncion = lookup.Arguments.Select(argument => new FuncionArgumentoDto
            {
                Id = argument.Position, FuncionVersionId = 11, Posicion = argument.Position, Codigo = argument.Code,
                Nombre = argument.Code, Tipo = argument.Type, Requerido = argument.Required, Variadic = argument.Variadic,
                ValorDefaultJson = argument.DefaultJson
            }).ToArray()
        };
    }

    private static IReadOnlyList<FormulaBindingDto> EffectivenessBindings() => InstitutionalFormulaDataset.All
        .Where(formula => formula.Number is >= 3 and <= 9)
        .Select((formula, index) => new FormulaBindingDto
        {
            VersionFormularioId = 63, CampoClave = formula.TargetField, FormulaVersionId = 100 + index,
            FormulaCodigo = formula.Code, FormulaVersion = 1, Expresion = formula.SemanticExpression,
            TipoResultado = formula.ResultType, EstadoVersion = "PUBLISHED", EstadoFormula = "ACTIVE", Hash = Hash()
        }).ToArray();

    private static string EffectivenessDefinition(IReadOnlyList<CatalogSnapshot> catalogs)
    {
        var catalogCodes = catalogs.ToDictionary(catalog => catalog.Code, CatalogSnapshotHasher.Compute, StringComparer.OrdinalIgnoreCase);
        return JsonSerializer.Serialize(new
        {
            secciones = new[]
            {
                new { campos = new[]
                {
                    new { clave = "escala_preventivo" }, new { clave = "escala_detectivo" }, new { clave = "escala_correctivo" },
                    new { clave = "nivel_control_preventivo" }, new { clave = "porcentaje_control_preventivo" },
                    new { clave = "nivel_control_detectivo" }, new { clave = "porcentaje_control_detectivo" },
                    new { clave = "nivel_control_correctivo" }, new { clave = "porcentaje_control_correctivo" },
                    new { clave = "efectividad_total_ponderada" }
                } }
            },
            catalogos = catalogs.Select(catalog => new
            {
                codigo = catalog.Code, activo = catalog.Active,
                elementos = catalog.Elements.Select(element => new { codigo = element.Codigo, valor = element.Valor, orden = element.Orden, activo = element.Activo })
            }),
            runtimeCalculo = new
            {
                funciones = NativeFunctionCatalog.FunctionCodes.ToDictionary(code => code, _ => 1),
                parametros = new Dictionary<string, int>
                {
                    ["PESO_PREVENTIVO"] = 1, ["PESO_DETECTIVO"] = 1, ["PESO_CORRECTIVO"] = 1
                },
                catalogos = catalogCodes
            }
        });
    }

    private static CatalogSnapshot EffectivenessCatalog(string code, bool? includeNumericValues)
    {
        string[] scales = ["Inexistente", "Inefectivo", "Razonable", "Parcialmente Efectivo", "Moderado", "Alta Efectividad"];
        string[] levels = ["0", "1", "2", "3", "4", "5"];
        string[] percentages = ["0", "0", "0.3", "0.5", "0.85", "0.9"];
        var elements = scales.Select((scale, index) => new CatalogElement(index + 1, scale,
            includeNumericValues is null ? scale : includeNumericValues.Value ? levels[index] : percentages[index], index + 1, true)).ToArray();
        return new CatalogSnapshot(code, true, elements);
    }

    private static CalculationConfigurationSnapshotDto FullEffectivenessSnapshot()
    {
        FunctionVersionDefinition[] definitions = NativeFunctionCatalog.CreateDefaultDefinitions().ToArray();
        var functionIds = definitions.Select((definition, index) => (definition.Code, Id: (long)index + 1)).ToDictionary(value => value.Code, value => value.Id, StringComparer.OrdinalIgnoreCase);
        var functionVersionIds = definitions.Select((definition, index) => (definition.Code, Id: (long)index + 101)).ToDictionary(value => value.Code, value => value.Id, StringComparer.OrdinalIgnoreCase);
        return new CalculationConfigurationSnapshotDto
        {
            Funciones = definitions.Select(definition => new FuncionDto { Id = functionIds[definition.Code], Codigo = definition.Code, Estado = "ACTIVE" }).ToArray(),
            VersionesFuncion = definitions.Select(definition => new FuncionVersionDto
            {
                Id = functionVersionIds[definition.Code], FuncionId = functionIds[definition.Code], Version = 1, Tipo = definition.Type,
                TipoResultado = definition.ResultType, HandlerKey = definition.HandlerKey, DefinicionDsl = definition.DefinitionDsl,
                MinArity = definition.MinArity, MaxArity = definition.MaxArity, Estado = "PUBLISHED", Hash = Hash()
            }).ToArray(),
            ArgumentosFuncion = definitions.SelectMany(definition => definition.Arguments.Select(argument => new FuncionArgumentoDto
            {
                Id = functionVersionIds[definition.Code] * 100 + argument.Position, FuncionVersionId = functionVersionIds[definition.Code],
                Posicion = argument.Position, Codigo = argument.Code, Nombre = argument.Code, Tipo = argument.Type,
                Requerido = argument.Required, Variadic = argument.Variadic, ValorDefaultJson = argument.DefaultJson
            })).ToArray(),
            Parametros = new[]
            {
                new ParametroDto { Id = 1, Codigo = "PESO_PREVENTIVO", Estado = "ACTIVE" },
                new ParametroDto { Id = 2, Codigo = "PESO_DETECTIVO", Estado = "ACTIVE" },
                new ParametroDto { Id = 3, Codigo = "PESO_CORRECTIVO", Estado = "ACTIVE" }
            },
            VersionesParametro = new[]
            {
                new ParametroVersionDto { Id = 11, ParametroId = 1, Version = 1, Tipo = "DECIMAL", ValorDecimal = 0.70m, Estado = "PUBLISHED", Hash = Hash() },
                new ParametroVersionDto { Id = 12, ParametroId = 2, Version = 1, Tipo = "DECIMAL", ValorDecimal = 0.15m, Estado = "PUBLISHED", Hash = Hash() },
                new ParametroVersionDto { Id = 13, ParametroId = 3, Version = 1, Tipo = "DECIMAL", ValorDecimal = 0.15m, Estado = "PUBLISHED", Hash = Hash() },
                new ParametroVersionDto { Id = 14, ParametroId = 1, Version = 2, Tipo = "DECIMAL", ValorDecimal = 0.99m, Estado = "PUBLISHED", Hash = Hash() }
            }
        };
    }

    private static string Hash() => new('A', 64);

    private static string ReadRepositorySource(string fileName)
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "RIESGO_LAVADO.sln"))) directory = directory.Parent;
        Assert.NotNull(directory);
        return File.ReadAllText(Path.Combine(directory!.FullName, "backend", "RL.API", "Features", "MatricesRiesgos", "Persistence", fileName));
    }

    private static string MethodBody(string source, string methodName, string nextMethodName)
    {
        int start = source.IndexOf(methodName, StringComparison.Ordinal);
        int end = source.IndexOf(nextMethodName, start + methodName.Length, StringComparison.Ordinal);
        Assert.True(start >= 0 && end > start, $"No se encontró el límite esperado de {methodName}.");
        return source[start..end];
    }
}
