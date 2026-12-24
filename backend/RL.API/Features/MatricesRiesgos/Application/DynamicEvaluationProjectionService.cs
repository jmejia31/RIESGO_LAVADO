using System.Diagnostics;
using Microsoft.Extensions.Logging;
using RL.API.Features.MatricesRiesgos.Contracts;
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
    IDynamicCanonicalFieldProjectionService? canonicalFieldProjection = null)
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
                projections.Add(id, mapper.Map(snapshots[id]));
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
}
