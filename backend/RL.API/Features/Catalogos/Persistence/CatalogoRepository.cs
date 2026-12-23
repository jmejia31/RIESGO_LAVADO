using Oracle.ManagedDataAccess.Client;
using RL.API.Features.Catalogos.Contracts;
using RL.API.Features.Auditoria.Persistence;
using RL.API.Infrastructure.Database;
using System.Text.Json.Nodes;
using System.Text.Json;
using System.Globalization;
using Oracle.ManagedDataAccess.Types;
using RL.API.Features.MatricesRiesgos.Domain;

namespace RL.API.Features.Catalogos.Persistence;

public class CatalogoRepository : ICatalogoRepository
{
    private readonly OracleDbContext _db;
    private readonly IAuditoriaRepository _auditoriaRepository;

    public CatalogoRepository(OracleDbContext db, IAuditoriaRepository auditoriaRepository)
    {
        _db = db;
        _auditoriaRepository = auditoriaRepository;
    }

    public async Task<List<KeyValuePair<int, string>>> ObtenerRolesAsync()
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT ROL_ID, ROL_NOMBRE FROM RL_ROLES WHERE ROL_ACTIVO = 1 ORDER BY ROL_NOMBRE";

        var list = new List<KeyValuePair<int, string>>();
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(new KeyValuePair<int, string>(
                Convert.ToInt32(reader["ROL_ID"]),
                reader["ROL_NOMBRE"].ToString()!
            ));
        }
        return list;
    }

    public async Task<List<KeyValuePair<int, string>>> ObtenerDominiosAsync()
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT DOM_ID, DOM_NOMBRE FROM RL_DOMINIO WHERE DOM_ACTIVO = 1 ORDER BY DOM_NOMBRE";

        var list = new List<KeyValuePair<int, string>>();
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(new KeyValuePair<int, string>(
                Convert.ToInt32(reader["DOM_ID"]),
                reader["DOM_NOMBRE"].ToString()!
            ));
        }
        return list;
    }

    public async Task<List<Modulo>> ObtenerModulosAsync()
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT MOD_ID, MOD_NOMBRE, MOD_DESCRIPCION, MOD_RUTA, MOD_ICONO, MOD_SECCION, MOD_ACTIVO FROM RL_MODULOS WHERE MOD_ACTIVO = 1 ORDER BY MOD_SECCION, MOD_NOMBRE";

        var list = new List<Modulo>();
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(new Modulo
            {
                ModId = Convert.ToInt32(reader["MOD_ID"]),
                ModNombre = reader["MOD_NOMBRE"].ToString()!,
                ModDescripcion = reader["MOD_DESCRIPCION"] == DBNull.Value ? null : reader["MOD_DESCRIPCION"].ToString(),
                ModRuta = reader["MOD_RUTA"].ToString()!,
                ModIcono = reader["MOD_ICONO"].ToString()!,
                ModSeccion = reader["MOD_SECCION"].ToString()!,
                ModActivo = Convert.ToInt32(reader["MOD_ACTIVO"])
            });
        }
        return list;
    }

    public async Task<List<CatalogoMatricesDto>> ListarMatricesAsync(bool incluirInactivos)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        bool workflowDisponible = await CatalogWorkflowSchema.IsAvailableAsync(conn);
        string sql = workflowDisponible
            ? @"SELECT CAT_ID, CAT_CODIGO, CAT_NOMBRE, CAT_ACTIVO, CAT_VERSION, CAT_ESTADO, CAT_HASH, CAT_ROL_SEMANTICO FROM RL_MR_CATALOGOS
                WHERE (:incluir = 1 OR CAT_ACTIVO = 1) ORDER BY CAT_CODIGO"
            : @"SELECT CAT_ID, CAT_CODIGO, CAT_NOMBRE, CAT_ACTIVO, 1 AS CAT_VERSION, 'LEGACY_REVIEW' AS CAT_ESTADO,
                       CAST(NULL AS VARCHAR2(64)) AS CAT_HASH, CAST(NULL AS VARCHAR2(80)) AS CAT_ROL_SEMANTICO
                FROM RL_MR_CATALOGOS WHERE (:incluir = 1 OR CAT_ACTIVO = 1) ORDER BY CAT_CODIGO";
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        cmd.Parameters.Add(new OracleParameter("incluir", incluirInactivos ? 1 : 0));
        var encabezados = new List<(long Id, string Codigo, string Nombre, bool Activo, int Version, string Estado, string? Hash, string? Rol)>();
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            long id = Convert.ToInt64(reader[0]);
            encabezados.Add((id, reader[1].ToString()!, reader[2].ToString()!, Convert.ToInt32(reader[3]) == 1,
                Convert.ToInt32(reader[4]), reader[5].ToString()!, reader.IsDBNull(6) ? null : reader[6].ToString(), reader.IsDBNull(7) ? null : reader[7].ToString()));
        }
        var result = new List<CatalogoMatricesDto>(encabezados.Count);
        foreach (var encabezado in encabezados)
        {
            IReadOnlyList<ElementoCatalogoMatricesDto> elementos = await ElementosAsync(conn, encabezado.Id, incluirInactivos);
            result.Add(new CatalogoMatricesDto(encabezado.Id, encabezado.Codigo, encabezado.Nombre, encabezado.Activo,
                elementos, encabezado.Version, encabezado.Estado, encabezado.Hash, encabezado.Rol,
                RevisionToken: CalcularRevisionToken(encabezado.Codigo, encabezado.Nombre, encabezado.Activo,
                    encabezado.Version, encabezado.Estado, encabezado.Hash, encabezado.Rol, elementos)));
        }
        return result;
    }

    public async Task<List<CatalogoMatricesDto>> ListarBibliotecaAprobadaAsync()
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        var result = new List<CatalogoMatricesDto>();
        CatalogLibrarySchemaState schemaState = await CatalogWorkflowSchema.InspectAsync(conn);
        CatalogWorkflowSchema.EnsureLibraryAvailable(schemaState);
        await CatalogWorkflowSchema.EnsureCatalogRevisionsCompleteAsync(conn);
        {
            bool workflowDisponible = schemaState == CatalogLibrarySchemaState.Governed;
            string sql = workflowDisponible
                ? @"SELECT CAT_ID,CAT_CODIGO,CAT_NOMBRE,CAT_VERSION,CAT_ESTADO,CAT_ROL_SEMANTICO,
                           CREV_VERSION,CREV_HASH,CREV_SNAPSHOT_JSON,CAT_HASH
                      FROM (SELECT c.CAT_ID,c.CAT_CODIGO,c.CAT_NOMBRE,c.CAT_VERSION,c.CAT_ESTADO,c.CAT_ROL_SEMANTICO,
                                   r.CREV_VERSION,r.CREV_HASH,r.CREV_SNAPSHOT_JSON,c.CAT_HASH,
                                   ROW_NUMBER() OVER (PARTITION BY c.CAT_ID ORDER BY r.CREV_VERSION DESC) AS RN
                              FROM RL_MR_CATALOGOS c JOIN RL_MR_CATALOGOS_REVISIONES r ON r.CREV_CATALOGO_ID=c.CAT_ID
                             WHERE c.CAT_ACTIVO=1 AND c.CAT_ESTADO IN ('APPROVED','LEGACY_REVIEW')
                               AND (SELECT COUNT(*) FROM RL_MR_CATALOGOS identity_row
                                     WHERE identity_row.CAT_ACTIVO=1
                                       AND UPPER(TRIM(identity_row.CAT_CODIGO))=UPPER(TRIM(c.CAT_CODIGO)))=1)
                     WHERE RN=1 ORDER BY CAT_CODIGO"
                : @"SELECT CAT_ID,CAT_CODIGO,CAT_NOMBRE,CREV_VERSION,'PERSISTED' AS CAT_ESTADO,
                           CAST(NULL AS VARCHAR2(80)) AS CAT_ROL_SEMANTICO,CREV_VERSION,CREV_HASH,CREV_SNAPSHOT_JSON,CREV_HASH
                      FROM (SELECT c.CAT_ID,c.CAT_CODIGO,c.CAT_NOMBRE,r.CREV_VERSION,r.CREV_HASH,r.CREV_SNAPSHOT_JSON,
                                   ROW_NUMBER() OVER (PARTITION BY c.CAT_ID ORDER BY r.CREV_VERSION DESC) AS RN
                              FROM RL_MR_CATALOGOS c JOIN RL_MR_CATALOGOS_REVISIONES r ON r.CREV_CATALOGO_ID=c.CAT_ID
                             WHERE c.CAT_ACTIVO=1
                               AND (SELECT COUNT(*) FROM RL_MR_CATALOGOS identity_row
                                     WHERE identity_row.CAT_ACTIVO=1
                                       AND UPPER(TRIM(identity_row.CAT_CODIGO))=UPPER(TRIM(c.CAT_CODIGO)))=1)
                     WHERE RN=1 ORDER BY CAT_CODIGO";
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = sql;
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                long id = Convert.ToInt64(reader[0]);
                string code = reader[1].ToString()!;
                string name = reader[2].ToString()!;
                int masterVersion = Convert.ToInt32(reader[3]);
                int version = Convert.ToInt32(reader[6]);
                string hash = reader[7].ToString()!;
                string json = reader.GetString(8);
                string? masterHash = reader.IsDBNull(9) ? null : reader[9].ToString();
                string state = reader[4].ToString()!;
                if (workflowDisponible)
                {
                    if (version < masterVersion)
                        throw new InvalidOperationException($"La revisión persistida ({version}) es menor que la versión del maestro ({masterVersion}) del catálogo {code}; se excluyó la biblioteca inconsistente.");
                    if ((state == "APPROVED" && string.IsNullOrWhiteSpace(masterHash))
                        || (!string.IsNullOrWhiteSpace(masterHash) && !string.Equals(masterHash.Trim(), hash.Trim(), StringComparison.OrdinalIgnoreCase)))
                        throw new InvalidOperationException($"El hash del maestro diverge de la revisión persistida del catálogo {code}; se excluyó la biblioteca inconsistente.");
                }
                if (!string.Equals(hash, CatalogoSnapshotBiblioteca.CalcularHash(JsonNode.Parse(json)!), StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException($"El hash de la revisión persistida del catálogo {code} no coincide; se excluyó la biblioteca inconsistente.");
                CatalogoSnapshotBiblioteca.Catalogo snapshot = CatalogoSnapshotBiblioteca.Leer("{\"catalogos\":[" + json + "]}").Single();
                if (!string.Equals(snapshot.Codigo, code, StringComparison.OrdinalIgnoreCase)
                    || !string.Equals(snapshot.Nombre, name, StringComparison.Ordinal))
                    throw new InvalidOperationException($"La revisión persistida del catálogo {code} no coincide con su identidad física.");
                // Governed catalogs keep their lifecycle state in the public projection.
                // LEGACY_REVIEW may be consulted through an exact historical publication pin,
                // but is not a candidate for a new calculation dependency. PERSISTED is only
                // the compatibility label for schemas without catalog governance columns.
                string eligibleState = state;
                var items = snapshot.Elementos.OfType<JsonObject>().Select((item, index) => new ElementoCatalogoMatricesDto(
                    0, ReadJsonText(item, "codigo", "code", "clave", "id")!,
                    ReadJsonText(item, "valor", "value", "etiqueta", "label", "nombre")!,
                    item["orden"]?.GetValue<int>() ?? index + 1,
                    item["activo"]?.GetValue<bool>() ?? true)).ToArray();
                string? rolSemantico = CatalogoSnapshotBiblioteca.ResolverRolSemanticoAutorizado(
                    reader.IsDBNull(5) ? null : reader[5].ToString(),
                    snapshot.Snapshot,
                    code);
                result.Add(new CatalogoMatricesDto(id, code, name, true, items, version, eligibleState, hash, rolSemantico)
                {
                    Snapshot = (JsonObject)snapshot.Snapshot.DeepClone()
                });
            }
        }
        return result;
    }

    public async Task<CatalogoBibliotecaAdministracionDto> ListarBibliotecaAdministracionAsync()
    {
        await using var connection = _db.CreateConnection();
        await connection.OpenAsync();
        bool workflowDisponible = await CatalogWorkflowSchema.IsAvailableAsync(connection);
        List<CatalogoMatricesDto> result = await ListarMatricesAsync(incluirInactivos: true);
        return new CatalogoBibliotecaAdministracionDto(workflowDisponible, result);
    }

    private static string? ReadJsonText(JsonObject node, params string[] names)
    {
        foreach (string name in names)
        {
            JsonNode? value = node[name];
            if (value is JsonValue scalar)
            {
                if (scalar.TryGetValue<string>(out string? text)) return text;
                if (scalar.TryGetValue<long>(out long integer)) return integer.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
        }
        return null;
    }

    private static async Task<IReadOnlyList<ElementoCatalogoMatricesDto>> ElementosAsync(OracleConnection conn, long catalogoId, bool incluirInactivos)
    {
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = @"SELECT ELE_ID, ELE_CODIGO, ELE_VALOR, ELE_ORDEN, ELE_ACTIVO FROM RL_MR_ELEMENTOS_CATALOGO
                            WHERE ELE_CATALOGO_ID = :id AND (:incluir = 1 OR ELE_ACTIVO = 1) ORDER BY ELE_ORDEN, ELE_CODIGO";
        cmd.Parameters.Add(new OracleParameter("id", catalogoId));
        cmd.Parameters.Add(new OracleParameter("incluir", incluirInactivos ? 1 : 0));
        var result = new List<ElementoCatalogoMatricesDto>();
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync()) result.Add(new ElementoCatalogoMatricesDto(Convert.ToInt64(reader[0]), reader[1].ToString()!, reader[2].ToString()!, Convert.ToInt32(reader[3]), Convert.ToInt32(reader[4]) == 1));
        return result;
    }

    private static async Task<IReadOnlyList<ElementoCatalogoMatricesDto>> ElementosEnTransaccionAsync(OracleConnection conn, OracleTransaction trans, long catalogoId)
    {
        await using var command = conn.CreateCommand();
        command.Transaction = trans;
        command.CommandText = @"SELECT ELE_ID,ELE_CODIGO,ELE_VALOR,ELE_ORDEN,ELE_ACTIVO
            FROM RL_MR_ELEMENTOS_CATALOGO WHERE ELE_CATALOGO_ID=:id ORDER BY ELE_ORDEN,ELE_CODIGO";
        command.Parameters.Add(new OracleParameter("id", catalogoId));
        var result = new List<ElementoCatalogoMatricesDto>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            result.Add(new ElementoCatalogoMatricesDto(Convert.ToInt64(reader[0]), reader.GetString(1), reader.GetString(2), Convert.ToInt32(reader[3]), Convert.ToInt32(reader[4]) == 1));
        return result;
    }

    private static string CalcularRevisionToken(
        string codigo,
        string nombre,
        bool activo,
        int version,
        string estado,
        string? hash,
        string? rolSemantico,
        IReadOnlyList<ElementoCatalogoMatricesDto> elementos)
    {
        var snapshot = new JsonObject
        {
            ["codigo"] = codigo,
            ["nombre"] = nombre,
            ["activo"] = activo,
            ["version"] = version,
            ["estado"] = estado,
            ["hash"] = hash,
            ["rolSemantico"] = rolSemantico,
            ["elementos"] = new JsonArray(elementos.Select(elemento => new JsonObject
            {
                ["id"] = elemento.Id,
                ["codigo"] = elemento.Codigo,
                ["valor"] = elemento.Valor,
                ["orden"] = elemento.Orden,
                ["activo"] = elemento.Activo
            }).ToArray<JsonNode?>())
        };
        return CatalogoSnapshotBiblioteca.CalcularHash(snapshot);
    }

    private static void ValidarPrecondicionCatalogo(
        string codigo,
        string nombre,
        bool activo,
        int version,
        string estado,
        string? hash,
        string? rolSemantico,
        IReadOnlyList<ElementoCatalogoMatricesDto> elementos,
        int? expectedVersion,
        string? expectedRevisionToken)
    {
        if (!expectedVersion.HasValue || string.IsNullOrWhiteSpace(expectedRevisionToken))
            throw new InvalidOperationException("La operación requiere una revisión autoritativa del catálogo antes de modificarlo.");
        if (expectedVersion.Value != version)
            throw new InvalidOperationException("El catálogo cambió después de la confirmación; recargue la biblioteca e inténtelo de nuevo.");
        string actualToken = CalcularRevisionToken(codigo, nombre, activo, version, estado, hash, rolSemantico, elementos);
        if (!actualToken.Equals(expectedRevisionToken.Trim(), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("El contenido del catálogo cambió después de la confirmación; recargue la biblioteca e inténtelo de nuevo.");
    }

    public async Task<long> CrearCatalogoMatricesAsync(string codigo, string nombre, string? rolSemantico, long usuarioId)
    {
        await using var conn = _db.CreateConnection(); await conn.OpenAsync(); await using var trans = conn.BeginTransaction();
        try
        {
            await CatalogWorkflowSchema.LockCatalogIdentityWritesAsync(conn, trans);
            CatalogLibrarySchemaState catalogSchema = await CatalogWorkflowSchema.InspectAsync(conn, trans);
            CatalogWorkflowSchema.EnsureGovernedWorkflowAvailable(catalogSchema);
            string codigoNormalizado = codigo.Trim().ToUpperInvariant();
            await CatalogWorkflowSchema.EnsureCatalogIdentityConsistencyAsync(conn, trans, codigoNormalizado, catalogSchema);
            long? existingDraftId = null; string? existingName = null; string? existingRole = null;
            int matchingDrafts = 0;
            await using (var existingDraft = conn.CreateCommand())
            {
                existingDraft.Transaction = trans;
                existingDraft.CommandText = "SELECT CAT_ID,CAT_CODIGO,CAT_NOMBRE,CAT_ROL_SEMANTICO FROM RL_MR_CATALOGOS WHERE UPPER(TRIM(CAT_CODIGO))=UPPER(TRIM(:codigo)) AND CAT_ESTADO IN ('DRAFT','IN_REVIEW') AND CAT_ACTIVO=0 FOR UPDATE";
                existingDraft.Parameters.Add(new OracleParameter("codigo", codigoNormalizado));
                await using var reader = await existingDraft.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    matchingDrafts++;
                    if (matchingDrafts > 1)
                        throw new InvalidOperationException($"El código canónico {codigoNormalizado} tiene varias propuestas físicas; se requiere reconciliación y no se reutilizó una identidad arbitraria.");
                    existingDraftId = Convert.ToInt64(reader[0], System.Globalization.CultureInfo.InvariantCulture);
                    string existingCode = reader.GetString(1);
                    if (!string.Equals(existingCode, codigoNormalizado, StringComparison.Ordinal))
                        throw new InvalidOperationException($"El código canónico {codigoNormalizado} tiene una propuesta con otra variante física; no se creó ni reutilizó una identidad distinta.");
                    existingName = reader.GetString(2); existingRole = reader.IsDBNull(3) ? null : reader.GetString(3);
                }
            }
            if (existingDraftId.HasValue)
            {
                if (!string.Equals(existingName, nombre.Trim(), StringComparison.Ordinal)
                    || !string.Equals(existingRole, rolSemantico?.Trim(), StringComparison.Ordinal))
                    throw new InvalidOperationException("Ya existe una propuesta pendiente para el código solicitado con metadatos distintos; no se creó otra versión.");
                await trans.CommitAsync();
                return existingDraftId.Value;
            }
            await using (var identityState = conn.CreateCommand())
            {
                identityState.Transaction = trans;
                identityState.CommandText = @"SELECT CAT_CODIGO,CAT_ACTIVO
                    FROM RL_MR_CATALOGOS WHERE UPPER(TRIM(CAT_CODIGO))=UPPER(TRIM(:codigo)) FOR UPDATE";
                identityState.Parameters.Add(new OracleParameter("codigo", codigoNormalizado));
                await using var reader = await identityState.ExecuteReaderAsync();
                int rows = 0;
                int activeRows = 0;
                while (await reader.ReadAsync())
                {
                    rows++;
                    if (!string.Equals(reader.GetString(0), codigoNormalizado, StringComparison.Ordinal))
                        throw new InvalidOperationException($"El código canónico {codigoNormalizado} tiene otra variante física; no se creó ni reactivó una identidad.");
                    if (Convert.ToInt32(reader[1], System.Globalization.CultureInfo.InvariantCulture) == 1) activeRows++;
                }
                if (activeRows > 0)
                    throw new InvalidOperationException($"El código canónico {codigoNormalizado} ya existe activo; utilice la operación de crear versión para conservar su identidad e historial.");
                if (rows > 0 && activeRows == 0)
                    throw new InvalidOperationException($"El código canónico {codigoNormalizado} está retirado y permanece reservado; no se creó una identidad nueva.");
            }
            int version = await NextCatalogVersionAsync(conn, trans, codigoNormalizado);
            await using var cmd = conn.CreateCommand(); cmd.Transaction = trans;
            cmd.CommandText = @"INSERT INTO RL_MR_CATALOGOS
                (CAT_ID,CAT_CODIGO,CAT_NOMBRE,CAT_ACTIVO,CAT_VERSION,CAT_ESTADO,CAT_ROL_SEMANTICO,CAT_CREADOR_ID)
                VALUES (SEQ_RL_MR_CATALOGOS.NEXTVAL,:codigo,:nombre,0,:version,'DRAFT',:rol,:usuario) RETURNING CAT_ID INTO :id";
            cmd.Parameters.Add(new OracleParameter("codigo", codigoNormalizado)); cmd.Parameters.Add(new OracleParameter("nombre", nombre.Trim()));
            cmd.Parameters.Add(new OracleParameter("version", version)); cmd.Parameters.Add(new OracleParameter("rol", (object?)rolSemantico?.Trim() ?? DBNull.Value));
            cmd.Parameters.Add(new OracleParameter("usuario", usuarioId));
            var id = new OracleParameter("id", OracleDbType.Int64) { Direction = System.Data.ParameterDirection.Output }; cmd.Parameters.Add(id);
            await cmd.ExecuteNonQueryAsync();
            long newId = Convert.ToInt64(id.Value.ToString(), System.Globalization.CultureInfo.InvariantCulture);
            await AuditarAsync(conn, trans, newId, "CATALOG_DRAFT_CREATED", null, new { codigo = codigoNormalizado, nombre = nombre.Trim(), version, rolSemantico }, usuarioId);
            await trans.CommitAsync(); return newId;
        }
        catch (OracleException ex) when (ex.Number == 1)
        {
            // Two requests can both observe no pending draft before either inserts.
            // The unique constraint remains the authority; after it rejects the loser,
            // return the winner's identity only when its complete proposal matches.
            await trans.RollbackAsync();
            await using var concurrentDraft = conn.CreateCommand();
            concurrentDraft.CommandText = @"SELECT CAT_ID,CAT_CODIGO,CAT_NOMBRE,CAT_ROL_SEMANTICO
                FROM RL_MR_CATALOGOS
                WHERE UPPER(TRIM(CAT_CODIGO))=UPPER(TRIM(:codigo)) AND CAT_ESTADO IN ('DRAFT','IN_REVIEW') AND CAT_ACTIVO=0";
            concurrentDraft.Parameters.Add(new OracleParameter("codigo", codigo.Trim().ToUpperInvariant()));
            await using var reader = await concurrentDraft.ExecuteReaderAsync();
            var candidates = new List<(long Id, string Code, string Name, string? Role)>();
            while (await reader.ReadAsync())
            {
                candidates.Add((Convert.ToInt64(reader[0], System.Globalization.CultureInfo.InvariantCulture),
                    reader.GetString(1), reader.GetString(2), reader.IsDBNull(3) ? null : reader.GetString(3)));
            }

            string canonicalCode = codigo.Trim().ToUpperInvariant();
            if (candidates.Count == 1
                && string.Equals(candidates[0].Code, canonicalCode, StringComparison.Ordinal)
                && string.Equals(candidates[0].Name, nombre.Trim(), StringComparison.Ordinal)
                && string.Equals(candidates[0].Role, rolSemantico?.Trim(), StringComparison.Ordinal))
                return candidates[0].Id;

            if (candidates.Count > 1)
                throw new InvalidOperationException(
                    "El conflicto concurrente dejó varias propuestas para el código canónico; no se seleccionó ni reutilizó una identidad arbitraria.", ex);
            if (candidates.Count == 1)
                throw new InvalidOperationException(
                    "Una solicitud concurrente registró una propuesta distinta o una variante física del código solicitado; no se creó otra versión.", ex);

            throw;
        }
        catch { await trans.RollbackAsync(); throw; }
    }

    public async Task<long> CrearVersionCatalogoAsync(long catalogoId, long usuarioId)
    {
        await using var conn = _db.CreateConnection(); await conn.OpenAsync(); await using var trans = conn.BeginTransaction();
        try
        {
            await CatalogWorkflowSchema.LockCatalogIdentityWritesAsync(conn, trans);
            CatalogLibrarySchemaState catalogSchema = await CatalogWorkflowSchema.InspectAsync(conn, trans);
            CatalogWorkflowSchema.EnsureGovernedWorkflowAvailable(catalogSchema);
            const string lockSql = "SELECT CAT_CODIGO,CAT_NOMBRE,CAT_VERSION,CAT_ROL_SEMANTICO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id AND CAT_ESTADO IN ('APPROVED','LEGACY_REVIEW') AND CAT_ACTIVO=1 FOR UPDATE";
            string codigo, nombre; int version; string? rol;
            await using (var read = conn.CreateCommand())
            {
                read.Transaction = trans; read.CommandText = lockSql; read.Parameters.Add(new OracleParameter("id", catalogoId));
                await using var reader = await read.ExecuteReaderAsync();
                if (!await reader.ReadAsync()) throw new KeyNotFoundException("No se encontró una versión aprobada del catálogo.");
                codigo = reader.GetString(0); nombre = reader.GetString(1); version = reader.GetInt32(2); rol = reader.IsDBNull(3) ? null : reader.GetString(3);
            }
            await using (var existingDraft = conn.CreateCommand())
            {
                existingDraft.Transaction = trans; existingDraft.CommandText = "SELECT CAT_ID FROM RL_MR_CATALOGOS WHERE UPPER(TRIM(CAT_CODIGO))=UPPER(TRIM(:codigo)) AND CAT_ESTADO IN ('DRAFT','IN_REVIEW') AND CAT_ACTIVO=0 FOR UPDATE";
                existingDraft.Parameters.Add(new OracleParameter("codigo", codigo));
                var pendingIds = new List<long>();
                await using (var reader = await existingDraft.ExecuteReaderAsync())
                    while (await reader.ReadAsync()) pendingIds.Add(Convert.ToInt64(reader[0], System.Globalization.CultureInfo.InvariantCulture));
                if (pendingIds.Count > 1)
                    throw new InvalidOperationException("Hay varias versiones borrador del mismo código canónico; se canceló la clonación para no elegir una identidad arbitraria.");
                if (pendingIds.Count == 1)
                {
                    long draftId = pendingIds[0];
                    await trans.CommitAsync();
                    return draftId;
                }
            }
            // The API must inspect the topology of the exact Oracle session
            // serving this POST. Successful CLI preflight on another connection
            // is not evidence that the running backend uses the same schema.
            CatalogGovernanceMigrationStage migrationStage =
                await CatalogWorkflowSchema.InspectMigrationStageAsync(conn, catalogSchema, trans);
            if (migrationStage != CatalogGovernanceMigrationStage.AlreadyApplied)
                throw new InvalidOperationException(
                    $"La conexión Oracle de esta API no tiene habilitado el versionamiento físico de catálogos " +
                    $"(estado={migrationStage}). No se creó ninguna versión. " +
                    "Compare la identidad Oracle del backend con la del migrador antes de realizar cualquier cambio DBA.");
            version = await NextCatalogVersionAsync(conn, trans, codigo);
            const string insertSql = @"INSERT INTO RL_MR_CATALOGOS
                (CAT_ID,CAT_CODIGO,CAT_NOMBRE,CAT_ACTIVO,CAT_VERSION,CAT_ESTADO,CAT_ROL_SEMANTICO,CAT_CREADOR_ID)
                VALUES (SEQ_RL_MR_CATALOGOS.NEXTVAL,:codigo,:nombre,0,:version,'DRAFT',:rol,:usuario) RETURNING CAT_ID INTO :id";
            long nuevaId;
            await using (var insert = conn.CreateCommand())
            {
                insert.Transaction = trans; insert.CommandText = insertSql;
                insert.Parameters.Add(new OracleParameter("codigo", codigo)); insert.Parameters.Add(new OracleParameter("nombre", nombre));
                insert.Parameters.Add(new OracleParameter("version", version)); insert.Parameters.Add(new OracleParameter("rol", (object?)rol ?? DBNull.Value));
                insert.Parameters.Add(new OracleParameter("usuario", usuarioId)); var id = new OracleParameter("id", OracleDbType.Int64) { Direction = System.Data.ParameterDirection.Output }; insert.Parameters.Add(id);
                try
                {
                    await insert.ExecuteNonQueryAsync();
                }
                catch (OracleException ex) when (ex.Number == 1)
                {
                    // Match complete constraint names: the new composite UQ
                    // begins with the legacy UQ's name and must not be reported
                    // as evidence that DDL 68 is missing.
                    if (CatalogWorkflowSchema.OracleErrorMentionsConstraint(ex.Message, "UQ_RL_MR_CAT_COD"))
                        throw new InvalidOperationException(
                            $"La conexión Oracle de la API rechazó la versión del catálogo {codigo} " +
                            "porque conserva la restricción heredada UQ_RL_MR_CAT_COD. " +
                            "No se creó la versión. Verifique la identidad del esquema de la API; no repita DDL 68 automáticamente.", ex);

                    if (CatalogWorkflowSchema.OracleErrorMentionsConstraint(ex.Message, "UQ_RL_MR_CAT_COD_VER"))
                        throw new InvalidOperationException(
                            $"Oracle rechazó la versión v{version} del catálogo {codigo} por conflicto de " +
                            "unicidad entre código y versión (UQ_RL_MR_CAT_COD_VER). No se creó la versión. " +
                            "Verifique las versiones existentes, reservas de auditoría y el esquema de la API.", ex);

                    throw new InvalidOperationException(
                        $"Oracle rechazó la creación de la versión v{version} del catálogo {codigo} " +
                        "por otra restricción de unicidad. No se creó la versión; investigue el nombre exacto " +
                        "de la restricción en el registro del servidor, sin modificar datos institucionales.", ex);
                }
                nuevaId = Convert.ToInt64(id.Value.ToString());
            }
            await using (var copy = conn.CreateCommand())
            {
                copy.Transaction = trans; copy.CommandText = @"INSERT INTO RL_MR_ELEMENTOS_CATALOGO (ELE_ID,ELE_CATALOGO_ID,ELE_CODIGO,ELE_VALOR,ELE_ORDEN,ELE_ACTIVO)
                    SELECT SEQ_RL_MR_ELEMENTOS.NEXTVAL,:nuevo,ELE_CODIGO,ELE_VALOR,ELE_ORDEN,ELE_ACTIVO FROM RL_MR_ELEMENTOS_CATALOGO WHERE ELE_CATALOGO_ID=:origen";
                copy.Parameters.Add(new OracleParameter("nuevo", nuevaId)); copy.Parameters.Add(new OracleParameter("origen", catalogoId)); await copy.ExecuteNonQueryAsync();
            }
            await AuditarAsync(conn, trans, nuevaId, "CATALOG_VERSION_DRAFT_CREATED", catalogoId.ToString(System.Globalization.CultureInfo.InvariantCulture), new { id = nuevaId, codigo, version }, usuarioId);
            await trans.CommitAsync(); return nuevaId;
        }
        catch { await trans.RollbackAsync(); throw; }
    }

    public async Task<bool> EnviarARevisionAsync(long catalogoId, long usuarioId, string? comentario)
    {
        await using var conn = _db.CreateConnection(); await conn.OpenAsync(); await using var trans = conn.BeginTransaction();
        try
        {
            CatalogLibrarySchemaState catalogSchema = await CatalogWorkflowSchema.InspectAsync(conn, trans);
            CatalogWorkflowSchema.EnsureGovernedWorkflowAvailable(catalogSchema);
            string estado;
            await using (var read = conn.CreateCommand())
            {
                read.Transaction = trans;
                read.CommandText = "SELECT CAT_ESTADO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id FOR UPDATE";
                read.Parameters.Add(new OracleParameter("id", catalogoId));
                await using var reader = await read.ExecuteReaderAsync();
                if (!await reader.ReadAsync())
                {
                    await reader.DisposeAsync();
                    await trans.RollbackAsync();
                    return false;
                }
                estado = reader.GetString(0);
            }
            if (estado == "IN_REVIEW")
            {
                await trans.CommitAsync();
                return true;
            }
            if (estado != "DRAFT") throw new InvalidOperationException("Solo se pueden enviar a revisión borradores de catálogo.");

            await using (var count = conn.CreateCommand())
            {
                count.Transaction = trans; count.CommandText = "SELECT COUNT(*) FROM RL_MR_ELEMENTOS_CATALOGO WHERE ELE_CATALOGO_ID=:id AND ELE_ACTIVO=1";
                count.Parameters.Add(new OracleParameter("id", catalogoId));
                if (Convert.ToInt32(await count.ExecuteScalarAsync()) == 0)
                    throw new InvalidOperationException("No se puede enviar a revisión un catálogo sin opciones activas.");
            }
            await using var update = conn.CreateCommand(); update.Transaction = trans;
            update.CommandText = "UPDATE RL_MR_CATALOGOS SET CAT_ESTADO='IN_REVIEW' WHERE CAT_ID=:id AND CAT_ESTADO='DRAFT'";
            update.Parameters.Add(new OracleParameter("id", catalogoId));
            bool updated = await update.ExecuteNonQueryAsync() == 1;
            if (!updated)
            {
                await trans.RollbackAsync();
                return false;
            }
            await AuditarAsync(conn, trans, catalogoId, "CATALOG_SUBMITTED_FOR_REVIEW", new { estado = "DRAFT" }, new { estado = "IN_REVIEW", comentario = comentario?.Trim() }, usuarioId);
            await trans.CommitAsync();
            return true;
        }
        catch { await trans.RollbackAsync(); throw; }
    }

    public async Task<bool> DevolverABorradorAsync(long catalogoId, long usuarioId, string? comentario, int? expectedVersion, string? expectedRevisionToken)
    {
        string motivo = comentario?.Trim() ?? string.Empty;
        if (motivo.Length == 0 || motivo.Length > 500)
            throw new ArgumentException("La devolución requiere un motivo de hasta 500 caracteres.", nameof(comentario));

        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var trans = conn.BeginTransaction();
        try
        {
            await CatalogWorkflowSchema.LockCatalogIdentityWritesAsync(conn, trans);
            CatalogLibrarySchemaState schema = await CatalogWorkflowSchema.InspectAsync(conn, trans);
            CatalogWorkflowSchema.EnsureGovernedWorkflowAvailable(schema);
            string codigo, nombre, estado;
            bool activo;
            int version;
            string? hash, rolSemantico;
            await using (var read = conn.CreateCommand())
            {
                read.Transaction = trans;
                read.CommandText = "SELECT CAT_CODIGO,CAT_NOMBRE,CAT_ESTADO,CAT_ACTIVO,CAT_VERSION,CAT_HASH,CAT_ROL_SEMANTICO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id FOR UPDATE";
                read.Parameters.Add(new OracleParameter("id", catalogoId));
                await using var reader = await read.ExecuteReaderAsync();
                if (!await reader.ReadAsync()) throw new KeyNotFoundException("No se encontró el catálogo.");
                codigo = reader.GetString(0); nombre = reader.GetString(1); estado = reader.GetString(2);
                activo = Convert.ToInt32(reader[3], CultureInfo.InvariantCulture) == 1;
                version = Convert.ToInt32(reader[4], CultureInfo.InvariantCulture);
                hash = reader.IsDBNull(5) ? null : reader.GetString(5);
                rolSemantico = reader.IsDBNull(6) ? null : reader.GetString(6);
            }
            if (estado != "IN_REVIEW" || activo)
                throw new InvalidOperationException("Solo un catálogo no publicado en revisión puede regresar a borrador.");
            await CatalogWorkflowSchema.EnsureCatalogIdentityConsistencyAsync(conn, trans, codigo, schema);
            IReadOnlyList<ElementoCatalogoMatricesDto> elementos = await ElementosEnTransaccionAsync(conn, trans, catalogoId);
            ValidarPrecondicionCatalogo(codigo, nombre, activo, version, estado, hash, rolSemantico, elementos, expectedVersion, expectedRevisionToken);

            // A review candidate must not already have a published revision or durable pin.
            await using (var refs = conn.CreateCommand())
            {
                refs.Transaction = trans;
                refs.BindByName = true;
                refs.CommandText = @"SELECT
                    (SELECT COUNT(*) FROM RL_MR_CATALOGOS_REVISIONES WHERE CREV_CATALOGO_ID=:id)
                    + (SELECT COUNT(*) FROM RL_MR_CALC_PUBLICACION_DEPS WHERE RCD_TIPO='CATALOG' AND RCD_VERSION_ID=:id)
                    FROM DUAL";
                refs.Parameters.Add(new OracleParameter("id", catalogoId));
                if (Convert.ToInt32(await refs.ExecuteScalarAsync(), CultureInfo.InvariantCulture) != 0)
                    throw new InvalidOperationException("El catálogo tiene una revisión publicada o dependencia durable; no puede regresar a borrador.");
            }

            await using var update = conn.CreateCommand();
            update.Transaction = trans;
            update.CommandText = "UPDATE RL_MR_CATALOGOS SET CAT_ESTADO='DRAFT' WHERE CAT_ID=:id AND CAT_ESTADO='IN_REVIEW' AND CAT_ACTIVO=0";
            update.Parameters.Add(new OracleParameter("id", catalogoId));
            if (await update.ExecuteNonQueryAsync() != 1)
                throw new InvalidOperationException("El estado del catálogo cambió; recargue la biblioteca.");
            await AuditarAsync(conn, trans, catalogoId, "CATALOG_RETURNED_TO_DRAFT",
                new { id = catalogoId, codigo, version, estado, activo },
                new { id = catalogoId, codigo, version, estado = "DRAFT", activo = false, comentario = motivo }, usuarioId);
            await trans.CommitAsync();
            return true;
        }
        catch { await trans.RollbackAsync(); throw; }
    }

    public async Task<bool> AprobarCatalogoAsync(long catalogoId, long usuarioId, string? comentario)
    {
        await using var conn = _db.CreateConnection(); await conn.OpenAsync(); await using var trans = conn.BeginTransaction();
        try
        {
            await CatalogWorkflowSchema.LockCatalogIdentityWritesAsync(conn, trans);
            CatalogLibrarySchemaState catalogSchema = await CatalogWorkflowSchema.InspectAsync(conn, trans);
            CatalogWorkflowSchema.EnsureGovernedWorkflowAvailable(catalogSchema);
            string codigo; string estado; int version;
            await using (var read = conn.CreateCommand())
            {
                read.Transaction = trans; read.CommandText = "SELECT CAT_CODIGO,CAT_ESTADO,CAT_VERSION FROM RL_MR_CATALOGOS WHERE CAT_ID=:id FOR UPDATE";
                read.Parameters.Add(new OracleParameter("id", catalogoId)); await using var reader = await read.ExecuteReaderAsync();
                if (!await reader.ReadAsync())
                {
                    await reader.DisposeAsync();
                    await trans.RollbackAsync();
                    return false;
                }
                codigo = reader.GetString(0); estado = reader.GetString(1); version = Convert.ToInt32(reader[2], System.Globalization.CultureInfo.InvariantCulture);
            }
            if (estado != "IN_REVIEW") throw new InvalidOperationException("La aprobación requiere un catálogo en revisión.");
            await CatalogWorkflowSchema.EnsureCatalogIdentityConsistencyAsync(conn, trans, codigo, catalogSchema);
            var canonicalRows = new List<(long Id, string Code, bool Active, string State, int Version)>();
            await using (var identity = conn.CreateCommand())
            {
                identity.Transaction = trans;
                identity.CommandText = @"SELECT CAT_ID,CAT_CODIGO,CAT_ACTIVO,CAT_ESTADO,CAT_VERSION FROM RL_MR_CATALOGOS
                    WHERE UPPER(TRIM(CAT_CODIGO))=UPPER(TRIM(:codigo)) ORDER BY CAT_ID FOR UPDATE";
                identity.Parameters.Add(new OracleParameter("codigo", codigo));
                await using var reader = await identity.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                    canonicalRows.Add((Convert.ToInt64(reader[0], System.Globalization.CultureInfo.InvariantCulture),
                        reader.GetString(1), Convert.ToInt32(reader[2], System.Globalization.CultureInfo.InvariantCulture) == 1,
                        reader.GetString(3), Convert.ToInt32(reader[4], System.Globalization.CultureInfo.InvariantCulture)));
            }
            var priorRows = canonicalRows.Where(row => row.Id != catalogoId).ToArray();
            var incompatiblePriorRows = priorRows.Where(row => row.State is not ("APPROVED" or "LEGACY_REVIEW" or "RETIRED")).ToArray();
            var eligiblePriorRows = priorRows.Where(row => row.State is "APPROVED" or "LEGACY_REVIEW").ToArray();
            var activeCanonicalRows = eligiblePriorRows.Where(row => row.Active).ToArray();
            if (incompatiblePriorRows.Length > 0
                || activeCanonicalRows.Length > 1
                || eligiblePriorRows.Length > 1
                || priorRows.Any(row => !string.Equals(row.Code, codigo, StringComparison.Ordinal)))
                throw new InvalidOperationException($"La identidad canónica de {codigo} tiene una colisión histórica o física incompatible; la aprobación se canceló sin reactivar ni renombrar identidades.");
            long? supersedesCatalogId = eligiblePriorRows
                .Select(row => (long?)row.Id)
                .SingleOrDefault();
            int count;
            await using (var countCmd = conn.CreateCommand())
            {
                countCmd.Transaction = trans; countCmd.CommandText = "SELECT COUNT(*) FROM RL_MR_ELEMENTOS_CATALOGO WHERE ELE_CATALOGO_ID=:id AND ELE_ACTIVO=1";
                countCmd.Parameters.Add(new OracleParameter("id", catalogoId)); count = Convert.ToInt32(await countCmd.ExecuteScalarAsync());
            }
            if (count == 0) throw new InvalidOperationException("No se puede aprobar un catálogo sin opciones activas.");

            // Retire the prior eligible version without changing its snapshot content.
            await using (var retire = conn.CreateCommand())
            {
                retire.Transaction = trans; retire.CommandText = "UPDATE RL_MR_CATALOGOS SET CAT_ESTADO='RETIRED',CAT_ACTIVO=0 WHERE CAT_ID=:id AND CAT_ESTADO IN ('APPROVED','LEGACY_REVIEW')";
                retire.Parameters.Add(new OracleParameter("id", (object?)supersedesCatalogId ?? DBNull.Value));
                await retire.ExecuteNonQueryAsync();
            }
            var snapshotElements = new JsonArray();
            string? catalogName = null;
            await using (var snapshot = conn.CreateCommand())
            {
                snapshot.Transaction = trans; snapshot.CommandText = @"SELECT c.CAT_NOMBRE,e.ELE_CODIGO,e.ELE_VALOR,e.ELE_ORDEN
                    FROM RL_MR_CATALOGOS c JOIN RL_MR_ELEMENTOS_CATALOGO e ON e.ELE_CATALOGO_ID=c.CAT_ID
                    WHERE c.CAT_ID=:id AND e.ELE_ACTIVO=1 ORDER BY e.ELE_ORDEN,e.ELE_CODIGO";
                snapshot.Parameters.Add(new OracleParameter("id", catalogoId)); await using var reader = await snapshot.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    catalogName = reader.GetString(0);
                    snapshotElements.Add(new JsonObject
                    {
                        ["codigo"] = reader.GetString(1),
                        ["valor"] = reader.GetString(2),
                        ["orden"] = reader.GetInt32(3),
                        ["activo"] = true
                    });
                }
                if (snapshotElements.Count == 0)
                    throw new InvalidOperationException("El catálogo no conserva opciones activas para publicar.");
            }
            var publishedSnapshot = new JsonObject
            {
                ["codigo"] = codigo,
                ["nombre"] = catalogName ?? throw new InvalidOperationException("No se pudo resolver el nombre del catálogo aprobado."),
                ["elementos"] = snapshotElements
            };
            _ = CatalogoSnapshotBiblioteca.Leer("{\"catalogos\":[" + publishedSnapshot.ToJsonString() + "]}");
            string snapshotJson = publishedSnapshot.ToJsonString();
            string hash = CatalogoSnapshotBiblioteca.CalcularHash(publishedSnapshot);
            await using (var approve = conn.CreateCommand())
            {
                approve.Transaction = trans; approve.CommandText = @"UPDATE RL_MR_CATALOGOS SET CAT_ESTADO='APPROVED',CAT_ACTIVO=1,CAT_HASH=:hash,CAT_APROBADOR_ID=:usuario,CAT_FECHA_APROBACION=SYSTIMESTAMP,CAT_COMENTARIO_APROBACION=:comentario WHERE CAT_ID=:id AND CAT_ESTADO='IN_REVIEW' AND CAT_ACTIVO=0";
                approve.Parameters.Add(new OracleParameter("hash", hash)); approve.Parameters.Add(new OracleParameter("usuario", usuarioId));
                approve.Parameters.Add(new OracleParameter("comentario", (object?)comentario?.Trim() ?? DBNull.Value)); approve.Parameters.Add(new OracleParameter("id", catalogoId));
                bool updated = await approve.ExecuteNonQueryAsync() == 1;
                if (!updated)
                {
                    await trans.RollbackAsync();
                    return false;
                }
                await using (var revision = conn.CreateCommand())
                {
                    revision.Transaction = trans;
                    revision.CommandText = @"INSERT INTO RL_MR_CATALOGOS_REVISIONES
                        (CREV_ID,CREV_CATALOGO_ID,CREV_VERSION,CREV_HASH,CREV_SNAPSHOT_JSON,CREV_USR_ID)
                        VALUES (SEQ_RL_MR_CAT_REVISIONES.NEXTVAL,:catalogo,:version,:hash,:snapshot,:usuario)";
                    revision.Parameters.Add(new OracleParameter("catalogo", catalogoId));
                    revision.Parameters.Add(new OracleParameter("version", version));
                    revision.Parameters.Add(new OracleParameter("hash", hash));
                    revision.Parameters.Add(new OracleParameter("snapshot", OracleDbType.Clob) { Value = snapshotJson });
                    revision.Parameters.Add(new OracleParameter("usuario", usuarioId));
                    await revision.ExecuteNonQueryAsync();
                }
                await AuditarAsync(conn, trans, catalogoId, "CATALOG_APPROVED", new { estado, activo = false }, new { estado = "APPROVED", activo = true, codigo, version, hash, supersedesCatalogId }, usuarioId);
                await trans.CommitAsync(); return true;
            }
        }
        catch { await trans.RollbackAsync(); throw; }
    }

    public async Task<bool> ActualizarCatalogoMatricesAsync(long id, string nombre, bool activo, string? rolSemantico, long usuarioId)
    {
        if (activo) return false;
        await using var conn = _db.CreateConnection(); await conn.OpenAsync(); await using var trans = conn.BeginTransaction();
        try
        {
            CatalogLibrarySchemaState catalogSchema = await CatalogWorkflowSchema.InspectAsync(conn, trans);
            CatalogWorkflowSchema.EnsureGovernedWorkflowAvailable(catalogSchema);
            string oldName; string? oldRole;
            await using (var read = conn.CreateCommand())
            {
                read.Transaction = trans; read.CommandText = "SELECT CAT_NOMBRE,CAT_ROL_SEMANTICO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id AND CAT_ESTADO='DRAFT' AND CAT_ACTIVO=0 FOR UPDATE";
                read.Parameters.Add(new OracleParameter("id", id)); await using var reader = await read.ExecuteReaderAsync();
                if (!await reader.ReadAsync()) { await trans.RollbackAsync(); return false; }
                oldName = reader.GetString(0); oldRole = reader.IsDBNull(1) ? null : reader.GetString(1);
            }
            await using var cmd = conn.CreateCommand(); cmd.Transaction = trans;
            cmd.CommandText = "UPDATE RL_MR_CATALOGOS SET CAT_NOMBRE=:nombre,CAT_ROL_SEMANTICO=:rol WHERE CAT_ID=:id AND CAT_ESTADO='DRAFT' AND CAT_ACTIVO=0";
            cmd.Parameters.Add(new OracleParameter("nombre", nombre.Trim())); cmd.Parameters.Add(new OracleParameter("rol", (object?)rolSemantico?.Trim() ?? DBNull.Value)); cmd.Parameters.Add(new OracleParameter("id", id));
            bool updated = await cmd.ExecuteNonQueryAsync() == 1;
            if (updated) await AuditarAsync(conn, trans, id, "CATALOG_DRAFT_UPDATED", new { nombre = oldName, rolSemantico = oldRole }, new { nombre = nombre.Trim(), rolSemantico = rolSemantico?.Trim() }, usuarioId);
            await trans.CommitAsync(); return updated;
        }
        catch { await trans.RollbackAsync(); throw; }
    }

    public async Task<long> CrearElementoCatalogoMatricesAsync(long catalogoId, string codigo, string valor, int orden, long usuarioId)
    {
        await using var conn = _db.CreateConnection(); await conn.OpenAsync(); await using var trans = conn.BeginTransaction();
        try
        {
            CatalogLibrarySchemaState catalogSchema = await CatalogWorkflowSchema.InspectAsync(conn, trans);
            CatalogWorkflowSchema.EnsureGovernedWorkflowAvailable(catalogSchema);
            await using (var state = conn.CreateCommand())
            {
                state.Transaction = trans; state.CommandText = "SELECT CAT_ID FROM RL_MR_CATALOGOS WHERE CAT_ID=:cat AND CAT_ESTADO='DRAFT' AND CAT_ACTIVO=0 FOR UPDATE";
                state.Parameters.Add(new OracleParameter("cat", catalogoId));
                object? draftId = await state.ExecuteScalarAsync();
                if (draftId is null || draftId == DBNull.Value) throw new InvalidOperationException("Solo se pueden editar elementos de un borrador de catálogo.");
            }
            long? existingId = null; string? existingValue = null; int existingOrder = 0;
            await using (var existing = conn.CreateCommand())
            {
                existing.Transaction = trans; existing.CommandText = "SELECT ELE_ID,ELE_VALOR,ELE_ORDEN FROM RL_MR_ELEMENTOS_CATALOGO WHERE ELE_CATALOGO_ID=:cat AND ELE_CODIGO=:codigo";
                existing.Parameters.Add(new OracleParameter("cat", catalogoId)); existing.Parameters.Add(new OracleParameter("codigo", codigo.Trim().ToUpperInvariant()));
                await using var reader = await existing.ExecuteReaderAsync();
                if (await reader.ReadAsync())
                {
                    existingId = Convert.ToInt64(reader[0], System.Globalization.CultureInfo.InvariantCulture);
                    existingValue = reader.GetString(1);
                    existingOrder = Convert.ToInt32(reader[2], System.Globalization.CultureInfo.InvariantCulture);
                }
            }
            if (existingId.HasValue)
            {
                bool same = string.Equals(existingValue, valor.Trim(), StringComparison.Ordinal) && existingOrder == orden;
                if (!same) throw new InvalidOperationException("El código de elemento ya existe con otro contenido.");
                await trans.CommitAsync();
                return existingId.Value;
            }
            await using var cmd = conn.CreateCommand(); cmd.Transaction = trans;
            cmd.CommandText = "INSERT INTO RL_MR_ELEMENTOS_CATALOGO (ELE_ID,ELE_CATALOGO_ID,ELE_CODIGO,ELE_VALOR,ELE_ORDEN,ELE_ACTIVO) VALUES (SEQ_RL_MR_ELEMENTOS.NEXTVAL,:cat,:codigo,:valor,:orden,1) RETURNING ELE_ID INTO :id";
            cmd.Parameters.Add(new OracleParameter("cat", catalogoId)); cmd.Parameters.Add(new OracleParameter("codigo", codigo.Trim().ToUpperInvariant())); cmd.Parameters.Add(new OracleParameter("valor", valor.Trim())); cmd.Parameters.Add(new OracleParameter("orden", orden)); var id = new OracleParameter("id", OracleDbType.Int64) { Direction = System.Data.ParameterDirection.Output }; cmd.Parameters.Add(id);
            await cmd.ExecuteNonQueryAsync(); long newId = Convert.ToInt64(id.Value.ToString(), System.Globalization.CultureInfo.InvariantCulture);
            await AuditarAsync(conn, trans, catalogoId, "CATALOG_ELEMENT_CREATED", null, new { id = newId, codigo = codigo.Trim().ToUpperInvariant(), valor = valor.Trim(), orden }, usuarioId);
            await trans.CommitAsync(); return newId;
        }
        catch { await trans.RollbackAsync(); throw; }
    }

    public async Task<bool> ActualizarElementoCatalogoMatricesAsync(long id, string valor, int orden, bool activo, long usuarioId)
    {
        await using var conn = _db.CreateConnection(); await conn.OpenAsync(); await using var trans = conn.BeginTransaction();
        try
        {
            CatalogLibrarySchemaState catalogSchema = await CatalogWorkflowSchema.InspectAsync(conn, trans);
            CatalogWorkflowSchema.EnsureGovernedWorkflowAvailable(catalogSchema);
            long catalogId; string oldValue; int oldOrder; bool oldActive;
            await using (var read = conn.CreateCommand())
            {
                read.Transaction = trans; read.CommandText = @"SELECT e.ELE_CATALOGO_ID,e.ELE_VALOR,e.ELE_ORDEN,e.ELE_ACTIVO FROM RL_MR_ELEMENTOS_CATALOGO e JOIN RL_MR_CATALOGOS c ON c.CAT_ID=e.ELE_CATALOGO_ID WHERE e.ELE_ID=:id AND c.CAT_ESTADO='DRAFT' AND c.CAT_ACTIVO=0 FOR UPDATE";
                read.Parameters.Add(new OracleParameter("id", id)); await using var reader = await read.ExecuteReaderAsync();
                if (!await reader.ReadAsync()) { await trans.RollbackAsync(); return false; }
                catalogId = Convert.ToInt64(reader[0], System.Globalization.CultureInfo.InvariantCulture); oldValue = reader.GetString(1); oldOrder = Convert.ToInt32(reader[2], System.Globalization.CultureInfo.InvariantCulture); oldActive = Convert.ToInt32(reader[3], System.Globalization.CultureInfo.InvariantCulture) == 1;
            }
            await using var cmd = conn.CreateCommand(); cmd.Transaction = trans;
            cmd.CommandText = "UPDATE RL_MR_ELEMENTOS_CATALOGO SET ELE_VALOR=:valor,ELE_ORDEN=:orden,ELE_ACTIVO=:activo WHERE ELE_ID=:id";
            cmd.Parameters.Add(new OracleParameter("valor", valor.Trim())); cmd.Parameters.Add(new OracleParameter("orden", orden)); cmd.Parameters.Add(new OracleParameter("activo", activo ? 1 : 0)); cmd.Parameters.Add(new OracleParameter("id", id));
            bool updated = await cmd.ExecuteNonQueryAsync() == 1;
            if (updated) await AuditarAsync(conn, trans, catalogId, "CATALOG_ELEMENT_UPDATED", new { id, valor = oldValue, orden = oldOrder, activo = oldActive }, new { id, valor = valor.Trim(), orden, activo }, usuarioId);
            await trans.CommitAsync(); return updated;
        }
        catch { await trans.RollbackAsync(); throw; }
    }

    public async Task<bool> ReordenarElementosCatalogoMatricesAsync(long catalogoId, ReordenarElementosCatalogoMatricesDto dto, long usuarioId)
    {
        await using var conn = _db.CreateConnection(); await conn.OpenAsync(); await using var trans = conn.BeginTransaction();
        try
        {
            CatalogLibrarySchemaState catalogSchema = await CatalogWorkflowSchema.InspectAsync(conn, trans);
            CatalogWorkflowSchema.EnsureGovernedWorkflowAvailable(catalogSchema);
            var rows = new Dictionary<long, (long CatalogId, int Order, string Value, bool Active)>();
            await using (var read = conn.CreateCommand())
            {
                read.Transaction = trans;
                read.CommandText = @"SELECT e.ELE_ID,e.ELE_CATALOGO_ID,e.ELE_ORDEN,e.ELE_VALOR,e.ELE_ACTIVO
                    FROM RL_MR_ELEMENTOS_CATALOGO e
                    JOIN RL_MR_CATALOGOS c ON c.CAT_ID=e.ELE_CATALOGO_ID
                   WHERE c.CAT_ID=:catalogId AND c.CAT_ESTADO='DRAFT' AND c.CAT_ACTIVO=0
                     AND e.ELE_ID IN (:elementoId,:vecinoId)
                   ORDER BY e.ELE_ID FOR UPDATE";
                read.Parameters.Add(new OracleParameter("catalogId", catalogoId));
                read.Parameters.Add(new OracleParameter("elementoId", dto.ElementoId));
                read.Parameters.Add(new OracleParameter("vecinoId", dto.VecinoId));
                await using var reader = await read.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    long id = Convert.ToInt64(reader[0], System.Globalization.CultureInfo.InvariantCulture);
                    rows[id] = (Convert.ToInt64(reader[1], System.Globalization.CultureInfo.InvariantCulture), Convert.ToInt32(reader[2], System.Globalization.CultureInfo.InvariantCulture), reader.GetString(3), Convert.ToInt32(reader[4], System.Globalization.CultureInfo.InvariantCulture) == 1);
                }
            }
            if (rows.Count != 2 || !rows.TryGetValue(dto.ElementoId, out var elemento) || !rows.TryGetValue(dto.VecinoId, out var vecino)
                || elemento.CatalogId != catalogoId || vecino.CatalogId != catalogoId
                || elemento.Order != dto.ElementoOrdenEsperado || vecino.Order != dto.VecinoOrdenEsperado)
            {
                await trans.RollbackAsync();
                return false;
            }
            await using (var update = conn.CreateCommand())
            {
                update.Transaction = trans;
                update.CommandText = @"UPDATE RL_MR_ELEMENTOS_CATALOGO
                    SET ELE_ORDEN=CASE WHEN ELE_ID=:elementoId THEN :vecinoOrden ELSE :elementoOrden END
                  WHERE ELE_ID IN (:elementoIdUpdate,:vecinoIdUpdate) AND ELE_CATALOGO_ID=:catalogId";
                update.Parameters.Add(new OracleParameter("elementoId", dto.ElementoId));
                update.Parameters.Add(new OracleParameter("vecinoOrden", vecino.Order));
                update.Parameters.Add(new OracleParameter("elementoOrden", elemento.Order));
                update.Parameters.Add(new OracleParameter("elementoIdUpdate", dto.ElementoId));
                update.Parameters.Add(new OracleParameter("vecinoIdUpdate", dto.VecinoId));
                update.Parameters.Add(new OracleParameter("catalogId", catalogoId));
                if (await update.ExecuteNonQueryAsync() != 2) { await trans.RollbackAsync(); return false; }
            }
            await AuditarAsync(conn, trans, catalogoId, "CATALOG_ELEMENTS_REORDERED",
                new { elementoId = dto.ElementoId, vecinoId = dto.VecinoId, elementoOrden = elemento.Order, vecinoOrden = vecino.Order },
                new { elementoId = dto.ElementoId, vecinoId = dto.VecinoId, elementoOrden = vecino.Order, vecinoOrden = elemento.Order }, usuarioId);
            await trans.CommitAsync(); return true;
        }
        catch { await trans.RollbackAsync(); throw; }
    }

    public async Task<CatalogoMatricesDto> GuardarCambiosCatalogoMatricesAsync(long catalogoId, GuardarCambiosCatalogoMatricesDto dto, long usuarioId)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var trans = conn.BeginTransaction();
        try
        {
            await CatalogWorkflowSchema.LockCatalogIdentityWritesAsync(conn, trans);
            CatalogLibrarySchemaState catalogSchema = await CatalogWorkflowSchema.InspectAsync(conn, trans);
            CatalogWorkflowSchema.EnsureGovernedWorkflowAvailable(catalogSchema);

            string codigo, nombreActual, estado;
            bool activo;
            int version;
            string? hashActual, rolActual;
            await using (var read = conn.CreateCommand())
            {
                read.Transaction = trans;
                read.CommandText = "SELECT CAT_CODIGO,CAT_NOMBRE,CAT_ESTADO,CAT_ACTIVO,CAT_VERSION,CAT_HASH,CAT_ROL_SEMANTICO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id FOR UPDATE";
                read.Parameters.Add(new OracleParameter("id", catalogoId));
                await using var reader = await read.ExecuteReaderAsync();
                if (!await reader.ReadAsync())
                    throw new KeyNotFoundException("No se encontró el catálogo solicitado.");
                codigo = reader.GetString(0);
                nombreActual = reader.GetString(1);
                estado = reader.GetString(2);
                activo = Convert.ToInt32(reader[3], System.Globalization.CultureInfo.InvariantCulture) == 1;
                version = Convert.ToInt32(reader[4], System.Globalization.CultureInfo.InvariantCulture);
                hashActual = reader.IsDBNull(5) ? null : reader.GetString(5);
                rolActual = reader.IsDBNull(6) ? null : reader.GetString(6);
            }

            bool esBorrador = estado.Equals("DRAFT", StringComparison.OrdinalIgnoreCase) && !activo;
            bool esVigenteEditable = activo && (estado.Equals("APPROVED", StringComparison.OrdinalIgnoreCase)
                || estado.Equals("LEGACY_REVIEW", StringComparison.OrdinalIgnoreCase));
            if (!esBorrador && !esVigenteEditable)
                throw new InvalidOperationException($"El catálogo {codigo} en estado {estado} no admite edición directa.");

            IReadOnlyList<ElementoCatalogoMatricesDto> elementosAntes = await ElementosEnTransaccionAsync(conn, trans, catalogoId);
            ValidarPrecondicionCatalogo(codigo, nombreActual, activo, version, estado, hashActual, rolActual, elementosAntes, dto.VersionEsperada, dto.RevisionTokenEsperado);

            string? rolNuevo = string.IsNullOrWhiteSpace(dto.RolSemantico) ? null : dto.RolSemantico.Trim().ToUpperInvariant();
            string nombreNuevo = dto.Nombre.Trim();

            if (esVigenteEditable)
            {
                await ValidarSinPinsCalculoParaEdicionDirectaAsync(conn, trans, catalogoId, codigo);

                if (dto.Elementos.Any(e => e.Eliminar))
                    throw new InvalidOperationException(
                        $"No se permite eliminar físicamente elementos de un catálogo vigente ({codigo}); desactive el elemento o cree una nueva versión explícita.");

                bool cambioRolCritico = !string.Equals(rolActual?.Trim(), rolNuevo?.Trim(), StringComparison.OrdinalIgnoreCase)
                    && (string.Equals(rolActual?.Trim(), "CALCULO", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(rolNuevo?.Trim(), "CALCULO", StringComparison.OrdinalIgnoreCase));
                if (cambioRolCritico)
                    await ValidarSinDependenciasActivasParaRetiroAsync(conn, trans, catalogoId, codigo);

                int activosRestantes = dto.Elementos.Count(e => !e.Eliminar && e.Activo);
                if (activosRestantes == 0)
                    throw new InvalidOperationException($"El catálogo vigente {codigo} debe conservar al menos un elemento activo.");
            }

            // 1. Actualizar metadatos de cabecera conservando CAT_ID y CAT_VERSION
            await using (var updateHeader = conn.CreateCommand())
            {
                updateHeader.Transaction = trans;
                updateHeader.CommandText = "UPDATE RL_MR_CATALOGOS SET CAT_NOMBRE=:nombre,CAT_ROL_SEMANTICO=:rol WHERE CAT_ID=:id";
                updateHeader.Parameters.Add(new OracleParameter("nombre", nombreNuevo));
                updateHeader.Parameters.Add(new OracleParameter("rol", (object?)rolNuevo ?? DBNull.Value));
                updateHeader.Parameters.Add(new OracleParameter("id", catalogoId));
                if (await updateHeader.ExecuteNonQueryAsync() != 1)
                    throw new InvalidOperationException("No se pudo actualizar la cabecera del catálogo.");
            }

            var existentesPorId = elementosAntes.ToDictionary(e => e.Id);

            // 2. Eliminaciones físicas (solo permitidas en DRAFT)
            foreach (ElementoCatalogoCambioDto item in dto.Elementos.Where(e => e.Eliminar))
            {
                if (!item.Id.HasValue || !existentesPorId.ContainsKey(item.Id.Value))
                    throw new InvalidOperationException($"El elemento {item.Id} no pertenece al catálogo {codigo}.");
                await using var delCmd = conn.CreateCommand();
                delCmd.Transaction = trans;
                delCmd.CommandText = "DELETE FROM RL_MR_ELEMENTOS_CATALOGO WHERE ELE_ID=:eleId AND ELE_CATALOGO_ID=:catId";
                delCmd.Parameters.Add(new OracleParameter("eleId", item.Id.Value));
                delCmd.Parameters.Add(new OracleParameter("catId", catalogoId));
                if (await delCmd.ExecuteNonQueryAsync() != 1)
                    throw new InvalidOperationException($"No se pudo eliminar el elemento {item.Id} del borrador.");
            }

            // 3. Actualizaciones de elementos existentes
            foreach (ElementoCatalogoCambioDto item in dto.Elementos.Where(e => !e.Eliminar && e.Id.HasValue && e.Id.Value > 0))
            {
                if (!existentesPorId.TryGetValue(item.Id!.Value, out var existente))
                    throw new InvalidOperationException($"El elemento {item.Id} no pertenece al catálogo {codigo}.");
                if (esVigenteEditable && !string.Equals(existente.Codigo.Trim(), item.Codigo.Trim(), StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException($"No se puede modificar la clave estable '{existente.Codigo}' en un catálogo vigente.");
                await using var updCmd = conn.CreateCommand();
                updCmd.Transaction = trans;
                updCmd.CommandText = "UPDATE RL_MR_ELEMENTOS_CATALOGO SET ELE_VALOR=:valor,ELE_ORDEN=:orden,ELE_ACTIVO=:activo WHERE ELE_ID=:eleId AND ELE_CATALOGO_ID=:catId";
                updCmd.Parameters.Add(new OracleParameter("valor", item.Valor.Trim()));
                updCmd.Parameters.Add(new OracleParameter("orden", item.Orden));
                updCmd.Parameters.Add(new OracleParameter("activo", item.Activo ? 1 : 0));
                updCmd.Parameters.Add(new OracleParameter("eleId", item.Id.Value));
                updCmd.Parameters.Add(new OracleParameter("catId", catalogoId));
                if (await updCmd.ExecuteNonQueryAsync() != 1)
                    throw new InvalidOperationException($"No se pudo actualizar el elemento {item.Codigo}.");
            }

            // 4. Inserciones de nuevos elementos
            foreach (ElementoCatalogoCambioDto item in dto.Elementos.Where(e => !e.Eliminar && (!e.Id.HasValue || e.Id.Value <= 0)))
            {
                await using var insCmd = conn.CreateCommand();
                insCmd.Transaction = trans;
                insCmd.CommandText = "INSERT INTO RL_MR_ELEMENTOS_CATALOGO (ELE_ID,ELE_CATALOGO_ID,ELE_CODIGO,ELE_VALOR,ELE_ORDEN,ELE_ACTIVO) VALUES (SEQ_RL_MR_ELEMENTOS.NEXTVAL,:catId,:codigo,:valor,:orden,:activo)";
                insCmd.Parameters.Add(new OracleParameter("catId", catalogoId));
                insCmd.Parameters.Add(new OracleParameter("codigo", item.Codigo.Trim().ToUpperInvariant()));
                insCmd.Parameters.Add(new OracleParameter("valor", item.Valor.Trim()));
                insCmd.Parameters.Add(new OracleParameter("orden", item.Orden));
                insCmd.Parameters.Add(new OracleParameter("activo", item.Activo ? 1 : 0));
                await insCmd.ExecuteNonQueryAsync();
            }

            IReadOnlyList<ElementoCatalogoMatricesDto> elementosDespues = await ElementosEnTransaccionAsync(conn, trans, catalogoId);
            string? hashFinal = hashActual;
            int? nuevaRevisionInmutable = null;

            // 5. Para catálogos vigentes: registrar nueva revisión inmutable en RL_MR_CATALOGOS_REVISIONES sin sobrescribir históricos
            // y actualizar CAT_HASH conservando CAT_ID y CAT_VERSION intactos.
            if (esVigenteEditable)
            {
                var snapshotElements = new JsonArray();
                foreach (ElementoCatalogoMatricesDto el in elementosDespues.Where(e => e.Activo).OrderBy(e => e.Orden).ThenBy(e => e.Codigo, StringComparer.OrdinalIgnoreCase))
                {
                    snapshotElements.Add(new JsonObject
                    {
                        ["codigo"] = el.Codigo,
                        ["valor"] = el.Valor,
                        ["orden"] = el.Orden,
                        ["activo"] = true
                    });
                }
                if (snapshotElements.Count == 0)
                    throw new InvalidOperationException($"El catálogo vigente {codigo} debe conservar al menos un elemento activo.");

                var publishedSnapshot = new JsonObject
                {
                    ["codigo"] = codigo,
                    ["nombre"] = nombreNuevo,
                    ["elementos"] = snapshotElements
                };
                if (!string.IsNullOrWhiteSpace(rolNuevo))
                {
                    publishedSnapshot["metadatosOriginales"] = new JsonObject { ["rolSemantico"] = rolNuevo };
                }

                _ = CatalogoSnapshotBiblioteca.Leer("{\"catalogos\":[" + publishedSnapshot.ToJsonString() + "]}");
                string snapshotJson = publishedSnapshot.ToJsonString();
                hashFinal = CatalogoSnapshotBiblioteca.CalcularHash(publishedSnapshot);

                int nextCrevVersion;
                await using (var maxRev = conn.CreateCommand())
                {
                    maxRev.Transaction = trans;
                    maxRev.CommandText = "SELECT NVL(MAX(CREV_VERSION),0) + 1 FROM RL_MR_CATALOGOS_REVISIONES WHERE CREV_CATALOGO_ID=:id";
                    maxRev.Parameters.Add(new OracleParameter("id", catalogoId));
                    nextCrevVersion = Convert.ToInt32(await maxRev.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture);
                }
                if (nextCrevVersion < version) nextCrevVersion = version;
                nuevaRevisionInmutable = nextCrevVersion;

                await using (var insRev = conn.CreateCommand())
                {
                    insRev.Transaction = trans;
                    insRev.CommandText = @"INSERT INTO RL_MR_CATALOGOS_REVISIONES
                        (CREV_ID,CREV_CATALOGO_ID,CREV_VERSION,CREV_HASH,CREV_SNAPSHOT_JSON,CREV_USR_ID)
                        VALUES (SEQ_RL_MR_CAT_REVISIONES.NEXTVAL,:catalogo,:version,:hash,:snapshot,:usuario)";
                    insRev.Parameters.Add(new OracleParameter("catalogo", catalogoId));
                    insRev.Parameters.Add(new OracleParameter("version", nextCrevVersion));
                    insRev.Parameters.Add(new OracleParameter("hash", hashFinal));
                    insRev.Parameters.Add(new OracleParameter("snapshot", OracleDbType.Clob) { Value = snapshotJson });
                    insRev.Parameters.Add(new OracleParameter("usuario", usuarioId));
                    await insRev.ExecuteNonQueryAsync();
                }

                await using (var updHash = conn.CreateCommand())
                {
                    updHash.Transaction = trans;
                    updHash.CommandText = "UPDATE RL_MR_CATALOGOS SET CAT_HASH=:hash WHERE CAT_ID=:id";
                    updHash.Parameters.Add(new OracleParameter("hash", hashFinal));
                    updHash.Parameters.Add(new OracleParameter("id", catalogoId));
                    if (await updHash.ExecuteNonQueryAsync() != 1)
                        throw new InvalidOperationException("No se pudo actualizar el hash de integridad del catálogo.");
                }
            }

            await AuditarAsync(
                conn,
                trans,
                catalogoId,
                esVigenteEditable ? "CATALOG_APPROVED_DIRECT_UPDATED" : "CATALOG_BATCH_UPDATED",
                new { codigo, nombre = nombreActual, rolSemantico = rolActual, version, estado, activo, hash = hashActual, elementos = elementosAntes },
                new { codigo, nombre = nombreNuevo, rolSemantico = rolNuevo, version, estado, activo, hash = hashFinal, revisionInmutable = nuevaRevisionInmutable, elementos = elementosDespues },
                usuarioId);

            await trans.CommitAsync();

            string nuevoToken = CalcularRevisionToken(codigo, nombreNuevo, activo, version, estado, hashFinal, rolNuevo, elementosDespues);
            return new CatalogoMatricesDto(
                catalogoId,
                codigo,
                nombreNuevo,
                activo,
                elementosDespues,
                version,
                estado,
                hashFinal,
                rolNuevo,
                RevisionToken: nuevoToken);
        }
        catch
        {
            await trans.RollbackAsync();
            throw;
        }
    }

    private static async Task ValidarSinPinsCalculoParaEdicionDirectaAsync(
        OracleConnection conn, OracleTransaction trans, long catalogoId, string codigo)
    {
        bool tieneTablaPins;
        await using (var tbl = conn.CreateCommand())
        {
            tbl.Transaction = trans;
            tbl.CommandText = "SELECT COUNT(*) FROM USER_TABLES WHERE TABLE_NAME='RL_MR_CALC_PUBLICACION_DEPS'";
            tieneTablaPins = Convert.ToInt32(await tbl.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture) == 1;
        }
        if (!tieneTablaPins) return;

        await using var pins = conn.CreateCommand();
        pins.Transaction = trans;
        pins.BindByName = true;
        pins.CommandText = @"SELECT COUNT(*)
            FROM RL_MR_CALC_PUBLICACION_DEPS d
            LEFT JOIN RL_MR_CATALOGOS pinned ON pinned.CAT_ID=d.RCD_VERSION_ID
           WHERE d.RCD_TIPO='CATALOG'
             AND (d.RCD_VERSION_ID=:id
               OR (d.RCD_VERSION_ID IS NULL AND UPPER(TRIM(d.RCD_CODIGO))=UPPER(TRIM(:codigo)))
               OR (d.RCD_VERSION_ID IS NOT NULL AND pinned.CAT_ID IS NULL)
               OR (d.RCD_VERSION_ID IS NOT NULL AND d.RCD_CODIGO IS NOT NULL
                   AND UPPER(TRIM(d.RCD_CODIGO))<>UPPER(TRIM(pinned.CAT_CODIGO))))";
        pins.Parameters.Add(new OracleParameter("id", catalogoId));
        pins.Parameters.Add(new OracleParameter("codigo", codigo));
        if (Convert.ToInt32(await pins.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture) > 0)
            throw new InvalidOperationException(
                $"No se puede editar directamente el catálogo {codigo} porque está fijado en publicaciones de recursos de cálculo vigentes. " +
                "Cree explícitamente una nueva versión si requiere modificarlo sin alterar cálculos publicados.");
    }

    public Task<bool> RetirarCatalogoAsync(long catalogoId, long usuarioId, string? comentario) => CambiarEstadoCatalogoAsync(catalogoId, usuarioId, comentario, false);

    public Task<bool> DescartarBorradorCatalogoAsync(long catalogoId, long usuarioId, string? comentario) => CambiarEstadoCatalogoAsync(catalogoId, usuarioId, comentario, true);

    public Task<bool> EliminarBorradorCatalogoAsync(long catalogoId, long usuarioId, string? comentario) =>
        EliminarBorradorCatalogoConPrecondicionAsync(catalogoId, usuarioId, comentario, null, null);

    public async Task<bool> EliminarBorradorCatalogoConPrecondicionAsync(long catalogoId, long usuarioId, string? comentario, int? expectedVersion, string? expectedRevisionToken)
    {
        await using var conn = _db.CreateConnection(); await conn.OpenAsync(); await using var trans = conn.BeginTransaction();
        try
        {
            await CatalogWorkflowSchema.LockCatalogIdentityWritesAsync(conn, trans);
            CatalogLibrarySchemaState schema = await CatalogWorkflowSchema.InspectAsync(conn, trans);
            CatalogWorkflowSchema.EnsureGovernedWorkflowAvailable(schema);
            string codigo; string nombre; string estado; bool activo; int version; string? hash; string? rolSemantico;
            await using (var read = conn.CreateCommand())
            {
                read.Transaction = trans;
                read.CommandText = "SELECT CAT_CODIGO,CAT_NOMBRE,CAT_ESTADO,CAT_ACTIVO,CAT_VERSION,CAT_HASH,CAT_ROL_SEMANTICO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id FOR UPDATE";
                read.Parameters.Add(new OracleParameter("id", catalogoId));
                await using var reader = await read.ExecuteReaderAsync();
                if (!await reader.ReadAsync()) { await trans.RollbackAsync(); return false; }
                codigo = reader.GetString(0); nombre = reader.GetString(1); estado = reader.GetString(2);
                activo = Convert.ToInt32(reader[3], System.Globalization.CultureInfo.InvariantCulture) == 1;
                version = Convert.ToInt32(reader[4], System.Globalization.CultureInfo.InvariantCulture);
                hash = reader.IsDBNull(5) ? null : reader.GetString(5); rolSemantico = reader.IsDBNull(6) ? null : reader.GetString(6);
            }
            if (!estado.Equals("DRAFT", StringComparison.OrdinalIgnoreCase) || activo)
            { await trans.RollbackAsync(); return false; }

            IReadOnlyList<ElementoCatalogoMatricesDto> elementosSnapshot = await ElementosEnTransaccionAsync(conn, trans, catalogoId);
            ValidarPrecondicionCatalogo(codigo, nombre, activo, version, estado, hash, rolSemantico, elementosSnapshot, expectedVersion, expectedRevisionToken);

            await using (var refs = conn.CreateCommand())
            {
                refs.Transaction = trans;
                refs.CommandText = @"SELECT COUNT(*)
                    FROM RL_MR_CALC_PUBLICACION_DEPS d
                    LEFT JOIN RL_MR_CATALOGOS pinned ON pinned.CAT_ID=d.RCD_VERSION_ID
                   WHERE d.RCD_TIPO='CATALOG'
                     AND (d.RCD_VERSION_ID=:id
                       OR (d.RCD_VERSION_ID IS NULL AND UPPER(TRIM(d.RCD_CODIGO))=UPPER(TRIM(:codigo)))
                       OR (d.RCD_VERSION_ID IS NOT NULL AND pinned.CAT_ID IS NULL)
                       OR (d.RCD_VERSION_ID IS NOT NULL AND d.RCD_CODIGO IS NOT NULL
                           AND UPPER(TRIM(d.RCD_CODIGO))<>UPPER(TRIM(pinned.CAT_CODIGO))))";
                refs.Parameters.Add(new OracleParameter("id", catalogoId)); refs.Parameters.Add(new OracleParameter("codigo", codigo));
                if (Convert.ToInt32(await refs.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture) != 0)
                {
                    await trans.RollbackAsync();
                    return false;
                }
            }
            await using (var elements = conn.CreateCommand())
            {
                elements.Transaction = trans; elements.CommandText = "DELETE FROM RL_MR_ELEMENTOS_CATALOGO WHERE ELE_CATALOGO_ID=:id";
                elements.Parameters.Add(new OracleParameter("id", catalogoId)); await elements.ExecuteNonQueryAsync();
            }
            await using (var delete = conn.CreateCommand())
            {
                delete.Transaction = trans; delete.CommandText = "DELETE FROM RL_MR_CATALOGOS WHERE CAT_ID=:id AND CAT_ESTADO='DRAFT' AND CAT_ACTIVO=0";
                delete.Parameters.Add(new OracleParameter("id", catalogoId));
                if (await delete.ExecuteNonQueryAsync() != 1) { await trans.RollbackAsync(); return false; }
            }
            await AuditarAsync(conn, trans, catalogoId, "CATALOG_DRAFT_DELETED",
                new { evento = "DELETE_DRAFT", id = catalogoId, codigo, nombre, version, hash, estado, activo, elementos = elementosSnapshot },
                new { evento = "DELETE_DRAFT", id = catalogoId, codigo, version, comentario = comentario?.Trim() }, usuarioId);
            await trans.CommitAsync(); return true;
        }
        catch { await trans.RollbackAsync(); throw; }
    }

    public Task<bool> CambiarActivacionCatalogoAsync(long catalogoId, long usuarioId, bool activar, string? comentario) =>
        CambiarActivacionCatalogoConPrecondicionAsync(catalogoId, usuarioId, activar, comentario, null, null);

    public async Task<bool> CambiarActivacionCatalogoConPrecondicionAsync(long catalogoId, long usuarioId, bool activar, string? comentario, int? expectedVersion, string? expectedRevisionToken)
    {
        await using var conn = _db.CreateConnection(); await conn.OpenAsync(); await using var trans = conn.BeginTransaction();
        try
        {
            await CatalogWorkflowSchema.LockCatalogIdentityWritesAsync(conn, trans);
            CatalogLibrarySchemaState schema = await CatalogWorkflowSchema.InspectAsync(conn, trans);
            CatalogWorkflowSchema.EnsureGovernedWorkflowAvailable(schema);
            string codigo; string nombre; string estado; bool activo; int version; string? hash; string? rolSemantico;
            await using (var read = conn.CreateCommand())
            {
                read.Transaction = trans; read.CommandText = "SELECT CAT_CODIGO,CAT_NOMBRE,CAT_ESTADO,CAT_ACTIVO,CAT_VERSION,CAT_HASH,CAT_ROL_SEMANTICO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id FOR UPDATE";
                read.Parameters.Add(new OracleParameter("id", catalogoId)); await using var reader = await read.ExecuteReaderAsync();
                if (!await reader.ReadAsync()) { await trans.RollbackAsync(); return false; }
                codigo = reader.GetString(0); nombre = reader.GetString(1); estado = reader.GetString(2); activo = Convert.ToInt32(reader[3], System.Globalization.CultureInfo.InvariantCulture) == 1;
                version = Convert.ToInt32(reader[4], System.Globalization.CultureInfo.InvariantCulture); hash = reader.IsDBNull(5) ? null : reader.GetString(5); rolSemantico = reader.IsDBNull(6) ? null : reader.GetString(6);
            }
            if (estado == "RETIRED" && activar)
            {
                throw new InvalidOperationException("El catálogo retirado no se puede reactivar.");
            }
            if (estado is not ("APPROVED" or "LEGACY_REVIEW") || activo == activar)
            { await trans.RollbackAsync(); return false; }
            IReadOnlyList<ElementoCatalogoMatricesDto> elementosSnapshot = await ElementosEnTransaccionAsync(conn, trans, catalogoId);
            ValidarPrecondicionCatalogo(codigo, nombre, activo, version, estado, hash, rolSemantico, elementosSnapshot, expectedVersion, expectedRevisionToken);
            if (!activar) await ValidarSinDependenciasActivasParaRetiroAsync(conn, trans, catalogoId, codigo);
            if (activar)
            {
                await using var identity = conn.CreateCommand(); identity.Transaction = trans;
                identity.CommandText = "SELECT COUNT(*) FROM RL_MR_CATALOGOS WHERE UPPER(TRIM(CAT_CODIGO))=UPPER(TRIM(:codigo)) AND CAT_ACTIVO=1 AND CAT_ID<>:id";
                identity.Parameters.Add(new OracleParameter("codigo", codigo)); identity.Parameters.Add(new OracleParameter("id", catalogoId));
                if (Convert.ToInt32(await identity.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture) != 0)
                    throw new InvalidOperationException($"El catálogo {codigo} ya tiene otra revisión activa.");
            }
            await using (var update = conn.CreateCommand())
            {
                update.Transaction = trans; update.CommandText = "UPDATE RL_MR_CATALOGOS SET CAT_ACTIVO=:activo WHERE CAT_ID=:id AND CAT_ESTADO=:estado AND CAT_ACTIVO=:anterior";
                update.Parameters.Add(new OracleParameter("activo", activar ? 1 : 0)); update.Parameters.Add(new OracleParameter("id", catalogoId));
                update.Parameters.Add(new OracleParameter("estado", estado)); update.Parameters.Add(new OracleParameter("anterior", activo ? 1 : 0));
                if (await update.ExecuteNonQueryAsync() != 1) { await trans.RollbackAsync(); return false; }
            }
            await AuditarAsync(conn, trans, catalogoId, activar ? "CATALOG_ACTIVATED" : "CATALOG_DEACTIVATED",
                new { codigo, estado, activo, version, hash, elementos = elementosSnapshot }, new { codigo, estado, activo = activar, version, hash, comentario = comentario?.Trim() }, usuarioId);
            await trans.CommitAsync(); return true;
        }
        catch { await trans.RollbackAsync(); throw; }
    }

    private async Task<bool> CambiarEstadoCatalogoAsync(long catalogoId, long usuarioId, string? comentario, bool descartarBorrador)
    {
        await using var conn = _db.CreateConnection(); await conn.OpenAsync(); await using var trans = conn.BeginTransaction();
        try
        {
            await CatalogWorkflowSchema.LockCatalogIdentityWritesAsync(conn, trans);
            CatalogLibrarySchemaState catalogSchema = await CatalogWorkflowSchema.InspectAsync(conn, trans);
            CatalogWorkflowSchema.EnsureGovernedWorkflowAvailable(catalogSchema);

            string codigo; string estado; bool activo; int version;
            await using (var read = conn.CreateCommand())
            {
                read.Transaction = trans;
                read.CommandText = "SELECT CAT_CODIGO,CAT_ESTADO,CAT_ACTIVO,CAT_VERSION FROM RL_MR_CATALOGOS WHERE CAT_ID=:id FOR UPDATE";
                read.Parameters.Add(new OracleParameter("id", catalogoId));
                await using var reader = await read.ExecuteReaderAsync();
                if (!await reader.ReadAsync())
                {
                    await reader.DisposeAsync();
                    await trans.RollbackAsync();
                    return false;
                }
                codigo = reader.GetString(0);
                estado = reader.GetString(1);
                activo = Convert.ToInt32(reader[2], System.Globalization.CultureInfo.InvariantCulture) == 1;
                version = Convert.ToInt32(reader[3], System.Globalization.CultureInfo.InvariantCulture);
            }

            if (descartarBorrador && (!estado.Equals("DRAFT", StringComparison.OrdinalIgnoreCase) || activo))
            {
                await trans.RollbackAsync();
                return false;
            }

            if (!descartarBorrador && estado == "RETIRED" && !activo)
            {
                throw new InvalidOperationException("El catálogo ya está retirado y la operación no se puede repetir.");
            }

            if (!descartarBorrador && (activo || estado is "APPROVED" or "LEGACY_REVIEW"))
            {
                await ValidarSinDependenciasActivasParaRetiroAsync(conn, trans, catalogoId, codigo);
            }

            await using (var update = conn.CreateCommand())
            {
                update.Transaction = trans;
                update.CommandText = "UPDATE RL_MR_CATALOGOS SET CAT_ESTADO='RETIRED',CAT_ACTIVO=0 WHERE CAT_ID=:id AND CAT_ESTADO=:estado AND CAT_ACTIVO=:activo";
                update.Parameters.Add(new OracleParameter("id", catalogoId));
                update.Parameters.Add(new OracleParameter("estado", estado));
                update.Parameters.Add(new OracleParameter("activo", activo ? 1 : 0));
                if (await update.ExecuteNonQueryAsync() != 1)
                {
                    await trans.RollbackAsync();
                    return false;
                }
            }

            await AuditarAsync(conn, trans, catalogoId, descartarBorrador ? "DISCARD_DRAFT" : "CATALOG_RETIRED",
                new { codigo, estado, activo, version },
                new { codigo, estado = "RETIRED", activo = false, version, comentario = comentario?.Trim() },
                usuarioId);
            await trans.CommitAsync();
            return true;
        }
        catch { await trans.RollbackAsync(); throw; }
    }

    private static async Task ValidarSinDependenciasActivasParaRetiroAsync(
        OracleConnection conn, OracleTransaction trans, long catalogoId, string codigo)
    {
        bool tieneTablaPins;
        await using (var tbl = conn.CreateCommand())
        {
            tbl.Transaction = trans;
            tbl.CommandText = "SELECT COUNT(*) FROM USER_TABLES WHERE TABLE_NAME='RL_MR_CALC_PUBLICACION_DEPS'";
            tieneTablaPins = Convert.ToInt32(await tbl.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture) == 1;
        }
        if (tieneTablaPins)
        {
            await using var pins = conn.CreateCommand();
            pins.Transaction = trans;
            pins.BindByName = true;
            pins.CommandText = @"SELECT COUNT(*)
                FROM RL_MR_CALC_PUBLICACION_DEPS d
                LEFT JOIN RL_MR_CATALOGOS pinned ON pinned.CAT_ID=d.RCD_VERSION_ID
               WHERE d.RCD_TIPO='CATALOG'
                 AND (d.RCD_VERSION_ID=:id
                   OR (d.RCD_VERSION_ID IS NULL AND UPPER(TRIM(d.RCD_CODIGO))=UPPER(TRIM(:codigo)))
                   OR (d.RCD_VERSION_ID IS NOT NULL AND pinned.CAT_ID IS NULL)
                   OR (d.RCD_VERSION_ID IS NOT NULL AND d.RCD_CODIGO IS NOT NULL
                       AND UPPER(TRIM(d.RCD_CODIGO))<>UPPER(TRIM(pinned.CAT_CODIGO))))";
            pins.Parameters.Add(new OracleParameter("id", catalogoId));
            pins.Parameters.Add(new OracleParameter("codigo", codigo));
            if (Convert.ToInt32(await pins.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture) > 0)
                throw new InvalidOperationException(
                    $"No se puede retirar el catálogo {codigo} porque está fijado en publicaciones de recursos de cálculo.");
        }

        bool tieneTablaVersiones;
        await using (var vtbl = conn.CreateCommand())
        {
            vtbl.Transaction = trans;
            vtbl.CommandText = "SELECT COUNT(*) FROM USER_TABLES WHERE TABLE_NAME='RL_MR_VERSIONES_FORMULARIO'";
            tieneTablaVersiones = Convert.ToInt32(await vtbl.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture) == 1;
        }
        if (tieneTablaVersiones)
        {
            string codigoCanonico = CatalogWorkflowSchema.CanonicalCatalogCode(codigo);
            await using var forms = conn.CreateCommand();
            forms.Transaction = trans;
            forms.CommandText = "SELECT VER_ID, VER_JSON FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ESTADO='DRAFT' OR VER_VIGENTE=1";
            await using var reader = await forms.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                string json = reader.IsDBNull(1) ? string.Empty : reader.GetString(1);
                if (string.IsNullOrWhiteSpace(json)) continue;
                JsonNode? root;
                try { root = JsonNode.Parse(json); }
                catch
                {
                    throw new InvalidOperationException(
                        "No se pudo verificar de forma segura las dependencias de formularios antes de retirar el catálogo.");
                }
                if (DefinicionReferenciaCatalogoEnCampos(root, codigoCanonico))
                    throw new InvalidOperationException(
                        $"No se puede retirar el catálogo {codigo} porque está asociado a campos de un formulario vigente o en borrador.");
            }
        }
    }

    private static bool DefinicionReferenciaCatalogoEnCampos(JsonNode? root, string codigoCanonico)
    {
        if (root is not JsonObject obj) return false;
        JsonObject target = obj["definicionFormulario"] as JsonObject ?? obj;
        if (target["secciones"] is not JsonArray secciones) return false;
        foreach (JsonObject seccion in secciones.OfType<JsonObject>())
        {
            if (seccion["campos"] is not JsonArray campos) continue;
            foreach (JsonObject campo in campos.OfType<JsonObject>())
            {
                string? code = ReadJsonText(campo, "codigoCatalogo", "catalogoCodigo", "catalogo");
                if (!string.IsNullOrWhiteSpace(code)
                    && string.Equals(CatalogWorkflowSchema.CanonicalCatalogCode(code), codigoCanonico, StringComparison.Ordinal))
                    return true;
            }
        }
        return false;
    }

    private Task AuditarAsync(OracleConnection connection, OracleTransaction transaction, long catalogId, string action, object? before, object? after, long usuarioId)
    {
        string audAccion = action is "CATALOG_DRAFT_CREATED" or "CATALOG_VERSION_DRAFT_CREATED" or "CATALOG_ELEMENT_CREATED"
            ? "INSERT" : action is "CATALOG_DRAFT_DELETED" ? "DELETE" : "UPDATE";
        string? beforeJson = before is null ? null : (before is string bs ? bs : JsonSerializer.Serialize(before));
        string afterJson = JsonSerializer.Serialize(new { evento = action, detalle = after });
        return _auditoriaRepository.RegistrarAsync(
            connection,
            transaction,
            "RL_MR_CATALOGOS",
            catalogId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            audAccion,
            beforeJson,
            afterJson,
            usuarioId,
            null,
            null,
            "MatricesRiesgos");
    }

    private static async Task<int> NextCatalogVersionAsync(OracleConnection connection, OracleTransaction transaction, string codigo)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.BindByName = true;
        command.CommandText = "SELECT NVL(MAX(CAT_VERSION),0) FROM RL_MR_CATALOGOS WHERE UPPER(TRIM(CAT_CODIGO))=UPPER(TRIM(:codigo))";
        command.Parameters.Add(new OracleParameter("codigo", codigo));
        int current = Convert.ToInt32(await command.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture);
        // A DRAFT removed physically is not a formal version anymore.
        // Keep its immutable DELETE audit (identified by CAT_ID) and validate
        // that audit, but never reserve the deleted draft's display number.
        // The catalog table lock and composite code/version UQ protect writers.
        await ValidateDeletedCatalogAuditIntegrityAsync(connection, transaction);
        return checked(current + 1);
    }

    private static async Task ValidateDeletedCatalogAuditIntegrityAsync(OracleConnection connection, OracleTransaction transaction)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.BindByName = true;
        command.CommandText = "SELECT AUD_ID,AUD_REGISTRO_ID,AUD_DATOS_ANT,AUD_DATOS_NVO FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_CATALOGOS' AND AUD_ACCION='DELETE'";
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            long auditId = ReadPositiveAuditId(reader.GetValue(0), "AUD_ID");
            string? auditRecordId = reader.IsDBNull(1) ? null : reader.GetValue(1).ToString();
            string? beforeJson = reader.IsDBNull(2) ? null : ReadAuditClob(reader.GetValue(2));
            string? afterJson = reader.IsDBNull(3) ? null : ReadAuditClob(reader.GetValue(3));
            if (beforeJson is null)
            {
                if (HasCatalogReservationEvent(afterJson))
                    throw new InvalidOperationException("Reserva de catálogo sin snapshot anterior; numeración bloqueada.");
                throw new InvalidOperationException($"Auditoría DELETE de catálogo {auditId} sin snapshot clasificable; numeración bloqueada.");
            }

            using JsonDocument before = ParseAuditObject(beforeJson, "snapshot anterior", auditId);
            JsonElement beforeRoot = before.RootElement;
            JsonElement beforeEvent = OptionalUniqueProperty(beforeRoot, "evento", out bool hasBeforeEvent);
            if (!hasBeforeEvent)
            {
                // The legacy snapshot below is the exact, versioned fixture used by
                // CatalogosBiblioteca_RecuperaInicialesPersisteNuevosYCreceEnVersionesYFamilias.
                if (afterJson is null && IsKnownLegacyCatalogRetirement(beforeRoot)) continue;
                throw new InvalidOperationException($"Auditoría DELETE de catálogo {auditId} sin evento no coincide con el formato histórico admitido; numeración bloqueada.");
            }
            if (beforeEvent.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(beforeEvent.GetString()))
                throw new InvalidOperationException($"Evento de auditoría DELETE de catálogo {auditId} inválido; numeración bloqueada.");
            if (!string.Equals(beforeEvent.GetString(), "DELETE_DRAFT", StringComparison.Ordinal))
            {
                if (HasReservationIndicators(beforeRoot) || HasCatalogReservationEvent(afterJson))
                    throw new InvalidOperationException($"Evento de auditoría DELETE de catálogo {auditId} contradice una reserva; numeración bloqueada.");
                throw new InvalidOperationException($"Evento DELETE de catálogo no reconocido ({beforeEvent.GetString()}); numeración bloqueada.");
            }

            if (!long.TryParse(auditRecordId, NumberStyles.Integer, CultureInfo.InvariantCulture, out long recordId) || recordId <= 0)
                throw new InvalidOperationException($"AUD_REGISTRO_ID inválido en reserva de catálogo {auditId}.");
            long beforeId = ReadPositiveJsonInt64(beforeRoot, "id", auditId);
            string beforeCode = ReadRequiredJsonString(beforeRoot, "codigo", auditId);
            int beforeVersion = ReadPositiveJsonInt32(beforeRoot, "version", auditId);
            string beforeState = ReadRequiredJsonString(beforeRoot, "estado", auditId);
            JsonElement beforeActive = UniqueReservationProperty(beforeRoot, "activo");
            if (beforeId != recordId || !beforeState.Equals("DRAFT", StringComparison.OrdinalIgnoreCase)
                || beforeActive.ValueKind != JsonValueKind.False)
                throw new InvalidOperationException($"Snapshot anterior contradictorio en reserva de catálogo {auditId}.");

            if (afterJson is null) throw new InvalidOperationException($"Reserva de catálogo {auditId} sin snapshot posterior.");
            using JsonDocument after = ParseAuditObject(afterJson, "snapshot posterior", auditId);
            JsonElement afterRoot = after.RootElement;
            string afterEvent = ReadRequiredJsonString(afterRoot, "evento", auditId);
            if (!afterEvent.Equals("CATALOG_DRAFT_DELETED", StringComparison.Ordinal))
                throw new InvalidOperationException($"Evento posterior contradictorio en reserva de catálogo {auditId}.");
            JsonElement detail = UniqueReservationProperty(afterRoot, "detalle");
            if (detail.ValueKind != JsonValueKind.Object
                || !ReadRequiredJsonString(detail, "evento", auditId).Equals("DELETE_DRAFT", StringComparison.Ordinal)
                || ReadPositiveJsonInt64(detail, "id", auditId) != beforeId
                || !ReadRequiredJsonString(detail, "codigo", auditId).Equals(beforeCode, StringComparison.Ordinal)
                || ReadPositiveJsonInt32(detail, "version", auditId) != beforeVersion)
                throw new InvalidOperationException($"Snapshots anterior/posterior contradictorios en reserva de catálogo {auditId}.");

            // CAT_ID remains the immutable identity of this deleted attempt,
            // even when a subsequent draft reuses CAT_VERSION.
        }
    }

    private static bool IsKnownLegacyCatalogRetirement(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object || root.EnumerateObject().Count() != 2) return false;
        JsonElement code = OptionalUniqueProperty(root, "codigo", out bool hasCode);
        JsonElement active = OptionalUniqueProperty(root, "activo", out bool hasActive);
        return hasCode && code.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(code.GetString())
            && hasActive && active.ValueKind == JsonValueKind.False;
    }

    private static bool HasReservationIndicators(JsonElement root) =>
        root.TryGetProperty("version", out _) || root.TryGetProperty("id", out _)
        || root.TryGetProperty("hash", out _) || root.TryGetProperty("estado", out _)
        || root.TryGetProperty("elementos", out _);

    private static bool HasCatalogReservationEvent(string? json)
    {
        if (json is null) return false;
        using JsonDocument document = ParseAuditObject(json, "snapshot posterior", 0);
        JsonElement root = document.RootElement;
        JsonElement eventValue = OptionalUniqueProperty(root, "evento", out bool hasEvent);
        if (!hasEvent || eventValue.ValueKind != JsonValueKind.String) return false;
        if (eventValue.GetString() == "DELETE_DRAFT") return true;
        if (eventValue.GetString() != "CATALOG_DRAFT_DELETED") return false;
        JsonElement detail = OptionalUniqueProperty(root, "detalle", out bool hasDetail);
        return hasDetail && detail.ValueKind == JsonValueKind.Object
            && OptionalUniqueProperty(detail, "evento", out bool hasDetailEvent).ValueKind == JsonValueKind.String
            && hasDetailEvent && detail.GetProperty("evento").GetString() == "DELETE_DRAFT";
    }

    private static JsonDocument ParseAuditObject(string json, string label, long auditId)
    {
        try
        {
            JsonDocument document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                document.Dispose();
                throw new InvalidOperationException($"Auditoría DELETE de catálogo {auditId} {label} no es objeto JSON.");
            }
            return document;
        }
        catch (JsonException exception)
        {
            throw new InvalidOperationException($"Auditoría DELETE de catálogo {auditId} {label} ilegible; numeración bloqueada.", exception);
        }
    }

    private static long ReadPositiveAuditId(object value, string column)
    {
        long id = Convert.ToInt64(value, CultureInfo.InvariantCulture);
        return id > 0 ? id : throw new InvalidOperationException($"{column} de auditoría debe ser positivo.");
    }

    private static string ReadRequiredJsonString(JsonElement root, string name, long auditId)
    {
        JsonElement value = UniqueReservationProperty(root, name);
        return value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(value.GetString())
            ? value.GetString()!
            : throw new InvalidOperationException($"Propiedad '{name}' inválida en auditoría {auditId}.");
    }

    private static long ReadPositiveJsonInt64(JsonElement root, string name, long auditId)
    {
        JsonElement value = UniqueReservationProperty(root, name);
        return value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out long result) && result > 0
            ? result
            : throw new InvalidOperationException($"Propiedad '{name}' inválida en auditoría {auditId}.");
    }

    private static int ReadPositiveJsonInt32(JsonElement root, string name, long auditId)
    {
        JsonElement value = UniqueReservationProperty(root, name);
        return value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int result) && result > 0
            ? result
            : throw new InvalidOperationException($"Propiedad '{name}' inválida en auditoría {auditId}.");
    }

    private static JsonElement UniqueReservationProperty(JsonElement root, string name)
    {
        JsonElement result = default;
        int count = 0;
        foreach (JsonProperty property in root.EnumerateObject())
            if (property.NameEquals(name)) { result = property.Value; count++; }
        if (count != 1) throw new InvalidOperationException($"Propiedad de reserva '{name}' ausente o ambigua.");
        return result;
    }

    private static JsonElement OptionalUniqueProperty(JsonElement root, string name, out bool found)
    {
        JsonElement result = default;
        int count = 0;
        foreach (JsonProperty property in root.EnumerateObject())
            if (property.NameEquals(name)) { result = property.Value; count++; }
        if (count > 1) throw new InvalidOperationException($"Propiedad histórica '{name}' duplicada o ambigua.");
        found = count == 1;
        return result;
    }

    private static string ReadAuditClob(object value) => value is OracleClob clob ? clob.Value : value.ToString() ?? string.Empty;
}
