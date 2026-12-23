using System;
using System.Text.Json.Nodes;
using RL.API.Features.MatricesRiesgos.Domain;
using Xunit;

namespace RL.API.Tests.Features.MatricesRiesgos;

public sealed class CatalogoSnapshotBibliotecaTests
{
    [Fact]
    public void Leer_ConservaMetadatosYElementosRespaldoSinFabricarValores()
    {
        const string json = "{\"catalogos\":[{\"codigo\":\"CAT_X\",\"nombre\":\"Catálogo X\",\"extension\":{\"id\":7},\"elementosRespaldo\":[{\"codigo\":\"K\",\"valor\":\"Valor\",\"orden\":4,\"extensionElemento\":true}]}]}";
        var item = Assert.Single(CatalogoSnapshotBiblioteca.Leer(json));
        Assert.Equal("CAT_X", item.Codigo);
        Assert.Equal("Valor", item.Elementos[0]!["valor"]!.GetValue<string>());
        Assert.True(item.Snapshot["extension"]!["id"]!.GetValue<int>() == 7);
        Assert.True(item.Elementos[0]!["extensionElemento"]!.GetValue<bool>());
    }

    [Theory]
    [InlineData("root-array", "{\"catalogos\":[{\"codigo\":\"CAT_X\",\"nombre\":\"Catálogo X\",\"elementos\":[{\"codigo\":\"A\",\"valor\":\"Alpha\"}]}]}")]
    [InlineData("root-map", "{\"catalogos\":{\"CAT_X\":{\"codigo\":\"CAT_X\",\"nombre\":\"Catálogo X\",\"elementos\":[{\"codigo\":\"A\",\"valor\":\"Alpha\"}]}}}")]
    [InlineData("nested-array", "{\"definicionFormulario\":{\"catalogos\":[{\"codigo\":\"CAT_X\",\"nombre\":\"Catálogo X\",\"elementos\":[{\"codigo\":\"A\",\"valor\":\"Alpha\"}]}]}}")]
    [InlineData("nested-map", "{\"definicionFormulario\":{\"catalogos\":{\"CAT_X\":{\"codigo\":\"CAT_X\",\"nombre\":\"Catálogo X\",\"elementos\":[{\"codigo\":\"A\",\"valor\":\"Alpha\"}]}}}}")]
    public void Leer_AceptaFormasDeCatalogoSerializadasPorElConstructor(string _, string json)
    {
        CatalogoSnapshotBiblioteca.Catalogo catalogo = Assert.Single(CatalogoSnapshotBiblioteca.Leer(json));

        Assert.Equal("CAT_X", catalogo.Codigo);
        Assert.Equal("Catálogo X", catalogo.Nombre);
        Assert.Equal("Alpha", catalogo.Elementos[0]!["valor"]!.GetValue<string>());
        Assert.Equal("CAT_X", catalogo.Snapshot["codigo"]!.GetValue<string>());
    }

    [Fact]
    public void Leer_RecuperaIdentidadDeMapaYSnapshotInstitucionalLaHacePersistible()
    {
        const string json = """
            {"definicionFormulario":{"catalogos":{"CAT_MAP":{"nombre":"Mapa","extension":{"keep":true},"elementos":[{"codigo":"A","valor":"Uno"}]}}}}
            """;

        CatalogoSnapshotBiblioteca.Catalogo catalogo = Assert.Single(CatalogoSnapshotBiblioteca.Leer(json));
        JsonObject institucional = CatalogoSnapshotBiblioteca.CrearSnapshotInstitucional(catalogo);

        Assert.Equal("CAT_MAP", catalogo.Codigo);
        Assert.Null(catalogo.Snapshot["codigo"]);
        Assert.Equal("CAT_MAP", institucional["codigo"]!.GetValue<string>());
        Assert.True(institucional["extension"]!["keep"]!.GetValue<bool>());
        string nuevaDefinicion = CatalogoSnapshotBiblioteca.Combinar("{\"catalogos\":[]}", [institucional.ToJsonString()]);
        Assert.Equal("CAT_MAP", CatalogoSnapshotBiblioteca.Leer(nuevaDefinicion).Single().Codigo);
    }

    [Fact]
    public void SnapshotsEquivalentes_IgnoraSoloRepresentacionDeIdentidadYRechazaConflictos()
    {
        JsonObject desdeMapa = JsonNode.Parse("{\"nombre\":\"Mapa\",\"elementos\":[{\"codigo\":\"A\",\"valor\":\"Uno\"}]}")!.AsObject();
        JsonObject desdeBiblioteca = JsonNode.Parse("{\"codigo\":\"CAT_MAP\",\"nombre\":\"Mapa\",\"elementos\":[{\"codigo\":\"A\",\"valor\":\"Uno\"}]}")!.AsObject();
        JsonObject conflictivo = JsonNode.Parse("{\"codigo\":\"OTRO\",\"nombre\":\"Mapa\",\"elementos\":[{\"codigo\":\"A\",\"valor\":\"Uno\"}]}")!.AsObject();

        Assert.True(CatalogoSnapshotBiblioteca.SnapshotsEquivalentes("CAT_MAP", desdeMapa, desdeBiblioteca));
        Assert.Throws<InvalidOperationException>(() => CatalogoSnapshotBiblioteca.SnapshotsEquivalentes("CAT_MAP", desdeMapa, conflictivo));
        Assert.Throws<InvalidOperationException>(() => CatalogoSnapshotBiblioteca.Leer(
            "{\"catalogos\":{\"CAT_MAP\":{\"codigo\":\"OTRO\",\"nombre\":\"Mapa\",\"elementos\":[{\"codigo\":\"A\",\"valor\":\"Uno\"}]}}}"));
    }

    [Fact]
    public void SnapshotsEquivalentes_IgnoraMetadatosAgregadosPorLaBibliotecaYConservaMetadatosDeOrigen()
    {
        JsonObject draftSnapshot = JsonNode.Parse("""
            {"codigo":"CAT_X","nombre":"Catálogo X","elementos":[{"codigo":"A","valor":"Uno","orden":1}],"metadatosOriginales":{"catalogoId":12,"catalogoVersion":3,"catalogoHash":"HASH-DRAFT","rolSemantico":"AREA","estadoAprobacion":"PERSISTED","sourceKey":"ORIGINAL-7"}}
            """)!.AsObject();
        JsonObject revisionSnapshot = JsonNode.Parse("""
            {"codigo":"CAT_X","nombre":"Catálogo X","elementos":[{"codigo":"A","valor":"Uno","orden":1}],"metadatosOriginales":{"sourceKey":"ORIGINAL-7"}}
            """)!.AsObject();

        Assert.True(CatalogoSnapshotBiblioteca.SnapshotsEquivalentes("CAT_X", draftSnapshot, revisionSnapshot));

        revisionSnapshot["metadatosOriginales"]!["sourceKey"] = "ALTERED";
        Assert.False(CatalogoSnapshotBiblioteca.SnapshotsEquivalentes("CAT_X", draftSnapshot, revisionSnapshot));
        revisionSnapshot["metadatosOriginales"]!["sourceKey"] = "ORIGINAL-7";
        revisionSnapshot["elementos"]![0]!["valor"] = "Changed";
        Assert.False(CatalogoSnapshotBiblioteca.SnapshotsEquivalentes("CAT_X", draftSnapshot, revisionSnapshot));
    }

    [Fact]
    public void SnapshotDeReferenciaDelConstructor_ResuelveLaFuenteYConservaSuIdentidadVersionYHash()
    {
        JsonObject revisionCentral = JsonNode.Parse("""
            {"codigo":"CAT_CENTRAL","nombre":"Catálogo central","elementos":[{"codigo":"A","valor":"Alpha","orden":1}],"metadatosOriginales":{"sourceKey":"origen-1"}}
            """)!.AsObject();
        JsonObject snapshotFuente = (JsonObject)revisionCentral.DeepClone();
        snapshotFuente["metadatosOriginales"]!["catalogoId"] = 42;
        snapshotFuente["metadatosOriginales"]!["catalogoVersion"] = 3;
        snapshotFuente["metadatosOriginales"]!["catalogoHash"] = "sha-central-3";
        snapshotFuente["metadatosOriginales"]!["rolSemantico"] = "CAPTURA";
        snapshotFuente["metadatosOriginales"]!["estadoAprobacion"] = "APPROVED";
        JsonObject referenciaConstructor = new()
        {
            ["codigo"] = "CAT_CENTRAL",
            ["nombre"] = "Catálogo central",
            ["elementosFuente"] = "elementos",
            ["elementos"] = snapshotFuente["elementos"]!.DeepClone(),
            ["metadatosOriginales"] = snapshotFuente
        };

        Assert.Same(snapshotFuente, CatalogoSnapshotBiblioteca.ResolverContenidoFuente(referenciaConstructor));
        JsonObject? metadata = CatalogoSnapshotBiblioteca.ResolverMetadatosIdentidad(referenciaConstructor);
        Assert.Equal(42, metadata!["catalogoId"]!.GetValue<int>());
        Assert.Equal(3, metadata["catalogoVersion"]!.GetValue<int>());
        Assert.Equal("sha-central-3", metadata["catalogoHash"]!.GetValue<string>());
        Assert.True(CatalogoSnapshotBiblioteca.SnapshotsEquivalentes("CAT_CENTRAL", revisionCentral, referenciaConstructor));

        CatalogoSnapshotBiblioteca.ObtenerOCrearMetadatosIdentidad(referenciaConstructor)["estadoAprobacion"] = "APPROVED";
        Assert.Equal("APPROVED", referenceSnapshotState(referenciaConstructor));
        Assert.True(CatalogoSnapshotBiblioteca.SnapshotsEquivalentes("CAT_CENTRAL", revisionCentral, referenciaConstructor));

        JsonObject referenciaConNombreDistinto = (JsonObject)referenciaConstructor.DeepClone();
        referenciaConNombreDistinto["nombre"] = "Otro catálogo";
        Assert.False(CatalogoSnapshotBiblioteca.SnapshotsEquivalentes("CAT_CENTRAL", revisionCentral, referenciaConNombreDistinto));

        referenciaConstructor["metadatosOriginales"]!["elementos"]![0]!["valor"] = "Altered";
        Assert.False(CatalogoSnapshotBiblioteca.SnapshotsEquivalentes("CAT_CENTRAL", revisionCentral, referenciaConstructor));

        static string referenceSnapshotState(JsonObject envelope) =>
            envelope["metadatosOriginales"]!["metadatosOriginales"]!["estadoAprobacion"]!.GetValue<string>();
    }

    [Theory]
    [InlineData("root-array", "{\"catalogos\":[]}", "catalogos", "array")]
    [InlineData("root-map", "{\"catalogos\":{}}", "catalogos", "map")]
    [InlineData("nested-array", "{\"definicionFormulario\":{\"catalogos\":[]}}", "definicionFormulario.catalogos", "array")]
    [InlineData("nested-map", "{\"definicionFormulario\":{\"catalogos\":{}}}", "definicionFormulario.catalogos", "map")]
    public void Combinar_PreservaUbicacionYRepresentacionOriginal(string _, string borrador, string ubicacion, string forma)
    {
        const string snapshot = "{\"codigo\":\"CAT_NEW\",\"nombre\":\"Nuevo\",\"elementos\":[{\"codigo\":\"A\",\"valor\":\"Alpha\"}]}";

        string merged = CatalogoSnapshotBiblioteca.Combinar(borrador, [snapshot]);
        string repeated = CatalogoSnapshotBiblioteca.Combinar(merged, [snapshot]);
        JsonObject root = JsonNode.Parse(repeated)!.AsObject();
        JsonNode catalogos = ubicacion == "catalogos" ? root["catalogos"]! : root["definicionFormulario"]!["catalogos"]!;
        Assert.Equal(forma, catalogos is JsonArray ? "array" : "map");
        Assert.Equal("CAT_NEW", forma == "array"
            ? catalogos[0]!["codigo"]!.GetValue<string>()
            : catalogos["CAT_NEW"]!["codigo"]!.GetValue<string>());
        Assert.Single(CatalogoSnapshotBiblioteca.Leer(repeated));
    }

    [Fact]
    public void Leer_YCombinar_RechazanFormatoDesconocidoNuloOYUbicacionAmbigua()
    {
        Assert.Throws<InvalidOperationException>(() => CatalogoSnapshotBiblioteca.Leer("{\"catalogos\":null}"));
        Assert.Throws<InvalidOperationException>(() => CatalogoSnapshotBiblioteca.Leer("{\"definicionFormulario\":\"no-es-un-objeto\"}"));
        Assert.Throws<InvalidOperationException>(() => CatalogoSnapshotBiblioteca.Leer("{\"catalogos\":{\"CAT_X\":\"not-an-object\"}}"));
        Assert.Throws<InvalidOperationException>(() => CatalogoSnapshotBiblioteca.Leer("{\"catalogos\":[],\"definicionFormulario\":{\"catalogos\":[]}}"));
        Assert.Throws<InvalidOperationException>(() => CatalogoSnapshotBiblioteca.Combinar("{\"catalogos\":[],\"definicionFormulario\":{\"catalogos\":[]}}", []));
    }

    [Fact]
    public void Combinar_IncorporaCatalogosNuevosEsIdempotenteYPreservaExtensiones()
    {
        string snapshot = "{\"codigo\":\"CAT_NEW\",\"nombre\":\"Nuevo\",\"extension\":\"keep\",\"elementos\":[{\"codigo\":\"A\",\"valor\":\"Alpha\",\"orden\":1}]}";
        const string draft = "{\"secciones\":[],\"catalogos\":[],\"rootExtension\":42}";
        string merged = CatalogoSnapshotBiblioteca.Combinar(draft, [snapshot]);
        string repeated = CatalogoSnapshotBiblioteca.Combinar(merged, [snapshot]);
        JsonObject root = JsonNode.Parse(repeated)!.AsObject();
        Assert.Single(root["catalogos"]!.AsArray());
        Assert.Equal("keep", root["catalogos"]![0]!["extension"]!.GetValue<string>());
        Assert.Equal(42, root["rootExtension"]!.GetValue<int>());
    }

    [Fact]
    public void Leer_RechazaCatalogosVaciosCodigosDuplicadosYElementosDuplicados()
    {
        Assert.Throws<InvalidOperationException>(() => CatalogoSnapshotBiblioteca.Leer("{\"catalogos\":[{\"codigo\":\"C\",\"nombre\":\"C\",\"elementos\":[]}]}"));
        Assert.Throws<InvalidOperationException>(() => CatalogoSnapshotBiblioteca.Leer("{\"catalogos\":[{\"codigo\":\"C\",\"nombre\":\"C\",\"elementos\":[{\"codigo\":\"A\",\"valor\":\"1\"},{\"codigo\":\"a\",\"valor\":\"2\"}]}]}"));
        Assert.Throws<InvalidOperationException>(() => CatalogoSnapshotBiblioteca.Leer("{\"catalogos\":[{\"codigo\":\"C\",\"nombre\":\"C\",\"elementos\":[{\"codigo\":\"A\",\"valor\":\"1\"},{\"codigo\":\"B\",\"valor\":\"2\"}]},{\"codigo\":\"c\",\"nombre\":\"C\",\"elementos\":[{\"codigo\":\"A\",\"valor\":\"1\"}]}]}"));
    }

    [Fact]
    public void Combinar_RechazaConflictoSinSobrescribirSnapshotExistente()
    {
        const string existing = "{\"codigo\":\"CAT_X\",\"nombre\":\"Anterior\",\"elementos\":[{\"codigo\":\"A\",\"valor\":\"A\"}]}";
        const string incoming = "{\"codigo\":\"CAT_X\",\"nombre\":\"Nuevo\",\"elementos\":[{\"codigo\":\"A\",\"valor\":\"A\"}]}";
        string draft = "{\"catalogos\":[" + existing + "]}";
        Assert.Throws<InvalidOperationException>(() => CatalogoSnapshotBiblioteca.Combinar(draft, [incoming]));
        Assert.Equal("Anterior", JsonNode.Parse(draft)!["catalogos"]![0]!["nombre"]!.GetValue<string>());
    }
}
