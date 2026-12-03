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
    public void CombinarFaltantes_PreservaBibliotecaYLlevaCatalogoManualDeFamilia()
    {
        const string definicion = """
            {"catalogos":[{"codigo":"COMPARTIDO","nombre":"Aprobado","elementos":[{"codigo":"A","valor":"Actual"}]}]}
            """;
        const string snapshotCompartidoAntiguo = """
            {"codigo":"COMPARTIDO","nombre":"Legado","elementos":[{"codigo":"A","valor":"Anterior"}]}
            """;
        const string snapshotManual = """
            {"codigo":"MANUAL_FAMILIA","nombre":"Catálogo manual","extension":{"origen":"v1"},"elementos":[{"codigo":"X","valor":"Valor X"}]}
            """;

        string combinado = CatalogoSnapshotBiblioteca.CombinarFaltantes(
            definicion, [snapshotCompartidoAntiguo, snapshotManual]);

        CatalogoSnapshotBiblioteca.Catalogo[] catalogos = CatalogoSnapshotBiblioteca.Leer(combinado).ToArray();
        Assert.Equal(2, catalogos.Length);
        Assert.Equal("Actual", catalogos.Single(c => c.Codigo == "COMPARTIDO").Elementos[0]!["valor"]!.GetValue<string>());
        var manual = catalogos.Single(c => c.Codigo == "MANUAL_FAMILIA");
        Assert.Equal("v1", manual.Snapshot["extension"]!["origen"]!.GetValue<string>());
    }

    [Fact]
    public void CombinarFaltantes_AdmiteMapaAnidadoSinDuplicarNiMoverSnapshots()
    {
        const string definicion = """
            {"definicionFormulario":{"catalogos":{"MANUAL":{"nombre":"Manual","elementos":[{"codigo":"A","valor":"Uno"}]}}}}
            """;
        const string manualRepetido = """
            {"codigo":"MANUAL","nombre":"Anterior","elementos":[{"codigo":"A","valor":"Otro"}]}
            """;
        const string manualNuevo = """
            {"codigo":"OTRO","nombre":"Otro","elementos":[{"codigo":"B","valor":"Dos"}]}
            """;

        string combinado = CatalogoSnapshotBiblioteca.CombinarFaltantes(definicion, [manualRepetido, manualNuevo]);
        JsonObject root = JsonNode.Parse(combinado)!.AsObject();
        JsonObject catalogos = root["definicionFormulario"]!["catalogos"]!.AsObject();

        Assert.Equal(2, catalogos.Count);
        Assert.Equal("Uno", catalogos["MANUAL"]!["elementos"]![0]!["valor"]!.GetValue<string>());
        Assert.Equal("Dos", catalogos["OTRO"]!["elementos"]![0]!["valor"]!.GetValue<string>());
        Assert.Null(root["catalogos"]);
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

