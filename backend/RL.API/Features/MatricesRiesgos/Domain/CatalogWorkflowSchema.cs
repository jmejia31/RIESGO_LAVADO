using System.Globalization;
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
