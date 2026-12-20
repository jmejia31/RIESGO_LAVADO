using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RL.API.Core.Security;
using RL.API.Features.MatricesRiesgos.Application;
using RL.API.Features.MatricesRiesgos.Contracts;
using RL.API.Shared.Results;
using RL.API.Infrastructure.Http;

namespace RL.API.Features.MatricesRiesgos;

[ApiController]
[Authorize]
[ModuloAuthorize(10)]
[Route("api/matrices-riesgos/configuracion-calculo")]
[Produces("application/json")]
public sealed class CalculoConfiguracionController : ControllerBase
{
    private readonly ICalculoConfiguracionService _service;

    public CalculoConfiguracionController(ICalculoConfiguracionService service) => _service = service;

    [HttpGet("formulas")]
    public async Task<IActionResult> ListarFormulas([FromQuery] bool incluirInactivas = false) => Responder(await _service.ListarFormulasAsync(incluirInactivas));

    [HttpGet("formulas/{id:long}")]
    public async Task<IActionResult> ObtenerFormula(long id) => Responder(await _service.ObtenerFormulaAsync(id));

    [HttpPost("formulas")]
    [AuditRequired("Creación de fórmula administrativa")]
    public async Task<IActionResult> CrearFormula([FromBody] CrearFormulaDto dto) => Responder(await _service.CrearFormulaAsync(dto, UsuarioId(), Ip()));

    [HttpPost("formulas/{id:long}/versiones")]
    [AuditRequired("Creación de versión de fórmula")]
    public async Task<IActionResult> CrearFormulaVersion(long id, [FromBody] CrearFormulaVersionDto dto) => Responder(await _service.CrearFormulaVersionAsync(id, dto, UsuarioId(), Ip()));

    [HttpPut("formula-versiones/{id:long}")]
    [AuditRequired("Actualización de borrador de fórmula")]
    public async Task<IActionResult> ActualizarFormulaBorrador(long id, [FromBody] ActualizarFormulaBorradorDto dto) => Responder(await _service.ActualizarFormulaBorradorAsync(id, dto, UsuarioId(), Ip()));

    [HttpPatch("formula-versiones/{id:long}/estado")]
    [AuditRequired("Cambio de estado de versión de fórmula")]
    public async Task<IActionResult> CambiarEstadoFormulaVersion(long id, [FromBody] CambiarEstadoConfiguracionDto dto)
    {
        if (dto is null) return BadRequest("Se requiere el nuevo estado de la versión.");
        if (RequiereGobernanzaAdministrativa(dto.Estado)) return Forbid();
        if (EsTransicionPublicacionDirecta(dto.Estado)) return PublicacionRequierePublicationGate();
        return Responder(await _service.CambiarEstadoFormulaVersionAsync(id, dto, UsuarioId(), Ip()));
    }

    [HttpPost("formula-versiones/{id:long}/descartar")]
    [AuditRequired("Descarte de borrador de versión de fórmula")]
    public async Task<IActionResult> DescartarFormulaVersion(long id, [FromBody] CambiarEstadoConfiguracionDto dto) => Responder(await _service.DescartarFormulaVersionAsync(id, dto, UsuarioId(), Ip()));

    [HttpPost("formula-versiones/{id:long}/eliminar-borrador")]
    [AuditRequired("Eliminación física de borrador de versión de fórmula")]
    public async Task<IActionResult> EliminarFormulaVersion(long id, [FromBody] EliminarBorradorConfiguracionDto dto) => Responder(await _service.EliminarFormulaVersionAsync(id, dto, UsuarioId(), Ip()));

    [HttpPut("formulas/{id:long}/metadatos")]
    [AuditRequired("Actualización de metadatos descriptivos de fórmula")]
    public async Task<IActionResult> ActualizarFormulaMetadata(long id, [FromBody] ActualizarFormulaMetadataDto dto) => Responder(await _service.ActualizarFormulaMetadataAsync(id, dto, UsuarioId(), Ip()));

    [HttpGet("formulas/{id:long}/versiones")]
    public async Task<IActionResult> ListarFormulaVersiones(long id) => Responder(await _service.ListarFormulaVersionesAsync(id));

    [HttpGet("formulas/{id:long}/usos")]
    public async Task<IActionResult> ListarFormulaUsages(long id) => Responder(await _service.ListarFormulaUsagesAsync(id));

    [HttpGet("recursos/{tipo}/{id:long}/usos")]
    public async Task<IActionResult> ListarRecursoUsages(string tipo, long id) => Responder(await _service.ListarRecursoUsagesAsync(tipo, id));

    [HttpGet("recursos/{tipo}/{versionId:long}/detalle-publicacion")]
    public async Task<IActionResult> ObtenerDetallePublicacion(string tipo, long versionId) => Responder(await _service.ObtenerDetallePublicacionAsync(tipo, versionId));

    [HttpPost("formula-usos")]
    [AuditRequired("Vinculación de uso de fórmula")]
    public async Task<IActionResult> CrearFormulaUso([FromBody] CrearFormulaUsoDto dto) => Responder(await _service.CrearFormulaUsoAsync(dto, UsuarioId(), Ip()));

    [HttpPut("formula-usos/versiones-formulario/{versionFormularioId:long}")]
    [AuditRequired("Reemplazo de usos de fórmula en borrador")]
    public async Task<IActionResult> ReemplazarFormulaUsos(long versionFormularioId, [FromBody] ReemplazarFormulaUsosDto dto) => Responder(await _service.ReemplazarFormulaUsosAsync(versionFormularioId, dto, UsuarioId(), Ip()));

    [HttpPost("formulas/manuales/borrador")]
    [AuditRequired("Registro de fórmulas manuales en borrador")]
    public async Task<IActionResult> RegistrarFormulasManuales([FromBody] RegistrarFormulasManualesDto dto) =>
        Responder(await _service.RegistrarFormulasManualesAsync(dto, UsuarioId(), Ip()));

    [HttpPatch("formulas/{id:long}/estado")]
    [AuditRequired("Cambio de estado de fórmula")]
    public async Task<IActionResult> CambiarEstadoFormula(long id, [FromBody] CambiarEstadoConfiguracionDto dto)
    {
        return Responder(await _service.CambiarEstadoFormulaAsync(id, dto, UsuarioId(), Ip(), User.IsInRole(SystemRoles.Administrador)));
    }

    [HttpGet("funciones")]
    public async Task<IActionResult> ListarFunciones([FromQuery] bool incluirInactivas = false) => Responder(await _service.ListarFuncionesAsync(incluirInactivas));

    [HttpGet("funciones/{id:long}")]
    public async Task<IActionResult> ObtenerFuncion(long id) => Responder(await _service.ObtenerFuncionAsync(id));

    [HttpPost("funciones")]
    [AuditRequired("Creación de función administrativa")]
    public async Task<IActionResult> CrearFuncion([FromBody] CrearFuncionDto dto) => Responder(await _service.CrearFuncionAsync(dto, UsuarioId(), Ip()));

    [HttpPost("funciones/{id:long}/versiones")]
    [AuditRequired("Creación de versión de función")]
    public async Task<IActionResult> CrearFuncionVersion(long id, [FromBody] CrearFuncionVersionDto dto) => Responder(await _service.CrearFuncionVersionAsync(id, dto, UsuarioId(), Ip()));

    [HttpPut("funcion-versiones/{id:long}")]
    [AuditRequired("Actualización de borrador de función")]
    public async Task<IActionResult> ActualizarFuncionBorrador(long id, [FromBody] ActualizarFuncionBorradorDto dto) => Responder(await _service.ActualizarFuncionBorradorAsync(id, dto, UsuarioId(), Ip()));

    [HttpPut("funciones/{id:long}/metadatos")]
    [AuditRequired("Actualización de metadatos descriptivos de función")]
    public async Task<IActionResult> ActualizarFuncionMetadata(long id, [FromBody] ActualizarFuncionMetadataDto dto) => Responder(await _service.ActualizarFuncionMetadataAsync(id, dto, UsuarioId(), Ip()));

    [HttpPatch("funciones/{id:long}/estado")]
    [AuditRequired("Cambio de estado de función")]
    public async Task<IActionResult> CambiarEstadoFuncion(long id, [FromBody] CambiarEstadoConfiguracionDto dto)
    {
        return Responder(await _service.CambiarEstadoFuncionAsync(id, dto, UsuarioId(), Ip(), User.IsInRole(SystemRoles.Administrador)));
    }

    [HttpGet("funciones/{id:long}/versiones")]
    public async Task<IActionResult> ListarFuncionVersiones(long id) => Responder(await _service.ListarFuncionVersionesAsync(id));

    [HttpGet("funcion-versiones/{id:long}/argumentos")]
    public async Task<IActionResult> ListarFuncionArgumentos(long id) => Responder(await _service.ListarFuncionArgumentosAsync(id));

    [HttpPatch("funcion-versiones/{id:long}/estado")]
    [AuditRequired("Cambio de estado de versión de función")]
    public async Task<IActionResult> CambiarEstadoFuncionVersion(long id, [FromBody] CambiarEstadoConfiguracionDto dto)
    {
        if (dto is null) return BadRequest("Se requiere el nuevo estado de la versión.");
        if (RequiereGobernanzaAdministrativa(dto.Estado)) return Forbid();
        if (EsTransicionPublicacionDirecta(dto.Estado)) return PublicacionRequierePublicationGate();
        return Responder(await _service.CambiarEstadoFuncionVersionAsync(id, dto, UsuarioId(), Ip()));
    }

    [HttpPost("funcion-versiones/{id:long}/descartar")]
    [AuditRequired("Descarte de borrador de versión de función")]
    public async Task<IActionResult> DescartarFuncionVersion(long id, [FromBody] CambiarEstadoConfiguracionDto dto) => Responder(await _service.DescartarFuncionVersionAsync(id, dto, UsuarioId(), Ip()));

    [HttpPost("funcion-versiones/{id:long}/eliminar-borrador")]
    [AuditRequired("Eliminación física de borrador de versión de función")]
    public async Task<IActionResult> EliminarFuncionVersion(long id, [FromBody] EliminarBorradorConfiguracionDto dto) => Responder(await _service.EliminarFuncionVersionAsync(id, dto, UsuarioId(), Ip()));

    [HttpGet("parametros")]
    public async Task<IActionResult> ListarParametros([FromQuery] bool incluirInactivos = false) => Responder(await _service.ListarParametrosAsync(incluirInactivos));

    [HttpGet("parametros/{id:long}")]
    public async Task<IActionResult> ObtenerParametro(long id) => Responder(await _service.ObtenerParametroAsync(id));

    [HttpPost("parametros")]
    [AuditRequired("Creación de parámetro de cálculo")]
    public async Task<IActionResult> CrearParametro([FromBody] CrearParametroDto dto) => Responder(await _service.CrearParametroAsync(dto, UsuarioId(), Ip()));

    [HttpPost("parametros/{id:long}/versiones")]
    [AuditRequired("Creación de versión de parámetro")]
    public async Task<IActionResult> CrearParametroVersion(long id, [FromBody] CrearParametroVersionDto dto) => Responder(await _service.CrearParametroVersionAsync(id, dto, UsuarioId(), Ip()));

    [HttpPut("parametro-versiones/{id:long}")]
    [AuditRequired("Actualización de borrador de parámetro")]
    public async Task<IActionResult> ActualizarParametroBorrador(long id, [FromBody] ActualizarParametroBorradorDto dto) => Responder(await _service.ActualizarParametroBorradorAsync(id, dto, UsuarioId(), Ip()));

    [HttpPut("parametros/{id:long}/metadatos")]
    [AuditRequired("Actualización de metadatos descriptivos de parámetro")]
    public async Task<IActionResult> ActualizarParametroMetadata(long id, [FromBody] ActualizarParametroMetadataDto dto) => Responder(await _service.ActualizarParametroMetadataAsync(id, dto, UsuarioId(), Ip()));

    [HttpPatch("parametros/{id:long}/estado")]
    [AuditRequired("Cambio de estado de parámetro")]
    public async Task<IActionResult> CambiarEstadoParametro(long id, [FromBody] CambiarEstadoConfiguracionDto dto)
    {
        return Responder(await _service.CambiarEstadoParametroAsync(id, dto, UsuarioId(), Ip(), User.IsInRole(SystemRoles.Administrador)));
    }

    [HttpGet("parametros/{id:long}/versiones")]
    public async Task<IActionResult> ListarParametroVersiones(long id) => Responder(await _service.ListarParametroVersionesAsync(id));

    [HttpPatch("parametro-versiones/{id:long}/estado")]
    [AuditRequired("Cambio de estado de versión de parámetro")]
    public async Task<IActionResult> CambiarEstadoParametroVersion(long id, [FromBody] CambiarEstadoConfiguracionDto dto)
    {
        if (dto is null) return BadRequest("Se requiere el nuevo estado de la versión.");
        if (RequiereGobernanzaAdministrativa(dto.Estado)) return Forbid();
        if (EsTransicionPublicacionDirecta(dto.Estado)) return PublicacionRequierePublicationGate();
        return Responder(await _service.CambiarEstadoParametroVersionAsync(id, dto, UsuarioId(), Ip()));
    }

    [HttpPost("parametro-versiones/{id:long}/descartar")]
    [AuditRequired("Descarte de borrador de versión de parámetro")]
    public async Task<IActionResult> DescartarParametroVersion(long id, [FromBody] CambiarEstadoConfiguracionDto dto) => Responder(await _service.DescartarParametroVersionAsync(id, dto, UsuarioId(), Ip()));

    [HttpPost("parametro-versiones/{id:long}/eliminar-borrador")]
    [AuditRequired("Eliminación física de borrador de versión de parámetro")]
    public async Task<IActionResult> EliminarParametroVersion(long id, [FromBody] EliminarBorradorConfiguracionDto dto) => Responder(await _service.EliminarParametroVersionAsync(id, dto, UsuarioId(), Ip()));

    [HttpPost("recursos/{tipo}/{versionId:long}/publicar")]
    [Authorize(Roles = SystemRoles.Administrador)]
    [AuditRequired("Publicación versionada de recurso de cálculo")]
    public async Task<IActionResult> PublicarVersionRecurso(string tipo, long versionId, [FromBody] PublicarRecursoCalculoDto dto) =>
        Responder(await _service.PublicarVersionRecursoAsync(tipo, versionId, dto, UsuarioId(), Ip()));

    [HttpGet("recursos/dependencias-publicables")]
    public async Task<IActionResult> ListarDependenciasPublicables() => Responder(await _service.ListarDependenciasPublicablesAsync());

    private bool RequiereGobernanzaAdministrativa(string? estado) =>
        !User.IsInRole(SystemRoles.Administrador)
        && (string.Equals(estado?.Trim(), "APPROVED", StringComparison.OrdinalIgnoreCase)
            || string.Equals(estado?.Trim(), "PUBLISHED", StringComparison.OrdinalIgnoreCase));

    private static bool EsTransicionPublicacionDirecta(string? estado) =>
        string.Equals(estado?.Trim(), "PUBLISHED", StringComparison.OrdinalIgnoreCase);

    private BadRequestObjectResult PublicacionRequierePublicationGate() => BadRequest(new
    {
        success = false,
        mensaje = "La publicación requiere validación del Publication Gate único."
    });

    private long UsuarioId() => Convert.ToInt64(User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");
    private string? Ip() => HttpContext.GetClientIp();

    private IActionResult Responder(ServiceResult result) => result.Success
        ? Ok(new { success = true, mensaje = result.Message })
        : StatusCode(result.StatusCode, new { success = false, mensaje = result.Message });

    private IActionResult Responder<T>(ServiceResult<T> result) => result.Success
        ? Ok(new { success = true, datos = result.Data, mensaje = result.Message })
        : StatusCode(result.StatusCode, new { success = false, mensaje = result.Message });
}
