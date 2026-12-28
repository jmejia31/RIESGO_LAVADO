using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using RL.API.Core.Security;
using RL.API.Features.MatricesRiesgos.Application;
using RL.API.Features.MatricesRiesgos.Persistence;
using RL.API.Infrastructure.Database;

namespace RL.API.Features.MatricesRiesgos;

[ApiController]
[Authorize]
[ModuloAuthorize(10)]
[Route("api/matrices-riesgos/evaluaciones")]
[Produces("application/json")]
public sealed class InstitutionalProjectionController : ControllerBase
{
    private static readonly DynamicEvaluationProjectionMapper SharedDynamicMapper = new();
    private readonly IDynamicEvaluationProjectionService _dynamicService;

    public InstitutionalProjectionController(
        IDynamicEvaluationProjectionService? dynamicService = null,
        OracleDbContext? database = null,
        ILogger<DynamicEvaluationProjectionService>? dynamicLogger = null,
        IDynamicCanonicalFieldProjectionService? canonicalFields = null,
        VersionedCalculationRuntimeService? versionedRuntime = null)
    {
        _dynamicService = dynamicService
            ?? (database is not null
                ? new DynamicEvaluationProjectionService(
                    new DynamicEvaluationProjectionReadRepository(database),
                    SharedDynamicMapper,
                    dynamicLogger ?? NullLogger<DynamicEvaluationProjectionService>.Instance,
                    canonicalFields ?? new DynamicCanonicalFieldProjectionService(
                        new InstitutionalProjectionReadRepository(database),
                        new InstitutionalProjectionMapper()),
                    versionedRuntime)
                : throw new InvalidOperationException("La proyección dinámica requiere acceso de lectura a la base de datos."));
    }

    // Keep the former URL as a compatibility alias, but both routes now read the
    // exact persisted form version and return the same dynamic projection contract.
    [HttpGet("{evaluationId:long}/proyeccion-institucional")]
    public Task<IActionResult> Get(long evaluationId, CancellationToken cancellationToken) =>
        ProjectAsync(evaluationId, cancellationToken);

    [HttpGet("{evaluationId:long}/proyeccion")]
    public Task<IActionResult> GetDynamic(long evaluationId, CancellationToken cancellationToken) =>
        ProjectAsync(evaluationId, cancellationToken);

    private async Task<IActionResult> ProjectAsync(long evaluationId, CancellationToken cancellationToken)
    {
        long userId = long.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out long parsed) ? parsed : 0;
        var result = await _dynamicService.GetAsync(evaluationId, userId, cancellationToken);
        return result.Success
            ? Ok(new { success = true, datos = result.Data, mensaje = result.Message })
            : StatusCode(result.StatusCode, new { success = false, mensaje = result.Message });
    }
}
