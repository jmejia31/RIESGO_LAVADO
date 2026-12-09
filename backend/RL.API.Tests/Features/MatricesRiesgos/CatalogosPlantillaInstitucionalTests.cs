using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using RL.API.Features.MatricesRiesgos.Domain;
using Xunit;

namespace RL.API.Tests.Features.MatricesRiesgos;

public sealed class CatalogosPlantillaInstitucionalTests
{
    private static readonly (string Codigo, int Elementos)[] Inventario =
    [
        ("MR_AREA_PRINCIPAL", 22), ("MR_AREA_RESPONSABLE", 35), ("MR_AREA_CONSOLIDADA", 1),
        ("MR_TIPO_RIESGO", 12), ("MR_FRECUENCIA_1_5", 5), ("MR_IMPACTO_1_5", 5),
        ("MR_REGIMEN_AFECTADO", 7), ("MR_EFECTIVIDAD_CONTROLES", 6), ("MR_RESPUESTA_RIESGO", 4)
    ];

    [Fact]
    public void Incorporar_CopiaLosNueveSnapshotsCompletosYPreservaLaDefinicionDestino()
    {
        string sourceJson = CrearFuente();
        string sourceOriginal = sourceJson;
        string result = CatalogosPlantillaInstitucional.Incorporar(CrearDestino(), sourceJson, Hash(sourceJson));
        JsonObject resultRoot = JsonNode.Parse(result)!.AsObject();
        JsonArray catalogos = resultRoot["catalogos"]!.AsArray();

        Assert.Equal(9, catalogos.Count);
        Assert.Equal(97, catalogos.Sum(c => c!["elementos"]!.AsArray().Count));
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(sourceOriginal)!["catalogos"], catalogos));
        Assert.Equal("keep", resultRoot["extensionRaiz"]!["origen"]!.GetValue<string>());
        Assert.Equal("MR_AREA_PRINCIPAL", resultRoot["secciones"]![0]!["campos"]![0]!["codigoCatalogo"]!.GetValue<string>());
        Assert.Equal(sourceOriginal, sourceJson);
    }

    [Fact]
    public void Incorporar_EsIdempotenteCuandoLosSnapshotsYaCoinciden()
    {
        string sourceJson = CrearFuente();
        JsonObject destination = JsonNode.Parse(CrearDestino())!.AsObject();
        destination["catalogos"] = JsonNode.Parse(sourceJson)!["catalogos"]!.DeepClone();

        JsonObject result = JsonNode.Parse(CatalogosPlantillaInstitucional.Incorporar(destination.ToJsonString(), sourceJson, Hash(sourceJson)))!.AsObject();

        Assert.Equal(9, result["catalogos"]!.AsArray().Count);
        Assert.True(JsonNode.DeepEquals(destination["catalogos"], result["catalogos"]));
    }

    [Fact]
    public void Incorporar_RechazaHashIncorrectoOSnapshotIncompletoSinDevolverDefinicionParcial()
    {
        string sourceJson = CrearFuente();
        Assert.Throws<InvalidOperationException>(() => CatalogosPlantillaInstitucional.Incorporar(CrearDestino(), sourceJson, "hash-incorrecto"));

        JsonObject invalid = JsonNode.Parse(sourceJson)!.AsObject();
        invalid["catalogos"]!.AsArray().RemoveAt(0);
        string invalidSource = invalid.ToJsonString();
        Assert.Throws<InvalidOperationException>(() => CatalogosPlantillaInstitucional.Incorporar(CrearDestino(), invalidSource, Hash(invalidSource)));
    }

    [Fact]
    public void SeleccionarFuente_IgnoraFilasHistoricasInvalidasYAdmiteDuplicadosConSnapshotsIdenticos()
    {
        string source = CrearFuente();
        var selected = CatalogosPlantillaInstitucional.SeleccionarFuente(
        [
            new CatalogosPlantillaInstitucional.FuenteCandidata("{\"catalogos\":[]}", Hash("{\"catalogos\":[]}")),
            new CatalogosPlantillaInstitucional.FuenteCandidata(source, Hash(source)),
            new CatalogosPlantillaInstitucional.FuenteCandidata(source, Hash(source))
        ]);

        Assert.Equal(source, selected.DefinicionJson);
    }

    [Fact]
    public void SeleccionarFuente_RechazaSnapshotsCanonicosDistintosSinEscogerArbitrariamente()
    {
        JsonObject source = JsonNode.Parse(CrearFuente())!.AsObject();
        source["catalogos"]![0]!["nombre"] = "Nombre institucional conflictivo";
        string conflictingSource = source.ToJsonString();

        Assert.Throws<InvalidOperationException>(() => CatalogosPlantillaInstitucional.SeleccionarFuente(
        [
            new CatalogosPlantillaInstitucional.FuenteCandidata(CrearFuente(), Hash(CrearFuente())),
            new CatalogosPlantillaInstitucional.FuenteCandidata(conflictingSource, Hash(conflictingSource))
        ]));
    }

    [Fact]
    public void AsociarCamposCanonicos_AplicaContratosAutorizadosYDeja03Y14SinAsociacionAutomatica()
    {
        JsonObject root = JsonNode.Parse(CrearDestino())!.AsObject();
        root["catalogos"] = new JsonArray(
            new JsonObject { ["codigo"] = "MR_AREA_PRINCIPAL", ["nombre"] = "Área", ["elementos"] = new JsonArray(new JsonObject { ["codigo"] = "A", ["valor"] = "Área", ["orden"] = 1 }) },
            new JsonObject { ["codigo"] = "MR_AREA_CONSOLIDADA", ["nombre"] = "Consolidada", ["elementos"] = new JsonArray(new JsonObject { ["codigo"] = "A", ["valor"] = "Área", ["orden"] = 1 }) },
            new JsonObject { ["codigo"] = "MR_TIPO_RIESGO", ["nombre"] = "Riesgo", ["elementos"] = new JsonArray(new JsonObject { ["codigo"] = "R", ["valor"] = "Riesgo", ["orden"] = 1 }) },
            new JsonObject { ["codigo"] = "MR_FRECUENCIA_1_5", ["nombre"] = "Frecuencia", ["elementos"] = new JsonArray(new JsonObject { ["codigo"] = "1", ["valor"] = "1", ["orden"] = 1 }) },
            new JsonObject { ["codigo"] = "MR_IMPACTO_1_5", ["nombre"] = "Impacto", ["elementos"] = new JsonArray(new JsonObject { ["codigo"] = "1", ["valor"] = "1", ["orden"] = 1 }) },
            new JsonObject { ["codigo"] = "MR_REGIMEN_AFECTADO", ["nombre"] = "Régimen", ["elementos"] = new JsonArray(new JsonObject { ["codigo"] = "I", ["valor"] = "I", ["orden"] = 1 }) },
            new JsonObject { ["codigo"] = "MR_EFECTIVIDAD_CONTROLES", ["nombre"] = "Efectividad", ["elementos"] = new JsonArray(new JsonObject { ["codigo"] = "1", ["valor"] = "1", ["orden"] = 1 }) },
            new JsonObject { ["codigo"] = "MR_RESPUESTA_RIESGO", ["nombre"] = "Respuesta", ["elementos"] = new JsonArray(new JsonObject { ["codigo"] = "E", ["valor"] = "Evitar", ["orden"] = 1 }) });
        root["secciones"] = new JsonArray(new JsonObject { ["campos"] = new JsonArray(
            new JsonObject { ["campoCanonicoId"] = 3, ["tipo"] = "selector-catalogo" },
            new JsonObject { ["campoCanonicoId"] = 4, ["tipo"] = "selector-catalogo" },
            new JsonObject { ["campoCanonicoId"] = 21, ["tipo"] = "selector-catalogo", ["codigoCatalogo"] = "MR_EFECTIVIDAD_CONTROLES" },
            new JsonObject { ["campoCanonicoId"] = 25, ["tipo"] = "selector-catalogo" },
            new JsonObject { ["campoCanonicoId"] = 29, ["tipo"] = "selector-catalogo" },
            new JsonObject { ["campoCanonicoId"] = 39, ["tipo"] = "selector-catalogo" },
            new JsonObject { ["campoCanonicoId"] = 14, ["tipo"] = "texto" }) });

        JsonObject result = JsonNode.Parse(CatalogosPlantillaInstitucional.AsociarCamposCanonicos(root.ToJsonString()))!.AsObject();
        JsonArray fields = result["secciones"]![0]!["campos"]!.AsArray();
        Assert.Null(fields[0]!["codigoCatalogo"]);
        Assert.Equal("MR_AREA_CONSOLIDADA", fields[1]!["codigoCatalogo"]!.GetValue<string>());
        Assert.Equal("MR_EFECTIVIDAD_CONTROLES", fields[2]!["codigoCatalogo"]!.GetValue<string>());
        Assert.Equal("MR_EFECTIVIDAD_CONTROLES", fields[3]!["codigoCatalogo"]!.GetValue<string>());
        Assert.Equal("MR_EFECTIVIDAD_CONTROLES", fields[4]!["codigoCatalogo"]!.GetValue<string>());
        Assert.Equal("MR_RESPUESTA_RIESGO", fields[5]!["codigoCatalogo"]!.GetValue<string>());
        Assert.Null(fields[6]!["codigoCatalogo"]);
        Assert.Equal("texto", fields[6]!["tipo"]!.GetValue<string>());
    }

    [Fact]
    public void AsociarCamposCanonicos_RechazaCatalogoIncompatibleYDependenciaAusente()
    {
        JsonObject incompatible = JsonNode.Parse(CrearDestino())!.AsObject();
        incompatible["catalogos"] = new JsonArray(new JsonObject { ["codigo"] = "AREA", ["nombre"] = "Área", ["elementos"] = new JsonArray(new JsonObject { ["codigo"] = "A", ["valor"] = "Área" }) });
        incompatible["secciones"]![0]!["campos"] = new JsonArray(new JsonObject { ["campoCanonicoId"] = 21, ["codigoCatalogo"] = "AREA" });
        Assert.Throws<InvalidOperationException>(() => CatalogosPlantillaInstitucional.ValidarAsociacionesCanonicas(incompatible.ToJsonString()));
        Assert.Throws<InvalidOperationException>(() => CatalogosPlantillaInstitucional.AsociarCamposCanonicos(incompatible.ToJsonString()));

        JsonObject ausente = JsonNode.Parse(CrearDestino())!.AsObject();
        ausente["secciones"]![0]!["campos"] = new JsonArray(new JsonObject { ["campoCanonicoId"] = 25, ["tipo"] = "selector-catalogo" });
        Assert.Throws<InvalidOperationException>(() => CatalogosPlantillaInstitucional.AsociarCamposCanonicos(ausente.ToJsonString()));
    }

    [Fact]
    public void ValidarAsociacionesCanonicas_RechazaCatalogoEnCampoTexto()
    {
        JsonObject definicion = JsonNode.Parse(CrearDestino())!.AsObject();
        definicion["secciones"]![0]!["campos"] = new JsonArray(new JsonObject
        {
            ["campoCanonicoId"] = 14,
            ["tipo"] = "texto",
            ["codigoCatalogo"] = "MR_EFECTIVIDAD_CONTROLES"
        });
        definicion["catalogos"] = new JsonArray(new JsonObject
        {
            ["codigo"] = "MR_EFECTIVIDAD_CONTROLES",
            ["nombre"] = "Escala sintética",
            ["elementos"] = new JsonArray(new JsonObject { ["codigo"] = "1", ["valor"] = "Uno" })
        });

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(
            () => CatalogosPlantillaInstitucional.ValidarAsociacionesCanonicas(definicion.ToJsonString()));

        Assert.Contains("no admite catálogo", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ValidarAsociacionesCanonicas_AceptaAreaTextualInicialYSelectorConSuCatalogoExplicito()
    {
        JsonObject definition = JsonNode.Parse(CrearDestino())!.AsObject();
        definition["secciones"]![0]!["campos"] = new JsonArray(new JsonObject
        {
            ["campoCanonicoId"] = 3,
            ["tipo"] = "texto"
        });
        CatalogosPlantillaInstitucional.ValidarAsociacionesCanonicas(definition.ToJsonString());

        definition["catalogos"] = new JsonArray(new JsonObject { ["codigo"] = "MR_AREA_PRINCIPAL" });
        definition["secciones"]![0]!["campos"]![0]!["tipo"] = "selector-catalogo";
        definition["secciones"]![0]!["campos"]![0]!["codigoCatalogo"] = "MR_AREA_PRINCIPAL";
        CatalogosPlantillaInstitucional.ValidarAsociacionesCanonicas(definition.ToJsonString());

        definition["secciones"]![0]!["campos"]![0]!["codigoCatalogo"] = "MR_AREA_RESPONSABLE";
        Assert.Throws<InvalidOperationException>(() => CatalogosPlantillaInstitucional.ValidarAsociacionesCanonicas(definition.ToJsonString()));

        definition["secciones"]![0]!["campos"]![0]!["codigoCatalogo"] = "AREA";
        Assert.Throws<InvalidOperationException>(() => CatalogosPlantillaInstitucional.ValidarAsociacionesCanonicas(definition.ToJsonString()));
    }

    [Fact]
    public void ValidarAsociacionesCanonicas_Campo14TextoInicialYSelectorExplicito_SoloAceptaMrAreaResponsableYRechazaOtros()
    {
        JsonObject definition = JsonNode.Parse(CrearDestino())!.AsObject();
        definition["secciones"]![0]!["campos"] = new JsonArray(new JsonObject
        {
            ["campoCanonicoId"] = 14,
            ["tipo"] = "texto"
        });
        CatalogosPlantillaInstitucional.ValidarAsociacionesCanonicas(definition.ToJsonString());

        definition["catalogos"] = new JsonArray(new JsonObject { ["codigo"] = "MR_AREA_RESPONSABLE" });
        JsonObject afterBind = JsonNode.Parse(CatalogosPlantillaInstitucional.AsociarCamposCanonicos(definition.ToJsonString()))!.AsObject();
        Assert.Equal("texto", afterBind["secciones"]![0]!["campos"]![0]!["tipo"]!.GetValue<string>());
        Assert.Null(afterBind["secciones"]![0]!["campos"]![0]!["codigoCatalogo"]);

        definition["secciones"]![0]!["campos"]![0]!["tipo"] = "selector-catalogo";
        Assert.Throws<InvalidOperationException>(() => CatalogosPlantillaInstitucional.ValidarAsociacionesCanonicas(definition.ToJsonString()));

        definition["secciones"]![0]!["campos"]![0]!["codigoCatalogo"] = "MR_AREA_RESPONSABLE";
        CatalogosPlantillaInstitucional.ValidarAsociacionesCanonicas(definition.ToJsonString());

        definition["secciones"]![0]!["campos"]![0]!["codigoCatalogo"] = "MR_AREA_PRINCIPAL";
        Assert.Throws<InvalidOperationException>(() => CatalogosPlantillaInstitucional.ValidarAsociacionesCanonicas(definition.ToJsonString()));

        definition["secciones"]![0]!["campos"]![0]!["codigoCatalogo"] = "mr_area_responsable";
        Assert.Throws<InvalidOperationException>(() => CatalogosPlantillaInstitucional.ValidarAsociacionesCanonicas(definition.ToJsonString()));

        definition["secciones"]![0]!["campos"]![0]!["codigoCatalogo"] = "MR_AREA_RESPONSABLE";
        definition["secciones"]![0]!["campos"]![0]!["catalogoCodigo"] = "AREA";
        Assert.Throws<InvalidOperationException>(() => CatalogosPlantillaInstitucional.ValidarAsociacionesCanonicas(definition.ToJsonString()));

        definition["secciones"]![0]!["campos"]![0]!.AsObject().Remove("catalogoCodigo");
        definition["catalogos"] = new JsonArray();
        Assert.Throws<InvalidOperationException>(() => CatalogosPlantillaInstitucional.ValidarAsociacionesCanonicas(definition.ToJsonString()));

        definition["catalogos"] = new JsonArray(
            new JsonObject { ["codigo"] = "MR_AREA_RESPONSABLE" },
            new JsonObject { ["codigo"] = "MR_AREA_RESPONSABLE" });
        Assert.Throws<InvalidOperationException>(() => CatalogosPlantillaInstitucional.ValidarAsociacionesCanonicas(definition.ToJsonString()));
    }

    [Fact]
    public void ValidarAsociacionesCanonicas_RechazaTipoSelectorEnCampoTextoAunqueNoDeclareCatalogo()
    {
        JsonObject definicion = JsonNode.Parse(CrearDestino())!.AsObject();
        definicion["secciones"]![0]!["campos"] = new JsonArray(new JsonObject
        {
            ["campoCanonicoId"] = 6,
            ["tipo"] = "selector-catalogo"
        });

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(
            () => CatalogosPlantillaInstitucional.ValidarAsociacionesCanonicas(definicion.ToJsonString()));

        Assert.Contains("requiere el tipo texto", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void CatalogosCanonicosObligatorios_UsanIdentidadNormalizadaDeLaPaleta()
    {
        Assert.True(CatalogosPlantillaInstitucional.EsCatalogoCanonicoObligatorio(" mr_area_principal "));
        Assert.True(CatalogosPlantillaInstitucional.EsCatalogoCanonicoObligatorio("MR_EFECTIVIDAD_CONTROLES"));
        Assert.False(CatalogosPlantillaInstitucional.EsCatalogoCanonicoObligatorio("MR_AREA_RESPONSABLE"));
        Assert.False(CatalogosPlantillaInstitucional.EsCatalogoCanonicoObligatorio("CATALOGO_SINTETICO"));
    }

    private static string CrearFuente()
    {
        var catalogos = new JsonArray();
        foreach ((string codigo, int cantidad) in Inventario)
        {
            var elementos = new JsonArray();
            for (int indice = 1; indice <= cantidad; indice++)
            {
                elementos.Add(new JsonObject
                {
                    ["codigo"] = $"SYN_{indice:D2}",
                    ["valor"] = $"Valor sintético {indice:D2}",
                    ["orden"] = indice,
                    ["metadatosOriginales"] = new JsonObject { ["prueba"] = true }
                });
            }
            catalogos.Add(new JsonObject
            {
                ["codigo"] = codigo,
                ["nombre"] = $"Nombre sintético {codigo}",
                ["elementos"] = elementos,
                ["metadatosOriginales"] = new JsonObject { ["fuente"] = "test" }
            });
        }

        return new JsonObject { ["catalogos"] = catalogos }.ToJsonString();
    }

    private static string CrearDestino() => new JsonObject
    {
        ["secciones"] = new JsonArray(new JsonObject
        {
            ["campos"] = new JsonArray(new JsonObject { ["codigoCatalogo"] = "MR_AREA_PRINCIPAL" })
        }),
        ["catalogos"] = new JsonArray(),
        ["extensionRaiz"] = new JsonObject { ["origen"] = "keep" }
    }.ToJsonString();

    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
}
