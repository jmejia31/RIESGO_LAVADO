using System.Text.Json.Nodes;
using RL.API.Features.Catalogos.Contracts;

namespace RL.API.Features.MatricesRiesgos.Domain;

/// <summary>Applies the persisted, integrity-checked catalog library to a draft JSON.</summary>
public static class CatalogLibraryMerger
{
    private static readonly IReadOnlyDictionary<long, (string Role, string Code)> CanonicalBindings = new Dictionary<long, (string, string)>
    {
        [4] = ("AREA_CONSOLIDATED", "MR_AREA_CONSOLIDADA"),
        [5] = ("RISK_TYPE", "MR_TIPO_RIESGO"),
        [10] = ("FREQUENCY", "MR_FRECUENCIA_1_5"),
        [11] = ("IMPACT", "MR_IMPACTO_1_5"),
        [15] = ("REGIME", "MR_REGIMEN_AFECTADO"),
        [21] = ("CONTROL_EFFECTIVENESS", "MR_EFECTIVIDAD_CONTROLES"),
        [25] = ("CONTROL_EFFECTIVENESS", "MR_EFECTIVIDAD_CONTROLES"),
        [29] = ("CONTROL_EFFECTIVENESS", "MR_EFECTIVIDAD_CONTROLES"),
        [39] = ("RISK_RESPONSE", "MR_RESPUESTA_RIESGO")
    };

    public static CatalogMergeResult IncludeApproved(
        JsonNode definition,
        IReadOnlyList<CatalogoMatricesDto> approved,
        bool replaceForNewDraft,
        bool refreshGovernedSnapshots = false,
        IReadOnlyList<JsonObject>? ownerDesignatedLegacySnapshots = null,
        string? legacySourceVersionId = null,
        string? legacySourceHash = null,
        bool preserveFieldBindings = false)
    {
        ArgumentNullException.ThrowIfNull(definition);
        JsonObject target = FindDefinitionObject(definition);
        JsonNode? existingNode = target["catalogos"] ?? target["catálogos"];
        List<JsonObject> existing = ReadCatalogs(existingNode);
        var conflicts = new List<string>();
        var additions = new List<JsonObject>();
        var replacements = new Dictionary<string, JsonObject>(StringComparer.OrdinalIgnoreCase);
        var additionByCode = new Dictionary<string, JsonObject>(StringComparer.OrdinalIgnoreCase);

        foreach (JsonObject sourceSnapshot in ownerDesignatedLegacySnapshots ?? Array.Empty<JsonObject>())
        {
            string code = ReadString(sourceSnapshot, "codigo", "code")?.Trim()
                ?? throw new InvalidOperationException("Un snapshot heredado carece de código.");
            JsonObject snapshot = (JsonObject)sourceSnapshot.DeepClone();
            snapshot["procedenciaRecuperacion"] = new JsonObject
            {
                ["familiaCodigo"] = "MP01",
                ["version"] = 1,
                ["versionId"] = legacySourceVersionId,
                ["versionHash"] = legacySourceHash,
                ["tipo"] = "OWNER_DESIGNATED_LEGACY_SNAPSHOT"
            };
            additionByCode.Add(code, snapshot);
        }

        CatalogoMatricesDto[] eligible = approved.Where(c => (c.Estado is "APPROVED" or "PERSISTED" or "LEGACY_REVIEW") && c.Activo).ToArray();
        var duplicateCodes = eligible.GroupBy(c => c.Codigo.Trim(), StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() != 1).Select(group => group.Key).ToArray();
        if (duplicateCodes.Length != 0)
            throw new InvalidOperationException($"La biblioteca aprobada contiene códigos duplicados: {string.Join(", ", duplicateCodes)}.");

        foreach (CatalogoMatricesDto catalog in eligible)
        {
            string code = catalog.Codigo?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(code) || catalog.Id <= 0 || catalog.Version <= 0
                || string.IsNullOrWhiteSpace(catalog.Hash) || catalog.Elementos.Count == 0)
                throw new InvalidOperationException("La biblioteca contiene un catálogo aprobado sin identidad, versión, hash u opciones válidos.");
            JsonObject? current = existing.FirstOrDefault(item => ReadString(item, "codigo", "code") is string currentCode
                && string.Equals(currentCode, code, StringComparison.OrdinalIgnoreCase));
            if (!replaceForNewDraft && current is not null)
            {
                if (!SnapshotMatches(current, catalog))
                {
                    JsonObject? source = CatalogoSnapshotBiblioteca.ResolverMetadatosIdentidad(current);
                    bool isGovernedSnapshot = source is not null
                        && ReadLong(source, "catalogoId") > 0
                        && string.Equals(ReadString(source, "estadoAprobacion"), "APPROVED", StringComparison.Ordinal);
                    if (refreshGovernedSnapshots && isGovernedSnapshot) replacements[code] = ToSnapshot(catalog);
                    else conflicts.Add(code);
                }
                continue;
            }
            JsonObject approvedSnapshot = ToSnapshot(catalog);
            if (additionByCode.ContainsKey(code))
            {
                // A governed, published catalog is authoritative for a new draft.
                // Existing drafts are handled above and are never silently replaced.
                additionByCode[code] = ToSnapshot(catalog, additionByCode[code]);
            }
            else additionByCode.Add(code, approvedSnapshot);
        }

        if (!replaceForNewDraft)
        {
            foreach ((string code, JsonObject snapshot) in additionByCode.ToArray())
            {
                JsonObject? current = existing.FirstOrDefault(item => string.Equals(
                    ReadString(item, "codigo", "code"), code, StringComparison.OrdinalIgnoreCase));
                if (current is null) continue;
                if (!EquivalentWithoutRecoveryProvenance(current, snapshot)) conflicts.Add(code);
                additionByCode.Remove(code);
            }
        }
        additions.AddRange(additionByCode.Values);

        // A new form receives every persisted active catalog snapshot. Recovery
        // keeps existing custom snapshots and adds missing global snapshots.
        List<JsonObject> merged = replaceForNewDraft
            ? additions
            : existing.Select(item =>
            {
                string? code = ReadString(item, "codigo", "code");
                return code is not null && replacements.TryGetValue(code, out JsonObject? replacement)
                    ? replacement
                    : item;
            }).Concat(additions).ToList();
        target.Remove("catalogos");
        target.Remove("catálogos");
        if (existingNode is JsonObject)
        {
            var map = new JsonObject();
            foreach (JsonObject item in merged)
            {
                string key = ReadString(item, "codigo", "code")?.Trim()
                    ?? throw new InvalidOperationException("Un snapshot de catálogo carece de código.");
                if (map.ContainsKey(key)) throw new InvalidOperationException($"Hay catálogos duplicados en la definición: {key}.");
                map[key] = item.DeepClone();
            }
            target["catalogos"] = map;
        }
        else target["catalogos"] = new JsonArray(merged.Select(item => (JsonNode?)item).ToArray());

        // A library-only recovery must not change the existing form design or
        // silently associate fields that the administrator left unbound.
        if (!preserveFieldBindings)
        {
            BindInitialCanonicalFields(target, approved, onlyUnbound: !replaceForNewDraft);
            BindLegacyCanonicalFields(target, ownerDesignatedLegacySnapshots, onlyUnbound: !replaceForNewDraft);
        }
        return new CatalogMergeResult(definition, additions.Count, conflicts);
    }

    private static void BindLegacyCanonicalFields(JsonObject definition, IReadOnlyList<JsonObject>? snapshots, bool onlyUnbound)
    {
        if (snapshots is null || definition["secciones"] is not JsonArray sections) return;
        var codes = snapshots.Select(item => ReadString(item, "codigo", "code"))
            .Where(code => !string.IsNullOrWhiteSpace(code)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (JsonObject field in sections.OfType<JsonObject>().SelectMany(section => (section["campos"] as JsonArray ?? new JsonArray()).OfType<JsonObject>()))
        {
            if (onlyUnbound && !string.IsNullOrWhiteSpace(ReadString(field, "codigoCatalogo"))) continue;
            if (!CanonicalBindings.TryGetValue(ReadLong(field, "campoCanonicoId"), out var contract)) continue;
            if (codes.Contains(contract.Code)
                && MatrizRiesgosCatalogoCanonico.EsCatalogoCompatibleConCampo(ReadLong(field, "campoCanonicoId"), contract.Code))
                field["codigoCatalogo"] = contract.Code;
        }
    }

    private static void BindInitialCanonicalFields(JsonObject definition, IReadOnlyList<CatalogoMatricesDto> approved, bool onlyUnbound)
    {
        if (definition["secciones"] is not JsonArray sections) return;
        foreach (JsonObject field in sections.OfType<JsonObject>().SelectMany(section => (section["campos"] as JsonArray ?? new JsonArray()).OfType<JsonObject>()))
        {
            if (onlyUnbound && !string.IsNullOrWhiteSpace(ReadString(field, "codigoCatalogo"))) continue;
            if (!CanonicalBindings.TryGetValue(ReadLong(field, "campoCanonicoId"), out var contract)) continue;
            CatalogoMatricesDto[] matches = approved.Where(c => (c.Estado is "APPROVED" or "PERSISTED" or "LEGACY_REVIEW") && c.Activo
                && (c.RolSemantico is null || string.Equals(c.RolSemantico, contract.Role, StringComparison.Ordinal))
                && string.Equals(c.Codigo, contract.Code, StringComparison.OrdinalIgnoreCase)
                && MatrizRiesgosCatalogoCanonico.EsCatalogoCompatibleConCampo(ReadLong(field, "campoCanonicoId"), c.Codigo)).ToArray();
            if (matches.Length == 1) field["codigoCatalogo"] = matches[0].Codigo;
        }
    }

    private static JsonObject ToSnapshot(CatalogoMatricesDto catalog, JsonObject? preservedSnapshot = null)
    {
        JsonObject result = preservedSnapshot is null
            ? new JsonObject()
            : (JsonObject)CatalogoSnapshotBiblioteca.ResolverContenidoFuente(preservedSnapshot).DeepClone();
        result["codigo"] = catalog.Codigo;
        result["nombre"] = catalog.Nombre;
        var originalItems = (preservedSnapshot?["elementos"] as JsonArray ?? new JsonArray())
            .OfType<JsonObject>()
            .Where(item => ReadString(item, "codigo", "code") is not null)
            .ToDictionary(item => ReadString(item, "codigo", "code")!, item => item, StringComparer.OrdinalIgnoreCase);
        result["elementos"] = new JsonArray(catalog.Elementos.Where(item => item.Activo).OrderBy(item => item.Orden)
            .Select(item =>
            {
                JsonObject projected = originalItems.TryGetValue(item.Codigo, out JsonObject? original)
                    ? (JsonObject)original.DeepClone()
                    : new JsonObject();
                projected["codigo"] = item.Codigo;
                projected["valor"] = item.Valor;
                projected["orden"] = item.Orden;
                return (JsonNode?)projected;
            }).ToArray());
        JsonObject metadata = result["metadatosOriginales"] as JsonObject ?? new JsonObject();
        metadata["catalogoId"] = catalog.Id;
        metadata["catalogoVersion"] = catalog.Version;
        metadata["catalogoHash"] = catalog.Hash;
        metadata["rolSemantico"] = catalog.RolSemantico;
        metadata["estadoAprobacion"] = catalog.Estado;
        result["metadatosOriginales"] = metadata;
        return result;
    }


    private static bool SnapshotMatches(JsonObject snapshot, CatalogoMatricesDto catalog)
    {
        JsonObject content = CatalogoSnapshotBiblioteca.ResolverContenidoFuente(snapshot);
        JsonObject? metadata = CatalogoSnapshotBiblioteca.ResolverMetadatosIdentidad(snapshot);
        if (metadata is null
            || ReadLong(metadata, "catalogoId") != catalog.Id
            || ReadLong(metadata, "catalogoVersion") != catalog.Version
            || !string.Equals(ReadString(metadata, "catalogoHash"), catalog.Hash, StringComparison.Ordinal)
            || !string.Equals(ReadString(content, "codigo", "code"), catalog.Codigo, StringComparison.Ordinal)
            || !string.Equals(ReadString(content, "nombre", "name"), catalog.Nombre, StringComparison.Ordinal)) return false;

        string? actualRole = CatalogoSnapshotBiblioteca.LeerRolSemantico(content);
        string? expectedRole = string.IsNullOrWhiteSpace(catalog.RolSemantico) ? null : catalog.RolSemantico.Trim().ToUpperInvariant();
        if (!string.Equals(actualRole, expectedRole, StringComparison.Ordinal)) return false;

        JsonObject expected = ToSnapshot(catalog);
        JsonArray? actualItems = content["elementos"] as JsonArray;
        JsonArray? expectedItems = expected["elementos"] as JsonArray;
        if (actualItems is null || expectedItems is null || actualItems.Count != expectedItems.Count) return false;
        for (int index = 0; index < actualItems.Count; index++)
        {
            if (actualItems[index] is not JsonObject actual || expectedItems[index] is not JsonObject wanted
                || !string.Equals(ReadString(actual, "codigo", "code"), ReadString(wanted, "codigo"), StringComparison.Ordinal)
                || !string.Equals(ReadString(actual, "valor", "value"), ReadString(wanted, "valor"), StringComparison.Ordinal)
                || ReadLong(actual, "orden") != ReadLong(wanted, "orden")) return false;
        }
        return true;
    }

    private static bool EquivalentWithoutRecoveryProvenance(JsonObject current, JsonObject source)
    {
        JsonObject currentComparable = (JsonObject)CatalogoSnapshotBiblioteca.ResolverContenidoFuente(current).DeepClone();
        JsonObject sourceComparable = (JsonObject)CatalogoSnapshotBiblioteca.ResolverContenidoFuente(source).DeepClone();
        currentComparable.Remove("procedenciaRecuperacion");
        sourceComparable.Remove("procedenciaRecuperacion");
        return JsonNode.DeepEquals(currentComparable, sourceComparable);
    }

    private static JsonObject FindDefinitionObject(JsonNode definition)
    {
        if (definition is not JsonObject root) throw new InvalidOperationException("La definición del formulario debe ser un objeto JSON.");
        return root["definicionFormulario"] as JsonObject ?? root;
    }

    private static List<JsonObject> ReadCatalogs(JsonNode? node) => node switch
    {
        JsonArray array => array.OfType<JsonObject>().Select(item => (JsonObject)item.DeepClone()).ToList(),
        JsonObject map => map.Select(item => item.Value is JsonObject catalog ? (JsonObject)catalog.DeepClone() : null).OfType<JsonObject>().ToList(),
        _ => new List<JsonObject>()
    };

    private static string? ReadString(JsonObject obj, params string[] names)
    {
        foreach (string name in names) if (obj[name] is JsonValue value && value.TryGetValue<string>(out string? text)) return text;
        return null;
    }

    private static long ReadLong(JsonObject obj, string name)
    {
        if (obj[name] is JsonValue value)
        {
            if (value.TryGetValue<long>(out long number)) return number;
            if (value.TryGetValue<int>(out int integer)) return integer;
            if (value.TryGetValue<decimal>(out decimal decimalNumber) && decimalNumber == decimal.Truncate(decimalNumber)
                && decimalNumber >= long.MinValue && decimalNumber <= long.MaxValue) return (long)decimalNumber;
        }
        return 0;
    }
}

public sealed record CatalogMergeResult(JsonNode Definition, int Added, IReadOnlyList<string> Conflicts);
