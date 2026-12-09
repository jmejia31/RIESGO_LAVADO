using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace RL.API.Features.MatricesRiesgos.Domain;

/// <summary>Copies the catalog snapshots stored in the original MP01 v1 definition into a new draft.</summary>
public static class CatalogosPlantillaInstitucional
{
    public sealed record FuenteCandidata(string DefinicionJson, string Hash);
    private static readonly IReadOnlyDictionary<long, string> AsociacionesCanonicas = new Dictionary<long, string>
    {
        [3] = "MR_AREA_PRINCIPAL", [4] = "MR_AREA_CONSOLIDADA", [5] = "MR_TIPO_RIESGO",
        [10] = "MR_FRECUENCIA_1_5", [11] = "MR_IMPACTO_1_5", [15] = "MR_REGIMEN_AFECTADO",
        [21] = "MR_EFECTIVIDAD_CONTROLES", [25] = "MR_EFECTIVIDAD_CONTROLES",
        [29] = "MR_EFECTIVIDAD_CONTROLES", [39] = "MR_RESPUESTA_RIESGO"
    };
    private static readonly HashSet<string> CatalogosCanonicosObligatorios =
        AsociacionesCanonicas.Values.ToHashSet(StringComparer.OrdinalIgnoreCase);
    private static readonly IReadOnlyDictionary<string, int> Inventario = new Dictionary<string, int>(StringComparer.Ordinal)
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

    public static bool EsCatalogoCanonicoObligatorio(string codigo) =>
        CatalogosCanonicosObligatorios.Contains((codigo ?? string.Empty).Trim());

    public static string Incorporar(string definicionDestino, string definicionOrigen, string hashOrigen)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(definicionDestino);
        ArgumentException.ThrowIfNullOrWhiteSpace(definicionOrigen);
        ArgumentException.ThrowIfNullOrWhiteSpace(hashOrigen);

        if (!string.Equals(CalcularHash(definicionOrigen), hashOrigen, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("El hash de la definición fuente MP01 v1 no coincide con su contenido; no se incorporaron catálogos.");

        JsonObject destino = JsonNode.Parse(definicionDestino) as JsonObject
            ?? throw new InvalidOperationException("La definición nueva debe ser un objeto JSON.");
        JsonObject origen = JsonNode.Parse(definicionOrigen) as JsonObject
            ?? throw new InvalidOperationException("La definición fuente MP01 v1 no es un objeto JSON válido.");
        JsonArray catalogosOrigen = LeerCatalogos(origen, "MP01 v1");
        ValidarInventario(catalogosOrigen);

        if (destino["catalogos"] is not JsonArray catalogosDestino)
        {
            if (destino["catalogos"] is not null)
                throw new InvalidOperationException("La nueva definición contiene catálogos en un formato no compatible.");
            catalogosDestino = new JsonArray();
            destino["catalogos"] = catalogosDestino;
        }

        var existentes = new Dictionary<string, JsonNode?>(StringComparer.OrdinalIgnoreCase);
        foreach (JsonNode? catalogo in catalogosDestino)
        {
            string codigo = catalogo?["codigo"]?.GetValue<string>() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(codigo) || !existentes.TryAdd(codigo, catalogo))
                throw new InvalidOperationException("La definición nueva contiene códigos de catálogo vacíos o duplicados.");
        }

        foreach (JsonNode? catalogo in catalogosOrigen)
        {
            string codigo = catalogo!["codigo"]!.GetValue<string>();
            if (existentes.TryGetValue(codigo, out JsonNode? existente))
            {
                if (!JsonNode.DeepEquals(existente, catalogo))
                    throw new InvalidOperationException($"La definición nueva ya contiene un snapshot distinto para el catálogo {codigo}; se preservó sin sobrescribirlo.");
                continue;
            }

            catalogosDestino.Add(catalogo.DeepClone());
        }

        return destino.ToJsonString();
    }

    /// <summary>Applies only the field/catalog bindings explicitly approved for a new form version.</summary>
    public static string AsociarCamposCanonicos(string definicion)
    {
        JsonObject root = JsonNode.Parse(definicion) as JsonObject
            ?? throw new InvalidOperationException("La definición nueva debe ser un objeto JSON.");
        if (root["secciones"] is not JsonArray secciones) return root.ToJsonString();

        var catalogos = root["catalogos"] is JsonArray cats
            ? cats.OfType<JsonObject>().ToDictionary(c => Texto(c, "codigo"), c => c, StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, JsonObject>(StringComparer.OrdinalIgnoreCase);
        foreach (JsonObject? seccion in secciones.OfType<JsonObject>())
        {
            if (seccion["campos"] is not JsonArray campos) continue;
            foreach (JsonObject? campo in campos.OfType<JsonObject>())
            {
                if (!TryReadLong(campo, "campoCanonicoId", out long canonicalId)
                    || !AsociacionesCanonicas.TryGetValue(canonicalId, out string? codigoEsperado)) continue;

                // Area is intentionally born as a text input. Its catalog binding
                // is an explicit builder choice and is never inferred on create.
                if (canonicalId == 3) continue;

                string? propiedadCodigo = campo.ContainsKey("codigoCatalogo") ? "codigoCatalogo"
                    : campo.ContainsKey("catalogoCodigo") ? "catalogoCodigo"
                    : campo.ContainsKey("catalogo") ? "catalogo" : null;
                if (!catalogos.ContainsKey(codigoEsperado))
                    throw new InvalidOperationException($"Falta el snapshot institucional {codigoEsperado}, requerido por el campo {canonicalId}.");
                campo[propiedadCodigo ?? "codigoCatalogo"] = codigoEsperado;
            }
        }
        return root.ToJsonString();
    }

    public static void ValidarAsociacionesCanonicas(string definicion)
    {
        JsonObject root = JsonNode.Parse(definicion) as JsonObject
            ?? throw new InvalidOperationException("La definición del formulario debe ser un objeto JSON.");
        if (root["definicionFormulario"] is JsonObject nested) root = nested;
        if (root["secciones"] is not JsonArray secciones) return;
        foreach (JsonObject? seccion in secciones.OfType<JsonObject>())
        {
            if (seccion["campos"] is not JsonArray campos) continue;
            foreach (JsonObject? campo in campos.OfType<JsonObject>())
            {
                if (!TryReadLong(campo, "campoCanonicoId", out long canonicalId)) continue;

                CampoCanonicoRegistro canonico;
                try
                {
                    canonico = CampoCanonicoRegistry.Get(canonicalId);
                }
                catch (InvalidOperationException ex)
                {
                    throw new InvalidOperationException(
                        $"El campo canónico {canonicalId} no está registrado; no se aceptó su asociación a catálogo.", ex);
                }

                string tipoEsperado = canonico.TipoBuilder;
                string? tipoDeclarado = campo["tipo"]?.GetValue<string>();
                string? codigo = campo["codigoCatalogo"]?.GetValue<string>()
                    ?? campo["catalogoCodigo"]?.GetValue<string>()
                    ?? campo["catalogo"]?.GetValue<string>();
                string[] codigosDeclarados = new[] { "codigoCatalogo", "catalogoCodigo", "catalogo" }
                    .Select(propiedad => campo[propiedad]?.GetValue<string>())
                    .Where(valor => !string.IsNullOrWhiteSpace(valor))
                    .Select(valor => valor!.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToArray();
                if (codigosDeclarados.Length > 1)
                    throw new InvalidOperationException($"El campo canónico {canonicalId} declara códigos de catálogo en conflicto.");
                bool areaTextualInicial = canonicalId == 3
                    && string.Equals(tipoDeclarado, "texto", StringComparison.OrdinalIgnoreCase)
                    && string.IsNullOrWhiteSpace(codigo);
                bool tipoValido = areaTextualInicial
                    || string.IsNullOrWhiteSpace(tipoDeclarado)
                    || string.Equals(tipoDeclarado, tipoEsperado, StringComparison.OrdinalIgnoreCase);
                if (!tipoValido)
                    throw new InvalidOperationException(
                        $"El campo institucional {canonicalId} requiere el tipo {tipoEsperado}; se rechazó {tipoDeclarado}.");

                bool admiteCatalogo = tipoEsperado is "selector-catalogo" or "catalogo-multiple";
                if (canonicalId == 3 && !areaTextualInicial
                    && string.Equals(tipoDeclarado, "selector-catalogo", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(codigo, "MR_AREA_PRINCIPAL", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("El campo canónico 3 solo admite MR_AREA_PRINCIPAL y requiere una asociación explícita.");
                if (canonicalId == 3 && string.Equals(tipoDeclarado, "selector-catalogo", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(codigo, "MR_AREA_PRINCIPAL", StringComparison.Ordinal))
                    throw new InvalidOperationException("El campo canónico 3 solo admite la identidad exacta MR_AREA_PRINCIPAL.");
                if (!admiteCatalogo && !string.IsNullOrWhiteSpace(codigo))
                    throw new InvalidOperationException(
                        $"El campo institucional {canonicalId} no admite catálogo; se rechazó {codigo}.");

                if (!AsociacionesCanonicas.TryGetValue(canonicalId, out string? codigoEsperado)) continue;
                if (!string.IsNullOrWhiteSpace(codigo)
                    && !string.Equals(codigo, codigoEsperado, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException($"El campo institucional {canonicalId} requiere el catálogo {codigoEsperado}; se rechazó {codigo}.");
            }
        }
    }

    private static bool TryReadLong(JsonObject item, string property, out long value)
    {
        JsonNode? node = item[property];
        if (node is not null && long.TryParse(node.ToString(), out value)) return true;
        value = 0;
        return false;
    }

    private static string Texto(JsonObject item, string property) =>
        item[property]?.GetValue<string>() ?? string.Empty;

    /// <summary>
    /// Resolves duplicate MP01/v1 rows without selecting an arbitrary family. Only
    /// candidates whose stored hash and complete canonical inventory validate are
    /// considered; multiple candidates are accepted only when their snapshots are
    /// byte-for-byte equivalent as JSON.
    /// </summary>
    public static FuenteCandidata SeleccionarFuente(IEnumerable<FuenteCandidata> candidatas)
    {
        ArgumentNullException.ThrowIfNull(candidatas);
        var validas = new List<(FuenteCandidata Fuente, JsonNode Catalogos)>();
        foreach (FuenteCandidata candidata in candidatas)
        {
            try
            {
                JsonObject incorporada = JsonNode.Parse(Incorporar("{\"catalogos\":[]}", candidata.DefinicionJson, candidata.Hash))!.AsObject();
                validas.Add((candidata, incorporada["catalogos"]!.DeepClone()));
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or System.Text.Json.JsonException)
            {
                // Historical or synthetic MP01/v1 rows that do not match the
                // owner-designated nine-catalog inventory are not a source.
            }
        }

        if (validas.Count == 0)
            throw new InvalidOperationException("No existe una definición MP01 v1 íntegra con los nueve catálogos y 97 elementos originales.");

        JsonNode snapshots = validas[0].Catalogos;
        if (validas.Skip(1).Any(c => !JsonNode.DeepEquals(snapshots, c.Catalogos)))
            throw new InvalidOperationException("Hay definiciones MP01 v1 con snapshots canónicos diferentes; no se seleccionó una fuente arbitraria.");

        return validas[0].Fuente;
    }

    private static JsonArray LeerCatalogos(JsonObject definicion, string origen)
    {
        if (definicion["catalogos"] is JsonArray catalogos) return catalogos;
        throw new InvalidOperationException($"La definición {origen} no contiene el arreglo de snapshots de catálogos.");
    }

    private static void ValidarInventario(JsonArray catalogos)
    {
        var vistos = new HashSet<string>(StringComparer.Ordinal);
        int total = 0;
        foreach (JsonNode? catalogo in catalogos)
        {
            string codigo = catalogo?["codigo"]?.GetValue<string>() ?? string.Empty;
            if (!Inventario.TryGetValue(codigo, out int cantidadEsperada) || !vistos.Add(codigo))
                throw new InvalidOperationException("El inventario de catálogos de MP01 v1 está incompleto o contiene códigos desconocidos/duplicados.");

            JsonArray elementos = catalogo?["elementos"] as JsonArray
                ?? catalogo?["elementosRespaldo"] as JsonArray
                ?? throw new InvalidOperationException($"El snapshot {codigo} no contiene elementos.");
            if (elementos.Count != cantidadEsperada)
                throw new InvalidOperationException($"El snapshot {codigo} contiene {elementos.Count} elementos; se esperaban {cantidadEsperada}.");
            total += elementos.Count;
        }

        if (vistos.Count != Inventario.Count || total != 97)
            throw new InvalidOperationException($"MP01 v1 debe aportar nueve snapshots y 97 elementos; se encontraron {vistos.Count} snapshots y {total} elementos.");
    }

    private static string CalcularHash(string contenido)
    {
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(contenido))).ToLowerInvariant();
    }
}
