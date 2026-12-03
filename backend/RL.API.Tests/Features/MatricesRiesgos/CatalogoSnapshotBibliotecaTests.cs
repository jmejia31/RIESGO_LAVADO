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
