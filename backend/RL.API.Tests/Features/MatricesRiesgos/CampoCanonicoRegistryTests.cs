using System.Text.Json;
using System.Text.Json.Nodes;
using RL.API.Features.MatricesRiesgos.Domain;
using Xunit;

namespace RL.API.Tests.Features.MatricesRiesgos;

public sealed class CampoCanonicoRegistryTests
{
    [Fact]
    public void Registry_ExponeLas82PosicionesEnOrden()
    {
        var campos = CampoCanonicoRegistry.Todos.OrderBy(campo => campo.Id).ToArray();

        Assert.Equal(82, campos.Length);
        Assert.Equal(Enumerable.Range(1, 82).Select(numero => (long)numero), campos.Select(campo => campo.Id));
        Assert.Equal(82, campos.Select(campo => campo.ClaveCanonica).Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public async Task Validador_AceptaConfiguracionSinteticaConLos82Campos()
    {
        var result = await new FormularioValidador().ValidarDefinicionPublicableAsync(CrearConfiguracionCompleta());

        Assert.True(result.Valido, string.Join(Environment.NewLine, result.Errores.Select(error => $"{error.Campo}: {error.Mensaje}")));
    }

    [Fact]
    public async Task Validador_RechazaFuenteNoAutorizadaEnCampoVinculado()
    {
        JsonObject config = JsonNode.Parse(CrearConfiguracionCompleta())!.AsObject();
        JsonObject campo40 = config["secciones"]!.AsArray()[3]!["campos"]!.AsArray()[0]!.AsObject();
        campo40["atributoInstitucional"] = "TABLA_EXTERNA.SECRETO";

        var result = await new FormularioValidador().ValidarDefinicionPublicableAsync(config.ToJsonString());

        Assert.False(result.Valido);
        Assert.Contains(result.Errores, error => error.Mensaje.Contains("atributo", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Validador_RechazaCampoProtegidoWritable()
    {
        JsonObject config = JsonNode.Parse(CrearConfiguracionCompleta())!.AsObject();
        JsonObject campo43 = config["secciones"]!.AsArray()[3]!["campos"]!.AsArray()[3]!.AsObject();
        campo43["soloLectura"] = false;
        campo43["persistirRespuesta"] = true;

        var result = await new FormularioValidador().ValidarDefinicionPublicableAsync(config.ToJsonString());

        Assert.False(result.Valido);
        Assert.Contains(result.Errores, error => error.Mensaje.Contains("solo lectura", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Validador_RechazaFormulaManualEnCampoCalculadoProtegido()
    {
        JsonObject config = JsonNode.Parse(CrearConfiguracionCompleta())!.AsObject();
        JsonObject campo50 = config["secciones"]!.AsArray()[4]!["campos"]!.AsArray()[0]!.AsObject();
        campo50["formulaModo"] = "manual";
        campo50["formula"] = "1 + 1";

        var result = await new FormularioValidador().ValidarDefinicionPublicableAsync(config.ToJsonString());

        Assert.False(result.Valido);
        Assert.Contains(result.Errores, error => error.Mensaje.Contains("fórmula institucional", StringComparison.OrdinalIgnoreCase));
    }

    private static string CrearConfiguracionCompleta()
    {
        var camposPorBloque = CampoCanonicoRegistry.Todos
            .OrderBy(campo => campo.Id)
            .GroupBy(campo => campo.Bloque)
            .Select(grupo => new Dictionary<string, object?>
            {
                ["clave"] = $"bloque_{grupo.Key}",
                ["titulo"] = grupo.Key,
                ["campos"] = grupo.Select(CrearCampo).ToArray()
            })
            .ToArray();

        return JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["codigoFormulario"] = "SINTETICA_ISSUE_58",
            ["nombreFormulario"] = "Matriz sintética 82 campos",
            ["catalogos"] = new[] { new Dictionary<string, object?> { ["codigo"] = "CAT_SINTETICO", ["nombre"] = "Catálogo sintético", ["elementos"] = new[] { new Dictionary<string, object?> { ["codigo"] = "1", ["valor"] = "Uno" } } } },
            ["secciones"] = camposPorBloque
        });
    }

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

        if (campo.TipoBuilder is "selector-catalogo" or "catalogo-multiple") resultado["codigoCatalogo"] = "CAT_SINTETICO";
        if (campo.TipoBuilder == "formula")
        {
            resultado["formulaVersionId"] = 1000 + campo.Id;
            resultado["formulaCodigo"] = $"F{campo.Id:00}_SINTETICA";
            resultado["formulaModo"] = "central";
        }
        return resultado;
    }
}
