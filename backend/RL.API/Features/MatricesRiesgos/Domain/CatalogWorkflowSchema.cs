using System.Globalization;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Oracle.ManagedDataAccess.Client;

namespace RL.API.Features.MatricesRiesgos.Domain;

/// <summary>Detects the additive catalog governance schema without mutating the database.</summary>
public static class CatalogWorkflowSchema
{
    private static readonly string[] RequiredBaseCatalogColumns =
    [
        "CAT_ID", "CAT_CODIGO", "CAT_NOMBRE", "CAT_ACTIVO"
    ];

    private static readonly string[] RequiredRevisionColumns =
    [
        "CREV_ID", "CREV_CATALOGO_ID", "CREV_VERSION", "CREV_HASH", "CREV_SNAPSHOT_JSON", "CREV_USR_ID"
    ];

    private static readonly string[] RequiredCatalogColumns =
    [
        "CAT_VERSION", "CAT_ESTADO", "CAT_HASH", "CAT_ROL_SEMANTICO",
        "CAT_CREADOR_ID", "CAT_APROBADOR_ID", "CAT_FECHA_APROBACION", "CAT_COMENTARIO_APROBACION"
    ];

    public static void EnsureLibraryAvailable(CatalogLibrarySchemaState schemaState)
    {
        if (schemaState is not (CatalogLibrarySchemaState.BasePersisted or CatalogLibrarySchemaState.Governed))
            throw new InvalidOperationException(
                "No se pudo cargar la biblioteca institucional de catálogos: RL_MR_CATALOGOS o RL_MR_CATALOGOS_REVISIONES está ausente o tiene una estructura incompleta/inconsistente. No se creó ni se guardó el borrador.");
    }

    public static async Task<CatalogLibrarySchemaState> InspectAsync(OracleConnection connection, OracleTransaction? transaction = null)
    {
        ArgumentNullException.ThrowIfNull(connection);
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = @"SELECT
                (SELECT COUNT(DISTINCT COLUMN_NAME) FROM USER_TAB_COLUMNS
                  WHERE TABLE_NAME='RL_MR_CATALOGOS' AND COLUMN_NAME IN ('CAT_ID','CAT_CODIGO','CAT_NOMBRE','CAT_ACTIVO')),
                (SELECT COUNT(DISTINCT COLUMN_NAME) FROM USER_TAB_COLUMNS
                  WHERE TABLE_NAME='RL_MR_CATALOGOS_REVISIONES' AND COLUMN_NAME IN ('CREV_ID','CREV_CATALOGO_ID','CREV_VERSION','CREV_HASH','CREV_SNAPSHOT_JSON','CREV_USR_ID')),
                (SELECT COUNT(DISTINCT COLUMN_NAME) FROM USER_TAB_COLUMNS
                  WHERE TABLE_NAME='RL_MR_CATALOGOS' AND COLUMN_NAME IN (:c1,:c2,:c3,:c4,:c5,:c6,:c7,:c8))
            FROM DUAL";
        for (var index = 0; index < RequiredCatalogColumns.Length; index++)
            command.Parameters.Add(new OracleParameter($"c{index + 1}", RequiredCatalogColumns[index]));

        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
            return CatalogLibrarySchemaState.Incomplete;

        return Classify(
            Convert.ToInt32(reader[0], CultureInfo.InvariantCulture),
            Convert.ToInt32(reader[1], CultureInfo.InvariantCulture),
            Convert.ToInt32(reader[2], CultureInfo.InvariantCulture));
    }

    public static CatalogLibrarySchemaState Classify(int baseCatalogColumns, int revisionColumns, int governanceColumns)
    {
        if (baseCatalogColumns != RequiredBaseCatalogColumns.Length || revisionColumns != RequiredRevisionColumns.Length)
            return CatalogLibrarySchemaState.Incomplete;
        return governanceColumns switch
        {
            0 => CatalogLibrarySchemaState.BasePersisted,
            8 => CatalogLibrarySchemaState.Governed,
            _ => CatalogLibrarySchemaState.Inconsistent
        };
    }

    public static void EnsureNoMissingCatalogRevisions(int catalogsWithoutRevision)
    {
        if (catalogsWithoutRevision > 0)
            throw new InvalidOperationException(
                $"La biblioteca institucional está incompleta: hay {catalogsWithoutRevision} catálogo(s) activo(s) sin revisión persistida. No se creó ni se guardó el borrador.");
    }

    public static string CanonicalCatalogCode(string code) => (code ?? string.Empty).Trim().ToUpperInvariant();

    public static void EnsureCanonicalIdentityConsistency(
        IEnumerable<(string Code, bool Active)> catalogRows, CatalogLibrarySchemaState schemaState)
    {
        ArgumentNullException.ThrowIfNull(catalogRows);
        foreach (var group in catalogRows
                     .Where(row => !string.IsNullOrWhiteSpace(row.Code))
                     .GroupBy(row => CanonicalCatalogCode(row.Code), StringComparer.Ordinal))
        {
            var rows = group.ToArray();
            if (rows.Length <= 1) continue;

            // Governed catalogs intentionally keep immutable versions as rows.
            // That is unambiguous only when their technical code spelling is
            // identical and at most one revision is active. The persisted-only
            // model has no row-version contract, so any duplicate identity is
            // ambiguous, including an active row beside a retired one.
            bool validGovernedHistory = schemaState == CatalogLibrarySchemaState.Governed
                && rows.Count(row => row.Active) <= 1;
            if (!validGovernedHistory)
                throw new InvalidOperationException(
                    $"La biblioteca contiene más de una identidad física para el código canónico {group.Key}. No se eligió ni modificó ningún registro; se requiere reconciliación controlada.");
        }
    }

    /// <summary>
    /// Serializes catalog identity writes across API instances using a stable
    /// row in the existing family table. This avoids an unsafe SELECT FOR
    /// UPDATE on a missing catalog row and requires no schema change.
    /// </summary>
    public static async Task LockCatalogIdentityWritesAsync(
        OracleConnection connection, OracleTransaction transaction, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(transaction);
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = @"SELECT FAM_ID FROM RL_MR_FAMILIAS_FORMULARIO
            WHERE FAM_ID=(SELECT MIN(FAM_ID) FROM RL_MR_FAMILIAS_FORMULARIO) FOR UPDATE";
        object? result = await command.ExecuteScalarAsync(cancellationToken);
        if (result is null or DBNull)
            throw new InvalidOperationException("No se pudo adquirir el bloqueo transaccional de identidad de catálogos; la operación se canceló sin cambios.");
    }

    public static async Task EnsureCanonicalIdentityConsistencyAsync(
        OracleConnection connection, OracleTransaction? transaction, CatalogLibrarySchemaState schemaState,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(connection);
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT CAT_CODIGO,CAT_ACTIVO FROM RL_MR_CATALOGOS ORDER BY CAT_ID";
        var rows = new List<(string Code, bool Active)>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            rows.Add((reader.GetString(0), Convert.ToInt32(reader[1], CultureInfo.InvariantCulture) == 1));
        EnsureCanonicalIdentityConsistency(rows, schemaState);
    }

    public static async Task EnsureCatalogIdentityConsistencyAsync(
        OracleConnection connection, OracleTransaction? transaction, string code,
        CatalogLibrarySchemaState schemaState, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(connection);
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = @"SELECT CAT_CODIGO,CAT_ACTIVO FROM RL_MR_CATALOGOS
            WHERE UPPER(TRIM(CAT_CODIGO))=UPPER(TRIM(:codigo)) ORDER BY CAT_ID";
        command.Parameters.Add(new OracleParameter("codigo", code.Trim()));
        var rows = new List<(string Code, bool Active)>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            rows.Add((reader.GetString(0), Convert.ToInt32(reader[1], CultureInfo.InvariantCulture) == 1));
        EnsureCanonicalIdentityConsistency(rows, schemaState);
    }

    public static async Task EnsureCatalogRevisionsCompleteAsync(OracleConnection connection, OracleTransaction? transaction = null)
    {
        ArgumentNullException.ThrowIfNull(connection);
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = @"SELECT COUNT(*)
            FROM RL_MR_CATALOGOS c
            LEFT JOIN RL_MR_CATALOGOS_REVISIONES r ON r.CREV_CATALOGO_ID=c.CAT_ID
            WHERE c.CAT_ACTIVO=1 AND r.CREV_ID IS NULL";
        int missing = Convert.ToInt32(await command.ExecuteScalarAsync(), CultureInfo.InvariantCulture);
        EnsureNoMissingCatalogRevisions(missing);
    }

    public static async Task<bool> IsAvailableAsync(OracleConnection connection, OracleTransaction? transaction = null)
    {
        CatalogLibrarySchemaState state = await InspectAsync(connection, transaction);
        EnsureLibraryAvailable(state);
        return state == CatalogLibrarySchemaState.Governed;
    }

    public static async Task<bool> AreSnapshotsAvailableAsync(OracleConnection connection, OracleTransaction? transaction = null)
    {
        ArgumentNullException.ThrowIfNull(connection);
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = @"SELECT COUNT(DISTINCT COLUMN_NAME)
            FROM USER_TAB_COLUMNS
            WHERE TABLE_NAME = 'RL_MR_CATALOGOS_REVISIONES'
              AND COLUMN_NAME IN ('CREV_ID','CREV_CATALOGO_ID','CREV_VERSION','CREV_HASH','CREV_SNAPSHOT_JSON','CREV_USR_ID')";
        return Convert.ToInt32(await command.ExecuteScalarAsync(), CultureInfo.InvariantCulture) == 6;
    }
}

public enum CatalogLibrarySchemaState
{
    Incomplete,
    Inconsistent,
    BasePersisted,
    Governed
}
