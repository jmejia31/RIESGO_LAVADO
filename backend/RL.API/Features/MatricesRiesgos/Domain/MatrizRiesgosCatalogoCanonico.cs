using System.Reflection;
using System.Text.Json;
using CatalogElement = RL.API.Features.Catalogos.Contracts.ElementoCatalogoMatricesDto;

namespace RL.API.Features.MatricesRiesgos.Domain;

/// <summary>
/// Read-only catalog resolver backed by the versioned institutional manifest.
/// Canonical keys and explicitly listed aliases are the only accepted inputs.
/// </summary>
public static class MatrizRiesgosCatalogoCanonico
{
    private static readonly IReadOnlyDictionary<string, CatalogDefinition> Catalogs = Load();
    private static readonly IReadOnlyDictionary<string, string> CatalogCodeMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["MR_RESPUESTA_RIESGO"] = "RISK_RESPONSE",
        ["CAT_NIVEL_RIESGO"] = "RISK_LEVEL",
        ["MR_FRECUENCIA_1_5"] = "FREQUENCY",
        ["MR_IMPACTO_1_5"] = "IMPACT",
        ["MR_TIPO_RIESGO"] = "RISK_TYPE",
        ["MR_REGIMEN"] = "REGIME",
        ["MR_REGIMEN_AFECTADO"] = "REGIME",
        ["MR_TIPO_CONTROL"] = "CONTROL_TYPE",
        ["MR_PESO_CONTROL"] = "CONTROL_WEIGHT",
        ["CAT_EFECTIVIDAD_ESCALA"] = "CONTROL_EFFECTIVENESS",
        ["CAT_EFECTIVIDAD_NIVEL"] = "CONTROL_EFFECTIVENESS",
        ["CAT_EFECTIVIDAD_PORCENTAJE"] = "CONTROL_EFFECTIVENESS",
        ["MR_EFECTIVIDAD_CONTROL"] = "CONTROL_EFFECTIVENESS",
        ["MR_AUTOMATIZACION"] = "CONTROL_AUTOMATION",
        ["MON_ESTADO_RIESGO"] = "MONITORING_RISK_STATUS",
        ["MON_ESTADO_CONTROL"] = "MONITORING_CONTROL_STATUS",
        ["MON_EFECTIVIDAD"] = "MONITORING_EFFECTIVENESS"
    };
    private static readonly IReadOnlyDictionary<string, string> DeclaredCatalogFieldSemantics = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["MR_AREA_PRINCIPAL"] = "AREA",
        ["MR_AREA_RESPONSABLE"] = "RESPONSIBLE_AREA",
        ["MR_AREA_CONSOLIDADA"] = "AREA_CONSOLIDATED",
        ["MR_EFECTIVIDAD_CONTROLES"] = "CONTROL_EFFECTIVENESS"
    };
    private static readonly IReadOnlyDictionary<long, string> CanonicalFieldCatalogs = new Dictionary<long, string>
    {
        [3] = "AREA", [4] = "AREA_CONSOLIDATED", [5] = "RISK_TYPE", [10] = "FREQUENCY", [11] = "IMPACT",
        [13] = "RISK_LEVEL", [14] = "RESPONSIBLE_AREA", [15] = "REGIME", [21] = "CONTROL_EFFECTIVENESS",
        [22] = "CONTROL_EFFECTIVENESS", [25] = "CONTROL_EFFECTIVENESS", [26] = "CONTROL_EFFECTIVENESS",
        [29] = "CONTROL_EFFECTIVENESS", [30] = "CONTROL_EFFECTIVENESS", [38] = "RISK_LEVEL",
        [39] = "RISK_RESPONSE", [71] = "MONITORING_RISK_STATUS", [72] = "MONITORING_CONTROL_STATUS",
        [75] = "MONITORING_CONTROL_STATUS", [78] = "MONITORING_CONTROL_STATUS"
    };

    public static bool EsCatalogoCompatibleConCampo(long campoCanonicoId, string? codigoCatalogo)
    {
        if (string.IsNullOrWhiteSpace(codigoCatalogo)
            || !CanonicalFieldCatalogs.TryGetValue(campoCanonicoId, out string? expected)) return false;
        string codigo = codigoCatalogo.Trim();
        if (DeclaredCatalogFieldSemantics.TryGetValue(codigo, out string? declaredSemantic))
            return string.Equals(declaredSemantic, expected, StringComparison.Ordinal);
        // The legacy role alias is not an institutional catalog identity.
        // Field 03 may only bind MR_AREA_PRINCIPAL and field 14 may only bind MR_AREA_RESPONSABLE.
        if (expected == "AREA") return false;
        if (expected == "RESPONSIBLE_AREA") return false;
        if (expected == "AREA_CONSOLIDATED") return false;
        return CatalogCodeMap.TryGetValue(codigo, out string? actual)
            && string.Equals(actual, expected, StringComparison.Ordinal);
    }

    public static string ObtenerEtiqueta(string catalogId, string value)
    {
        CatalogItem item = ObtenerItem(catalogId, value);
        return item.Label;
    }

    public static string NormalizarClave(string catalogId, string value)
    {
        CatalogItem item = ObtenerItem(catalogId, value);
        return item.Key;
    }

    public static string ObtenerClavePersistente(string catalogId, string value)
    {
        CatalogItem item = ObtenerItem(catalogId, value);
        return item.DbKey;
    }

    public static bool EsValorValido(string catalogId, string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || !Catalogs.TryGetValue(catalogId, out CatalogDefinition? catalog)) return false;
        string candidate = value.Trim();
        return catalog.Items.Count(item =>
            string.Equals(item.Key, candidate, StringComparison.Ordinal)
            || string.Equals(item.Label, candidate, StringComparison.Ordinal)
            || string.Equals(item.DbKey, candidate, StringComparison.Ordinal)
            || item.Aliases.Contains(candidate, StringComparer.Ordinal)) == 1;
    }

    public static bool EsPorcentajeEfectividadValido(decimal? value) => value is null
        || Catalogs["CONTROL_EFFECTIVENESS"].Items.Any(item => item.Percentage.HasValue && item.Percentage.Value * 100m == value.Value);

    public static string ObtenerEtiquetaNivelRiesgo(int value) =>
        ObtenerEtiqueta("RISK_LEVEL", value.ToString(System.Globalization.CultureInfo.InvariantCulture));

    /// <summary>Visible labels for validated operational enums that are not catalog-backed.</summary>
    public static string? ObtenerEtiquetaEstadoOperativo(string? value) => value?.Trim().ToUpperInvariant() switch
    {
        "ACTIVO" => "Activo",
        "INACTIVO" => "Inactivo",
        "PENDIENTE" => "Pendiente",
        "EN_PROCESO" => "En proceso",
        "CERRADO" => "Cerrado",
        "COMPLETADA" => "Completada",
        "VENCIDO" => "Vencido",
        "FINALIZADA" => "Finalizada",
        "CANCELADA" => "Cancelada",
        "VIGENTE" => "Vigente",
        "EN_REVISION" => "En revisión",
        "APROBADA" => "Aprobada",
        "BORRADOR" => "Borrador",
        "CERRADA" => "Cerrada",
        "OBSERVADA" => "Observada",
        "RECHAZADA" => "Rechazada",
        _ => null
    };

    public static string ObtenerEtiquetaEstadoEvaluacion(string? value) => value?.Trim().ToUpperInvariant() switch
    {
        "BORRADOR" => "Borrador",
        "EN_REVISION" => "En revisión",
        "OBSERVADA" => "Observada",
        "APROBADA" => "Aprobada",
        "RECHAZADA" => "Rechazada",
        "CERRADA" => "Cerrada",
        _ => "Estado no disponible"
    };

    public static string ObtenerEtiquetaEstadoVersion(string? value) => value?.Trim().ToUpperInvariant() switch
    {
        "DRAFT" => "Borrador",
        "IN_REVIEW" => "En revisión",
        "APPROVED" => "Aprobada",
        "PUBLISHED" => "Publicada",
        "RETIRED" => "Retirada",
        "ARCHIVED" => "Archivada",
        _ => "Estado no disponible"
    };

    public static CatalogSnapshot CrearSnapshotNivelRiesgo(string catalogCode = "CAT_NIVEL_RIESGO")
    {
        CatalogDefinition catalog = Catalogs["RISK_LEVEL"];
        CatalogElement[] elements = catalog.Items.Select((item, index) => new CatalogElement(
            index + 1, item.Key, item.Label, index + 1, true)).ToArray();
        return new(catalogCode, true, elements);
    }

    private static CatalogItem ObtenerItem(string catalogId, string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(catalogId);
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        if (!Catalogs.TryGetValue(catalogId, out CatalogDefinition? catalog))
            throw new InvalidOperationException($"El catálogo '{catalogId}' no existe en el manifiesto institucional.");

        string candidate = value.Trim();
        CatalogItem[] matches = catalog.Items.Where(item =>
            string.Equals(item.Key, candidate, StringComparison.Ordinal)
            || string.Equals(item.Label, candidate, StringComparison.Ordinal)
            || string.Equals(item.DbKey, candidate, StringComparison.Ordinal)
            || item.Aliases.Contains(candidate, StringComparer.Ordinal)).ToArray();
        return matches.Length switch
        {
            1 => matches[0],
            0 => throw new InvalidOperationException($"El valor '{candidate}' no está definido en el catálogo '{catalogId}'."),
            _ => throw new InvalidOperationException($"El valor '{candidate}' es ambiguo en el catálogo '{catalogId}'.")
        };
    }

    private static IReadOnlyDictionary<string, CatalogDefinition> Load()
    {
        Assembly assembly = typeof(MatrizRiesgosCatalogoCanonico).Assembly;
        string resourceName = assembly.GetManifestResourceNames().Single(name => name.EndsWith(
            "matriz_riesgos_catalogos_manifest.json", StringComparison.Ordinal));
        using Stream stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException("No se pudo leer el manifiesto de catálogos institucionales.");
        using JsonDocument document = JsonDocument.Parse(stream);
        JsonElement catalogs = document.RootElement.GetProperty("catalogs");
        var definitions = new Dictionary<string, CatalogDefinition>(StringComparer.Ordinal);
        foreach (JsonElement catalog in catalogs.EnumerateArray())
        {
            string id = catalog.GetProperty("catalogId").GetString()!;
            var items = new List<CatalogItem>();
            foreach (JsonElement item in catalog.GetProperty("items").EnumerateArray())
            {
                string[] aliases = item.TryGetProperty("aliases", out JsonElement aliasArray)
                    ? aliasArray.EnumerateArray().Select(alias => alias.GetString()!).ToArray()
                    : Array.Empty<string>();
                string key = item.GetProperty("key").GetString()!;
                string dbKey = item.TryGetProperty("dbKey", out JsonElement databaseKey)
                    ? databaseKey.ValueKind == JsonValueKind.String ? databaseKey.GetString()! : string.Empty
                    : key;
                decimal? percentage = item.TryGetProperty("percentage", out JsonElement percentageValue)
                    ? percentageValue.GetDecimal()
                    : null;
                items.Add(new(key, item.GetProperty("label").GetString()!, dbKey, aliases, percentage));
            }
            if (!definitions.TryAdd(id, new(items)))
                throw new InvalidOperationException($"Catálogo duplicado en el manifiesto: '{id}'.");
        }
        return definitions;
    }

    private sealed record CatalogDefinition(IReadOnlyList<CatalogItem> Items);
    private sealed record CatalogItem(string Key, string Label, string DbKey, string[] Aliases, decimal? Percentage);
}
