using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using RL.API.Features.MatricesRiesgos.Application;
using RL.API.Features.MatricesRiesgos.Contracts;
using RL.API.Features.MatricesRiesgos.Persistence;
using RL.API.Shared.Results;

namespace RL.API.Tests.Features.MatricesRiesgos;

/// <summary>Compatibility helpers for pre-existing unit tests; runtime interfaces require the loaded hash.</summary>
internal static class MatricesRiesgosOptimisticEditTestExtensions
{
    internal static Task<ServiceResult> ActualizarBorradorFormularioAsync(
        this IMatricesRiesgosAppService service, long versionId, string json, long userId,
        CancellationToken cancellationToken = default) => service.ActualizarBorradorFormularioAsync(
            versionId, json, new string('a', 64), new List<BajaCatalogoBorradorDto>(), userId, cancellationToken);

    internal static async Task<bool> ActualizarBorradorFormularioAsync(
        this IMatricesRiesgosRepository repository, long versionId, string json, string newHash, long userId,
        CancellationToken cancellationToken = default)
    {
        VersionFormularioDto? loaded = await repository.ObtenerVersionFormularioAsync(versionId);
        if (loaded is null) return false;
        return await repository.ActualizarBorradorFormularioAsync(
            versionId, json, newHash, loaded.VerHash, new List<BajaCatalogoBorradorDto>(), userId, cancellationToken);
    }
}
