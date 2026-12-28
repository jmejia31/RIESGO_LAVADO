using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace RL.API.Features.MatricesRiesgos.Domain;

/// <summary>
/// Biblioteca tipada de identidades y semánticas canónicas reutilizables.
/// Cada versión define por separado sus propias secciones y campos en VER_JSON;
/// este catálogo no determina la estructura ni la cantidad de un formulario.
/// </summary>
public sealed record CampoCanonicoRegistro(
    long Id,
    string Etiqueta,
    string ClaveCanonica,
    string ClaveActual,
    string Modo,
    string Fuente,
    string AtributoFuente,
    string Cardinalidad,
    string TipoDato,
    string Requiredness,
    string Condicionalidad,
    string TipoBuilder,
    bool Protegido)
{
    public string ClaveBuilder => Id switch
    {
        32 => "nivel_automatizacion_controles",
        40 => "plan_mitigacion_descripcion",
        41 => "cantidad_acciones_mitigacion",
        42 => "actividades_descripcion",
        43 => "cantidad_actividades",
        44 => "plan_monitoreo_seguimiento",
        45 => "plan_responsables",
        46 => "plan_fecha_inicio",
        47 => "plan_fecha_fin",
        48 => "plan_recursos",
        49 => "plan_presupuesto",
        _ => ClaveActual
    };

    public string CardinalidadBuilder => Cardinalidad.Equals("SINGLE_VALUE", StringComparison.OrdinalIgnoreCase) ? "1:1" : "1:N";
}

public static class CampoCanonicoRegistry
{
    private const string ResourceSuffix = "matriz_riesgos_campos_canonicos_manifest.json";
    private static readonly Lazy<IReadOnlyDictionary<long, CampoCanonicoRegistro>> Index = new(Load, true);

    public static IReadOnlyCollection<CampoCanonicoRegistro> Todos => Index.Value.Values.ToArray();

    public static bool TryGet(long id, out CampoCanonicoRegistro? campo) => Index.Value.TryGetValue(id, out campo);

    public static CampoCanonicoRegistro Get(long id) => TryGet(id, out CampoCanonicoRegistro? campo)
        ? campo!
        : throw new InvalidOperationException($"El campo canónico {id} no existe en el manifest institucional.");

    /// <summary>Resolves a reusable canonical field to the key declared by one exact form version.</summary>
    public static string? ResolverClaveEnVersion(string definicionVersion, long campoCanonicoId)
    {
        if (string.IsNullOrWhiteSpace(definicionVersion) || campoCanonicoId <= 0) return null;
        using JsonDocument document = JsonDocument.Parse(definicionVersion);
        JsonElement root = document.RootElement;
        if (TryGetPropertyIgnoreCase(root, "definicionFormulario", out JsonElement nested)
            && nested.ValueKind == JsonValueKind.Object)
            root = nested;
        if (!TryGetPropertyIgnoreCase(root, "secciones", out JsonElement sections)
            || sections.ValueKind != JsonValueKind.Array)
            return null;

        string? resolved = null;
        foreach (JsonElement section in sections.EnumerateArray())
        {
            if (!TryGetPropertyIgnoreCase(section, "campos", out JsonElement fields)
                || fields.ValueKind != JsonValueKind.Array)
                continue;
            foreach (JsonElement field in fields.EnumerateArray())
            {
                if (!TryGetPropertyIgnoreCase(field, "campoCanonicoId", out JsonElement canonicalId))
                    continue;
                long id = canonicalId.ValueKind switch
                {
                    JsonValueKind.Number when canonicalId.TryGetInt64(out long numericId) => numericId,
                    JsonValueKind.String when long.TryParse(canonicalId.GetString(), out long stringId) => stringId,
                    _ => 0
                };
                if (id != campoCanonicoId) continue;

                string? key = ReadString(field, "clave", "rutaDatos", "identificador");
                if (string.IsNullOrWhiteSpace(key)) continue;
                if (resolved is not null && !resolved.Equals(key, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException($"La versión declara más de una clave para el campo canónico {campoCanonicoId}.");
                resolved = key;
            }
        }

        return resolved;
    }

    private static bool TryGetPropertyIgnoreCase(JsonElement element, string name, out JsonElement value)
    {
        if (element.ValueKind == JsonValueKind.Object)
            foreach (JsonProperty property in element.EnumerateObject())
                if (property.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                {
                    value = property.Value;
                    return true;
                }
        value = default;
        return false;
    }

    private static string? ReadString(JsonElement element, params string[] names)
    {
        foreach (string name in names)
            if (TryGetPropertyIgnoreCase(element, name, out JsonElement value)
                && value.ValueKind == JsonValueKind.String
                && !string.IsNullOrWhiteSpace(value.GetString()))
                return value.GetString()!.Trim();
        return null;
    }

    private static IReadOnlyDictionary<long, CampoCanonicoRegistro> Load()
    {
        Assembly assembly = typeof(CampoCanonicoRegistry).Assembly;
        string? resourceName = assembly.GetManifestResourceNames()
            .FirstOrDefault(name => name.EndsWith(ResourceSuffix, StringComparison.OrdinalIgnoreCase));
        if (resourceName is null) throw new InvalidOperationException("No se encontró el registro institucional de campos canónicos embebido.");

        using Stream? stream = assembly.GetManifestResourceStream(resourceName);
        if (stream is null) throw new InvalidOperationException("No se pudo leer el registro institucional de campos canónicos embebido.");
        using var reader = new StreamReader(stream);
        var raw = JsonSerializer.Deserialize<List<ManifestField>>(reader.ReadToEnd(), new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new InvalidOperationException("El manifest institucional de campos está vacío.");

        var result = new Dictionary<long, CampoCanonicoRegistro>();
        foreach (ManifestField item in raw.OrderBy(item => item.Number))
        {
            string dataType = FirstToken(item.TipoInst, item.DataType);
            string mode = FirstToken(item.Mode, item.Modo);
            string source = FirstToken(item.Source, item.Origen);
            string conditionality = FirstToken(item.Conditionality, item.Condicionalidad);
            string attribute = FirstToken(item.DbOrEntityMapping, item.TablaCol);
            if (item.Number <= 0 || string.IsNullOrWhiteSpace(item.CurrentKey) || string.IsNullOrWhiteSpace(item.CanonicalKey))
                throw new InvalidOperationException($"El manifest contiene una fila canónica inválida ({item.Number}).");

            if (!result.TryAdd(item.Number, new CampoCanonicoRegistro(
                item.Number,
                item.Label,
                item.CanonicalKey,
                item.CurrentKey,
                mode,
                source,
                BuilderAttribute(item.Number, attribute),
                BuilderCardinality(item.Number, item.Cardinality),
                dataType,
                FirstToken(item.Requiredness, item.Obligatoriedad),
                conditionality,
                ExpectedBuilderType(item.Number, mode, dataType),
                !mode.Equals("INPUT", StringComparison.OrdinalIgnoreCase)
                    && !mode.Equals("CONDITIONAL", StringComparison.OrdinalIgnoreCase))))
                throw new InvalidOperationException($"El manifest duplica el campo canónico {item.Number}.");
        }

        if (result.Count == 0)
            throw new InvalidOperationException("El registro institucional de campos canónicos está vacío.");
        return result;
    }

    private static string ExpectedBuilderType(long id, string mode, string dataType)
    {
        if (id == 32) return "controles-vinculados";
        if (id is >= 40 and <= 49) return "mitigacion-vinculada";
        if (mode.Equals("CALCULATED", StringComparison.OrdinalIgnoreCase)) return "formula";
        if (dataType.Equals("CATALOG", StringComparison.OrdinalIgnoreCase)) return "selector-catalogo";
        if (dataType.Equals("LONG_TEXT", StringComparison.OrdinalIgnoreCase)) return "texto-largo";
        if (dataType.Equals("DATE", StringComparison.OrdinalIgnoreCase)) return "fecha";
        if (dataType is "INTEGER" or "DECIMAL" or "PERCENTAGE") return "numero";
        if (dataType.Equals("BOOLEAN", StringComparison.OrdinalIgnoreCase)) return "checkbox";
        return "texto";
    }

    private static string BuilderAttribute(long id, string manifestAttribute) => id switch
    {
        32 => "RL_MR_CONTROLES_RIESGO.CON_AUTOMATIZACION",
        41 => "COUNT(RL_MR_PLANES)",
        43 => "COUNT(RL_MR_ACTIVIDADES)",
        _ => manifestAttribute
    };

    private static string BuilderCardinality(long id, string manifestCardinality) => id is 32 or 43
        ? "ONE_TO_MANY"
        : manifestCardinality;

    private static string FirstToken(params string?[] values) => values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value))?.Trim() ?? string.Empty;

    private sealed class ManifestField
    {
        [JsonPropertyName("number")] public long Number { get; set; }
        [JsonPropertyName("label")] public string Label { get; set; } = string.Empty;
        [JsonPropertyName("canonicalKey")] public string CanonicalKey { get; set; } = string.Empty;
        [JsonPropertyName("currentKey")] public string CurrentKey { get; set; } = string.Empty;
        [JsonPropertyName("dataType")] public string DataType { get; set; } = string.Empty;
        [JsonPropertyName("tipoInst")] public string TipoInst { get; set; } = string.Empty;
        [JsonPropertyName("source")] public string Source { get; set; } = string.Empty;
        [JsonPropertyName("origen")] public string Origen { get; set; } = string.Empty;
        [JsonPropertyName("mode")] public string Mode { get; set; } = string.Empty;
        [JsonPropertyName("modo")] public string Modo { get; set; } = string.Empty;
        [JsonPropertyName("requiredness")] public string Requiredness { get; set; } = string.Empty;
        [JsonPropertyName("obligatoriedad")] public string Obligatoriedad { get; set; } = string.Empty;
        [JsonPropertyName("conditionality")] public string Conditionality { get; set; } = string.Empty;
        [JsonPropertyName("condicionalidad")] public string Condicionalidad { get; set; } = string.Empty;
        [JsonPropertyName("dbOrEntityMapping")] public string DbOrEntityMapping { get; set; } = string.Empty;
        [JsonPropertyName("tablaCol")] public string TablaCol { get; set; } = string.Empty;
        [JsonPropertyName("cardinality")] public string Cardinality { get; set; } = string.Empty;
    }
}
