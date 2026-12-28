using RL.API.Features.MatricesRiesgos.Domain;
using Xunit;

namespace RL.API.Tests.Features.MatricesRiesgos;

public sealed class FormulaEngineTests
{
    private const string Definition = """
    {"secciones":[{"clave":"s","titulo":"S","campos":[
      {"clave":"a","etiqueta":"A","tipo":"numero"},
      {"clave":"b","etiqueta":"B","tipo":"numero"},
      {"clave":"c","etiqueta":"C","tipo":"formula","formula":"IF(a > b, ROUND(a^2, 0), ROUNDDOWN(MAX(1, MOD(b, 3)), 0))"},
      {"clave":"d","etiqueta":"D","tipo":"formula","formula":"IFERROR(a / 0, 9)"}
    ]}]}
    """;

    [Fact]
    public void LexerParserAst_EvaluaPrecedenciaPotenciaComparacionYFunciones()
    {
        var result = new FormulaEngine().Evaluate(Definition, "{\"a\":4,\"b\":2}");

        Assert.True(result.Success);
        Assert.Equal(16d, result.Values["c"]);
        Assert.Equal(9d, result.Values["d"]);
    }

    [Fact]
    public void PreviewParcial_PropagaDependenciasDisponiblesYMarcaSoloLasPendientes()
    {
        const string definition = """
        {"secciones":[{"clave":"s","titulo":"S","campos":[
          {"clave":"entrada_a","etiqueta":"Entrada A","tipo":"numero"},
          {"clave":"entrada_b","etiqueta":"Entrada B","tipo":"numero"},
          {"clave":"intermedio","etiqueta":"Intermedio","tipo":"formula","formula":"entrada_a + entrada_b"},
          {"clave":"resultado","etiqueta":"Resultado","tipo":"formula","formula":"intermedio * 2"},
          {"clave":"entrada_opcional","etiqueta":"Entrada opcional","tipo":"numero"},
          {"clave":"pendiente","etiqueta":"Pendiente","tipo":"formula","formula":"entrada_opcional + 1"},
          {"clave":"dependiente_pendiente","etiqueta":"Dependiente pendiente","tipo":"formula","formula":"pendiente + 1"}
        ]}]}
        """;

        FormulaEvaluationResult result = new FormulaEngine().Evaluate(
            definition,
            "{\"entrada_a\":3,\"entrada_b\":5}",
            allowPendingDependencies: true);

        Assert.True(result.Success, string.Join("; ", result.Errors.Select(error => error.Message)));
        Assert.Equal(8d, result.Values["intermedio"]);
        Assert.Equal(16d, result.Values["resultado"]);
        Assert.DoesNotContain("intermedio", result.PendingFields);
        Assert.Contains("pendiente", result.PendingFields);
        Assert.Contains("dependiente_pendiente", result.PendingFields);
    }

    [Fact]
    public void PreviewParcial_SinEntradas_MarcaLaFormulaPendienteSinFabricarCeros()
    {
        const string definition = """
        {"secciones":[{"clave":"s","titulo":"S","campos":[
          {"clave":"entrada","etiqueta":"Entrada","tipo":"numero"},
          {"clave":"resultado","etiqueta":"Resultado","tipo":"formula","formula":"entrada * 3"}
        ]}]}
        """;

        FormulaEvaluationResult result = new FormulaEngine().Evaluate(definition, "{}", allowPendingDependencies: true);

        Assert.True(result.Success, string.Join("; ", result.Errors.Select(error => error.Message)));
        Assert.Empty(result.Values);
        Assert.Equal(new[] { "resultado" }, result.PendingFields);
    }

    [Fact]
    public void PreviewParcial_EntradaNulaPropagaPendientePorTodaLaCadenaSinBloquearCalculosIndependientes()
    {
        const string definition = """
        {"secciones":[{"clave":"s","titulo":"S","campos":[
          {"clave":"entrada","etiqueta":"Entrada","tipo":"numero"},
          {"clave":"intermedio","etiqueta":"Intermedio","tipo":"formula","formula":"entrada * 3"},
          {"clave":"resultado","etiqueta":"Resultado","tipo":"formula","formula":"intermedio + 2"},
          {"clave":"independiente","etiqueta":"Independiente","tipo":"formula","formula":"4 + 3"}
        ]}]}
        """;

        FormulaEvaluationResult result = new FormulaEngine().Evaluate(
            definition,
            "{\"entrada\":null}",
            allowPendingDependencies: true);

        Assert.True(result.Success, string.Join("; ", result.Errors.Select(error => error.Message)));
        Assert.Contains("intermedio", result.PendingFields);
        Assert.Contains("resultado", result.PendingFields);
        Assert.Equal(7d, result.Values["independiente"]);
        Assert.DoesNotContain("intermedio", result.Values.Keys);
        Assert.DoesNotContain("resultado", result.Values.Keys);
    }

    [Theory]
    [InlineData("ROUND(2.5,0)", 3d)]
    [InlineData("ROUND(-2.5,0)", -3d)]
    [InlineData("ROUNDDOWN(-2.99,0)", -2d)]
    [InlineData("MOD(-5,3)", 1d)]
    [InlineData("MOD(5,-3)", -1d)]
    public void Funciones_ConservanSemanticaDeterminista(string expression, double expected)
    {
        var definition = Definition.Replace("IF(a > b, ROUND(a^2, 0), ROUNDDOWN(MAX(1, MOD(b, 3)), 0))", expression);
        var result = new FormulaEngine().Evaluate(definition, "{\"a\":1,\"b\":1}");

        Assert.True(result.Success);
        Assert.Equal(expected, result.Values["c"]);
    }

    [Fact]
    public void Validator_RechazaReferenciaDesconocidaAutorreferenciaYCiclo()
    {
        const string invalid = """
        {"secciones":[{"clave":"s","titulo":"S","campos":[
          {"clave":"a","etiqueta":"A","tipo":"formula","formula":"missing + 1"},
          {"clave":"b","etiqueta":"B","tipo":"formula","formula":"b + 1"},
          {"clave":"c","etiqueta":"C","tipo":"formula","formula":"d + 1"},
          {"clave":"d","etiqueta":"D","tipo":"formula","formula":"c + 1"}
        ]}]}
        """;

        var errors = new FormulaEngine().ValidateDefinition(invalid);

        Assert.Contains(errors, e => e.Code == FormulaErrorCode.FORMULA_REFERENCE_UNKNOWN);
        Assert.Contains(errors, e => e.Code == FormulaErrorCode.FORMULA_SELF_REFERENCE);
        Assert.Contains(errors, e => e.Code == FormulaErrorCode.FORMULA_CYCLE);
    }

    [Theory]
    [InlineData(1, 1, 1d)]
    [InlineData(2, 3, 4d)]
    [InlineData(3, 4, 6d)]
    [InlineData(5, 5, 9d)]
    public void F01_ResuelveAliasInstitucionalSinCambiarLaExpresionOficial(int frecuencia, int impacto, double esperado)
    {
        const string definition = """
        {"secciones":[{"clave":"riesgo","titulo":"Riesgo","campos":[
          {"clave":"frecuencia_inherente","etiqueta":"Frecuencia","tipo":"numero"},
          {"clave":"impacto_inherente","etiqueta":"Impacto","tipo":"numero"},
          {"clave":"valor_riesgo_inherente","etiqueta":"VRI","tipo":"formula","formula":"IF((frecuencia+impacto-1)=-1,\"\",frecuencia+impacto-1)"}
        ]}]}
        """;

        FormulaEngine engine = new();
        Assert.Empty(engine.ValidateDefinition(definition));
        FormulaEvaluationResult result = engine.Evaluate(definition,
            $"{{\"frecuencia_inherente\":{frecuencia},\"impacto_inherente\":{impacto}}}");

        Assert.True(result.Success, string.Join("; ", result.Errors.Select(error => error.Message)));
        Assert.Equal(esperado, result.Values["valor_riesgo_inherente"]);
    }

    [Fact]
    public void F01_GobernadaUsaLaVinculacionCentralSinDuplicarLaFuente()
    {
        const string definition = """
        {"secciones":[{"clave":"riesgo","titulo":"Riesgo","campos":[
          {"clave":"frecuencia_inherente","etiqueta":"Frecuencia","tipo":"numero"},
          {"clave":"impacto_inherente","etiqueta":"Impacto","tipo":"numero"},
          {"clave":"valor_riesgo_inherente","etiqueta":"VRI","tipo":"formula"}
        ]}]}
        """;
        var binding = new GovernedFormulaBinding(
            "valor_riesgo_inherente", "F01_VALOR_RIESGO_INHERENTE", 1,
            "IF((frecuencia+impacto-1)=-1,\"\",frecuencia+impacto-1)", "DECIMAL", "PUBLISHED", "ACTIVE", new('A', 64));

        FormulaEvaluationResult result = new FormulaEngine().EvaluateGoverned(definition,
            "{\"frecuencia_inherente\":2,\"impacto_inherente\":3}", [binding], new FormulaRuntimeOptions(new InMemoryFunctionRegistry(NativeFunctionCatalog.CreateDefaultDefinitions())));

        Assert.True(result.Success, string.Join("; ", result.Errors.Select(error => error.Message)));
        Assert.Equal(4d, result.Values["valor_riesgo_inherente"]);
    }

    [Fact]
    public void PreviewGobernado_PropagaDependenciaNulaSinRelajarErroresDeDefinicion()
    {
        const string definition = """
        {"secciones":[{"clave":"s","campos":[
          {"clave":"entrada_dinamica","tipo":"numero"},
          {"clave":"calculo_gobernado","tipo":"formula"},
          {"clave":"resultado_dinamico","tipo":"formula","formula":"calculo_gobernado + 1"}
        ]}]}
        """;
        var binding = new GovernedFormulaBinding(
            "calculo_gobernado", "FORMULA_PRUEBA", 1, "entrada_dinamica * 2", "DECIMAL", "PUBLISHED", "ACTIVE", new('A', 64));

        FormulaEvaluationResult result = new FormulaEngine().EvaluateGoverned(
            definition,
            "{\"entrada_dinamica\":null}",
            [binding],
            new FormulaRuntimeOptions(new InMemoryFunctionRegistry(NativeFunctionCatalog.CreateDefaultDefinitions())),
            allowPendingDependencies: true);

        Assert.True(result.Success, string.Join("; ", result.Errors.Select(error => error.Message)));
        Assert.Contains("calculo_gobernado", result.PendingFields);
        Assert.Contains("resultado_dinamico", result.PendingFields);
        Assert.Empty(result.Values);
    }

    [Fact]
    public void F01_ConEntradaIncompletaFallaCerradoPorReferenciaAusente()
    {
        const string definition = """
        {"secciones":[{"clave":"riesgo","titulo":"Riesgo","campos":[
          {"clave":"frecuencia_inherente","etiqueta":"Frecuencia","tipo":"numero"},
          {"clave":"impacto_inherente","etiqueta":"Impacto","tipo":"numero"},
          {"clave":"valor_riesgo_inherente","etiqueta":"VRI","tipo":"formula","formula":"IF((frecuencia+impacto-1)=-1,\"\",frecuencia+impacto-1)"}
        ]}]}
        """;

        FormulaEvaluationResult result = new FormulaEngine().Evaluate(definition, "{\"frecuencia_inherente\":2}");

        Assert.False(result.Success);
        Assert.Contains(result.Errors, error => error.Code == FormulaErrorCode.FORMULA_REFERENCE_UNKNOWN);
    }

    [Fact]
    public void ManualFormula_CanonicalizaAliasSinConfundirOrdenDeOperandos()
    {
        FormulaEngine engine = new();

        Assert.Equal(
            engine.CanonicalizeExpression("frecuencia + impacto - 1"),
            engine.CanonicalizeExpression("FRECUENCIA_INHERENTE + IMPACTO_INHERENTE - 1"));
        Assert.NotEqual(
            engine.CanonicalizeExpression("frecuencia + impacto - 1"),
            engine.CanonicalizeExpression("impacto + frecuencia - 1"));
    }

    [Fact]
    public void ManualFormula_ValidaReferenciasCiclosYTipoAntesDeRegistrar()
    {
        const string validDefinition = """
        {"secciones":[{"clave":"s","campos":[
          {"clave":"frecuencia_inherente","tipo":"numero"},
          {"clave":"impacto_inherente","tipo":"numero"},
          {"clave":"vri","tipo":"formula"}
        ]}]}
        """;
        FormulaEngine engine = new();

        Assert.Empty(engine.ValidateManualDefinition(
            validDefinition,
            new Dictionary<string, string> { ["vri"] = "frecuencia + impacto - 1" },
            new Dictionary<string, string> { ["vri"] = "DECIMAL" }));

        var unknown = engine.ValidateManualDefinition(
            validDefinition,
            new Dictionary<string, string> { ["vri"] = "frecuencia + inexistente" },
            new Dictionary<string, string> { ["vri"] = "DECIMAL" });
        Assert.Contains(unknown, error => error.Code == FormulaErrorCode.FORMULA_REFERENCE_UNKNOWN);

        const string cyclicDefinition = """
        {"secciones":[{"clave":"s","campos":[
          {"clave":"a","tipo":"formula"},
          {"clave":"b","tipo":"formula"}
        ]}]}
        """;
        var cyclic = engine.ValidateManualDefinition(
            cyclicDefinition,
            new Dictionary<string, string> { ["a"] = "b + 1", ["b"] = "a + 1" },
            new Dictionary<string, string> { ["a"] = "DECIMAL", ["b"] = "DECIMAL" });
        Assert.Contains(cyclic, error => error.Code == FormulaErrorCode.FORMULA_CYCLE);

        var wrongType = engine.ValidateManualDefinition(
            validDefinition,
            new Dictionary<string, string> { ["vri"] = "frecuencia > impacto" },
            new Dictionary<string, string> { ["vri"] = "DECIMAL" });
        Assert.Contains(wrongType, error => error.Code == FormulaErrorCode.FORMULA_TYPE_MISMATCH);
    }

    [Theory]
    [InlineData("unknown(1)", FormulaErrorCode.FORMULA_FUNCTION_UNSUPPORTED)]
    [InlineData("a / 0", FormulaErrorCode.FORMULA_DIVISION_BY_ZERO)]
    [InlineData("a + b", FormulaErrorCode.FORMULA_TYPE_MISMATCH)]
    public void Evaluator_DevuelveErroresTipados(string expression, FormulaErrorCode expected)
    {
        var definition = Definition.Replace("IF(a > b, ROUND(a^2, 0), ROUNDDOWN(MAX(1, MOD(b, 3)), 0))", expression);
        var responses = expected == FormulaErrorCode.FORMULA_TYPE_MISMATCH ? "{\"a\":2,\"b\":\"x\"}" : "{\"a\":2,\"b\":1}";
        var result = new FormulaEngine().Evaluate(definition, responses);

        Assert.Contains(result.Errors, e => e.Code == expected);
    }
}
