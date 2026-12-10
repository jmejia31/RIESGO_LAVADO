using System.Text.Json.Nodes;
using System.Text.Json;
using RL.API.Features.Catalogos.Contracts;
using RL.API.Features.MatricesRiesgos.Domain;
using Xunit;

namespace RL.API.Tests.Features.MatricesRiesgos;

public sealed class CatalogLibraryMergerTests
{
    [Fact]
    public void DraftAndInReviewCatalogs_AreExcludedWhileApprovedAndLegacyReviewAreEligible()
    {
        CatalogoMatricesDto draftCatalog = new(42, "MR_AREA_PRINCIPAL", "Áreas institucionales", true,
            [new ElementoCatalogoMatricesDto(51, "AREA_1", "Área uno", 1, true)],
            1, "DRAFT", "HASH-DRAFT", null);
        CatalogoMatricesDto reviewCatalog = new(43, "MR_AREA_RESPONSABLE", "Área responsable", true,
            [new ElementoCatalogoMatricesDto(52, "RESP_1", "Cumplimiento", 1, true)],
            1, "IN_REVIEW", "HASH-REV", null);
        CatalogoMatricesDto legacyCatalog = new(44, "MR_TIPO_RIESGO", "Tipo de riesgo", true,
            [new ElementoCatalogoMatricesDto(53, "TR_1", "Operativo", 1, true)],
            1, "LEGACY_REVIEW", "HASH-LEG", "CAPTURA");
        JsonNode draft = JsonNode.Parse("""{"secciones":[{"campos":[{"campoCanonicoId":3,"tipo":"texto"}]}],"catalogos":[]}""")!;

        CatalogMergeResult result = CatalogLibraryMerger.IncludeApproved(draft, [draftCatalog, reviewCatalog, legacyCatalog], replaceForNewDraft: true);
        JsonObject definition = Assert.IsType<JsonObject>(result.Definition);

        JsonObject areaField = Assert.IsType<JsonObject>(definition["secciones"]![0]!["campos"]![0]);
        Assert.Equal("texto", areaField["tipo"]!.GetValue<string>());
        Assert.Null(areaField["codigoCatalogo"]);
        Assert.Equal(1, result.Added);
        Assert.Empty(result.Conflicts);
        Assert.Single(definition["catalogos"]!.AsArray());
        Assert.Equal("MR_TIPO_RIESGO", definition["catalogos"]![0]!["codigo"]!.GetValue<string>());
        Assert.Equal("LEGACY_REVIEW", definition["catalogos"]![0]!["metadatosOriginales"]!["estadoAprobacion"]!.GetValue<string>());
        Assert.Equal("HASH-LEG", definition["catalogos"]![0]!["metadatosOriginales"]!["catalogoHash"]!.GetValue<string>());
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

    [Fact]
    public void V1EditableDraftWith11InitialCatalogs_Incorporates4CalculationCatalogsWithoutDuplicatesAndDetectsRevisionConflict()
    {
        var initial11Spec = new (long Id, string Code, string Name, int Count, int Rev)[]
        {
            (26, "MR_AREA_PRINCIPAL", "Área principal", 22, 1),
            (27, "MR_AREA_RESPONSABLE", "Área responsable", 35, 1),
            (28, "MR_AREA_CONSOLIDADA", "Área consolidada", 1, 1),
            (29, "MR_TIPO_RIESGO", "Tipos de Riesgo", 12, 1),
            (30, "MR_FRECUENCIA_1_5", "Escala de Frecuencia", 5, 1),
            (31, "MR_IMPACTO_1_5", "Escala de Impacto", 5, 1),
            (32, "MR_REGIMEN_AFECTADO", "Régimen afectado", 7, 4),
            (33, "MR_EFECTIVIDAD_CONTROLES", "Efectividad de controles", 6, 1),
            (34, "MR_RESPUESTA_RIESGO", "Respuesta al riesgo", 4, 1),
            (35, "MON_ESTADO_RIESGO", "Estado del riesgo", 3, 1),
            (36, "MON_ESTADO_CONTROL", "Estado del control", 3, 1)
        };
        var calc4Spec = new (long Id, string Code, string Name, int Count)[]
        {
            (40, "CAT_NIVEL_RIESGO", "Nivel de Riesgo Canonico (1-9)", 9),
            (41, "CAT_EFECTIVIDAD_ESCALA", "Escala de Efectividad de Controles", 6),
            (42, "CAT_EFECTIVIDAD_NIVEL", "Nivel Numerico de Efectividad", 6),
            (43, "CAT_EFECTIVIDAD_PORCENTAJE", "Porcentaje de Efectividad", 6)
        };

        CatalogoMatricesDto[] initial11 = initial11Spec.Select(spec => new CatalogoMatricesDto(
            spec.Id, spec.Code, spec.Name, true,
            Enumerable.Range(1, spec.Count).Select(i => new ElementoCatalogoMatricesDto(spec.Id * 100 + i, i.ToString(), $"Valor {i}", i, true)).ToArray(),
            spec.Rev, "PERSISTED", $"HASH-{spec.Code}-V{spec.Rev}", null)).ToArray();

        CatalogoMatricesDto[] calc4 = calc4Spec.Select(spec => new CatalogoMatricesDto(
            spec.Id, spec.Code, spec.Name, true,
            Enumerable.Range(1, spec.Count).Select(i => new ElementoCatalogoMatricesDto(spec.Id * 100 + i, i.ToString(), $"Calc {i}", i, true)).ToArray(),
            1, "PERSISTED", $"HASH-{spec.Code}-V1", "CALCULO")).ToArray();

        CatalogoMatricesDto[] inactive3 = new[] { (37L, "prue"), (38L, "PRUE"), (39L, "prueba") }
            .Select(item => new CatalogoMatricesDto(
                item.Item1, item.Item2, $"Prueba {item.Item1}", false,
                [new ElementoCatalogoMatricesDto(item.Item1 * 100 + 1, "X", "Inactivo", 1, false)],
                1, "PERSISTED", $"HASH-{item.Item1}", null)).ToArray();

        JsonNode initialV1Draft = CatalogLibraryMerger.IncludeApproved(
            JsonNode.Parse("""
                {"secciones":[{"id":"s1","titulo":"Identificación","campos":[{"campoCanonicoId":5,"clave":"tipo_riesgo","tipo":"selector-catalogo","codigoCatalogo":"MR_TIPO_RIESGO"},{"campoCanonicoId":14,"clave":"dueno_riesgo","tipo":"texto"}]}],"catalogos":[]}
                """)!,
            initial11,
            replaceForNewDraft: true,
            preserveFieldBindings: true).Definition;
        Assert.Equal(11, initialV1Draft["catalogos"]!.AsArray().Count);

        CatalogoMatricesDto[] fullLibrary18 = initial11.Concat(calc4).Concat(inactive3).ToArray();
        CatalogMergeResult incorporated = CatalogLibraryMerger.IncludeApproved(
            initialV1Draft, fullLibrary18, replaceForNewDraft: false, preserveFieldBindings: true);

        Assert.Equal(4, incorporated.Added);
        Assert.Empty(incorporated.Conflicts);
        JsonArray mergedCatalogs = Assert.IsType<JsonArray>(incorporated.Definition["catalogos"]);
        Assert.Equal(15, mergedCatalogs.Count);
        Assert.Equal(130, mergedCatalogs.OfType<JsonObject>().Sum(c => c["elementos"]!.AsArray().Count));
        Assert.Equal(15, mergedCatalogs.OfType<JsonObject>().Select(c => c["codigo"]!.GetValue<string>()).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        foreach (string calcCode in calc4Spec.Select(c => c.Code))
        {
            JsonObject calcObj = Assert.Single(mergedCatalogs.OfType<JsonObject>(), c => c["codigo"]!.GetValue<string>() == calcCode);
            Assert.Equal("CALCULO", CatalogoSnapshotBiblioteca.LeerRolSemantico(calcObj));
        }
        // Existing field bindings preserved untouched
        JsonArray fields = incorporated.Definition["secciones"]![0]!["campos"]!.AsArray();
        Assert.Equal("MR_TIPO_RIESGO", fields[0]!["codigoCatalogo"]!.GetValue<string>());
        Assert.Null(fields[1]!["codigoCatalogo"]);

        // Idempotent second execution produces 0 additions and 0 conflicts
        CatalogMergeResult repeated = CatalogLibraryMerger.IncludeApproved(
            incorporated.Definition, fullLibrary18, replaceForNewDraft: false, preserveFieldBindings: true);
        Assert.Equal(0, repeated.Added);
        Assert.Empty(repeated.Conflicts);

        // Divergent previous revision (e.g. MR_REGIMEN_AFECTADO rev 1 in draft vs rev 4 in library) fails closed with conflict
        JsonNode divergentV1 = initialV1Draft.DeepClone();
        JsonObject regimenSnapshot = Assert.Single(divergentV1["catalogos"]!.AsArray().OfType<JsonObject>(), c => c["codigo"]!.GetValue<string>() == "MR_REGIMEN_AFECTADO");
        regimenSnapshot["metadatosOriginales"]!["catalogoVersion"] = 1;
        regimenSnapshot["metadatosOriginales"]!["catalogoHash"] = "HASH-MR_REGIMEN_AFECTADO-V1";
        CatalogMergeResult conflict = CatalogLibraryMerger.IncludeApproved(
            divergentV1, fullLibrary18, replaceForNewDraft: false, preserveFieldBindings: true);
        Assert.Contains("MR_REGIMEN_AFECTADO", conflict.Conflicts);
    }

    private static CatalogoMatricesDto[] CreateLibrary(int count) => Enumerable.Range(1, count)
        .Select(index => new CatalogoMatricesDto(index, index == 1 ? "MR_AREA_PRINCIPAL" : index == 2 ? "MR_TIPO_RIESGO" : index == 3 ? "MR_AREA_CONSOLIDADA" : $"CAT_{index:00}",
            $"Catálogo {index}", true, new[] { new ElementoCatalogoMatricesDto(index * 10, "A", "Opción A", 1, true) },
            1, "APPROVED", $"HASH{index:00}", index == 1 ? "AREA" : index == 2 ? "RISK_TYPE" : index == 3 ? "AREA_CONSOLIDATED" : "CUSTOM"))
        .ToArray();
}
