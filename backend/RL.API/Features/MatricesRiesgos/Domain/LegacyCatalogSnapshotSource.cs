using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace RL.API.Features.MatricesRiesgos.Domain;

/// <summary>Validates and extracts the owner-designated, read-only MP01 v1 catalog snapshots.</summary>
public static class LegacyCatalogSnapshotSource
{
    public sealed record SourceCandidate(long VersionId, string Json, string Hash);
    public sealed record ResolvedSource(long VersionId, string Json, string Hash, IReadOnlyList<JsonObject> Catalogs);
    private static readonly IReadOnlyDictionary<string, int> ExpectedCatalogs = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
    {
        ["MR_AREA_PRINCIPAL"] = 22,
        ["MR_AREA_RESPONSABLE"] = 35,
        ["MR_AREA_CONSOLIDADA"] = 1,
        ["MR_TIPO_RIESGO"] = 12,
        ["MR_FRECUENCIA_1_5"] = 5,
        ["MR_IMPACTO_1_5"] = 5,
        ["MR_REGIMEN_AFECTADO"] = 7,
        ["MR_EFECTIVIDAD_CONTROLES"] = 6,
        ["MR_RESPUESTA_RIESGO"] = 4
    };

    public static IReadOnlyList<JsonObject> Read(string json, string storedHash, string computedHash)
    {
        if (!string.Equals(storedHash, computedHash, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("El hash de MP01 v1 no coincide con su definición JSON; se rechazó la recuperación de catálogos.");

        JsonNode root = JsonNode.Parse(json) ?? throw new InvalidOperationException("La definición fuente MP01 v1 está vacía.");
        JsonObject definition = root is JsonObject obj && obj["definicionFormulario"] is JsonObject nested ? nested
            : root as JsonObject ?? throw new InvalidOperationException("La definición fuente MP01 v1 no es un objeto JSON.");
        JsonNode? catalogNode = definition["catalogos"] ?? definition["catálogos"];
        List<JsonObject> catalogs = catalogNode switch
        {
            JsonArray array => array.OfType<JsonObject>().Select(item => (JsonObject)item.DeepClone()).ToList(),
            JsonObject map => map.Select(entry => entry.Value is JsonObject item ? (JsonObject)item.DeepClone() : null).OfType<JsonObject>().ToList(),
            _ => throw new InvalidOperationException("MP01 v1 no contiene snapshots de catálogo recuperables.")
        };

        var byCode = new Dictionary<string, JsonObject>(StringComparer.OrdinalIgnoreCase);
        foreach (JsonObject catalog in catalogs)
        {
            string code = ReadString(catalog, "codigo", "code")?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(code) || !byCode.TryAdd(code, catalog))
                throw new InvalidOperationException("MP01 v1 contiene un catálogo sin código o con códigos duplicados.");
            if (string.IsNullOrWhiteSpace(ReadString(catalog, "nombre", "name")))
                throw new InvalidOperationException($"El snapshot {code} no conserva el nombre descriptivo original.");
            if (catalog["elementos"] is not JsonArray items || items.Count == 0)
                throw new InvalidOperationException($"El snapshot {code} no contiene elementos.");
        }

        foreach ((string code, int expectedCount) in ExpectedCatalogs)
        {
            if (!byCode.TryGetValue(code, out JsonObject? catalog))
                throw new InvalidOperationException($"MP01 v1 no contiene el catálogo institucional esperado {code}.");
            JsonArray items = (JsonArray)catalog["elementos"]!;
            if (items.Count != expectedCount)
                throw new InvalidOperationException($"El snapshot {code} tiene {items.Count} elementos; se esperaban {expectedCount}. No se recuperaron snapshots incompletos.");
            ValidateItems(code, items);
        }

        // MP01 v1 is the owner-designated source of the original nine, but it
        // may also contain catalogs added later and saved in that draft.
        // Validate and preserve the full source inventory instead of silently
        // dropping those additional snapshots during version creation.
        return catalogs;
    }

    public static ResolvedSource Select(IEnumerable<SourceCandidate> candidates)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        var valid = new List<ResolvedSource>();
        foreach (SourceCandidate candidate in candidates)
        {
            try
            {
                IReadOnlyList<JsonObject> catalogs = Read(candidate.Json, candidate.Hash, Hash(candidate.Json));
                valid.Add(new ResolvedSource(candidate.VersionId, candidate.Json, candidate.Hash, catalogs));
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or System.Text.Json.JsonException)
            {
                // MP01/v1 rows that do not carry the complete owner-designated
                // inventory are historical records, not candidates for bootstrap.
            }
        }

        if (valid.Count == 0)
            throw new InvalidOperationException("No existe una definición MP01 v1 íntegra con los nueve catálogos y 97 elementos originales.");

        JsonArray snapshots = new(valid[0].Catalogs.OrderBy(catalog => ReadString(catalog, "codigo", "code"), StringComparer.OrdinalIgnoreCase)
            .Select(catalog => (JsonNode?)catalog.DeepClone()).ToArray());
        if (valid.Skip(1).Any(candidate => !JsonNode.DeepEquals(snapshots,
            new JsonArray(candidate.Catalogs.OrderBy(catalog => ReadString(catalog, "codigo", "code"), StringComparer.OrdinalIgnoreCase)
                .Select(catalog => (JsonNode?)catalog.DeepClone()).ToArray()))))
            throw new InvalidOperationException("Hay definiciones MP01 v1 con snapshots canónicos diferentes; no se seleccionó una fuente arbitraria.");

        return valid[0];
    }

    public static string Hash(string json) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json))).ToLowerInvariant();

    private static void ValidateItems(string code, JsonArray items)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (JsonNode? node in items)
        {
            if (node is not JsonObject item) throw new InvalidOperationException($"El snapshot {code} contiene un elemento inválido.");
            string? key = ReadString(item, "codigo", "code", "clave", "id");
            string? value = ReadString(item, "valor", "value", "etiqueta", "label", "nombre");
            if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(value) || !keys.Add(key))
                throw new InvalidOperationException($"El snapshot {code} contiene claves/valores vacíos o claves repetidas.");
            if (item["orden"] is not JsonValue order || !order.TryGetValue<int>(out _))
                throw new InvalidOperationException($"El snapshot {code} contiene un elemento sin orden entero.");
        }
    }

    private static string? ReadString(JsonObject value, params string[] names)
    {
        foreach (string name in names)
        {
            if (value[name] is not JsonValue node) continue;
            if (node.TryGetValue<string>(out string? text)) return text;
            if (node.TryGetValue<long>(out long integer)) return integer.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (node.TryGetValue<decimal>(out decimal number)) return number.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        return null;
    }
}
