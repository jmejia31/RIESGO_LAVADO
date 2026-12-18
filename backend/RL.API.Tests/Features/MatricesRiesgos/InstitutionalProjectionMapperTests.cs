using System.Text.Json;
using System.Text.Json.Nodes;
using RL.API.Features.MatricesRiesgos.Application;
using RL.API.Features.MatricesRiesgos.Contracts;
using Xunit;

namespace RL.API.Tests.Features.MatricesRiesgos;

public sealed class InstitutionalProjectionMapperTests
{
    [Theory]
    [InlineData("PREVENTIVO", 72)]
    [InlineData("DETECTIVO", 75)]
    [InlineData("CORRECTIVO", 78)]
    public void Map_PreservesMonitoringControlOrdinalsAndEvidenceGroups(string type, int firstField)
    {
        var mapper = new InstitutionalProjectionMapper();
        var complete = new ControlMonitoreoMatrizDto
        {
            ControlId = 20, Tipo = type, EstadoMonitoreo = "ACTIVO", EfectividadMonitoreo = 0,
            Evidencias = [new(2, "b.xlsx"), new(1, "a.pdf")]
        };
        var last = new ControlMonitoreoMatrizDto
        {
            ControlId = 40, Tipo = type, EstadoMonitoreo = "INACTIVO", EfectividadMonitoreo = 85,
            Evidencias = [new(3, "c.pdf")]
        };
        InstitutionalProjectionSource source = CreateSource();
        InstitutionalEvaluationProjectionDto result = mapper.Map(source with
        {
            Monitoring = new MatrizBloque6Dto
            {
                Controles = [last, new() { ControlId = 30, Tipo = type }, complete, new() { ControlId = 10, Tipo = type }]
            }
        });

        string separator = Environment.NewLine;
        Assert.Equal($"2. ACTIVO{separator}4. INACTIVO", result.Fields[firstField - 1].Value);
        Assert.Equal($"2. 0%{separator}4. 85%", result.Fields[firstField].Value);
        Assert.Equal($"2. a.pdf, b.xlsx{separator}4. c.pdf", result.Fields[firstField + 1].Value);

        result = mapper.Map(source with { Monitoring = new MatrizBloque6Dto { Controles = [complete] } });
        Assert.Equal("ACTIVO", result.Fields[firstField - 1].Value);
        Assert.Equal(0m, result.Fields[firstField].Value);
    }

    [Fact]
    public void Map_ReturnsExactly82FieldsInManifestOrder_WithExplicitControlAbsence()
    {
        InstitutionalProjectionMapper mapper = new();
        InstitutionalEvaluationProjectionDto result = mapper.Map(CreateSource());

        Assert.Equal(82, result.Fields.Count);
        Assert.Equal(Enumerable.Range(1, 82), result.Fields.Select(field => field.FieldNumber));
        Assert.Equal(82, result.Fields.Select(field => field.FieldNumber).Distinct().Count());
        Assert.Equal(3L, result.Fields[11].Value);
        Assert.Equal(1L, result.Fields[36].Value);
        Assert.Equal("Sección de Cumplimiento", result.Fields[2].Value);
        Assert.Equal("Riesgo inherente institucional", result.Fields[7].Value);
        Assert.Equal("Evaluación narrativa institucional", result.Fields[8].Value);
        Assert.Equal("Aceptar", result.Fields[38].Value);
        Assert.Equal("No hay", result.Fields[19].Value);
        Assert.Equal("ABSENT_CONTROL_PROJECTED", result.Fields[19].State);
        Assert.Equal("Inexistente", result.Fields[20].Value);
        Assert.Equal("NOT_APPLICABLE", result.Fields[31].State);
        Assert.Equal("Pendiente de monitoreo", result.Fields[70].Value);
        Assert.Equal("OPERATIONAL_PENDING", result.Fields[70].State);
        Assert.Equal("LEGIT_FORMULA_BLANK", result.Fields[32].State);
        Assert.Equal(59, result.Fields[0].Value);
    }

    [Theory]
    [InlineData("GTIC", "Operativo")]
    [InlineData("Sección de Cumplimiento", "Tecnológico")]
    public void Map_UsesCanonicalAreaOrRiskTypeForGticConditionalFields(string area, string riskType)
    {
        InstitutionalProjectionSource source = CreateSource();
        JsonObject answers = JsonNode.Parse(source.Evaluation.EvaDataJson)!.AsObject();
        answers["area_principal"] = area;
        answers["tipo_riesgo"] = riskType;
        answers["amenazas_gtic"] = "Amenazas GTIC";
        answers["vulnerabilidades_gtic"] = "Vulnerabilidades GTIC";
        answers["activos_informacion_gtic"] = "Activos GTIC";
        source = source with
        {
            Evaluation = new EvaluacionRiesgoDto
            {
                EvaId = source.Evaluation.EvaId,
                EvaRiesgoId = source.Evaluation.EvaRiesgoId,
                EvaDataJson = answers.ToJsonString(),
                EvaDataCalcJson = source.Evaluation.EvaDataCalcJson
            }
        };

        InstitutionalEvaluationProjectionDto result = new InstitutionalProjectionMapper().Map(source);

        Assert.Equal("Amenazas GTIC", result.Fields[16].Value);
        Assert.Equal("Vulnerabilidades GTIC", result.Fields[17].Value);
        Assert.Equal("Activos GTIC", result.Fields[18].Value);
    }

    [Fact]
    public void Map_ProjectsCatalogLabelsAndPreservesZeroAndFalseValues()
    {
        InstitutionalProjectionSource source = CreateSource();
        JsonObject answers = JsonNode.Parse(source.Evaluation.EvaDataJson)!.AsObject();
        answers["escala_preventivo"] = "ALTA_EFECTIVIDAD";
        JsonObject calculations = JsonNode.Parse(source.Evaluation.EvaDataCalcJson)!.AsObject();
        calculations[FormulaKey(23)] = 0;
        calculations[FormulaKey(33)] = 0;
        calculations[FormulaKey(60)] = false;
        source = source with
        {
            Evaluation = new EvaluacionRiesgoDto
            {
                EvaId = source.Evaluation.EvaId,
                EvaRiesgoId = source.Evaluation.EvaRiesgoId,
                EvaDataJson = answers.ToJsonString(),
                EvaDataCalcJson = calculations.ToJsonString()
            },
            Controls = [new ControlRiesgoDto
            {
                ConId = 1,
                ConEvaluacionId = source.Evaluation.EvaId,
                ConTipo = "PREVENTIVO",
                ConDescripcion = "Control preventivo",
                ConAutomatizacion = "MANUAL"
            }]
        };

        InstitutionalEvaluationProjectionDto result = new InstitutionalProjectionMapper().Map(source);

        Assert.Equal("Alta Efectividad", result.Fields[20].Value);
        Assert.Equal(0L, result.Fields[22].Value);
        Assert.Equal(false, result.Fields[59].Value);
    }

    [Fact]
    public void Map_PreservesExplicitBlankFormulaResultWhenControlExists()
    {
        InstitutionalProjectionSource source = CreateSource();
        JsonObject calculations = JsonNode.Parse(source.Evaluation.EvaDataCalcJson)!.AsObject();
        calculations[FormulaKey(22)] = string.Empty;
        calculations[FormulaKey(33)] = 0.3m;
        source = source with
        {
            Evaluation = WithCalculations(source.Evaluation, calculations),
            Controls = [new ControlRiesgoDto
            {
                ConId = 1,
                ConEvaluacionId = source.Evaluation.EvaId,
                ConTipo = "PREVENTIVO",
                ConDescripcion = "Control preventivo",
                ConAutomatizacion = "MANUAL"
            }]
        };

        InstitutionalEvaluationProjectionDto result = new InstitutionalProjectionMapper().Map(source);

        Assert.Null(result.Fields[21].Value);
        Assert.Equal("LEGIT_FORMULA_BLANK", result.Fields[21].State);
    }

    [Fact]
    public void Map_ProjectsMissingCalculationAsPendingWhenControlExists()
    {
        InstitutionalProjectionSource source = CreateSource();
        JsonObject calculations = JsonNode.Parse(source.Evaluation.EvaDataCalcJson)!.AsObject();
        calculations.Remove(FormulaKey(22));
        calculations[FormulaKey(33)] = 0.3m;
        source = source with
        {
            Evaluation = WithCalculations(source.Evaluation, calculations),
            Controls = [new ControlRiesgoDto
            {
                ConId = 1,
                ConEvaluacionId = source.Evaluation.EvaId,
                ConTipo = "PREVENTIVO",
                ConDescripcion = "Control preventivo",
                ConAutomatizacion = "MANUAL"
            }]
        };

        InstitutionalEvaluationProjectionDto projection = new InstitutionalProjectionMapper().Map(source);

        Assert.Null(projection.Fields[21].Value);
        Assert.Equal("CALCULATION_PENDING", projection.Fields[21].State);
    }

    [Fact]
    public void Map_PreservesWorkbookFormulaValueWhenControlDescriptionIsAbsentButScaleProducesAValue()
    {
        InstitutionalProjectionSource source = CreateSource();
        JsonObject calculations = JsonNode.Parse(source.Evaluation.EvaDataCalcJson)!.AsObject();
        calculations[FormulaKey(30)] = 1;
        source = source with { Evaluation = WithCalculations(source.Evaluation, calculations) };

        InstitutionalEvaluationProjectionDto result = new InstitutionalProjectionMapper().Map(source);

        Assert.Equal(1L, result.Fields[29].Value);
        Assert.Equal("VALUE", result.Fields[29].State);
    }

    [Fact]
    public void Map_PreservesLegitimateBlankFormulaResultWhenControlIsAbsent()
    {
        InstitutionalProjectionSource source = CreateSource();
        JsonObject calculations = JsonNode.Parse(source.Evaluation.EvaDataCalcJson)!.AsObject();
        calculations[FormulaKey(30)] = string.Empty;
        source = source with { Evaluation = WithCalculations(source.Evaluation, calculations) };

        InstitutionalEvaluationProjectionDto result = new InstitutionalProjectionMapper().Map(source);

        Assert.Null(result.Fields[29].Value);
        Assert.Equal("LEGIT_FORMULA_BLANK", result.Fields[29].State);
    }

    [Fact]
    public void Map_ProjectsZeroForAbsentControlWhenItsFormulaResultIsMissing()
    {
        InstitutionalProjectionSource source = CreateSource();
        JsonObject calculations = JsonNode.Parse(source.Evaluation.EvaDataCalcJson)!.AsObject();
        calculations.Remove(FormulaKey(30));
        source = source with { Evaluation = WithCalculations(source.Evaluation, calculations) };

        InstitutionalEvaluationProjectionDto result = new InstitutionalProjectionMapper().Map(source);

        Assert.Equal(0m, Convert.ToDecimal(result.Fields[29].Value));
        Assert.Equal("ABSENT_CONTROL_PROJECTED", result.Fields[29].State);
    }

    [Fact]
    public void Map_PreservesRepeatedControlDescriptionsAndPlanActivityCounts()
    {
        InstitutionalProjectionMapper mapper = new();
        InstitutionalProjectionSource source = CreateSource() with
        {
            Evaluation = WithCalculation(CreateSource().Evaluation, 33, 0.63m),
            Controls =
            [
                new ControlRiesgoDto { ConId = 20, ConEvaluacionId = 123, ConTipo = "PREVENTIVO", ConDescripcion = "Primero", ConAutomatizacion = "MANUAL" },
                new ControlRiesgoDto { ConId = 21, ConEvaluacionId = 123, ConTipo = "PREVENTIVO", ConDescripcion = "Segundo", ConAutomatizacion = "MANUAL" }
            ],
            Mitigation = new MitigacionBloque4Dto
            {
                CantidadAcciones = 2,
                Planes =
                [
                    new PlanMitigacionDto { PlaId = 20, PlaEvaluacionId = 123, PlaDescripcion = "P1", PlaFechaInicio = new(2026,1,1), PlaFechaFin = new(2026,2,1), Actividades = [new() { ActId = 90, ActPlanId = 20, ActDescripcion = "A1" }, new() { ActId = 91, ActPlanId = 20, ActDescripcion = "A2" }] },
                    new PlanMitigacionDto { PlaId = 21, PlaEvaluacionId = 123, PlaDescripcion = "P2", PlaFechaInicio = new(2026,3,1), PlaFechaFin = new(2026,4,1), Actividades = [new() { ActId = 92, ActPlanId = 21, ActDescripcion = "A3" }] }
                ]
            }
        };

        InstitutionalEvaluationProjectionDto result = mapper.Map(source);
        Assert.Contains("1. Primero", Assert.IsType<string>(result.Fields[19].Value));
        Assert.Contains("2. Segundo", Assert.IsType<string>(result.Fields[19].Value));
        Assert.Equal(2, result.Fields[40].Value);
        Assert.Equal(3, result.Fields[42].Value);
        InstitutionalPlanProjectionValueDto[] plans = Assert.IsType<InstitutionalPlanProjectionValueDto[]>(result.Fields[39].Value);
        Assert.Equal(new[] { 1, 2 }, plans.Select(plan => plan.PlanOrdinalIndex));
        Assert.Equal(new object?[] { "P1", "P2" }, plans.Select(plan => plan.Value));
        Assert.Contains("2.1 A3", Assert.IsType<string>(result.Fields[41].Value));
    }

    [Fact]
    public void Map_AssignsDynamicOrdinalAfterLegacyMapAndIncludesInactiveRiskIds()
    {
        InstitutionalProjectionMapper mapper = new();
        InstitutionalProjectionSource source = CreateSource() with
        {
            Risk = new RiesgoDto { RieId = 900, RieCodigo = "UNMAPPED-RISK", RieNombre = "Risk", RieDescripcion = "Description" },
            AllRisks = [
                new RiesgoDto { RieId = 900, RieCodigo = "UNMAPPED-RISK", RieNombre = "Risk", RieActivo = false },
                new RiesgoDto { RieId = 901, RieCodigo = "ANOTHER-NEW", RieNombre = "Risk", RieActivo = true }
            ]
        };

        InstitutionalEvaluationProjectionDto result = mapper.Map(source);
        Assert.Equal(60, result.Fields[0].Value);
        InstitutionalProjectionSource later = source with { Risk = source.AllRisks![1] };
        Assert.Equal(61, mapper.Map(later).Fields[0].Value);
    }

    [Fact]
    public void Map_PreservesBlankPlanPositionsAcrossEveryPlanScopedField()
    {
        InstitutionalProjectionSource source = CreateSource() with
        {
            Mitigation = new MitigacionBloque4Dto { Planes = [
                new PlanMitigacionDto { PlaId=10, PlaEvaluacionId=123, PlaDescripcion="A", PlaFechaInicio=new(2026,1,1), PlaFechaFin=new(2026,2,1), PlaResponsables="Equipo A", PlaMonitoreoSeguimiento=null, PlaRecursos="R1", PlaPresupuesto=100 },
                new PlanMitigacionDto { PlaId=11, PlaEvaluacionId=123, PlaDescripcion="B", PlaFechaInicio=new(2026,3,1), PlaFechaFin=new(2026,4,1), PlaResponsables=null, PlaMonitoreoSeguimiento="Seguimiento B", PlaRecursos=null, PlaPresupuesto=200 }
            ] }
        };
        InstitutionalEvaluationProjectionDto result = new InstitutionalProjectionMapper().Map(source);
        foreach (int number in new[] { 40, 44, 45, 46, 47, 48, 49 })
        {
            InstitutionalPlanProjectionValueDto[]? values = result.Fields[number - 1].Value as InstitutionalPlanProjectionValueDto[];
            Assert.NotNull(values);
            Assert.Equal(new[] { 1, 2 }, values!.Select(value => value.PlanOrdinalIndex));
        }
        var responsible = Assert.IsType<InstitutionalPlanProjectionValueDto[]>(result.Fields[44].Value);
        Assert.Equal("Equipo A", responsible[0].Value);
        Assert.Null(responsible[1].Value);
        Assert.Equal("LEGIT_BLANK", responsible[1].State);
    }

    [Fact]
    public void Map_FailsClosedWhenRequiredTextIsWhitespace()
    {
        InstitutionalProjectionSource source = CreateSource();
        JsonObject answers = JsonNode.Parse(source.Evaluation.EvaDataJson)!.AsObject();
        answers["area_principal"] = "   ";
        source = source with
        {
            Evaluation = new EvaluacionRiesgoDto
            {
                EvaId = source.Evaluation.EvaId,
                EvaRiesgoId = source.Evaluation.EvaRiesgoId,
                EvaDataJson = answers.ToJsonString(),
                EvaDataCalcJson = source.Evaluation.EvaDataCalcJson
            }
        };

        InstitutionalProjectionException exception = Assert.Throws<InstitutionalProjectionException>(() => new InstitutionalProjectionMapper().Map(source));
        Assert.Contains("está vacío", exception.Message);
    }

    [Theory]
    [InlineData("APROBADA")]
    [InlineData("BORRADOR")]
    [InlineData("CERRADA")]
    [InlineData("EN_REVISION")]
    [InlineData("OBSERVADA")]
    [InlineData("RECHAZADA")]
    public void Map_ProjectsIncompleteEvaluationWithExplicitPendingStatesAcrossAll82Fields(string workflowState)
    {
        InstitutionalProjectionSource source = CreateSource() with
        {
            Evaluation = new EvaluacionRiesgoDto
            {
                EvaId = 123,
                EvaRiesgoId = 456,
                EvaEstado = workflowState,
                EvaDataJson = "{}",
                EvaDataCalcJson = "{}"
            }
        };

        InstitutionalEvaluationProjectionDto result = new InstitutionalProjectionMapper().Map(source);

        Assert.Equal(Enumerable.Range(1, 82), result.Fields.Select(field => field.FieldNumber));
        Assert.Equal("OPERATIONAL_PENDING", result.Fields[4].State);
        Assert.Null(result.Fields[4].Value);
        Assert.Equal("CALCULATION_PENDING", result.Fields[11].State);
        Assert.Null(result.Fields[11].Value);
        Assert.Equal("CALCULATION_PENDING", result.Fields[12].State);
        Assert.Equal("OPERATIONAL_PENDING", result.Fields[38].State);
        Assert.Equal("OPERATIONAL_PENDING", result.Fields[40].State);
        Assert.Equal("LEGIT_FORMULA_BLANK", result.Fields[32].State);
    }

    [Theory]
    [InlineData("Aceptar", 9, "NOT_APPLICABLE")]
    [InlineData("Evitar", 3, "NOT_APPLICABLE")]
    [InlineData("Evitar", 6, "OPERATIONAL_PENDING")]
    [InlineData("Mitigar", 3, "OPERATIONAL_PENDING")]
    public void Map_UsesContractualMitigationApplicability(string response, int residual, string expectedState)
    {
        InstitutionalProjectionSource source = CreateSource();
        source = source with
        {
            Evaluation = new EvaluacionRiesgoDto
            {
                EvaId = 123, EvaRiesgoId = 456, EvaVri = 3, EvaVrr = residual,
                EvaDataJson = source.Evaluation.EvaDataJson.Replace("\"respuesta_riesgo\":\"Aceptar\"", $"\"respuesta_riesgo\":\"{response}\"", StringComparison.Ordinal),
                EvaDataCalcJson = source.Evaluation.EvaDataCalcJson
            }
        };

        InstitutionalEvaluationProjectionDto result = new InstitutionalProjectionMapper().Map(source);

        Assert.Equal(expectedState, result.Fields[39].State);
    }

    [Theory]
    [InlineData("ROP-CUMP-58", 4, 2)]
    [InlineData("ROP-CUMP-59", 3, 1)]
    public void Map_ResolvesPersistedVriAndVrrFromProyeccionAndLegacyAliasesWithoutRecalculation(
        string riskCode,
        int persistedProyVri,
        int persistedProyVrr)
    {
        InstitutionalProjectionSource baseSource = CreateSource();
        JsonObject calculationsWithoutCanonicalVriVrr = JsonNode.Parse(baseSource.Evaluation.EvaDataCalcJson)!.AsObject();
        calculationsWithoutCanonicalVriVrr.Remove(FormulaKey(12));
        calculationsWithoutCanonicalVriVrr.Remove(FormulaKey(13));
        calculationsWithoutCanonicalVriVrr.Remove(FormulaKey(37));
        calculationsWithoutCanonicalVriVrr.Remove(FormulaKey(38));
        calculationsWithoutCanonicalVriVrr["nivel_inherente"] = "Bajo";
        calculationsWithoutCanonicalVriVrr["nivel_residual"] = "Bajo";

        InstitutionalProjectionSource fromProjectionOnly = baseSource with
        {
            Evaluation = new EvaluacionRiesgoDto
            {
                EvaId = baseSource.Evaluation.EvaId,
                EvaRiesgoId = baseSource.Evaluation.EvaRiesgoId,
                EvaDataJson = baseSource.Evaluation.EvaDataJson,
                EvaDataCalcJson = calculationsWithoutCanonicalVriVrr.ToJsonString(),
                EvaVri = persistedProyVri,
                EvaVrr = persistedProyVrr
            },
            Risk = new RiesgoDto
            {
                RieId = baseSource.Risk.RieId,
                RieCodigo = riskCode,
                RieNombre = baseSource.Risk.RieNombre,
                RieDescripcion = baseSource.Risk.RieDescripcion
            }
        };

        InstitutionalEvaluationProjectionDto projectionResult = new InstitutionalProjectionMapper().Map(fromProjectionOnly);

        Assert.Equal((long)persistedProyVri, projectionResult.Fields[11].Value);
        Assert.Equal("VALUE", projectionResult.Fields[11].State);
        Assert.Equal("Bajo", projectionResult.Fields[12].Value);
        Assert.Equal("VALUE", projectionResult.Fields[12].State);
        Assert.Equal((long)persistedProyVrr, projectionResult.Fields[36].Value);
        Assert.Equal("VALUE", projectionResult.Fields[36].State);
        Assert.Equal("Bajo", projectionResult.Fields[37].Value);
        Assert.Equal("VALUE", projectionResult.Fields[37].State);

        JsonObject legacyAliasCalc = JsonNode.Parse(calculationsWithoutCanonicalVriVrr.ToJsonString())!.AsObject();
        legacyAliasCalc["vri"] = persistedProyVri;
        legacyAliasCalc["vrr"] = persistedProyVrr;
        InstitutionalProjectionSource fromLegacyAlias = fromProjectionOnly with
        {
            Evaluation = new EvaluacionRiesgoDto
            {
                EvaId = baseSource.Evaluation.EvaId,
                EvaRiesgoId = baseSource.Evaluation.EvaRiesgoId,
                EvaDataJson = baseSource.Evaluation.EvaDataJson,
                EvaDataCalcJson = legacyAliasCalc.ToJsonString(),
                EvaVri = null,
                EvaVrr = null
            }
        };

        InstitutionalEvaluationProjectionDto aliasResult = new InstitutionalProjectionMapper().Map(fromLegacyAlias);
        Assert.Equal((long)persistedProyVri, aliasResult.Fields[11].Value);
        Assert.Equal((long)persistedProyVrr, aliasResult.Fields[36].Value);

        // Explicit blank in canonical key must never be overwritten by PROY_VRI
        JsonObject explicitBlankCalc = JsonNode.Parse(calculationsWithoutCanonicalVriVrr.ToJsonString())!.AsObject();
        explicitBlankCalc[FormulaKey(12)] = string.Empty;
        InstitutionalProjectionSource explicitBlankSource = fromProjectionOnly with
        {
            Evaluation = WithCalculations(fromProjectionOnly.Evaluation, explicitBlankCalc)
        };
        InstitutionalEvaluationProjectionDto blankResult = new InstitutionalProjectionMapper().Map(explicitBlankSource);
        Assert.Null(blankResult.Fields[11].Value);
        Assert.Equal("LEGIT_FORMULA_BLANK", blankResult.Fields[11].State);
    }

    internal static InstitutionalProjectionSource CreateSource()
    {
        string answers = """
            {"area_principal":"Sección de Cumplimiento","area_consolidada":"Sección de Cumplimiento","tipo_riesgo":"Operativo","procedimiento":"PROC-1","objetivos_estrategicos":["OBJ-1"],"frecuencia_inherente":1,"impacto_inherente":3,"dueno_riesgo":"Responsable","regimen_afectado":"Régimen","transversalidad":"No","respuesta_riesgo":"Aceptar"}
            """;
        JsonObject calculations = new();
        foreach (int fieldNumber in new[] { 12, 13, 34, 35, 36, 37, 38, 50, 51, 52, 53, 54, 55, 56, 57, 58, 59, 60, 61, 62, 63, 64, 65, 66, 67, 68, 69 })
            calculations[FormulaKey(fieldNumber)] = fieldNumber is 13 or 34 or 38 ? "Riesgo bajo" : fieldNumber == 12 ? 3 : 1;
        foreach (int fieldNumber in new[] { 22, 23, 26, 27, 30, 31 })
            calculations[FormulaKey(fieldNumber)] = fieldNumber is 22 or 26 or 30 ? "Razonable" : 0.3m;

        return new(
            new EvaluacionRiesgoDto { EvaId = 123, EvaRiesgoId = 456, EvaDataJson = answers, EvaDataCalcJson = calculations.ToJsonString(), EvaVri = 3, EvaVrr = 1 },
            new RiesgoDto { RieId = 456, RieCodigo = "ROP-CUMP-59", RieNombre = "Riesgo inherente institucional", RieDescripcion = "Evaluación narrativa institucional" },
            Array.Empty<ControlRiesgoDto>(),
            new MitigacionBloque4Dto(),
            new MatrizBloque6Dto());
    }

    private static string FormulaKey(int fieldNumber)
    {
        string manifestPath = Path.Combine(FindRepositoryRoot(), "backend", "RL.API", "Features", "MatricesRiesgos", "Contracts", "matriz_riesgos_82_campos_manifest.json");
        using JsonDocument manifest = JsonDocument.Parse(File.ReadAllText(manifestPath));
        JsonElement field = manifest.RootElement.EnumerateArray().Single(item => item.GetProperty("number").GetInt32() == fieldNumber);
        string mapping = field.GetProperty("dbOrEntityMapping").GetString()!;
        return mapping[(mapping.LastIndexOf("->", StringComparison.Ordinal) + 2)..].Trim();
    }

    private static EvaluacionRiesgoDto WithCalculation(EvaluacionRiesgoDto source, int fieldNumber, decimal value)
    {
        JsonObject calculations = JsonNode.Parse(source.EvaDataCalcJson)!.AsObject();
        calculations[FormulaKey(fieldNumber)] = value;
        return new EvaluacionRiesgoDto
        {
            EvaId = source.EvaId,
            EvaRiesgoId = source.EvaRiesgoId,
            EvaVersionId = source.EvaVersionId,
            EvaEstado = source.EvaEstado,
            EvaDataJson = source.EvaDataJson,
            EvaDataCalcJson = calculations.ToJsonString(),
            EvaVri = source.EvaVri,
            EvaVrr = source.EvaVrr
        };
    }

    private static EvaluacionRiesgoDto WithCalculations(EvaluacionRiesgoDto source, JsonObject calculations) => new()
    {
        EvaId = source.EvaId,
        EvaRiesgoId = source.EvaRiesgoId,
        EvaVersionId = source.EvaVersionId,
        EvaEstado = source.EvaEstado,
        EvaDataJson = source.EvaDataJson,
        EvaDataCalcJson = calculations.ToJsonString(),
        EvaVri = source.EvaVri,
        EvaVrr = source.EvaVrr
    };

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "AGENTS.md"))) directory = directory.Parent;
        return directory?.FullName ?? throw new DirectoryNotFoundException("Repository root was not found.");
    }
}
