using System.Text.Json;
using RL.API.Features.MatricesRiesgos.Contracts;
using RL.API.Features.MatricesRiesgos.Persistence;
using Xunit;

namespace RL.API.Tests.Features.MatricesRiesgos;

public sealed class PartialDraftProjectionTests
{
    [Fact]
    public void PartialDraftWithoutCanonicalRiskValuesDoesNotCreateSummaryProjection()
    {
        var draft = new EvaluacionRiesgoDto
        {
            EvaDataJson = "{\"area_principal\":\"Cumplimiento\"}",
            EvaDataCalcJson = "{}"
        };

        Assert.False(MatricesRiesgosRepository.TieneCalculosSuficientesParaProyeccion(draft));
    }

    [Fact]
    public void DraftWithOnlyOneRiskValueDoesNotCreateSummaryProjection()
    {
        var draft = new EvaluacionRiesgoDto
        {
            EvaDataJson = "{}",
            EvaDataCalcJson = "{\"vri\":3}"
        };

        Assert.False(MatricesRiesgosRepository.TieneCalculosSuficientesParaProyeccion(draft));
    }

    [Fact]
    public void DraftWithBothCanonicalRiskValuesCanCreateSummaryProjection()
    {
        var draft = new EvaluacionRiesgoDto
        {
            EvaDataJson = "{}",
            EvaDataCalcJson = "{\"vri\":3,\"vrr\":1}"
        };

        Assert.True(MatricesRiesgosRepository.TieneCalculosSuficientesParaProyeccion(draft));
    }

    [Fact]
    public void ResolvesCanonicalInherentLevelUsingTheDynamicVersionFieldKey()
    {
        const string definition = """
        {"secciones":[{"clave":"risk","titulo":"Risk","campos":[
          {"clave":"nivel_riesgo_inherente_v2","etiqueta":"Nivel de riesgo inherente","campoCanonicoId":13,"tipo":"formula","formula":"valor_vri_v2"}
        ]}]}
        """;

        string? resolved = MatricesRiesgosRepository.ResolverClaveCampoCanonico(definition, 13);

        Assert.Equal("nivel_riesgo_inherente_v2", resolved);
    }

    [Fact]
    public void ProjectionUsesPersistedDynamicCanonicalKeyWhenLegacyAliasIsAbsent()
    {
        const string definition = """
        {"secciones":[{"clave":"risk","titulo":"Risk","campos":[
          {"clave":"nivel_riesgo_inherente_v2","etiqueta":"Nivel de riesgo inherente","campoCanonicoId":13,"tipo":"formula","formula":"valor_vri_v2"}
        ]}]}
        """;
        using JsonDocument answersJson = JsonDocument.Parse("{}");
        using JsonDocument calculationsJson = JsonDocument.Parse("{\"nivel_riesgo_inherente_v2\":\"Riesgo alto\"}");
        var mappings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["nivelInherente"] = "nivel_inherente"
        };

        string value = MatricesRiesgosRepository.ObtenerTextoMapeado(
            mappings,
            "nivelInherente",
            "nivel_inherente",
            answersJson.RootElement.EnumerateObject().ToDictionary(property => property.Name, property => property.Value.Clone()),
            calculationsJson.RootElement.EnumerateObject().ToDictionary(property => property.Name, property => property.Value.Clone()),
            MatricesRiesgosRepository.ResolverClaveCampoCanonico(definition, 13));

        Assert.Equal("Riesgo alto", value);
    }

    [Fact]
    public void ProjectionPrefersTheExactVersionFieldOverAStaleLegacyCalculationAlias()
    {
        const string definition = """
        {"secciones":[{"clave":"risk","titulo":"Risk","campos":[
          {"clave":"nivel_riesgo_inherente_v2","etiqueta":"Nivel de riesgo inherente","campoCanonicoId":13,"tipo":"formula","formula":"valor_vri_v2"}
        ]}]}
        """;
        using JsonDocument answersJson = JsonDocument.Parse("{}");
        using JsonDocument calculationsJson = JsonDocument.Parse("{\"nivel_inherente\":\"Pendiente\",\"nivel_riesgo_inherente_v2\":\"Riesgo alto\"}");
        var mappings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["nivelInherente"] = "nivel_inherente"
        };

        string value = MatricesRiesgosRepository.ObtenerTextoMapeado(
            mappings,
            "nivelInherente",
            "nivel_inherente",
            answersJson.RootElement.EnumerateObject().ToDictionary(property => property.Name, property => property.Value.Clone()),
            calculationsJson.RootElement.EnumerateObject().ToDictionary(property => property.Name, property => property.Value.Clone()),
            MatricesRiesgosRepository.ResolverClaveCampoCanonico(definition, 13));

        Assert.Equal("Riesgo alto", value);
    }
}
