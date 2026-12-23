using System.IO.Compression;
using System.Reflection;
using System.Security.Claims;
using System.Text;
using System.Xml.Linq;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using RL.API.Features.MatricesRiesgos;
using RL.API.Features.MatricesRiesgos.Application;
using RL.API.Features.MatricesRiesgos.Contracts;
using RL.API.Features.MatricesRiesgos.Domain;
using RL.API.Features.MatricesRiesgos.Persistence;
using RL.API.Shared.Results;
using Xunit;

namespace RL.API.Tests.Features.MatricesRiesgos;

public sealed class MatricesRiesgosPhase11ReportExportTests
{
    private readonly MatricesRiesgosReportExportService _service = new();

    [Fact]
    public void ExcelConsolidado_GeneraXlsxValidoCon82ColumnasPorCadaRiesgo()
    {
        IReadOnlyList<RiesgoReporteFilaDto> rows = CreateRows(35);
        Dictionary<long, InstitutionalEvaluationProjectionDto> projections = CreateProjections(rows);
        ArchivoReporteDto file = _service.CrearExcelMatrizCompleta(rows, projections, "Estado=APROBADA");

        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", file.ContentType);
        Assert.EndsWith(".xlsx", file.NombreArchivo, StringComparison.OrdinalIgnoreCase);
        using var stream = new MemoryStream(file.Contenido);
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        Assert.NotNull(zip.GetEntry("[Content_Types].xml"));
        XDocument sheet = XDocument.Load(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open());
        XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        XElement[] rowsInSheet = sheet.Descendants(ns + "row").ToArray();
        string[] expectedHeaders = new InstitutionalProjectionMapper().GetFieldCatalog().Select(field => field.FieldLabel).ToArray();
        string[] headers = rowsInSheet.Single(row => (string?)row.Attribute("r") == "4")
            .Elements(ns + "c").Select(cell => (string?)cell.Element(ns + "is")?.Element(ns + "t") ?? string.Empty).ToArray();

        Assert.Equal(82, headers.Length);
        Assert.Equal(expectedHeaders, headers);
        Assert.Equal(35, rowsInSheet.Count(row => int.TryParse((string?)row.Attribute("r"), out int number) && number >= 5));
        Assert.All(rowsInSheet.Where(row => int.TryParse((string?)row.Attribute("r"), out int number) && number >= 5),
            row => Assert.Equal(82, row.Elements(ns + "c").Count()));
        Assert.Contains("Estado=APROBADA", sheet.ToString(SaveOptions.DisableFormatting), StringComparison.Ordinal);
        Assert.Contains("R-035", sheet.ToString(SaveOptions.DisableFormatting), StringComparison.Ordinal);
    }

    [Fact]
    public void PdfConsolidado_GeneraPdfCompletoConCamposCanonicosEnOrden()
    {
        IReadOnlyList<RiesgoReporteFilaDto> rows = CreateRows(3);
        Dictionary<long, InstitutionalEvaluationProjectionDto> projections = CreateProjections(rows);
        ArchivoReporteDto file = _service.CrearPdfMatrizCompleta(rows, projections, "Estado=APROBADA");

        Assert.Equal("application/pdf", file.ContentType);
        string content = Encoding.Latin1.GetString(file.Contenido);
        Assert.StartsWith("%PDF-1.4", content, StringComparison.Ordinal);
        Assert.Contains("/MediaBox [0 0 841.89 595.28]", content, StringComparison.Ordinal);
        Assert.Contains("/Count ", content, StringComparison.Ordinal);
        Assert.Contains("R-003", content, StringComparison.Ordinal);
        Assert.Contains("Estado=APROBADA", content, StringComparison.Ordinal);
        Assert.EndsWith("%%EOF", content, StringComparison.Ordinal);

        string[] labels = new InstitutionalProjectionMapper().GetFieldCatalog().Select(field => field.FieldLabel).ToArray();
        int previous = -1;
        foreach (string label in labels)
        {
            int index = content.IndexOf(EscapePdfString(label), StringComparison.Ordinal);
            Assert.True(index > previous, $"PDF canonical field missing or out of order: {label}");
            previous = index;
        }
        Assert.Contains("valor-82", content, StringComparison.Ordinal);
    }

    [Fact]
    public void ReportesVacios_ConservanWorkbookDe82ColumnasYDocumentoPdfValido()
    {
        IReadOnlyList<RiesgoReporteFilaDto> rows = Array.Empty<RiesgoReporteFilaDto>();
        var projections = new Dictionary<long, InstitutionalEvaluationProjectionDto>();
        ArchivoReporteDto excel = _service.CrearExcelMatrizCompleta(rows, projections);
        ArchivoReporteDto pdf = _service.CrearPdfMatrizCompleta(rows, projections);

        using var stream = new MemoryStream(excel.Contenido);
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        XDocument sheet = XDocument.Load(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open());
        XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        XElement header = sheet.Descendants(ns + "row").Single(row => (string?)row.Attribute("r") == "4");
        Assert.Equal(82, header.Elements(ns + "c").Count());
        Assert.Contains("Sin información", sheet.ToString(SaveOptions.DisableFormatting), StringComparison.Ordinal);
        string pdfText = Encoding.Latin1.GetString(pdf.Contenido);
        Assert.StartsWith("%PDF-1.4", pdfText, StringComparison.Ordinal);
        Assert.Contains(EscapePdfString("SIN INFORMACIÓN"), pdfText, StringComparison.Ordinal);
        Assert.EndsWith("%%EOF", pdfText, StringComparison.Ordinal);
    }

    [Fact]
    public void ExportacionesConsolidado_FallanCerradoSiFaltaProyeccionSeleccionada()
    {
        RiesgoReporteFilaDto row = CreateRows(1).Single();
        Assert.Throws<InvalidOperationException>(() => _service.CrearExcelMatrizCompleta([row], new Dictionary<long, InstitutionalEvaluationProjectionDto>()));
        Assert.Throws<InvalidOperationException>(() => _service.CrearPdfMatrizCompleta([row], new Dictionary<long, InstitutionalEvaluationProjectionDto>()));
    }

    [Fact]
    public async Task EvaluacionesConsolidadasExport_FiltroRopCump55_ExportaSoloEsaEvaluacionEnExcelYPdf()
    {
        var item = new EvaluacionConsolidadaItemDto
        {
            EvaId = 555,
            EvaRiesgoId = 55,
            RiesgoCodigo = "ROP-CUMP-55",
            RiesgoNombre = "Riesgo único filtrado",
            FamiliaId = 3,
            FamiliaCodigo = "MATRIZ_RIESGOS_LAFT",
            FamiliaNombre = "Matriz LAFT",
            EvaVersionId = 61,
            VersionCodigo = "MATRIZ_RIESGOS_LAFT_V1",
            VersionNumero = 1,
            RegistradorId = 1,
            RegistradorNombre = "Administrador Sistema",
            Estado = "APROBADA",
            FechaRegistro = new DateTime(2026, 9, 17)
        };
        var paginado = new EvaluacionesConsolidadasPaginadasDto
        {
            Items = [item],
            Pagina = 1,
            RegistrosPorPagina = 10,
            TotalEvaluaciones = 1,
            TotalRiesgos = 1,
            ModoAplicado = "FAMILIA",
            FamiliaResueltaId = 3,
            FamiliaResueltaCodigo = "MATRIZ_RIESGOS_LAFT",
            FamiliaResueltaNombre = "Matriz LAFT"
        };
        var row = new RiesgoReporteFilaDto { RiesgoId = 55, EvaluacionId = 555, VersionFormularioId = 61, CodigoRiesgo = "ROP-CUMP-55", EstadoEvaluacion = "APROBADA" };
        Dictionary<long, InstitutionalEvaluationProjectionDto> projections = CreateProjections([row]);

        IMatricesRiesgosAppService matrices = ExportMatricesAppServiceProxy.Create(_ => ServiceResult<EvaluacionesConsolidadasPaginadasDto>.Ok(paginado));
        var projService = new ExportProjectionServiceStub((ids, userId) =>
        {
            Assert.Equal(9001, userId);
            Assert.Equal(new[] { 555L }, ids.ToArray());
            return ServiceResult<IReadOnlyDictionary<long, InstitutionalEvaluationProjectionDto>>.Ok(projections);
        });
        var dynamicService = CreateDynamicProjectionService([item]);
        var relatedRepository = CreateRelatedRepository([item]);

        MatricesRiesgosReportesController controller = CrearControllerAutenticado(matrices, projService, 9001, dynamicService, relatedRepository);
        var filtro = new ConsultaEvaluacionesConsolidadasDto { Modo = "FAMILIA", FamiliaId = 3, Buscar = "ROP-CUMP-55" };

        FileContentResult excelRes = Assert.IsType<FileContentResult>(await controller.DescargarEvaluacionesConsolidadasExcel(filtro));
        FileContentResult pdfRes = Assert.IsType<FileContentResult>(await controller.DescargarEvaluacionesConsolidadasPdf(filtro));

        using var stream = new MemoryStream(excelRes.FileContents);
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        XDocument sheet = XDocument.Load(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open());
        XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        XElement[] dataRows = sheet.Descendants(ns + "row").Where(r => int.TryParse((string?)r.Attribute("r"), out int n) && n >= 5).ToArray();
        Assert.Single(dataRows);
        string sheetXml = sheet.ToString(SaveOptions.DisableFormatting);
        Assert.Contains("ROP-CUMP-55", sheetXml, StringComparison.Ordinal);
        Assert.Contains("Buscar=ROP-CUMP-55", sheetXml, StringComparison.Ordinal);
        Assert.Contains("Evaluaciones=1", sheetXml, StringComparison.Ordinal);
        Assert.DoesNotContain("ROP-CUMP-58", sheetXml, StringComparison.Ordinal);

        string pdfText = Encoding.Latin1.GetString(pdfRes.FileContents);
        Assert.Contains("ROP-CUMP-55", pdfText, StringComparison.Ordinal);
        Assert.Contains("Buscar=ROP-CUMP-55", pdfText, StringComparison.Ordinal);
        Assert.Contains("Evaluaciones=1", pdfText, StringComparison.Ordinal);
        Assert.DoesNotContain("ROP-CUMP-58", pdfText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EvaluacionesConsolidadasExport_FamiliaSinEvaluaciones_NoFiltraDatosAjenosNiConsultaProyecciones()
    {
        var vacio = new EvaluacionesConsolidadasPaginadasDto
        {
            Items = [],
            Pagina = 1,
            RegistrosPorPagina = 10,
            TotalEvaluaciones = 0,
            TotalRiesgos = 0,
            ModoAplicado = "PREDETERMINADA",
            FamiliaResueltaId = 1,
            FamiliaResueltaCodigo = "BLOCK7_FAMILIA",
            FamiliaResueltaNombre = "Familia vacía"
        };
        IMatricesRiesgosAppService matrices = ExportMatricesAppServiceProxy.Create(_ => ServiceResult<EvaluacionesConsolidadasPaginadasDto>.Ok(vacio));
        var projService = new ExportProjectionServiceStub((_, _) =>
            throw new InvalidOperationException("No debe consultar proyecciones cuando hay 0 evaluaciones."));

        MatricesRiesgosReportesController controller = CrearControllerAutenticado(matrices, projService, 9001);
        var filtro = new ConsultaEvaluacionesConsolidadasDto { Modo = "PREDETERMINADA" };

        FileContentResult excelRes = Assert.IsType<FileContentResult>(await controller.DescargarEvaluacionesConsolidadasExcel(filtro));
        FileContentResult pdfRes = Assert.IsType<FileContentResult>(await controller.DescargarEvaluacionesConsolidadasPdf(filtro));

        using var stream = new MemoryStream(excelRes.FileContents);
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        string sheetXml = XDocument.Load(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open()).ToString(SaveOptions.DisableFormatting);
        Assert.Contains("Sin información", sheetXml, StringComparison.Ordinal);
        Assert.Contains("Evaluaciones=0", sheetXml, StringComparison.Ordinal);
        Assert.DoesNotContain("ROP-CUMP-55", sheetXml, StringComparison.Ordinal);

        string pdfText = Encoding.Latin1.GetString(pdfRes.FileContents);
        Assert.Contains(EscapePdfString("SIN INFORMACIÓN"), pdfText, StringComparison.Ordinal);
        Assert.Contains("Evaluaciones=0", pdfText, StringComparison.Ordinal);
        Assert.Equal(0, projService.GetManyCalls);
    }

    [Fact]
    public async Task EvaluacionesConsolidadasExport_MasDeDiezFiltrados_ExportaTodosSinTruncarPorPaginacion()
    {
        IReadOnlyList<RiesgoReporteFilaDto> rows = CreateRows(15);
        List<EvaluacionConsolidadaItemDto> items = rows.Select(r => new EvaluacionConsolidadaItemDto
        {
            EvaId = r.EvaluacionId,
            EvaRiesgoId = r.RiesgoId,
            RiesgoCodigo = r.CodigoRiesgo,
            RiesgoNombre = $"Nombre {r.CodigoRiesgo}",
            FamiliaId = 3,
            FamiliaCodigo = "MATRIZ_RIESGOS_LAFT",
            FamiliaNombre = "Matriz LAFT",
            EvaVersionId = 61,
            VersionCodigo = "V1",
            VersionNumero = 1,
            RegistradorId = 1,
            RegistradorNombre = "Admin",
            Estado = "APROBADA",
            FechaRegistro = new DateTime(2026, 9, 17)
        }).ToList();
        var paginado = new EvaluacionesConsolidadasPaginadasDto
        {
            Items = items,
            Pagina = 1,
            RegistrosPorPagina = 10,
            TotalEvaluaciones = 15,
            TotalRiesgos = 15,
            ModoAplicado = "FAMILIA",
            FamiliaResueltaId = 3,
            FamiliaResueltaCodigo = "MATRIZ_RIESGOS_LAFT"
        };
        Dictionary<long, InstitutionalEvaluationProjectionDto> projections = CreateProjections(rows);

        IMatricesRiesgosAppService matrices = ExportMatricesAppServiceProxy.Create(_ => ServiceResult<EvaluacionesConsolidadasPaginadasDto>.Ok(paginado));
        var projService = new ExportProjectionServiceStub((ids, userId) =>
        {
            Assert.Equal(9001, userId);
            Assert.Equal(15, ids.Count);
            return ServiceResult<IReadOnlyDictionary<long, InstitutionalEvaluationProjectionDto>>.Ok(projections);
        });
        var dynamicService = CreateDynamicProjectionService(items);
        var relatedRepository = CreateRelatedRepository(items);

        MatricesRiesgosReportesController controller = CrearControllerAutenticado(matrices, projService, 9001, dynamicService, relatedRepository);
        var filtro = new ConsultaEvaluacionesConsolidadasDto { Modo = "FAMILIA", FamiliaId = 3, Pagina = 1, RegistrosPorPagina = 10 };

        FileContentResult excelRes = Assert.IsType<FileContentResult>(await controller.DescargarEvaluacionesConsolidadasExcel(filtro));
        using var stream = new MemoryStream(excelRes.FileContents);
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        XDocument sheet = XDocument.Load(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open());
        XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        int count = sheet.Descendants(ns + "row").Count(r => int.TryParse((string?)r.Attribute("r"), out int n) && n >= 5);
        Assert.Equal(15, count);
    }

    private MatricesRiesgosReportesController CrearControllerAutenticado(
        IMatricesRiesgosAppService matrices,
        IInstitutionalProjectionService projections,
        long userId,
        IDynamicEvaluationProjectionService? dynamicProjections = null,
        IInstitutionalProjectionReadRepository? relatedRepository = null)
    {
        var controller = new MatricesRiesgosReportesController(matrices, _service, projections, dynamicProjections, relatedRepository);
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                    [new Claim(ClaimTypes.NameIdentifier, userId.ToString(System.Globalization.CultureInfo.InvariantCulture))],
                    "TestAuth"))
            }
        };
        return controller;
    }

    private static IInstitutionalProjectionReadRepository CreateRelatedRepository(
        IReadOnlyList<EvaluacionConsolidadaItemDto> items)
    {
        var snapshots = items.ToDictionary(item => item.EvaId, item => new InstitutionalProjectionSnapshot(
            new EvaluacionRiesgoDto { EvaId = item.EvaId, EvaRiesgoId = item.EvaRiesgoId },
            new RiesgoDto { RieId = item.EvaRiesgoId, RieCodigo = item.RiesgoCodigo, RieNombre = item.RiesgoNombre },
            Array.Empty<RiesgoDto>(), Array.Empty<ControlRiesgoDto>(), new MitigacionBloque4Dto(), new MatrizBloque6Dto(), 1));
        return new ExportRelatedRepositoryStub(snapshots);
    }

    private static IDynamicEvaluationProjectionService CreateDynamicProjectionService(
        IReadOnlyList<EvaluacionConsolidadaItemDto> items)
    {
        var projections = items.ToDictionary(item => item.EvaId, item =>
        {
            var sections = new[]
            {
                new DynamicEvaluationSectionDto("institutional", 1, "Datos institucionales", null,
                [new DynamicEvaluationFieldDto("codigo", "CODIGO", "Código", "texto", 1, false, false, true, true,
                    "ONE", "CAPTURED", item.RiesgoCodigo, item.RiesgoCodigo, "VALUE", null, null, null)])
            };
            return new DynamicEvaluationProjectionDto(
                item.EvaId, item.EvaRiesgoId, item.RiesgoCodigo, item.RiesgoNombre, null,
                item.FamiliaId, item.FamiliaCodigo, item.FamiliaNombre, item.FamiliaActiva, item.FamiliaArchivada,
                item.EvaVersionId, item.VersionCodigo, item.VersionNumero, item.VersionEstado, new string('a', 64),
                item.VersionVigente, item.RegistradorId, item.RegistradorNombre, item.RegistradorEmail, item.Estado,
                item.FechaRegistro, 1, sections.Length, 1, 1, true, sections,
                new Dictionary<string, object?>(), new DynamicEvaluationComplementaryDto(0, 0, true));
        });

        return new ExportDynamicProjectionServiceStub((ids, userId, _) =>
        {
            Assert.Equal(9001, userId);
            Assert.Equal(items.Select(item => item.EvaId).Order(), ids.Order());
            return Task.FromResult(ServiceResult<IReadOnlyDictionary<long, DynamicEvaluationProjectionDto>>.Ok(projections));
        });
    }

    private static IReadOnlyList<RiesgoReporteFilaDto> CreateRows(int count) => Enumerable.Range(1, count)
        .Select(index => new RiesgoReporteFilaDto
        {
            RiesgoId = index,
            EvaluacionId = index + 100,
            VersionFormularioId = 1,
            CodigoRiesgo = $"R-{index:D3}",
            EstadoEvaluacion = "APROBADA"
        }).ToArray();

    private static Dictionary<long, InstitutionalEvaluationProjectionDto> CreateProjections(IEnumerable<RiesgoReporteFilaDto> rows)
    {
        InstitutionalProjectionFieldDefinitionDto[] catalog = new InstitutionalProjectionMapper().GetFieldCatalog().ToArray();
        return rows.ToDictionary(row => row.EvaluacionId, row => new InstitutionalEvaluationProjectionDto(
            row.EvaluacionId,
            row.CodigoRiesgo,
            catalog.Select(field => new InstitutionalProjectionFieldDto(
                field.FieldNumber,
                field.FieldKey,
                field.FieldLabel,
                field.ValueType,
                field.FieldNumber == 2 ? row.CodigoRiesgo : field.FieldNumber == 82 ? "valor-82" : $"valor-{field.FieldNumber:D2}",
                "VALUE",
                field.Source)).ToArray()) { RiskId = row.RiesgoId });
    }

    private static string EscapePdfString(string value) => value.Replace("\\", "\\\\", StringComparison.Ordinal)
        .Replace("(", "\\(", StringComparison.Ordinal).Replace(")", "\\)", StringComparison.Ordinal);

    private sealed class ExportProjectionServiceStub(
        Func<IReadOnlyCollection<long>, long, ServiceResult<IReadOnlyDictionary<long, InstitutionalEvaluationProjectionDto>>> handler)
        : IInstitutionalProjectionService
    {
        public int GetManyCalls { get; private set; }

        public Task<ServiceResult<InstitutionalEvaluationProjectionDto>> GetAsync(long evaluationId, long userId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<ServiceResult<IReadOnlyDictionary<long, InstitutionalEvaluationProjectionDto>>> GetManyAsync(
            IReadOnlyCollection<long> evaluationIds, long userId, CancellationToken cancellationToken)
        {
            GetManyCalls++;
            return Task.FromResult(handler(evaluationIds, userId));
        }
    }

    private sealed class ExportDynamicProjectionServiceStub(
        Func<IReadOnlyCollection<long>, long, CancellationToken,
            Task<ServiceResult<IReadOnlyDictionary<long, DynamicEvaluationProjectionDto>>>> handler)
        : IDynamicEvaluationProjectionService
    {
        public Task<ServiceResult<DynamicEvaluationProjectionDto>> GetAsync(
            long evaluationId, long userId, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<ServiceResult<IReadOnlyDictionary<long, DynamicEvaluationProjectionDto>>> GetManyAsync(
            IReadOnlyCollection<long> evaluationIds, long userId, CancellationToken cancellationToken) =>
            handler(evaluationIds, userId, cancellationToken);
    }

    private sealed class ExportRelatedRepositoryStub(
        IReadOnlyDictionary<long, InstitutionalProjectionSnapshot> snapshots) : IInstitutionalProjectionReadRepository
    {
        public Task<InstitutionalProjectionSnapshot?> ReadAsync(long evaluationId, long userId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyDictionary<long, InstitutionalProjectionSnapshot>> ReadManyAsync(
            IReadOnlyCollection<long> evaluationIds, long userId, CancellationToken cancellationToken)
        {
            Assert.Equal(9001, userId);
            IReadOnlyDictionary<long, InstitutionalProjectionSnapshot> selected = snapshots
                .Where(entry => evaluationIds.Contains(entry.Key))
                .ToDictionary(entry => entry.Key, entry => entry.Value);
            return Task.FromResult(selected);
        }
    }

    public class ExportMatricesAppServiceProxy : DispatchProxy
    {
        private Func<ConsultaEvaluacionesConsolidadasDto, ServiceResult<EvaluacionesConsolidadasPaginadasDto>> _handler = null!;

        public static IMatricesRiesgosAppService Create(
            Func<ConsultaEvaluacionesConsolidadasDto, ServiceResult<EvaluacionesConsolidadasPaginadasDto>> handler)
        {
            object proxy = Create<IMatricesRiesgosAppService, ExportMatricesAppServiceProxy>()!;
            ((ExportMatricesAppServiceProxy)proxy)._handler = handler;
            return (IMatricesRiesgosAppService)proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod?.Name == nameof(IMatricesRiesgosAppService.ListarEvaluacionesConsolidadasParaExportacionAsync)
                && args is [ConsultaEvaluacionesConsolidadasDto filtro, ..])
            {
                if (args.Length > 1 && args[1] is CancellationToken ct)
                {
                    ct.ThrowIfCancellationRequested();
                }

                return Task.FromResult(_handler(filtro));
            }
            throw new NotSupportedException($"Método no esperado en prueba: {targetMethod?.Name}");
        }
    }
}
