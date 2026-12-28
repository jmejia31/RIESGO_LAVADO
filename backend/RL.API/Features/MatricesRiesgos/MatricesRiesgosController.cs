using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using RL.API.Features.MatricesRiesgos.Application;
using RL.API.Features.MatricesRiesgos.Contracts;
using RL.API.Features.MatricesRiesgos.Domain;
using RL.API.Core.Security;
using RL.API.Shared.Results;
using RL.API.Infrastructure.Http;

namespace RL.API.Features.MatricesRiesgos;

[ApiController]
[Authorize]
[ModuloAuthorize(10)]
[AuthenticatedRegistrarScope]
[Route("api/matrices-riesgos")]
[Produces("application/json")]
public sealed class MatricesRiesgosController : ControllerBase
{
    private readonly IMatricesRiesgosAppService _service;
    private readonly ILogger<MatricesRiesgosController> _logger;

    public MatricesRiesgosController(IMatricesRiesgosAppService service, ILogger<MatricesRiesgosController> logger)
    {
        _service = service;
        _logger = logger;
    }

    // ============================================================
    // 1. ADMINISTRACIÓN DEL CICLO DE VIDA DEL FORMULARIO Y FAMILIAS
    // ============================================================

    [HttpPost("formularios/borrador")]
    [AuditRequired("Creación de borrador de formulario")]
    public async Task<IActionResult> CrearBorradorFormulario(
        [FromQuery] long familiaId,
        [FromQuery] string codigoFormulario,
        [FromBody] JToken jsonConfig)
    {
        try
        {
            var result = await _service.CrearBorradorFormularioAsync(
                familiaId,
                codigoFormulario,
                jsonConfig.ToString(Formatting.None),
                ObtenerUsuarioId());
            return Responder(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al crear borrador de formulario.");
            return Error500(ex);
        }
    }

    [HttpPost("formularios/{id:long}/clonar")]
    [AuditRequired("Clonación de versión de formulario")]
    public async Task<IActionResult> ClonarVersionFormulario(long id)
    {
        try
        {
            var result = await _service.ClonarVersionFormularioAsync(id, ObtenerUsuarioId());
            return Responder(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al clonar versión de formulario ID {Id}", id);
            return Error500(ex);
        }
    }

    // Contrato versionado: un cliente nuevo contra una API antigua recibe 404,
    // sin permitir que el cuerpo DTO se persista como si fuera la definición.
    [HttpPut("formularios/{id:long}/definicion-v2")]
    [AuditRequired("Actualización de borrador de formulario")]
    public async Task<IActionResult> ActualizarBorradorFormulario(
        long id,
        [FromBody] ActualizarBorradorFormularioDto solicitud,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _service.ActualizarBorradorFormularioAsync(
                id,
                solicitud.JsonConfig,
                solicitud.HashEsperado,
                solicitud.CatalogosRetirar,
                ObtenerUsuarioId(),
                cancellationToken);
            return Responder(result);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al actualizar borrador de formulario ID {Id}", id);
            return Error500(ex);
        }
    }

    [HttpPost("formularios/{id:long}/recuperar-catalogos")]
    [AuditRequired("Recuperación explícita de catálogos aprobados en borrador")]
    public async Task<IActionResult> RecuperarCatalogosAprobados(long id, [FromBody] RecuperarCatalogosAprobadosDto dto)
    {
        var result = await _service.RecuperarCatalogosAprobadosAsync(id, dto.HashEsperado, ObtenerUsuarioId());
        return Responder(result);
    }

    [HttpPost("catalogos/recuperar-legado-mp01-v1")]
    [Authorize(Roles = SystemRoles.Administrador)]
    [AuditRequired("Recuperación transaccional de catálogos originales desde MP01 v1")]
    public async Task<IActionResult> RecuperarCatalogosLegadosMp01V1()
    {
        var result = await _service.RecuperarCatalogosLegadosMp01V1Async(ObtenerUsuarioId());
        return Responder(result);
    }

    [HttpPost("formularios/{id:long}/publicar")]
    [Authorize(Roles = SystemRoles.Administrador)]
    [AuditRequired("Publicación y vigencia de versión de formulario")]
    public async Task<IActionResult> PublicarVersionFormulario(long id)
    {
        try
        {
            var result = await _service.PublicarVersionFormularioAsync(id, ObtenerUsuarioId());
            return Responder(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al publicar versión de formulario ID {Id}", id);
            return Error500(ex);
        }
    }

    [HttpPut("formularios/{id:long}/estado")]
    [AuditRequired("Cambio de vigencia de versión de formulario")]
    public async Task<IActionResult> CambiarEstadoVigenciaFormulario(long id, [FromQuery] bool vigente)
    {
        // Activar una versión publicada puede volver a exponerla como versión vigente;
        // la revocación de vigencia es una operación ordinaria del módulo.
        if (vigente && !User.IsInRole(SystemRoles.Administrador)) return Forbid();

        try
        {
            var result = await _service.CambiarEstadoVigenciaFormularioAsync(id, vigente, ObtenerUsuarioId());
            return Responder(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al cambiar vigencia de versión de formulario ID {Id}", id);
            return Error500(ex);
        }
    }

    [HttpDelete("formularios/{id:long}")]
    [AuditRequired("Eliminación de versión de formulario")]
    public async Task<IActionResult> EliminarVersionFormulario(long id)
    {
        try
        {
            var result = await _service.EliminarVersionFormularioAsync(id);
            return Responder(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al eliminar versión de formulario ID {Id}", id);
            return Error500(ex);
        }
    }

    [HttpGet("formularios/historial")]
    public async Task<IActionResult> ListarHistorialVersionesFormulario([FromQuery] string familiaCodigo)
    {
        try
        {
            var result = await _service.ListarHistorialVersionesFormularioAsync(familiaCodigo);
            return Responder(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al listar historial de versiones del formulario.");
            return Error500(ex);
        }
    }

    [HttpGet("formulario/version-vigente")]
    public async Task<IActionResult> ObtenerVersionVigenteFormulario([FromQuery] string? familiaCodigo = null)
    {
        try
        {
            var result = await _service.ObtenerVersionVigenteFormularioAsync(familiaCodigo);
            return Responder(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al obtener la versión de formulario vigente.");
            return Error500(ex);
        }
    }

    [HttpGet("familias/{id:long}")]
    public async Task<IActionResult> ObtenerFamiliaFormularioPorId(long id)
    {
        try
        {
            var result = await _service.ObtenerFamiliaFormularioPorIdAsync(id);
            return Responder(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al obtener la familia de formulario ID {Id}", id);
            return Error500(ex);
        }
    }

    [HttpPost("familias")]
    [AuditRequired("Creación de familia de formulario")]
    public async Task<IActionResult> CrearFamiliaFormulario([FromBody] CrearFamiliaFormularioDto dto)
    {
        try
        {
            var result = await _service.CrearFamiliaFormularioAsync(dto);
            return Responder(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al crear la familia de formulario.");
            return Error500(ex);
        }
    }

    [HttpPut("familias/{id:long}")]
    [AuditRequired("Actualización de familia de formulario")]
    public async Task<IActionResult> ActualizarFamiliaFormulario(long id, [FromBody] ActualizarFamiliaFormularioDto dto)
    {
        try
        {
            var result = await _service.ActualizarFamiliaFormularioAsync(id, dto);
            return Responder(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al actualizar la familia de formulario ID {Id}", id);
            return Error500(ex);
        }
    }

    [HttpPut("familias/{id:long}/desactivar")]
    [AuditRequired("Desactivación atómica de familia de formulario")]
    public async Task<IActionResult> DesactivarFamiliaFormulario(long id)
    {
        try
        {
            var result = await _service.DesactivarFamiliaFormularioAsync(id);
            return Responder(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al desactivar la familia de formulario ID {Id}", id);
            return Error500(ex);
        }
    }

    // ============================================================
    // 2. EVALUACIONES E HISTORIAL
    // ============================================================

    [HttpGet("evaluaciones/{id:long}")]
    public async Task<IActionResult> ObtenerEvaluacion(long id)
    {
        try
        {
            var result = await _service.ObtenerEvaluacionAsync(id);
            return Responder(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al obtener la evaluación ID {Id}", id);
            return Error500(ex);
        }
    }

    [HttpGet("evaluaciones")]
    public async Task<IActionResult> ListarEvaluacionesPaginadas([FromQuery] ConsultaEvaluacionPaginadaDto filtro)
    {
        try
        {
            var result = await _service.ListarEvaluacionesPaginadasAsync(filtro);
            return Responder(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al listar evaluaciones paginadas.");
            return Error500(ex);
        }
    }

    [HttpGet("evaluaciones/consolidadas")]
    public async Task<IActionResult> ListarEvaluacionesConsolidadas(
        [FromQuery] ConsultaEvaluacionesConsolidadasDto filtro,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _service.ListarEvaluacionesConsolidadasAsync(filtro, cancellationToken);
            return Responder(result);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al listar evaluaciones consolidadas.");
            return Error500(ex);
        }
    }

    [HttpPost("evaluaciones")]
    [AuditRequired("Creación y cálculo de evaluación de riesgo")]
    public async Task<IActionResult> CrearEvaluacion([FromBody] EvaluacionRiesgoDto dto)
    {
        try
        {
            var result = await _service.CrearEvaluacionAsync(dto, ObtenerUsuarioId(), ObtenerIp());
            return Responder(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al crear evaluación de riesgo.");
            return Error500(ex);
        }
    }

    [HttpPut("evaluaciones/{id:long}")]
    [AuditRequired("Actualización y recálculo de evaluación de riesgo")]
    public async Task<IActionResult> ActualizarEvaluacion(long id, [FromBody] EvaluacionRiesgoDto dto)
    {
        if (id != dto.EvaId)
        {
            return BadRequest(new { success = false, mensaje = "El ID de la ruta no coincide con el ID del cuerpo." });
        }

        try
        {
            var result = await _service.ActualizarEvaluacionAsync(dto, ObtenerUsuarioId(), ObtenerIp());
            return Responder(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al actualizar evaluación ID {Id}", id);
            return Error500(ex);
        }
    }

    [HttpGet("evaluaciones/estados")]
    public IActionResult ObtenerCatalogoEstadosEvaluacion() => Responder(
        ServiceResult<IReadOnlyList<EstadoEvaluacionCatalogoDto>>.Ok(EvaluacionWorkflow.ObtenerCatalogoEstados()));

    [HttpPost("evaluaciones/{id:long}/transiciones")]
    [AuditRequired("Transición de estado de la máquina de estados")]
    public async Task<IActionResult> TransicionarEstadoEvaluacion(long id, [FromQuery] string nuevoEstado, [FromQuery] string? motivo)
    {
        try
        {
            var result = await _service.TransicionarEstadoEvaluacionAsync(id, nuevoEstado, motivo, ObtenerUsuarioId(), ObtenerIp());
            return Responder(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al transicionar estado para la evaluación ID {Id}", id);
            return Error500(ex);
        }
    }

    // ============================================================
    // 3. VINCULACIÓN DE EVIDENCIAS
    // ============================================================

    [HttpPost("evidencias/vinculos")]
    [AuditRequired("Vínculo genérico de evidencia")]
    public async Task<IActionResult> VincularEvidencia([FromBody] VincularEvidenciaDto dto)
    {
        try
        {
            return Responder(await _service.VincularEvidenciaAsync(dto, ObtenerUsuarioId(), ObtenerIp()));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al vincular evidencia {EvidenciaId}", dto.EvidenciaId);
            return Error500(ex);
        }
    }

    [HttpGet("evaluaciones/{id:long}/flujos")]
    public async Task<IActionResult> ObtenerFlujosEvaluacion(long id) =>
        Responder(await _service.ObtenerFlujosEvaluacionAsync(id));

    [HttpGet("evaluaciones/{id:long}/transiciones-permitidas")]
    public async Task<IActionResult> ObtenerTransicionesEvaluacion(long id) =>
        Responder(await _service.ObtenerTransicionesEvaluacionAsync(id));

    [HttpPost("evidencias/cargar")]
    [AuditRequired("Carga física de archivo de evidencia al servidor")]
    public async Task<IActionResult> CargarEvidencia(IFormFile archivo)
    {
        try
        {
            var result = await _service.CargarArchivoEvidenciaFisicaAsync(archivo, ObtenerUsuarioId());
            return Responder(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al cargar archivo de evidencia.");
            return Error500(ex);
        }
    }

    [HttpGet("evidencias/{id:long}/archivo")]
    [AuditRequired("Visualización o descarga de evidencia de Matriz de Riesgos")]
    public async Task<IActionResult> DescargarEvidencia(long id, [FromQuery] bool inline = false)
    {
        try
        {
            var result = await _service.DescargarEvidenciaFisicaAsync(id);
            if (!result.Success || result.Data is null)
            {
                return StatusCode(result.StatusCode, new { success = false, mensaje = result.Message });
            }

            Response.Headers["X-Content-Type-Options"] = "nosniff";
            bool esPrevisualizable = result.Data.ContentType.Equals("application/pdf", StringComparison.OrdinalIgnoreCase)
                || result.Data.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)
                || result.Data.ContentType.Equals("text/plain", StringComparison.OrdinalIgnoreCase);

            if (inline && esPrevisualizable)
            {
                string safeName = result.Data.NombreArchivo.Replace("\"", string.Empty, StringComparison.Ordinal);
                Response.Headers["Content-Disposition"] = $"inline; filename=\"{safeName}\"";
                return File(result.Data.Contenido, result.Data.ContentType);
            }

            return File(result.Data.Contenido, result.Data.ContentType, result.Data.NombreArchivo);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al descargar la evidencia ID {Id}", id);
            return Error500(ex);
        }
    }

    [HttpDelete("evidencias/{id:long}")]
    [AuditRequired("Eliminación de archivo de evidencia física huérfana")]
    public async Task<IActionResult> EliminarEvidencia(long id)
    {
        try
        {
            return Responder(await _service.EliminarEvidenciaAsync(id, ObtenerUsuarioId(), ObtenerIp()));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al eliminar la evidencia ID {Id}", id);
            return Error500(ex);
        }
    }

    // ============================================================
    // 4. REPORTES Y METODOLOGÍA CON CONTRATOS NEUTROS
    // ============================================================

    [HttpGet("familias/paginado")]
    public async Task<IActionResult> ListarFamiliasFormularioPaginadas([FromQuery] ConsultaFamiliasFormularioPaginadaDto filtro)
    {
        try
        {
            var result = await _service.ListarFamiliasFormularioPaginadasAsync(filtro);
            return Responder(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al listar familias de formulario paginadas.");
            return Error500(ex);
        }
    }

    [HttpDelete("evidencias/vinculos")]
    [AuditRequired("Desvinculación de evidencia")]
    public async Task<IActionResult> DesvincularEvidencia([FromBody] DesvincularEvidenciaDto dto)
    {
        try { return Responder(await _service.DesvincularEvidenciaAsync(dto, ObtenerUsuarioId(), ObtenerIp())); }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al desvincular la evidencia {EvidenciaId}.", dto.EvidenciaId);
            return Error500(ex);
        }
    }

    [HttpPost("evaluaciones/borrador")]
    [AuditRequired("Creación de borrador de evaluación de riesgo")]
    public async Task<IActionResult> GuardarBorradorEvaluacion([FromBody] EvaluacionRiesgoDto dto)
    {
        try
        {
            return Responder(await _service.GuardarBorradorEvaluacionAsync(dto, ObtenerUsuarioId(), ObtenerIp()));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al guardar borrador de evaluación.");
            return Error500(ex);
        }
    }

    [HttpPut("evaluaciones/{id:long}/borrador")]
    [AuditRequired("Actualización de borrador de evaluación de riesgo")]
    public async Task<IActionResult> ActualizarBorradorEvaluacion(long id, [FromBody] EvaluacionRiesgoDto dto)
    {
        if (id != dto.EvaId)
            return BadRequest(new { success = false, mensaje = "El ID de la ruta no coincide con el ID del cuerpo." });

        try
        {
            return Responder(await _service.ActualizarBorradorEvaluacionAsync(dto, ObtenerUsuarioId(), ObtenerIp()));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al actualizar borrador de evaluación ID {Id}", id);
            return Error500(ex);
        }
    }

    [HttpPost("evaluaciones/calculo-preview")]
    public async Task<IActionResult> PrevisualizarCalculoEvaluacion([FromBody] EvaluacionRiesgoDto dto)
    {
        try
        {
            return Responder(await _service.PrevisualizarCalculoEvaluacionAsync(dto));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al previsualizar el cálculo de evaluación.");
            return Error500(ex);
        }
    }

    [HttpGet("familias/predeterminada")]
    public async Task<IActionResult> ObtenerFamiliaPredeterminada()
    {
        try
        {
            return Responder(await _service.ObtenerFamiliaPredeterminadaAsync());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al obtener la familia de formulario predeterminada.");
            return Error500(ex);
        }
    }

    [HttpPut("familias/{id:long}/predeterminada")]
    [AuditRequired("Establecimiento de familia de formulario predeterminada")]
    public async Task<IActionResult> EstablecerFamiliaPredeterminada(long id)
    {
        try
        {
            return Responder(await _service.EstablecerFamiliaPredeterminadaAsync(id, ObtenerUsuarioId(), ObtenerIp()));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al establecer la familia de formulario predeterminada ID {Id}", id);
            return Error500(ex);
        }
    }

    [HttpGet("consolidado/paginado")]
    public async Task<IActionResult> ObtenerConsolidadoPaginado([FromQuery] FiltroReporteMatricesDto filtro)
    {
        try
        {
            var result = await _service.ObtenerConsolidadoPaginadoAsync(filtro);
            return Responder(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al obtener matriz consolidada paginada.");
            return Error500(ex);
        }
    }

    [HttpGet("metodologia/vigente")]
    public async Task<IActionResult> ObtenerMetodologiaVigente()
    {
        try
        {
            var result = await _service.ObtenerMetodologiaDinamicaVigenteAsync();
            return Responder(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al obtener metodología dinámica vigente.");
            return Error500(ex);
        }
    }

    [HttpGet("metodologia/version/{versionId:long}")]
    public async Task<IActionResult> ObtenerMetodologiaPorVersion(long versionId)
    {
        try
        {
            var result = await _service.ObtenerMetodologiaDinamicaPorVersionAsync(versionId);
            return Responder(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al obtener metodología dinámica para la versión ID {VersionId}", versionId);
            return Error500(ex);
        }
    }

    private long ObtenerUsuarioId()
    {
        return Convert.ToInt64(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
    }

    private string? ObtenerIp()
    {
        return HttpContext.GetClientIp();
    }

    private IActionResult Responder(ServiceResult result)
    {
        return result.Success
            ? Ok(new { success = true, mensaje = result.Message })
            : StatusCode(result.StatusCode, new { success = false, mensaje = result.Message });
    }

    private IActionResult Responder<T>(ServiceResult<T> result)
    {
        return result.Success
            ? Ok(new { success = true, datos = result.Data, mensaje = result.Message })
            : StatusCode(result.StatusCode, new { success = false, mensaje = result.Message });
    }

    private IActionResult Error500(Exception ex)
    {
        return StatusCode(500, new
        {
            success = false,
            mensaje = "Error interno en el módulo de Matrices de Riesgos.",
            traceId = HttpContext.TraceIdentifier
        });
    }
}
