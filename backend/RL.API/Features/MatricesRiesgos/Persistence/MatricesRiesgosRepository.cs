using System;
using System.Collections.Generic;
using System.Data;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Oracle.ManagedDataAccess.Client;
using RL.API.Features.Auditoria.Persistence;
using CatalogoBibliotecaDto = RL.API.Features.Catalogos.Contracts.CatalogoMatricesDto;
using ElementoCatalogoBibliotecaDto = RL.API.Features.Catalogos.Contracts.ElementoCatalogoMatricesDto;
using RL.API.Features.MatricesRiesgos.Contracts;
using RL.API.Features.MatricesRiesgos.Domain;
using RL.API.Infrastructure.Database;

namespace RL.API.Features.MatricesRiesgos.Persistence;

public sealed class MatricesRiesgosRepository : IMatricesRiesgosRepository
{
    private const string ModuloAuditoria = "MatricesRiesgos";

    private readonly OracleDbContext _db;
    private readonly IAuditoriaRepository _auditoriaRepository;

    public MatricesRiesgosRepository(
        OracleDbContext db,
        IAuditoriaRepository auditoriaRepository)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _auditoriaRepository = auditoriaRepository
            ?? throw new ArgumentNullException(nameof(auditoriaRepository));
    }

    public async Task<VersionFormularioDto?> ObtenerVersionVigenteFormularioAsync(string familiaCodigo)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();

        const string sql = @"
            SELECT v.VER_ID,
                   v.VER_FAMILIA_ID,
                   v.VER_CODIGO,
                   v.VER_VERSION,
                   v.VER_JSON,
                   v.VER_HASH,
                   v.VER_ESTADO,
                   v.VER_VIGENTE,
                   v.VER_FECHA_INICIO,
                   v.VER_FECHA_FIN,
                   v.VER_FECHA_CREACION,
                   v.VER_USR_CREACION
              FROM RL_MR_VERSIONES_FORMULARIO v
              JOIN RL_MR_FAMILIAS_FORMULARIO f
                ON f.FAM_ID = v.VER_FAMILIA_ID
             WHERE f.FAM_CODIGO = :familiaCodigo
               AND f.FAM_ACTIVO = 1
               AND f.FAM_ARCHIVADA = 0
               AND v.VER_ESTADO = 'PUBLISHED'
               AND v.VER_VIGENTE = 1";

        await using var cmd = CrearComando(sql, conn);
        cmd.Parameters.Add(new OracleParameter("familiaCodigo", familiaCodigo));
        await using var reader = await cmd.ExecuteReaderAsync();
        return await reader.ReadAsync() ? MapearVersionFormulario(reader) : null;
    }

    public async Task<VersionFormularioDto?> ObtenerVersionFormularioAsync(long versionId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync(cancellationToken);

        const string sql = @"
            SELECT VER_ID,
                   VER_FAMILIA_ID,
                   VER_CODIGO,
                   VER_VERSION,
                   VER_JSON,
                   VER_HASH,
                   VER_ESTADO,
                   VER_VIGENTE,
                   VER_FECHA_INICIO,
                   VER_FECHA_FIN,
                   VER_FECHA_CREACION,
                   VER_USR_CREACION
              FROM RL_MR_VERSIONES_FORMULARIO
             WHERE VER_ID = :versionId";

        await using var cmd = CrearComando(sql, conn);
        cmd.Parameters.Add(new OracleParameter("versionId", versionId));
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? MapearVersionFormulario(reader) : null;
    }

    public Task<long> CrearBorradorFormularioAsync(
        long familiaId,
        string codigoFormulario,
        string jsonConfig,
        long usuarioId) => CrearBorradorFormularioInternoAsync(
            familiaId,
            codigoFormulario,
            jsonConfig,
            usuarioId,
            esClon: false);

    private async Task<long> CrearBorradorFormularioInternoAsync(
        long familiaId,
        string codigoFormulario,
        string jsonConfig,
        long usuarioId,
        bool esClon)
    {
        ValidarJson(jsonConfig, nameof(jsonConfig));
        JsonNode rootNode = JsonNode.Parse(jsonConfig)
            ?? throw new InvalidOperationException("La definición del formulario no es un JSON válido.");
        bool tieneSnapshots = CatalogoSnapshotBiblioteca.Leer(jsonConfig).Count > 0;
        bool tieneReferencias = CodigosCatalogoReferenciados(rootNode).Any();
        bool requiereBloqueoCatalogos = esClon || tieneSnapshots || tieneReferencias;

        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var trans = conn.BeginTransaction();

        try
        {
            if (requiereBloqueoCatalogos)
            {
                // Keep one global lock order across create, clone and save:
                // shared catalog library -> family -> catalog/version resources.
                await CatalogWorkflowSchema.LockCatalogIdentityWritesAsync(conn, trans);
            }

            // Serializa la asignación de VER_VERSION dentro de la misma
            // transacción que calcula MAX+1. La UQ familia/versión queda como
            // última defensa frente a cualquier consumidor externo.
            const string sqlLockFam = @"
                SELECT FAM_ACTIVO, FAM_ARCHIVADA
                  FROM RL_MR_FAMILIAS_FORMULARIO
                 WHERE FAM_ID = :familiaId
                 FOR UPDATE";

            await using (var cmdLockFam = CrearComando(sqlLockFam, conn, trans))
            {
                cmdLockFam.Parameters.Add(new OracleParameter("familiaId", familiaId));
                await using var readerLockFam = await cmdLockFam.ExecuteReaderAsync();
                if (!await readerLockFam.ReadAsync())
                {
                    await trans.RollbackAsync();
                    throw new KeyNotFoundException($"No se encontró la familia de formulario ID {familiaId}.");
                }
                if (readerLockFam.GetInt32(0) != 1 || readerLockFam.GetInt32(1) == 1)
                {
                    await trans.RollbackAsync();
                    throw new InvalidOperationException("No se pueden crear versiones en una familia inactiva o archivada.");
                }
            }

            if (esClon)
            {
                // Exact clone preserves source snapshots (including unused historical ones)
                // without injecting unrelated central catalogs or overwriting source snapshots,
                // while rejecting active field references to retired catalogs.
                jsonConfig = await QuitarSnapshotsRetiradosDelClonAsync(conn, trans, jsonConfig);
            }
            // Cloning keeps the source definition's catalog snapshots exact. Only active
            // field references are validated below; unused historical snapshots must not
            // be reconciled against the current catalog library during a clone.
            if (tieneSnapshots && !esClon)
            {
                jsonConfig = await AgregarMetadatosPersistidosAsync(conn, trans, jsonConfig, CancellationToken.None);
            }
            if (tieneReferencias)
            {
                // Always validate field references even when catalogos is empty (fail-closed).
                await BloquearAsociacionesCatalogoAsync(conn, trans, jsonConfig, CancellationToken.None);
            }

            const string sqlMax = @"
                SELECT NVL(MAX(VER_VERSION), 0) + 1
                  FROM RL_MR_VERSIONES_FORMULARIO
                 WHERE VER_FAMILIA_ID = :familiaId";

            await using var cmdMax = CrearComando(sqlMax, conn, trans);
            cmdMax.Parameters.Add(new OracleParameter("familiaId", familiaId));
            int siguienteVersion = Convert.ToInt32(await cmdMax.ExecuteScalarAsync());
            long nuevoId = await ObtenerSiguienteSecuenciaAsync(conn, trans, "SEQ_RL_MR_VERSIONES");

            const string sqlInsert = @"
                INSERT INTO RL_MR_VERSIONES_FORMULARIO (
                    VER_ID,
                    VER_FAMILIA_ID,
                    VER_CODIGO,
                    VER_VERSION,
                    VER_JSON,
                    VER_HASH,
                    VER_ESTADO,
                    VER_VIGENTE,
                    VER_USR_CREACION
                ) VALUES (
                    :verId,
                    :familiaId,
                    :codigoFormulario,
                    :version,
                    :jsonConfig,
                    :hash,
                    'DRAFT',
                    0,
                    :usuarioId
                )";

            await using var cmdInsert = CrearComando(sqlInsert, conn, trans);
            cmdInsert.Parameters.Add(new OracleParameter("verId", nuevoId));
            cmdInsert.Parameters.Add(new OracleParameter("familiaId", familiaId));
            cmdInsert.Parameters.Add(new OracleParameter("codigoFormulario", codigoFormulario));
            cmdInsert.Parameters.Add(new OracleParameter("version", siguienteVersion));
            cmdInsert.Parameters.Add(new OracleParameter("jsonConfig", OracleDbType.Clob) { Value = jsonConfig });
            cmdInsert.Parameters.Add(new OracleParameter("hash", CalcularHash(jsonConfig)));
            cmdInsert.Parameters.Add(new OracleParameter("usuarioId", usuarioId));
            await cmdInsert.ExecuteNonQueryAsync();

            await trans.CommitAsync();
            return nuevoId;
        }
        catch
        {
            await trans.RollbackAsync();
            throw;
        }
    }

    private static async Task BloquearCatalogosElegiblesAsync(OracleConnection conn, OracleTransaction trans)
    {
        await using var command = CrearComando(
            "SELECT CAT_ID FROM RL_MR_CATALOGOS WHERE CAT_ACTIVO=1 ORDER BY CAT_ID FOR UPDATE", conn, trans);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync()) { _ = reader.GetInt64(0); }
    }

    private static async Task<string> QuitarSnapshotsRetiradosDelClonAsync(
        OracleConnection conn, OracleTransaction trans, string jsonConfig)
    {
        JsonObject root = JsonNode.Parse(jsonConfig) as JsonObject
            ?? throw new InvalidOperationException("No se pudo comprobar la identidad de los catálogos del clon.");
        JsonObject target = root["definicionFormulario"] as JsonObject ?? root;
        JsonNode? catalogNode = target["catalogos"] ?? target["catálogos"];
        if (catalogNode is null) return jsonConfig;

        IEnumerable<JsonObject> entries = catalogNode switch
        {
            JsonArray array => array.Select(snapshot => snapshot as JsonObject
                ?? throw new InvalidOperationException("La colección de catálogos del clon contiene una entrada inválida.")),
            JsonObject map => map.Select(pair => pair.Value as JsonObject
                ?? throw new InvalidOperationException("La colección de catálogos del clon contiene una entrada inválida.")),
            _ => throw new InvalidOperationException("La colección de catálogos del clon tiene un formato no verificable.")
        };
        foreach (JsonObject snapshot in entries)
        {
            JsonObject? metadata = CatalogoSnapshotBiblioteca.ResolverMetadatosIdentidad(snapshot);
            if (!TryReadCatalogId(metadata, out long catalogId)) continue;
            await using var check = CrearComando(
                "SELECT CAT_ACTIVO,CAT_CODIGO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id FOR UPDATE", conn, trans);
            check.Parameters.Add(new OracleParameter("id", catalogId));
            await using var reader = await check.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
                throw new InvalidOperationException("Un snapshot persistido del clon ya no tiene identidad física verificable; no se creó el clon.");
            bool activo = reader.GetInt32(0) == 1;
            string codigoFisico = reader.GetString(1);
            if (!codigoFisico.Equals(CatalogoSnapshotBiblioteca.Leer("{\"catalogos\":[" + snapshot.ToJsonString() + "]}").Single().Codigo,
                    StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("La identidad del snapshot del clon contradice el catálogo físico; no se creó el clon.");
            if (!activo && ReferenciaCampoCatalogo(root, codigoFisico))
                throw new InvalidOperationException($"No se puede crear el clon exacto: depende del catálogo retirado {codigoFisico}. La definición original se conservó.");
        }
        // Keep retired snapshots in an exact clone as immutable historical
        // content. The ordinary association gate rejects a clone if a field
        // still depends on a retired catalog; unused historical snapshots do
        // not become available in the global library.
        return jsonConfig;
    }

    private static bool TryReadCatalogId(JsonObject? metadata, out long catalogId)
    {
        catalogId = 0;
        if (metadata?["catalogoId"] is not JsonValue value) return false;
        return value.TryGetValue<long>(out catalogId)
            || (value.TryGetValue<int>(out int id) && (catalogId = id) > 0);
    }

    public async Task<long> ClonarVersionFormularioAsync(long versionOrigenId, long usuarioId)
    {
        VersionFormularioDto origen = await ObtenerVersionFormularioAsync(versionOrigenId)
            ?? throw new KeyNotFoundException($"No se encontró la versión origen ID {versionOrigenId}.");

        string jsonClonado = FormularioBorradorPreparador.PrepararCamposAdministrables(origen.VerJson);

        return await CrearBorradorFormularioInternoAsync(
            origen.VerFamiliaId,
            origen.VerCodigo,
            jsonClonado,
            usuarioId,
            esClon: true);
    }

    private static async Task<CatalogMergeResult> FusionarBibliotecaAprobadaAsync(
        OracleConnection conn,
        OracleTransaction trans,
        string jsonConfig,
        bool replaceForNewDraft,
        bool refreshGovernedSnapshots = false,
        bool preserveFieldBindings = false)
    {
        var approved = new List<CatalogoBibliotecaDto>();
        var exactApprovedSnapshots = new List<(string Code, JsonObject Snapshot)>();
        HashSet<string> originalCatalogCodes = CatalogoSnapshotBiblioteca.Leer(jsonConfig)
            .Select(catalog => catalog.Codigo).ToHashSet(StringComparer.OrdinalIgnoreCase);
        CatalogLibrarySchemaState schemaState = await CatalogWorkflowSchema.InspectAsync(conn, trans);
        CatalogWorkflowSchema.EnsureLibraryAvailable(schemaState);
        await CatalogWorkflowSchema.EnsureCatalogRevisionsCompleteAsync(conn, trans);

        string query = schemaState == CatalogLibrarySchemaState.Governed
            ? @"SELECT CAT_ID,CAT_CODIGO,CAT_NOMBRE,CAT_ESTADO,CAT_ROL_SEMANTICO,CREV_VERSION,CREV_HASH,CREV_SNAPSHOT_JSON
                    FROM (SELECT c.CAT_ID,c.CAT_CODIGO,c.CAT_NOMBRE,c.CAT_ESTADO,c.CAT_ROL_SEMANTICO,
                                 r.CREV_VERSION,r.CREV_HASH,r.CREV_SNAPSHOT_JSON,
                                 ROW_NUMBER() OVER (PARTITION BY c.CAT_ID ORDER BY r.CREV_VERSION DESC) AS RN
                            FROM RL_MR_CATALOGOS c JOIN RL_MR_CATALOGOS_REVISIONES r ON r.CREV_CATALOGO_ID=c.CAT_ID
                           WHERE c.CAT_ACTIVO=1 AND c.CAT_ESTADO IN ('APPROVED','LEGACY_REVIEW')
                             AND (SELECT COUNT(*) FROM RL_MR_CATALOGOS identity_row
                                   WHERE identity_row.CAT_ACTIVO=1
                                     AND UPPER(TRIM(identity_row.CAT_CODIGO))=UPPER(TRIM(c.CAT_CODIGO)))=1)
                    WHERE RN=1 ORDER BY CAT_CODIGO"
            : @"SELECT CAT_ID,CAT_CODIGO,CAT_NOMBRE,'PERSISTED' AS CAT_ESTADO,
                       CAST(NULL AS VARCHAR2(80)) AS CAT_ROL_SEMANTICO,CREV_VERSION,CREV_HASH,CREV_SNAPSHOT_JSON
                  FROM (SELECT c.CAT_ID,c.CAT_CODIGO,c.CAT_NOMBRE,r.CREV_VERSION,r.CREV_HASH,r.CREV_SNAPSHOT_JSON,
                               ROW_NUMBER() OVER (PARTITION BY c.CAT_ID ORDER BY r.CREV_VERSION DESC) AS RN
                          FROM RL_MR_CATALOGOS c JOIN RL_MR_CATALOGOS_REVISIONES r ON r.CREV_CATALOGO_ID=c.CAT_ID
                         WHERE c.CAT_ACTIVO=1
                           AND (SELECT COUNT(*) FROM RL_MR_CATALOGOS identity_row
                                 WHERE identity_row.CAT_ACTIVO=1
                                   AND UPPER(TRIM(identity_row.CAT_CODIGO))=UPPER(TRIM(c.CAT_CODIGO)))=1)
                 WHERE RN=1 ORDER BY CAT_CODIGO";
        await using (var headers = CrearComando(query, conn, trans))
        await using (var reader = await headers.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                long id = Convert.ToInt64(reader[0]);
                string code = reader[1].ToString()!;
                string name = reader[2].ToString()!;
                string state = reader[3].ToString()!;
                int revision = Convert.ToInt32(reader[5]);
                string revisionHash = reader[6].ToString()!;
                string snapshotJson = reader.GetString(7);
                JsonNode snapshotNode = JsonNode.Parse(snapshotJson)
                    ?? throw new InvalidOperationException($"La revisión del catálogo {code} está vacía.");
                if (!string.Equals(revisionHash, CatalogoSnapshotBiblioteca.CalcularHash(snapshotNode), StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException($"El hash de la revisión del catálogo {code} no coincide.");
                CatalogoSnapshotBiblioteca.Catalogo snapshot = CatalogoSnapshotBiblioteca.Leer("{\"catalogos\":[" + snapshotJson + "]}").Single();
                if (!string.Equals(snapshot.Codigo, code, StringComparison.OrdinalIgnoreCase)
                    || !string.Equals(snapshot.Nombre, name, StringComparison.Ordinal))
                    throw new InvalidOperationException($"La revisión del catálogo {code} no coincide con su identidad física.");
                JsonObject exactSnapshot = (JsonObject)snapshot.Snapshot.DeepClone();
                JsonObject identityMetadata = CatalogoSnapshotBiblioteca.ObtenerOCrearMetadatosIdentidad(exactSnapshot);
                identityMetadata["catalogoId"] = id;
                identityMetadata["catalogoVersion"] = revision;
                identityMetadata["catalogoHash"] = revisionHash;
                string? rolSemantico = CatalogoSnapshotBiblioteca.ResolverRolSemanticoAutorizado(
                    reader.IsDBNull(4) ? null : reader[4].ToString(),
                    snapshot.Snapshot,
                    code);
                if (rolSemantico is null) identityMetadata.Remove("rolSemantico");
                else identityMetadata["rolSemantico"] = rolSemantico;
                identityMetadata["estadoAprobacion"] = state;
                exactApprovedSnapshots.Add((code, exactSnapshot));
                // A catalog is a shared capture resource once its owning draft
                // save has committed. DRAFT here means reusable configuration,
                // never an executable formula or an authorization to publish.
                var elements = snapshot.Elementos.OfType<JsonObject>().Select((item, index) => new ElementoCatalogoBibliotecaDto(
                    0, ReadCatalogJsonText(item, "codigo", "code", "clave", "id")!,
                    ReadCatalogJsonText(item, "valor", "value", "etiqueta", "label", "nombre")!,
                    item["orden"]?.GetValue<int>() ?? index + 1,
                    item["activo"]?.GetValue<bool>() ?? true)).ToArray();
                approved.Add(new CatalogoBibliotecaDto(id, code, name, true, elements, revision, state,
                    revisionHash, rolSemantico));
            }
        }

        JsonNode definition = JsonNode.Parse(jsonConfig)
            ?? throw new InvalidOperationException("La definición de formulario está vacía.");
        CatalogMergeResult merge = CatalogLibraryMerger.IncludeApproved(definition, approved, replaceForNewDraft, refreshGovernedSnapshots,
            preserveFieldBindings: preserveFieldBindings);
        if (merge.Conflicts.Count > 0) return merge;

        // The DTO projection deliberately contains only fields understood by
        // the library API. New drafts still need the exact persisted revision
        // snapshot so institution-specific extension metadata is not lost.
        if (merge.Definition is not JsonObject mergedRoot)
            throw new InvalidOperationException("La definición fusionada de la biblioteca no es un objeto JSON.");
        JsonObject mergedOwner = mergedRoot["definicionFormulario"] as JsonObject ?? mergedRoot;
        JsonNode? mergedCatalogs = mergedOwner["catalogos"] ?? mergedOwner["catálogos"];
        foreach ((string code, JsonObject exactSnapshot) in exactApprovedSnapshots)
        {
            bool isNewCatalogForDefinition = !originalCatalogCodes.Contains(code);
            if (!replaceForNewDraft && !isNewCatalogForDefinition) continue;
            switch (mergedCatalogs)
            {
                case JsonArray array:
                    for (int index = 0; index < array.Count; index++)
                    {
                        if (array[index] is JsonObject item
                            && string.Equals(item["codigo"]?.GetValue<string>() ?? item["identificador"]?.GetValue<string>(),
                                code, StringComparison.OrdinalIgnoreCase))
                        {
                            array[index] = exactSnapshot.DeepClone();
                            break;
                        }
                    }
                    break;
                case JsonObject map:
                    string? key = map.FirstOrDefault(entry => entry.Value is JsonObject item
                        && string.Equals(item["codigo"]?.GetValue<string>() ?? item["identificador"]?.GetValue<string>(),
                            code, StringComparison.OrdinalIgnoreCase)).Key;
                    if (key is not null) map[key] = exactSnapshot.DeepClone();
                    break;
                default:
                    throw new InvalidOperationException("La biblioteca fusionada no contiene una colección verificable de catálogos.");
            }
        }
        return merge;
    }

    public async Task<ResultadoRecuperacionCatalogosDto?> RecuperarCatalogosAprobadosAsync(long versionId, string hashEsperado, long usuarioId)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var trans = conn.BeginTransaction();
        try
        {
            string json;
            string hashActual;
            string estado;
            bool vigente;
            await using (var read = CrearComando("SELECT VER_JSON,VER_HASH,VER_ESTADO,VER_VIGENTE FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=:id FOR UPDATE", conn, trans))
            {
                read.Parameters.Add(new OracleParameter("id", versionId));
                await using var reader = await read.ExecuteReaderAsync();
                if (!await reader.ReadAsync()) { await trans.RollbackAsync(); return null; }
                json = reader.GetString(0);
                hashActual = reader.GetString(1);
                estado = reader.GetString(2);
                vigente = reader.GetInt32(3) == 1;
            }
            if (vigente || !string.Equals(estado, "DRAFT", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("La recuperación solo puede modificar borradores no vigentes; no altera versiones publicadas ni históricas.");
            if (!string.Equals(hashActual, CalcularHash(json), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("El JSON del borrador no coincide con VER_HASH; no se recuperaron catálogos.");
            if (!string.Equals(hashActual, hashEsperado, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("El borrador cambió desde que se abrió. Recargue la versión antes de recuperar catálogos.");

            CatalogMergeResult merge = await FusionarBibliotecaAprobadaAsync(conn, trans, json,
                replaceForNewDraft: false, preserveFieldBindings: true);
            if (merge.Conflicts.Count > 0)
            {
                await trans.RollbackAsync();
                return new ResultadoRecuperacionCatalogosDto(0, merge.Conflicts, hashActual);
            }
            if (merge.Added == 0)
            {
                await trans.CommitAsync();
                return new ResultadoRecuperacionCatalogosDto(0, Array.Empty<string>(), hashActual);
            }

            string jsonNuevo = merge.Definition.ToJsonString(new JsonSerializerOptions { WriteIndented = false });
            string hashNuevo = CalcularHash(jsonNuevo);
            await using (var update = CrearComando("UPDATE RL_MR_VERSIONES_FORMULARIO SET VER_JSON=:json,VER_HASH=:hash WHERE VER_ID=:id AND VER_ESTADO='DRAFT' AND VER_VIGENTE=0", conn, trans))
            {
                update.Parameters.Add(new OracleParameter("json", OracleDbType.Clob) { Value = jsonNuevo });
                update.Parameters.Add(new OracleParameter("hash", hashNuevo));
                update.Parameters.Add(new OracleParameter("id", versionId));
                if (await update.ExecuteNonQueryAsync() != 1)
                    throw new InvalidOperationException("El borrador cambió durante la recuperación concurrente.");
            }
            await _auditoriaRepository.RegistrarAsync(conn, trans, "RL_MR_VERSIONES_FORMULARIO", versionId.ToString(System.Globalization.CultureInfo.InvariantCulture),
                "RECUPERAR_CATALOGOS_APROBADOS", hashActual, JsonSerializer.Serialize(new { hash = hashNuevo, agregados = merge.Added }),
                usuarioId, null, null, ModuloAuditoria);
            await trans.CommitAsync();
            return new ResultadoRecuperacionCatalogosDto(merge.Added, Array.Empty<string>(), hashNuevo);
        }
        catch
        {
            await trans.RollbackAsync();
            throw;
        }
    }

    /// <summary>Materializes the owner-designated MP01 v1 catalog snapshots without changing that form version.</summary>
    public async Task<RecuperacionFuenteCatalogosDto> RecuperarCatalogosLegadosMp01V1Async(long usuarioId)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var trans = conn.BeginTransaction();
        try
        {
            if (!await CatalogWorkflowSchema.AreSnapshotsAvailableAsync(conn, trans))
                throw new InvalidOperationException("La recuperación requiere RL_MR_CATALOGOS_REVISIONES con sus columnas de identidad, revisión, hash, snapshot y usuario, creada por el paquete estructural del Nivel 2.");

            const string sourceSql = @"SELECT v.VER_ID,v.VER_JSON,v.VER_HASH
                FROM RL_MR_VERSIONES_FORMULARIO v
                JOIN RL_MR_FAMILIAS_FORMULARIO f ON f.FAM_ID=v.VER_FAMILIA_ID
                WHERE f.FAM_CODIGO='MP01' AND v.VER_VERSION=1 ORDER BY v.VER_ID";
            var candidates = new List<LegacyCatalogSnapshotSource.SourceCandidate>();
            await using (var source = CrearComando(sourceSql, conn, trans))
            await using (var reader = await source.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                    candidates.Add(new LegacyCatalogSnapshotSource.SourceCandidate(
                        reader.GetInt64(0), reader.GetString(1), reader.GetString(2)));
            }

            LegacyCatalogSnapshotSource.ResolvedSource resolved = LegacyCatalogSnapshotSource.Select(candidates);
            string sourceJson = resolved.Json;
            string emptyDefinition = "{\"catalogos\":[]}";
            await PersistirCambiosCatalogoAsync(
                conn, trans, emptyDefinition, sourceJson, usuarioId, resolved.VersionId, resolved.Hash,
                fuenteMp01Legada: true);

            IReadOnlyList<CatalogoSnapshotBiblioteca.Catalogo> catalogs = CatalogoSnapshotBiblioteca.Leer(sourceJson);
            await trans.CommitAsync();
            return new RecuperacionFuenteCatalogosDto(
                resolved.VersionId, resolved.Hash, catalogs.Count,
                catalogs.Sum(catalog => catalog.Elementos.Count));
        }
        catch
        {
            await trans.RollbackAsync();
            throw;
        }
    }

    public async Task<bool> ActualizarBorradorFormularioAsync(
        long versionId,
        string jsonConfig,
        string hash,
        string hashEsperado,
        IReadOnlyList<BajaCatalogoBorradorDto> catalogosRetirar,
        long usuarioId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ValidarJson(jsonConfig, nameof(jsonConfig));
        if (!string.Equals(hash, CalcularHash(jsonConfig), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("El hash solicitado no corresponde al JSON recibido.");

        await using var conn = _db.CreateConnection();
        await conn.OpenAsync(cancellationToken);
        await using var trans = conn.BeginTransaction();

        try
        {
            // Keep one lock order across new-version creation and draft saves:
            // shared catalog library, family, then version. The family id is
            // immutable; after acquiring the family lock, the version row is
            // re-read and checked under FOR UPDATE.
            long familiaId;
            await using (var familyLookup = CrearComando(
                "SELECT VER_FAMILIA_ID FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=:versionId", conn, trans))
            {
                familyLookup.Parameters.Add(new OracleParameter("versionId", versionId));
                object? familyValue = await familyLookup.ExecuteScalarAsync(cancellationToken);
                if (familyValue is null || familyValue is DBNull)
                {
                    await trans.RollbackAsync(cancellationToken);
                    return false;
                }
                familiaId = Convert.ToInt64(familyValue, System.Globalization.CultureInfo.InvariantCulture);
            }

            await CatalogWorkflowSchema.LockCatalogIdentityWritesAsync(conn, trans, cancellationToken);

            const string sqlLockFamily = @"
                SELECT FAM_CODIGO, FAM_ACTIVO, FAM_ARCHIVADA
                  FROM RL_MR_FAMILIAS_FORMULARIO
                 WHERE FAM_ID = :familiaId
                 FOR UPDATE";
            string familiaCodigo;
            await using (var cmdLockFamily = CrearComando(sqlLockFamily, conn, trans))
            {
                cmdLockFamily.Parameters.Add(new OracleParameter("familiaId", familiaId));
                await using var readerFamily = await cmdLockFamily.ExecuteReaderAsync(cancellationToken);
                if (!await readerFamily.ReadAsync(cancellationToken)
                    || readerFamily.GetInt32(1) != 1
                    || readerFamily.GetInt32(2) == 1)
                {
                    await trans.RollbackAsync(cancellationToken);
                    return false;
                }
                familiaCodigo = readerFamily.GetString(0);
            }

            const string sqlLockVersion = @"
                SELECT VER_FAMILIA_ID, VER_ESTADO, VER_VIGENTE, VER_JSON, VER_HASH, VER_CODIGO
                  FROM RL_MR_VERSIONES_FORMULARIO
                 WHERE VER_ID = :versionId
                 FOR UPDATE";
            string estado;
            bool vigente;
            string jsonAnterior;
            string hashPersistido;
            string codigoVersion;
            await using (var cmdLockVersion = CrearComando(sqlLockVersion, conn, trans))
            {
                cmdLockVersion.Parameters.Add(new OracleParameter("versionId", versionId));
                await using var readerVersion = await cmdLockVersion.ExecuteReaderAsync(cancellationToken);
                if (!await readerVersion.ReadAsync(cancellationToken))
                {
                    await trans.RollbackAsync(cancellationToken);
                    return false;
                }

                if (readerVersion.GetInt64(0) != familiaId)
                {
                    await trans.RollbackAsync(cancellationToken);
                    return false;
                }
                estado = readerVersion.GetString(1);
                vigente = readerVersion.GetInt32(2) == 1;
                jsonAnterior = readerVersion.GetString(3);
                hashPersistido = readerVersion.GetString(4);
                codigoVersion = readerVersion.GetString(5);
            }

            if (!DefinicionCoincideConCodigoFormulario(jsonConfig, codigoVersion))
                throw new InvalidOperationException("El código de la definición no coincide con la versión que se está editando; no se guardó ningún cambio.");
            if (!estado.Equals("DRAFT", StringComparison.OrdinalIgnoreCase) || vigente)
            {
                await trans.RollbackAsync(cancellationToken);
                return false;
            }

            // A draft must be internally consistent before it can authorize a
            // catalog reconciliation. The stored hash is the integrity anchor;
            // recomputing only from the JSON would not detect a corrupt VER_HASH.
            if (!string.Equals(hashPersistido, CalcularHash(jsonAnterior), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("El JSON del borrador no coincide con VER_HASH; no se reconciliaron catálogos.");

            if (!string.Equals(hashPersistido, hashEsperado, StringComparison.OrdinalIgnoreCase))
            {
                // Only a replay needs projection against already committed revisions.
                string jsonReintento = await AgregarMetadatosPersistidosAsync(
                    conn, trans, jsonConfig, cancellationToken);
                // A lost HTTP response may replay the exact committed operation.
                // Accept only if the exact resulting JSON/hash is already durable
                // and every requested retirement is already audited.
                if (string.Equals(jsonAnterior, jsonReintento, StringComparison.Ordinal)
                    && await BajasYaConfirmadasAsync(conn, trans, catalogosRetirar, versionId, hashEsperado, cancellationToken))
                {
                    await trans.RollbackAsync();
                    return true;
                }
                throw new InvalidOperationException("El borrador cambió desde que se abrió. Sus cambios locales se conservaron; recargue la versión antes de guardar.");
            }

            CatalogosPlantillaInstitucional.ValidarAsociacionesCanonicas(jsonConfig);

            CatalogLibrarySchemaState catalogSchema = await CatalogWorkflowSchema.InspectAsync(conn, trans);
            CatalogWorkflowSchema.EnsureLibraryAvailable(catalogSchema);

            await BloquearCatalogosDelGuardadoAsync(conn, trans, jsonConfig, catalogosRetirar, cancellationToken);
            await RetirarCatalogosSolicitadosAsync(
                conn, trans, catalogosRetirar, jsonAnterior, jsonConfig, versionId, hashPersistido, usuarioId, cancellationToken);

            // Keep ordinary form edits independent from the legacy MP01 source.
            // Only actual catalog additions/edits need catalog persistence; an
            // explicit omission from one draft is never a global delete request.
            await PersistirCambiosCatalogoAsync(
                conn, trans, jsonAnterior, jsonConfig, usuarioId, versionId, hashPersistido,
                cancellationToken: cancellationToken);
            string jsonPersistido = await AgregarMetadatosPersistidosAsync(
                conn, trans, jsonConfig, cancellationToken);
            string hashPersistidoNuevo = CalcularHash(jsonPersistido);
            await BloquearAsociacionesCatalogoAsync(conn, trans, jsonPersistido, cancellationToken);
            if (string.Equals(jsonAnterior, jsonPersistido, StringComparison.Ordinal))
            {
                cancellationToken.ThrowIfCancellationRequested();
                await trans.CommitAsync();
                return true;
            }

            const string sql = @"
                UPDATE RL_MR_VERSIONES_FORMULARIO
                   SET VER_JSON = :jsonConfig,
                       VER_HASH = :hash
                 WHERE VER_ID = :versionId
                   AND VER_VIGENTE = 0
                   AND VER_ESTADO = 'DRAFT'";
            await using var cmd = CrearComando(sql, conn, trans);
            cmd.Parameters.Add(new OracleParameter("jsonConfig", OracleDbType.Clob) { Value = jsonPersistido });
            cmd.Parameters.Add(new OracleParameter("hash", hashPersistidoNuevo));
            cmd.Parameters.Add(new OracleParameter("versionId", versionId));
            if (await cmd.ExecuteNonQueryAsync(cancellationToken) != 1)
            {
                await trans.RollbackAsync();
                return false;
            }

            await _auditoriaRepository.RegistrarAsync(
                conn,
                trans,
                "RL_MR_VERSIONES_FORMULARIO",
                versionId.ToString(),
                "UPDATE",
                SerializarEstadoVersion(versionId, familiaId, familiaCodigo, estado, false, "VERSION_DRAFT_UPDATED"),
                SerializarEstadoVersion(versionId, familiaId, familiaCodigo, estado, false, "VERSION_DRAFT_UPDATED"),
                usuarioId,
                null,
                null,
                ModuloAuditoria);

            cancellationToken.ThrowIfCancellationRequested();
            await trans.CommitAsync();
            return true;
        }
        catch
        {
            await trans.RollbackAsync();
            throw;
        }
    }

    private static async Task BloquearCatalogosDelGuardadoAsync(
        OracleConnection conn, OracleTransaction trans, string jsonConfig,
        IReadOnlyList<BajaCatalogoBorradorDto> bajas, CancellationToken cancellationToken)
    {
        // Acquire the same order for edits, associations and retirements.
        foreach (string codigo in CatalogoSnapshotBiblioteca.Leer(jsonConfig).Select(c => c.Codigo)
                     .Concat(bajas.Select(baja => baja.Codigo))
                     .Distinct(StringComparer.OrdinalIgnoreCase)
                     .OrderBy(codigo => codigo, StringComparer.OrdinalIgnoreCase))
        {
            cancellationToken.ThrowIfCancellationRequested();
            await using var command = CrearComando(
                "SELECT CAT_ID FROM RL_MR_CATALOGOS WHERE UPPER(TRIM(CAT_CODIGO))=UPPER(TRIM(:codigo)) FOR UPDATE", conn, trans);
            command.Parameters.Add(new OracleParameter("codigo", codigo));
            await command.ExecuteScalarAsync(cancellationToken);
        }
    }

    private async Task<string> AgregarMetadatosPersistidosAsync(
        OracleConnection conn, OracleTransaction trans, string jsonConfig, CancellationToken cancellationToken)
    {
        JsonObject root = JsonNode.Parse(jsonConfig) as JsonObject
            ?? throw new InvalidOperationException("La definición no es un objeto y no permite reconciliar identidades de catálogo.");
        IReadOnlyList<CatalogoSnapshotBiblioteca.Catalogo> catalogos = CatalogoSnapshotBiblioteca.LeerParaActualizar(root);
        if (catalogos.Count == 0) return jsonConfig;
        foreach (var catalogo in catalogos)
        {
            cancellationToken.ThrowIfCancellationRequested();
            JsonObject snapshot = catalogo.Snapshot;
            string codigo = catalogo.Codigo;
            CatalogoPersistido? persistido = await LeerCatalogoPersistidoAsync(
                conn, trans, codigo, bloquear: false, cancellationToken);
            if (persistido is null || !persistido.Activo) continue;
            if (snapshot["metadatosOriginales"] is not null and not JsonObject)
                throw new InvalidOperationException($"Los metadatos de identidad del catálogo {codigo} tienen un formato inválido.");
            JsonObject contentSnapshot = CatalogoSnapshotBiblioteca.ResolverContenidoFuente(snapshot);
            if (contentSnapshot["metadatosOriginales"] is not null and not JsonObject)
                throw new InvalidOperationException($"Los metadatos de origen del catálogo {codigo} tienen un formato inválido.");
            JsonObject metadata = CatalogoSnapshotBiblioteca.ObtenerOCrearMetadatosIdentidad(snapshot);
            if (metadata.ContainsKey("catalogoId") && !TryReadCatalogId(metadata, out _))
                throw new InvalidOperationException($"La identidad física del catálogo {codigo} tiene un formato inválido; no se reasignó.");
            if (TryReadCatalogId(metadata, out long metadataCatalogId) && metadataCatalogId != persistido.Id)
            {
                if (await EsVersionHistoricaRetiradaAsync(conn, trans, metadataCatalogId, codigo, cancellationToken))
                {
                    RevisionCatalogo? historicalRevision = await LeerRevisionCoincidenteAsync(
                        conn, trans, metadataCatalogId, catalogo, cancellationToken);
                    if (historicalRevision is null)
                        throw new InvalidOperationException($"El snapshot histórico {metadataCatalogId} de {codigo} no coincide con una revisión íntegra de esa identidad; no se reasignó ni guardó.");

                    if (metadata.ContainsKey("catalogoVersion")
                        && (metadata["catalogoVersion"] is not JsonValue versionValue
                            || !versionValue.TryGetValue<int>(out int pinnedVersion)
                            || pinnedVersion != historicalRevision.Version))
                        throw new InvalidOperationException($"La versión fijada del snapshot histórico {metadataCatalogId} de {codigo} no coincide con su revisión física; no se reasignó ni guardó.");
                    if (metadata.ContainsKey("catalogoHash")
                        && (metadata["catalogoHash"] is not JsonValue hashValue
                            || !hashValue.TryGetValue<string>(out string? pinnedHash)
                            || !string.Equals(pinnedHash, historicalRevision.Hash, StringComparison.OrdinalIgnoreCase)))
                        throw new InvalidOperationException($"El hash fijado del snapshot histórico {metadataCatalogId} de {codigo} no coincide con su revisión física; no se reasignó ni guardó.");

                    continue; // Preserve only a revision-verified snapshot pinned to its historical physical ID.
                }
                throw new InvalidOperationException($"La identidad local del catálogo {codigo} no coincide con su registro físico; no se reasignó el snapshot a otra identidad.");
            }

            RevisionCatalogo? revision = await LeerRevisionCoincidenteAsync(
                conn, trans, persistido.Id, catalogo, cancellationToken);
            if (revision is null)
                throw new InvalidOperationException($"El snapshot del catálogo {codigo} no coincide con una revisión íntegra persistida; no se inventó ni se reasignó una identidad.");

            metadata["catalogoId"] = persistido.Id;
            metadata["catalogoVersion"] = revision.Version;
            metadata["catalogoHash"] = revision.Hash;
        }

        return root.ToJsonString(new JsonSerializerOptions { WriteIndented = false });
    }

    private static async Task<RevisionCatalogo?> LeerRevisionCoincidenteAsync(
        OracleConnection conn,
        OracleTransaction trans,
        long catalogoId,
        CatalogoSnapshotBiblioteca.Catalogo catalogo,
        CancellationToken cancellationToken)
    {
        const string sql = @"SELECT CREV_VERSION, CREV_HASH, CREV_SNAPSHOT_JSON
                               FROM RL_MR_CATALOGOS_REVISIONES
                              WHERE CREV_CATALOGO_ID=:id
                              ORDER BY CREV_VERSION DESC";
        await using var command = CrearComando(sql, conn, trans);
        command.Parameters.Add(new OracleParameter("id", catalogoId));
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        JsonObject? declaredMetadata = CatalogoSnapshotBiblioteca.ResolverMetadatosIdentidad(catalogo.Snapshot);
        int? declaredVersion = declaredMetadata?["catalogoVersion"] is JsonValue verVal && verVal.TryGetValue<int>(out int parsedVer)
            ? parsedVer : null;
        string? declaredHash = declaredMetadata?["catalogoHash"] is JsonValue hashVal && hashVal.TryGetValue<string>(out string? parsedHash) && !string.IsNullOrWhiteSpace(parsedHash)
            ? parsedHash.Trim() : null;

        RevisionCatalogo? coincidente = null;
        while (await reader.ReadAsync(cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            int version = reader.GetInt32(0);
            string hash = reader.GetString(1);
            string json = reader.GetString(2);
            JsonObject snapshot = JsonNode.Parse(json) as JsonObject
                ?? throw new InvalidOperationException($"La revisión {version} del catálogo {catalogo.Codigo} no es un objeto JSON.");
            string recalculado = CatalogoSnapshotBiblioteca.CalcularHash(snapshot);
            if (!string.Equals(hash, recalculado, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"La revisión {version} del catálogo {catalogo.Codigo} no supera su verificación SHA-256.");
            if (declaredVersion.HasValue && version != declaredVersion.Value)
                continue;
            if (!string.IsNullOrEmpty(declaredHash) && !string.Equals(hash.Trim(), declaredHash, StringComparison.OrdinalIgnoreCase))
                continue;
            if (coincidente is null && CatalogoSnapshotBiblioteca.SnapshotsEquivalentes(
                    catalogo.Codigo, catalogo.Snapshot, snapshot))
                coincidente = new RevisionCatalogo(version, hash, snapshot);
        }
        return coincidente;
    }

    private async Task RetirarCatalogosSolicitadosAsync(
        OracleConnection conn, OracleTransaction trans, IReadOnlyList<BajaCatalogoBorradorDto> solicitudes,
        string jsonAnterior, string jsonNuevo, long versionId, string hashDefinicionAnterior, long usuarioId,
        CancellationToken cancellationToken)
    {
        if (solicitudes.Count == 0) return;
        CatalogLibrarySchemaState schema = await CatalogWorkflowSchema.InspectAsync(conn, trans);
        CatalogWorkflowSchema.EnsureLibraryAvailable(schema);
        var origen = CatalogoSnapshotBiblioteca.Leer(jsonAnterior)
            .ToDictionary(catalogo => catalogo.Codigo, StringComparer.OrdinalIgnoreCase);
        foreach (BajaCatalogoBorradorDto solicitud in solicitudes.OrderBy(item => item.Codigo, StringComparer.OrdinalIgnoreCase))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!origen.TryGetValue(solicitud.Codigo, out var snapshotOrigen))
                throw new InvalidOperationException($"El catálogo {solicitud.Codigo} no pertenece a la definición que se abrió; no se retiró ningún catálogo.");
            if (CatalogoSnapshotBiblioteca.Leer(jsonNuevo).Any(c => c.Codigo.Equals(solicitud.Codigo, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException($"El catálogo {solicitud.Codigo} no puede retirarse mientras permanezca en la definición que se va a guardar.");

            const string lockSql = "SELECT CAT_CODIGO,CAT_ACTIVO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id FOR UPDATE";
            string codigo;
            bool activo;
            await using (var lockCatalog = CrearComando(lockSql, conn, trans))
            {
                lockCatalog.Parameters.Add(new OracleParameter("id", solicitud.CatalogoId));
                await using var reader = await lockCatalog.ExecuteReaderAsync(cancellationToken);
                if (!await reader.ReadAsync(cancellationToken))
                    throw new InvalidOperationException($"No existe el catálogo {solicitud.Codigo}; no se retiró ni se guardó el borrador.");
                codigo = reader.GetString(0);
                activo = reader.GetInt32(1) == 1;
            }
            if (!activo) throw new InvalidOperationException($"El catálogo {codigo} ya fue retirado; recargue la versión antes de continuar.");
            if (!string.Equals(CatalogWorkflowSchema.CanonicalCatalogCode(codigo), CatalogWorkflowSchema.CanonicalCatalogCode(solicitud.Codigo), StringComparison.Ordinal))
                throw new InvalidOperationException("La identidad del catálogo cambió; recargue la versión antes de guardar.");
            if (CatalogosPlantillaInstitucional.EsCatalogoCanonicoObligatorio(codigo))
                throw new InvalidOperationException($"No se puede retirar el catálogo canónico obligatorio {codigo}; la identidad institucional debe conservarse.");

            CatalogoPersistido? identidadActual = await LeerCatalogoPersistidoAsync(
                conn, trans, solicitud.Codigo, bloquear: true, cancellationToken);
            if (identidadActual is null || identidadActual.Id != solicitud.CatalogoId || !identidadActual.Activo)
                throw new InvalidOperationException($"La identidad institucional de {solicitud.Codigo} es ambigua o ya no está activa; no se retiró ni guardó el borrador.");

            RevisionCatalogo? revision = await LeerUltimaRevisionAsync(conn, trans, solicitud.CatalogoId);
            if (revision is null || revision.Version != solicitud.Revision
                || !string.Equals(revision.Hash, solicitud.Hash, StringComparison.OrdinalIgnoreCase)
                || !CatalogoSnapshotBiblioteca.SnapshotsEquivalentes(codigo, snapshotOrigen.Snapshot, revision.Snapshot))
                throw new InvalidOperationException($"El catálogo {codigo} cambió desde que fue cargado; recargue la versión antes de retirarlo.");
            await ValidarHashUltimaRevisionAsync(conn, trans, solicitud.CatalogoId, revision.Snapshot.ToJsonString());

            JsonNode definicionNueva = JsonNode.Parse(jsonNuevo)
                ?? throw new InvalidOperationException("No se pudo verificar la definición que se va a guardar; no se retiró ningún catálogo.");
            if (ReferenciaCampoCatalogo(definicionNueva, codigo)
                || await ExisteDependenciaActivaCatalogoAsync(conn, trans, versionId, codigo, cancellationToken))
                throw new InvalidOperationException($"No se puede retirar el catálogo {codigo}: todavía tiene asociaciones activas en esta u otra versión. Quite o cambie esas asociaciones y vuelva a guardar.");

            await ValidarDependenciasPersistidasCatalogoAsync(
                conn, trans, versionId, solicitud.CatalogoId, codigo, jsonAnterior, cancellationToken);

            const string retireHeader = "UPDATE RL_MR_CATALOGOS SET CAT_ACTIVO=0";
            string updateHeader = schema == CatalogLibrarySchemaState.Governed
                ? retireHeader + ",CAT_ESTADO='RETIRED' WHERE CAT_ID=:id AND CAT_ACTIVO=1"
                : retireHeader + " WHERE CAT_ID=:id AND CAT_ACTIVO=1";
            await using (var update = CrearComando(updateHeader, conn, trans))
            {
                update.Parameters.Add(new OracleParameter("id", solicitud.CatalogoId));
                if (await update.ExecuteNonQueryAsync(cancellationToken) != 1)
                    throw new InvalidOperationException($"No se pudo retirar el catálogo {codigo}; el guardado se canceló.");
            }
            await using (var deactivateElements = CrearComando(
                "UPDATE RL_MR_ELEMENTOS_CATALOGO SET ELE_ACTIVO=0 WHERE ELE_CATALOGO_ID=:id AND ELE_ACTIVO=1", conn, trans))
            {
                deactivateElements.Parameters.Add(new OracleParameter("id", solicitud.CatalogoId));
                await deactivateElements.ExecuteNonQueryAsync(cancellationToken);
            }
            await RegistrarAuditoriaCatalogoAsync(conn, trans, solicitud.CatalogoId, "UPDATE", revision,
                codigo, revision.Version, revision.Snapshot, usuarioId, versionId, hashDefinicionAnterior,
                "CATALOG_RETIRED_FROM_DRAFT");
        }
    }

    private async Task ValidarDependenciasPersistidasCatalogoAsync(
        OracleConnection conn,
        OracleTransaction trans,
        long versionId,
        long catalogoId,
        string codigo,
        string jsonAnterior,
        CancellationToken cancellationToken)
    {
        JsonNode definicionAnterior = JsonNode.Parse(jsonAnterior)
            ?? throw new InvalidOperationException("No se pudo verificar la definición anterior para proteger dependencias.");
        HashSet<string> camposVinculados = CamposAsociadosCatalogo(definicionAnterior, codigo);

        // Formula usages are versioned dependencies. Check every retained
        // version's definition, including historical families, rather than
        // only the draft currently requesting retirement.
        const string formulaUsageSql = @"
            SELECT u.FUS_VERSION_FORMULARIO_ID,u.FUS_CAMPO_CLAVE,v.VER_JSON
              FROM RL_MR_FORMULA_USOS u
              LEFT JOIN RL_MR_VERSIONES_FORMULARIO v ON v.VER_ID=u.FUS_VERSION_FORMULARIO_ID";
        await using (var usages = CrearComando(formulaUsageSql, conn, trans))
        {
            await using var reader = await usages.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                cancellationToken.ThrowIfCancellationRequested();
                long usageVersionId = reader.GetInt64(0);
                string fieldKey = reader.GetString(1);
                if (reader.IsDBNull(2))
                    throw new InvalidOperationException("Un uso de fórmula apunta a una versión inexistente; se bloqueó la baja global del catálogo.");
                string versionJson = reader.GetString(2);
                JsonNode usageDefinition = JsonNode.Parse(versionJson)
                    ?? throw new InvalidOperationException("Una versión con uso de fórmula no contiene una definición verificable; se bloqueó la baja global.");
                HashSet<string> boundFields = CamposAsociadosCatalogo(usageDefinition, codigo);
                if ((usageVersionId == versionId && camposVinculados.Contains(fieldKey))
                    || boundFields.Contains(fieldKey))
                    throw new InvalidOperationException($"No se puede retirar el catálogo {codigo}: el campo {fieldKey} conserva un uso de fórmula persistido en una versión.");
            }
        }

        const string evaluationsSql = @"
            SELECT e.EVA_VERSION_ID,v.VER_JSON
              FROM RL_MR_EVALUACIONES_RIESGO e
              LEFT JOIN RL_MR_VERSIONES_FORMULARIO v ON v.VER_ID=e.EVA_VERSION_ID";
        await using (var evaluations = CrearComando(evaluationsSql, conn, trans))
        {
            await using var reader = await evaluations.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                cancellationToken.ThrowIfCancellationRequested();
                long evaluationVersionId = reader.GetInt64(0);
                if (reader.IsDBNull(1))
                    throw new InvalidOperationException("Una evaluación apunta a una versión inexistente; se bloqueó la baja global del catálogo.");
                if (evaluationVersionId == versionId)
                    throw new InvalidOperationException($"No se puede retirar el catálogo {codigo}: la versión tiene evaluaciones históricas que deben conservarse.");
                JsonNode evaluationDefinition = JsonNode.Parse(reader.GetString(1))
                    ?? throw new InvalidOperationException("Una versión con evaluaciones no contiene una definición verificable; se bloqueó la baja global.");
                if (ReferenciaCampoCatalogo(evaluationDefinition, codigo))
                    throw new InvalidOperationException($"No se puede retirar el catálogo {codigo}: una evaluación histórica depende de una versión que lo conserva asociado.");
            }
        }

        int pinTables;
        await using (var tableCheck = CrearComando(
            "SELECT COUNT(*) FROM USER_TABLES WHERE TABLE_NAME IN ('RL_MR_CALC_PUBLICACIONES','RL_MR_CALC_PUBLICACION_DEPS')",
            conn, trans))
            pinTables = Convert.ToInt32(await tableCheck.ExecuteScalarAsync(cancellationToken));
        if (pinTables == 1)
            throw new InvalidOperationException("El esquema de pins de publicación de recursos de cálculo está incompleto; se bloqueó la baja global.");
        if (pinTables == 2)
        {
            const string pinColumnSql = @"
                SELECT
                  (SELECT COUNT(DISTINCT COLUMN_NAME) FROM USER_TAB_COLUMNS WHERE TABLE_NAME='RL_MR_CALC_PUBLICACIONES'
                    AND COLUMN_NAME IN ('RCP_ID','RCP_RECURSO_TIPO','RCP_VERSION_ID','RCP_CODIGO','RCP_VERSION','RCP_HASH','RCP_DEPENDENCIAS_HASH','RCP_MOTIVO','RCP_USR_ID','RCP_FECHA','RCP_VERSION_ROW')),
                  (SELECT COUNT(DISTINCT COLUMN_NAME) FROM USER_TAB_COLUMNS WHERE TABLE_NAME='RL_MR_CALC_PUBLICACION_DEPS'
                    AND COLUMN_NAME IN ('RCD_ID','RCD_PUBLICACION_ID','RCD_TIPO','RCD_CODIGO','RCD_VERSION_ID','RCD_VERSION','RCD_HASH','RCD_REVISION_ID','RCD_RUNTIME_HASH'))
                FROM DUAL";
            await using (var columns = CrearComando(pinColumnSql, conn, trans))
            await using (var reader = await columns.ExecuteReaderAsync(cancellationToken))
            {
                if (!await reader.ReadAsync(cancellationToken) || reader.GetInt32(0) != 11 || reader.GetInt32(1) != 9)
                    throw new InvalidOperationException("El esquema de dependencias publicadas está incompleto o es incompatible; se bloqueó la baja global.");
            }

            const string pinsSql = @"SELECT COUNT(*)
                FROM RL_MR_CALC_PUBLICACION_DEPS d
                WHERE d.RCD_TIPO='CATALOG'
                  AND (d.RCD_VERSION_ID=:catalogId OR UPPER(TRIM(d.RCD_CODIGO))=UPPER(TRIM(:catalogCode))
                    OR d.RCD_REVISION_ID IN (SELECT r.CREV_ID FROM RL_MR_CATALOGOS_REVISIONES r WHERE r.CREV_CATALOGO_ID=:catalogRevisionId))";
            await using var pins = CrearComando(pinsSql, conn, trans);
            pins.Parameters.Add(new OracleParameter("catalogId", catalogoId));
            pins.Parameters.Add(new OracleParameter("catalogCode", codigo));
            pins.Parameters.Add(new OracleParameter("catalogRevisionId", catalogoId));
            if (Convert.ToInt32(await pins.ExecuteScalarAsync(cancellationToken)) > 0)
                throw new InvalidOperationException($"No se puede retirar el catálogo {codigo}: una publicación de cálculo conserva un pin de identidad o revisión inmutable.");
        }
    }

    private static async Task<bool> EsVersionHistoricaRetiradaAsync(
        OracleConnection conn, OracleTransaction trans, long catalogoId, string codigo,
        CancellationToken cancellationToken)
    {
        await using var command = CrearComando(
            "SELECT CAT_CODIGO,CAT_ACTIVO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", conn, trans);
        command.Parameters.Add(new OracleParameter("id", catalogoId));
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken)
            && Convert.ToInt32(reader[1], System.Globalization.CultureInfo.InvariantCulture) == 0
            && string.Equals(CatalogWorkflowSchema.CanonicalCatalogCode(reader.GetString(0)),
                CatalogWorkflowSchema.CanonicalCatalogCode(codigo), StringComparison.Ordinal);
    }

    internal static HashSet<string> CamposAsociadosCatalogo(JsonNode node, string codigo)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Visit(JsonNode? current)
        {
            if (current is JsonObject obj)
            {
                bool referenciaDirecta = new[] { "codigoCatalogo", "catalogoCodigo", "catalogo" }
                    .Any(property => obj[property] is JsonValue value
                        && value.TryGetValue<string>(out string? valueCode)
                    && string.Equals(CatalogWorkflowSchema.CanonicalCatalogCode(valueCode ?? string.Empty), CatalogWorkflowSchema.CanonicalCatalogCode(codigo), StringComparison.Ordinal));
                if (referenciaDirecta)
                {
                    string? key = obj["clave"]?.GetValue<string>() ?? obj["campoClave"]?.GetValue<string>();
                    if (!string.IsNullOrWhiteSpace(key)) result.Add(key.Trim());
                }
                foreach (JsonNode? child in obj.Select(pair => pair.Value)) Visit(child);
            }
            else if (current is JsonArray array)
                foreach (JsonNode? child in array) Visit(child);
        }
        Visit(node);
        return result;
    }

    private static bool DefinicionCoincideConCodigoFormulario(string json, string codigoEsperado)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        JsonElement root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object) return false;
        bool hasNested = root.TryGetProperty("definicionFormulario", out JsonElement nested);
        JsonElement[] owners = hasNested && nested.ValueKind == JsonValueKind.Object ? new[] { root, nested } : new[] { root };
        foreach (JsonElement owner in owners)
            if (owner.TryGetProperty("codigoFormulario", out JsonElement code)
                && (code.ValueKind != JsonValueKind.String
                    || !string.Equals(code.GetString()?.Trim(), codigoEsperado.Trim(), StringComparison.OrdinalIgnoreCase)))
                return false;
        return true;
    }

    private async Task<bool> BajasYaConfirmadasAsync(
        OracleConnection conn, OracleTransaction trans, IReadOnlyList<BajaCatalogoBorradorDto> solicitudes,
        long versionId, string hashEsperado, CancellationToken cancellationToken)
    {
        foreach (BajaCatalogoBorradorDto solicitud in solicitudes)
        {
            await using var check = CrearComando(@"SELECT c.CAT_CODIGO,c.CAT_ACTIVO
                FROM RL_MR_CATALOGOS c WHERE c.CAT_ID=:id", conn, trans);
            check.Parameters.Add(new OracleParameter("id", solicitud.CatalogoId));
            await using var reader = await check.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken) || reader.GetInt32(1) != 0
                || !reader.GetString(0).Equals(solicitud.Codigo, StringComparison.OrdinalIgnoreCase)
                )
                return false;
            await reader.DisposeAsync();
            await using var audit = CrearComando(@"SELECT AUD_DATOS_NVO FROM RL_AUDITORIA
                WHERE AUD_TABLA='RL_MR_CATALOGOS' AND AUD_REGISTRO_ID=:id AND AUD_ACCION='UPDATE'
                  AND DBMS_LOB.INSTR(AUD_DATOS_NVO,'CATALOG_RETIRED_FROM_DRAFT')>0 ORDER BY AUD_ID DESC", conn, trans);
            audit.Parameters.Add(new OracleParameter("id", solicitud.CatalogoId.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            await using var auditReader = await audit.ExecuteReaderAsync(cancellationToken);
            bool replayFound = false;
            while (await auditReader.ReadAsync(cancellationToken))
            {
                JsonObject? data;
                try { data = JsonNode.Parse(auditReader.GetString(0)) as JsonObject; }
                catch (System.Text.Json.JsonException) { continue; }
                if (data?["evento"]?.GetValue<string>() == "CATALOG_RETIRED_FROM_DRAFT"
                    && data["codigo"]?.GetValue<string>()?.Equals(solicitud.Codigo, StringComparison.OrdinalIgnoreCase) == true
                    && data["versionFormularioOrigen"]?.GetValue<long>() == versionId
                    && data["hashDefinicionOrigen"]?.GetValue<string>()?.Equals(hashEsperado, StringComparison.OrdinalIgnoreCase) == true
                    && data["version"]?.GetValue<int>() == solicitud.Revision
                    && data["hash"]?.GetValue<string>()?.Equals(solicitud.Hash, StringComparison.OrdinalIgnoreCase) == true)
                { replayFound = true; break; }
            }
            if (!replayFound) return false;
        }
        return true;
    }

    private async Task<bool> ExisteDependenciaActivaCatalogoAsync(
        OracleConnection conn, OracleTransaction trans, long versionExcluida, string codigo,
        CancellationToken cancellationToken)
    {
        const string sql = @"SELECT VER_JSON FROM RL_MR_VERSIONES_FORMULARIO
            WHERE VER_ID<>:versionId";
        await using var command = CrearComando(sql, conn, trans);
        command.Parameters.Add(new OracleParameter("versionId", versionExcluida));
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            JsonNode? root;
            try { root = JsonNode.Parse(reader.GetString(0)); }
            catch (System.Text.Json.JsonException ex)
            { throw new InvalidOperationException("No se pudo verificar de forma segura el uso de catálogos en otra versión; no se retiró el catálogo.", ex); }
            if (root is not JsonObject and not JsonArray)
                throw new InvalidOperationException("Una versión no contiene una definición de formulario verificable; se bloqueó la baja global del catálogo.");
            if (ReferenciaCampoCatalogo(root, codigo)) return true;
        }
        return false;
    }

    private async Task BloquearAsociacionesCatalogoAsync(
        OracleConnection conn, OracleTransaction trans, string jsonConfig, CancellationToken cancellationToken)
    {
        JsonNode definition = JsonNode.Parse(jsonConfig)
            ?? throw new InvalidOperationException("La definición guardada no permite comprobar sus asociaciones de catálogo.");
        Dictionary<string, CatalogoSnapshotBiblioteca.Catalogo> snapshots = CatalogoSnapshotBiblioteca.Leer(jsonConfig)
            .ToDictionary(catalog => catalog.Codigo, StringComparer.OrdinalIgnoreCase);
        CatalogLibrarySchemaState schemaState = await CatalogWorkflowSchema.InspectAsync(conn, trans);
        CatalogWorkflowSchema.EnsureLibraryAvailable(schemaState);
        bool governed = schemaState == CatalogLibrarySchemaState.Governed;
        foreach (string code in CodigosCatalogoReferenciados(definition)
                     .Distinct(StringComparer.OrdinalIgnoreCase)
                     .OrderBy(code => code, StringComparer.OrdinalIgnoreCase))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!snapshots.TryGetValue(code, out CatalogoSnapshotBiblioteca.Catalogo? snapshotCatalog))
                throw new InvalidOperationException($"El campo asociado al catálogo {code} no contiene un snapshot verificable.");
            await CatalogWorkflowSchema.EnsureCatalogIdentityConsistencyAsync(conn, trans, code, schemaState, cancellationToken);
            string sql = governed
                ? "SELECT CAT_ID, CAT_ACTIVO, CAT_ESTADO, CAT_ROL_SEMANTICO FROM RL_MR_CATALOGOS WHERE UPPER(TRIM(CAT_CODIGO))=UPPER(TRIM(:codigo)) AND CAT_ACTIVO=1 FOR UPDATE"
                : "SELECT CAT_ID, CAT_ACTIVO, 'PERSISTED' AS CAT_ESTADO, CAST(NULL AS VARCHAR2(80)) AS CAT_ROL_SEMANTICO FROM RL_MR_CATALOGOS WHERE UPPER(TRIM(CAT_CODIGO))=UPPER(TRIM(:codigo)) AND CAT_ACTIVO=1 FOR UPDATE";
            await using var command = CrearComando(sql, conn, trans);
            command.Parameters.Add(new OracleParameter("codigo", code));
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
                throw new InvalidOperationException($"El catálogo asociado {code} no está activo o no existe; no se guardaron cambios.");
            long catalogId = reader.GetInt64(0);
            bool active = reader.GetInt32(1) == 1;
            string estado = reader.IsDBNull(2) ? string.Empty : reader.GetString(2);
            string? dbRole = reader.IsDBNull(3) ? null : reader.GetString(3);
            if (!active)
                throw new InvalidOperationException($"El catálogo asociado {code} no está activo o no existe; no se guardaron cambios.");
            if (governed && estado is not ("APPROVED" or "LEGACY_REVIEW"))
                throw new InvalidOperationException($"El catálogo asociado {code} se encuentra en estado {estado} y no es elegible para uso en formularios.");
            JsonObject? pinnedMetadata = CatalogoSnapshotBiblioteca.ResolverMetadatosIdentidad(snapshotCatalog.Snapshot);
            if (pinnedMetadata?.ContainsKey("catalogoId") == true
                && (!TryReadCatalogId(pinnedMetadata, out long pinnedCatalogId) || pinnedCatalogId != catalogId))
                throw new InvalidOperationException($"La identidad fijada del snapshot asociado al catálogo {code} no coincide con su registro físico.");
            RevisionCatalogo? matchedRevision = await LeerRevisionCoincidenteAsync(conn, trans, catalogId, snapshotCatalog, cancellationToken);
            if (matchedRevision is null)
                throw new InvalidOperationException($"El snapshot asociado al catálogo {code} no coincide con ninguna revisión verificada persistida.");
            string? resolvedRole = CatalogoSnapshotBiblioteca.ResolverRolSemanticoAutorizado(dbRole, matchedRevision.Snapshot, code);
            if (string.Equals(resolvedRole, "CALCULO", StringComparison.OrdinalIgnoreCase)
                && ReferenciaCampoCapturaNoFormula(definition, code))
                throw new InvalidOperationException($"El catálogo {code} es de rol CALCULO y no puede asociarse a campos de captura.");
        }
    }

    private static bool ReferenciaCampoCapturaNoFormula(JsonNode node, string codigo)
    {
        if (node is JsonObject obj)
        {
            foreach (string key in new[] { "codigoCatalogo", "catalogoCodigo", "catalogo" })
            {
                if (obj[key] is JsonValue value && value.TryGetValue<string>(out string? actual)
                    && string.Equals(CatalogWorkflowSchema.CanonicalCatalogCode(actual ?? string.Empty), CatalogWorkflowSchema.CanonicalCatalogCode(codigo), StringComparison.Ordinal))
                {
                    string tipo = (obj["tipo"] as JsonValue)?.TryGetValue<string>(out string? t) == true ? (t ?? string.Empty) : string.Empty;
                    if (!string.Equals(tipo, "formula", StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }
            foreach (JsonNode? child in obj.Select(pair => pair.Value))
                if (child is not null && ReferenciaCampoCapturaNoFormula(child, codigo)) return true;
        }
        else if (node is JsonArray array)
            foreach (JsonNode? child in array)
                if (child is not null && ReferenciaCampoCapturaNoFormula(child, codigo)) return true;
        return false;
    }

    private static IEnumerable<string> CodigosCatalogoReferenciados(JsonNode node)
    {
        if (node is JsonObject obj)
        {
            foreach (string key in new[] { "codigoCatalogo", "catalogoCodigo", "catalogo" })
                if (obj[key] is JsonValue value && value.TryGetValue<string>(out string? code)
                    && !string.IsNullOrWhiteSpace(code)) yield return code.Trim();
            foreach (JsonNode? child in obj.Select(pair => pair.Value))
                if (child is not null)
                    foreach (string code in CodigosCatalogoReferenciados(child)) yield return code;
        }
        else if (node is JsonArray array)
            foreach (JsonNode? child in array)
                if (child is not null)
                    foreach (string code in CodigosCatalogoReferenciados(child)) yield return code;
    }

    private static bool ReferenciaCampoCatalogo(JsonNode node, string codigo)
    {
        if (node is JsonObject obj)
        {
            foreach (string key in new[] { "codigoCatalogo", "catalogoCodigo", "catalogo" })
                if (obj[key] is JsonValue value && value.TryGetValue<string>(out string? actual)
                    && string.Equals(CatalogWorkflowSchema.CanonicalCatalogCode(actual ?? string.Empty), CatalogWorkflowSchema.CanonicalCatalogCode(codigo), StringComparison.Ordinal)) return true;
            foreach (JsonNode? child in obj.Select(pair => pair.Value))
                if (child is not null && ReferenciaCampoCatalogo(child, codigo)) return true;
        }
        else if (node is JsonArray array)
            foreach (JsonNode? child in array)
                if (child is not null && ReferenciaCampoCatalogo(child, codigo)) return true;
        return false;
    }

    private async Task<IReadOnlyList<string>> LeerCatalogosBibliotecaAsync(OracleConnection conn, OracleTransaction trans)
    {
        const string sql = @"
            SELECT c.CAT_ID, c.CAT_CODIGO, c.CAT_NOMBRE,
                   ultima_revision.CREV_SNAPSHOT_JSON AS SNAPSHOT_JSON
              FROM RL_MR_CATALOGOS c
              LEFT JOIN (SELECT CREV_CATALOGO_ID, CREV_SNAPSHOT_JSON
                           FROM (SELECT r.CREV_CATALOGO_ID, r.CREV_SNAPSHOT_JSON,
                                        ROW_NUMBER() OVER (PARTITION BY r.CREV_CATALOGO_ID
                                                               ORDER BY r.CREV_VERSION DESC) AS RN
                                   FROM RL_MR_CATALOGOS_REVISIONES r)
                          WHERE RN = 1) ultima_revision
                ON ultima_revision.CREV_CATALOGO_ID = c.CAT_ID
             WHERE c.CAT_ACTIVO = 1
               AND EXISTS (SELECT 1 FROM RL_MR_ELEMENTOS_CATALOGO e
                            WHERE e.ELE_CATALOGO_ID = c.CAT_ID AND e.ELE_ACTIVO = 1)
                AND EXISTS (SELECT 1 FROM RL_MR_CATALOGOS_REVISIONES r
                             WHERE r.CREV_CATALOGO_ID = c.CAT_ID)
             ORDER BY c.CAT_CODIGO";
        var resultado = new List<string>();
        await using var cmd = CrearComando(sql, conn, trans);
        await using var reader = await cmd.ExecuteReaderAsync();
        var encabezados = new List<(long Id, string Codigo, string Nombre, string? Snapshot)>();
        while (await reader.ReadAsync())
            encabezados.Add((reader.GetInt64(0), reader.GetString(1), reader.GetString(2), reader.IsDBNull(3) ? null : reader.GetString(3)));
        foreach (var catalogo in encabezados)
        {
            if (catalogo.Snapshot is not null)
            {
                await ValidarHashUltimaRevisionAsync(conn, trans, catalogo.Id, catalogo.Snapshot);
                resultado.Add(catalogo.Snapshot);
                continue;
            }
            resultado.Add(await CrearSnapshotDesdeProyeccionAsync(conn, trans, catalogo.Id, catalogo.Codigo, catalogo.Nombre));
        }
        return resultado;
    }

    private sealed record RevisionCatalogo(int Version, string Hash, JsonObject Snapshot);
    private sealed record CatalogoPersistido(long Id, string Codigo, string Nombre, bool Activo, RevisionCatalogo? Revision);

    private async Task<CatalogoPersistido?> LeerCatalogoPersistidoAsync(
        OracleConnection conn,
        OracleTransaction trans,
        string codigo,
        bool bloquear,
        CancellationToken cancellationToken = default)
    {
        CatalogLibrarySchemaState schemaState = await CatalogWorkflowSchema.InspectAsync(conn, trans);
        CatalogWorkflowSchema.EnsureLibraryAvailable(schemaState);
        string sql = $@"SELECT CAT_ID,CAT_CODIGO,CAT_NOMBRE,CAT_ACTIVO FROM RL_MR_CATALOGOS
                         WHERE UPPER(TRIM(CAT_CODIGO))=UPPER(TRIM(:codigo)) ORDER BY CAT_ID{(bloquear ? " FOR UPDATE" : string.Empty)}";
        var matches = new List<(long Id, string Code, string Name, bool Active)>();
        await using (var cmd = CrearComando(sql, conn, trans))
        {
            cmd.Parameters.Add(new OracleParameter("codigo", codigo));
            await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
                matches.Add((reader.GetInt64(0), reader.GetString(1), reader.GetString(2), reader.GetInt32(3) == 1));
        }
        if (matches.Count == 0) return null;
        CatalogWorkflowSchema.EnsureCanonicalIdentityConsistency(
            matches.Select(match => (match.Code, match.Active)), schemaState);
        var activeMatches = matches.Where(match => match.Active).ToArray();
        var selected = activeMatches.Length == 1
            ? activeMatches[0]
            : matches.Count == 1 ? matches[0] : default;
        if (selected.Id <= 0)
            throw new InvalidOperationException($"El código canónico {CatalogWorkflowSchema.CanonicalCatalogCode(codigo)} tiene varias filas históricas y ninguna identidad activa única; permanece reservado y no se eligió ninguna.");
        RevisionCatalogo? revision = await LeerUltimaRevisionAsync(conn, trans, selected.Id);
        return new CatalogoPersistido(selected.Id, selected.Code, selected.Name, selected.Active, revision);
    }

    private async Task<RevisionCatalogo?> LeerUltimaRevisionAsync(OracleConnection conn, OracleTransaction trans, long catalogoId)
    {
        const string sql = @"SELECT r.CREV_VERSION, r.CREV_HASH, r.CREV_SNAPSHOT_JSON
                               FROM RL_MR_CATALOGOS_REVISIONES r
                              WHERE r.CREV_CATALOGO_ID = :id
                                AND r.CREV_VERSION = (SELECT MAX(r2.CREV_VERSION)
                                                       FROM RL_MR_CATALOGOS_REVISIONES r2
                                                      WHERE r2.CREV_CATALOGO_ID = r.CREV_CATALOGO_ID)";
        await using var cmd = CrearComando(sql, conn, trans);
        cmd.Parameters.Add(new OracleParameter("id", catalogoId));
        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) return null;
        string json = reader.GetString(2);
        JsonObject snapshot = JsonNode.Parse(json) as JsonObject
            ?? throw new InvalidOperationException("La biblioteca contiene un snapshot de catálogo inválido.");
        string hash = reader.GetString(1);
        if (!string.Equals(hash, CatalogoSnapshotBiblioteca.CalcularHash(snapshot), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("La revisión persistida de un catálogo no supera la verificación de integridad SHA-256.");
        return new RevisionCatalogo(reader.GetInt32(0), hash, snapshot);
    }

    private async Task ValidarHashUltimaRevisionAsync(OracleConnection conn, OracleTransaction trans, long catalogoId, string json)
    {
        RevisionCatalogo? revision = await LeerUltimaRevisionAsync(conn, trans, catalogoId);
        JsonObject snapshot = JsonNode.Parse(json) as JsonObject
            ?? throw new InvalidOperationException("El snapshot leído no es un objeto JSON.");
        string codigo = CatalogoSnapshotBiblioteca.Leer("{\"catalogos\":[" + json + "]}").Single().Codigo;
        if (revision is null || !CatalogoSnapshotBiblioteca.SnapshotsEquivalentes(codigo, revision.Snapshot, snapshot))
            throw new InvalidOperationException("El snapshot leído no coincide con la última revisión íntegra del catálogo.");
    }

    private async Task PersistirCambiosCatalogoAsync(
        OracleConnection conn,
        OracleTransaction trans,
        string jsonAnterior,
        string jsonNuevo,
        long usuarioId,
        long versionId,
        string hashDefinicionAnterior,
        bool fuenteMp01Legada = false,
        CancellationToken cancellationToken = default)
    {
        await CatalogWorkflowSchema.LockCatalogIdentityWritesAsync(conn, trans, cancellationToken);
        CatalogLibrarySchemaState schemaState = await CatalogWorkflowSchema.InspectAsync(conn, trans);
        CatalogWorkflowSchema.EnsureLibraryAvailable(schemaState);
        Dictionary<string, CatalogoSnapshotBiblioteca.Catalogo> anteriores = CatalogoSnapshotBiblioteca.Leer(jsonAnterior)
            .ToDictionary(c => c.Codigo, StringComparer.OrdinalIgnoreCase);
        foreach (var nuevo in CatalogoSnapshotBiblioteca.Leer(jsonNuevo)
                     .OrderBy(catalogo => catalogo.Codigo, StringComparer.OrdinalIgnoreCase))
        {
            anteriores.TryGetValue(nuevo.Codigo, out var anterior);
            bool sinCambiosEnBorrador = anterior is not null
                && CatalogoSnapshotBiblioteca.SnapshotsEquivalentes(nuevo.Codigo, anterior.Snapshot, nuevo.Snapshot);

            cancellationToken.ThrowIfCancellationRequested();
            CatalogoPersistido? persistido = await LeerCatalogoPersistidoAsync(
                conn, trans, nuevo.Codigo, bloquear: true, cancellationToken);
            if (persistido is null)
            {
                if (schemaState == CatalogLibrarySchemaState.Governed && !fuenteMp01Legada)
                {
                    if (anterior is null)
                        throw new InvalidOperationException($"En esquema gobernado, el catálogo {nuevo.Codigo} debe crearse, revisarse y aprobarse desde la biblioteca central antes de incorporarlo a un formulario.");
                    if (!sinCambiosEnBorrador)
                        throw new InvalidOperationException($"El catálogo {nuevo.Codigo} carece de procedencia gobernada; gestione sus cambios desde la biblioteca central.");
                    continue;
                }

                // A catalog already present in the stored draft is not, by
                // itself, proof that it was intentionally added to the shared
                // library. Restore it only when its original catalog INSERT
                // audit ties the exact snapshot to this source version.
                if (anterior is not null
                    && !await ExisteAltaCatalogoAutorizadaAsync(
                        conn, trans, versionId, nuevo, anterior.Snapshot))
                {
                    if (!sinCambiosEnBorrador)
                        throw new InvalidOperationException($"El catálogo {nuevo.Codigo} carece de procedencia auditable para recuperar o publicar sus cambios; se conservó el borrador sin modificar.");
                    continue;
                }

                long nuevoId = await ObtenerSiguienteSecuenciaAsync(conn, trans, "SEQ_RL_MR_CATALOGOS");
                await InsertarEncabezadoCatalogoAsync(conn, trans, nuevoId, nuevo, usuarioId, fuenteMp01Legada);
                await SincronizarElementosCatalogoAsync(conn, trans, nuevoId, nuevo.Elementos);
                JsonObject nuevoSnapshot = CatalogoSnapshotBiblioteca.CrearSnapshotInstitucional(nuevo);
                await InsertarRevisionCatalogoAsync(conn, trans, nuevoId, 1, nuevoSnapshot, usuarioId);
                await RegistrarAuditoriaCatalogoAsync(
                    conn,
                    trans,
                    nuevoId,
                    "INSERT",
                    null,
                    nuevo.Codigo,
                    1,
                    nuevoSnapshot,
                    usuarioId,
                    versionId,
                    anterior is null ? CalcularHash(jsonNuevo) : hashDefinicionAnterior,
                    anterior is null
                        ? (fuenteMp01Legada ? "OWNER_MP01_V1_CATALOG_RECOVERED" : "CATALOG_CREATED_FROM_DRAFT")
                        : "LEGACY_CATALOG_RECOVERED");
                continue;
            }

            if (!persistido.Activo)
            {
                if (ReferenciaCampoCatalogo(JsonNode.Parse(jsonNuevo)!, nuevo.Codigo))
                    throw new InvalidOperationException($"El catálogo {nuevo.Codigo} fue retirado y no puede volver a asociarse ni guardarse como dependencia activa.");
                if (sinCambiosEnBorrador) continue;
                throw new InvalidOperationException($"El catálogo {nuevo.Codigo} está inactivo; editar un borrador histórico no puede reactivarlo.");
            }

            if (TryReadCatalogId(CatalogoSnapshotBiblioteca.ResolverMetadatosIdentidad(nuevo.Snapshot) ?? new JsonObject(), out long snapshotCatalogId)
                && snapshotCatalogId != persistido.Id
                && await EsVersionHistoricaRetiradaAsync(conn, trans, snapshotCatalogId, nuevo.Codigo, cancellationToken))
            {
                if (sinCambiosEnBorrador) continue;
                throw new InvalidOperationException($"El snapshot histórico {snapshotCatalogId} de {nuevo.Codigo} no puede editar ni sustituir la identidad física {persistido.Id}; cree una versión desde la biblioteca vigente.");
            }

            if (sinCambiosEnBorrador
                && persistido.Revision is not null
                && CatalogoSnapshotBiblioteca.SnapshotsEquivalentes(nuevo.Codigo, persistido.Revision.Snapshot, nuevo.Snapshot))
                continue;

            if (persistido.Revision is null)
            {
                if (schemaState == CatalogLibrarySchemaState.Governed && !fuenteMp01Legada)
                    throw new InvalidOperationException($"En esquema gobernado, el catálogo {nuevo.Codigo} carece de una revisión aprobada verificable; no puede reconciliarse desde el guardado de un formulario.");
                bool fisicoIgualNuevo = await ProyeccionFisicaCoincideAsync(conn, trans, persistido.Id, nuevo);
                if (fisicoIgualNuevo)
                {
                    JsonObject nuevoSnapshot = CatalogoSnapshotBiblioteca.CrearSnapshotInstitucional(nuevo);
                    await InsertarRevisionCatalogoAsync(conn, trans, persistido.Id, 1, nuevoSnapshot, usuarioId);
                    await RegistrarAuditoriaCatalogoAsync(conn, trans, persistido.Id, "UPDATE", null, nuevo.Codigo, 1, nuevoSnapshot, usuarioId, versionId, CalcularHash(jsonNuevo), fuenteMp01Legada ? "OWNER_MP01_V1_CATALOG_RECONCILED" : "CATALOG_REVISION_RECONCILED");
                    continue;
                }
                if (sinCambiosEnBorrador) continue;
                if (anterior is null || !await ProyeccionFisicaCoincideAsync(conn, trans, persistido.Id, anterior))
                    throw new InvalidOperationException($"El catálogo {nuevo.Codigo} carece de línea base coincidente; se rechazó la escritura para evitar pérdida de datos.");
                await ActualizarCatalogoExistenteAsync(conn, trans, persistido.Id, nuevo, 1);
                JsonObject snapshotReconciliado = CatalogoSnapshotBiblioteca.CrearSnapshotInstitucional(nuevo);
                await InsertarRevisionCatalogoAsync(conn, trans, persistido.Id, 1, snapshotReconciliado, usuarioId);
                await RegistrarAuditoriaCatalogoAsync(conn, trans, persistido.Id, "UPDATE", null, nuevo.Codigo, 1, snapshotReconciliado, usuarioId, versionId, CalcularHash(jsonNuevo), "CATALOG_LEGACY_RECONCILED");
                continue;
            }

            if (CatalogoSnapshotBiblioteca.SnapshotsEquivalentes(nuevo.Codigo, persistido.Revision.Snapshot, nuevo.Snapshot)) continue;

            // Un snapshot antiguo que no fue editado localmente puede guardarse
            // en su propia versión, pero nunca retrocede la biblioteca global.
            if (sinCambiosEnBorrador) continue;
            if (schemaState == CatalogLibrarySchemaState.Governed && !fuenteMp01Legada)
                throw new InvalidOperationException($"En esquema gobernado, no se permite modificar el catálogo central {nuevo.Codigo} desde el guardado de un formulario; cree y apruebe una nueva versión desde la biblioteca central.");
            if (anterior is null || !CatalogoSnapshotBiblioteca.SnapshotsEquivalentes(nuevo.Codigo, anterior.Snapshot, persistido.Revision.Snapshot))
                throw new InvalidOperationException($"El catálogo {nuevo.Codigo} fue editado desde una revisión obsoleta o sin línea base; vuelva a abrir la versión antes de actualizarlo.");

            await ActualizarCatalogoExistenteAsync(conn, trans, persistido.Id, nuevo, persistido.Revision.Version + 1);
            JsonObject revisionSiguiente = CatalogoSnapshotBiblioteca.CrearSnapshotInstitucional(nuevo);
            await InsertarRevisionCatalogoAsync(conn, trans, persistido.Id, persistido.Revision.Version + 1, revisionSiguiente, usuarioId);
            await RegistrarAuditoriaCatalogoAsync(conn, trans, persistido.Id, "UPDATE", persistido.Revision, nuevo.Codigo, persistido.Revision.Version + 1, revisionSiguiente, usuarioId, versionId, CalcularHash(jsonNuevo), "CATALOG_REVISION_UPDATED");
        }
    }

    private Task RegistrarAuditoriaCatalogoAsync(
        OracleConnection conn,
        OracleTransaction trans,
        long catalogoId,
        string accion,
        RevisionCatalogo? anterior,
        string codigo,
        int version,
        JsonObject snapshot,
        long usuarioId,
        long? versionFormularioOrigen = null,
        string? hashDefinicionOrigen = null,
        string evento = "CATALOG_REVISION_CREATED")
    {
        string? datosAnteriores = anterior is null ? null : JsonSerializer.Serialize(new
        {
            codigo,
            version = anterior.Version,
            hash = anterior.Hash
        });
        string datosNuevos = JsonSerializer.Serialize(new
        {
            evento,
            codigo,
            version,
            hash = CatalogoSnapshotBiblioteca.CalcularHash(snapshot),
            versionFormularioOrigen,
            hashDefinicionOrigen
        });
        return _auditoriaRepository.RegistrarAsync(
            conn, trans, "RL_MR_CATALOGOS", catalogoId.ToString(), accion,
            datosAnteriores, datosNuevos, usuarioId, null, null, ModuloAuditoria);
    }

    private static async Task<bool> ExisteAltaCatalogoAutorizadaAsync(
        OracleConnection conn,
        OracleTransaction trans,
        long versionId,
        CatalogoSnapshotBiblioteca.Catalogo catalogo,
        JsonObject snapshotAnterior)
    {
        JsonObject snapshotAnteriorCanonico = (JsonObject)snapshotAnterior.DeepClone();
        if (snapshotAnteriorCanonico["codigo"] is JsonValue codigoAnterior
            && !string.Equals(codigoAnterior.GetValue<string>(), catalogo.Codigo, StringComparison.OrdinalIgnoreCase))
            return false;
        snapshotAnteriorCanonico["codigo"] ??= catalogo.Codigo;
        string hashSnapshot = CatalogoSnapshotBiblioteca.CalcularHash(snapshotAnteriorCanonico);
        const string sql = @"
            SELECT AUD_ACCION, AUD_DATOS_NVO, AUD_DATOS_ANT
              FROM RL_AUDITORIA
             WHERE AUD_TABLA = 'RL_MR_CATALOGOS'
               AND AUD_ACCION IN ('INSERT', 'UPDATE', 'DELETE')
               AND (DBMS_LOB.INSTR(AUD_DATOS_NVO, :codigo) > 0
                 OR DBMS_LOB.INSTR(AUD_DATOS_ANT, :codigo) > 0)
             ORDER BY AUD_ID DESC";
        await using var command = CrearComando(sql, conn, trans);
        command.Parameters.Add(new OracleParameter("codigo", catalogo.Codigo));
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            string accion = reader.GetString(0);
            string? datosNuevos = reader.IsDBNull(1) ? null : reader.GetString(1);
            string? datosAnteriores = reader.IsDBNull(2) ? null : reader.GetString(2);
            string? datos = datosNuevos ?? datosAnteriores;
            if (string.IsNullOrWhiteSpace(datos)) continue;

            JsonObject? audit;
            try
            {
                audit = JsonNode.Parse(datos) as JsonObject;
            }
            catch (System.Text.Json.JsonException)
            {
                continue;
            }
            if (audit is null
                || !string.Equals(audit["codigo"]?.GetValue<string>(), catalogo.Codigo, StringComparison.OrdinalIgnoreCase))
                continue;

            // A later deletion record permanently prevents a stale draft from
            // silently resurrecting the global catalog. Retirement/update
            // events are not in the allowlist below and also fail closed.
            if (accion is "DELETE")
                return false;

            string? evento = audit["evento"]?.GetValue<string>();
            // Provenance is established by the server-side audit's source
            // version and exact hash of the prior catalog snapshot. Do not
            // compare its historical definition hash with today's draft hash:
            // legitimate draft edits (including unrelated fields) change that
            // whole-definition hash before a legacy catalog is recovered.
            return (accion is "INSERT" or "UPDATE")
                && (evento is "CATALOG_CREATED_FROM_DRAFT" or "CATALOG_REVISION_UPDATED" or "CATALOG_REVISION_RECONCILED" or "CATALOG_LEGACY_RECONCILED" or "LEGACY_CATALOG_RECOVERED" or "OWNER_MP01_V1_CATALOG_RECOVERED" or "OWNER_MP01_V1_CATALOG_RECONCILED")
                && audit["versionFormularioOrigen"]?.GetValue<long>() == versionId
                && EsHashSha256Valido(audit["hashDefinicionOrigen"]?.GetValue<string>())
                && string.Equals(audit["hash"]?.GetValue<string>(), hashSnapshot, StringComparison.OrdinalIgnoreCase);
        }
        return false;
    }

    private static bool EsHashSha256Valido(string? hash) =>
        hash is { Length: 64 } && hash.All(Uri.IsHexDigit);

    private async Task InsertarEncabezadoCatalogoAsync(
        OracleConnection conn, OracleTransaction trans, long id, CatalogoSnapshotBiblioteca.Catalogo catalogo, long usuarioId,
        bool fuenteMp01Legada = false)
    {
        bool workflowDisponible = await CatalogWorkflowSchema.IsAvailableAsync(conn, trans);
        JsonObject snapshot = CatalogoSnapshotBiblioteca.CrearSnapshotInstitucional(catalogo);
        string hash = CatalogoSnapshotBiblioteca.CalcularHash(snapshot);
        string? role = snapshot["metadatosOriginales"]?["rolSemantico"]?.GetValue<string>();
        string sql = workflowDisponible
            ? @"INSERT INTO RL_MR_CATALOGOS
                   (CAT_ID,CAT_CODIGO,CAT_NOMBRE,CAT_ACTIVO,CAT_VERSION,CAT_ESTADO,CAT_HASH,CAT_ROL_SEMANTICO,CAT_CREADOR_ID)
                VALUES (:id,:codigo,:nombre,1,1,:state,:hash,:role,:creator)"
            : @"INSERT INTO RL_MR_CATALOGOS (CAT_ID, CAT_CODIGO, CAT_NOMBRE, CAT_ACTIVO)
                VALUES (:id, :codigo, :nombre, 1)";
        await using var cmd = CrearComando(sql, conn, trans);
        cmd.Parameters.Add(new OracleParameter("id", id));
        cmd.Parameters.Add(new OracleParameter("codigo", catalogo.Codigo));
        cmd.Parameters.Add(new OracleParameter("nombre", catalogo.Nombre));
        if (workflowDisponible)
        {
            cmd.Parameters.Add(new OracleParameter("state", fuenteMp01Legada ? "LEGACY_REVIEW" : "DRAFT"));
            cmd.Parameters.Add(new OracleParameter("hash", hash));
            cmd.Parameters.Add(new OracleParameter("role", (object?)role ?? DBNull.Value));
            cmd.Parameters.Add(new OracleParameter("creator", usuarioId));
        }
        await cmd.ExecuteNonQueryAsync();
    }

    private async Task ActualizarCatalogoExistenteAsync(
        OracleConnection conn, OracleTransaction trans, long id, CatalogoSnapshotBiblioteca.Catalogo catalogo, int revision)
    {
        bool workflowDisponible = await CatalogWorkflowSchema.IsAvailableAsync(conn, trans);
        JsonObject snapshot = CatalogoSnapshotBiblioteca.CrearSnapshotInstitucional(catalogo);
        string sql = workflowDisponible
            ? "UPDATE RL_MR_CATALOGOS SET CAT_NOMBRE=:nombre,CAT_VERSION=:version,CAT_HASH=:hash WHERE CAT_ID=:id AND CAT_ACTIVO=1"
            : "UPDATE RL_MR_CATALOGOS SET CAT_NOMBRE = :nombre WHERE CAT_ID = :id AND CAT_ACTIVO = 1";
        await using (var cmd = CrearComando(sql, conn, trans))
        {
            cmd.Parameters.Add(new OracleParameter("nombre", catalogo.Nombre));
            cmd.Parameters.Add(new OracleParameter("id", id));
            if (workflowDisponible)
            {
                cmd.Parameters.Add(new OracleParameter("version", revision));
                cmd.Parameters.Add(new OracleParameter("hash", CatalogoSnapshotBiblioteca.CalcularHash(snapshot)));
            }
            if (await cmd.ExecuteNonQueryAsync() != 1)
                throw new InvalidOperationException("El catálogo dejó de estar activo antes de confirmar la edición.");
        }
        await SincronizarElementosCatalogoAsync(conn, trans, id, catalogo.Elementos);
    }

    private async Task SincronizarElementosCatalogoAsync(OracleConnection conn, OracleTransaction trans, long catalogoId, JsonArray elementos)
    {
        var existentes = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        const string sqlLectura = "SELECT ELE_ID, ELE_CODIGO FROM RL_MR_ELEMENTOS_CATALOGO WHERE ELE_CATALOGO_ID = :id FOR UPDATE";
        await using (var cmd = CrearComando(sqlLectura, conn, trans))
        {
            cmd.Parameters.Add(new OracleParameter("id", catalogoId));
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync()) existentes[reader.GetString(1)] = reader.GetInt64(0);
        }
        var recibidos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (JsonObject elemento in elementos.OfType<JsonObject>())
        {
            string codigo = CatalogoSnapshotBiblioteca.Texto(elemento, "codigo");
            string valor = elemento["valor"]?.GetValue<string>() is { Length: > 0 } texto && !string.IsNullOrWhiteSpace(texto)
                ? texto.Trim()
                : CatalogoSnapshotBiblioteca.Texto(elemento, "nombre");
            int orden = elemento["orden"]?.GetValue<int>() ?? 0;
            bool activo = elemento["activo"]?.GetValue<bool>() ?? true;
            recibidos.Add(codigo);
            if (existentes.TryGetValue(codigo, out long elementoId))
            {
                const string sqlUpdate = @"UPDATE RL_MR_ELEMENTOS_CATALOGO SET ELE_VALOR=:valor, ELE_ORDEN=:orden, ELE_ACTIVO=:activo WHERE ELE_ID=:id";
                await using var cmd = CrearComando(sqlUpdate, conn, trans);
                cmd.Parameters.Add(new OracleParameter("valor", valor));
                cmd.Parameters.Add(new OracleParameter("orden", orden));
                cmd.Parameters.Add(new OracleParameter("activo", activo ? 1 : 0));
                cmd.Parameters.Add(new OracleParameter("id", elementoId));
                await cmd.ExecuteNonQueryAsync();
                continue;
            }

            long nuevoId = await ObtenerSiguienteSecuenciaAsync(conn, trans, "SEQ_RL_MR_ELEMENTOS");
            const string sqlInsert = @"INSERT INTO RL_MR_ELEMENTOS_CATALOGO (ELE_ID,ELE_CATALOGO_ID,ELE_CODIGO,ELE_VALOR,ELE_ORDEN,ELE_ACTIVO)
                                       VALUES (:id,:catalogo,:codigo,:valor,:orden,:activo)";
            await using var insert = CrearComando(sqlInsert, conn, trans);
            insert.Parameters.Add(new OracleParameter("id", nuevoId));
            insert.Parameters.Add(new OracleParameter("catalogo", catalogoId));
            insert.Parameters.Add(new OracleParameter("codigo", codigo));
            insert.Parameters.Add(new OracleParameter("valor", valor));
            insert.Parameters.Add(new OracleParameter("orden", orden));
            insert.Parameters.Add(new OracleParameter("activo", activo ? 1 : 0));
            await insert.ExecuteNonQueryAsync();
        }

        foreach (var eliminado in existentes.Where(e => !recibidos.Contains(e.Key)))
        {
            await using var cmd = CrearComando("UPDATE RL_MR_ELEMENTOS_CATALOGO SET ELE_ACTIVO = 0 WHERE ELE_ID = :id", conn, trans);
            cmd.Parameters.Add(new OracleParameter("id", eliminado.Value));
            await cmd.ExecuteNonQueryAsync();
        }
    }

    private async Task<bool> ProyeccionFisicaCoincideAsync(
        OracleConnection conn, OracleTransaction trans, long id, CatalogoSnapshotBiblioteca.Catalogo esperado)
    {
        const string sql = @"SELECT CAT_NOMBRE, CAT_ACTIVO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id";
        string? nombre;
        bool activo;
        await using (var cmd = CrearComando(sql, conn, trans))
        {
            cmd.Parameters.Add(new OracleParameter("id", id));
            await using var reader = await cmd.ExecuteReaderAsync();
            if (!await reader.ReadAsync()) return false;
            nombre = reader.GetString(0);
            activo = reader.GetInt32(1) == 1;
        }
        if (!activo || !string.Equals(nombre, esperado.Nombre, StringComparison.Ordinal)) return false;
        string fisico = await CrearSnapshotDesdeProyeccionAsync(conn, trans, id, esperado.Codigo, esperado.Nombre);
        JsonArray fisicos = (JsonNode.Parse(fisico)! as JsonObject)!["elementos"]!.AsArray();
        var pares = fisicos.OfType<JsonObject>().Select(e => (
            CatalogoSnapshotBiblioteca.Texto(e, "codigo"),
            CatalogoSnapshotBiblioteca.Texto(e, "valor"),
            e["orden"]?.GetValue<int>() ?? 0,
            e["activo"]?.GetValue<bool>() ?? true)).OrderBy(e => e.Item1, StringComparer.Ordinal).ToArray();
        var fuente = esperado.Elementos.OfType<JsonObject>().Select(e => (
            CatalogoSnapshotBiblioteca.Texto(e, "codigo"),
            e["valor"]?.GetValue<string>() is { Length: > 0 } valor ? valor.Trim() : CatalogoSnapshotBiblioteca.Texto(e, "nombre"),
            e["orden"]?.GetValue<int>() ?? 0,
            e["activo"]?.GetValue<bool>() ?? true)).OrderBy(e => e.Item1, StringComparer.Ordinal).ToArray();
        return pares.SequenceEqual(fuente);
    }

    private async Task<string> CrearSnapshotDesdeProyeccionAsync(
        OracleConnection conn, OracleTransaction trans, long id, string codigo, string nombre)
    {
        const string sql = @"SELECT ELE_CODIGO,ELE_VALOR,ELE_ORDEN,ELE_ACTIVO FROM RL_MR_ELEMENTOS_CATALOGO
                              WHERE ELE_CATALOGO_ID=:id ORDER BY ELE_ORDEN,ELE_CODIGO";
        var elementos = new JsonArray();
        await using var cmd = CrearComando(sql, conn, trans);
        cmd.Parameters.Add(new OracleParameter("id", id));
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            elementos.Add(new JsonObject
            {
                ["codigo"] = reader.GetString(0), ["valor"] = reader.GetString(1),
                ["orden"] = reader.GetInt32(2), ["activo"] = reader.GetInt32(3) == 1
            });
        }
        var snapshot = new JsonObject { ["codigo"] = codigo, ["nombre"] = nombre, ["elementos"] = elementos };
        _ = CatalogoSnapshotBiblioteca.Leer("{\"catalogos\":[" + snapshot.ToJsonString() + "]}");
        return snapshot.ToJsonString();
    }

    private async Task InsertarRevisionCatalogoAsync(
        OracleConnection conn, OracleTransaction trans, long catalogoId, int version, JsonObject snapshot, long usuarioId)
    {
        string json = snapshot.ToJsonString();
        long id = await ObtenerSiguienteSecuenciaAsync(conn, trans, "SEQ_RL_MR_CAT_REVISIONES");
        const string sql = @"INSERT INTO RL_MR_CATALOGOS_REVISIONES
            (CREV_ID,CREV_CATALOGO_ID,CREV_VERSION,CREV_HASH,CREV_SNAPSHOT_JSON,CREV_USR_ID)
            VALUES (:id,:catalogo,:version,:hash,:json,:usuario)";
        await using var cmd = CrearComando(sql, conn, trans);
        cmd.Parameters.Add(new OracleParameter("id", id));
        cmd.Parameters.Add(new OracleParameter("catalogo", catalogoId));
        cmd.Parameters.Add(new OracleParameter("version", version));
        cmd.Parameters.Add(new OracleParameter("hash", CatalogoSnapshotBiblioteca.CalcularHash(snapshot)));
        cmd.Parameters.Add(new OracleParameter("json", OracleDbType.Clob) { Value = json });
        cmd.Parameters.Add(new OracleParameter("usuario", usuarioId));
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<bool> PublicarVersionFormularioAsync(long versionId, string hash, long usuarioId, string? updatedVerJson = null)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var trans = conn.BeginTransaction();

        try
        {
            long? familiaBloqueada = await BloquearFamiliaDeVersionAsync(conn, trans, versionId);
            if (familiaBloqueada is null)
            {
                await trans.RollbackAsync();
                return false;
            }

            const string sqlSelect = @"
                SELECT VER_FAMILIA_ID, VER_ESTADO, VER_VIGENTE
                  FROM RL_MR_VERSIONES_FORMULARIO
                 WHERE VER_ID = :versionId
                   AND VER_ESTADO IN ('APPROVED', 'DRAFT')
                 FOR UPDATE";

            await using var cmdSelect = CrearComando(sqlSelect, conn, trans);
            cmdSelect.Parameters.Add(new OracleParameter("versionId", versionId));
            await using var readerVersion = await cmdSelect.ExecuteReaderAsync();
            if (!await readerVersion.ReadAsync())
            {
                await trans.RollbackAsync();
                return false;
            }

            long familiaId = readerVersion.GetInt64(0);
            if (familiaId != familiaBloqueada.Value)
            {
                await trans.RollbackAsync();
                return false;
            }
            string estadoAnterior = readerVersion.GetString(1);
            bool vigenteAnterior = readerVersion.GetInt32(2) == 1;
            await readerVersion.DisposeAsync();

            const string sqlLockFam = @"
                SELECT FAM_CODIGO, FAM_ACTIVO, FAM_ARCHIVADA
                  FROM RL_MR_FAMILIAS_FORMULARIO
                 WHERE FAM_ID = :familiaId
                 FOR UPDATE";

            await using (var cmdLockFam = CrearComando(sqlLockFam, conn, trans))
            {
                cmdLockFam.Parameters.Add(new OracleParameter("familiaId", familiaId));
                await using var readerFam = await cmdLockFam.ExecuteReaderAsync();
                if (!await readerFam.ReadAsync() || readerFam.GetInt32(1) != 1 || readerFam.GetInt32(2) == 1)
                {
                    await trans.RollbackAsync();
                    return false;
                }

                string familiaCodigo = readerFam.GetString(0);

                List<VersionAuditSnapshot> versionesVigentes = new();
                const string sqlVersionesVigentes = @"
                    SELECT VER_ID, VER_ESTADO, VER_VIGENTE
                      FROM RL_MR_VERSIONES_FORMULARIO
                     WHERE VER_FAMILIA_ID = :familiaId
                       AND VER_VIGENTE = 1
                       AND VER_ID <> :versionId
                     FOR UPDATE";
                await using var cmdVersionesVigentes = CrearComando(sqlVersionesVigentes, conn, trans);
                cmdVersionesVigentes.Parameters.Add(new OracleParameter("familiaId", familiaId));
                cmdVersionesVigentes.Parameters.Add(new OracleParameter("versionId", versionId));
                await using var readerVersionesVigentes = await cmdVersionesVigentes.ExecuteReaderAsync();
                while (await readerVersionesVigentes.ReadAsync())
                {
                    versionesVigentes.Add(new VersionAuditSnapshot(
                        readerVersionesVigentes.GetInt64(0),
                        readerVersionesVigentes.GetString(1),
                        true));
                }
                await readerVersionesVigentes.DisposeAsync();
                await readerFam.DisposeAsync();

                const string sqlApagar = @"
                    UPDATE RL_MR_VERSIONES_FORMULARIO
                       SET VER_VIGENTE = 0,
                           VER_FECHA_FIN = SYSDATE
                     WHERE VER_FAMILIA_ID = :familiaId
                       AND VER_VIGENTE = 1
                       AND VER_ID <> :versionId";

                await using var cmdApagar = CrearComando(sqlApagar, conn, trans);
                cmdApagar.Parameters.Add(new OracleParameter("familiaId", familiaId));
                cmdApagar.Parameters.Add(new OracleParameter("versionId", versionId));
                await cmdApagar.ExecuteNonQueryAsync();

                string sqlPublicar = updatedVerJson is null
                    ? @"
                    UPDATE RL_MR_VERSIONES_FORMULARIO
                       SET VER_ESTADO = 'PUBLISHED',
                           VER_VIGENTE = 1,
                           VER_HASH = :hash,
                           VER_FECHA_INICIO = SYSDATE,
                           VER_FECHA_FIN = NULL
                     WHERE VER_ID = :versionId"
                    : @"
                    UPDATE RL_MR_VERSIONES_FORMULARIO
                       SET VER_ESTADO = 'PUBLISHED',
                           VER_VIGENTE = 1,
                           VER_JSON = :verJson,
                           VER_HASH = :hash,
                           VER_FECHA_INICIO = SYSDATE,
                           VER_FECHA_FIN = NULL
                     WHERE VER_ID = :versionId";

                await using var cmdPublicar = CrearComando(sqlPublicar, conn, trans);
                if (updatedVerJson is not null)
                {
                    cmdPublicar.Parameters.Add(new OracleParameter("verJson", OracleDbType.Clob) { Value = updatedVerJson });
                }
                cmdPublicar.Parameters.Add(new OracleParameter("hash", hash));
                cmdPublicar.Parameters.Add(new OracleParameter("versionId", versionId));
                if (await cmdPublicar.ExecuteNonQueryAsync() != 1)
                {
                    await trans.RollbackAsync();
                    return false;
                }

                foreach (VersionAuditSnapshot anterior in versionesVigentes)
                {
                    await _auditoriaRepository.RegistrarAsync(
                        conn,
                        trans,
                        "RL_MR_VERSIONES_FORMULARIO",
                        anterior.Id.ToString(),
                        "UPDATE",
                        SerializarEstadoVersion(anterior.Id, familiaId, familiaCodigo, anterior.State, true, "VERSION_DEACTIVATED"),
                        SerializarEstadoVersion(anterior.Id, familiaId, familiaCodigo, anterior.State, false, "VERSION_DEACTIVATED"),
                        usuarioId,
                        null,
                        null,
                        ModuloAuditoria);
                }

                await _auditoriaRepository.RegistrarAsync(
                    conn,
                    trans,
                    "RL_MR_VERSIONES_FORMULARIO",
                    versionId.ToString(),
                    "UPDATE",
                    SerializarEstadoVersion(versionId, familiaId, familiaCodigo, estadoAnterior, vigenteAnterior, "VERSION_PUBLISHED"),
                    SerializarEstadoVersion(versionId, familiaId, familiaCodigo, "PUBLISHED", true, "VERSION_PUBLISHED"),
                    usuarioId,
                    null,
                    null,
                    ModuloAuditoria);
                await _auditoriaRepository.RegistrarAsync(
                    conn,
                    trans,
                    "RL_MR_VERSIONES_FORMULARIO",
                    versionId.ToString(),
                    "UPDATE",
                    SerializarEstadoVersion(versionId, familiaId, familiaCodigo, "PUBLISHED", vigenteAnterior, "VERSION_ACTIVATED"),
                    SerializarEstadoVersion(versionId, familiaId, familiaCodigo, "PUBLISHED", true, "VERSION_ACTIVATED"),
                    usuarioId,
                    null,
                    null,
                    ModuloAuditoria);
            }

            await trans.CommitAsync();
            return true;
        }
        catch
        {
            await trans.RollbackAsync();
            throw;
        }
    }

    public async Task<bool> CambiarEstadoVigenciaFormularioAsync(long versionId, bool vigente, long usuarioId)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var trans = conn.BeginTransaction();

        try
        {
            long? familiaBloqueada = await BloquearFamiliaDeVersionAsync(conn, trans, versionId);
            if (familiaBloqueada is null)
            {
                await trans.RollbackAsync();
                return false;
            }

            const string sqlLockVersion = @"
                SELECT VER_FAMILIA_ID, VER_ESTADO, VER_VIGENTE
                  FROM RL_MR_VERSIONES_FORMULARIO
                 WHERE VER_ID = :versionId
                 FOR UPDATE";

            long familiaId;
            string estado;
            bool estadoVigenciaActual;
            string familiaCodigo;
            await using (var cmdLockVersion = CrearComando(sqlLockVersion, conn, trans))
            {
                cmdLockVersion.Parameters.Add(new OracleParameter("versionId", versionId));
                await using var readerVersion = await cmdLockVersion.ExecuteReaderAsync();
                if (!await readerVersion.ReadAsync())
                {
                    await trans.RollbackAsync();
                    return false;
                }

                familiaId = readerVersion.GetInt64(0);
                if (familiaId != familiaBloqueada.Value)
                {
                    await trans.RollbackAsync();
                    return false;
                }
                estado = readerVersion.GetString(1);
                estadoVigenciaActual = readerVersion.GetInt32(2) == 1;
            }

            if (!estado.Equals("PUBLISHED", StringComparison.OrdinalIgnoreCase))
            {
                await trans.RollbackAsync();
                return false;
            }

            const string sqlLockFam = @"
                SELECT FAM_CODIGO, FAM_ACTIVO, FAM_ARCHIVADA
                  FROM RL_MR_FAMILIAS_FORMULARIO
                 WHERE FAM_ID = :familiaId
                 FOR UPDATE";

            await using (var cmdLockFam = CrearComando(sqlLockFam, conn, trans))
            {
                cmdLockFam.Parameters.Add(new OracleParameter("familiaId", familiaId));
                await using var readerFam = await cmdLockFam.ExecuteReaderAsync();
                if (!await readerFam.ReadAsync()
                    || readerFam.GetInt32(1) != 1
                    || readerFam.GetInt32(2) == 1)
                {
                    await trans.RollbackAsync();
                    return false;
                }
                familiaCodigo = readerFam.GetString(0);
                await readerFam.DisposeAsync();
            }

            // An idempotent request must not rewrite VER_FECHA_FIN or any other history.
            if (estadoVigenciaActual == vigente)
            {
                await trans.CommitAsync();
                return true;
            }

            if (vigente)
            {
                List<VersionAuditSnapshot> versionesVigentes = new();
                const string sqlVersionesVigentes = @"
                    SELECT VER_ID, VER_ESTADO, VER_VIGENTE
                      FROM RL_MR_VERSIONES_FORMULARIO
                     WHERE VER_FAMILIA_ID = :familiaId
                       AND VER_VIGENTE = 1
                       AND VER_ID <> :versionId
                     FOR UPDATE";
                await using (var cmdVersionesVigentes = CrearComando(sqlVersionesVigentes, conn, trans))
                {
                    cmdVersionesVigentes.Parameters.Add(new OracleParameter("familiaId", familiaId));
                    cmdVersionesVigentes.Parameters.Add(new OracleParameter("versionId", versionId));
                    await using var readerVersionesVigentes = await cmdVersionesVigentes.ExecuteReaderAsync();
                    while (await readerVersionesVigentes.ReadAsync())
                    {
                        versionesVigentes.Add(new VersionAuditSnapshot(
                            readerVersionesVigentes.GetInt64(0),
                            readerVersionesVigentes.GetString(1),
                            true));
                    }
                }

                const string sqlApagar = @"
                    UPDATE RL_MR_VERSIONES_FORMULARIO
                       SET VER_VIGENTE = 0,
                           VER_FECHA_FIN = SYSDATE
                     WHERE VER_FAMILIA_ID = :familiaId
                       AND VER_VIGENTE = 1
                       AND VER_ID <> :versionId";

                await using var cmdApagar = CrearComando(sqlApagar, conn, trans);
                cmdApagar.Parameters.Add(new OracleParameter("familiaId", familiaId));
                cmdApagar.Parameters.Add(new OracleParameter("versionId", versionId));
                await cmdApagar.ExecuteNonQueryAsync();

                foreach (VersionAuditSnapshot anterior in versionesVigentes)
                {
                    await _auditoriaRepository.RegistrarAsync(
                        conn,
                        trans,
                        "RL_MR_VERSIONES_FORMULARIO",
                        anterior.Id.ToString(),
                        "UPDATE",
                        SerializarEstadoVersion(anterior.Id, familiaId, familiaCodigo, anterior.State, true, "VERSION_DEACTIVATED"),
                        SerializarEstadoVersion(anterior.Id, familiaId, familiaCodigo, anterior.State, false, "VERSION_DEACTIVATED"),
                        usuarioId,
                        null,
                        null,
                        ModuloAuditoria);
                }
            }

            if (!vigente)
            {
                const string sqlBloqueoDefault = @"
                    SELECT COUNT(*)
                      FROM RL_MR_VERSIONES_FORMULARIO v
                      JOIN RL_MR_FAMILIAS_FORMULARIO f
                        ON f.FAM_ID = v.VER_FAMILIA_ID
                     WHERE v.VER_ID = :versionId
                       AND v.VER_ESTADO = 'PUBLISHED'
                       AND v.VER_VIGENTE = 1
                       AND f.FAM_PREDETERMINADA = 1
                       AND (SELECT COUNT(*)
                              FROM RL_MR_VERSIONES_FORMULARIO v2
                             WHERE v2.VER_FAMILIA_ID = v.VER_FAMILIA_ID
                               AND v2.VER_ESTADO = 'PUBLISHED'
                               AND v2.VER_VIGENTE = 1) = 1";
                await using var cmdBloqueo = CrearComando(sqlBloqueoDefault, conn, trans);
                cmdBloqueo.Parameters.Add(new OracleParameter("versionId", versionId));
                if (Convert.ToInt32(await cmdBloqueo.ExecuteScalarAsync()) > 0)
                {
                    await trans.RollbackAsync();
                    return false;
                }
            }

            const string sql = @"
                UPDATE RL_MR_VERSIONES_FORMULARIO
                   SET VER_VIGENTE = :vigente,
                       VER_FECHA_INICIO = CASE
                           WHEN :vigente = 1 THEN NVL(VER_FECHA_INICIO, SYSDATE)
                           ELSE VER_FECHA_INICIO
                       END,
                       VER_FECHA_FIN = CASE
                           WHEN :vigente = 0 THEN SYSDATE
                           ELSE NULL
                       END
                 WHERE VER_ID = :versionId
                   AND VER_ESTADO = 'PUBLISHED'";

            await using var cmd = CrearComando(sql, conn, trans);
            cmd.Parameters.Add(new OracleParameter("vigente", vigente ? 1 : 0));
            cmd.Parameters.Add(new OracleParameter("versionId", versionId));
            bool exito = await cmd.ExecuteNonQueryAsync() > 0;

            if (exito)
            {
                string accion = vigente ? "VERSION_ACTIVATED" : "VERSION_DEACTIVATED";
                await _auditoriaRepository.RegistrarAsync(
                    conn,
                    trans,
                    "RL_MR_VERSIONES_FORMULARIO",
                    versionId.ToString(),
                    "UPDATE",
                    SerializarEstadoVersion(versionId, familiaId, familiaCodigo, estado, estadoVigenciaActual, accion),
                    SerializarEstadoVersion(versionId, familiaId, familiaCodigo, estado, vigente, accion),
                    usuarioId,
                    null,
                    null,
                    ModuloAuditoria);
                await trans.CommitAsync();
                return true;
            }

            await trans.RollbackAsync();
            return false;
        }
        catch
        {
            await trans.RollbackAsync();
            throw;
        }
    }

    public async Task<bool> EliminarVersionFormularioAsync(long versionId)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var trans = conn.BeginTransaction();

        try
        {
            long? familiaBloqueada = await BloquearFamiliaDeVersionAsync(conn, trans, versionId);
            if (familiaBloqueada is null)
            {
                await trans.RollbackAsync();
                return false;
            }

            const string sqlLockVersion = @"
                SELECT VER_FAMILIA_ID, VER_ESTADO, VER_VIGENTE
                  FROM RL_MR_VERSIONES_FORMULARIO
                 WHERE VER_ID = :versionId
                 FOR UPDATE";
            long familiaId;
            string estado;
            bool vigente;
            await using (var cmdLockVersion = CrearComando(sqlLockVersion, conn, trans))
            {
                cmdLockVersion.Parameters.Add(new OracleParameter("versionId", versionId));
                await using var readerVersion = await cmdLockVersion.ExecuteReaderAsync();
                if (!await readerVersion.ReadAsync())
                {
                    await trans.RollbackAsync();
                    return false;
                }

                familiaId = readerVersion.GetInt64(0);
                if (familiaId != familiaBloqueada.Value)
                {
                    await trans.RollbackAsync();
                    return false;
                }
                estado = readerVersion.GetString(1);
                vigente = readerVersion.GetInt32(2) == 1;
            }

            const string sqlLockFamily = @"
                SELECT FAM_CODIGO, FAM_ACTIVO, FAM_ARCHIVADA
                  FROM RL_MR_FAMILIAS_FORMULARIO
                 WHERE FAM_ID = :familiaId
                 FOR UPDATE";
            string familiaCodigo;
            await using (var cmdLockFamily = CrearComando(sqlLockFamily, conn, trans))
            {
                cmdLockFamily.Parameters.Add(new OracleParameter("familiaId", familiaId));
                await using var readerFamily = await cmdLockFamily.ExecuteReaderAsync();
                if (!await readerFamily.ReadAsync())
                {
                    await trans.RollbackAsync();
                    return false;
                }

                familiaCodigo = readerFamily.GetString(0);
                if (readerFamily.GetInt32(1) != 1
                    || readerFamily.GetInt32(2) == 1
                    || vigente
                    || !estado.Equals("DRAFT", StringComparison.OrdinalIgnoreCase))
                {
                    await trans.RollbackAsync();
                    return false;
                }
            }

            const string sqlDependencies = @"
                SELECT
                    (SELECT COUNT(*) FROM RL_MR_EVALUACIONES_RIESGO WHERE EVA_VERSION_ID = :versionId),
                    (SELECT COUNT(*) FROM RL_MR_FORMULA_USOS WHERE FUS_VERSION_FORMULARIO_ID = :versionId)
                  FROM DUAL";
            await using (var cmdDependencies = CrearComando(sqlDependencies, conn, trans))
            {
                cmdDependencies.Parameters.Add(new OracleParameter("versionId", versionId));
                await using var readerDependencies = await cmdDependencies.ExecuteReaderAsync();
                if (await readerDependencies.ReadAsync())
                {
                    var evaluaciones = readerDependencies.GetInt32(0);
                    var usosFormula = readerDependencies.GetInt32(1);
                    if (evaluaciones > 0 || usosFormula > 0)
                    {
                        throw new InvalidOperationException(
                            "No se puede eliminar la versión porque tiene dependencias persistidas "
                            + $"({evaluaciones} evaluación(es), {usosFormula} uso(s) de fórmula). "
                            + "Conserve la versión para mantener la integridad histórica.");
                    }
                }
            }

            const string sqlDelete = @"
                DELETE FROM RL_MR_VERSIONES_FORMULARIO
                 WHERE VER_ID = :versionId
                   AND VER_VIGENTE = 0
                   AND VER_ESTADO = 'DRAFT'";
            await using var cmdDelete = CrearComando(sqlDelete, conn, trans);
            cmdDelete.Parameters.Add(new OracleParameter("versionId", versionId));
            if (await cmdDelete.ExecuteNonQueryAsync() != 1)
            {
                await trans.RollbackAsync();
                return false;
            }

            await _auditoriaRepository.RegistrarAsync(
                conn,
                trans,
                "RL_MR_VERSIONES_FORMULARIO",
                versionId.ToString(),
                "DELETE",
                SerializarEstadoVersion(versionId, familiaId, familiaCodigo, estado, false, "VERSION_DRAFT_DELETED"),
                null,
                null,
                null,
                null,
                ModuloAuditoria);

            await trans.CommitAsync();
            return true;
        }
        catch
        {
            await trans.RollbackAsync();
            throw;
        }
    }

    public async Task<List<VersionFormularioDto>> ListarHistorialVersionesFormularioAsync(string familiaCodigo)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();

        const string sql = @"
            SELECT v.VER_ID,
                   v.VER_FAMILIA_ID,
                   v.VER_CODIGO,
                   v.VER_VERSION,
                   v.VER_JSON,
                   v.VER_HASH,
                   v.VER_ESTADO,
                   v.VER_VIGENTE,
                   v.VER_FECHA_INICIO,
                   v.VER_FECHA_FIN,
                   v.VER_FECHA_CREACION,
                   v.VER_USR_CREACION
              FROM RL_MR_VERSIONES_FORMULARIO v
              JOIN RL_MR_FAMILIAS_FORMULARIO f
                ON f.FAM_ID = v.VER_FAMILIA_ID
             WHERE f.FAM_CODIGO = :familiaCodigo
             ORDER BY v.VER_VERSION DESC";

        await using var cmd = CrearComando(sql, conn);
        cmd.Parameters.Add(new OracleParameter("familiaCodigo", familiaCodigo));

        var lista = new List<VersionFormularioDto>();
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            lista.Add(MapearVersionFormulario(reader));
        }

        return lista;
    }

    public async Task<FamiliaFormularioDto?> ObtenerFamiliaFormularioPorIdAsync(long famId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync(cancellationToken);

        const string sql = @"
            SELECT f.FAM_ID,
                   f.FAM_CODIGO,
                   f.FAM_NOMBRE,
                   f.FAM_DESCRIPCION,
                   f.FAM_ACTIVO,
                   f.FAM_FECHA_CREACION,
                   f.FAM_PREDETERMINADA,
                   f.FAM_ARCHIVADA,
                   (SELECT COUNT(*) FROM RL_MR_VERSIONES_FORMULARIO v WHERE v.VER_FAMILIA_ID = f.FAM_ID) AS TOTAL_VERSIONES,
                   (SELECT COUNT(*) FROM RL_MR_VERSIONES_FORMULARIO v WHERE v.VER_FAMILIA_ID = f.FAM_ID AND v.VER_VIGENTE = 1) AS TIENE_VIGENTE
              FROM RL_MR_FAMILIAS_FORMULARIO f
             WHERE f.FAM_ID = :famId";

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        cmd.Parameters.Add(new OracleParameter("famId", famId));

        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        if (await reader.ReadAsync(cancellationToken))
        {
            return new FamiliaFormularioDto
            {
                FamId = reader.GetInt64(0),
                FamCodigo = reader.GetString(1),
                FamNombre = reader.GetString(2),
                FamDescripcion = reader.IsDBNull(3) ? null : reader.GetString(3),
                FamActivo = reader.GetInt32(4) == 1,
                 FamFechaCreacion = reader.GetDateTime(5),
                 FamPredeterminada = reader.GetInt32(6) == 1,
                 FamArchivada = reader.GetInt32(7) == 1,
                 TotalVersiones = Convert.ToInt32(reader.GetValue(8)),
                 TieneVersionVigente = Convert.ToInt32(reader.GetValue(9)) > 0
            };
        }

        return null;
    }

    public async Task<FamiliaFormularioDto?> ObtenerFamiliaFormularioPorCodigoAsync(string famCodigo)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();

        const string sql = @"
            SELECT f.FAM_ID,
                   f.FAM_CODIGO,
                   f.FAM_NOMBRE,
                   f.FAM_DESCRIPCION,
                   f.FAM_ACTIVO,
                   f.FAM_FECHA_CREACION,
                   f.FAM_PREDETERMINADA,
                   f.FAM_ARCHIVADA,
                   (SELECT COUNT(*) FROM RL_MR_VERSIONES_FORMULARIO v WHERE v.VER_FAMILIA_ID = f.FAM_ID) AS TOTAL_VERSIONES,
                   (SELECT COUNT(*) FROM RL_MR_VERSIONES_FORMULARIO v WHERE v.VER_FAMILIA_ID = f.FAM_ID AND v.VER_VIGENTE = 1) AS TIENE_VIGENTE
              FROM RL_MR_FAMILIAS_FORMULARIO f
             WHERE UPPER(f.FAM_CODIGO) = :famCodigo";

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        cmd.Parameters.Add(new OracleParameter("famCodigo", (famCodigo ?? string.Empty).Trim().ToUpperInvariant()));

        await using var reader = await cmd.ExecuteReaderAsync();
        if (await reader.ReadAsync())
        {
            return new FamiliaFormularioDto
            {
                FamId = reader.GetInt64(0),
                FamCodigo = reader.GetString(1),
                FamNombre = reader.GetString(2),
                FamDescripcion = reader.IsDBNull(3) ? null : reader.GetString(3),
                FamActivo = reader.GetInt32(4) == 1,
                 FamFechaCreacion = reader.GetDateTime(5),
                 FamPredeterminada = reader.GetInt32(6) == 1,
                 FamArchivada = reader.GetInt32(7) == 1,
                 TotalVersiones = Convert.ToInt32(reader.GetValue(8)),
                 TieneVersionVigente = Convert.ToInt32(reader.GetValue(9)) > 0
            };
        }

        return null;
    }

    public async Task<FamiliaPredeterminadaDto?> ObtenerFamiliaPredeterminadaAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync(cancellationToken);

        const string sql = @"
            SELECT f.FAM_ID,
                   f.FAM_CODIGO,
                   f.FAM_NOMBRE,
                   (SELECT COUNT(*)
                      FROM RL_MR_VERSIONES_FORMULARIO v
                     WHERE v.VER_FAMILIA_ID = f.FAM_ID
                       AND v.VER_ESTADO = 'PUBLISHED'
                       AND v.VER_VIGENTE = 1) AS VERSIONES_VIGENTES,
                   (SELECT MAX(v.VER_ID)
                      FROM RL_MR_VERSIONES_FORMULARIO v
                     WHERE v.VER_FAMILIA_ID = f.FAM_ID
                       AND v.VER_ESTADO = 'PUBLISHED'
                       AND v.VER_VIGENTE = 1) AS VERSION_ID,
                   (SELECT MAX(v.VER_CODIGO)
                      FROM RL_MR_VERSIONES_FORMULARIO v
                     WHERE v.VER_FAMILIA_ID = f.FAM_ID
                       AND v.VER_ESTADO = 'PUBLISHED'
                       AND v.VER_VIGENTE = 1) AS VERSION_CODIGO,
                   (SELECT MAX(v.VER_VERSION)
                      FROM RL_MR_VERSIONES_FORMULARIO v
                     WHERE v.VER_FAMILIA_ID = f.FAM_ID
                       AND v.VER_ESTADO = 'PUBLISHED'
                       AND v.VER_VIGENTE = 1) AS VERSION_NUMERO
              FROM RL_MR_FAMILIAS_FORMULARIO f
             WHERE f.FAM_PREDETERMINADA = 1
               AND f.FAM_ACTIVO = 1
               AND f.FAM_ARCHIVADA = 0";

        await using var cmd = CrearComando(sql, conn);
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        int versionesVigentes = Convert.ToInt32(reader.GetValue(3));
        return new FamiliaPredeterminadaDto
        {
            Configurada = true,
            FamiliaId = reader.GetInt64(0),
            FamiliaCodigo = reader.GetString(1),
            FamiliaNombre = reader.GetString(2),
            TieneVersionVigente = versionesVigentes == 1,
            VersionVigenteId = versionesVigentes == 1 && !reader.IsDBNull(4) ? reader.GetInt64(4) : null,
            VersionCodigo = versionesVigentes == 1 && !reader.IsDBNull(5) ? reader.GetString(5) : null,
            Version = versionesVigentes == 1 && !reader.IsDBNull(6) ? reader.GetInt32(6) : null
        };
    }

    public async Task<ResultadoFamiliaPredeterminada> EstablecerFamiliaPredeterminadaAsync(
        long famId,
        long usuarioId,
        string? ip)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var transaction = conn.BeginTransaction();

        try
        {
            const string sqlFamilia = @"
                SELECT FAM_CODIGO, FAM_NOMBRE, FAM_ACTIVO, FAM_PREDETERMINADA, FAM_ARCHIVADA
                  FROM RL_MR_FAMILIAS_FORMULARIO
                 WHERE FAM_ID = :famId
                 FOR UPDATE";

            string codigo;
            string nombre;
            bool activa;
            bool archivada;
            await using (var cmdFamilia = CrearComando(sqlFamilia, conn, transaction))
            {
                cmdFamilia.Parameters.Add(new OracleParameter("famId", famId));
                await using var reader = await cmdFamilia.ExecuteReaderAsync();
                if (!await reader.ReadAsync())
                {
                    await transaction.RollbackAsync();
                    return ResultadoFamiliaPredeterminada.NoExiste;
                }

                codigo = reader.GetString(0);
                nombre = reader.GetString(1);
                activa = reader.GetInt32(2) == 1;
                archivada = reader.GetInt32(4) == 1;
            }

            if (!activa || archivada)
            {
                await transaction.RollbackAsync();
                return ResultadoFamiliaPredeterminada.Inactiva;
            }

            const string sqlVersionVigente = @"
                SELECT COUNT(*)
                  FROM RL_MR_VERSIONES_FORMULARIO
                 WHERE VER_FAMILIA_ID = :famId
                   AND VER_ESTADO = 'PUBLISHED'
                   AND VER_VIGENTE = 1";
            await using (var cmdVersion = CrearComando(sqlVersionVigente, conn, transaction))
            {
                cmdVersion.Parameters.Add(new OracleParameter("famId", famId));
                if (Convert.ToInt32(await cmdVersion.ExecuteScalarAsync()) != 1)
                {
                    await transaction.RollbackAsync();
                    return ResultadoFamiliaPredeterminada.SinVersionVigente;
                }
            }

            string? codigoAnterior = null;
            long? idAnterior = null;
            const string sqlBloquearActual = @"
                SELECT FAM_ID, FAM_CODIGO
                  FROM RL_MR_FAMILIAS_FORMULARIO
                 WHERE FAM_PREDETERMINADA = 1
                 FOR UPDATE";
            await using (var cmdActual = CrearComando(sqlBloquearActual, conn, transaction))
            await using (var readerActual = await cmdActual.ExecuteReaderAsync())
            {
                if (await readerActual.ReadAsync())
                {
                    idAnterior = readerActual.GetInt64(0);
                    codigoAnterior = readerActual.GetString(1);
                }
            }

            const string sqlQuitar = @"
                UPDATE RL_MR_FAMILIAS_FORMULARIO
                   SET FAM_PREDETERMINADA = 0
                 WHERE FAM_PREDETERMINADA = 1";
            await using (var cmdQuitar = CrearComando(sqlQuitar, conn, transaction))
            {
                await cmdQuitar.ExecuteNonQueryAsync();
            }

            const string sqlEstablecer = @"
                UPDATE RL_MR_FAMILIAS_FORMULARIO
                   SET FAM_PREDETERMINADA = 1
                 WHERE FAM_ID = :famId
                   AND FAM_ACTIVO = 1
                   AND FAM_ARCHIVADA = 0";
            await using (var cmdEstablecer = CrearComando(sqlEstablecer, conn, transaction))
            {
                cmdEstablecer.Parameters.Add(new OracleParameter("famId", famId));
                if (await cmdEstablecer.ExecuteNonQueryAsync() != 1)
                {
                    await transaction.RollbackAsync();
                    return ResultadoFamiliaPredeterminada.NoExiste;
                }
            }

            await _auditoriaRepository.RegistrarAsync(
                conn,
                transaction,
                "RL_MR_FAMILIAS_FORMULARIO",
                famId.ToString(),
                "UPDATE",
                JsonSerializer.Serialize(new { FamiliaId = idAnterior, FamiliaCodigo = codigoAnterior, FamPredeterminada = idAnterior.HasValue }),
                JsonSerializer.Serialize(new { FamiliaId = famId, FamiliaCodigo = codigo, FamiliaNombre = nombre, FamPredeterminada = true }),
                usuarioId,
                null,
                ip,
                ModuloAuditoria);

            await transaction.CommitAsync();
            return ResultadoFamiliaPredeterminada.Exito;
        }
        catch (OracleException ex) when (ex.Number == 1)
        {
            await transaction.RollbackAsync();
            return ResultadoFamiliaPredeterminada.Conflicto;
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<long> CrearFamiliaFormularioAsync(string famCodigo, string famNombre, string? famDescripcion, bool famActivo)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();

        const string sqlSeq = "SELECT SEQ_RL_MR_FAMILIAS.NEXTVAL FROM DUAL";
        await using var cmdSeq = conn.CreateCommand();
        cmdSeq.CommandText = sqlSeq;
        long newId = Convert.ToInt64(await cmdSeq.ExecuteScalarAsync());

        const string sqlInsert = @"
            INSERT INTO RL_MR_FAMILIAS_FORMULARIO (
                FAM_ID, FAM_CODIGO, FAM_NOMBRE, FAM_DESCRIPCION, FAM_ACTIVO, FAM_FECHA_CREACION
            ) VALUES (
                :famId, :famCodigo, :famNombre, :famDescripcion, :famActivo, SYSDATE
            )";

        await using var cmdInsert = conn.CreateCommand();
        cmdInsert.CommandText = sqlInsert;
        cmdInsert.Parameters.Add(new OracleParameter("famId", newId));
        cmdInsert.Parameters.Add(new OracleParameter("famCodigo", (famCodigo ?? string.Empty).Trim().ToUpperInvariant()));
        cmdInsert.Parameters.Add(new OracleParameter("famNombre", (famNombre ?? string.Empty).Trim()));
        cmdInsert.Parameters.Add(new OracleParameter("famDescripcion", (object?)famDescripcion?.Trim() ?? DBNull.Value));
        cmdInsert.Parameters.Add(new OracleParameter("famActivo", famActivo ? 1 : 0));

        await cmdInsert.ExecuteNonQueryAsync();
        return newId;
    }

    public async Task<bool> ActualizarFamiliaFormularioAsync(long famId, string famNombre, string? famDescripcion, bool famActivo)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();

        const string sql = @"
            UPDATE RL_MR_FAMILIAS_FORMULARIO
             SET FAM_NOMBRE = :famNombre,
                   FAM_DESCRIPCION = :famDescripcion,
                   FAM_ACTIVO = :famActivo
             WHERE FAM_ID = :famId
               AND FAM_ARCHIVADA = 0
               AND (FAM_PREDETERMINADA = 0 OR :famActivoGuard = 1)";

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        cmd.Parameters.Add(new OracleParameter("famNombre", (famNombre ?? string.Empty).Trim()));
        cmd.Parameters.Add(new OracleParameter("famDescripcion", (object?)famDescripcion?.Trim() ?? DBNull.Value));
        cmd.Parameters.Add(new OracleParameter("famActivo", famActivo ? 1 : 0));
        cmd.Parameters.Add(new OracleParameter("famActivoGuard", famActivo ? 1 : 0));
        cmd.Parameters.Add(new OracleParameter("famId", famId));

        int rows = await cmd.ExecuteNonQueryAsync();
        return rows > 0;
    }

    public async Task<bool> DesactivarFamiliaFormularioAtomicoAsync(long famId)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var tx = await conn.BeginTransactionAsync();

        try
        {
            const string sqlLockFamilia = @"
                SELECT FAM_ACTIVO, FAM_PREDETERMINADA, FAM_ARCHIVADA
                  FROM RL_MR_FAMILIAS_FORMULARIO
                 WHERE FAM_ID = :famId
                 FOR UPDATE";
            await using (var cmdLock = conn.CreateCommand())
            {
                cmdLock.Transaction = (OracleTransaction)tx;
                cmdLock.CommandText = sqlLockFamilia;
                cmdLock.Parameters.Add(new OracleParameter("famId", famId));
                await using var readerFamilia = await cmdLock.ExecuteReaderAsync();
                if (!await readerFamilia.ReadAsync()
                    || readerFamilia.GetInt32(0) != 1
                    || readerFamilia.GetInt32(1) == 1
                    || readerFamilia.GetInt32(2) == 1)
                {
                    await tx.RollbackAsync();
                    return false;
                }
            }

            const string sqlCheckVigente = @"
                SELECT COUNT(*)
                  FROM RL_MR_VERSIONES_FORMULARIO
                 WHERE VER_FAMILIA_ID = :famId
                   AND VER_ESTADO = 'PUBLISHED'
                   AND VER_VIGENTE = 1";

            await using (var cmdCheck = conn.CreateCommand())
            {
                cmdCheck.Transaction = (OracleTransaction)tx;
                cmdCheck.CommandText = sqlCheckVigente;
                cmdCheck.Parameters.Add(new OracleParameter("famId", famId));

                int vigentes = Convert.ToInt32(await cmdCheck.ExecuteScalarAsync());
                if (vigentes > 0)
                {
                    await tx.RollbackAsync();
                    return false;
                }
            }

            const string sqlUpdate = @"
                UPDATE RL_MR_FAMILIAS_FORMULARIO
                   SET FAM_ACTIVO = 0
                 WHERE FAM_ID = :famId
                   AND FAM_ACTIVO = 1
                   AND FAM_ARCHIVADA = 0
                   AND FAM_PREDETERMINADA = 0";

            int rows;
            await using (var cmdUpdate = conn.CreateCommand())
            {
                cmdUpdate.Transaction = (OracleTransaction)tx;
                cmdUpdate.CommandText = sqlUpdate;
                cmdUpdate.Parameters.Add(new OracleParameter("famId", famId));

                rows = await cmdUpdate.ExecuteNonQueryAsync();
            }

            await tx.CommitAsync();
            return rows > 0;
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    }

    public async Task<EvaluacionRiesgoDto?> ObtenerEvaluacionAsync(long evaId)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();

        const string sql = @"
            SELECT e.EVA_ID,
                   e.EVA_RIESGO_ID,
                   e.EVA_VERSION_ID,
                   NVL(f.FLU_ESTADO, 'BORRADOR'),
                   e.EVA_DATOS_JSON,
                   e.EVA_CALCULOS_JSON,
                   p.PROY_VRI,
                   CAST(NULL AS NUMBER),
                   p.PROY_VRR,
                   e.EVA_FECHA_REGISTRO,
                   e.EVA_USR_REGISTRO,
                   e.EVA_VERSION_ROW,
                   e.EVA_ACTIVO
              FROM RL_MR_EVALUACIONES_RIESGO e
              LEFT JOIN RL_MR_PROYECCIONES_EVALUACION p
                ON p.PROY_EVALUACION_ID = e.EVA_ID
              LEFT JOIN (
                    SELECT FLU_EVALUACION_ID, FLU_ESTADO
                      FROM (
                            SELECT FLU_EVALUACION_ID,
                                   FLU_ESTADO,
                                   ROW_NUMBER() OVER (
                                       PARTITION BY FLU_EVALUACION_ID
                                       ORDER BY FLU_FECHA DESC, FLU_ID DESC
                                   ) RN
                              FROM RL_MR_FLUJOS_EVALUACION
                           )
                     WHERE RN = 1
              ) f
                ON f.FLU_EVALUACION_ID = e.EVA_ID
             WHERE e.EVA_ID = :evaId";

        await using var cmd = CrearComando(sql, conn);
        cmd.Parameters.Add(new OracleParameter("evaId", evaId));
        await using var reader = await cmd.ExecuteReaderAsync();
        return await reader.ReadAsync() ? MapearEvaluacion(reader) : null;
    }

    public async Task<EvaluacionesPaginadasDto> ListarEvaluacionesPaginadasAsync(
        ConsultaEvaluacionPaginadaDto filtro)
    {
        if (filtro.Pagina < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(filtro.Pagina));
        }

        if (filtro.RegistrosPorPagina < 1 || filtro.RegistrosPorPagina > 200)
        {
            throw new ArgumentOutOfRangeException(nameof(filtro.RegistrosPorPagina));
        }

        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();

        var whereSql = new StringBuilder(@"
             WHERE e.EVA_ACTIVO = 1");

        var parameters = new List<OracleParameter>();
        if (filtro.RiesgoId.HasValue)
        {
            whereSql.Append(" AND e.EVA_RIESGO_ID = :riesgoId");
            parameters.Add(new OracleParameter("riesgoId", filtro.RiesgoId.Value));
        }
        if (!string.IsNullOrWhiteSpace(filtro.Estado))
        {
            whereSql.Append(" AND NVL(f.FLU_ESTADO, 'BORRADOR') = :estado");
            parameters.Add(new OracleParameter("estado", filtro.Estado.Trim().ToUpperInvariant()));
        }
        if (!string.IsNullOrWhiteSpace(filtro.Area))
        {
            whereSql.Append(" AND p.PROY_AREA_PRINCIPAL = :area");
            parameters.Add(new OracleParameter("area", filtro.Area.Trim()));
        }
        if (!string.IsNullOrWhiteSpace(filtro.NivelResidual))
        {
            whereSql.Append(" AND p.PROY_NIVEL_RESIDUAL = :nivelResidual");
            parameters.Add(new OracleParameter("nivelResidual", filtro.NivelResidual.Trim()));
        }
        if (!string.IsNullOrWhiteSpace(filtro.Buscar))
        {
            string busqueda = $"%{filtro.Buscar.Trim().ToUpperInvariant()}%";
            whereSql.Append(@" AND (
                UPPER(r.RIE_CODIGO) LIKE :buscar
                OR UPPER(r.RIE_NOMBRE) LIKE :buscar
                OR UPPER(v.VER_CODIGO) LIKE :buscar
                OR TO_CHAR(e.EVA_ID) LIKE :buscar
            )");
            parameters.Add(new OracleParameter("buscar", busqueda));
        }

        const string joinsSql = @"
              FROM RL_MR_EVALUACIONES_RIESGO e
              JOIN RL_MR_RIESGOS r
                ON r.RIE_ID = e.EVA_RIESGO_ID
              JOIN RL_MR_VERSIONES_FORMULARIO v
                ON v.VER_ID = e.EVA_VERSION_ID
              LEFT JOIN RL_MR_PROYECCIONES_EVALUACION p
                ON p.PROY_EVALUACION_ID = e.EVA_ID
              LEFT JOIN (
                    SELECT FLU_EVALUACION_ID, FLU_ESTADO
                      FROM (
                            SELECT FLU_EVALUACION_ID,
                                   FLU_ESTADO,
                                   ROW_NUMBER() OVER (
                                       PARTITION BY FLU_EVALUACION_ID
                                       ORDER BY FLU_FECHA DESC, FLU_ID DESC
                                   ) RN
                              FROM RL_MR_FLUJOS_EVALUACION
                           )
                     WHERE RN = 1
              ) f
                ON f.FLU_EVALUACION_ID = e.EVA_ID";

        string countQuery = $@"
            SELECT COUNT(*)
            {joinsSql}
            {whereSql}";

        await using var cmdCount = CrearComando(countQuery, conn);
        foreach (OracleParameter parameter in parameters)
        {
            cmdCount.Parameters.Add(new OracleParameter(parameter.ParameterName, parameter.Value));
        }
        int totalRegistros = Convert.ToInt32(await cmdCount.ExecuteScalarAsync());

        int paginaEfectiva = PaginacionEvaluacionesHelper.CalcularPaginaEfectiva(
            totalRegistros,
            filtro.RegistrosPorPagina,
            filtro.Pagina);

        int offset = (paginaEfectiva - 1) * filtro.RegistrosPorPagina;
        string selectDataSql = $@"
            SELECT e.EVA_ID,
                   e.EVA_RIESGO_ID,
                   r.RIE_CODIGO,
                   r.RIE_NOMBRE,
                   e.EVA_VERSION_ID,
                   v.VER_CODIGO,
                   v.VER_VERSION,
                   NVL(f.FLU_ESTADO, 'BORRADOR') AS ESTADO,
                   p.PROY_VRI,
                   p.PROY_VRR,
                   p.PROY_NIVEL_RESIDUAL,
                   e.EVA_FECHA_REGISTRO
            {joinsSql}
            {whereSql}";

        string paginatedQuery = $@"
            SELECT *
              FROM (
                    SELECT q.*, ROWNUM NUMERO_FILA
                      FROM (
                            {selectDataSql}
                            {ConstruirOrdenEvaluaciones(filtro)}
                           ) q
                     WHERE ROWNUM <= :filaFinal
                   )
             WHERE NUMERO_FILA > :filaInicial";

        await using var cmd = CrearComando(paginatedQuery, conn);
        foreach (OracleParameter parameter in parameters)
        {
            cmd.Parameters.Add(new OracleParameter(parameter.ParameterName, parameter.Value));
        }
        cmd.Parameters.Add(new OracleParameter("filaFinal", offset + filtro.RegistrosPorPagina));
        cmd.Parameters.Add(new OracleParameter("filaInicial", offset));

        var lista = new List<EvaluacionRiesgoResumenDto>();
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            lista.Add(new EvaluacionRiesgoResumenDto
            {
                EvaId = reader.GetInt64(0),
                EvaRiesgoId = reader.GetInt64(1),
                RiesgoCodigo = reader.GetString(2),
                RiesgoNombre = TextoVisibleUtf8Normalizer.Normalizar(reader.GetString(3)),
                EvaVersionId = reader.GetInt64(4),
                VersionCodigo = reader.GetString(5),
                VersionNumero = reader.GetInt32(6),
                Estado = reader.GetString(7),
                Vri = reader.IsDBNull(8) ? null : Convert.ToInt32(reader.GetValue(8)),
                Vrr = reader.IsDBNull(9) ? null : Convert.ToInt32(reader.GetValue(9)),
                NivelResidual = reader.IsDBNull(10) ? null : reader.GetString(10),
                FechaEval = reader.GetDateTime(11)
            });
        }

        return new EvaluacionesPaginadasDto
        {
            Items = lista,
            Pagina = paginaEfectiva,
            RegistrosPorPagina = filtro.RegistrosPorPagina,
            TotalRegistros = totalRegistros
        };
    }

    public Task<EvaluacionesConsolidadasPaginadasDto> ListarEvaluacionesConsolidadasAsync(
        ConsultaEvaluacionesConsolidadasNormalizada filtro,
        long? familiaResueltaId,
        string? familiaResueltaCodigo,
        string? familiaResueltaNombre,
        bool sinFamiliaPredeterminada,
        CancellationToken cancellationToken = default) =>
        EjecutarConsultaEvaluacionesConsolidadasAsync(
            filtro,
            familiaResueltaId,
            familiaResueltaCodigo,
            familiaResueltaNombre,
            sinFamiliaPredeterminada,
            aplicarPaginacion: true,
            cancellationToken);

    public Task<EvaluacionesConsolidadasPaginadasDto> ListarEvaluacionesConsolidadasParaExportacionAsync(
        ConsultaEvaluacionesConsolidadasNormalizada filtro,
        long? familiaResueltaId,
        string? familiaResueltaCodigo,
        string? familiaResueltaNombre,
        bool sinFamiliaPredeterminada,
        CancellationToken cancellationToken = default) =>
        EjecutarConsultaEvaluacionesConsolidadasAsync(
            filtro,
            familiaResueltaId,
            familiaResueltaCodigo,
            familiaResueltaNombre,
            sinFamiliaPredeterminada,
            aplicarPaginacion: false,
            cancellationToken);

    private async Task<EvaluacionesConsolidadasPaginadasDto> EjecutarConsultaEvaluacionesConsolidadasAsync(
        ConsultaEvaluacionesConsolidadasNormalizada filtro,
        long? familiaResueltaId,
        string? familiaResueltaCodigo,
        string? familiaResueltaNombre,
        bool sinFamiliaPredeterminada,
        bool aplicarPaginacion,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync(cancellationToken);

        if (sinFamiliaPredeterminada)
        {
            EvaluacionesConsolidadasOpcionesDto? opcionesSinDefault = aplicarPaginacion && filtro.IncluirOpciones
                ? await CargarOpcionesEvaluacionesConsolidadasAsync(conn, null, sinFamiliaPredeterminada: true, cancellationToken)
                : null;

            return new EvaluacionesConsolidadasPaginadasDto
            {
                Items = new List<EvaluacionConsolidadaItemDto>(),
                Pagina = 1,
                RegistrosPorPagina = filtro.RegistrosPorPagina,
                TotalEvaluaciones = 0,
                TotalRiesgos = 0,
                ModoAplicado = filtro.Modo,
                FamiliaResueltaId = null,
                FamiliaResueltaCodigo = null,
                FamiliaResueltaNombre = null,
                SinFamiliaPredeterminada = true,
                VersionResueltaId = null,
                Opciones = opcionesSinDefault
            };
        }

        var whereSql = new StringBuilder(@"
             WHERE e.EVA_ACTIVO = 1");
        var parameters = new List<OracleParameter>();

        if (familiaResueltaId.HasValue)
        {
            whereSql.Append(" AND v.VER_FAMILIA_ID = :familiaId");
            parameters.Add(new OracleParameter("familiaId", familiaResueltaId.Value));
        }

        if (filtro.VersionId.HasValue)
        {
            whereSql.Append(" AND e.EVA_VERSION_ID = :versionId");
            parameters.Add(new OracleParameter("versionId", filtro.VersionId.Value));
        }

        if (filtro.RiesgoId.HasValue)
        {
            whereSql.Append(" AND e.EVA_RIESGO_ID = :riesgoId");
            parameters.Add(new OracleParameter("riesgoId", filtro.RiesgoId.Value));
        }

        if (filtro.RegistradorId.HasValue)
        {
            whereSql.Append(" AND e.EVA_USR_REGISTRO = :registradorId");
            parameters.Add(new OracleParameter("registradorId", filtro.RegistradorId.Value));
        }

        if (filtro.FechaRegistroDesdeInclusiva.HasValue)
        {
            whereSql.Append(" AND e.EVA_FECHA_REGISTRO >= :fechaDesde");
            parameters.Add(new OracleParameter("fechaDesde", OracleDbType.Date)
            {
                Value = filtro.FechaRegistroDesdeInclusiva.Value
            });
        }

        if (filtro.FechaRegistroHastaExclusiva.HasValue)
        {
            whereSql.Append(" AND e.EVA_FECHA_REGISTRO < :fechaHastaExclusiva");
            parameters.Add(new OracleParameter("fechaHastaExclusiva", OracleDbType.Date)
            {
                Value = filtro.FechaRegistroHastaExclusiva.Value
            });
        }

        if (!string.IsNullOrWhiteSpace(filtro.Estado))
        {
            whereSql.Append(" AND NVL(f.FLU_ESTADO, 'BORRADOR') = :estado");
            parameters.Add(new OracleParameter("estado", filtro.Estado));
        }

        if (!string.IsNullOrWhiteSpace(filtro.Buscar))
        {
            string busqueda = $"%{filtro.Buscar.ToUpperInvariant()}%";
            whereSql.Append(@" AND (
                UPPER(r.RIE_CODIGO) LIKE :buscar
                OR UPPER(r.RIE_NOMBRE) LIKE :buscar
                OR UPPER(fam.FAM_CODIGO) LIKE :buscar
                OR UPPER(fam.FAM_NOMBRE) LIKE :buscar
                OR UPPER(v.VER_CODIGO) LIKE :buscar
                OR UPPER(NVL(u.USR_NOMBRE, '') || ' ' || NVL(u.USR_APELLIDO, '')) LIKE :buscar
                OR UPPER(NVL(u.USR_EMAIL, '')) LIKE :buscar
                OR TO_CHAR(e.EVA_ID) LIKE :buscar
            )");
            parameters.Add(new OracleParameter("buscar", busqueda));
        }

        const string joinsSql = @"
              FROM RL_MR_EVALUACIONES_RIESGO e
              JOIN RL_MR_RIESGOS r
                ON r.RIE_ID = e.EVA_RIESGO_ID
              JOIN RL_MR_VERSIONES_FORMULARIO v
                ON v.VER_ID = e.EVA_VERSION_ID
              JOIN RL_MR_FAMILIAS_FORMULARIO fam
                ON fam.FAM_ID = v.VER_FAMILIA_ID
              LEFT JOIN RL_USUARIOS u
                ON u.USR_ID = e.EVA_USR_REGISTRO
              LEFT JOIN RL_MR_PROYECCIONES_EVALUACION p
                ON p.PROY_EVALUACION_ID = e.EVA_ID
              LEFT JOIN (
                    SELECT FLU_EVALUACION_ID, FLU_ESTADO
                      FROM (
                            SELECT FLU_EVALUACION_ID,
                                   FLU_ESTADO,
                                   ROW_NUMBER() OVER (
                                       PARTITION BY FLU_EVALUACION_ID
                                       ORDER BY FLU_FECHA DESC, FLU_ID DESC
                                   ) RN
                              FROM RL_MR_FLUJOS_EVALUACION
                           )
                     WHERE RN = 1
              ) f
                ON f.FLU_EVALUACION_ID = e.EVA_ID";

        string countQuery = $@"
            SELECT COUNT(*),
                   COUNT(DISTINCT e.EVA_RIESGO_ID),
                   NVL(SUM(CASE WHEN NVL(f.FLU_ESTADO, 'BORRADOR') = 'BORRADOR' THEN 1 ELSE 0 END), 0),
                   NVL(SUM(CASE WHEN NVL(f.FLU_ESTADO, 'BORRADOR') = 'EN_REVISION' THEN 1 ELSE 0 END), 0),
                   NVL(SUM(CASE WHEN NVL(f.FLU_ESTADO, 'BORRADOR') = 'APROBADA' THEN 1 ELSE 0 END), 0)
            {joinsSql}
            {whereSql}";

        int totalEvaluaciones = 0;
        int totalRiesgos = 0;
        int totalBorrador = 0;
        int totalEnRevision = 0;
        int totalAprobadas = 0;
        await using (var cmdCount = CrearComando(countQuery, conn))
        {
            ClonarParametros(parameters, cmdCount);
            await using var countReader = await cmdCount.ExecuteReaderAsync(cancellationToken);
            if (await countReader.ReadAsync(cancellationToken))
            {
                totalEvaluaciones = Convert.ToInt32(countReader.GetValue(0));
                totalRiesgos = Convert.ToInt32(countReader.GetValue(1));
                totalBorrador = Convert.ToInt32(countReader.GetValue(2));
                totalEnRevision = Convert.ToInt32(countReader.GetValue(3));
                totalAprobadas = Convert.ToInt32(countReader.GetValue(4));
            }
        }

        int paginaEfectiva = PaginacionEvaluacionesHelper.CalcularPaginaEfectiva(
            totalEvaluaciones,
            filtro.RegistrosPorPagina,
            filtro.Pagina);

        int offset = (paginaEfectiva - 1) * filtro.RegistrosPorPagina;
        string selectDataSql = $@"
            SELECT e.EVA_ID,
                   e.EVA_RIESGO_ID,
                   r.RIE_CODIGO,
                   r.RIE_NOMBRE,
                   fam.FAM_ID,
                   fam.FAM_CODIGO,
                   fam.FAM_NOMBRE,
                   fam.FAM_ACTIVO,
                   NVL(fam.FAM_ARCHIVADA, 0) AS FAM_ARCHIVADA,
                   e.EVA_VERSION_ID,
                   v.VER_CODIGO,
                   v.VER_VERSION,
                   v.VER_ESTADO,
                   v.VER_VIGENTE,
                   e.EVA_USR_REGISTRO,
                   TRIM(NVL(u.USR_NOMBRE, '') || ' ' || NVL(u.USR_APELLIDO, '')) AS REGISTRADOR_NOMBRE,
                   u.USR_EMAIL,
                   NVL(f.FLU_ESTADO, 'BORRADOR') AS ESTADO,
                   e.EVA_FECHA_REGISTRO,
                   CASE WHEN p.PROY_EVALUACION_ID IS NOT NULL THEN 1 ELSE 0 END AS TIENE_PROYECCION,
                   p.PROY_VRI,
                   p.PROY_VRR,
                   p.PROY_NIVEL_RESIDUAL
            {joinsSql}
            {whereSql}";

        string orderBySql = ConstruirOrdenEvaluacionesConsolidadas(filtro);
        string query = aplicarPaginacion
            ? $@"
            SELECT *
              FROM (
                    SELECT q.*, ROWNUM NUMERO_FILA
                      FROM (
                            {selectDataSql}
                            {orderBySql}
                           ) q
                     WHERE ROWNUM <= :filaFinal
                   )
             WHERE NUMERO_FILA > :filaInicial"
            : $@"
            {selectDataSql}
            {orderBySql}";

        var items = new List<EvaluacionConsolidadaItemDto>();
        await using (var cmd = CrearComando(query, conn))
        {
            ClonarParametros(parameters, cmd);
            if (aplicarPaginacion)
            {
                cmd.Parameters.Add(new OracleParameter("filaFinal", offset + filtro.RegistrosPorPagina));
                cmd.Parameters.Add(new OracleParameter("filaInicial", offset));
            }

            await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                long registradorId = reader.GetInt64(14);
                string? nombreRaw = reader.IsDBNull(15) ? null : reader.GetString(15);
                string? emailRaw = reader.IsDBNull(16) ? null : reader.GetString(16);
                string registradorNombre = !string.IsNullOrWhiteSpace(nombreRaw)
                    ? TextoVisibleUtf8Normalizer.Normalizar(nombreRaw.Trim())
                    : (!string.IsNullOrWhiteSpace(emailRaw)
                        ? emailRaw.Trim()
                        : $"Usuario #{registradorId}");

                items.Add(new EvaluacionConsolidadaItemDto
                {
                    EvaId = reader.GetInt64(0),
                    EvaRiesgoId = reader.GetInt64(1),
                    RiesgoCodigo = reader.GetString(2),
                    RiesgoNombre = TextoVisibleUtf8Normalizer.Normalizar(reader.GetString(3)),
                    FamiliaId = reader.GetInt64(4),
                    FamiliaCodigo = reader.GetString(5),
                    FamiliaNombre = TextoVisibleUtf8Normalizer.Normalizar(reader.GetString(6)),
                    FamiliaActiva = Convert.ToInt32(reader.GetValue(7)) == 1,
                    FamiliaArchivada = Convert.ToInt32(reader.GetValue(8)) == 1,
                    EvaVersionId = reader.GetInt64(9),
                    VersionCodigo = reader.GetString(10),
                    VersionNumero = reader.GetInt32(11),
                    VersionEstado = reader.GetString(12),
                    VersionVigente = Convert.ToInt32(reader.GetValue(13)) == 1,
                    RegistradorId = registradorId,
                    RegistradorNombre = registradorNombre,
                    RegistradorEmail = string.IsNullOrWhiteSpace(emailRaw) ? null : emailRaw.Trim(),
                    Estado = reader.GetString(17),
                    FechaRegistro = reader.GetDateTime(18),
                    TieneProyeccion = Convert.ToInt32(reader.GetValue(19)) == 1,
                    Vri = reader.IsDBNull(20) ? null : Convert.ToInt32(reader.GetValue(20)),
                    Vrr = reader.IsDBNull(21) ? null : Convert.ToInt32(reader.GetValue(21)),
                    NivelResidual = reader.IsDBNull(22) ? null : reader.GetString(22)
                });
            }
        }

        EvaluacionesConsolidadasOpcionesDto? opciones = aplicarPaginacion && filtro.IncluirOpciones
            ? await CargarOpcionesEvaluacionesConsolidadasAsync(conn, familiaResueltaId, sinFamiliaPredeterminada: false, cancellationToken)
            : null;

        return new EvaluacionesConsolidadasPaginadasDto
        {
            Items = items,
            Pagina = paginaEfectiva,
            RegistrosPorPagina = filtro.RegistrosPorPagina,
            TotalEvaluaciones = totalEvaluaciones,
            TotalRiesgos = totalRiesgos,
            TotalBorrador = totalBorrador,
            TotalEnRevision = totalEnRevision,
            TotalAprobadas = totalAprobadas,
            ModoAplicado = filtro.Modo,
            FamiliaResueltaId = familiaResueltaId,
            FamiliaResueltaCodigo = familiaResueltaCodigo,
            FamiliaResueltaNombre = familiaResueltaNombre is null
                ? null
                : TextoVisibleUtf8Normalizer.Normalizar(familiaResueltaNombre),
            SinFamiliaPredeterminada = false,
            VersionResueltaId = filtro.VersionId,
            Opciones = opciones
        };
    }

    private static void ClonarParametros(IEnumerable<OracleParameter> origen, OracleCommand destino)
    {
        foreach (OracleParameter parameter in origen)
        {
            var copia = new OracleParameter(parameter.ParameterName, parameter.OracleDbType)
            {
                Value = parameter.Value
            };
            destino.Parameters.Add(copia);
        }
    }

    private async Task<EvaluacionesConsolidadasOpcionesDto> CargarOpcionesEvaluacionesConsolidadasAsync(
        OracleConnection conn,
        long? familiaResueltaId,
        bool sinFamiliaPredeterminada,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var opciones = new EvaluacionesConsolidadasOpcionesDto();

        const string sqlFamilias = @"
            SELECT fam.FAM_ID,
                   fam.FAM_CODIGO,
                   fam.FAM_NOMBRE,
                   fam.FAM_ACTIVO,
                   NVL(fam.FAM_ARCHIVADA, 0) AS FAM_ARCHIVADA,
                   NVL(fam.FAM_PREDETERMINADA, 0) AS FAM_PREDETERMINADA,
                   COUNT(e.EVA_ID) AS TOTAL_EVALUACIONES
              FROM RL_MR_FAMILIAS_FORMULARIO fam
              LEFT JOIN RL_MR_VERSIONES_FORMULARIO v
                ON v.VER_FAMILIA_ID = fam.FAM_ID
              LEFT JOIN RL_MR_EVALUACIONES_RIESGO e
                ON e.EVA_VERSION_ID = v.VER_ID
               AND e.EVA_ACTIVO = 1
             GROUP BY fam.FAM_ID, fam.FAM_CODIGO, fam.FAM_NOMBRE, fam.FAM_ACTIVO, fam.FAM_ARCHIVADA, fam.FAM_PREDETERMINADA
             ORDER BY NVL(fam.FAM_PREDETERMINADA, 0) DESC, fam.FAM_ACTIVO DESC, fam.FAM_CODIGO ASC";

        await using (var cmdFam = CrearComando(sqlFamilias, conn))
        await using (var rFam = await cmdFam.ExecuteReaderAsync(cancellationToken))
        {
            while (await rFam.ReadAsync(cancellationToken))
            {
                opciones.Familias.Add(new FamiliaOpcionConsolidadaDto
                {
                    FamiliaId = rFam.GetInt64(0),
                    Codigo = rFam.GetString(1),
                    Nombre = TextoVisibleUtf8Normalizer.Normalizar(rFam.GetString(2)),
                    Activa = Convert.ToInt32(rFam.GetValue(3)) == 1,
                    Archivada = Convert.ToInt32(rFam.GetValue(4)) == 1,
                    Predeterminada = Convert.ToInt32(rFam.GetValue(5)) == 1,
                    TotalEvaluaciones = Convert.ToInt32(rFam.GetValue(6))
                });
            }
        }

        if (sinFamiliaPredeterminada)
        {
            return opciones;
        }

        string sqlVersiones = familiaResueltaId.HasValue
            ? @"
                SELECT v.VER_ID,
                       v.VER_FAMILIA_ID,
                       v.VER_CODIGO,
                       v.VER_VERSION,
                       v.VER_ESTADO,
                       v.VER_VIGENTE,
                       NVL(ev.TOTAL_EVALUACIONES, 0) AS TOTAL_EVALUACIONES,
                       v.VER_JSON,
                       CASE WHEN EXISTS (
                           SELECT 1
                             FROM RL_MR_FORMULA_USOS fu
                            WHERE fu.FUS_VERSION_FORMULARIO_ID = v.VER_ID
                       ) THEN 1 ELSE 0 END AS TIENE_FORMULAS_GOBERNADAS
                  FROM RL_MR_VERSIONES_FORMULARIO v
                  LEFT JOIN (
                      SELECT e.EVA_VERSION_ID, COUNT(*) AS TOTAL_EVALUACIONES
                        FROM RL_MR_EVALUACIONES_RIESGO e
                       WHERE e.EVA_ACTIVO = 1
                       GROUP BY e.EVA_VERSION_ID
                  ) ev ON ev.EVA_VERSION_ID = v.VER_ID
                 WHERE v.VER_FAMILIA_ID = :familiaId
                 ORDER BY v.VER_VERSION DESC, v.VER_ID DESC"
            : @"
                SELECT v.VER_ID,
                       v.VER_FAMILIA_ID,
                       v.VER_CODIGO,
                       v.VER_VERSION,
                       v.VER_ESTADO,
                       v.VER_VIGENTE,
                       NVL(ev.TOTAL_EVALUACIONES, 0) AS TOTAL_EVALUACIONES,
                       v.VER_JSON,
                       CASE WHEN EXISTS (
                           SELECT 1
                             FROM RL_MR_FORMULA_USOS fu
                            WHERE fu.FUS_VERSION_FORMULARIO_ID = v.VER_ID
                       ) THEN 1 ELSE 0 END AS TIENE_FORMULAS_GOBERNADAS
                  FROM RL_MR_VERSIONES_FORMULARIO v
                  JOIN RL_MR_FAMILIAS_FORMULARIO fam
                    ON fam.FAM_ID = v.VER_FAMILIA_ID
                  LEFT JOIN (
                      SELECT e.EVA_VERSION_ID, COUNT(*) AS TOTAL_EVALUACIONES
                        FROM RL_MR_EVALUACIONES_RIESGO e
                       WHERE e.EVA_ACTIVO = 1
                       GROUP BY e.EVA_VERSION_ID
                  ) ev ON ev.EVA_VERSION_ID = v.VER_ID
                 ORDER BY fam.FAM_CODIGO ASC, v.VER_VERSION DESC, v.VER_ID DESC";

        await using (var cmdVer = CrearComando(sqlVersiones, conn))
        {
            if (familiaResueltaId.HasValue)
            {
                cmdVer.Parameters.Add(new OracleParameter("familiaId", familiaResueltaId.Value));
            }

            await using var rVer = await cmdVer.ExecuteReaderAsync(cancellationToken);
            while (await rVer.ReadAsync(cancellationToken))
            {
                object definitionValue = rVer.IsDBNull(7) ? string.Empty : rVer.GetValue(7);
                string definitionJson = definitionValue is Oracle.ManagedDataAccess.Types.OracleClob clob
                    ? clob.Value
                    : definitionValue.ToString() ?? string.Empty;
                bool hasGovernedBindings = Convert.ToInt32(rVer.GetValue(8)) == 1;
                EvaluationCalculationMode calculationMode = EvaluationCalculationContractClassifier
                    .Classify(definitionJson, hasGovernedBindings)
                    .Mode;

                opciones.Versiones.Add(new VersionOpcionConsolidadaDto
                {
                    VerId = rVer.GetInt64(0),
                    FamiliaId = rVer.GetInt64(1),
                    Codigo = rVer.GetString(2),
                    VersionNumero = rVer.GetInt32(3),
                    Estado = rVer.GetString(4),
                    Vigente = Convert.ToInt32(rVer.GetValue(5)) == 1,
                    TotalEvaluaciones = Convert.ToInt32(rVer.GetValue(6)),
                    IncluyeIndicadoresCalculoInstitucional = calculationMode == EvaluationCalculationMode.InstitucionalLegacy
                });
            }
        }

        string sqlRegistradores = familiaResueltaId.HasValue
            ? @"
                SELECT e.EVA_USR_REGISTRO,
                       TRIM(NVL(u.USR_NOMBRE, '') || ' ' || NVL(u.USR_APELLIDO, '')) AS REGISTRADOR_NOMBRE
                  FROM RL_MR_EVALUACIONES_RIESGO e
                  JOIN RL_MR_VERSIONES_FORMULARIO v
                    ON v.VER_ID = e.EVA_VERSION_ID
                  LEFT JOIN RL_USUARIOS u
                    ON u.USR_ID = e.EVA_USR_REGISTRO
                 WHERE e.EVA_ACTIVO = 1
                   AND v.VER_FAMILIA_ID = :familiaId
                 GROUP BY e.EVA_USR_REGISTRO, TRIM(NVL(u.USR_NOMBRE, '') || ' ' || NVL(u.USR_APELLIDO, ''))
                 ORDER BY NVL(TRIM(NVL(u.USR_NOMBRE, '') || ' ' || NVL(u.USR_APELLIDO, '')), 'Usuario #' || TO_CHAR(e.EVA_USR_REGISTRO)) ASC, e.EVA_USR_REGISTRO ASC"
            : @"
                SELECT e.EVA_USR_REGISTRO,
                       TRIM(NVL(u.USR_NOMBRE, '') || ' ' || NVL(u.USR_APELLIDO, '')) AS REGISTRADOR_NOMBRE
                  FROM RL_MR_EVALUACIONES_RIESGO e
                  LEFT JOIN RL_USUARIOS u
                    ON u.USR_ID = e.EVA_USR_REGISTRO
                 WHERE e.EVA_ACTIVO = 1
                 GROUP BY e.EVA_USR_REGISTRO, TRIM(NVL(u.USR_NOMBRE, '') || ' ' || NVL(u.USR_APELLIDO, ''))
                 ORDER BY NVL(TRIM(NVL(u.USR_NOMBRE, '') || ' ' || NVL(u.USR_APELLIDO, '')), 'Usuario #' || TO_CHAR(e.EVA_USR_REGISTRO)) ASC, e.EVA_USR_REGISTRO ASC";

        await using (var cmdReg = CrearComando(sqlRegistradores, conn))
        {
            if (familiaResueltaId.HasValue)
            {
                cmdReg.Parameters.Add(new OracleParameter("familiaId", familiaResueltaId.Value));
            }

            await using var rReg = await cmdReg.ExecuteReaderAsync(cancellationToken);
            while (await rReg.ReadAsync(cancellationToken))
            {
                long regId = rReg.GetInt64(0);
                string? nombreRaw = rReg.IsDBNull(1) ? null : rReg.GetString(1);
                string nombre = !string.IsNullOrWhiteSpace(nombreRaw)
                    ? TextoVisibleUtf8Normalizer.Normalizar(nombreRaw.Trim())
                    : $"Usuario #{regId}";

                opciones.Registradores.Add(new RegistradorOpcionConsolidadaDto
                {
                    RegistradorId = regId,
                    Nombre = nombre
                });
            }
        }

        return opciones;
    }

    public async Task<long> CrearEvaluacionAsync(EvaluacionRiesgoDto dto, long usuarioId, string? ip)
    {
        ValidarDatosEvaluacion(dto);

        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var trans = conn.BeginTransaction();

        try
        {
            // Evaluation creation makes a version/catalog dependency durable.
            // This compatible lock prevents it racing a global catalog retire,
            // while still allowing independent dependency writers concurrently.
            await CatalogWorkflowSchema.LockCatalogDependencyWritesAsync(conn, trans);

            ReglaCalculoResuelta? regla = await ResolverReglaVersionFormularioAsync(
                conn,
                trans,
                dto.EvaVersionId,
                exigirVigente: true);
            string definicionVersion = await ObtenerJsonVersionAsync(conn, trans, dto.EvaVersionId);
            string calculosJson = regla is null
                ? dto.EvaDataCalcJson
                : IncorporarMetadatosRegla(
                    dto.EvaDataCalcJson,
                    regla.Codigo,
                    regla.Version,
                    regla.AlgoritmoId);
            long evaluacionId = await ObtenerSiguienteSecuenciaAsync(conn, trans, "SEQ_RL_MR_EVALUACIONES");
            ProyeccionEvaluacion? proyeccion = IntentarConstruirProyeccion(dto, definicionVersion);
            string codigoRiesgo = await ObtenerCodigoRiesgoAsync(conn, trans, dto.EvaRiesgoId);

            const string sqlInsert = @"
                INSERT INTO RL_MR_EVALUACIONES_RIESGO (
                    EVA_ID,
                    EVA_RIESGO_ID,
                    EVA_VERSION_ID,
                    EVA_DATOS_JSON,
                    EVA_CALCULOS_JSON,
                    EVA_FECHA_REGISTRO,
                    EVA_USR_REGISTRO,
                    EVA_VERSION_ROW,
                    EVA_ACTIVO
                ) VALUES (
                    :evaId,
                    :riesgoId,
                    :versionId,
                    :dataJson,
                    :dataCalcJson,
                    SYSDATE,
                    :usuarioId,
                    1,
                    1
                )";

            await using var cmdInsert = CrearComando(sqlInsert, conn, trans);
            cmdInsert.Parameters.Add(new OracleParameter("evaId", evaluacionId));
            cmdInsert.Parameters.Add(new OracleParameter("riesgoId", dto.EvaRiesgoId));
            cmdInsert.Parameters.Add(new OracleParameter("versionId", dto.EvaVersionId));
            cmdInsert.Parameters.Add(new OracleParameter("dataJson", OracleDbType.Clob) { Value = dto.EvaDataJson });
            cmdInsert.Parameters.Add(new OracleParameter("dataCalcJson", OracleDbType.Clob) { Value = calculosJson });
            cmdInsert.Parameters.Add(new OracleParameter("usuarioId", usuarioId));
            await cmdInsert.ExecuteNonQueryAsync();

            if (proyeccion is not null)
            {
                await InsertarProyeccionAsync(conn, trans, evaluacionId, codigoRiesgo, proyeccion, "BORRADOR");
            }
            await InsertarFlujoAsync(conn, trans, evaluacionId, "BORRADOR", "Creación inicial", usuarioId);
            await _auditoriaRepository.RegistrarAsync(
                conn,
                trans,
                "RL_MR_EVALUACIONES_RIESGO",
                evaluacionId.ToString(),
                "INSERT",
                null,
                JsonSerializer.Serialize(new
                {
                    dto.EvaRiesgoId,
                    dto.EvaVersionId,
                    Datos = dto.EvaDataJson,
                    Calculos = calculosJson
                }),
                usuarioId,
                null,
                ip,
                ModuloAuditoria);

            await trans.CommitAsync();
            return evaluacionId;
        }
        catch
        {
            await trans.RollbackAsync();
            throw;
        }
    }

    public async Task<bool> ActualizarEvaluacionAsync(EvaluacionRiesgoDto dto, long usuarioId, string? ip)
    {
        ValidarDatosEvaluacion(dto);

        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var trans = conn.BeginTransaction();

        try
        {
            const string sqlSelect = @"
                SELECT e.EVA_DATOS_JSON,
                       e.EVA_VERSION_ROW,
                       e.EVA_VERSION_ID
                  FROM RL_MR_EVALUACIONES_RIESGO e
                 WHERE e.EVA_ID = :evaId
                   AND e.EVA_ACTIVO = 1
                 FOR UPDATE";

            await using var cmdSelect = CrearComando(sqlSelect, conn, trans);
            cmdSelect.Parameters.Add(new OracleParameter("evaId", dto.EvaId));

            string jsonAnterior;
            int versionRowActual;
            long versionFormularioId;
            await using (var reader = await cmdSelect.ExecuteReaderAsync())
            {
                if (!await reader.ReadAsync())
                {
                    await trans.RollbackAsync();
                    return false;
                }
                jsonAnterior = reader.GetString(0);
                versionRowActual = reader.GetInt32(1);
                versionFormularioId = reader.GetInt64(2);
            }

            string estadoPersistido = await ObtenerEstadoActualAsync(conn, trans, dto.EvaId);
            if (!string.Equals(estadoPersistido, "BORRADOR", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"No se permite modificar una evaluación en estado '{estadoPersistido}'. Solo se permite editar evaluaciones en estado BORRADOR.");
            }

            if (versionRowActual != dto.EvaVersionRow)
            {
                throw new DBConcurrencyException($"Conflicto de modificación concurrente en la evaluación {dto.EvaId}.");
            }

            ReglaCalculoResuelta? regla = await ResolverReglaVersionFormularioAsync(
                conn,
                trans,
                versionFormularioId,
                exigirVigente: false);
            string definicionVersion = await ObtenerJsonVersionAsync(conn, trans, versionFormularioId);
            string calculosJson = regla is null
                ? dto.EvaDataCalcJson
                : IncorporarMetadatosRegla(
                    dto.EvaDataCalcJson,
                    regla.Codigo,
                    regla.Version,
                    regla.AlgoritmoId);

            const string sqlUpdate = @"
                UPDATE RL_MR_EVALUACIONES_RIESGO
                   SET EVA_DATOS_JSON = :dataJson,
                       EVA_CALCULOS_JSON = :dataCalcJson,
                       EVA_VERSION_ROW = :nuevaVersionRow
                 WHERE EVA_ID = :evaId
                   AND EVA_VERSION_ROW = :versionRow
                   AND EVA_ACTIVO = 1";

            await using var cmdUpdate = CrearComando(sqlUpdate, conn, trans);
            cmdUpdate.Parameters.Add(new OracleParameter("dataJson", OracleDbType.Clob) { Value = dto.EvaDataJson });
            cmdUpdate.Parameters.Add(new OracleParameter("dataCalcJson", OracleDbType.Clob) { Value = calculosJson });
            cmdUpdate.Parameters.Add(new OracleParameter("nuevaVersionRow", versionRowActual + 1));
            cmdUpdate.Parameters.Add(new OracleParameter("evaId", dto.EvaId));
            cmdUpdate.Parameters.Add(new OracleParameter("versionRow", versionRowActual));
            if (await cmdUpdate.ExecuteNonQueryAsync() != 1)
            {
                throw new DBConcurrencyException($"No se pudo actualizar la evaluación {dto.EvaId} por un conflicto de concurrencia.");
            }

            ProyeccionEvaluacion? proyeccion = IntentarConstruirProyeccion(dto, definicionVersion);
            if (proyeccion is null)
            {
                await EliminarProyeccionAsync(conn, trans, dto.EvaId);
            }
            else
            {
                int actualizadas = await ActualizarProyeccionAsync(conn, trans, dto.EvaId, proyeccion);
                if (actualizadas == 0)
                {
                    string codigoRiesgo = await ObtenerCodigoRiesgoAsync(conn, trans, dto.EvaRiesgoId);
                    await InsertarProyeccionAsync(conn, trans, dto.EvaId, codigoRiesgo, proyeccion, "BORRADOR");
                }
                else if (actualizadas != 1)
                {
                    throw new InvalidOperationException($"La evaluación {dto.EvaId} debe tener exactamente una proyección; se actualizaron {actualizadas}.");
                }
            }

            await _auditoriaRepository.RegistrarAsync(
                conn,
                trans,
                "RL_MR_EVALUACIONES_RIESGO",
                dto.EvaId.ToString(),
                "UPDATE",
                JsonSerializer.Serialize(new
                {
                    Datos = jsonAnterior,
                    VersionRow = versionRowActual
                }),
                JsonSerializer.Serialize(new
                {
                    Datos = dto.EvaDataJson,
                    Calculos = calculosJson,
                    VersionRow = versionRowActual + 1
                }),
                usuarioId,
                null,
                ip,
                ModuloAuditoria);

            await trans.CommitAsync();
            return true;
        }
        catch
        {
            await trans.RollbackAsync();
            throw;
        }
    }

    public async Task<bool> TransicionarEstadoEvaluacionAsync(
        long evaId,
        string nuevoEstado,
        string? motivo,
        long usuarioId,
        string? ip)
    {
        string estado = nuevoEstado.Trim().ToUpperInvariant();
        if (!EvaluacionWorkflow.EsEstadoCanonico(estado))
        {
            throw new ArgumentException($"Estado de evaluación no permitido: {nuevoEstado}.", nameof(nuevoEstado));
        }

        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var trans = conn.BeginTransaction();

        try
        {
            const string sqlLock = @"
                SELECT EVA_ID
                  FROM RL_MR_EVALUACIONES_RIESGO
                 WHERE EVA_ID = :evaId
                   AND EVA_ACTIVO = 1
                 FOR UPDATE";

            await using var cmdLock = CrearComando(sqlLock, conn, trans);
            cmdLock.Parameters.Add(new OracleParameter("evaId", evaId));
            if (await cmdLock.ExecuteScalarAsync() is null)
            {
                await trans.RollbackAsync();
                return false;
            }

            string anterior = await ObtenerEstadoActualAsync(conn, trans, evaId);

            const string sqlProyeccion = @"
                UPDATE RL_MR_PROYECCIONES_EVALUACION
                   SET PROY_ESTADO_EVALUACION = :estado
                 WHERE PROY_EVALUACION_ID = :evaId";

            await using var cmdProyeccion = CrearComando(sqlProyeccion, conn, trans);
            cmdProyeccion.Parameters.Add(new OracleParameter("estado", estado));
            cmdProyeccion.Parameters.Add(new OracleParameter("evaId", evaId));
            int proyeccionesActualizadas = await cmdProyeccion.ExecuteNonQueryAsync();
            if (proyeccionesActualizadas > 1)
            {
                throw new InvalidOperationException($"La evaluación {evaId} contiene más de una proyección.");
            }

            await InsertarFlujoAsync(conn, trans, evaId, estado, motivo, usuarioId);
            await _auditoriaRepository.RegistrarAsync(
                conn, trans, "RL_MR_EVALUACIONES_RIESGO", evaId.ToString(), "UPDATE",
                JsonSerializer.Serialize(new { Estado = anterior }),
                JsonSerializer.Serialize(new { Estado = estado, Motivo = motivo }),
                usuarioId, null, ip, ModuloAuditoria);
            await trans.CommitAsync();
            return true;
        }
        catch
        {
            await trans.RollbackAsync();
            throw;
        }
    }

    public async Task<List<FlujoEvaluacionDto>> ObtenerFlujosEvaluacionAsync(long evaId)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        const string sql = @"SELECT FLU_ID, FLU_EVALUACION_ID, FLU_ESTADO, FLU_MOTIVO, FLU_USR_ID, FLU_FECHA
                               FROM RL_MR_FLUJOS_EVALUACION WHERE FLU_EVALUACION_ID = :evaId
                              ORDER BY FLU_FECHA DESC, FLU_ID DESC";
        await using var cmd = CrearComando(sql, conn);
        cmd.Parameters.Add(new OracleParameter("evaId", evaId));
        var lista = new List<FlujoEvaluacionDto>();
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            lista.Add(new FlujoEvaluacionDto { FluId = reader.GetInt64(0), FluEvaluacionId = reader.GetInt64(1), FluEstado = reader.GetString(2), FluMotivo = reader.IsDBNull(3) ? null : reader.GetString(3), FluUsrId = reader.GetInt64(4), FluFecha = reader.GetDateTime(5) });
        }
        return lista;
    }

    public async Task<long> RegistrarEvidenciaFisicaAsync(EvidenciaRegistroDto dto, long usuarioId)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        long evidenciaId = await ObtenerSiguienteSecuenciaAsync(conn, transaction: null, "SEQ_RL_MR_EVIDENCIAS");

        const string sql = @"
            INSERT INTO RL_MR_EVIDENCIAS (
                EVI_ID,
                EVI_NOMBRE_ARCHIVO,
                EVI_EXTENSION,
                EVI_TAMANO,
                EVI_HASH,
                EVI_RUTA,
                EVI_USR_CREACION
            ) VALUES (
                :evidenciaId,
                :nombre,
                :extension,
                :tamano,
                :hash,
                :ruta,
                :usuarioId
            )";

        await using var cmd = CrearComando(sql, conn);
        cmd.Parameters.Add(new OracleParameter("evidenciaId", evidenciaId));
        cmd.Parameters.Add(new OracleParameter("nombre", dto.EviNombreArchivo));
        cmd.Parameters.Add(new OracleParameter("extension", dto.EviExtension));
        cmd.Parameters.Add(new OracleParameter("tamano", dto.EviTamano));
        cmd.Parameters.Add(new OracleParameter("hash", dto.EviHash));
        cmd.Parameters.Add(new OracleParameter("ruta", dto.EviRuta));
        cmd.Parameters.Add(new OracleParameter("usuarioId", usuarioId));
        await cmd.ExecuteNonQueryAsync();
        return evidenciaId;
    }

    public async Task<EvidenciaDto?> ObtenerEvidenciaFisicaAsync(long evidenciaId)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();

        const string sql = @"
            SELECT EVI_ID,
                   EVI_NOMBRE_ARCHIVO,
                   EVI_EXTENSION,
                   EVI_TAMANO,
                   EVI_HASH,
                   EVI_RUTA,
                   EVI_USR_CREACION,
                   EVI_FECHA_CREACION
              FROM RL_MR_EVIDENCIAS
             WHERE EVI_ID = :evidenciaId";

        await using var cmd = CrearComando(sql, conn);
        cmd.Parameters.Add(new OracleParameter("evidenciaId", evidenciaId));
        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            return null;
        }

        return new EvidenciaDto
        {
            EviId = reader.GetInt64(0),
            EviNombreArchivo = reader.GetString(1),
            EviExtension = reader.GetString(2),
            EviTamano = reader.GetInt64(3),
            EviHash = reader.GetString(4),
            EviRuta = reader.GetString(5),
            EviUsrCreacion = reader.GetInt64(6),
            EviFechaCreacion = reader.GetDateTime(7)
        };
    }

    public async Task<bool> VincularEvidenciaAsync(VincularEvidenciaDto dto, long usuarioId, string? ip)
    {
        string sqlEntidad = ObtenerConsultaEntidadEvidencia(dto.TipoEntidad);
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var trans = conn.BeginTransaction();

        try
        {
            await using (var cmdEvidencia = CrearComando("SELECT EVI_ID FROM RL_MR_EVIDENCIAS WHERE EVI_ID = :id", conn, trans))
            {
                cmdEvidencia.Parameters.Add(new OracleParameter("id", dto.EvidenciaId));
                if (await cmdEvidencia.ExecuteScalarAsync() is null)
                    throw new KeyNotFoundException($"No se encontró la evidencia {dto.EvidenciaId}.");
            }

            await using (var cmdEntidad = CrearComando(sqlEntidad, conn, trans))
            {
                cmdEntidad.Parameters.Add(new OracleParameter("id", dto.EntidadId));
                if (await cmdEntidad.ExecuteScalarAsync() is null)
                    throw new KeyNotFoundException($"No se encontró la entidad {dto.TipoEntidad} con ID {dto.EntidadId}.");
            }

            await using (var existente = CrearComando(@"SELECT COUNT(*) FROM RL_MR_EVIDENCIAS_VINCULOS
                WHERE EVV_EVIDENCIA_ID=:evidenciaId AND EVV_TIPO_ENTIDAD=:tipo AND EVV_ENTIDAD_ID=:entidadId", conn, trans))
            {
                existente.Parameters.Add(new OracleParameter("evidenciaId", dto.EvidenciaId));
                existente.Parameters.Add(new OracleParameter("tipo", dto.TipoEntidad.ToString().ToUpperInvariant()));
                existente.Parameters.Add(new OracleParameter("entidadId", dto.EntidadId));
                if (Convert.ToInt32(await existente.ExecuteScalarAsync()) > 0)
                    throw new InvalidOperationException("La evidencia ya está vinculada a esta entidad.");
            }

            long vinculoId = await ObtenerSiguienteSecuenciaAsync(conn, trans, "SEQ_RL_MR_EVI_VINCULOS");
            const string sqlInsert = @"
                INSERT INTO RL_MR_EVIDENCIAS_VINCULOS (
                    EVV_ID, EVV_EVIDENCIA_ID, EVV_TIPO_ENTIDAD, EVV_ENTIDAD_ID, EVV_USR_CREACION
                ) VALUES (:id, :evidenciaId, :tipo, :entidadId, :usuarioId)";
            await using (var cmdInsert = CrearComando(sqlInsert, conn, trans))
            {
                cmdInsert.Parameters.Add(new OracleParameter("id", vinculoId));
                cmdInsert.Parameters.Add(new OracleParameter("evidenciaId", dto.EvidenciaId));
                cmdInsert.Parameters.Add(new OracleParameter("tipo", dto.TipoEntidad.ToString().ToUpperInvariant()));
                cmdInsert.Parameters.Add(new OracleParameter("entidadId", dto.EntidadId));
                cmdInsert.Parameters.Add(new OracleParameter("usuarioId", usuarioId));
                await cmdInsert.ExecuteNonQueryAsync();
            }

            await _auditoriaRepository.RegistrarAsync(
                conn, trans, "RL_MR_EVIDENCIAS_VINCULOS", vinculoId.ToString(), "INSERT",
                null, JsonSerializer.Serialize(new { dto.EvidenciaId, TipoEntidad = dto.TipoEntidad.ToString(), dto.EntidadId }),
                usuarioId, null, ip, ModuloAuditoria);
            await trans.CommitAsync();
            return true;
        }
        catch
        {
            await trans.RollbackAsync();
            throw;
        }
    }

    private static string ObtenerConsultaEntidadEvidencia(TipoEntidadEvidencia tipo) => tipo switch
    {
        TipoEntidadEvidencia.Riesgo => "SELECT RIE_ID FROM RL_MR_RIESGOS WHERE RIE_ID = :id",
        TipoEntidadEvidencia.Evaluacion => "SELECT EVA_ID FROM RL_MR_EVALUACIONES_RIESGO WHERE EVA_ID = :id",
        TipoEntidadEvidencia.Control => "SELECT CON_ID FROM RL_MR_CONTROLES_RIESGO WHERE CON_ID = :id",
        TipoEntidadEvidencia.Plan => "SELECT PLA_ID FROM RL_MR_PLANES WHERE PLA_ID = :id",
        TipoEntidadEvidencia.Actividad => "SELECT ACT_ID FROM RL_MR_ACTIVIDADES WHERE ACT_ID = :id",
        TipoEntidadEvidencia.Alerta => "SELECT ALE_ID FROM RL_MR_SENALES_ALERTA WHERE ALE_ID = :id",
        TipoEntidadEvidencia.Automonitoreo => "SELECT MON_ID FROM RL_MR_AUTOMONITOREO WHERE MON_ID = :id",
        _ => throw new InvalidOperationException("El tipo de entidad de evidencia no está permitido.")
    };

    public async Task<ResultadoEliminacionEvidencia> EliminarEvidenciaSeguraAsync(
        long evidenciaId,
        Func<Task<bool>> eliminarArchivoFisico,
        long usuarioId,
        string? ip)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var trans = conn.BeginTransaction();

        try
        {
            const string sqlLock = @"
                SELECT EVI_ID
                  FROM RL_MR_EVIDENCIAS
                 WHERE EVI_ID = :evidenciaId
                 FOR UPDATE";

            await using var cmdLock = CrearComando(sqlLock, conn, trans);
            cmdLock.Parameters.Add(new OracleParameter("evidenciaId", evidenciaId));
            if (await cmdLock.ExecuteScalarAsync() is null)
            {
                await trans.RollbackAsync();
                return ResultadoEliminacionEvidencia.NoExiste;
            }

            const string sqlVinculos = @"
                SELECT COUNT(*)
                  FROM RL_MR_EVIDENCIAS_VINCULOS
                 WHERE EVV_EVIDENCIA_ID = :evidenciaId";

            await using var cmdVinculos = CrearComando(sqlVinculos, conn, trans);
            cmdVinculos.Parameters.Add(new OracleParameter("evidenciaId", evidenciaId));
            if (Convert.ToInt32(await cmdVinculos.ExecuteScalarAsync()) > 0)
            {
                await trans.RollbackAsync();
                return ResultadoEliminacionEvidencia.TieneVinculos;
            }

            const string sqlDelete = "DELETE FROM RL_MR_EVIDENCIAS WHERE EVI_ID = :evidenciaId";
            await using var cmdDelete = CrearComando(sqlDelete, conn, trans);
            cmdDelete.Parameters.Add(new OracleParameter("evidenciaId", evidenciaId));
            await cmdDelete.ExecuteNonQueryAsync();

            bool eliminado;
            try
            {
                eliminado = await eliminarArchivoFisico();
            }
            catch
            {
                eliminado = false;
            }

            if (!eliminado)
            {
                await trans.RollbackAsync();
                return ResultadoEliminacionEvidencia.FalloDisco;
            }

            try
            {
                await trans.CommitAsync();
                return ResultadoEliminacionEvidencia.Exito;
            }
            catch
            {
                await trans.RollbackAsync();
                return ResultadoEliminacionEvidencia.FalloCommit;
            }
        }
        catch
        {
            await trans.RollbackAsync();
            throw;
        }
    }

    public async Task<FamiliasFormularioPaginadasDto> ListarFamiliasFormularioPaginadasAsync(ConsultaFamiliasFormularioPaginadaDto filtro)
    {
        int tamanoPagina = Math.Clamp(filtro.TamanoPagina, 1, 200);
        string estado = (filtro.Estado ?? "TODAS").Trim().ToUpperInvariant();
        string archivado = (filtro.Archivado ?? "NO_ARCHIVADAS").Trim().ToUpperInvariant();
        string vigencia = (filtro.Vigencia ?? "TODAS").Trim().ToUpperInvariant();
        string buscar = (filtro.Buscar ?? string.Empty).Trim().ToUpperInvariant();

        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();

        const string baseSql = @"
            SELECT f.FAM_ID,
                   f.FAM_CODIGO,
                   f.FAM_NOMBRE,
                   f.FAM_DESCRIPCION,
                   f.FAM_ACTIVO,
                   f.FAM_FECHA_CREACION,
                   f.FAM_PREDETERMINADA,
                   f.FAM_ARCHIVADA,
                   (SELECT COUNT(*) FROM RL_MR_VERSIONES_FORMULARIO v WHERE v.VER_FAMILIA_ID = f.FAM_ID) AS TOTAL_VERSIONES,
                   (SELECT COUNT(*) FROM RL_MR_VERSIONES_FORMULARIO v WHERE v.VER_FAMILIA_ID = f.FAM_ID AND v.VER_VIGENTE = 1) AS TIENE_VIGENTE
              FROM RL_MR_FAMILIAS_FORMULARIO f
             WHERE (:buscar IS NULL OR UPPER(f.FAM_CODIGO) LIKE '%' || :buscar || '%' OR UPPER(f.FAM_NOMBRE) LIKE '%' || :buscar || '%')
               AND (:estado = 'TODAS' OR (:estado = 'ACTIVAS' AND f.FAM_ACTIVO = 1) OR (:estado = 'INACTIVAS' AND f.FAM_ACTIVO = 0))
               AND (:archivado = 'TODAS' OR (:archivado = 'ARCHIVADAS' AND f.FAM_ARCHIVADA = 1) OR (:archivado = 'NO_ARCHIVADAS' AND f.FAM_ARCHIVADA = 0))
               AND (:vigencia = 'TODAS'
                    OR (:vigencia = 'VIGENTES' AND EXISTS (SELECT 1 FROM RL_MR_VERSIONES_FORMULARIO v WHERE v.VER_FAMILIA_ID = f.FAM_ID AND v.VER_VIGENTE = 1))
                    OR (:vigencia = 'SIN_VIGENTE' AND NOT EXISTS (SELECT 1 FROM RL_MR_VERSIONES_FORMULARIO v WHERE v.VER_FAMILIA_ID = f.FAM_ID AND v.VER_VIGENTE = 1)))";

        void AddFilterParameters(OracleCommand cmd)
        {
            cmd.Parameters.Add(new OracleParameter("buscar", string.IsNullOrWhiteSpace(buscar) ? DBNull.Value : buscar));
            cmd.Parameters.Add(new OracleParameter("estado", estado));
            cmd.Parameters.Add(new OracleParameter("archivado", archivado));
            cmd.Parameters.Add(new OracleParameter("vigencia", vigencia));
        }

        await using var countCmd = conn.CreateCommand();
        countCmd.BindByName = true;
        countCmd.CommandText = $"SELECT COUNT(*) FROM ({baseSql}) q";
        AddFilterParameters(countCmd);
        int total = Convert.ToInt32(await countCmd.ExecuteScalarAsync());

        await using var totalsCmd = conn.CreateCommand();
        totalsCmd.BindByName = true;
        totalsCmd.CommandText = $@"
            SELECT COUNT(*) AS TOTAL_FAMILIAS,
                   NVL(SUM(CASE WHEN FAM_ACTIVO = 1 THEN 1 ELSE 0 END), 0) AS ACTIVAS,
                   NVL(SUM(CASE WHEN FAM_ACTIVO = 0 THEN 1 ELSE 0 END), 0) AS INACTIVAS,
                   NVL(SUM(CASE WHEN FAM_ARCHIVADA = 1 THEN 1 ELSE 0 END), 0) AS ARCHIVADAS,
                   NVL(SUM(TOTAL_VERSIONES), 0) AS TOTAL_VERSIONES
              FROM ({baseSql}) q";
        AddFilterParameters(totalsCmd);
        await using var totalsReader = await totalsCmd.ExecuteReaderAsync();
        await totalsReader.ReadAsync();
        var totales = new FamiliasFormularioTotalesDto
        {
            TotalFamilias = Convert.ToInt32(totalsReader["TOTAL_FAMILIAS"]),
            Activas = Convert.ToInt32(totalsReader["ACTIVAS"]),
            Inactivas = Convert.ToInt32(totalsReader["INACTIVAS"]),
            Archivadas = Convert.ToInt32(totalsReader["ARCHIVADAS"]),
            TotalVersiones = Convert.ToInt32(totalsReader["TOTAL_VERSIONES"])
        };

        int totalPaginas = tamanoPagina > 0 ? (int)Math.Ceiling((double)total / tamanoPagina) : 0;
        int pagina = PaginacionEvaluacionesHelper.CalcularPaginaEfectiva(total, tamanoPagina, filtro.Pagina);
        int filaInicial = (pagina - 1) * tamanoPagina;
        int filaFinal = filaInicial + tamanoPagina;

        await using var pageCmd = conn.CreateCommand();
        pageCmd.BindByName = true;
        pageCmd.CommandText = $@"
            SELECT * FROM (
                SELECT q.*, ROWNUM AS NUMERO_FILA
                  FROM (
                    {baseSql}
                    {ConstruirOrdenFamilias(filtro)}
                  ) q
                 WHERE ROWNUM <= :filaFinal
            )
             WHERE NUMERO_FILA > :filaInicial";
        AddFilterParameters(pageCmd);
        pageCmd.Parameters.Add(new OracleParameter("filaFinal", filaFinal));
        pageCmd.Parameters.Add(new OracleParameter("filaInicial", filaInicial));

        var items = new List<FamiliaFormularioDto>();
        await using var reader = await pageCmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            items.Add(new FamiliaFormularioDto
            {
                FamId = Convert.ToInt64(reader["FAM_ID"]),
                FamCodigo = reader["FAM_CODIGO"]?.ToString() ?? string.Empty,
                FamNombre = reader["FAM_NOMBRE"]?.ToString() ?? string.Empty,
                FamDescripcion = reader["FAM_DESCRIPCION"] == DBNull.Value ? null : reader["FAM_DESCRIPCION"]?.ToString(),
                FamActivo = Convert.ToInt32(reader["FAM_ACTIVO"]) == 1,
                FamFechaCreacion = Convert.ToDateTime(reader["FAM_FECHA_CREACION"]),
                FamPredeterminada = Convert.ToInt32(reader["FAM_PREDETERMINADA"]) == 1,
                FamArchivada = Convert.ToInt32(reader["FAM_ARCHIVADA"]) == 1,
                TotalVersiones = Convert.ToInt32(reader["TOTAL_VERSIONES"]),
                TieneVersionVigente = Convert.ToInt32(reader["TIENE_VIGENTE"]) > 0
            });
        }

        return new FamiliasFormularioPaginadasDto
        {
            Items = items,
            Pagina = pagina,
            TamanoPagina = tamanoPagina,
            TotalRegistros = total,
            TotalPaginas = totalPaginas,
            Totales = totales
        };
    }

    public async Task<ReporteMatricesPaginadoDto> ObtenerConsolidadoPaginadoAsync(FiltroReporteMatricesDto filtro)
    {
        filtro ??= new FiltroReporteMatricesDto();
        int pagina = Math.Max(1, filtro.Pagina);
        int tamanoPagina = NormalizarTamanoPagina(filtro.TamanoPagina);
        string where = ConstruirWhereConsolidado(filtro);
        string orderBy = ConstruirOrdenConsolidado(filtro);

        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();

        string fromWhere = $@"
              FROM {ConstruirFuenteConsolidado()} p
             WHERE 1 = 1
               {where}";

        int totalRegistros;
        await using (var countCmd = CrearComando($"SELECT COUNT(*) {fromWhere}", conn))
        {
            AgregarParametrosFiltro(countCmd, filtro);
            totalRegistros = Convert.ToInt32(await countCmd.ExecuteScalarAsync());
        }

        var totales = new ReporteMatricesTotalesDto();
        const string totalSql = @"
            SELECT COUNT(DISTINCT p.PROY_CODIGO_RIESGO),
                   COUNT(DISTINCT CASE WHEN p.PROY_ESTADO_EVALUACION = 'APROBADA' THEN p.PROY_CODIGO_RIESGO END),
                   0,
                   COUNT(DISTINCT CASE WHEN UPPER(p.PROY_NIVEL_RESIDUAL) IN ('ALTO', 'CRITICO') THEN p.PROY_CODIGO_RIESGO END)";
        await using (var totalCmd = CrearComando($"{totalSql} {fromWhere}", conn))
        {
            AgregarParametrosFiltro(totalCmd, filtro);
            await using var totalReader = await totalCmd.ExecuteReaderAsync();
            if (await totalReader.ReadAsync())
            {
                totales.TotalRiesgos = Convert.ToInt32(totalReader.GetValue(0));
                totales.TotalConEvaluacionOficial = Convert.ToInt32(totalReader.GetValue(1));
                totales.TotalSinEvaluacionOficial = 0;
                totales.TotalAltoCritico = Convert.ToInt32(totalReader.GetValue(3));
            }
        }

        int totalPaginas = totalRegistros == 0 ? 0 : (int)Math.Ceiling(totalRegistros / (double)tamanoPagina);
        int paginaNormalizada = PaginacionEvaluacionesHelper.CalcularPaginaEfectiva(
            totalRegistros,
            tamanoPagina,
            pagina);
        int offset = (paginaNormalizada - 1) * tamanoPagina;
        int maxRow = offset + tamanoPagina;
        const string columnas = @"p.EVA_RIESGO_ID,
                   p.PROY_EVALUACION_ID,
                   p.EVA_VERSION_ID,
                   p.PROY_CODIGO_RIESGO,
                   p.PROY_AREA_PRINCIPAL,
                   p.PROY_DUENO_RIESGO,
                   p.PROY_VRI,
                   p.PROY_NIVEL_INHERENTE,
                   p.PROY_VRR,
                   p.PROY_NIVEL_RESIDUAL,
                   p.PROY_RESPUESTA_RIESGO,
                   p.PROY_ESTADO_EVALUACION,
                   p.PROY_FECHA_EVAL";
        string dataSql = $@"
            SELECT q.*
              FROM (
                    SELECT base.*, ROWNUM AS CONSOLIDADO_ROWNUM
                      FROM (
                            SELECT {columnas}
                              {fromWhere}
                             {orderBy}
                           ) base
                     WHERE ROWNUM <= :maxRow
                   ) q
             WHERE q.CONSOLIDADO_ROWNUM > :offset";

        var filas = new List<RiesgoReporteFilaDto>();
        await using (var dataCmd = CrearComando(dataSql, conn))
        {
            AgregarParametrosFiltro(dataCmd, filtro);
            dataCmd.Parameters.Add(new OracleParameter("maxRow", maxRow));
            dataCmd.Parameters.Add(new OracleParameter("offset", offset));
            await using var reader = await dataCmd.ExecuteReaderAsync();
            while (await reader.ReadAsync()) filas.Add(MapearFilaReporte(reader));
        }

        return new ReporteMatricesPaginadoDto
        {
            Items = filas,
            Pagina = paginaNormalizada,
            TamanoPagina = tamanoPagina,
            TotalRegistros = totalRegistros,
            TotalPaginas = totalPaginas,
            Totales = totales
        };
    }

    public async Task<IReadOnlyList<RiesgoReporteFilaDto>> ObtenerConsolidadoParaExportacionAsync(FiltroReporteMatricesDto filtro)
    {
        filtro ??= new FiltroReporteMatricesDto();
        string where = ConstruirWhereConsolidado(filtro);
        string orderBy = ConstruirOrdenConsolidado(filtro);
        const string columnas = @"p.EVA_RIESGO_ID,
                   p.PROY_EVALUACION_ID,
                   p.EVA_VERSION_ID,
                   p.PROY_CODIGO_RIESGO,
                   p.PROY_AREA_PRINCIPAL,
                   p.PROY_DUENO_RIESGO,
                   p.PROY_VRI,
                   p.PROY_NIVEL_INHERENTE,
                   p.PROY_VRR,
                   p.PROY_NIVEL_RESIDUAL,
                   p.PROY_RESPUESTA_RIESGO,
                   p.PROY_ESTADO_EVALUACION,
                   p.PROY_FECHA_EVAL";
        string sql = $@"
            SELECT {columnas}
              FROM {ConstruirFuenteConsolidado()} p
             WHERE 1 = 1
               {where}
             {orderBy}";

        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var cmd = CrearComando(sql, conn);
        AgregarParametrosFiltro(cmd, filtro);
        var filas = new List<RiesgoReporteFilaDto>();
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync()) filas.Add(MapearFilaReporte(reader));
        return filas;
    }

    private static RiesgoReporteFilaDto MapearFilaReporte(IDataRecord reader) => new()
    {
        RiesgoId = reader.GetInt64(0),
        EvaluacionId = reader.GetInt64(1),
        VersionFormularioId = reader.GetInt64(2),
        CodigoRiesgo = reader.GetString(3),
        AreaPrincipal = reader.IsDBNull(4) ? null : TextoVisibleUtf8Normalizer.Normalizar(reader.GetString(4)),
        DuenoRiesgo = reader.IsDBNull(5) ? null : TextoVisibleUtf8Normalizer.Normalizar(reader.GetString(5)),
        Vri = reader.IsDBNull(6) ? null : Convert.ToInt32(reader.GetValue(6)),
        NivelInherente = reader.IsDBNull(7) ? null : TextoVisibleUtf8Normalizer.Normalizar(reader.GetString(7)),
        Vrr = reader.IsDBNull(8) ? null : Convert.ToInt32(reader.GetValue(8)),
        NivelResidual = reader.IsDBNull(9) ? null : TextoVisibleUtf8Normalizer.Normalizar(reader.GetString(9)),
        RespuestaRiesgo = reader.IsDBNull(10) ? null : TextoVisibleUtf8Normalizer.Normalizar(reader.GetString(10)),
        EstadoEvaluacion = TextoVisibleUtf8Normalizer.Normalizar(reader.GetString(11)),
        FechaEvaluacion = reader.IsDBNull(12) ? null : reader.GetDateTime(12)
    };

    private static int NormalizarTamanoPagina(int tamanoPagina) =>
        tamanoPagina switch { 10 or 20 or 50 => tamanoPagina, _ => 20 };

    private static string ConstruirWhereConsolidado(FiltroReporteMatricesDto filtro)
    {
        var where = new StringBuilder();
        if (!string.IsNullOrWhiteSpace(filtro.Buscar))
            where.Append(" AND (UPPER(NVL(p.PROY_CODIGO_RIESGO, '')) LIKE :buscar OR UPPER(NVL(p.PROY_AREA_PRINCIPAL, '')) LIKE :buscar OR UPPER(NVL(p.PROY_DUENO_RIESGO, '')) LIKE :buscar OR UPPER(NVL(p.PROY_RESPUESTA_RIESGO, '')) LIKE :buscar OR UPPER(NVL(p.PROY_ESTADO_EVALUACION, '')) LIKE :buscar)");
        if (!string.IsNullOrWhiteSpace(filtro.Area)) where.Append(" AND UPPER(p.PROY_AREA_PRINCIPAL) = UPPER(:area)");
        if (!string.IsNullOrWhiteSpace(filtro.DuenoRiesgo)) where.Append(" AND UPPER(p.PROY_DUENO_RIESGO) = UPPER(:duenoRiesgo)");
        if (!string.IsNullOrWhiteSpace(filtro.EstadoEvaluacion)) where.Append(" AND p.PROY_ESTADO_EVALUACION = :estadoEvaluacion");
        if (!string.IsNullOrWhiteSpace(filtro.NivelInherente)) where.Append(" AND p.PROY_NIVEL_INHERENTE = :nivelInherente");
        if (!string.IsNullOrWhiteSpace(filtro.NivelResidual)) where.Append(" AND p.PROY_NIVEL_RESIDUAL = :nivelResidual");
        if (!string.IsNullOrWhiteSpace(filtro.RespuestaRiesgo)) where.Append(" AND p.PROY_RESPUESTA_RIESGO = :respuestaRiesgo");
        if (filtro.FechaInicio.HasValue) where.Append(" AND p.PROY_FECHA_EVAL >= :fechaInicio");
        if (filtro.FechaFin.HasValue) where.Append(" AND p.PROY_FECHA_EVAL < :fechaFinExclusiva");
        return where.ToString();
    }

    public async Task<bool> DesvincularEvidenciaAsync(DesvincularEvidenciaDto dto, long usuarioId, string? ip)
    {
        _ = ObtenerConsultaEntidadEvidencia(dto.TipoEntidad); // Reject enum values outside the supported entity set.
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var trans = conn.BeginTransaction();
        try
        {
            long? linkId = null;
            await using (var read = CrearComando(@"SELECT EVV_ID FROM RL_MR_EVIDENCIAS_VINCULOS
                WHERE EVV_EVIDENCIA_ID=:evidenciaId AND EVV_TIPO_ENTIDAD=:tipo AND EVV_ENTIDAD_ID=:entidadId FOR UPDATE", conn, trans))
            {
                read.Parameters.Add(new OracleParameter("evidenciaId", dto.EvidenciaId));
                read.Parameters.Add(new OracleParameter("tipo", dto.TipoEntidad.ToString().ToUpperInvariant()));
                read.Parameters.Add(new OracleParameter("entidadId", dto.EntidadId));
                object? value = await read.ExecuteScalarAsync();
                if (value is not null && value != DBNull.Value) linkId = Convert.ToInt64(value);
            }
            if (!linkId.HasValue) { await trans.RollbackAsync(); return false; }

            await using (var delete = CrearComando("DELETE FROM RL_MR_EVIDENCIAS_VINCULOS WHERE EVV_ID=:id", conn, trans))
            {
                delete.Parameters.Add(new OracleParameter("id", linkId.Value));
                if (await delete.ExecuteNonQueryAsync() != 1) { await trans.RollbackAsync(); return false; }
            }
            await _auditoriaRepository.RegistrarAsync(conn, trans, "RL_MR_EVIDENCIAS_VINCULOS", linkId.Value.ToString(), "DELETE",
                JsonSerializer.Serialize(new { dto.EvidenciaId, TipoEntidad = dto.TipoEntidad.ToString(), dto.EntidadId }), null,
                usuarioId, null, ip, ModuloAuditoria);
            await trans.CommitAsync();
            return true;
        }
        catch { await trans.RollbackAsync(); throw; }
    }

    internal static string ConstruirFuenteConsolidado() => @"(
        SELECT e.EVA_RIESGO_ID,
               e.EVA_VERSION_ID,
               e.EVA_ID AS PROY_EVALUACION_ID,
               NVL(p.PROY_CODIGO_RIESGO, r.RIE_CODIGO) AS PROY_CODIGO_RIESGO,
               p.PROY_AREA_PRINCIPAL,
               p.PROY_DUENO_RIESGO,
               p.PROY_VRI,
               p.PROY_NIVEL_INHERENTE,
               p.PROY_VRR,
               p.PROY_NIVEL_RESIDUAL,
               p.PROY_RESPUESTA_RIESGO,
               NVL(f.FLU_ESTADO, 'BORRADOR') AS PROY_ESTADO_EVALUACION,
               p.PROY_FECHA_EVAL,
               f.FLU_ID,
               f.FLU_FECHA
          FROM RL_MR_EVALUACIONES_RIESGO e
          JOIN RL_MR_RIESGOS r
            ON r.RIE_ID = e.EVA_RIESGO_ID
          LEFT JOIN RL_MR_PROYECCIONES_EVALUACION p
            ON p.PROY_EVALUACION_ID = e.EVA_ID
          LEFT JOIN (
                SELECT estado_actual.FLU_EVALUACION_ID,
                       estado_actual.FLU_ID,
                       estado_actual.FLU_ESTADO,
                       estado_actual.FLU_FECHA
                  FROM (
                        SELECT flujo.FLU_EVALUACION_ID,
                               flujo.FLU_ID,
                               flujo.FLU_ESTADO,
                               flujo.FLU_FECHA,
                               ROW_NUMBER() OVER (
                                   PARTITION BY flujo.FLU_EVALUACION_ID
                                   ORDER BY flujo.FLU_FECHA DESC, flujo.FLU_ID DESC) AS FLUJO_RN
                          FROM RL_MR_FLUJOS_EVALUACION flujo
                       ) estado_actual
                 WHERE estado_actual.FLUJO_RN = 1
               ) f
            ON f.FLU_EVALUACION_ID = e.EVA_ID
         WHERE e.EVA_ACTIVO = 1
    )";

    // Monitoreo conserva su fuente vigente; las representaciones consolidadas y
    // sus exportaciones aplican la selección de última evaluación aprobada.
    internal static string ConstruirFuenteMonitoreo() => @"(
        SELECT e.EVA_RIESGO_ID,
               e.EVA_VERSION_ID,
               e.EVA_ID AS PROY_EVALUACION_ID,
               NVL(p.PROY_CODIGO_RIESGO, r.RIE_CODIGO) AS PROY_CODIGO_RIESGO,
               p.PROY_AREA_PRINCIPAL,
               p.PROY_DUENO_RIESGO,
               p.PROY_VRI,
               p.PROY_NIVEL_INHERENTE,
               p.PROY_VRR,
               p.PROY_NIVEL_RESIDUAL,
               p.PROY_RESPUESTA_RIESGO,
               NVL(f.FLU_ESTADO, 'BORRADOR') AS PROY_ESTADO_EVALUACION,
               p.PROY_FECHA_EVAL,
               f.FLU_ID,
               f.FLU_FECHA
          FROM RL_MR_EVALUACIONES_RIESGO e
          JOIN RL_MR_RIESGOS r
            ON r.RIE_ID = e.EVA_RIESGO_ID
          LEFT JOIN RL_MR_PROYECCIONES_EVALUACION p
            ON p.PROY_EVALUACION_ID = e.EVA_ID
          LEFT JOIN (
                SELECT estado_actual.FLU_EVALUACION_ID,
                       estado_actual.FLU_ID,
                       estado_actual.FLU_ESTADO,
                       estado_actual.FLU_FECHA
                  FROM (
                        SELECT flujo.FLU_EVALUACION_ID,
                               flujo.FLU_ID,
                               flujo.FLU_ESTADO,
                               flujo.FLU_FECHA,
                               ROW_NUMBER() OVER (
                                   PARTITION BY flujo.FLU_EVALUACION_ID
                                   ORDER BY flujo.FLU_FECHA DESC, flujo.FLU_ID DESC) AS FLUJO_RN
                          FROM RL_MR_FLUJOS_EVALUACION flujo
                       ) estado_actual
                 WHERE estado_actual.FLUJO_RN = 1
               ) f
            ON f.FLU_EVALUACION_ID = e.EVA_ID
         WHERE e.EVA_ACTIVO = 1
    )";

    private static string ConstruirOrdenConsolidado(FiltroReporteMatricesDto filtro)
    {
        string campo = (filtro.OrdenarPor ?? "evaluacionId").Trim().ToLowerInvariant();
        string direccion = string.Equals(filtro.Orden, "desc", StringComparison.OrdinalIgnoreCase) ? "DESC" : "ASC";
        string columna = campo switch
        {
            "id" or "evaluacionid" or "evaluacion" => "p.PROY_EVALUACION_ID",
            "codigo" or "codigoriesgo" or "riesgo" => "p.PROY_CODIGO_RIESGO",
            "area" => "p.PROY_AREA_PRINCIPAL",
            "dueno" or "duenoriesgo" => "p.PROY_DUENO_RIESGO",
            "vri" => "p.PROY_VRI",
            "vrr" => "p.PROY_VRR",
            "nivelinherente" => "p.PROY_NIVEL_INHERENTE",
            "nivelresidual" => "p.PROY_NIVEL_RESIDUAL",
            "estado" or "estadoevaluacion" => "p.PROY_ESTADO_EVALUACION",
            "version" or "versionformulario" => "p.EVA_VERSION_ID",
            "fecha" or "fechaevaluacion" => "p.PROY_FECHA_EVAL",
            _ => "p.PROY_EVALUACION_ID"
        };
        string desempate = columna == "p.PROY_EVALUACION_ID" ? string.Empty : ", p.PROY_EVALUACION_ID ASC";
        return $"ORDER BY {columna} {direccion}{desempate}";
    }

    private static string ConstruirOrdenEvaluaciones(ConsultaEvaluacionPaginadaDto filtro)
    {
        string campo = (filtro.OrdenarPor ?? "id").Trim().ToLowerInvariant();
        string direccion = string.Equals(filtro.Orden, "desc", StringComparison.OrdinalIgnoreCase) ? "DESC" : "ASC";
        string columna = campo switch
        {
            "id" or "evaid" or "evaluacion" => "e.EVA_ID",
            "codigo" or "riesgo" => "r.RIE_CODIGO",
            "version" => "v.VER_VERSION",
            "estado" => "NVL(f.FLU_ESTADO, 'BORRADOR')",
            "vri" => "p.PROY_VRI",
            "vrr" => "p.PROY_VRR",
            "nivelresidual" => "p.PROY_NIVEL_RESIDUAL",
            "fecha" or "fechaeval" => "e.EVA_FECHA_REGISTRO",
            _ => "e.EVA_ID"
        };
        string desempate = columna == "e.EVA_ID" ? string.Empty : ", e.EVA_ID ASC";
        return $"ORDER BY {columna} {direccion}{desempate}";
    }

    private static string ConstruirOrdenEvaluacionesConsolidadas(ConsultaEvaluacionesConsolidadasNormalizada filtro)
    {
        string direccion = string.Equals(filtro.Orden, "desc", StringComparison.OrdinalIgnoreCase) ? "DESC" : "ASC";
        return filtro.OrdenarPor switch
        {
            "id" => $"ORDER BY e.EVA_ID {direccion}",
            "codigo" => $"ORDER BY r.RIE_CODIGO {direccion}, e.EVA_ID ASC",
            "familia" => $"ORDER BY fam.FAM_CODIGO {direccion}, e.EVA_ID ASC",
            "version" => $"ORDER BY fam.FAM_CODIGO {direccion}, v.VER_VERSION {direccion}, e.EVA_ID ASC",
            "registrador" => $"ORDER BY NVL(TRIM(NVL(u.USR_NOMBRE, '') || ' ' || NVL(u.USR_APELLIDO, '')), NVL(u.USR_EMAIL, '')) {direccion}, e.EVA_ID ASC",
            "estado" => $"ORDER BY NVL(f.FLU_ESTADO, 'BORRADOR') {direccion}, e.EVA_ID ASC",
            "vri" => $"ORDER BY p.PROY_VRI {direccion}, e.EVA_ID ASC",
            "vrr" => $"ORDER BY p.PROY_VRR {direccion}, e.EVA_ID ASC",
            "nivelresidual" => $"ORDER BY p.PROY_NIVEL_RESIDUAL {direccion}, e.EVA_ID ASC",
            "fecharegistro" => $"ORDER BY e.EVA_FECHA_REGISTRO {direccion}, e.EVA_ID {direccion}",
            _ => $"ORDER BY e.EVA_FECHA_REGISTRO DESC, e.EVA_ID DESC"
        };
    }

    private static string ConstruirOrdenFamilias(ConsultaFamiliasFormularioPaginadaDto filtro)
    {
        string campo = (filtro.OrdenarPor ?? "id").Trim().ToLowerInvariant();
        string direccion = string.Equals(filtro.Orden, "desc", StringComparison.OrdinalIgnoreCase) ? "DESC" : "ASC";
        string columna = campo switch
        {
            "id" or "famid" => "FAM_ID",
            "codigo" => "FAM_CODIGO",
            "nombre" => "FAM_NOMBRE",
            "estado" => "FAM_ACTIVO",
            "fechacreacion" or "fecha" => "FAM_FECHA_CREACION",
            _ => "FAM_ID"
        };
        string desempate = columna == "FAM_ID" ? string.Empty : ", FAM_ID ASC";
        return $"ORDER BY {columna} {direccion}{desempate}";
    }

    private static void AgregarParametrosFiltro(OracleCommand cmd, FiltroReporteMatricesDto filtro)
    {
        if (!string.IsNullOrWhiteSpace(filtro.Buscar)) cmd.Parameters.Add(new OracleParameter("buscar", $"%{filtro.Buscar.Trim().ToUpperInvariant()}%"));
        if (!string.IsNullOrWhiteSpace(filtro.Area)) cmd.Parameters.Add(new OracleParameter("area", filtro.Area.Trim()));
        if (!string.IsNullOrWhiteSpace(filtro.DuenoRiesgo)) cmd.Parameters.Add(new OracleParameter("duenoRiesgo", filtro.DuenoRiesgo.Trim()));
        if (!string.IsNullOrWhiteSpace(filtro.EstadoEvaluacion)) cmd.Parameters.Add(new OracleParameter("estadoEvaluacion", filtro.EstadoEvaluacion.Trim()));
        if (!string.IsNullOrWhiteSpace(filtro.NivelInherente)) cmd.Parameters.Add(new OracleParameter("nivelInherente", filtro.NivelInherente.Trim()));
        if (!string.IsNullOrWhiteSpace(filtro.NivelResidual)) cmd.Parameters.Add(new OracleParameter("nivelResidual", filtro.NivelResidual.Trim()));
        if (!string.IsNullOrWhiteSpace(filtro.RespuestaRiesgo)) cmd.Parameters.Add(new OracleParameter("respuestaRiesgo", filtro.RespuestaRiesgo.Trim()));
        if (filtro.FechaInicio.HasValue) cmd.Parameters.Add(new OracleParameter("fechaInicio", filtro.FechaInicio.Value.Date));
        if (filtro.FechaFin.HasValue) cmd.Parameters.Add(new OracleParameter("fechaFinExclusiva", filtro.FechaFin.Value.Date.AddDays(1)));
    }

    public async Task<MetodologiaFormularioDto?> ObtenerMetodologiaDinamicaVigenteAsync()
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();

        const string sql = @"
            SELECT v.VER_ID, v.VER_CODIGO, v.VER_VERSION, v.VER_JSON
              FROM RL_MR_VERSIONES_FORMULARIO v
              JOIN RL_MR_FAMILIAS_FORMULARIO f
                ON f.FAM_ID = v.VER_FAMILIA_ID
             WHERE f.FAM_PREDETERMINADA = 1
               AND f.FAM_ACTIVO = 1
               AND f.FAM_ARCHIVADA = 0
               AND v.VER_ESTADO = 'PUBLISHED'
               AND v.VER_VIGENTE = 1
               AND (SELECT COUNT(*)
                      FROM RL_MR_VERSIONES_FORMULARIO v2
                     WHERE v2.VER_FAMILIA_ID = v.VER_FAMILIA_ID
                       AND v2.VER_ESTADO = 'PUBLISHED'
                       AND v2.VER_VIGENTE = 1) = 1";

        await using var cmd = CrearComando(sql, conn);
        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            return null;
        }

        long versionId = reader.GetInt64(0);
        string codigo = reader.GetString(1);
        int version = reader.GetInt32(2);
        string definicion = reader.GetString(3);
        return ConstruirMetodologiaDinamica(versionId, codigo, version, definicion);
    }

    public async Task<MetodologiaFormularioDto?> ObtenerMetodologiaDinamicaPorVersionAsync(long versionId)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();

        const string sql = @"
            SELECT VER_ID, VER_CODIGO, VER_VERSION, VER_JSON
              FROM RL_MR_VERSIONES_FORMULARIO
             WHERE VER_ID = :versionId";

        await using var cmd = CrearComando(sql, conn);
        cmd.Parameters.Add(new OracleParameter("versionId", versionId));
        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            return null;
        }

        long id = reader.GetInt64(0);
        string codigo = reader.GetString(1);
        int version = reader.GetInt32(2);
        string definicion = reader.GetString(3);
        return ConstruirMetodologiaDinamica(id, codigo, version, definicion);
    }

    private static MetodologiaFormularioDto ConstruirMetodologiaDinamica(
        long versionId,
        string codigo,
        int version,
        string definicion)
    {
        using JsonDocument document = JsonDocument.Parse(definicion);
        JsonElement root = document.RootElement;
        var secciones = new List<SeccionFormularioDto>();
        var catalogos = new List<CatalogoMatricesDto>();
        var reglas = new List<ReglaCalculoMatricesDto>();

        if (TryGetPropertyIgnoreCase(root, "secciones", out JsonElement seccionesElement)
            && seccionesElement.ValueKind == JsonValueKind.Array)
        {
            int indiceSeccion = 0;
            foreach (JsonElement seccionElement in seccionesElement.EnumerateArray())
            {
                indiceSeccion++;
                var campos = new List<CampoFormularioDto>();
                if (TryGetPropertyIgnoreCase(seccionElement, "campos", out JsonElement camposElement)
                    && camposElement.ValueKind == JsonValueKind.Array)
                {
                    foreach (JsonElement campoElement in camposElement.EnumerateArray())
                    {
                        campos.Add(new CampoFormularioDto
                        {
                            CampoCanonicoId = LeerLongNullable(campoElement, "campoCanonicoId"),
                            Clave = LeerTexto(campoElement, "clave", LeerTexto(campoElement, "id", string.Empty)),
                            Etiqueta = LeerTexto(campoElement, "etiqueta", string.Empty),
                            Tipo = LeerTexto(campoElement, "tipo", "texto"),
                            CodigoCatalogo = LeerTextoNullable(campoElement, "codigoCatalogo")
                                ?? LeerTextoNullable(campoElement, "catalogoCodigo"),
                            PermiteValorManual = LeerBooleano(campoElement, "permiteValorManual", false),
                            Obligatorio = LeerBooleano(campoElement, "obligatorio", false),
                            SoloLectura = LeerBooleano(campoElement, "soloLectura", false),
                            AnchoColumnas = LeerEnteroEnRangoNullable(campoElement, 1, 4, "anchoColumnas", "ancho", "width")
                        });
                    }
                }

                secciones.Add(new SeccionFormularioDto
                {
                    Clave = LeerTexto(seccionElement, "clave", LeerTexto(seccionElement, "id", $"seccion_{indiceSeccion}")),
                    Titulo = LeerTexto(seccionElement, "titulo", $"Sección {indiceSeccion}"),
                    Orden = LeerEntero(seccionElement, "orden", indiceSeccion),
                    ColumnasPorFila = LeerEnteroEnRangoNullable(seccionElement, 1, 4, "columnasPorFila", "columnas", "columns"),
                    Campos = campos
                });
            }
        }

        if (TryGetPropertyIgnoreCase(root, "catalogos", out JsonElement catalogosElement)
            && catalogosElement.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement catalogoElement in catalogosElement.EnumerateArray())
            {
                var elementos = new List<ElementoCatalogoMatricesDto>();
                if (TryGetPropertyIgnoreCase(catalogoElement, "elementos", out JsonElement elementosElement)
                    && elementosElement.ValueKind == JsonValueKind.Array)
                {
                    int orden = 0;
                    foreach (JsonElement elemento in elementosElement.EnumerateArray())
                    {
                        orden++;
                        elementos.Add(new ElementoCatalogoMatricesDto
                        {
                            Codigo = LeerTexto(elemento, "codigo", string.Empty),
                            Valor = LeerTexto(elemento, "valor", LeerTexto(elemento, "nombre", string.Empty)),
                            Orden = LeerEntero(elemento, "orden", orden)
                        });
                    }
                }

                catalogos.Add(new CatalogoMatricesDto
                {
                    Codigo = LeerTexto(catalogoElement, "codigo", string.Empty),
                    Nombre = LeerTexto(catalogoElement, "nombre", string.Empty),
                    Elementos = elementos
                });
            }
        }

        foreach (string nombrePropiedad in new[] { "reglas", "reglasCalculo", "reglas_calculo" })
        {
            if (!TryGetPropertyIgnoreCase(root, nombrePropiedad, out JsonElement reglasElement))
            {
                continue;
            }

            IEnumerable<JsonElement> elementosRegla = reglasElement.ValueKind == JsonValueKind.Array
                ? reglasElement.EnumerateArray()
                : reglasElement.ValueKind == JsonValueKind.Object
                    ? new[] { reglasElement }
                    : Array.Empty<JsonElement>();

            foreach (JsonElement reglaElement in elementosRegla)
            {
                string reglaCodigo = LeerTexto(reglaElement, "codigo", string.Empty);
                string reglaVersion = LeerTexto(reglaElement, "version", string.Empty);
                if (string.IsNullOrWhiteSpace(reglaCodigo) || string.IsNullOrWhiteSpace(reglaVersion))
                {
                    continue;
                }

                JsonElement? parametros = TryGetPropertyIgnoreCase(reglaElement, "parametros", out JsonElement parametrosElement)
                    ? parametrosElement.Clone()
                    : null;

                reglas.Add(new ReglaCalculoMatricesDto
                {
                    Codigo = reglaCodigo,
                    Version = reglaVersion,
                    AlgoritmoId = LeerTexto(reglaElement, "algoritmoId", string.Empty),
                    Parametros = parametros
                });
            }
            break;
        }

        return new MetodologiaFormularioDto
        {
            VersionFormularioId = versionId,
            Codigo = codigo,
            Version = version,
            Secciones = secciones,
            Catalogos = catalogos,
            Reglas = reglas
        };
    }

    private static VersionFormularioDto MapearVersionFormulario(OracleDataReader reader) => new()
    {
        VerId = reader.GetInt64(0),
        VerFamiliaId = reader.GetInt64(1),
        VerCodigo = reader.GetString(2),
        VerVersion = reader.GetInt32(3),
        VerJson = reader.GetString(4),
        VerHash = reader.GetString(5),
        VerEstado = reader.GetString(6),
        VerVigente = reader.GetInt32(7) == 1,
        VerFechaInicio = reader.IsDBNull(8) ? null : reader.GetDateTime(8),
        VerFechaFin = reader.IsDBNull(9) ? null : reader.GetDateTime(9),
        VerFechaCreacion = reader.GetDateTime(10),
        VerUsrCreacion = reader.GetInt64(11)
    };

    private static EvaluacionRiesgoDto MapearEvaluacion(OracleDataReader reader) => new()
    {
        EvaId = reader.GetInt64(0),
        EvaRiesgoId = reader.GetInt64(1),
        EvaVersionId = reader.GetInt64(2),
        EvaEstado = reader.GetString(3),
        EvaDataJson = reader.GetString(4),
        EvaDataCalcJson = reader.GetString(5),
        EvaVri = reader.IsDBNull(6) ? null : reader.GetInt32(6),
        EvaEtp = reader.IsDBNull(7) ? null : reader.GetDecimal(7),
        EvaVrr = reader.IsDBNull(8) ? null : reader.GetInt32(8),
        EvaFechaEval = reader.GetDateTime(9),
        EvaUsrEval = reader.GetInt64(10),
        EvaVersionRow = reader.GetInt32(11),
        EvaActivo = reader.GetInt32(12) == 1
    };

    private static void ValidarDatosEvaluacion(EvaluacionRiesgoDto dto)
    {
        if (dto.EvaRiesgoId <= 0) throw new ArgumentOutOfRangeException(nameof(dto.EvaRiesgoId));
        if (dto.EvaVersionId <= 0) throw new ArgumentOutOfRangeException(nameof(dto.EvaVersionId));
        if (string.IsNullOrWhiteSpace(dto.EvaDataJson)) throw new ArgumentException("Las respuestas dinámicas son obligatorias.", nameof(dto.EvaDataJson));
        if (string.IsNullOrWhiteSpace(dto.EvaDataCalcJson)) throw new ArgumentException("Los resultados calculados son obligatorios.", nameof(dto.EvaDataCalcJson));
        ValidarJson(dto.EvaDataJson, nameof(dto.EvaDataJson));
        ValidarJson(dto.EvaDataCalcJson, nameof(dto.EvaDataCalcJson));
    }

    private static ProyeccionEvaluacion? IntentarConstruirProyeccion(EvaluacionRiesgoDto dto, string definicionVersion)
    {
        if (!TieneCalculosSuficientesParaProyeccion(dto)) return null;

        try
        {
            return ConstruirProyeccion(dto, definicionVersion);
        }
        catch (InvalidOperationException) when (dto.EvaEstado.Equals("BORRADOR", StringComparison.OrdinalIgnoreCase))
        {
            // Un borrador parcial puede calcular VRI/VRR antes de completar todos los
            // campos textuales exigidos por la tabla de proyección consolidada.
            return null;
        }
    }

    internal static bool TieneCalculosSuficientesParaProyeccion(EvaluacionRiesgoDto dto)
    {
        Dictionary<string, JsonElement> calculados = MapearDiccionario(dto.EvaDataCalcJson);
        return (dto.EvaVri ?? ObtenerEntero(calculados, "vri")).HasValue
            && (dto.EvaVrr ?? ObtenerEntero(calculados, "vrr")).HasValue;
    }

    private static ProyeccionEvaluacion ConstruirProyeccion(EvaluacionRiesgoDto dto, string definicionVersion)
    {
        Dictionary<string, JsonElement> respuestas = MapearDiccionario(dto.EvaDataJson);
        Dictionary<string, JsonElement> calculados = MapearDiccionario(dto.EvaDataCalcJson);
        Dictionary<string, string> mappings = LeerMappingsProyeccion(definicionVersion);
        string? canonicalAreaKey = ResolverClaveCampoCanonico(definicionVersion, 3);
        string? canonicalInherentLevelKey = ResolverClaveCampoCanonico(definicionVersion, 13);
        string? canonicalOwnerKey = ResolverClaveCampoCanonico(definicionVersion, 14);
        string? canonicalResidualLevelKey = ResolverClaveCampoCanonico(definicionVersion, 38);
        string? canonicalResponseKey = ResolverClaveCampoCanonico(definicionVersion, 39);
        int vri = dto.EvaVri ?? ObtenerEntero(calculados, "vri")
            ?? throw new InvalidOperationException("No se encontró VRI en el resultado de cálculo.");
        int vrr = dto.EvaVrr ?? ObtenerEntero(calculados, "vrr")
            ?? throw new InvalidOperationException("No se encontró VRR en el resultado de cálculo.");
        if (vri is < 1 or > 9 || vrr is < 1 or > 9)
        {
            throw new InvalidOperationException("VRI y VRR deben estar dentro del dominio institucional 1–9.");
        }

        return new ProyeccionEvaluacion(
            ObtenerTextoMapeado(mappings, "area", "area_principal", respuestas, calculados, canonicalAreaKey),
            vri,
            vrr,
            NormalizarNivelParaColumnaProyeccion(
                ObtenerTextoMapeado(mappings, "nivelInherente", "nivel_inherente", respuestas, calculados, canonicalInherentLevelKey)),
            NormalizarNivelParaColumnaProyeccion(
                ObtenerTextoMapeado(mappings, "nivelResidual", "nivel_residual", respuestas, calculados, canonicalResidualLevelKey)),
            NormalizarTextoColumnaProyeccion(
                ObtenerTextoMapeado(mappings, "respuesta", "respuesta_riesgo", respuestas, calculados, canonicalResponseKey), 20),
            ObtenerTextoMapeado(mappings, "dueno", "dueno_riesgo", respuestas, calculados, canonicalOwnerKey));
    }

    /// <summary>
    /// Adapts full risk-level labels (which remain intact in EVA_CALCULOS_JSON) to the
    /// VARCHAR2(20) limit of RL_MR_PROYECCIONES_EVALUACION.PROY_NIVEL_INHERENTE / PROY_NIVEL_RESIDUAL.
    /// </summary>
    internal static string NormalizarNivelParaColumnaProyeccion(string valor)
    {
        string trimmed = (valor ?? string.Empty).Trim();
        if (trimmed.Length <= 20) return trimmed;
        if (trimmed.Equals("Riesgo no significativo", StringComparison.OrdinalIgnoreCase))
            return "NO_SIGNIFICATIVO";
        return trimmed[..20].TrimEnd();
    }

    private static string NormalizarTextoColumnaProyeccion(string valor, int maxLength)
    {
        string trimmed = (valor ?? string.Empty).Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength].TrimEnd();
    }

    private static Dictionary<string, JsonElement> MapearDiccionario(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json)
                ?? new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
        }
        catch (JsonException ex)
        {
            throw new ArgumentException("El contenido dinámico no es JSON válido.", nameof(json), ex);
        }
    }

    private static string IncorporarMetadatosRegla(
        string calculosJson,
        string reglaCodigo,
        string reglaVersion,
        string algoritmoId)
    {
        JsonNode? raiz;
        try
        {
            raiz = JsonNode.Parse(calculosJson);
        }
        catch (JsonException ex)
        {
            throw new ArgumentException("Los resultados calculados no contienen JSON válido.", nameof(calculosJson), ex);
        }

        if (raiz is not JsonObject calculos)
        {
            throw new ArgumentException("Los resultados calculados deben ser un objeto JSON.", nameof(calculosJson));
        }

        calculos["reglaCodigo"] = reglaCodigo;
        calculos["reglaVersion"] = reglaVersion;
        calculos["algoritmoId"] = algoritmoId;

        return calculos.ToJsonString(new JsonSerializerOptions { WriteIndented = false });
    }

    private static async Task<string> ObtenerJsonVersionAsync(
        OracleConnection conn,
        OracleTransaction transaction,
        long versionFormularioId)
    {
        const string sql = @"
            SELECT VER_JSON
              FROM RL_MR_VERSIONES_FORMULARIO
             WHERE VER_ID = :versionId";
        await using var command = CrearComando(sql, conn, transaction);
        command.Parameters.Add(new OracleParameter("versionId", versionFormularioId));
        object? value = await command.ExecuteScalarAsync();
        return value?.ToString()
            ?? throw new InvalidOperationException($"No se encontró la definición de la versión {versionFormularioId}.");
    }

    private static Dictionary<string, string> LeerMappingsProyeccion(string definicionVersion)
    {
        using JsonDocument document = JsonDocument.Parse(definicionVersion);
        JsonElement root = document.RootElement;
        JsonElement mappingsElement = default;
        bool hasMappings = TryGetPropertyIgnoreCase(root, "proyecciones", out mappingsElement)
            || TryGetPropertyIgnoreCase(root, "projectionMappings", out mappingsElement)
            || TryGetPropertyIgnoreCase(root, "mappings", out mappingsElement);

        // Compatibilidad explícita para contratos históricos anteriores al esquema de mappings.
        if (!hasMappings)
        {
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["area"] = "area_principal",
                ["nivelInherente"] = "nivel_inherente",
                ["nivelResidual"] = "nivel_residual",
                ["respuesta"] = "respuesta_riesgo",
                ["dueno"] = "dueno_riesgo"
            };
        }

        if (mappingsElement.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidOperationException("Las proyecciones versionadas deben ser un arreglo.");
        }

        HashSet<string> allowedTargets = new(StringComparer.OrdinalIgnoreCase)
        {
            "area", "nivelInherente", "nivelResidual", "respuesta", "dueno"
        };
        Dictionary<string, string> mappings = new(StringComparer.OrdinalIgnoreCase);
        foreach (JsonElement mapping in mappingsElement.EnumerateArray())
        {
            string? target = LeerTexto(mapping, "target", "destino", "targetField");
            string? source = LeerTexto(mapping, "source", "campoOrigen", "sourceField");
            if (string.IsNullOrWhiteSpace(target) || string.IsNullOrWhiteSpace(source)
                || !allowedTargets.Contains(target) || !mappings.TryAdd(target, source))
            {
                throw new InvalidOperationException("El mapping de proyección es inválido, ambiguo o no permitido.");
            }
        }

        foreach (string target in allowedTargets)
        {
            if (!mappings.ContainsKey(target))
            {
                throw new InvalidOperationException($"Falta el mapping versionado para la proyección '{target}'.");
            }
        }

        return mappings;
    }

    private static string? ReadCatalogJsonText(JsonObject value, params string[] names)
    {
        foreach (string name in names)
        {
            if (value[name] is not JsonValue scalar) continue;
            if (scalar.TryGetValue<string>(out string? text)) return text;
            if (scalar.TryGetValue<long>(out long integer))
                return integer.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (scalar.TryGetValue<decimal>(out decimal number))
                return number.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        return null;
    }

    private static string? LeerTexto(JsonElement element, params string[] names)
    {
        foreach (string name in names)
        {
            if (TryGetPropertyIgnoreCase(element, name, out JsonElement value)
                && value.ValueKind == JsonValueKind.String)
            {
                return value.GetString();
            }
        }

        return null;
    }

    internal static string ObtenerTextoMapeado(
        IReadOnlyDictionary<string, string> mappings,
        string target,
        string legacySource,
        IReadOnlyDictionary<string, JsonElement> respuestas,
        IReadOnlyDictionary<string, JsonElement> calculados,
        string? canonicalSource = null)
    {
        string source = mappings.TryGetValue(target, out string? mappedSource)
            ? mappedSource
            : legacySource;
        if (!string.IsNullOrWhiteSpace(canonicalSource))
        {
            if (TryObtenerTexto(calculados, canonicalSource, out string? canonicalCalculated)) return canonicalCalculated!;
            if (TryObtenerTexto(respuestas, canonicalSource, out string? canonicalResponse)) return canonicalResponse!;
        }
        if (TryObtenerTexto(calculados, source, out string? calculado)) return calculado!;
        if (TryObtenerTexto(respuestas, source, out string? respuesta)) return respuesta!;
        throw new InvalidOperationException($"La proyección requiere el campo dinámico '{source}'.");
    }

    internal static string? ResolverClaveCampoCanonico(string definicionVersion, long campoCanonicoId) =>
        CampoCanonicoRegistry.ResolverClaveEnVersion(definicionVersion, campoCanonicoId);

    private static string ObtenerTextoRequerido(
        IReadOnlyDictionary<string, JsonElement> respuestas,
        IReadOnlyDictionary<string, JsonElement> calculados,
        string clave)
    {
        if (TryObtenerTexto(calculados, clave, out string? calculado)) return calculado!;
        if (TryObtenerTexto(respuestas, clave, out string? respuesta)) return respuesta!;
        throw new InvalidOperationException($"La proyección requiere el campo dinámico '{clave}'.");
    }

    private static bool TryObtenerTexto(IReadOnlyDictionary<string, JsonElement> origen, string clave, out string? valor)
    {
        valor = null;
        if (!origen.TryGetValue(clave, out JsonElement elemento)) return false;
        valor = elemento.ValueKind switch
        {
            JsonValueKind.String => elemento.GetString(),
            JsonValueKind.Number => elemento.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => elemento.GetRawText()
        };
        return !string.IsNullOrWhiteSpace(valor);
    }

    private static int? ObtenerEntero(IReadOnlyDictionary<string, JsonElement> origen, string clave)
    {
        if (!origen.TryGetValue(clave, out JsonElement elemento)) return null;
        if (elemento.ValueKind == JsonValueKind.Number && elemento.TryGetInt32(out int numero)) return numero;
        return elemento.ValueKind == JsonValueKind.String && int.TryParse(elemento.GetString(), out numero) ? numero : null;
    }

    private static void ValidarJson(string contenido, string nombreParametro)
    {
        try
        {
            using JsonDocument _ = JsonDocument.Parse(contenido);
        }
        catch (JsonException ex)
        {
            throw new ArgumentException("El contenido JSON no es válido.", nombreParametro, ex);
        }
    }

    private static string CalcularHash(string contenido)
    {
        using var sha = System.Security.Cryptography.SHA256.Create();
        return Convert.ToHexString(sha.ComputeHash(Encoding.UTF8.GetBytes(contenido))).ToLowerInvariant();
    }

    private static async Task<long?> BloquearFamiliaDeVersionAsync(
        OracleConnection conn, OracleTransaction trans, long versionId)
    {
        long familiaId;
        await using (var lookup = CrearComando(
            "SELECT VER_FAMILIA_ID FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=:versionId", conn, trans))
        {
            lookup.Parameters.Add(new OracleParameter("versionId", versionId));
            object? value = await lookup.ExecuteScalarAsync();
            if (value is null || value is DBNull) return null;
            familiaId = Convert.ToInt64(value, System.Globalization.CultureInfo.InvariantCulture);
        }

        await using var family = CrearComando(
            "SELECT FAM_ID FROM RL_MR_FAMILIAS_FORMULARIO WHERE FAM_ID=:familyId FOR UPDATE", conn, trans);
        family.Parameters.Add(new OracleParameter("familyId", familiaId));
        object? locked = await family.ExecuteScalarAsync();
        return locked is null || locked is DBNull
            ? null
            : Convert.ToInt64(locked, System.Globalization.CultureInfo.InvariantCulture);
    }

    private static OracleCommand CrearComando(string sql, OracleConnection conn, OracleTransaction? transaction = null)
    {
        var command = new OracleCommand(sql, conn) { BindByName = true };
        if (transaction is not null) command.Transaction = transaction;
        return command;
    }

    private static async Task<long> ObtenerSiguienteSecuenciaAsync(
        OracleConnection conn,
        OracleTransaction? transaction,
        string secuencia)
    {
        await using var cmd = CrearComando($"SELECT {secuencia}.NEXTVAL FROM DUAL", conn, transaction);
        return Convert.ToInt64(await cmd.ExecuteScalarAsync());
    }

    private static async Task<string> ObtenerCodigoRiesgoAsync(
        OracleConnection conn,
        OracleTransaction transaction,
        long riesgoId)
    {
        const string sql = @"
            SELECT RIE_CODIGO
              FROM RL_MR_RIESGOS
             WHERE RIE_ID = :riesgoId
               AND RIE_ACTIVO = 1";
        await using var cmd = CrearComando(sql, conn, transaction);
        cmd.Parameters.Add(new OracleParameter("riesgoId", riesgoId));
        return (await cmd.ExecuteScalarAsync())?.ToString()
            ?? throw new KeyNotFoundException($"No se encontró el riesgo activo {riesgoId}.");
    }

    private static async Task InsertarProyeccionAsync(
        OracleConnection conn,
        OracleTransaction transaction,
        long evaluacionId,
        string codigoRiesgo,
        ProyeccionEvaluacion proyeccion,
        string estado)
    {
        const string sql = @"
            INSERT INTO RL_MR_PROYECCIONES_EVALUACION (
                PROY_ID,
                PROY_EVALUACION_ID,
                PROY_CODIGO_RIESGO,
                PROY_AREA_PRINCIPAL,
                PROY_VRI,
                PROY_VRR,
                PROY_NIVEL_INHERENTE,
                PROY_NIVEL_RESIDUAL,
                PROY_RESPUESTA_RIESGO,
                PROY_ESTADO_EVALUACION,
                PROY_DUENO_RIESGO,
                PROY_FECHA_EVAL
            ) VALUES (
                SEQ_RL_MR_PROYECCIONES.NEXTVAL,
                :evaluacionId,
                :codigoRiesgo,
                :area,
                :vri,
                :vrr,
                :nivelInherente,
                :nivelResidual,
                :respuesta,
                :estado,
                :dueno,
                SYSDATE
            )";
        await using var cmd = CrearComando(sql, conn, transaction);
        cmd.Parameters.Add(new OracleParameter("evaluacionId", evaluacionId));
        cmd.Parameters.Add(new OracleParameter("codigoRiesgo", codigoRiesgo));
        cmd.Parameters.Add(new OracleParameter("area", proyeccion.Area));
        cmd.Parameters.Add(new OracleParameter("vri", proyeccion.Vri));
        cmd.Parameters.Add(new OracleParameter("vrr", proyeccion.Vrr));
        cmd.Parameters.Add(new OracleParameter("nivelInherente", proyeccion.NivelInherente));
        cmd.Parameters.Add(new OracleParameter("nivelResidual", proyeccion.NivelResidual));
        cmd.Parameters.Add(new OracleParameter("respuesta", proyeccion.Respuesta));
        cmd.Parameters.Add(new OracleParameter("estado", estado));
        cmd.Parameters.Add(new OracleParameter("dueno", proyeccion.Dueno));
        await cmd.ExecuteNonQueryAsync();
    }

    private static async Task<int> ActualizarProyeccionAsync(
        OracleConnection conn,
        OracleTransaction transaction,
        long evaluacionId,
        ProyeccionEvaluacion proyeccion)
    {
        const string sql = @"
            UPDATE RL_MR_PROYECCIONES_EVALUACION
               SET PROY_AREA_PRINCIPAL = :area,
                   PROY_VRI = :vri,
                   PROY_VRR = :vrr,
                   PROY_NIVEL_INHERENTE = :nivelInherente,
                   PROY_NIVEL_RESIDUAL = :nivelResidual,
                   PROY_RESPUESTA_RIESGO = :respuesta,
                   PROY_DUENO_RIESGO = :dueno,
                   PROY_FECHA_EVAL = SYSDATE
             WHERE PROY_EVALUACION_ID = :evaluacionId";
        await using var cmd = CrearComando(sql, conn, transaction);
        cmd.Parameters.Add(new OracleParameter("area", proyeccion.Area));
        cmd.Parameters.Add(new OracleParameter("vri", proyeccion.Vri));
        cmd.Parameters.Add(new OracleParameter("vrr", proyeccion.Vrr));
        cmd.Parameters.Add(new OracleParameter("nivelInherente", proyeccion.NivelInherente));
        cmd.Parameters.Add(new OracleParameter("nivelResidual", proyeccion.NivelResidual));
        cmd.Parameters.Add(new OracleParameter("respuesta", proyeccion.Respuesta));
        cmd.Parameters.Add(new OracleParameter("dueno", proyeccion.Dueno));
        cmd.Parameters.Add(new OracleParameter("evaluacionId", evaluacionId));
        return await cmd.ExecuteNonQueryAsync();
    }

    private static async Task EliminarProyeccionAsync(OracleConnection conn, OracleTransaction transaction, long evaluacionId)
    {
        const string sql = "DELETE FROM RL_MR_PROYECCIONES_EVALUACION WHERE PROY_EVALUACION_ID = :evaluacionId";
        await using var cmd = CrearComando(sql, conn, transaction);
        cmd.Parameters.Add(new OracleParameter("evaluacionId", evaluacionId));
        int eliminadas = await cmd.ExecuteNonQueryAsync();
        if (eliminadas > 1)
        {
            throw new InvalidOperationException($"La evaluación {evaluacionId} contiene más de una proyección.");
        }
    }

    private static async Task<string> ObtenerEstadoActualAsync(
        OracleConnection conn,
        OracleTransaction transaction,
        long evaluacionId)
    {
        const string sql = @"
            SELECT FLU_ESTADO
              FROM (
                    SELECT FLU_ESTADO
                      FROM RL_MR_FLUJOS_EVALUACION
                     WHERE FLU_EVALUACION_ID = :evaluacionId
                     ORDER BY FLU_FECHA DESC, FLU_ID DESC
                   )
             WHERE ROWNUM = 1";
        await using var cmd = CrearComando(sql, conn, transaction);
        cmd.Parameters.Add(new OracleParameter("evaluacionId", evaluacionId));
        return (await cmd.ExecuteScalarAsync())?.ToString() ?? "BORRADOR";
    }

    private static async Task InsertarFlujoAsync(
        OracleConnection conn,
        OracleTransaction transaction,
        long evaluacionId,
        string estado,
        string? motivo,
        long usuarioId)
    {
        const string sql = @"
            INSERT INTO RL_MR_FLUJOS_EVALUACION (
                FLU_ID,
                FLU_EVALUACION_ID,
                FLU_ESTADO,
                FLU_MOTIVO,
                FLU_USR_ID,
                FLU_FECHA
            ) VALUES (
                SEQ_RL_MR_FLUJOS.NEXTVAL,
                :evaluacionId,
                :estado,
                :motivo,
                :usuarioId,
                SYSDATE
            )";
        await using var cmd = CrearComando(sql, conn, transaction);
        cmd.Parameters.Add(new OracleParameter("evaluacionId", evaluacionId));
        cmd.Parameters.Add(new OracleParameter("estado", estado));
        cmd.Parameters.Add(new OracleParameter("motivo", motivo ?? (object)DBNull.Value));
        cmd.Parameters.Add(new OracleParameter("usuarioId", usuarioId));
        await cmd.ExecuteNonQueryAsync();
    }

    private static async Task<ReglaCalculoResuelta?> ResolverReglaVersionFormularioAsync(
        OracleConnection conn,
        OracleTransaction transaction,
        long versionFormularioId,
        bool exigirVigente)
    {
        string sqlVersion = @"
            SELECT v.VER_JSON
              FROM RL_MR_VERSIONES_FORMULARIO v
              JOIN RL_MR_FAMILIAS_FORMULARIO f ON f.FAM_ID = v.VER_FAMILIA_ID
             WHERE v.VER_ID = :versionId
               AND v.VER_ESTADO = 'PUBLISHED'";
        if (exigirVigente) sqlVersion += " AND v.VER_VIGENTE = 1 AND f.FAM_ACTIVO = 1 AND f.FAM_ARCHIVADA = 0";

        await using var cmdVersion = CrearComando(sqlVersion, conn, transaction);
        cmdVersion.Parameters.Add(new OracleParameter("versionId", versionFormularioId));
        object? jsonObj = await cmdVersion.ExecuteScalarAsync();
        if (jsonObj is null)
        {
            throw new InvalidOperationException($"La versión {versionFormularioId} no está publicada" + (exigirVigente ? " y vigente." : "."));
        }

        string versionJson = jsonObj.ToString()!;
        if (!TryExtraerReferenciaRegla(versionJson, out ReferenciaReglaDeclarada? referencia))
        {
            const string sqlVinculaciones = @"
                SELECT COUNT(*)
                  FROM RL_MR_FORMULA_USOS
                 WHERE FUS_VERSION_FORMULARIO_ID = :versionId";
            await using var cmdVinculaciones = CrearComando(sqlVinculaciones, conn, transaction);
            cmdVinculaciones.Parameters.Add(new OracleParameter("versionId", versionFormularioId));
            object? vinculacionesObj = await cmdVinculaciones.ExecuteScalarAsync();
            bool tieneVinculacionesGobernadas = vinculacionesObj is not null
                && Convert.ToInt64(vinculacionesObj, System.Globalization.CultureInfo.InvariantCulture) > 0;
            EvaluationCalculationClassification contract =
                EvaluationCalculationContractClassifier.Classify(versionJson, tieneVinculacionesGobernadas);
            if (contract.Mode is EvaluationCalculationMode.SinCalculo or EvaluationCalculationMode.Gobernado)
            {
                return null;
            }

            throw new InvalidOperationException("La versión publicada del formulario no declara código y versión de la regla de cálculo.");
        }

        const string sqlRegla = @"
            SELECT REG_ALGORITMO_ID
              FROM RL_MR_REGLAS_CALCULO
             WHERE REG_CODIGO = :codigo
               AND REG_VERSION = :version
               AND REG_ACTIVA = 1";
        await using var cmdRegla = CrearComando(sqlRegla, conn, transaction);
        cmdRegla.Parameters.Add(new OracleParameter("codigo", referencia!.Codigo));
        cmdRegla.Parameters.Add(new OracleParameter("version", referencia.Version));
        object? algoritmoObj = await cmdRegla.ExecuteScalarAsync();
        if (algoritmoObj is null || string.IsNullOrWhiteSpace(algoritmoObj.ToString()))
        {
            throw new InvalidOperationException($"La regla {referencia.Codigo} versión {referencia.Version} declarada por el formulario no existe o está inactiva.");
        }

        return new ReglaCalculoResuelta(
            referencia.Codigo,
            referencia.Version,
            algoritmoObj.ToString()!);
    }

    private static bool TryExtraerReferenciaRegla(string versionJson, out ReferenciaReglaDeclarada? referencia)
    {
        referencia = null;
        using JsonDocument document = JsonDocument.Parse(versionJson);
        JsonElement root = document.RootElement;
        if (TryExtraerReferenciaReglaDesdeElemento(root, out referencia))
        {
            return true;
        }

        if (TryGetPropertyIgnoreCase(root, "definicionFormulario", out JsonElement nested)
            && nested.ValueKind == JsonValueKind.Object
            && TryExtraerReferenciaReglaDesdeElemento(nested, out referencia))
        {
            return true;
        }

        return false;
    }

    private static bool TryExtraerReferenciaReglaDesdeElemento(JsonElement root, out ReferenciaReglaDeclarada? referencia)
    {
        referencia = null;

        foreach (string propertyName in new[] { "reglaCalculo", "regla_calculo" })
        {
            if (TryGetPropertyIgnoreCase(root, propertyName, out JsonElement regla)
                && TryLeerReferenciaRegla(regla, out ReferenciaReglaDeclarada? encontrada))
            {
                referencia = encontrada;
                return true;
            }
        }

        foreach (string propertyName in new[] { "reglas", "reglasCalculo", "reglas_calculo" })
        {
            if (!TryGetPropertyIgnoreCase(root, propertyName, out JsonElement reglas)) continue;
            if (reglas.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement regla in reglas.EnumerateArray())
                {
                    if (TryLeerReferenciaRegla(regla, out ReferenciaReglaDeclarada? encontrada))
                    {
                        referencia = encontrada;
                        return true;
                    }
                }
            }
            else if (reglas.ValueKind == JsonValueKind.Object)
            {
                if (TryLeerReferenciaRegla(reglas, out ReferenciaReglaDeclarada? directa))
                {
                    referencia = directa;
                    return true;
                }
                foreach (JsonProperty property in reglas.EnumerateObject())
                {
                    if (TryLeerReferenciaRegla(property.Value, out ReferenciaReglaDeclarada? encontrada))
                    {
                        referencia = encontrada;
                        return true;
                    }
                }
            }
        }

        return false;
    }

    private static bool TryLeerReferenciaRegla(JsonElement element, out ReferenciaReglaDeclarada? referencia)
    {
        referencia = null;
        if (element.ValueKind != JsonValueKind.Object) return false;
        if (!TryGetPropertyIgnoreCase(element, "codigo", out JsonElement codigoElement)
            || !TryGetPropertyIgnoreCase(element, "version", out JsonElement versionElement))
        {
            return false;
        }
        string? codigo = codigoElement.GetString();
        string? version = versionElement.GetString();
        if (string.IsNullOrWhiteSpace(codigo) || string.IsNullOrWhiteSpace(version)) return false;
        referencia = new ReferenciaReglaDeclarada(codigo.Trim(), version.Trim());
        return true;
    }

    private static bool TryGetPropertyIgnoreCase(JsonElement element, string propertyName, out JsonElement value)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonProperty property in element.EnumerateObject())
            {
                if (string.Equals(property.Name, propertyName, StringComparison.OrdinalIgnoreCase))
                {
                    value = property.Value;
                    return true;
                }
            }
        }
        value = default;
        return false;
    }

    private static string LeerTexto(JsonElement element, string propiedad, string predeterminado)
    {
        return TryGetPropertyIgnoreCase(element, propiedad, out JsonElement value)
            && value.ValueKind == JsonValueKind.String
                ? value.GetString() ?? predeterminado
                : predeterminado;
    }

    private static string? LeerTextoNullable(JsonElement element, string propiedad)
    {
        return TryGetPropertyIgnoreCase(element, propiedad, out JsonElement value)
            && value.ValueKind == JsonValueKind.String
                ? value.GetString()
                : null;
    }

    private static int LeerEntero(JsonElement element, string propiedad, int predeterminado)
    {
        return TryGetPropertyIgnoreCase(element, propiedad, out JsonElement value)
            && value.ValueKind == JsonValueKind.Number
            && value.TryGetInt32(out int numero)
                ? numero
                : predeterminado;
    }

    private static int? LeerEnteroEnRangoNullable(JsonElement element, int minimo, int maximo, params string[] propiedades)
    {
        foreach (string propiedad in propiedades)
        {
            if (TryGetPropertyIgnoreCase(element, propiedad, out JsonElement value))
            {
                if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int numero))
                {
                    return Math.Clamp(numero, minimo, maximo);
                }

                if (value.ValueKind == JsonValueKind.String
                    && int.TryParse(value.GetString(), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int textoNumero))
                {
                    return Math.Clamp(textoNumero, minimo, maximo);
                }
            }
        }

        return null;
    }

    private static long? LeerLongNullable(JsonElement element, string propiedad)
    {
        return TryGetPropertyIgnoreCase(element, propiedad, out JsonElement value)
            && value.ValueKind == JsonValueKind.Number
            && value.TryGetInt64(out long numero)
                ? numero
                : null;
    }

    private static bool LeerBooleano(JsonElement element, string propiedad, bool predeterminado)
    {
        return TryGetPropertyIgnoreCase(element, propiedad, out JsonElement value)
            ? value.ValueKind switch
            {
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                _ => predeterminado
            }
            : predeterminado;
    }

    private static string SerializarEstadoVersion(
        long versionId,
        long familiaId,
        string familiaCodigo,
        string estado,
        bool vigente,
        string evento) =>
        JsonSerializer.Serialize(new
        {
            Evento = evento,
            VERSION_ID = versionId,
            FAMILY_ID = familiaId,
            FAMILY_CODE = familiaCodigo,
            VERSION_STATE = estado,
            VERSION_CURRENT = vigente
        });

    private sealed record VersionAuditSnapshot(long Id, string State, bool Current);

    private sealed record ProyeccionEvaluacion(
        string Area,
        int Vri,
        int Vrr,
        string NivelInherente,
        string NivelResidual,
        string Respuesta,
        string Dueno);

    private sealed record ReferenciaReglaDeclarada(string Codigo, string Version);

    private sealed record ReglaCalculoResuelta(string Codigo, string Version, string AlgoritmoId);
}
