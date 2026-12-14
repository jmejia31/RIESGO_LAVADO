using System.Text.Json.Nodes;
using System.Text.Json;
using Oracle.ManagedDataAccess.Client;
using RL.API.Features.MatricesRiesgos.Domain;

namespace RL.API.Features.Catalogos.Persistence;

/// <summary>
/// Validador autoritativo de solo lectura que complementa al postcheck SQL 69
/// (69_postcheck_catalogos_gobernanza_solo_lectura.sql).
/// Parsea el JSON completo de cada última revisión persistida (incluyendo escapes
/// Unicode \uXXXX y espacios), verifica el hash SHA-256 UTF-8 legítimo, valida
/// concordancia de raíz codigo/nombre/rolSemantico y compara el contenido exacto
/// (código, valor, orden y estado) de los elementos activos en RL_MR_ELEMENTOS_CATALOGO.
/// </summary>
public static class CatalogGovernancePostcheckValidator
{
    public sealed record PostcheckReport(int ActiveCatalogsVerified, int ActiveElementsVerified);

    /// <summary>Parses and validates one complete legacy snapshot before governance DDL.</summary>
    public static string? ValidateSnapshotForGovernance(string json, string codigo, string nombre, string expectedHash)
    {
        ValidateNoDuplicateProperties(json, codigo);
        JsonObject root = JsonNode.Parse(json) as JsonObject
            ?? throw new InvalidOperationException($"Preflight autoritativo: JSON inválido en {codigo}.");
        string? snapCodigo = root["codigo"]?.GetValue<string>();
        if (!string.Equals(snapCodigo?.Trim(), codigo.Trim(), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Preflight autoritativo: identidad divergente en {codigo}.");
        string? snapNombre = root["nombre"]?.GetValue<string>();
        if (!string.Equals(snapNombre, nombre, StringComparison.Ordinal))
            throw new InvalidOperationException($"Preflight autoritativo: nombre divergente en {codigo}.");
        string calculatedHash = CatalogoSnapshotBiblioteca.CalcularHash(root);
        if (!string.Equals(calculatedHash, expectedHash.Trim(), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Preflight autoritativo: hash divergente en {codigo}.");
        _ = root["elementos"] as JsonArray
            ?? throw new InvalidOperationException($"Preflight autoritativo: elementos ausentes en {codigo}.");
        return LeerRolSemanticoEstricto(json, codigo);
    }

    public static async Task<PostcheckReport> VerifyAsync(
        OracleConnection conn,
        CancellationToken cancellationToken = default)
    {
        CatalogLibrarySchemaState schemaState = await CatalogWorkflowSchema.InspectAsync(conn);
        if (schemaState != CatalogLibrarySchemaState.Governed)
            throw new InvalidOperationException($"Postcheck autoritativo fallido: el esquema actual es {schemaState}, se esperaba Governed.");

        const string sql = """
            SELECT c.CAT_ID,
                   c.CAT_CODIGO,
                   c.CAT_NOMBRE,
                   c.CAT_VERSION,
                   c.CAT_HASH,
                   c.CAT_ROL_SEMANTICO,
                   r.CREV_VERSION,
                   r.CREV_HASH,
                   r.CREV_SNAPSHOT_JSON
              FROM RL_MR_CATALOGOS c
              LEFT JOIN (
                  SELECT CREV_CATALOGO_ID,
                         CREV_VERSION,
                         CREV_HASH,
                         CREV_SNAPSHOT_JSON,
                         ROW_NUMBER() OVER (PARTITION BY CREV_CATALOGO_ID ORDER BY CREV_VERSION DESC) AS RN
                    FROM RL_MR_CATALOGOS_REVISIONES
              ) r ON r.CREV_CATALOGO_ID = c.CAT_ID AND r.RN = 1
             WHERE c.CAT_ACTIVO = 1
             ORDER BY c.CAT_ID
            """;

        var rows = new List<(long Id, string Codigo, string Nombre, int Version, string? Hash, string? Rol, int? RevVersion, string? RevHash, string? SnapshotJson)>();
        await using (var cmd = new OracleCommand(sql, conn))
        await using (var reader = await cmd.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                rows.Add((
                    reader.GetInt64(0),
                    reader.GetString(1),
                    reader.GetString(2),
                    reader.GetInt32(3),
                    reader.IsDBNull(4) ? null : reader.GetString(4),
                    reader.IsDBNull(5) ? null : reader.GetString(5),
                    reader.IsDBNull(6) ? null : reader.GetInt32(6),
                    reader.IsDBNull(7) ? null : reader.GetString(7),
                    reader.IsDBNull(8) ? null : reader.GetString(8)));
            }
        }

        if (rows.Count == 0)
            throw new InvalidOperationException("Postcheck autoritativo fallido: no existen catálogos activos verificables.");

        int totalElementsVerified = 0;
        foreach (var row in rows)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (row.RevVersion is null || row.RevHash is null || row.SnapshotJson is null)
                throw new InvalidOperationException($"Postcheck autoritativo: el catálogo activo {row.Codigo} no tiene una revisión persistida completa.");

            if (row.RevVersion.Value < row.Version)
                throw new InvalidOperationException($"Postcheck autoritativo: revisión inferior a la versión del maestro en {row.Codigo} (CAT_VERSION={row.Version}, CREV_VERSION={row.RevVersion}).");

            if (string.IsNullOrWhiteSpace(row.Hash) || !string.Equals(row.Hash.Trim(), row.RevHash!.Trim(), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"Postcheck autoritativo: CAT_HASH diverge de CREV_HASH en {row.Codigo}.");

            ValidateNoDuplicateProperties(row.SnapshotJson, row.Codigo);
            JsonObject root = JsonNode.Parse(row.SnapshotJson) as JsonObject
                ?? throw new InvalidOperationException($"Postcheck autoritativo: CREV_SNAPSHOT_JSON no es un objeto JSON válido en {row.Codigo}.");

            string expectedHash = CatalogoSnapshotBiblioteca.CalcularHash(root);
            if (!string.Equals(row.RevHash!.Trim(), expectedHash, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"Postcheck autoritativo: CREV_HASH no coincide con CatalogoSnapshotBiblioteca.CalcularHash en {row.Codigo}.");

            string? snapCodigo = root["codigo"]?.GetValue<string>();
            string? snapNombre = root["nombre"]?.GetValue<string>();
            if (!string.Equals(snapCodigo?.Trim(), row.Codigo.Trim(), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"Postcheck autoritativo: codigo raíz divergente en {row.Codigo} ('{snapCodigo}').");
            if (!string.Equals(snapNombre, row.Nombre, StringComparison.Ordinal))
                throw new InvalidOperationException($"Postcheck autoritativo: nombre raíz divergente en {row.Codigo} (maestro='{row.Nombre}', snapshot='{snapNombre}').");

            string? snapRol = LeerRolSemanticoEstricto(row.SnapshotJson, row.Codigo);
            if (!string.IsNullOrWhiteSpace(snapRol)
                && (string.IsNullOrWhiteSpace(row.Rol) || !string.Equals(snapRol.Trim(), row.Rol.Trim(), StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException($"Postcheck autoritativo: rolSemantico divergente en {row.Codigo} (maestro='{row.Rol}', snapshot='{snapRol}').");

            JsonArray snapElementsNode = root["elementos"] as JsonArray
                ?? throw new InvalidOperationException($"Postcheck autoritativo: elementos ausentes en snapshot de {row.Codigo}.");

            var snapActiveElements = new List<(string Codigo, string Valor, int Orden)>();
            var snapCodesSeen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int fallbackOrder = 0;
            foreach (JsonNode? itemNode in snapElementsNode)
            {
                fallbackOrder++;
                if (itemNode is not JsonObject itemObj)
                    throw new InvalidOperationException($"Postcheck autoritativo: elemento inválido en snapshot de {row.Codigo}.");
                bool isActive = itemObj["activo"] is null || itemObj["activo"]!.GetValue<bool>();
                if (!isActive) continue;

                string itemCode = ReadElementText(itemObj, "codigo", "code", "clave", "id")
                    ?? throw new InvalidOperationException($"Postcheck autoritativo: elemento sin código en snapshot de {row.Codigo}.");
                string itemValue = ReadElementText(itemObj, "valor", "value", "etiqueta", "label", "nombre")
                    ?? throw new InvalidOperationException($"Postcheck autoritativo: elemento {itemCode} sin valor en snapshot de {row.Codigo}.");
                int itemOrder = itemObj["orden"]?.GetValue<int>() ?? fallbackOrder;
                if (!snapCodesSeen.Add(itemCode))
                    throw new InvalidOperationException($"Postcheck autoritativo: elemento duplicado '{itemCode}' en snapshot de {row.Codigo}.");
                snapActiveElements.Add((itemCode, itemValue, itemOrder));
            }
            snapActiveElements.Sort((a, b) =>
            {
                int cmp = a.Orden.CompareTo(b.Orden);
                return cmp != 0 ? cmp : StringComparer.OrdinalIgnoreCase.Compare(a.Codigo, b.Codigo);
            });

            var dbActiveElements = new List<(string Codigo, string Valor, int Orden)>();
            var dbCodesSeen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            const string elemSql = @"SELECT ELE_CODIGO, ELE_VALOR, ELE_ORDEN
                                       FROM RL_MR_ELEMENTOS_CATALOGO
                                      WHERE ELE_CATALOGO_ID = :id AND ELE_ACTIVO = 1
                                      ORDER BY ELE_ORDEN, ELE_CODIGO";
            await using (var elemCmd = new OracleCommand(elemSql, conn))
            {
                elemCmd.Parameters.Add(new OracleParameter("id", row.Id));
                await using var elemReader = await elemCmd.ExecuteReaderAsync(cancellationToken);
                while (await elemReader.ReadAsync(cancellationToken))
                {
                    string eleCode = elemReader.GetString(0).Trim();
                    string eleValue = elemReader.GetString(1).Trim();
                    int eleOrder = elemReader.GetInt32(2);
                    if (!dbCodesSeen.Add(eleCode))
                        throw new InvalidOperationException($"Postcheck autoritativo: elemento activo duplicado '{eleCode}' en tabla para {row.Codigo}.");
                    dbActiveElements.Add((eleCode, eleValue, eleOrder));
                }
            }

            if (dbActiveElements.Count != snapActiveElements.Count)
                throw new InvalidOperationException($"Postcheck autoritativo: cantidad de elementos activos divergente en {row.Codigo} (tabla={dbActiveElements.Count}, snapshot={snapActiveElements.Count}).");

            for (int i = 0; i < dbActiveElements.Count; i++)
            {
                var dbEl = dbActiveElements[i];
                var snapEl = snapActiveElements[i];
                if (!string.Equals(dbEl.Codigo, snapEl.Codigo, StringComparison.OrdinalIgnoreCase)
                    || !string.Equals(dbEl.Valor, snapEl.Valor, StringComparison.Ordinal)
                    || dbEl.Orden != snapEl.Orden)
                {
                    throw new InvalidOperationException(
                        $"Postcheck autoritativo: elemento divergente en {row.Codigo} posición {i + 1} " +
                        $"(tabla=[{dbEl.Codigo}|{dbEl.Valor}|{dbEl.Orden}], snapshot=[{snapEl.Codigo}|{snapEl.Valor}|{snapEl.Orden}]).");
                }
            }

            totalElementsVerified += dbActiveElements.Count;
        }

        return new PostcheckReport(rows.Count, totalElementsVerified);
    }

    private static string? ReadElementText(JsonObject obj, params string[] keys)
    {
        foreach (string key in keys)
        {
            if (obj[key] is JsonValue val && val.TryGetValue<string>(out string? text) && !string.IsNullOrWhiteSpace(text))
                return text.Trim();
        }
        return null;
    }

    private static string? LeerRolSemanticoEstricto(string json, string codigo)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException($"Postcheck autoritativo: JSON inválido en {codigo}.", ex);
        }

        using (document)
        {
            var roles = new List<string?>();
            LeerRolesDeObjeto(document.RootElement, "raíz", roles, codigo);

            if (document.RootElement.TryGetProperty("metadatosOriginales", out JsonElement metadata))
            {
                if (metadata.ValueKind != JsonValueKind.Object)
                    throw new InvalidOperationException($"Postcheck autoritativo: metadatosOriginales inválidos en {codigo}.");
                LeerRolesDeObjeto(metadata, "metadatosOriginales", roles, codigo);
                if (metadata.TryGetProperty("metadatosOriginales", out JsonElement nested))
                {
                    if (nested.ValueKind != JsonValueKind.Object)
                        throw new InvalidOperationException($"Postcheck autoritativo: metadatosOriginales anidado inválido en {codigo}.");
                    LeerRolesDeObjeto(nested, "metadatosOriginales.metadatosOriginales", roles, codigo);
                }
            }

            string? role = null;
            bool hasNullRole = false;
            foreach (string? candidate in roles)
            {
                if (candidate is null)
                {
                    hasNullRole = true;
                    continue;
                }
                if (role is not null && !string.Equals(role, candidate, StringComparison.Ordinal))
                    throw new InvalidOperationException($"Postcheck autoritativo: conflicto de rol semántico en {codigo}.");
                role = candidate;
            }
            if (hasNullRole && role is not null)
                throw new InvalidOperationException($"Postcheck autoritativo: conflicto entre rol semántico nulo y declarado en {codigo}.");
            return role;
        }
    }

    private static void ValidateNoDuplicateProperties(string json, string codigo)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        ValidateNoDuplicateProperties(document.RootElement, "$", codigo);
    }

    private static void ValidateNoDuplicateProperties(JsonElement element, string path, string codigo)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (JsonProperty property in element.EnumerateObject())
            {
                if (!names.Add(property.Name))
                    throw new InvalidOperationException($"Postcheck autoritativo: propiedad duplicada '{property.Name}' en {path} para {codigo}.");
                ValidateNoDuplicateProperties(property.Value, $"{path}.{property.Name}", codigo);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            int index = 0;
            foreach (JsonElement item in element.EnumerateArray())
                ValidateNoDuplicateProperties(item, $"{path}[{index++}]", codigo);
        }
    }

    private static void LeerRolesDeObjeto(JsonElement obj, string path, ICollection<string?> roles, string codigo)
    {
        JsonElement? value = null;
        string? propertyName = null;
        foreach (JsonProperty property in obj.EnumerateObject())
        {
            if (property.Name is not ("rolSemantico" or "rol_semantico")) continue;
            if (value is not null)
                throw new InvalidOperationException($"Postcheck autoritativo: alias de rol duplicado en {path} para {codigo}.");
            value = property.Value;
            propertyName = property.Name;
        }

        if (value is null) return;
        JsonElement roleValue = value.Value;
        if (roleValue.ValueKind == JsonValueKind.Null)
        {
            roles.Add(null);
            return;
        }
        if (roleValue.ValueKind != JsonValueKind.String)
            throw new InvalidOperationException($"Postcheck autoritativo: {propertyName} debe ser texto o null en {path} para {codigo}.");

        string normalized = (roleValue.GetString() ?? string.Empty).Trim().ToUpperInvariant();
        if (normalized is not ("CAPTURA" or "CALCULO" or "MONITOREO"))
            throw new InvalidOperationException($"Postcheck autoritativo: rol semántico desconocido en {path} para {codigo}.");
        roles.Add(normalized);
    }
}
