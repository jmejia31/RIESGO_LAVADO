using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using RL.API.Features.MatricesRiesgos.Contracts;
using RL.API.Features.MatricesRiesgos.Domain;
using RL.API.Features.MatricesRiesgos.Persistence;
using RL.API.Shared.Results;

namespace RL.API.Features.MatricesRiesgos.Application;

public interface IDynamicEvaluationProjectionService
{
    Task<ServiceResult<DynamicEvaluationProjectionDto>> GetAsync(
        long evaluationId,
        long userId,
        CancellationToken cancellationToken);

    Task<ServiceResult<IReadOnlyDictionary<long, DynamicEvaluationProjectionDto>>> GetManyAsync(
        IReadOnlyCollection<long> evaluationIds,
        long userId,
        CancellationToken cancellationToken);
}

/// <summary>
/// Reusable read-only projection service for the exact persisted definition of each evaluation,
/// single-evaluation detail (P07) and set-based batches (future P12).
/// </summary>
public sealed class DynamicEvaluationProjectionService(
    IDynamicEvaluationProjectionReadRepository repository,
    DynamicEvaluationProjectionMapper mapper,
    ILogger<DynamicEvaluationProjectionService> logger,
    IDynamicCanonicalFieldProjectionService? canonicalFieldProjection = null,
    VersionedCalculationRuntimeService? versionedRuntime = null)
    : IDynamicEvaluationProjectionService
{
    public async Task<ServiceResult<DynamicEvaluationProjectionDto>> GetAsync(
        long evaluationId,
        long userId,
        CancellationToken cancellationToken)
    {
        if (evaluationId <= 0 || userId <= 0)
        {
            return ServiceResult<DynamicEvaluationProjectionDto>.BadRequest(
                "La evaluación y el usuario deben ser válidos.");
        }

        Stopwatch timer = Stopwatch.StartNew();
        try
        {
            DynamicEvaluationSnapshot? snapshot =
                await repository.ReadAsync(evaluationId, userId, cancellationToken).ConfigureAwait(false);
            if (snapshot is null)
            {
                return ServiceResult<DynamicEvaluationProjectionDto>.NotFound(
                    "No se encontró la evaluación solicitada o no está disponible para consulta.");
            }

            snapshot = await EnrichMissingCalculationsAsync(snapshot).ConfigureAwait(false);
            DynamicEvaluationProjectionDto projection = mapper.Map(snapshot);
            long[] canonicalFieldIds = projection.Secciones.SelectMany(section => section.Campos)
                .Where(field => field.CampoCanonicoId.HasValue)
                .Select(field => field.CampoCanonicoId!.Value)
                .Distinct()
                .ToArray();
            if (canonicalFieldProjection is not null && canonicalFieldIds.Length > 0)
            {
                ServiceResult<IReadOnlyDictionary<long, IReadOnlyDictionary<long, DynamicCanonicalFieldValue>>> operational =
                    await canonicalFieldProjection.GetManyAsync([evaluationId], userId, canonicalFieldIds, cancellationToken)
                        .ConfigureAwait(false);
                if (!operational.Success || operational.Data is null)
                {
                    return new(false, null, operational.Message, operational.StatusCode);
                }

                projection = mapper.ApplyCanonicalFields(
                    projection,
                    operational.Data.GetValueOrDefault(evaluationId)
                        ?? new Dictionary<long, DynamicCanonicalFieldValue>());
            }
            timer.Stop();
            logger.LogInformation(
                "Detalle dinámico histórico proyectado. EvaluationId={EvaluationId}, VersionId={VersionId}, FamilyId={FamilyId}, FieldCount={FieldCount}, DurationMs={DurationMs}",
                projection.EvaluationId,
                projection.VersionId,
                projection.FamilyId,
                projection.TotalCampos,
                timer.ElapsedMilliseconds);
            return ServiceResult<DynamicEvaluationProjectionDto>.Ok(projection);
        }
        catch (DynamicEvaluationProjectionException exception)
        {
            timer.Stop();
            logger.LogWarning(
                exception,
                "Inconsistencia histórica al proyectar evaluación dinámica. EvaluationId={EvaluationId}, DurationMs={DurationMs}",
                evaluationId,
                timer.ElapsedMilliseconds);
            return ServiceResult<DynamicEvaluationProjectionDto>.Conflict(exception.Message);
        }
        catch (DynamicEvaluationProjectionIntegrityException exception)
        {
            timer.Stop();
            logger.LogWarning(
                exception,
                "Relación histórica incompleta al consultar evaluación dinámica. EvaluationId={EvaluationId}, DurationMs={DurationMs}",
                evaluationId,
                timer.ElapsedMilliseconds);
            return ServiceResult<DynamicEvaluationProjectionDto>.Conflict(
                "La evaluación tiene relaciones históricas incompletas. No se sustituyó su versión ni se alteraron sus datos.");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Oracle.ManagedDataAccess.Client.OracleException exception)
        {
            timer.Stop();
            logger.LogError(
                exception,
                "Fallo de persistencia al consultar detalle dinámico histórico. EvaluationId={EvaluationId}, DurationMs={DurationMs}",
                evaluationId,
                timer.ElapsedMilliseconds);
            return new(false, null, "No fue posible consultar el detalle histórico de la evaluación en este momento.", 503);
        }
    }

    public async Task<ServiceResult<IReadOnlyDictionary<long, DynamicEvaluationProjectionDto>>> GetManyAsync(
        IReadOnlyCollection<long> evaluationIds,
        long userId,
        CancellationToken cancellationToken)
    {
        if (evaluationIds is null || userId <= 0 || evaluationIds.Any(id => id <= 0))
        {
            return ServiceResult<IReadOnlyDictionary<long, DynamicEvaluationProjectionDto>>.BadRequest(
                "Las evaluaciones y el usuario deben ser válidos.");
        }

        try
        {
            IReadOnlyDictionary<long, DynamicEvaluationSnapshot> snapshots =
                await repository.ReadManyAsync(evaluationIds, userId, cancellationToken).ConfigureAwait(false);
            long[] requestedIds = evaluationIds.Distinct().Order().ToArray();
            if (snapshots.Count != requestedIds.Length || requestedIds.Any(id => !snapshots.ContainsKey(id)))
            {
                return ServiceResult<IReadOnlyDictionary<long, DynamicEvaluationProjectionDto>>.NotFound(
                    "No se encontró una o más evaluaciones solicitadas.");
            }

            var projections = new Dictionary<long, DynamicEvaluationProjectionDto>(requestedIds.Length);
            foreach (long id in requestedIds)
            {
                DynamicEvaluationSnapshot enriched = await EnrichMissingCalculationsAsync(snapshots[id]).ConfigureAwait(false);
                projections.Add(id, mapper.Map(enriched));
            }

            long[] canonicalFieldIds = projections.Values.SelectMany(projection => projection.Secciones)
                .SelectMany(section => section.Campos)
                .Where(field => field.CampoCanonicoId.HasValue)
                .Select(field => field.CampoCanonicoId!.Value)
                .Distinct()
                .ToArray();
            if (canonicalFieldProjection is not null && canonicalFieldIds.Length > 0)
            {
                ServiceResult<IReadOnlyDictionary<long, IReadOnlyDictionary<long, DynamicCanonicalFieldValue>>> operational =
                    await canonicalFieldProjection.GetManyAsync(requestedIds, userId, canonicalFieldIds, cancellationToken)
                        .ConfigureAwait(false);
                if (!operational.Success || operational.Data is null)
                {
                    return new(false, null, operational.Message, operational.StatusCode);
                }

                foreach (long id in requestedIds)
                {
                    projections[id] = mapper.ApplyCanonicalFields(
                        projections[id],
                        operational.Data.GetValueOrDefault(id)
                            ?? new Dictionary<long, DynamicCanonicalFieldValue>());
                }
            }

            return ServiceResult<IReadOnlyDictionary<long, DynamicEvaluationProjectionDto>>.Ok(projections);
        }
        catch (DynamicEvaluationProjectionException exception)
        {
            return ServiceResult<IReadOnlyDictionary<long, DynamicEvaluationProjectionDto>>.Conflict(exception.Message);
        }
        catch (DynamicEvaluationProjectionIntegrityException exception)
        {
            logger.LogWarning(exception, "Una consulta por lotes encontró relaciones históricas incompletas.");
            return ServiceResult<IReadOnlyDictionary<long, DynamicEvaluationProjectionDto>>.Conflict(
                "Una evaluación seleccionada tiene relaciones históricas incompletas. No se sustituyó su versión ni se alteraron sus datos.");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Oracle.ManagedDataAccess.Client.OracleException)
        {
            return new(false, null, "No fue posible consultar el detalle histórico por lotes en este momento.", 503);
        }
    }

    private async Task<DynamicEvaluationSnapshot> EnrichMissingCalculationsAsync(DynamicEvaluationSnapshot snapshot)
    {
        if (string.IsNullOrWhiteSpace(snapshot.VersionJson) || string.IsNullOrWhiteSpace(snapshot.EvaluationDataJson))
        {
            return snapshot;
        }

        IReadOnlyDictionary<string, bool> presence = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase)
        {
            [InstitutionalCalculationContextKeys.PreventiveControl] =
                snapshot.Controles.Any(c => c.Tipo.Equals("PREVENTIVO", StringComparison.OrdinalIgnoreCase)),
            [InstitutionalCalculationContextKeys.DetectiveControl] =
                snapshot.Controles.Any(c => c.Tipo.Equals("DETECTIVO", StringComparison.OrdinalIgnoreCase)),
            [InstitutionalCalculationContextKeys.CorrectiveControl] =
                snapshot.Controles.Any(c => c.Tipo.Equals("CORRECTIVO", StringComparison.OrdinalIgnoreCase))
        };

        string? merged = await TryMergeMissingCalculationsAsync(
            snapshot.VersionId,
            snapshot.VersionJson,
            snapshot.EvaluationDataJson,
            snapshot.EvaluationCalcJson,
            presence,
            loadRiskMasterName: () => Task.FromResult<string?>(snapshot.RiskName),
            versionedRuntime).ConfigureAwait(false);

        return merged is null ? snapshot : snapshot with { EvaluationCalcJson = merged };
    }

    /// <summary>
    /// Reconstructs missing calculated fields in memory using the evaluation's exact
    /// historical form version and persisted inputs. Never overwrites existing persisted
    /// calculation values and never mutates the database.
    /// </summary>
    internal static async Task<string?> TryMergeMissingCalculationsAsync(
        long versionId,
        string versionJson,
        string dataJson,
        string? existingCalcJson,
        IReadOnlyDictionary<string, bool>? controlPresence,
        Func<Task<string?>>? loadRiskMasterName,
        VersionedCalculationRuntimeService? versionedRuntime)
    {
        try
        {
            List<string> declaredFormulaKeys = ExtractDeclaredFormulaKeys(versionJson);
            if (declaredFormulaKeys.Count == 0) return null;

            JsonObject existingRoot = ParseExistingCalcObject(existingCalcJson);
            bool anyMissing = declaredFormulaKeys.Any(key =>
            {
                string? foundKey = existingRoot.Select(p => p.Key)
                    .FirstOrDefault(k => k.Equals(key, StringComparison.OrdinalIgnoreCase));
                return foundKey is null || existingRoot[foundKey] is null;
            });
            if (!anyMissing) return null;

            IReadOnlyDictionary<string, object?>? computedValues = null;
            if (versionedRuntime is not null)
            {
                GovernedCalculationResult governed = await versionedRuntime.CalculateAsync(
                    versionId,
                    versionJson,
                    dataJson,
                    controlPresence,
                    loadRiskMasterName: loadRiskMasterName,
                    allowPendingDependencies: true).ConfigureAwait(false);
                if (governed.IsGoverned)
                {
                    if (governed.Evaluation is { Success: true })
                    {
                        computedValues = governed.Evaluation.Values;
                    }
                }
            }

            if (computedValues is null)
            {
                EvaluationCalculationClassification contract =
                    EvaluationCalculationContractClassifier.Classify(versionJson, hasGovernedBindings: false, answersJson: dataJson);
                if (contract.Mode == EvaluationCalculationMode.InlineDsl)
                {
                    FormulaEvaluationResult eval = new FormulaEngine().Evaluate(
                        versionJson,
                        dataJson,
                        allowPendingDependencies: true);
                    if (eval.Success)
                    {
                        computedValues = eval.Values;
                    }
                }
            }

            if (computedValues is null || computedValues.Count == 0) return null;

            bool changed = false;
            foreach ((string key, object? value) in computedValues)
            {
                if (value is null) continue;
                string? existingKey = existingRoot.Select(p => p.Key)
                    .FirstOrDefault(k => k.Equals(key, StringComparison.OrdinalIgnoreCase));
                if (existingKey is not null && existingRoot[existingKey] is not null)
                {
                    // Never overwrite a persisted historical result.
                    continue;
                }

                if (existingKey is not null && !existingKey.Equals(key, StringComparison.Ordinal))
                {
                    existingRoot.Remove(existingKey);
                }
                existingRoot[key] = JsonSerializer.SerializeToNode(value);
                changed = true;
            }

            return changed ? existingRoot.ToJsonString() : null;
        }
        catch (Exception ex) when (ex is InvalidOperationException or FormulaRuntimeException or JsonException)
        {
            return null;
        }
    }

    private static JsonObject ParseExistingCalcObject(string? existingCalcJson)
    {
        if (string.IsNullOrWhiteSpace(existingCalcJson)) return new JsonObject();
        try
        {
            return JsonNode.Parse(existingCalcJson) as JsonObject ?? new JsonObject();
        }
        catch (JsonException)
        {
            return new JsonObject();
        }
    }

    private static List<string> ExtractDeclaredFormulaKeys(string versionJson)
    {
        var keys = new List<string>();
        using JsonDocument doc = JsonDocument.Parse(versionJson);
        JsonElement root = doc.RootElement;
        JsonElement container = root.TryGetProperty("definicionFormulario", out JsonElement nested)
            && nested.ValueKind == JsonValueKind.Object
            ? nested
            : root;
        if (!container.TryGetProperty("secciones", out JsonElement sections) || sections.ValueKind != JsonValueKind.Array)
        {
            return keys;
        }

        foreach (JsonElement section in sections.EnumerateArray())
        {
            if (!section.TryGetProperty("campos", out JsonElement fields) || fields.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            foreach (JsonElement field in fields.EnumerateArray())
            {
                string tipo = field.TryGetProperty("tipo", out JsonElement t) && t.ValueKind == JsonValueKind.String
                    ? (t.GetString() ?? string.Empty).Trim().ToLowerInvariant()
                    : string.Empty;
                bool isCalc = tipo == "formula"
                    || (field.TryGetProperty("esCalculado", out JsonElement ec) && ec.ValueKind == JsonValueKind.True)
                    || (field.TryGetProperty("formula", out JsonElement f) && f.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(f.GetString()))
                    || (field.TryGetProperty("formulaCodigo", out JsonElement fc) && fc.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(fc.GetString()));
                if (!isCalc) continue;

                string? key = field.TryGetProperty("clave", out JsonElement k) && k.ValueKind == JsonValueKind.String
                    ? k.GetString()?.Trim()
                    : null;
                if (!string.IsNullOrWhiteSpace(key))
                {
                    keys.Add(key);
                }
            }
        }

        return keys;
    }
}
