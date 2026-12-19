using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RL.API.Core.Security;
using RL.API.Features.MatricesRiesgos.Application;
using RL.API.Features.MatricesRiesgos.Contracts;
using RL.API.Shared.Results;
using RL.API.Infrastructure.Reporting;

namespace RL.API.Features.MatricesRiesgos;

[ApiController]
[Authorize]
[ModuloAuthorize(10)]
[AuthenticatedRegistrarScopeActionFilter]
[Route("api/matrices-riesgos/reportes")]
public sealed class MatricesRiesgosReportesController : ControllerBase
{
    private readonly IMatricesRiesgosAppService _matrices;
    private readonly IMatricesRiesgosReportExportService _exportador;
    private readonly IInstitutionalProjectionService _proyecciones;

    public MatricesRiesgosReportesController(
        IMatricesRiesgosAppService matrices,
        IMatricesRiesgosReportExportService exportador,
        IInstitutionalProjectionService proyecciones)
    {
        _matrices = matrices;
        _exportador = exportador;
        _proyecciones = proyecciones;
    }

    [HttpGet("consolidado.xlsx")]
    [Produces("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")]
    [AuditRequired("Descarga de reporte consolidado Excel")]
    public async Task<IActionResult> DescargarExcel([FromQuery] FiltroReporteMatricesDto? filtro = null, CancellationToken cancellationToken = default)
    {
        filtro ??= new FiltroReporteMatricesDto();
        var resultado = await _matrices.ObtenerConsolidadoParaExportacionAsync(filtro);
        if (!resultado.Success || resultado.Data is null)
            return StatusCode(resultado.StatusCode, new { success = false, mensaje = resultado.Message });

        var proyecciones = await ObtenerProyeccionesAsync(resultado.Data, cancellationToken);
        if (!proyecciones.Success || proyecciones.Data is null)
            return StatusCode(proyecciones.StatusCode, new { success = false, mensaje = proyecciones.Message });

        try
        {
            ArchivoReporteDto archivo = await _exportador.CrearExcelMatrizCompletaAsync(resultado.Data, proyecciones.Data, DescribirFiltros(filtro), cancellationToken);
            return File(archivo.Contenido, archivo.ContentType, archivo.NombreArchivo);
        }
        catch (InstitutionalBrandingUnavailableException exception)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { success = false, codigo = exception.Code, mensaje = exception.Message });
        }
    }

    [HttpGet("consolidado.pdf")]
    [Produces("application/pdf")]
    [AuditRequired("Descarga de reporte consolidado PDF")]
    public async Task<IActionResult> DescargarPdf([FromQuery] FiltroReporteMatricesDto? filtro = null, CancellationToken cancellationToken = default)
    {
        filtro ??= new FiltroReporteMatricesDto();
        var resultado = await _matrices.ObtenerConsolidadoParaExportacionAsync(filtro);
        if (!resultado.Success || resultado.Data is null)
            return StatusCode(resultado.StatusCode, new { success = false, mensaje = resultado.Message });

        var proyecciones = await ObtenerProyeccionesAsync(resultado.Data, cancellationToken);
        if (!proyecciones.Success || proyecciones.Data is null)
            return StatusCode(proyecciones.StatusCode, new { success = false, mensaje = proyecciones.Message });

        try
        {
            ArchivoReporteDto archivo = await _exportador.CrearPdfMatrizCompletaAsync(resultado.Data, proyecciones.Data, DescribirFiltros(filtro), cancellationToken);
            return File(archivo.Contenido, archivo.ContentType, archivo.NombreArchivo);
        }
        catch (InstitutionalBrandingUnavailableException exception)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { success = false, codigo = exception.Code, mensaje = exception.Message });
        }
    }

    [HttpGet("evaluaciones-consolidadas.xlsx")]
    [Produces("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")]
    [AuditRequired("Descarga de reporte de evaluaciones consolidadas Excel")]
    public Task<IActionResult> DescargarEvaluacionesConsolidadasExcel(
        [FromQuery] ConsultaEvaluacionesConsolidadasDto? filtro = null,
        CancellationToken cancellationToken = default) =>
        ExportarEvaluacionesConsolidadasAsync(filtro, esExcel: true, cancellationToken);

    [HttpGet("evaluaciones-consolidadas.pdf")]
    [Produces("application/pdf")]
    [AuditRequired("Descarga de reporte de evaluaciones consolidadas PDF")]
    public Task<IActionResult> DescargarEvaluacionesConsolidadasPdf(
        [FromQuery] ConsultaEvaluacionesConsolidadasDto? filtro = null,
        CancellationToken cancellationToken = default) =>
        ExportarEvaluacionesConsolidadasAsync(filtro, esExcel: false, cancellationToken);

    private async Task<IActionResult> ExportarEvaluacionesConsolidadasAsync(
        ConsultaEvaluacionesConsolidadasDto? filtro,
        bool esExcel,
        CancellationToken cancellationToken)
    {
        filtro ??= new ConsultaEvaluacionesConsolidadasDto();
        var resultado = await _matrices.ListarEvaluacionesConsolidadasParaExportacionAsync(filtro);
        if (!resultado.Success || resultado.Data is null)
            return StatusCode(resultado.StatusCode, new { success = false, mensaje = resultado.Message });

        IReadOnlyList<RiesgoReporteFilaDto> filas = resultado.Data.Items
            .Select(item => new RiesgoReporteFilaDto
            {
                RiesgoId = item.EvaRiesgoId,
                EvaluacionId = item.EvaId,
                VersionFormularioId = item.EvaVersionId,
                CodigoRiesgo = item.RiesgoCodigo,
                EstadoEvaluacion = item.Estado,
                FechaEvaluacion = item.FechaRegistro
            })
            .ToArray();

        IReadOnlyDictionary<long, InstitutionalEvaluationProjectionDto> proyeccionesData;
        if (filas.Count == 0)
        {
            proyeccionesData = new Dictionary<long, InstitutionalEvaluationProjectionDto>();
        }
        else
        {
            var proyecciones = await ObtenerProyeccionesAsync(filas, cancellationToken);
            if (!proyecciones.Success || proyecciones.Data is null)
                return StatusCode(proyecciones.StatusCode, new { success = false, mensaje = proyecciones.Message });
            proyeccionesData = proyecciones.Data;
        }

        string descripcionFiltros = DescribirFiltrosEvaluacionesConsolidadas(filtro, resultado.Data);
        try
        {
            ArchivoReporteDto archivo = esExcel
                ? await _exportador.CrearExcelMatrizCompletaAsync(filas, proyeccionesData, descripcionFiltros, cancellationToken)
                : await _exportador.CrearPdfMatrizCompletaAsync(filas, proyeccionesData, descripcionFiltros, cancellationToken);
            return File(archivo.Contenido, archivo.ContentType, archivo.NombreArchivo);
        }
        catch (InstitutionalBrandingUnavailableException exception)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { success = false, codigo = exception.Code, mensaje = exception.Message });
        }
    }

    private Task<ServiceResult<IReadOnlyDictionary<long, InstitutionalEvaluationProjectionDto>>> ObtenerProyeccionesAsync(
        IReadOnlyList<RiesgoReporteFilaDto> filas, CancellationToken cancellationToken)
    {
        long userId = long.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out long parsed) ? parsed : 0;
        return _proyecciones.GetManyAsync(filas.Select(row => row.EvaluacionId).ToArray(), userId, cancellationToken);
    }

    private static string DescribirFiltrosEvaluacionesConsolidadas(
        ConsultaEvaluacionesConsolidadasDto filtro,
        EvaluacionesConsolidadasPaginadasDto datos)
    {
        var valores = new List<string> { $"Modo={datos.ModoAplicado}" };
        if (datos.SinFamiliaPredeterminada)
        {
            valores.Add("Familia=Sin familia predeterminada");
        }
        else if (!string.IsNullOrWhiteSpace(datos.FamiliaResueltaCodigo))
        {
            string etiquetaFamilia = !string.IsNullOrWhiteSpace(datos.FamiliaResueltaNombre)
                ? $"{datos.FamiliaResueltaCodigo} ({datos.FamiliaResueltaNombre})"
                : datos.FamiliaResueltaCodigo;
            valores.Add($"Familia={etiquetaFamilia}");
        }
        else if (filtro.FamiliaId.HasValue && filtro.FamiliaId.Value > 0)
        {
            valores.Add($"FamiliaId={filtro.FamiliaId.Value}");
        }

        if (filtro.VersionId.HasValue && filtro.VersionId.Value > 0) valores.Add($"VersiónId={filtro.VersionId.Value}");
        if (filtro.RegistradorId.HasValue && filtro.RegistradorId.Value > 0) valores.Add($"RegistradorId={filtro.RegistradorId.Value}");
        if (!string.IsNullOrWhiteSpace(filtro.Estado) && !string.Equals(filtro.Estado.Trim(), "TODOS", StringComparison.OrdinalIgnoreCase))
            valores.Add($"Estado={filtro.Estado.Trim().ToUpperInvariant()}");
        if (!string.IsNullOrWhiteSpace(filtro.FechaRegistroDesde)) valores.Add($"Desde={filtro.FechaRegistroDesde.Trim()}");
        if (!string.IsNullOrWhiteSpace(filtro.FechaRegistroHasta)) valores.Add($"Hasta={filtro.FechaRegistroHasta.Trim()}");
        if (!string.IsNullOrWhiteSpace(filtro.Buscar)) valores.Add($"Buscar={filtro.Buscar.Trim()}");
        valores.Add($"Evaluaciones={datos.Items.Count}");
        return string.Join(" | ", valores);
    }

    private static string DescribirFiltros(FiltroReporteMatricesDto filtro)
    {
        var valores = new List<string>();
        if (!string.IsNullOrWhiteSpace(filtro.Buscar)) valores.Add($"Buscar={filtro.Buscar.Trim()}");
        if (!string.IsNullOrWhiteSpace(filtro.Area)) valores.Add($"Área={filtro.Area.Trim()}");
        if (!string.IsNullOrWhiteSpace(filtro.DuenoRiesgo)) valores.Add($"Dueño={filtro.DuenoRiesgo.Trim()}");
        if (!string.IsNullOrWhiteSpace(filtro.EstadoEvaluacion)) valores.Add($"Estado={filtro.EstadoEvaluacion.Trim()}");
        if (!string.IsNullOrWhiteSpace(filtro.NivelInherente)) valores.Add($"Nivel inherente={filtro.NivelInherente.Trim()}");
        if (!string.IsNullOrWhiteSpace(filtro.NivelResidual)) valores.Add($"Nivel residual={filtro.NivelResidual.Trim()}");
        if (!string.IsNullOrWhiteSpace(filtro.RespuestaRiesgo)) valores.Add($"Respuesta={filtro.RespuestaRiesgo.Trim()}");
        if (filtro.FechaInicio.HasValue) valores.Add($"Desde={filtro.FechaInicio:yyyy-MM-dd}");
        if (filtro.FechaFin.HasValue) valores.Add($"Hasta={filtro.FechaFin:yyyy-MM-dd}");
        return valores.Count == 0 ? "Sin filtros" : string.Join(" | ", valores);
    }
}
