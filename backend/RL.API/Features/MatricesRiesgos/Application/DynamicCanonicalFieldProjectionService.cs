using RL.API.Features.MatricesRiesgos.Persistence;
using RL.API.Shared.Results;

namespace RL.API.Features.MatricesRiesgos.Application;

public sealed record DynamicCanonicalFieldValue(object? Value, string State, string Source);

public interface IDynamicCanonicalFieldProjectionService
{
    Task<ServiceResult<IReadOnlyDictionary<long, IReadOnlyDictionary<long, DynamicCanonicalFieldValue>>>> GetManyAsync(
        IReadOnlyCollection<long> evaluationIds,
        long userId,
        IReadOnlyCollection<long> canonicalFieldIds,
        CancellationToken cancellationToken);
}

/// <summary>
/// Reads operational values for canonical fields actually selected by a persisted
/// dynamic form. It never creates a form shape or requires the full canonical manifest.
/// </summary>
public sealed class DynamicCanonicalFieldProjectionService(
    IInstitutionalProjectionReadRepository repository,
    InstitutionalProjectionMapper mapper) : IDynamicCanonicalFieldProjectionService
{
    public async Task<ServiceResult<IReadOnlyDictionary<long, IReadOnlyDictionary<long, DynamicCanonicalFieldValue>>>> GetManyAsync(
        IReadOnlyCollection<long> evaluationIds,
        long userId,
        IReadOnlyCollection<long> canonicalFieldIds,
        CancellationToken cancellationToken)
    {
        if (evaluationIds is null || canonicalFieldIds is null || userId <= 0
            || evaluationIds.Any(id => id <= 0) || canonicalFieldIds.Any(id => id <= 0))
        {
            return ServiceResult<IReadOnlyDictionary<long, IReadOnlyDictionary<long, DynamicCanonicalFieldValue>>>.BadRequest(
                "Las evaluaciones, los campos y el usuario deben ser válidos.");
        }

        long[] ids = evaluationIds.Distinct().Order().ToArray();
        long[] fields = canonicalFieldIds.Distinct().Order().ToArray();
        if (ids.Length == 0)
        {
            return ServiceResult<IReadOnlyDictionary<long, IReadOnlyDictionary<long, DynamicCanonicalFieldValue>>>.Ok(
                new Dictionary<long, IReadOnlyDictionary<long, DynamicCanonicalFieldValue>>());
        }

        try
        {
            IReadOnlyDictionary<long, InstitutionalProjectionSnapshot> snapshots =
                await repository.ReadManyAsync(ids, userId, cancellationToken).ConfigureAwait(false);
            if (ids.Any(id => !snapshots.ContainsKey(id)))
            {
                return ServiceResult<IReadOnlyDictionary<long, IReadOnlyDictionary<long, DynamicCanonicalFieldValue>>>.NotFound(
                    "No se encontró una evaluación solicitada o no está disponible para consulta.");
            }

            var result = new Dictionary<long, IReadOnlyDictionary<long, DynamicCanonicalFieldValue>>(ids.Length);
            foreach (long id in ids)
            {
                InstitutionalProjectionSnapshot snapshot = snapshots[id];
                var source = new InstitutionalProjectionSource(
                    snapshot.Evaluation,
                    snapshot.Risk,
                    snapshot.Controls,
                    snapshot.Mitigation,
                    snapshot.Monitoring,
                    snapshot.AllRisks);
                result.Add(id, mapper.MapDynamicCanonicalFields(source, fields));
            }

            return ServiceResult<IReadOnlyDictionary<long, IReadOnlyDictionary<long, DynamicCanonicalFieldValue>>>.Ok(result);
        }
        catch (InstitutionalProjectionException)
        {
            return ServiceResult<IReadOnlyDictionary<long, IReadOnlyDictionary<long, DynamicCanonicalFieldValue>>>.Conflict(
                "Los datos operativos no corresponden a la evaluación seleccionada.");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Oracle.ManagedDataAccess.Client.OracleException)
        {
            return new(false, null, "No fue posible leer los datos operativos de la evaluación en este momento.", 503);
        }
    }
}
