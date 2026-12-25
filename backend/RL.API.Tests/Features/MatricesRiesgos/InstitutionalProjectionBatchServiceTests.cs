using RL.API.Features.MatricesRiesgos.Application;
using RL.API.Features.MatricesRiesgos.Contracts;
using RL.API.Features.MatricesRiesgos.Persistence;
using Xunit;

namespace RL.API.Tests.Features.MatricesRiesgos;

public sealed class InstitutionalProjectionBatchServiceTests
{
    [Fact]
    public async Task GetManyAsync_ProjectsOnlySelectedCanonicalFieldsWithOneBatchRead()
    {
        InstitutionalProjectionSnapshot[] snapshots =
        [
            CreateSnapshot(101, 501, "Código uno"),
            CreateSnapshot(102, 502, "Código dos"),
            CreateSnapshot(103, 503, "Código tres")
        ];
        var repository = new RecordingProjectionRepository(snapshots);
        var service = new DynamicCanonicalFieldProjectionService(repository, new InstitutionalProjectionMapper());

        var result = await service.GetManyAsync(
            snapshots.Select(snapshot => snapshot.Evaluation.EvaId).ToArray(), 7, [2], CancellationToken.None);

        Assert.True(result.Success);
        Assert.Equal(1, repository.ReadManyCalls);
        Assert.Equal(0, repository.ReadSingleCalls);
        Assert.Equal(snapshots.Length, result.Data!.Count);
        foreach (InstitutionalProjectionSnapshot snapshot in snapshots)
        {
            IReadOnlyDictionary<long, DynamicCanonicalFieldValue> selected = result.Data[snapshot.Evaluation.EvaId];
            Assert.Collection(selected, field =>
            {
                Assert.Equal(2, field.Key);
                Assert.Equal(snapshot.Risk.RieCodigo, field.Value.Value);
            });
        }
    }

    private static InstitutionalProjectionSnapshot CreateSnapshot(long evaluationId, long riskId, string value)
    {
        InstitutionalProjectionSource source = InstitutionalProjectionTestData.CreateSource();
        var evaluation = new EvaluacionRiesgoDto
        {
            EvaId = evaluationId,
            EvaRiesgoId = riskId,
            EvaVersionId = source.Evaluation.EvaVersionId,
            EvaEstado = "APROBADA",
            EvaDataJson = source.Evaluation.EvaDataJson,
            EvaDataCalcJson = source.Evaluation.EvaDataCalcJson,
            EvaVri = source.Evaluation.EvaVri,
            EvaVrr = source.Evaluation.EvaVrr
        };
        var risk = new RiesgoDto { RieId = riskId, RieCodigo = $"R-{riskId}", RieNombre = value, RieDescripcion = "Descripción " + value };
        return new(evaluation, risk, [risk], Array.Empty<ControlRiesgoDto>(), new(), new(), 9);
    }

    private sealed class RecordingProjectionRepository(IReadOnlyList<InstitutionalProjectionSnapshot> snapshots)
        : IInstitutionalProjectionReadRepository
    {
        public int ReadManyCalls { get; private set; }
        public int ReadSingleCalls { get; private set; }

        public Task<InstitutionalProjectionSnapshot?> ReadAsync(long evaluationId, long userId, CancellationToken cancellationToken)
        {
            ReadSingleCalls++;
            return Task.FromResult(snapshots.SingleOrDefault(snapshot => snapshot.Evaluation.EvaId == evaluationId));
        }

        public Task<IReadOnlyDictionary<long, InstitutionalProjectionSnapshot>> ReadManyAsync(
            IReadOnlyCollection<long> evaluationIds, long userId, CancellationToken cancellationToken)
        {
            ReadManyCalls++;
            IReadOnlyDictionary<long, InstitutionalProjectionSnapshot> result = snapshots
                .Where(snapshot => evaluationIds.Contains(snapshot.Evaluation.EvaId))
                .ToDictionary(snapshot => snapshot.Evaluation.EvaId);
            return Task.FromResult(result);
        }
    }
}
