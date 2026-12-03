using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace RL.API.Features.MatricesRiesgos.Domain;

/// <summary>Validates and merges lossless catalog snapshots used by form drafts.</summary>
internal static class CatalogoSnapshotBiblioteca
{
    public sealed record Catalogo(string Codigo, string Nombre, JsonObject Snapshot, JsonArray Elementos);

    public static IReadOnlyList<Catalogo> Leer(string json)
    {
        var root = JsonNode.Parse(json) as JsonObject
            ?? throw new InvalidOperationException("La definición del formulario debe ser un objeto JSON.");
        var (_, rawCatalogos) = LocalizarCatalogos(root);
        if (rawCatalogos is null)
            return Array.Empty<Catalogo>();

        IEnumerable<(string? codigoMapa, JsonNode? valor)> entradas = rawCatalogos switch
        {
            JsonArray catalogos => catalogos.Select(item => ((string?)null, item)),
            JsonObject mapa => mapa.Select(item => ((string?)item.Key, item.Value)),
            _ => throw new InvalidOperationException("La colección de catálogos debe ser un arreglo o un mapa de objetos.")
        };

        var resultado = new List<Catalogo>();
        var codigos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach ((string? codigoMapa, JsonNode? item) in entradas)
        {
            if (item is not JsonObject snapshot)
                throw new InvalidOperationException("Cada catálogo del borrador debe ser un objeto.");
            string codigo = TextoAlternativo(snapshot, codigoMapa, "codigo", "identificador");
            string nombre = TextoAlternativo(snapshot, codigo, "nombre", "etiqueta", "descripcion", "codigo", "identificador");
            if (!codigos.Add(codigo))
                throw new InvalidOperationException($"El código de catálogo {codigo} está duplicado en el borrador.");

            JsonArray elementos = snapshot["elementos"] as JsonArray
                ?? snapshot["elementosRespaldo"] as JsonArray
                ?? throw new InvalidOperationException($"El catálogo {codigo} no contiene su colección de elementos.");
            ValidarElementos(codigo, elementos);
            resultado.Add(new Catalogo(codigo, nombre, (JsonObject)snapshot.DeepClone(), (JsonArray)elementos.DeepClone()));
        }
        return resultado;
    }

    public static string Combinar(string definicion, IEnumerable<string> snapshots)
    {
        var root = JsonNode.Parse(definicion) as JsonObject
            ?? throw new InvalidOperationException("La definición del formulario debe ser un objeto JSON.");
        var (owner, rawCatalogos) = LocalizarCatalogos(root);
        if (rawCatalogos is null)
        {
            rawCatalogos = new JsonArray();
            owner["catalogos"] = rawCatalogos;
        }

        var porCodigo = new Dictionary<string, JsonObject>(StringComparer.OrdinalIgnoreCase);
        foreach ((string? codigoMapa, JsonNode? nodo) in rawCatalogos switch
        {
            JsonArray array => array.Select(item => ((string?)null, item)),
            JsonObject mapa => mapa.Select(item => ((string?)item.Key, item.Value)),
            _ => throw new InvalidOperationException("La colección de catálogos debe ser un arreglo o un mapa de objetos.")
        })
        {
            if (nodo is not JsonObject catalogo)
                throw new InvalidOperationException("La definición contiene un catálogo inválido.");
            string codigo = TextoAlternativo(catalogo, codigoMapa, "codigo", "identificador");
            if (!porCodigo.TryAdd(codigo, catalogo))
                throw new InvalidOperationException($"La definición contiene el catálogo {codigo} más de una vez.");
        }

        foreach (string json in snapshots)
        {
            JsonObject snapshot = JsonNode.Parse(json) as JsonObject
                ?? throw new InvalidOperationException("La biblioteca contiene un snapshot de catálogo inválido.");
            Catalogo[] validado = Leer("{\"catalogos\":[" + snapshot.ToJsonString() + "]}").ToArray();
            string codigo = validado[0].Codigo;
            if (porCodigo.TryGetValue(codigo, out var existente))
            {
                if (!JsonNode.DeepEquals(existente, snapshot))
                    throw new InvalidOperationException($"El borrador ya contiene un snapshot distinto de {codigo}; no se sobrescribió.");
                continue;
            }
            if (rawCatalogos is JsonArray existentes)
                existentes.Add(snapshot.DeepClone());
            else if (rawCatalogos is JsonObject mapa)
                mapa.Add(codigo, snapshot.DeepClone());
            porCodigo.Add(codigo, snapshot);
        }
        return root.ToJsonString();
    }

    public static string CombinarFaltantes(string definicion, IEnumerable<string> snapshots)
    {
        var codigosExistentes = Leer(definicion)
            .Select(catalogo => catalogo.Codigo)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var faltantes = new List<string>();
        foreach (string json in snapshots)
        {
            Catalogo catalogo = Leer("{\"catalogos\":[" + json + "]}").Single();
            if (codigosExistentes.Add(catalogo.Codigo))
                faltantes.Add(json);
        }
        return Combinar(definicion, faltantes);
    }

    public static string CalcularHash(JsonNode snapshot) => Convert.ToHexString(
        SHA256.HashData(Encoding.UTF8.GetBytes(snapshot.ToJsonString()))).ToLowerInvariant();

    public static string Texto(JsonObject item, string name)
    {
        string? value = item[name]?.GetValue<string>();
        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidOperationException($"El catálogo requiere el campo {name}.");
        return value.Trim();
    }

    private static (JsonObject Owner, JsonNode? Catalogos) LocalizarCatalogos(JsonObject root)
    {
        if (root.ContainsKey("definicionFormulario") && root["definicionFormulario"] is not JsonObject)
            throw new InvalidOperationException("La propiedad definicionFormulario debe ser un objeto JSON cuando está presente.");

        JsonObject? definicion = root["definicionFormulario"] as JsonObject;
        bool hayCatalogosRaiz = root.ContainsKey("catalogos");
        bool hayCatalogosAnidados = definicion?.ContainsKey("catalogos") == true;

        if (hayCatalogosRaiz && hayCatalogosAnidados)
            throw new InvalidOperationException("La definición contiene catálogos en raíz y dentro de definicionFormulario; la ubicación es ambigua y no se modificó.");

        if (hayCatalogosAnidados)
        {
            if (definicion!["catalogos"] is null)
                throw new InvalidOperationException("La colección catalogos anidada es nula, no un formato válido.");
            return (definicion!, definicion!["catalogos"]);
        }
        if (hayCatalogosRaiz)
        {
            if (root["catalogos"] is null)
                throw new InvalidOperationException("La colección catalogos de raíz es nula, no un formato válido.");
            return (root, root["catalogos"]);
        }

        // A new nested definition is serialized by Angular with its catalogs
        // inside definicionFormulario, so keep that location when adding the
        // first catalog from the authoritative library.
        return definicion is not null ? (definicion, null) : (root, null);
    }

    private static string TextoAlternativo(JsonObject item, string? claveMapa, params string[] propiedades)
    {
        foreach (string propiedad in propiedades)
        {
            if (item[propiedad] is not JsonValue value || !value.TryGetValue(out string? texto))
                continue;
            if (!string.IsNullOrWhiteSpace(texto))
                return texto.Trim();
        }

        if (!string.IsNullOrWhiteSpace(claveMapa))
            return claveMapa.Trim();

        throw new InvalidOperationException($"El catálogo requiere una identidad estable ({string.Join("/", propiedades)} o clave de mapa).");
    }

    public static void ValidarElementos(string codigo, JsonArray elementos)
    {
        if (elementos.Count == 0)
            throw new InvalidOperationException($"El catálogo {codigo} debe contener al menos un elemento antes de guardar el borrador.");
        var claves = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (JsonNode? elemento in elementos)
        {
            if (elemento is not JsonObject objeto)
                throw new InvalidOperationException($"El catálogo {codigo} contiene un elemento inválido.");
            string clave = Texto(objeto, "codigo");
            _ = TextoAlternativo(objeto, null, "valor", "etiqueta", "nombre", "codigo");
            if (!claves.Add(clave))
                throw new InvalidOperationException($"El catálogo {codigo} contiene el código de elemento {clave} duplicado.");
        }
    }
}

