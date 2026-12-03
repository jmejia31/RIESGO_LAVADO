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
