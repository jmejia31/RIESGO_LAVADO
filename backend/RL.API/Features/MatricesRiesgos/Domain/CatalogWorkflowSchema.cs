using System.Globalization;
using Oracle.ManagedDataAccess.Client;

namespace RL.API.Features.MatricesRiesgos.Domain;

/// <summary>Detects the additive catalog governance schema without mutating the database.</summary>
public static class CatalogWorkflowSchema
{
    private static readonly string[] RequiredCatalogColumns =
    [
        "CAT_VERSION", "CAT_ESTADO", "CAT_HASH", "CAT_ROL_SEMANTICO",
        "CAT_CREADOR_ID", "CAT_APROBADOR_ID", "CAT_FECHA_APROBACION", "CAT_COMENTARIO_APROBACION"
    ];

    public static void EnsureLibraryAvailable(bool snapshotsAvailable, bool versionedCatalogColumnsAvailable)
    {
        if (!snapshotsAvailable || !versionedCatalogColumnsAvailable)
            throw new InvalidOperationException(
                "No se pudo cargar la biblioteca institucional de catálogos: faltan la tabla/versiones de revisiones o las columnas de gobernanza requeridas. No se creó ni se guardó el borrador; aplique y verifique el paquete estructural autorizado.");
    }

    public static async Task<bool> IsAvailableAsync(OracleConnection connection, OracleTransaction? transaction = null)
    {
        ArgumentNullException.ThrowIfNull(connection);
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = @"SELECT COUNT(DISTINCT COLUMN_NAME)
            FROM USER_TAB_COLUMNS
            WHERE TABLE_NAME = 'RL_MR_CATALOGOS'
              AND COLUMN_NAME IN (:c1,:c2,:c3,:c4,:c5,:c6,:c7,:c8)";
        for (var index = 0; index < RequiredCatalogColumns.Length; index++)
            command.Parameters.Add(new OracleParameter($"c{index + 1}", RequiredCatalogColumns[index]));
        return Convert.ToInt32(await command.ExecuteScalarAsync(), CultureInfo.InvariantCulture) == RequiredCatalogColumns.Length;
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
