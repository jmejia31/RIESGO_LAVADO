using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RL.API.Core.Security;
using RL.API.Features.MatricesRiesgos.Application;
using RL.API.Features.MatricesRiesgos.Contracts;
using RL.API.Infrastructure.Http;
using RL.API.Shared.Results;

namespace RL.API.Features.MatricesRiesgos;

[ApiController]
[Authorize]
[ModuloAuthorize(10)]
[Route("api/matrices-riesgos/monitoreo")]
[Produces("application/json")]
public sealed class MatricesRiesgosMonitoreoController : ControllerBase
{
    private readonly IMatricesRiesgosMonitoreoService _service;

    public MatricesRiesgosMonitoreoController(IMatricesRiesgosMonitoreoService service) => _service = service;

    [HttpGet("evaluaciones/{evaluacionId:long}/alertas")]
    public async Task<IActionResult> ListarAlertas(long evaluacionId) => Responder(await _service.ListarAlertasAsync(evaluacionId));

    [HttpPost("alertas")]
    [AuditRequired("Creación de señal de alerta")]
    public async Task<IActionResult> CrearAlerta([FromBody] SenalAlertaGuardarDto dto) =>
        Responder(await _service.CrearAlertaAsync(dto, UsuarioId(), Ip()));

    [HttpPut("alertas/{id:long}")]
    [AuditRequired("Actualización de señal de alerta")]
    public async Task<IActionResult> ActualizarAlerta(long id, [FromBody] SenalAlertaGuardarDto dto) =>
        Responder(await _service.ActualizarAlertaAsync(id, dto, UsuarioId(), Ip()));

    [HttpPut("alertas/{id:long}/estado")]
    [AuditRequired("Cambio de estado de señal de alerta")]
    public async Task<IActionResult> CambiarEstadoAlerta(long id, [FromBody] SenalAlertaEstadoDto dto) =>
        Responder(await _service.CambiarEstadoAlertaAsync(id, dto, UsuarioId(), Ip()));

    [HttpGet("evaluaciones/{evaluacionId:long}/automonitoreo")]
    public async Task<IActionResult> ListarAutomonitoreo(long evaluacionId) =>
        Responder(await _service.ListarAutomonitoreoAsync(evaluacionId));

    [HttpGet("evaluaciones/{evaluacionId:long}/bloque6")]
    public async Task<IActionResult> ObtenerBloque6(long evaluacionId) =>
        Responder(await _service.ObtenerBloque6Async(evaluacionId, UsuarioId()));

    [HttpPut("evaluaciones/{evaluacionId:long}/observaciones/area")]
    [AuditRequired("Actualización de Observaciones del Área")]
    public async Task<IActionResult> ActualizarObservacionArea(long evaluacionId, [FromBody] ObservacionMonitoreoGuardarDto dto) =>
        Responder(await _service.ActualizarObservacionAsync(evaluacionId, true, dto, UsuarioId(), Ip()));

    [HttpPut("evaluaciones/{evaluacionId:long}/observaciones/ugr")]
    [AuditRequired("Actualización de Observaciones UGR")]
    public async Task<IActionResult> ActualizarObservacionUgr(long evaluacionId, [FromBody] ObservacionMonitoreoGuardarDto dto) =>
        Responder(await _service.ActualizarObservacionAsync(evaluacionId, false, dto, UsuarioId(), Ip()));

    [HttpPut("controles/{controlId:long}")]
    [AuditRequired("Actualización de seguimiento de control")]
    public async Task<IActionResult> ActualizarMonitoreoControl(long controlId, [FromBody] ControlMonitoreoActualizarDto dto) =>
        Responder(await _service.ActualizarMonitoreoControlAsync(controlId, dto, UsuarioId(), Ip()));

    [HttpPost("automonitoreo")]
    [AuditRequired("Registro de automonitoreo de evaluación")]
    public async Task<IActionResult> RegistrarAutomonitoreo([FromBody] AutomonitoreoGuardarDto dto) =>
        Responder(await _service.RegistrarAutomonitoreoAsync(dto, UsuarioId(), Ip()));

    [HttpPut("automonitoreo/{id:long}")]
    [AuditRequired("Actualización de automonitoreo de evaluación")]
    public async Task<IActionResult> ActualizarAutomonitoreo(long id, [FromBody] AutomonitoreoGuardarDto dto) =>
        Responder(await _service.ActualizarAutomonitoreoAsync(id, dto, UsuarioId(), Ip()));

    [HttpPut("automonitoreo/{id:long}/estado")]
    [AuditRequired("Cambio de estado administrativo de automonitoreo")]
    public async Task<IActionResult> CambiarEstadoAutomonitoreo(long id, [FromBody] AutomonitoreoEstadoDto dto) =>
        Responder(await _service.CambiarEstadoAutomonitoreoAsync(id, dto, UsuarioId(), Ip()));

    [HttpGet("resumen")]
    public async Task<IActionResult> ObtenerResumen() => Responder(await _service.ObtenerResumenOperativoAsync());

    private long UsuarioId() => Convert.ToInt64(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
    private string? Ip() => HttpContext.GetClientIp();

    private IActionResult Responder(ServiceResult result) => result.Success
        ? Ok(new { success = true, mensaje = result.Message })
        : StatusCode(result.StatusCode, new { success = false, mensaje = result.Message });
    private IActionResult Responder<T>(ServiceResult<T> result) => result.Success
        ? Ok(new { success = true, datos = result.Data, mensaje = result.Message })
        : StatusCode(result.StatusCode, new { success = false, mensaje = result.Message });
}
