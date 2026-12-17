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
    private readonly IInstitutionalProjectionService _service;
    private readonly IDynamicEvaluationProjectionService? _dynamicService;
    private readonly OracleDbContext? _database;
    private readonly ILogger<DynamicEvaluationProjectionService> _dynamicLogger;

    [Microsoft.Extensions.DependencyInjection.ActivatorUtilitiesConstructor]
    public InstitutionalProjectionController(
        IInstitutionalProjectionService service,
        OracleDbContext database,
        ILogger<DynamicEvaluationProjectionService> dynamicLogger)
    {
        _service = service;
        _database = database;
        _dynamicLogger = dynamicLogger;
    }

    public InstitutionalProjectionController(
        IInstitutionalProjectionService service,
        IDynamicEvaluationProjectionService? dynamicService = null)
    {
        _service = service;
        _dynamicService = dynamicService;
        _dynamicLogger = NullLogger<DynamicEvaluationProjectionService>.Instance;
    }

    [HttpGet("{evaluationId:long}/proyeccion-institucional")]
    public async Task<IActionResult> Get(long evaluationId, CancellationToken cancellationToken)
    {
        long userId = long.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out long parsed) ? parsed : 0;
        var result = await _service.GetAsync(evaluationId, userId, cancellationToken);
        return result.Success
            ? Ok(new { success = true, datos = result.Data, mensaje = result.Message })
            : StatusCode(result.StatusCode, new { success = false, mensaje = result.Message });
    }

    [HttpGet("{evaluationId:long}/proyeccion")]
    public async Task<IActionResult> GetDynamic(long evaluationId, CancellationToken cancellationToken)
    {
        IDynamicEvaluationProjectionService? resolver = _dynamicService
            ?? (_database is not null
                ? new DynamicEvaluationProjectionService(
                    new DynamicEvaluationProjectionReadRepository(_database),
                    SharedDynamicMapper,
                    _dynamicLogger)
                : null);

        if (resolver is null)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                success = false,
                mensaje = "El servicio de proyección dinámica no está disponible."
            });
        }

        long userId = long.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out long parsed) ? parsed : 0;
        var result = await resolver.GetAsync(evaluationId, userId, cancellationToken);
        return result.Success
            ? Ok(new { success = true, datos = result.Data, mensaje = result.Message })
            : StatusCode(result.StatusCode, new { success = false, mensaje = result.Message });
    }
}
