using System.Text.Json.Nodes;
using System.Text.Json;
using RL.API.Features.Catalogos.Contracts;
using RL.API.Features.MatricesRiesgos.Domain;
using Xunit;

namespace RL.API.Tests.Features.MatricesRiesgos;

public sealed class CatalogLibraryMergerTests
{
    [Fact]
    public void PersistedDraftCatalog_IsReusableAcrossFamiliesAndBindsOnlyItsCanonicalCode()
    {
        CatalogoMatricesDto draftCatalog = new(42, "MR_AREA_PRINCIPAL", "Áreas institucionales", true,
            [new ElementoCatalogoMatricesDto(51, "AREA_1", "Área uno", 1, true)],
            1, "DRAFT", "HASH-DRAFT", null);
        JsonNode draft = JsonNode.Parse("""{"secciones":[{"campos":[{"campoCanonicoId":3,"tipo":"texto"}]}],"catalogos":[]}""")!;

        CatalogMergeResult result = CatalogLibraryMerger.IncludeApproved(draft, [draftCatalog], replaceForNewDraft: true);
        JsonObject definition = Assert.IsType<JsonObject>(result.Definition);

        JsonObject areaField = Assert.IsType<JsonObject>(definition["secciones"]![0]!["campos"]![0]);
        Assert.Equal("texto", areaField["tipo"]!.GetValue<string>());
        Assert.Null(areaField["codigoCatalogo"]);
        Assert.Equal("DRAFT", definition["catalogos"]![0]!["metadatosOriginales"]!["estadoAprobacion"]!.GetValue<string>());
        Assert.Equal("HASH-DRAFT", definition["catalogos"]![0]!["metadatosOriginales"]!["catalogoHash"]!.GetValue<string>());

        areaField["tipo"] = "selector-catalogo";
        areaField["codigoCatalogo"] = "MR_AREA_PRINCIPAL";
        CatalogMergeResult reused = CatalogLibraryMerger.IncludeApproved(
            definition, [draftCatalog], replaceForNewDraft: false, preserveFieldBindings: true);

        JsonObject reusedDefinition = Assert.IsType<JsonObject>(reused.Definition);
        Assert.Equal("MR_AREA_PRINCIPAL", reusedDefinition["secciones"]![0]!["campos"]![0]!["codigoCatalogo"]!.GetValue<string>());
        Assert.Equal(0, reused.Added);
        Assert.Empty(reused.Conflicts);
    }

    [Fact]
    public void ApprovedRevision_UpdatesGovernedValuesAndPreservesLegacyElementMetadata()
    {
        JsonObject legacy = JsonNode.Parse("""
            {"codigo":"MR_AREA_PRINCIPAL","nombre":"Nombre original","elementos":[
              {"codigo":"A","valor":"Etiqueta original","orden":7,"porcentaje":85,"nivel":4,"clavePersistente":"4"}],
             "metadatosOriginales":{"origen":"MP01-v1","contrato":"catalogo-institucional"}}
            """)!.AsObject();
        CatalogoMatricesDto approved = new(3, "MR_AREA_PRINCIPAL", "Áreas principales", true,
            [new ElementoCatalogoMatricesDto(31, "A", "Etiqueta aprobada", 1, true)],
            2, "PERSISTED", "HASH-APPROVED", "AREA");

        CatalogMergeResult merged = CatalogLibraryMerger.IncludeApproved(
            JsonNode.Parse("{\"catalogos\":[]}")!, [approved], replaceForNewDraft: true,
            ownerDesignatedLegacySnapshots: [legacy], legacySourceVersionId: "17", legacySourceHash: "HASH-SOURCE");

        JsonObject snapshot = Assert.IsType<JsonObject>(Assert.IsType<JsonArray>(
            Assert.IsType<JsonObject>(merged.Definition)["catalogos"])[0]);
        JsonObject item = Assert.IsType<JsonObject>(Assert.IsType<JsonArray>(snapshot["elementos"])[0]);
        Assert.Equal("Etiqueta aprobada", item["valor"]!.GetValue<string>());
        Assert.Equal(1, item["orden"]!.GetValue<int>());
        Assert.Equal(85, item["porcentaje"]!.GetValue<int>());
        Assert.Equal(4, item["nivel"]!.GetValue<int>());
        Assert.Equal("4", item["clavePersistente"]!.GetValue<string>());
        Assert.Equal("catalogo-institucional", snapshot["metadatosOriginales"]!["contrato"]!.GetValue<string>());
        Assert.Equal("HASH-APPROVED", snapshot["metadatosOriginales"]!["catalogoHash"]!.GetValue<string>());
    }

    [Fact]
    public void OwnerDesignatedMp01Snapshot_RecoversAllElevenCatalogsAndOneHundredThreeItemsWithoutChangingSnapshotData()
    {
        string sourceJson = CreateLegacySource();
        string hash = LegacyCatalogSnapshotSource.Hash(sourceJson);
        IReadOnlyList<JsonObject> snapshots = LegacyCatalogSnapshotSource.Read(sourceJson, hash, hash);
        JsonNode draft = JsonNode.Parse("""{"secciones":[{"campos":[{"campoCanonicoId":3,"tipo":"texto"},{"campoCanonicoId":10},{"campoCanonicoId":14,"tipo":"texto"}]}],"catalogos":[]}""")!;

        CatalogMergeResult recovered = CatalogLibraryMerger.IncludeApproved(draft, [], replaceForNewDraft: false,
            ownerDesignatedLegacySnapshots: snapshots, legacySourceVersionId: "702", legacySourceHash: hash);
        CatalogMergeResult repeated = CatalogLibraryMerger.IncludeApproved(recovered.Definition, [], replaceForNewDraft: false,
            ownerDesignatedLegacySnapshots: snapshots, legacySourceVersionId: "702", legacySourceHash: hash);

        JsonObject definition = Assert.IsType<JsonObject>(repeated.Definition);
        JsonArray catalogs = Assert.IsType<JsonArray>(definition["catalogos"]);
        Assert.Equal(11, catalogs.Count);
        Assert.Equal(103, catalogs.Sum(item => Assert.IsType<JsonArray>(item!["elementos"]).Count));
        Assert.Equal(11, recovered.Added);
        Assert.Equal(0, repeated.Added);
        Assert.Empty(repeated.Conflicts);
        Assert.Equal("texto", definition["secciones"]![0]!["campos"]![0]!["tipo"]!.GetValue<string>());
        Assert.Null(definition["secciones"]![0]!["campos"]![0]!["codigoCatalogo"]);
        Assert.Equal("MR_FRECUENCIA_1_5", definition["secciones"]![0]!["campos"]![1]!["codigoCatalogo"]!.GetValue<string>());
        Assert.Equal("texto", definition["secciones"]![0]!["campos"]![2]!["tipo"]!.GetValue<string>());
        JsonObject area = Assert.IsType<JsonObject>(catalogs.Single(item => item!["codigo"]!.GetValue<string>() == "MR_AREA_PRINCIPAL"));
        Assert.Equal("metadata-original-area", area["metadatosOriginales"]!["sourceKey"]!.GetValue<string>());
        Assert.Equal("702", area["procedenciaRecuperacion"]!["versionId"]!.GetValue<string>());
        Assert.Equal("element-metadata", area["elementos"]![0]!["metadata"]!.GetValue<string>());
    }

    [Fact]
    public void OwnerDesignatedMp01Snapshot_RejectsHashMismatchAndIncompleteInventory()
    {
        string source = CreateLegacySource();
        string hash = LegacyCatalogSnapshotSource.Hash(source);
        Assert.Throws<InvalidOperationException>(() => LegacyCatalogSnapshotSource.Read(source, "wrong", hash));

        JsonObject root = JsonNode.Parse(source)!.AsObject();
        JsonArray area = root["catalogos"]!.AsArray();
        area.RemoveAt(0);
        string incomplete = root.ToJsonString();
        string incompleteHash = LegacyCatalogSnapshotSource.Hash(incomplete);
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() =>
            LegacyCatalogSnapshotSource.Read(incomplete, incompleteHash, incompleteHash));
        Assert.Contains("MR_AREA_PRINCIPAL", exception.Message);
    }

    [Fact]
    public void OwnerDesignatedMp01Snapshot_RequiresBothMonitoringCatalogsWithThreeItemsEach()
    {
        JsonObject source = JsonNode.Parse(CreateLegacySource())!.AsObject();
        JsonArray catalogs = Assert.IsType<JsonArray>(source["catalogos"]);
        catalogs.RemoveAt(catalogs.IndexOf(catalogs.Single(item => item!["codigo"]!.GetValue<string>() == "MON_ESTADO_RIESGO")));
        string changed = source.ToJsonString();
        string hash = LegacyCatalogSnapshotSource.Hash(changed);

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() =>
            LegacyCatalogSnapshotSource.Read(changed, hash, hash));

        Assert.Contains("MON_ESTADO_RIESGO", error.Message);
        Assert.Contains("no contiene", error.Message);
    }

    [Fact]
    public void OwnerDesignatedMp01Snapshot_PreservesExactSourceCountsWhenReferenceCountsDiffer()
    {
        JsonObject source = JsonNode.Parse(CreateLegacySource())!.AsObject();
        JsonObject consolidated = Assert.IsType<JsonObject>(Assert.IsType<JsonArray>(source["catalogos"])
            .Single(item => item!["codigo"]!.GetValue<string>() == "MR_AREA_CONSOLIDADA"));
        JsonArray items = Assert.IsType<JsonArray>(consolidated["elementos"]);
        items.Add(new JsonObject { ["codigo"] = "SOURCE_ONLY_A", ["valor"] = "Etiqueta original A", ["orden"] = 2 });
        items.Add(new JsonObject { ["codigo"] = "SOURCE_ONLY_B", ["valor"] = "Etiqueta original B", ["orden"] = 3 });
        string changed = source.ToJsonString();
        string hash = LegacyCatalogSnapshotSource.Hash(changed);

        IReadOnlyList<JsonObject> recovered = LegacyCatalogSnapshotSource.Read(changed, hash, hash);

        Assert.Equal(11, recovered.Count);
        Assert.Equal(105, recovered.Sum(catalog => catalog["elementos"]!.AsArray().Count));
        Assert.Equal(3, recovered.Single(catalog => catalog["codigo"]!.GetValue<string>() == "MR_AREA_CONSOLIDADA")["elementos"]!.AsArray().Count);
        Assert.True(JsonNode.DeepEquals(consolidated, recovered.Single(catalog => catalog["codigo"]!.GetValue<string>() == "MR_AREA_CONSOLIDADA")));
    }

    [Fact]
    public void OwnerDesignatedMp01Snapshot_PreservesAdditionalSavedCatalogsAfterValidatingRequiredEleven()
    {
        JsonObject source = JsonNode.Parse(CreateLegacySource())!.AsObject();
        JsonArray sourceCatalogs = Assert.IsType<JsonArray>(source["catalogos"]);
        sourceCatalogs.Add(new JsonObject
        {
            ["codigo"] = "OWNER_ADDED_10",
            ["nombre"] = "Catálogo agregado y guardado",
            ["elementos"] = new JsonArray(new JsonObject
            {
                ["codigo"] = "PERSISTENT_KEY_10", ["valor"] = "Valor original", ["orden"] = 1, ["datoAdicional"] = "preservar"
            }),
            ["metadatosOriginales"] = new JsonObject { ["origen"] = "MP01-v1" }
        });
        sourceCatalogs.Add(new JsonObject
        {
            ["codigo"] = "OWNER_ADDED_11",
            ["nombre"] = "Otro catálogo guardado",
            ["elementos"] = new JsonArray(new JsonObject { ["codigo"] = "PERSISTENT_KEY_11", ["valor"] = "Otro valor", ["orden"] = 1 })
        });
        string sourceJson = source.ToJsonString();
        string hash = LegacyCatalogSnapshotSource.Hash(sourceJson);
        IReadOnlyList<JsonObject> snapshots = LegacyCatalogSnapshotSource.Read(sourceJson, hash, hash);

        CatalogMergeResult result = CatalogLibraryMerger.IncludeApproved(
            JsonNode.Parse("{\"catalogos\":[]}")!, [], replaceForNewDraft: true,
            ownerDesignatedLegacySnapshots: snapshots, legacySourceVersionId: "17", legacySourceHash: hash);

        JsonArray merged = Assert.IsType<JsonArray>(Assert.IsType<JsonObject>(result.Definition)["catalogos"]);
        Assert.Equal(13, merged.Count);
        Assert.Equal(105, merged.Sum(item => item!["elementos"]!.AsArray().Count));
        JsonObject recovered = Assert.IsType<JsonObject>(merged.Single(item => item!["codigo"]!.GetValue<string>() == "OWNER_ADDED_10"));
        Assert.Equal("preservar", recovered["elementos"]![0]!["datoAdicional"]!.GetValue<string>());
        Assert.Equal("MP01-v1", recovered["metadatosOriginales"]!["origen"]!.GetValue<string>());
        Assert.Single(recovered["elementos"]!.AsArray());
    }

    [Fact]
    public void OwnerDesignatedMp01Source_IgnoresInvalidRowsAndAcceptsIdenticalDuplicateSnapshots()
    {
        string source = CreateLegacySource();
        string hash = LegacyCatalogSnapshotSource.Hash(source);
        LegacyCatalogSnapshotSource.ResolvedSource resolved = LegacyCatalogSnapshotSource.Select(
        [
            new LegacyCatalogSnapshotSource.SourceCandidate(1, "{\"catalogos\":[]}", LegacyCatalogSnapshotSource.Hash("{\"catalogos\":[]}")),
            new LegacyCatalogSnapshotSource.SourceCandidate(2, source, hash),
            new LegacyCatalogSnapshotSource.SourceCandidate(3, source, hash)
        ]);

        Assert.Equal(2, resolved.VersionId);
        Assert.Equal(11, resolved.Catalogs.Count);
        Assert.Equal(103, resolved.Catalogs.Sum(catalog => catalog["elementos"]!.AsArray().Count));
    }

    [Fact]
    public void OwnerDesignatedMp01Source_RejectsDifferentValidSnapshotsInsteadOfChoosingArbitrarily()
    {
        string source = CreateLegacySource();
        JsonObject changed = JsonNode.Parse(source)!.AsObject();
        changed["catalogos"]![0]!["nombre"] = "Nombre distinto";
        string conflicting = changed.ToJsonString();

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => LegacyCatalogSnapshotSource.Select(
        [
            new LegacyCatalogSnapshotSource.SourceCandidate(1, source, LegacyCatalogSnapshotSource.Hash(source)),
            new LegacyCatalogSnapshotSource.SourceCandidate(2, conflicting, LegacyCatalogSnapshotSource.Hash(conflicting))
        ]));
        Assert.Contains("snapshots canónicos diferentes", exception.Message);
    }

    private static string CreateLegacySource()
    {
        (string Code, string Name, int Count)[] definitions =
        [
            ("MR_AREA_PRINCIPAL", "Áreas principales", 22),
            ("MR_AREA_RESPONSABLE", "Áreas responsables", 35),
            ("MR_AREA_CONSOLIDADA", "Áreas consolidadas", 1),
            ("MR_TIPO_RIESGO", "Tipos de riesgo", 12),
            ("MR_FRECUENCIA_1_5", "Escala de Frecuencia", 5),
            ("MR_IMPACTO_1_5", "Escala de Impacto", 5),
            ("MR_REGIMEN_AFECTADO", "Regímenes afectados", 7),
            ("MR_EFECTIVIDAD_CONTROLES", "Escala de efectividad de controles", 6),
            ("MR_RESPUESTA_RIESGO", "Respuesta al Riesgo", 4),
            ("MON_ESTADO_RIESGO", "Estado del riesgo", 3),
            ("MON_ESTADO_CONTROL", "Estado del control", 3)
        ];
        var catalogs = new JsonArray();
        foreach ((string code, string name, int count) in definitions)
        {
            var items = new JsonArray();
            for (int index = 1; index <= count; index++)
                items.Add(new JsonObject { ["codigo"] = $"K{index}", ["valor"] = $"Opción {index}", ["orden"] = index, ["metadata"] = "element-metadata" });
            catalogs.Add(new JsonObject
            {
                ["codigo"] = code,
                ["nombre"] = name,
                ["elementos"] = items,
                ["metadatosOriginales"] = new JsonObject { ["sourceKey"] = "metadata-original-area" }
            });
        }
        return new JsonObject { ["catalogos"] = catalogs }.ToJsonString(new JsonSerializerOptions { WriteIndented = false });
    }

    [Fact]
    public void NewDraft_UsesAllApprovedSnapshotsAndBindsOnlyCanonicalCompatibleFields()
    {
        CatalogoMatricesDto[] library = CreateLibrary(9);
        JsonNode definition = JsonNode.Parse("""
            {"secciones":[{"campos":[{"campoCanonicoId":3,"tipo":"texto"},{"campoCanonicoId":4},{"campoCanonicoId":5},{"campoCanonicoId":14,"clave":"dueno_riesgo","tipo":"texto"}]}],"catalogos":[]}
            """)!;

        CatalogMergeResult result = CatalogLibraryMerger.IncludeApproved(definition, library, replaceForNewDraft: true);

        Assert.Equal(9, result.Added);
        Assert.Empty(result.Conflicts);
        JsonObject root = Assert.IsType<JsonObject>(result.Definition);
        JsonArray catalogs = Assert.IsType<JsonArray>(root["catalogos"]);
        Assert.Equal(9, catalogs.Count);
        Assert.Equal("texto", root["secciones"]![0]! ["campos"]![0]!["tipo"]!.GetValue<string>());
        Assert.Null(root["secciones"]![0]! ["campos"]![0]!["codigoCatalogo"]);
        Assert.Equal("MR_AREA_CONSOLIDADA", root["secciones"]![0]! ["campos"]![1]!["codigoCatalogo"]!.GetValue<string>());
        Assert.Equal("MR_TIPO_RIESGO", root["secciones"]![0]! ["campos"]![2]!["codigoCatalogo"]!.GetValue<string>());
        Assert.Equal("dueno_riesgo", root["secciones"]![0]! ["campos"]![3]!["clave"]!.GetValue<string>());
        Assert.Equal("texto", root["secciones"]![0]! ["campos"]![3]!["tipo"]!.GetValue<string>());
        Assert.Null(root["secciones"]![0]! ["campos"]![3]!["codigoCatalogo"]);
    }

    [Fact]
    public void Recovery_IsIdempotent_PreservesCustomSnapshotsAndDetectsTampering()
    {
        CatalogoMatricesDto[] library = CreateLibrary(9);
        JsonNode draft = JsonNode.Parse("""
            {"secciones":[{"nombre":"Propia","campos":[{"campoCanonicoId":14,"etiqueta":"preservar"}]}],"catalogos":[{"codigo":"CUSTOM","nombre":"Personal","elementos":[{"codigo":"A","valor":"a","orden":1}]}],"reglas":[{"id":"R1"}]}
            """)!;

        CatalogMergeResult first = CatalogLibraryMerger.IncludeApproved(draft, library, replaceForNewDraft: false);
        CatalogMergeResult second = CatalogLibraryMerger.IncludeApproved(first.Definition, library, replaceForNewDraft: false);

        Assert.Equal(9, first.Added);
        Assert.Equal(0, second.Added);
        JsonObject root = Assert.IsType<JsonObject>(second.Definition);
        JsonArray catalogs = Assert.IsType<JsonArray>(root["catalogos"]);
        Assert.Equal(10, catalogs.Count);
        Assert.Contains(catalogs, node => node!["codigo"]!.GetValue<string>() == "CUSTOM");
        Assert.Equal("R1", root["reglas"]![0]!["id"]!.GetValue<string>());

        JsonObject tampered = Assert.IsType<JsonObject>(catalogs.First(node => node!["codigo"]!.GetValue<string>() == "CAT_04"));
        tampered["elementos"]![0]!["valor"] = "modificado";
        CatalogMergeResult conflict = CatalogLibraryMerger.IncludeApproved(root, library, replaceForNewDraft: false);
        Assert.Contains("CAT_04", conflict.Conflicts);
        Assert.Equal(0, conflict.Added);
    }

    [Fact]
    public void LibraryOnlyRecovery_PreservesExistingFormDesignAndIsIdempotent()
    {
        CatalogoMatricesDto[] library = CreateLibrary(9);
        JsonNode draft = JsonNode.Parse("""
            {"identidad":"v2","definicionFormulario":{"secciones":[{"id":"s1","titulo":"Diseño previo","campos":[
              {"campoCanonicoId":3,"tipo":"texto","etiqueta":"Área sin asociación"},
              {"campoCanonicoId":4,"tipo":"selector-catalogo"},
              {"campoCanonicoId":5,"tipo":"selector-catalogo","codigoCatalogo":"MR_TIPO_RIESGO"},
              {"campoCanonicoId":14,"tipo":"texto"}]}],"catalogos":[],"reglas":[{"id":"R1"}]}}
            """)!;
        JsonNode expectedDesign = draft.DeepClone();
        expectedDesign["definicionFormulario"]!.AsObject().Remove("catalogos");

        CatalogMergeResult recovered = CatalogLibraryMerger.IncludeApproved(
            draft, library, replaceForNewDraft: false, preserveFieldBindings: true);
        Assert.Equal(9, recovered.Added);
        Assert.Empty(recovered.Conflicts);
        Assert.Equal(9, recovered.Definition["definicionFormulario"]!["catalogos"]!.AsArray().Count);
        JsonNode actualDesign = recovered.Definition.DeepClone();
        actualDesign["definicionFormulario"]!.AsObject().Remove("catalogos");
        Assert.True(JsonNode.DeepEquals(expectedDesign, actualDesign));

        string firstJson = recovered.Definition.ToJsonString();
        CatalogMergeResult repeated = CatalogLibraryMerger.IncludeApproved(
            recovered.Definition, library, replaceForNewDraft: false, preserveFieldBindings: true);
        Assert.Equal(0, repeated.Added);
        Assert.Empty(repeated.Conflicts);
        Assert.Equal(firstJson, repeated.Definition.ToJsonString());
    }

    [Fact]
    public void Recovery_AddsNewlyApprovedCatalogWithoutReplacingPriorApprovedSnapshots()
    {
        JsonNode draft = JsonNode.Parse("{\"catalogos\":[]}")!;
        CatalogMergeResult first = CatalogLibraryMerger.IncludeApproved(draft, CreateLibrary(9), replaceForNewDraft: false);
        CatalogMergeResult second = CatalogLibraryMerger.IncludeApproved(first.Definition, CreateLibrary(10), replaceForNewDraft: false);

        Assert.Equal(1, second.Added);
        Assert.Equal(10, Assert.IsType<JsonArray>(Assert.IsType<JsonObject>(second.Definition)["catalogos"]).Count);
    }

    [Fact]
    public void NewVersion_RefreshesOnlyGovernedSnapshotsAndPreservesCustomCatalogs()
    {
        CatalogoMatricesDto original = CreateLibrary(1)[0];
        JsonNode source = CatalogLibraryMerger.IncludeApproved(
            JsonNode.Parse("{\"catalogos\":[]}")!, [original], replaceForNewDraft: true).Definition;
        CatalogoMatricesDto newer = original with
        {
            Id = 101,
            Version = 2,
            Nombre = "Catálogo actualizado",
            Hash = "HASH-V2",
            Elementos = [new ElementoCatalogoMatricesDto(1001, "B", "Opción B", 1, true)]
        };
        JsonObject root = Assert.IsType<JsonObject>(source);
        Assert.IsType<JsonArray>(root["catalogos"]).Add(new JsonObject
        {
            ["codigo"] = "CUSTOM",
            ["nombre"] = "Personalizado",
            ["elementos"] = new JsonArray()
        });

        CatalogMergeResult result = CatalogLibraryMerger.IncludeApproved(
            source, [newer], replaceForNewDraft: false, refreshGovernedSnapshots: true);

        JsonArray catalogs = Assert.IsType<JsonArray>(Assert.IsType<JsonObject>(result.Definition)["catalogos"]);
        Assert.Equal(2, catalogs.Count);
        JsonObject refreshed = Assert.IsType<JsonObject>(catalogs.Single(item => item!["codigo"]!.GetValue<string>() == newer.Codigo));
        Assert.Equal(2, refreshed["metadatosOriginales"]!["catalogoVersion"]!.GetValue<int>());
        Assert.Equal("Opción B", refreshed["elementos"]![0]!["valor"]!.GetValue<string>());
        Assert.Contains(catalogs, item => item!["codigo"]!.GetValue<string>() == "CUSTOM");
        Assert.Empty(result.Conflicts);
    }

    private static CatalogoMatricesDto[] CreateLibrary(int count) => Enumerable.Range(1, count)
        .Select(index => new CatalogoMatricesDto(index, index == 1 ? "MR_AREA_PRINCIPAL" : index == 2 ? "MR_TIPO_RIESGO" : index == 3 ? "MR_AREA_CONSOLIDADA" : $"CAT_{index:00}",
            $"Catálogo {index}", true, new[] { new ElementoCatalogoMatricesDto(index * 10, "A", "Opción A", 1, true) },
            1, "APPROVED", $"HASH{index:00}", index == 1 ? "AREA" : index == 2 ? "RISK_TYPE" : index == 3 ? "AREA_CONSOLIDATED" : "CUSTOM"))
        .ToArray();
}
