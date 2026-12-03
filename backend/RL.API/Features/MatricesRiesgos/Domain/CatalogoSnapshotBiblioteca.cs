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
        if (root["catalogos"] is not JsonArray catalogos)
            return Array.Empty<Catalogo>();

        var resultado = new List<Catalogo>(catalogos.Count);
        var codigos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (JsonNode? item in catalogos)
        {
            if (item is not JsonObject snapshot)
                throw new InvalidOperationException("Cada catálogo del borrador debe ser un objeto.");
            string codigo = Texto(snapshot, "codigo");
            string nombre = Texto(snapshot, "nombre");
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
        if (root["catalogos"] is not JsonArray existentes)
        {
            if (root["catalogos"] is not null)
                throw new InvalidOperationException("La colección de catálogos tiene un formato incompatible.");
            existentes = new JsonArray();
            root["catalogos"] = existentes;
        }

        var porCodigo = new Dictionary<string, JsonObject>(StringComparer.OrdinalIgnoreCase);
        foreach (JsonNode? nodo in existentes)
        {
            if (nodo is not JsonObject catalogo)
                throw new InvalidOperationException("La definición contiene un catálogo inválido.");
            string codigo = Texto(catalogo, "codigo");
            if (!porCodigo.TryAdd(codigo, catalogo))
                throw new InvalidOperationException($"La definición contiene el catálogo {codigo} más de una vez.");
        }

        foreach (string json in snapshots)
        {
            JsonObject snapshot = JsonNode.Parse(json) as JsonObject
                ?? throw new InvalidOperationException("La biblioteca contiene un snapshot de catálogo inválido.");
            Catalogo[] validado = Leer("{\"catalogos\":[" + snapshot.ToJsonString() + "]}").ToArray();
            string codigo = validado[0].Codigo;
            if (porCodigo.TryGetValue(codigo, out JsonObject? existente))
            {
                if (!JsonNode.DeepEquals(existente, snapshot))
                    throw new InvalidOperationException($"El borrador ya contiene un snapshot distinto de {codigo}; no se sobrescribió.");
                continue;
            }
            existentes.Add(snapshot.DeepClone());
            porCodigo.Add(codigo, snapshot);
        }
        return root.ToJsonString();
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
            _ = objeto["valor"]?.GetValue<string>() is { Length: > 0 } valor && !string.IsNullOrWhiteSpace(valor)
                ? valor.Trim()
                : Texto(objeto, "nombre");
            if (!claves.Add(clave))
                throw new InvalidOperationException($"El catálogo {codigo} contiene el código de elemento {clave} duplicado.");
        }
    }
}
