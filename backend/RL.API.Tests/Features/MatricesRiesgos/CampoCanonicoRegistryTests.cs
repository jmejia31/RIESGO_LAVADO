using System.Text.Json;
using System.Text.Json.Nodes;
using RL.API.Features.MatricesRiesgos.Domain;
using Xunit;

namespace RL.API.Tests.Features.MatricesRiesgos;

public sealed class CampoCanonicoRegistryTests
{
    [Fact]
    public void Registry_ExponeClavesCanonicasUnicasConIdentificadoresPositivos()
    {
        var campos = CampoCanonicoRegistry.Todos.OrderBy(campo => campo.Id).ToArray();

        Assert.NotEmpty(campos);
        Assert.All(campos, campo => Assert.True(campo.Id > 0));
        Assert.Equal(campos.Length, campos.Select(campo => campo.Id).Distinct().Count());
        Assert.Equal(campos.Length, campos.Select(campo => campo.ClaveCanonica).Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public async Task Validador_RechazaPublicacionCuandoFaltaCatalogoCanonicoDeAreaConsolidada()
    {
        var result = await new FormularioValidador().ValidarDefinicionPublicableAsync(CrearFormularioDePruebaConCamposCanonicos());

        Assert.False(result.Valido);
        Assert.Collection(result.Errores,
            error =>
            {
                Assert.Equal("area_consolidada", error.Campo);
                Assert.Contains("snapshot asociado", error.Mensaje, StringComparison.OrdinalIgnoreCase);
            });
    }

    [Fact]
    public async Task Validador_RechazaFuenteNoAutorizadaEnCampoVinculado()
    {
        JsonObject config = JsonNode.Parse(CrearFormularioDePruebaConCamposCanonicos())!.AsObject();
        JsonObject campo40 = ObtenerCampo(config, 40);
        campo40["atributoInstitucional"] = "TABLA_EXTERNA.SECRETO";

        var result = await new FormularioValidador().ValidarDefinicionPublicableAsync(config.ToJsonString());

        Assert.False(result.Valido);
        Assert.Contains(result.Errores, error => error.Mensaje.Contains("atributo", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Validador_RechazaCampoProtegidoWritable()
    {
        JsonObject config = JsonNode.Parse(CrearFormularioDePruebaConCamposCanonicos())!.AsObject();
        JsonObject campo43 = ObtenerCampo(config, 43);
        campo43["soloLectura"] = false;
        campo43["persistirRespuesta"] = true;

        var result = await new FormularioValidador().ValidarDefinicionPublicableAsync(config.ToJsonString());

        Assert.False(result.Valido);
        Assert.Contains(result.Errores, error => error.Mensaje.Contains("solo lectura", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Validador_RechazaFormulaManualEnCampoCalculadoProtegido()
    {
        JsonObject config = JsonNode.Parse(CrearFormularioDePruebaConCamposCanonicos())!.AsObject();
        JsonObject campo50 = ObtenerCampo(config, 50);
        campo50["formulaModo"] = "manual";
        campo50["formula"] = "1 + 1";

        var result = await new FormularioValidador().ValidarDefinicionPublicableAsync(config.ToJsonString());

        Assert.False(result.Valido);
        Assert.Contains(result.Errores, error => error.Mensaje.Contains("fórmula institucional", StringComparison.OrdinalIgnoreCase));
    }

    private static string CrearFormularioDePruebaConCamposCanonicos()
    {
        var campos = CampoCanonicoRegistry.Todos
            .OrderBy(campo => campo.Id)
            .Select(CrearCampo)
            .ToArray();

        return JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["codigoFormulario"] = "SINTETICA_ISSUE_58",
            ["nombreFormulario"] = "Matriz sintética basada en el registro canónico",
            ["catalogos"] = CrearCatalogosSinteticos(),
            ["secciones"] = new[]
            {
                new Dictionary<string, object?>
                {
                    ["clave"] = "campos_configurados",
                    ["titulo"] = "Campos configurados para la prueba",
                    ["orden"] = 1,
                    ["campos"] = campos
                }
            }
        });
    }

    private static JsonObject ObtenerCampo(JsonObject config, long campoCanonicoId) =>
        config["secciones"]!.AsArray()
            .SelectMany(seccion => seccion!["campos"]!.AsArray())
            .Select(campo => campo!.AsObject())
            .Single(campo => campo["campoCanonicoId"]?.GetValue<long>() == campoCanonicoId);

    private static Dictionary<string, object?> CrearCampo(CampoCanonicoRegistro campo)
    {
        var resultado = new Dictionary<string, object?>
        {
            ["clave"] = campo.ClaveBuilder,
            ["etiqueta"] = campo.Etiqueta,
            ["tipo"] = campo.TipoBuilder,
            ["campoCanonicoId"] = campo.Id,
            ["claveCanonica"] = campo.ClaveCanonica,
            ["fuenteInstitucional"] = campo.Fuente,
            ["atributoInstitucional"] = campo.AtributoFuente,
            ["fuenteVinculada"] = campo.AtributoFuente,
            ["cardinalidad"] = campo.CardinalidadBuilder,
            ["modoInstitucional"] = campo.Modo,
            ["tipoDatoInstitucional"] = campo.TipoDato,
            ["condicionalidad"] = campo.Condicionalidad,
            ["soloLectura"] = campo.Protegido,
            ["persistirRespuesta"] = !campo.Protegido,
            ["obligatorio"] = !campo.Protegido && campo.Requiredness is not ("OPTIONAL" or "SYSTEM")
        };

        if (campo.TipoBuilder is "selector-catalogo" or "catalogo-multiple")
        {
            string? codigoCatalogo = ObtenerCodigoCatalogoSintetico(campo.Id);
            if (codigoCatalogo is not null) resultado["codigoCatalogo"] = codigoCatalogo;
        }
        if (campo.TipoBuilder == "formula")
        {
            resultado["formulaVersionId"] = 1000 + campo.Id;
            resultado["formulaCodigo"] = $"F{campo.Id:00}_SINTETICA";
            resultado["formulaModo"] = "central";
        }
        return resultado;
    }

    private static Dictionary<string, object?>[] CrearCatalogosSinteticos()
    {
        string[] catalogCodes = CampoCanonicoRegistry.Todos
            .Where(campo => campo.TipoBuilder is "selector-catalogo" or "catalogo-multiple")
            .Select(campo => ObtenerCodigoCatalogoSintetico(campo.Id) ?? "CAT_SINTETICO")
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        return catalogCodes.Select(code => new Dictionary<string, object?>
        {
            ["codigo"] = code,
            ["nombre"] = $"{code} sintético",
            ["elementos"] = new[] { new Dictionary<string, object?> { ["codigo"] = "1", ["valor"] = "Uno" } }
        }).ToArray();
    }

    private static string? ObtenerCodigoCatalogoSintetico(long campoId) => campoId switch
    {
        3 => "MR_AREA_PRINCIPAL",
        4 => null, // El Excel fuente no registra valores ni catálogo para esta columna.
        5 => "MR_TIPO_RIESGO",
        10 => "MR_FRECUENCIA_1_5",
        11 => "MR_IMPACTO_1_5",
        15 => "MR_REGIMEN",
        21 or 25 or 29 => "MR_EFECTIVIDAD_CONTROLES",
        39 => "MR_RESPUESTA_RIESGO",
        _ => "CAT_SINTETICO"
    };
}
