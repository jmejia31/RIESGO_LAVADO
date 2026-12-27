using System.Data;
using Oracle.ManagedDataAccess.Client;
using RL.API.Features.MatricesRiesgos.Contracts;
using RL.API.Features.MatricesRiesgos.Domain;
using RL.API.Infrastructure.Database;

namespace RL.API.Features.MatricesRiesgos.Persistence;

public sealed record DynamicEvaluationSnapshot(
    long EvaluationId,
    long RiskId,
    string RiskCode,
    string RiskName,
    string? RiskDescription,
    long FamilyId,
    string FamilyCode,
    string FamilyName,
    bool FamilyActive,
    bool FamilyArchived,
    long VersionId,
    string VersionCode,
    int VersionNumber,
    string VersionState,
    string VersionHash,
    bool VersionCurrent,
    string VersionJson,
    long RegistradorId,
    string RegistradorNombre,
    string? RegistradorEmail,
    string Estado,
    DateTime FechaRegistro,
    int VersionRow,
    string EvaluationDataJson,
    string? EvaluationCalcJson,
    int ControlesCount,
    int PlanesCount,
    bool TieneProyeccionInstitucional,
    int QueryCount)
{
    public IReadOnlyList<DynamicEvaluationControlDto> Controles { get; init; } = Array.Empty<DynamicEvaluationControlDto>();
}

public sealed class DynamicEvaluationProjectionIntegrityException(string message) : InvalidOperationException(message);

public interface IDynamicEvaluationProjectionReadRepository
{
    Task<DynamicEvaluationSnapshot?> ReadAsync(long evaluationId, long userId, CancellationToken cancellationToken);
    Task<IReadOnlyDictionary<long, DynamicEvaluationSnapshot>> ReadManyAsync(
        IReadOnlyCollection<long> evaluationIds,
        long userId,
        CancellationToken cancellationToken);
}

/// <summary>
/// Strictly read-only Oracle loader for dynamic historical evaluation projections.
/// Resolves EVA_ID -> EVA_VERSION_ID -> VER_ID -> VER_FAMILIA_ID by exact foreign keys,
/// never substituting the historical version with the current version and never mutating state.
/// </summary>
public sealed class DynamicEvaluationProjectionReadRepository(OracleDbContext database)
    : IDynamicEvaluationProjectionReadRepository
{
    private const int BatchSize = 500;

    public async Task<DynamicEvaluationSnapshot?> ReadAsync(
        long evaluationId,
        long userId,
        CancellationToken cancellationToken)
    {
        if (evaluationId <= 0 || userId <= 0)
        {
            return null;
        }

        IReadOnlyDictionary<long, DynamicEvaluationSnapshot> batch =
            await ReadManyAsync([evaluationId], userId, cancellationToken).ConfigureAwait(false);
        return batch.GetValueOrDefault(evaluationId);
    }

    public async Task<IReadOnlyDictionary<long, DynamicEvaluationSnapshot>> ReadManyAsync(
        IReadOnlyCollection<long> evaluationIds,
        long userId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(evaluationIds);
        if (userId <= 0 || evaluationIds.Any(id => id <= 0))
        {
            throw new ArgumentOutOfRangeException(
                nameof(evaluationIds),
                "Los identificadores de evaluación y usuario deben ser positivos.");
        }

        long[] ids = evaluationIds.Distinct().Order().ToArray();
        if (ids.Length == 0)
        {
            return new Dictionary<long, DynamicEvaluationSnapshot>();
        }

        cancellationToken.ThrowIfCancellationRequested();
        await using OracleConnection connection = database.CreateConnection();
        connection.UseHourOffsetForUnsupportedTimezone = true;
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        await using OracleTransaction transaction = connection.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            var result = new Dictionary<long, DynamicEvaluationSnapshot>(ids.Length);
            int batchCount = (ids.Length + BatchSize - 1) / BatchSize;
            int totalQueryCount = checked(batchCount * 3);

            foreach (long[] batch in ids.Chunk(BatchSize))
            {
                cancellationToken.ThrowIfCancellationRequested();
                (string inSql, List<OracleParameter> parameters) = BuildInClause(batch, "eva");
                Dictionary<long, IReadOnlyList<DynamicEvaluationControlDto>> controls = await ReadControlsAsync(
                    connection,
                    transaction,
                    inSql,
                    parameters,
                    cancellationToken).ConfigureAwait(false);
                Dictionary<long, int> plansCounts = await ReadCountsAsync(
                    connection,
                    transaction,
                    $"SELECT PLA_EVALUACION_ID, COUNT(*) FROM RL_MR_PLANES WHERE PLA_EVALUACION_ID IN ({inSql}) GROUP BY PLA_EVALUACION_ID",
                    parameters,
                    cancellationToken).ConfigureAwait(false);

                string sql = $@"
SELECT e.EVA_ID,
       e.EVA_RIESGO_ID,
       r.RIE_CODIGO,
       r.RIE_NOMBRE,
       r.RIE_DESCRIPCION,
       fam.FAM_ID,
       fam.FAM_CODIGO,
       fam.FAM_NOMBRE,
       fam.FAM_ACTIVO,
       NVL(fam.FAM_ARCHIVADA, 0) AS FAM_ARCHIVADA,
       v.VER_ID,
       v.VER_CODIGO,
       v.VER_VERSION,
       v.VER_ESTADO,
       v.VER_HASH,
       v.VER_VIGENTE,
       v.VER_JSON,
       e.EVA_USR_REGISTRO,
       TRIM(NVL(u.USR_NOMBRE, '') || ' ' || NVL(u.USR_APELLIDO, '')) AS REGISTRADOR_NOMBRE,
       u.USR_EMAIL,
       NVL(f.FLU_ESTADO, 'BORRADOR') AS ESTADO,
       e.EVA_FECHA_REGISTRO,
       e.EVA_VERSION_ROW,
       e.EVA_DATOS_JSON,
       e.EVA_CALCULOS_JSON,
       CASE WHEN p.PROY_EVALUACION_ID IS NOT NULL THEN 1 ELSE 0 END AS TIENE_PROYECCION,
       r.RIE_ID AS RESOLVED_RISK_ID
  FROM RL_MR_EVALUACIONES_RIESGO e
  LEFT JOIN RL_MR_RIESGOS r
    ON r.RIE_ID = e.EVA_RIESGO_ID
  LEFT JOIN RL_MR_VERSIONES_FORMULARIO v
    ON v.VER_ID = e.EVA_VERSION_ID
  LEFT JOIN RL_MR_FAMILIAS_FORMULARIO fam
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
    ON f.FLU_EVALUACION_ID = e.EVA_ID
 WHERE e.EVA_ACTIVO = 1
   AND e.EVA_ID IN ({inSql})";

                await using OracleCommand cmd = CreateCommand(connection, transaction, sql, parameters);
                await using OracleDataReader reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
                while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                {
                    long evaId = reader.GetInt64(0);
                    if (reader.IsDBNull(26) || reader.IsDBNull(5) || reader.IsDBNull(10))
                    {
                        throw new DynamicEvaluationProjectionIntegrityException(
                            $"La evaluación {evaId} conserva una relación incompleta con su riesgo, versión histórica o familia; no se aplicó sustitución ni recuperación automática.");
                    }

                    long registradorId = reader.GetInt64(17);
                    string? regNombreRaw = reader.IsDBNull(18) ? null : reader.GetString(18);
                    string? regEmailRaw = reader.IsDBNull(19) ? null : reader.GetString(19);
                    string registradorNombre = !string.IsNullOrWhiteSpace(regNombreRaw)
                        ? TextoVisibleUtf8Normalizer.Normalizar(regNombreRaw.Trim())
                        : (!string.IsNullOrWhiteSpace(regEmailRaw)
                            ? regEmailRaw.Trim()
                            : $"Usuario #{registradorId}");

                    result[evaId] = new DynamicEvaluationSnapshot(
                        EvaluationId: evaId,
                        RiskId: reader.GetInt64(1),
                        RiskCode: reader.GetString(2),
                        RiskName: TextoVisibleUtf8Normalizer.Normalizar(reader.GetString(3)),
                        RiskDescription: reader.IsDBNull(4) ? null : TextoVisibleUtf8Normalizer.Normalizar(reader.GetString(4)),
                        FamilyId: reader.GetInt64(5),
                        FamilyCode: reader.GetString(6),
                        FamilyName: TextoVisibleUtf8Normalizer.Normalizar(reader.GetString(7)),
                        FamilyActive: Convert.ToInt32(reader.GetValue(8)) == 1,
                        FamilyArchived: Convert.ToInt32(reader.GetValue(9)) == 1,
                        VersionId: reader.GetInt64(10),
                        VersionCode: reader.GetString(11),
                        VersionNumber: reader.GetInt32(12),
                        VersionState: reader.GetString(13),
                        VersionHash: reader.IsDBNull(14) ? string.Empty : reader.GetString(14),
                        VersionCurrent: Convert.ToInt32(reader.GetValue(15)) == 1,
                        VersionJson: reader.IsDBNull(16) ? string.Empty : reader.GetString(16),
                        RegistradorId: registradorId,
                        RegistradorNombre: registradorNombre,
                        RegistradorEmail: string.IsNullOrWhiteSpace(regEmailRaw) ? null : regEmailRaw.Trim(),
                        Estado: reader.GetString(20),
                        FechaRegistro: reader.GetDateTime(21),
                        VersionRow: Convert.ToInt32(reader.GetDecimal(22)),
                        EvaluationDataJson: reader.IsDBNull(23) ? string.Empty : reader.GetString(23),
                        EvaluationCalcJson: reader.IsDBNull(24) ? null : reader.GetString(24),
                        ControlesCount: controls.GetValueOrDefault(evaId, Array.Empty<DynamicEvaluationControlDto>()).Count,
                        PlanesCount: plansCounts.GetValueOrDefault(evaId, 0),
                        TieneProyeccionInstitucional: Convert.ToInt32(reader.GetValue(25)) == 1,
                        QueryCount: totalQueryCount)
                    {
                        Controles = controls.GetValueOrDefault(evaId, Array.Empty<DynamicEvaluationControlDto>())
                    };
                }
            }

            return result;
        }
        finally
        {
            await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
        }
    }

    private static async Task<Dictionary<long, int>> ReadCountsAsync(
        OracleConnection connection,
        OracleTransaction transaction,
        string sql,
        IReadOnlyList<OracleParameter> parameters,
        CancellationToken cancellationToken)
    {
        var counts = new Dictionary<long, int>();
        await using OracleCommand cmd = CreateCommand(connection, transaction, sql, parameters);
        await using OracleDataReader reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            counts[reader.GetInt64(0)] = Convert.ToInt32(reader.GetValue(1));
        }

        return counts;
    }

    private static async Task<Dictionary<long, IReadOnlyList<DynamicEvaluationControlDto>>> ReadControlsAsync(
        OracleConnection connection,
        OracleTransaction transaction,
        string inSql,
        IReadOnlyList<OracleParameter> parameters,
        CancellationToken cancellationToken)
    {
        const string controlColumns = "c.CON_ID,c.CON_EVALUACION_ID,c.CON_TIPO,c.CON_DESCRIPCION,c.CON_AUTOMATIZACION,c.CON_ESTADO,c.CON_ESTADO_MONITOREO,c.CON_EFECTIVIDAD_MONITOREO";
        string sql = $@"SELECT {controlColumns},eco.ECO_ID,eco.ECO_EFECTIVIDAD,eco.ECO_COMENTARIO
FROM RL_MR_CONTROLES_RIESGO c
LEFT JOIN RL_MR_EVALUACIONES_CONTROL eco ON eco.ECO_CONTROL_ID=c.CON_ID
WHERE c.CON_EVALUACION_ID IN ({inSql})
ORDER BY c.CON_EVALUACION_ID,c.CON_ID,eco.ECO_ID DESC";
        var byControl = new Dictionary<long, ControlProjectionBuilder>();
        var byEvaluation = new Dictionary<long, List<long>>();
        await using OracleCommand cmd = CreateCommand(connection, transaction, sql, parameters);
        await using OracleDataReader reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            long controlId = reader.GetInt64(0);
            if (!byControl.TryGetValue(controlId, out ControlProjectionBuilder? control))
            {
                long evaluationId = reader.GetInt64(1);
                control = new ControlProjectionBuilder(
                    evaluationId,
                    controlId,
                    reader.GetString(2),
                    TextoVisibleUtf8Normalizer.Normalizar(reader.GetString(3)),
                    reader.GetString(4),
                    reader.GetString(5),
                    reader.IsDBNull(6) ? null : reader.GetString(6),
                    reader.IsDBNull(7) ? null : reader.GetDecimal(7));
                byControl.Add(controlId, control);
                if (!byEvaluation.TryGetValue(evaluationId, out List<long>? controlIds))
                {
                    byEvaluation[evaluationId] = controlIds = [];
                }
                controlIds.Add(controlId);
            }

            if (!reader.IsDBNull(8))
            {
                control.History.Add(new DynamicControlEffectivenessHistoryDto(
                    reader.GetInt64(8),
                    reader.GetDecimal(9),
                    reader.IsDBNull(10) ? null : TextoVisibleUtf8Normalizer.Normalizar(reader.GetString(10))));
            }
        }

        return byEvaluation.ToDictionary(
            entry => entry.Key,
            entry => (IReadOnlyList<DynamicEvaluationControlDto>)entry.Value.Select(controlId => byControl[controlId].Build()).ToArray());
    }

    private sealed class ControlProjectionBuilder(
        long evaluationId,
        long controlId,
        string type,
        string description,
        string automation,
        string status,
        string? monitoringStatus,
        decimal? monitoringEffectiveness)
    {
        public List<DynamicControlEffectivenessHistoryDto> History { get; } = [];

        public DynamicEvaluationControlDto Build() => new(
            evaluationId,
            controlId,
            type,
            description,
            automation,
            status,
            monitoringStatus,
            monitoringEffectiveness,
            History.ToArray());
    }

    private static (string Sql, List<OracleParameter> Parameters) BuildInClause(long[] ids, string prefix)
    {
        var names = new string[ids.Length];
        var parameters = new List<OracleParameter>(ids.Length);
        for (int i = 0; i < ids.Length; i++)
        {
            string name = $"{prefix}{i}";
            names[i] = $":{name}";
            parameters.Add(new OracleParameter(name, ids[i]));
        }

        return (string.Join(",", names), parameters);
    }

    private static OracleCommand CreateCommand(
        OracleConnection connection,
        OracleTransaction transaction,
        string sql,
        IReadOnlyList<OracleParameter> parameters)
    {
        OracleCommand cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.BindByName = true;
        cmd.CommandText = sql;
        foreach (OracleParameter p in parameters)
        {
            cmd.Parameters.Add(new OracleParameter(p.ParameterName, p.Value));
        }

        return cmd;
    }
}
