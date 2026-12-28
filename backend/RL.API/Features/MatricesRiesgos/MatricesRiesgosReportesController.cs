using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using RL.API.Core.Security;
using RL.API.Features.MatricesRiesgos.Application;
using RL.API.Features.MatricesRiesgos.Contracts;
using RL.API.Features.MatricesRiesgos.Persistence;
using RL.API.Shared.Results;
using RL.API.Infrastructure.Database;
using RL.API.Infrastructure.Reporting;

namespace RL.API.Features.MatricesRiesgos;

[ApiController]
[Authorize]
[ModuloAuthorize(10)]
[AuthenticatedRegistrarScope]
[Route("api/matrices-riesgos/reportes")]
public sealed class MatricesRiesgosReportesController : ControllerBase
{
    private static readonly DynamicEvaluationProjectionMapper SharedDynamicMapper = new();
    private readonly IMatricesRiesgosAppService _matrices;
    private readonly IMatricesRiesgosReportExportService _exportador;
    private readonly IDynamicEvaluationProjectionService? _proyeccionesDinamicas;
    private readonly IInstitutionalProjectionReadRepository? _relaciones;

    public MatricesRiesgosReportesController(
        IMatricesRiesgosAppService matrices,
        IMatricesRiesgosReportExportService exportador,
        IDynamicEvaluationProjectionService? proyeccionesDinamicas = null,
        IInstitutionalProjectionReadRepository? relaciones = null,
        OracleDbContext? database = null,
        ILogger<DynamicEvaluationProjectionService>? dynamicLogger = null,
        IDynamicCanonicalFieldProjectionService? canonicalFields = null,
        VersionedCalculationRuntimeService? versionedRuntime = null)
    {
        _matrices = matrices;
        _exportador = exportador;
        _proyeccionesDinamicas = proyeccionesDinamicas
            ?? (database is not null
                ? new DynamicEvaluationProjectionService(
                    new DynamicEvaluationProjectionReadRepository(database),
                    SharedDynamicMapper,
                    dynamicLogger ?? NullLogger<DynamicEvaluationProjectionService>.Instance,
                    canonicalFields ?? new DynamicCanonicalFieldProjectionService(
                        new InstitutionalProjectionReadRepository(database),
                        new InstitutionalProjectionMapper()),
                    versionedRuntime)
                : null);
        _relaciones = relaciones;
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

        var proyecciones = await ObtenerProyeccionesDinamicasAsync(resultado.Data, cancellationToken);
        if (!proyecciones.Success || proyecciones.Data is null)
            return StatusCode(proyecciones.StatusCode, new { success = false, mensaje = proyecciones.Message });

        try
        {
            ArchivoReporteDto archivo = await _exportador.CrearExcelMatrizDinamicaAsync(resultado.Data, proyecciones.Data, DescribirFiltros(filtro), cancellationToken);
            return File(archivo.Contenido, archivo.ContentType, archivo.NombreArchivo);
        }
        catch (InstitutionalBrandingUnavailableException exception)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { success = false, codigo = exception.Code, mensaje = exception.Message });
        }
        catch (ConsolidatedReportExportException)
        {
            return Conflict(new
            {
                success = false,
                codigo = "PROYECCION_INCONSISTENTE",
                mensaje = "No fue posible verificar la correspondencia completa de las evaluaciones. No se generó un archivo parcial."
            });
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

        var proyecciones = await ObtenerProyeccionesDinamicasAsync(resultado.Data, cancellationToken);
        if (!proyecciones.Success || proyecciones.Data is null)
            return StatusCode(proyecciones.StatusCode, new { success = false, mensaje = proyecciones.Message });

        try
        {
            ArchivoReporteDto archivo = await _exportador.CrearPdfMatrizDinamicaAsync(resultado.Data, proyecciones.Data, DescribirFiltros(filtro), cancellationToken);
            return File(archivo.Contenido, archivo.ContentType, archivo.NombreArchivo);
        }
        catch (InstitutionalBrandingUnavailableException exception)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { success = false, codigo = exception.Code, mensaje = exception.Message });
        }
        catch (ConsolidatedReportExportException)
        {
            return Conflict(new
            {
                success = false,
                codigo = "PROYECCION_INCONSISTENTE",
                mensaje = "No fue posible verificar la correspondencia completa de las evaluaciones. No se generó un archivo parcial."
            });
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
        var resultado = await _matrices.ListarEvaluacionesConsolidadasParaExportacionAsync(filtro, cancellationToken);
        if (!resultado.Success || resultado.Data is null)
            return StatusCode(resultado.StatusCode, new { success = false, mensaje = resultado.Message });

        if (resultado.Data.Items.Count != resultado.Data.TotalEvaluaciones)
            return Conflict(new
            {
                success = false,
                codigo = "CONSULTA_INCOMPLETA",
                mensaje = "La consulta no devolvió todas las evaluaciones del filtro. No se generó un archivo parcial."
            });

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

        IReadOnlyDictionary<long, DynamicEvaluationProjectionDto> proyeccionesDinamicas;
        IReadOnlyDictionary<long, InstitutionalProjectionSnapshot> relacionesData;
        if (filas.Count == 0)
        {
            proyeccionesDinamicas = new Dictionary<long, DynamicEvaluationProjectionDto>();
            relacionesData = new Dictionary<long, InstitutionalProjectionSnapshot>();
        }
        else
        {
            if (_proyeccionesDinamicas is null)
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new
                {
                    success = false,
                    codigo = "PROYECCION_DINAMICA_NO_DISPONIBLE",
                    mensaje = "No fue posible preparar la estructura histórica de las evaluaciones."
                });

            long userId = ObtenerUsuarioId();
            if (userId <= 0) return Unauthorized(new { success = false, mensaje = "La sesión no contiene una identidad válida." });

            var dinamicas = await _proyeccionesDinamicas.GetManyAsync(
                filas.Select(row => row.EvaluacionId).ToArray(), userId, cancellationToken);
            if (!dinamicas.Success || dinamicas.Data is null)
                return StatusCode(dinamicas.StatusCode, new { success = false, mensaje = dinamicas.Message });
            long[] expectedProjectionIds = filas.Select(row => row.EvaluacionId).Order().ToArray();
            long[] actualProjectionIds = dinamicas.Data.Keys.Order().ToArray();
            if (!expectedProjectionIds.SequenceEqual(actualProjectionIds))
                return Conflict(new
                {
                    success = false,
                    codigo = "PROYECCION_INCOMPLETA",
                    mensaje = "No fue posible verificar la estructura histórica completa de las evaluaciones. No se generó un archivo parcial."
                });
            proyeccionesDinamicas = dinamicas.Data;

            if (_relaciones is null)
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new
                {
                    success = false,
                    codigo = "RELACIONES_NO_DISPONIBLES",
                    mensaje = "No fue posible preparar las relaciones autorizadas de las evaluaciones."
                });

            try
            {
                relacionesData = await _relaciones.ReadManyAsync(expectedProjectionIds, userId, cancellationToken);
            }
            catch (Oracle.ManagedDataAccess.Client.OracleException) when (cancellationToken.IsCancellationRequested)
            {
                cancellationToken.ThrowIfCancellationRequested();
                throw;
            }
            catch (Oracle.ManagedDataAccess.Client.OracleException)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new
                {
                    success = false,
                    codigo = "RELACIONES_NO_DISPONIBLES",
                    mensaje = "No fue posible preparar las relaciones autorizadas de las evaluaciones."
                });
            }
            long[] actualRelationshipIds = relacionesData.Keys.Order().ToArray();
            if (!expectedProjectionIds.SequenceEqual(actualRelationshipIds)
                || resultado.Data.Items.Any(item => !relacionesData.TryGetValue(item.EvaId, out InstitutionalProjectionSnapshot? snapshot)
                    || snapshot.Evaluation.EvaId != item.EvaId
                    || snapshot.Evaluation.EvaRiesgoId != item.EvaRiesgoId
                    || snapshot.Risk.RieId != item.EvaRiesgoId))
                return Conflict(new
                {
                    success = false,
                    codigo = "RELACIONES_INCONSISTENTES",
                    mensaje = "No fue posible verificar todas las relaciones de las evaluaciones. No se generó un archivo parcial."
                });

        }

        string descripcionFiltros = DescribirFiltrosEvaluacionesConsolidadas(filtro, resultado.Data);
        try
        {
            ArchivoReporteDto archivo = esExcel
                ? await _exportador.CrearExcelEvaluacionesConsolidadasAsync(
                    resultado.Data.Items, proyeccionesDinamicas, relacionesData,
                    descripcionFiltros, User.Identity?.Name, cancellationToken)
                : await _exportador.CrearPdfEvaluacionesConsolidadasAsync(
                    resultado.Data.Items, proyeccionesDinamicas, relacionesData,
                    descripcionFiltros, User.Identity?.Name, cancellationToken);
            return File(archivo.Contenido, archivo.ContentType, archivo.NombreArchivo);
        }
        catch (InstitutionalBrandingUnavailableException exception)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { success = false, codigo = exception.Code, mensaje = exception.Message });
        }
        catch (ConsolidatedReportExportException)
        {
            return Conflict(new
            {
                success = false,
                codigo = "PROYECCION_INCONSISTENTE",
                mensaje = "No fue posible verificar la correspondencia completa de las evaluaciones. No se generó un archivo parcial."
            });
        }
    }

    private Task<ServiceResult<IReadOnlyDictionary<long, DynamicEvaluationProjectionDto>>> ObtenerProyeccionesDinamicasAsync(
        IReadOnlyList<RiesgoReporteFilaDto> filas, CancellationToken cancellationToken)
    {
        if (filas.Count == 0)
            return Task.FromResult(ServiceResult<IReadOnlyDictionary<long, DynamicEvaluationProjectionDto>>.Ok(
                new Dictionary<long, DynamicEvaluationProjectionDto>()));
        if (_proyeccionesDinamicas is null)
            return Task.FromResult(new ServiceResult<IReadOnlyDictionary<long, DynamicEvaluationProjectionDto>>(
                false, null, "No fue posible preparar la estructura histórica de las evaluaciones.", StatusCodes.Status503ServiceUnavailable));
        long userId = long.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out long parsed) ? parsed : 0;
        if (userId <= 0)
            return Task.FromResult(new ServiceResult<IReadOnlyDictionary<long, DynamicEvaluationProjectionDto>>(
                false, null, "La sesión no contiene una identidad válida.", StatusCodes.Status401Unauthorized));
        return _proyeccionesDinamicas.GetManyAsync(filas.Select(row => row.EvaluacionId).ToArray(), userId, cancellationToken);
    }

    private long ObtenerUsuarioId() =>
        long.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out long parsed) ? parsed : 0;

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
