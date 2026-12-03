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
