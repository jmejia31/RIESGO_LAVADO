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
        return LeerCatalogos(root, copiar: true);
    }

    public static IReadOnlyList<Catalogo> LeerParaActualizar(JsonObject root) =>
        LeerCatalogos(root, copiar: false);

    private static IReadOnlyList<Catalogo> LeerCatalogos(JsonObject root, bool copiar)
    {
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
            string codigo = LeerCodigo(snapshot, codigoMapa);
            string nombre = TextoAlternativo(snapshot, codigo, "nombre", "etiqueta", "descripcion", "codigo", "identificador");
            if (!codigos.Add(codigo))
                throw new InvalidOperationException($"El código de catálogo {codigo} está duplicado en el borrador.");

            JsonArray elementos = snapshot["elementos"] as JsonArray
                ?? snapshot["elementosRespaldo"] as JsonArray
                ?? throw new InvalidOperationException($"El catálogo {codigo} no contiene su colección de elementos.");
            ValidarElementos(codigo, elementos);
            resultado.Add(copiar
                ? new Catalogo(codigo, nombre, (JsonObject)snapshot.DeepClone(), (JsonArray)elementos.DeepClone())
                : new Catalogo(codigo, nombre, snapshot, elementos));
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
            string codigo = LeerCodigo(catalogo, codigoMapa);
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
                if (!SnapshotsEquivalentes(codigo, existente, snapshot))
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

    public static JsonObject CrearSnapshotInstitucional(Catalogo catalogo)
    {
        var snapshot = (JsonObject)ResolverContenidoFuente(catalogo.Snapshot).DeepClone();
        string codigo = LeerCodigo(snapshot, catalogo.Codigo);
        if (!string.Equals(codigo, catalogo.Codigo, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("La identidad del snapshot no coincide con el código físico del catálogo.");
        snapshot["codigo"] ??= catalogo.Codigo;
        return snapshot;
    }

    /// <summary>
    /// Resolves the source snapshot envelope emitted by the form builder. A form reference
    /// may keep the complete library snapshot in metadatosOriginales while projecting its
    /// elements at the outer level. The envelope is trusted only when identity and element
    /// content match exactly; otherwise it remains ordinary catalog metadata.
    /// </summary>
    public static JsonObject ResolverContenidoFuente(JsonObject snapshot)
    {
        if (snapshot["metadatosOriginales"] is not JsonObject source) return snapshot;
        string? outerCode = LeerTextoOpcional(snapshot, "codigo", "code");
        string? sourceCode = LeerTextoOpcional(source, "codigo", "code");
        string? outerName = LeerTextoOpcional(snapshot, "nombre", "name");
        string? sourceName = LeerTextoOpcional(source, "nombre", "name");
        if (string.IsNullOrWhiteSpace(outerCode)
            || !string.Equals(outerCode, sourceCode, StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrWhiteSpace(outerName)
            || !string.Equals(outerName, sourceName, StringComparison.Ordinal)
            || snapshot["elementos"] is not JsonArray projectedElements
            || source["elementos"] is not JsonArray sourceElements
            || !JsonNode.DeepEquals(projectedElements, sourceElements))
        {
            return snapshot;
        }

        return source;
    }

    public static JsonObject? ResolverMetadatosIdentidad(JsonObject snapshot) =>
        ResolverContenidoFuente(snapshot)["metadatosOriginales"] as JsonObject;

    public static JsonObject ObtenerOCrearMetadatosIdentidad(JsonObject snapshot)
    {
        JsonObject content = ResolverContenidoFuente(snapshot);
        if (content["metadatosOriginales"] is JsonObject metadata) return metadata;
        metadata = new JsonObject();
        content["metadatosOriginales"] = metadata;
        return metadata;
    }

    public static bool SnapshotsEquivalentes(string codigo, JsonObject izquierda, JsonObject derecha)
    {
        Catalogo a = Leer("{\"catalogos\":{" + System.Text.Json.JsonSerializer.Serialize(codigo) + ":" + izquierda.ToJsonString() + "}}").Single();
        Catalogo b = Leer("{\"catalogos\":{" + System.Text.Json.JsonSerializer.Serialize(codigo) + ":" + derecha.ToJsonString() + "}}").Single();
        if (!string.Equals(a.Codigo, b.Codigo, StringComparison.OrdinalIgnoreCase)) return false;
        var snapshotA = (JsonObject)ResolverContenidoFuente(a.Snapshot).DeepClone();
        var snapshotB = (JsonObject)ResolverContenidoFuente(b.Snapshot).DeepClone();
        snapshotA.Remove("codigo");
        snapshotA.Remove("identificador");
        snapshotB.Remove("codigo");
        snapshotB.Remove("identificador");
        QuitarMetadatosDeProyeccion(snapshotA);
        QuitarMetadatosDeProyeccion(snapshotB);
        NormalizarActivoImplicitoElementos(snapshotA);
        NormalizarActivoImplicitoElementos(snapshotB);
        return JsonNode.DeepEquals(snapshotA, snapshotB);
    }

    private static void NormalizarActivoImplicitoElementos(JsonObject snapshot)
    {
        if (snapshot["elementos"] is not JsonArray elementos) return;
        foreach (JsonNode? item in elementos)
        {
            if (item is JsonObject obj && !obj.ContainsKey("activo"))
                obj["activo"] = true;
        }
    }

    private static void QuitarMetadatosDeProyeccion(JsonObject snapshot)
    {
        if (snapshot["metadatosOriginales"] is not JsonObject metadata) return;

        // The library projection adds these values from the current physical
        // revision. They identify that projection, not the catalog content a
        // draft is editing. Keep every other original metadata property exact.
        metadata.Remove("catalogoId");
        metadata.Remove("catalogoVersion");
        metadata.Remove("catalogoHash");
        metadata.Remove("rolSemantico");
        metadata.Remove("estadoAprobacion");
        if (metadata.Count == 0) snapshot.Remove("metadatosOriginales");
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

    private static string LeerCodigo(JsonObject item, string? claveMapa)
    {
        string? codigo = LeerIdentidad(item, "codigo");
        string? identificador = LeerIdentidad(item, "identificador");
        if (codigo is not null && identificador is not null
            && !string.Equals(codigo, identificador, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("El catálogo contiene valores de identidad codigo e identificador contradictorios.");
        string identidad = codigo ?? identificador ?? claveMapa?.Trim()
            ?? throw new InvalidOperationException("El catálogo requiere una identidad estable (codigo/identificador o clave de mapa).");
        if (!string.IsNullOrWhiteSpace(claveMapa)
            && !string.Equals(identidad, claveMapa.Trim(), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("La clave del mapa de catálogos contradice la identidad del snapshot.");
        return identidad;
    }

    private static string? LeerIdentidad(JsonObject item, string propiedad)
    {
        if (item[propiedad] is null) return null;
        if (item[propiedad] is not JsonValue value || !value.TryGetValue(out string? texto) || string.IsNullOrWhiteSpace(texto))
            throw new InvalidOperationException($"La identidad {propiedad} del catálogo debe ser texto no vacío.");
        return texto.Trim();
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

    public static string? LeerRolSemantico(JsonObject snapshot)
    {
        JsonObject content = ResolverContenidoFuente(snapshot);
        if (content["metadatosOriginales"] is JsonObject metadatos)
        {
            if (LeerTextoOpcional(metadatos, "rolSemantico", "rol_semantico") is string fromMeta)
                return fromMeta.ToUpperInvariant();
            if (metadatos["metadatosOriginales"] is JsonObject nested
                && LeerTextoOpcional(nested, "rolSemantico", "rol_semantico") is string fromNested)
                return fromNested.ToUpperInvariant();
        }
        return LeerTextoOpcional(content, "rolSemantico", "rol_semantico")?.ToUpperInvariant();
    }

    public static string? ResolverRolSemanticoAutorizado(string? columnRole, JsonObject verifiedSnapshot, string catalogCode)
    {
        string? normalizedColumn = string.IsNullOrWhiteSpace(columnRole) ? null : columnRole.Trim().ToUpperInvariant();
        string? normalizedSnapshot = LeerRolSemantico(verifiedSnapshot);
        if (normalizedColumn is not null && normalizedSnapshot is not null
            && !string.Equals(normalizedColumn, normalizedSnapshot, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"El rol semántico de la columna ({normalizedColumn}) discrepa del snapshot verificado ({normalizedSnapshot}) para el catálogo {catalogCode}.");
        }
        return normalizedColumn ?? normalizedSnapshot;
    }

    private static string? LeerTextoOpcional(JsonObject obj, params string[] names)
    {
        foreach (string name in names)
        {
            if (obj[name] is JsonValue value && value.TryGetValue(out string? text) && !string.IsNullOrWhiteSpace(text))
                return text.Trim();
        }
        return null;
    }
}
