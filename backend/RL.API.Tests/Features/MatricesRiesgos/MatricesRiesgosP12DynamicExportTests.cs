using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using RL.API.Features.MatricesRiesgos.Application;
using RL.API.Features.MatricesRiesgos.Contracts;
using RL.API.Features.MatricesRiesgos.Persistence;
using RL.API.Infrastructure.Reporting;
using Xunit;

namespace RL.API.Tests.Features.MatricesRiesgos;

public sealed class MatricesRiesgosP12DynamicExportTests
{
    private readonly MatricesRiesgosReportExportService _exporter = new();

    [Fact]
    public async Task HistoricalExports_UseVisibleCalculationLabelsAndKeepMitigationHistorySeparateFromMonitoring()
    {
        EvaluacionConsolidadaItemDto item = CreateItem(1_420, 1_520, 1_620, 1_720, "Familia histórica", 1, "FAM_V1");
        DynamicEvaluationProjectionDto projection = CreateProjection(item,
            [
                Field("resultado_personalizado", "Resultado visible de la versión histórica", "formula", 1, 4, "4", "VALUE"),
                Field("resultado_no_finito", "Resultado no finito", "decimal", 2, double.NaN, "NaN%", "VALUE")
            ]) with
        {
            ResumenCalculosPersistidos = new Dictionary<string, object?>
            {
                ["resultado_personalizado"] = 4,
                ["sin_etiqueta_disponible"] = 9,
                ["resultado_no_finito"] = double.NaN
            }
        };
        DynamicEvaluationControlDto control = new(
            item.EvaId, 1_810, "PREVENTIVO", "Control de prueba", "MANUAL", "ACTIVO", null, null,
            [new DynamicControlEffectivenessHistoryDto(1_911, 4m, "Prueba de llenado de formulario 2")]);
        IReadOnlyDictionary<long, InstitutionalProjectionSnapshot> related = CreateEmptyRelatedSnapshots([item]);
        related = new Dictionary<long, InstitutionalProjectionSnapshot>
        {
            [item.EvaId] = related[item.EvaId] with
            {
                Controls = [new ControlRiesgoDto
                {
                    ConId = control.ControlId,
                    ConEvaluacionId = item.EvaId,
                    ConTipo = control.Tipo,
                    ConDescripcion = control.Descripcion,
                    ConAutomatizacion = control.Automatizacion,
                    ConEstado = control.Estado,
                    ConEstadoMonitoreo = control.EstadoMonitoreo,
                    ConEfectividadMonitoreo = control.EfectividadMonitoreo
                }],
                ControlProyecciones = [control]
            }
        };

        ArchivoReporteDto excel = await _exporter.CrearExcelEvaluacionesConsolidadasAsync(
            [item], new Dictionary<long, DynamicEvaluationProjectionDto> { [item.EvaId] = projection }, related, "Versión histórica", "Prueba");
        ArchivoReporteDto pdf = await _exporter.CrearPdfEvaluacionesConsolidadasAsync(
            [item], new Dictionary<long, DynamicEvaluationProjectionDto> { [item.EvaId] = projection }, related, "Versión histórica", "Prueba");

        using (var stream = new MemoryStream(excel.Contenido))
        using (ZipArchive archive = new(stream, ZipArchiveMode.Read))
        {
            string workbookContent = string.Join("\n", archive.Entries
                .Where(entry => entry.FullName.StartsWith("xl/", StringComparison.Ordinal))
                .Select(entry => ReadEntry(archive, entry.FullName)));
            Assert.Contains("Resultado visible de la versión histórica", workbookContent, StringComparison.Ordinal);
            Assert.DoesNotContain("resultado_personalizado", workbookContent, StringComparison.Ordinal);
            Assert.Contains("Resultado calculado", workbookContent, StringComparison.Ordinal);
            Assert.DoesNotContain("sin_etiqueta_disponible", workbookContent, StringComparison.Ordinal);
            Assert.Contains("Efectividad registrada (%)", workbookContent, StringComparison.Ordinal);
            Assert.Contains("Prueba de llenado de formulario 2", workbookContent, StringComparison.Ordinal);
            Assert.Contains("<v>4</v>", workbookContent, StringComparison.Ordinal);
            Assert.Contains("Preventivo", workbookContent, StringComparison.Ordinal);
            Assert.Contains("Manual", workbookContent, StringComparison.Ordinal);
            Assert.Contains("Activo", workbookContent, StringComparison.Ordinal);
            Assert.Contains("Sin dato registrado", workbookContent, StringComparison.Ordinal);
            Assert.Contains("Dato no disponible", workbookContent, StringComparison.Ordinal);
            Assert.Contains("Aprobada", workbookContent, StringComparison.Ordinal);
            Assert.Contains("Publicada", workbookContent, StringComparison.Ordinal);
            Assert.DoesNotContain("NaN", workbookContent, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("APROBADA", workbookContent, StringComparison.Ordinal);
            Assert.DoesNotContain("PUBLISHED", workbookContent, StringComparison.Ordinal);
            Assert.DoesNotContain("PREVENTIVO", workbookContent, StringComparison.Ordinal);
            Assert.DoesNotContain("MANUAL", workbookContent, StringComparison.Ordinal);
            Assert.DoesNotContain("ACTIVO", workbookContent, StringComparison.Ordinal);
        }

        string rawPdf = Encoding.Latin1.GetString(pdf.Contenido);
        string pdfText = string.Join(" ", ReadPdfTextItems(rawPdf));
        Assert.Contains("Resultado visible de la versión histórica", pdfText, StringComparison.Ordinal);
        Assert.DoesNotContain("resultado_personalizado", pdfText, StringComparison.Ordinal);
        Assert.Contains("Resultado calculado", pdfText, StringComparison.Ordinal);
        Assert.DoesNotContain("sin_etiqueta_disponible", pdfText, StringComparison.Ordinal);
        Assert.Contains("Efectividad registrada (%)", pdfText, StringComparison.Ordinal);
        Assert.Contains("Prueba de llenado de formulario 2", pdfText, StringComparison.Ordinal);
        Assert.Contains("4", pdfText, StringComparison.Ordinal);
        Assert.Contains("Preventivo", pdfText, StringComparison.Ordinal);
        Assert.Contains("Manual", pdfText, StringComparison.Ordinal);
        Assert.Contains("Activo", pdfText, StringComparison.Ordinal);
        Assert.Contains("Sin dato registrado", pdfText, StringComparison.Ordinal);
        Assert.Contains("Dato no disponible", pdfText, StringComparison.Ordinal);
        Assert.Contains("Aprobada", pdfText, StringComparison.Ordinal);
        Assert.Contains("Publicada", pdfText, StringComparison.Ordinal);
        Assert.DoesNotContain("NaN", pdfText, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("APROBADA", pdfText, StringComparison.Ordinal);
        Assert.DoesNotContain("PUBLISHED", pdfText, StringComparison.Ordinal);
        Assert.DoesNotContain("PREVENTIVO", pdfText, StringComparison.Ordinal);
        Assert.DoesNotContain("MANUAL", pdfText, StringComparison.Ordinal);
        Assert.DoesNotContain("ACTIVO", pdfText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task MixedFamiliesAndHistoricalVersions_AreSeparatedAndPreserveFilteredIdentityAndTypedValues()
    {
        EvaluacionConsolidadaItemDto first = CreateItem(701, 81, 11, 31, "Familia / Riesgo", 1, "V1");
        EvaluacionConsolidadaItemDto second = CreateItem(702, 82, 12, 32, "Familia / Riesgo", 2, "V2");
        DynamicEvaluationProjectionDto firstProjection = CreateProjection(first,
        [
            Field("zero", "Cero", "decimal", 1, 0L, "0", "VALUE"),
            Field("false", "Falso", "boolean", 2, false, "No", "VALUE"),
            Field("null", "Texto opcional", "texto", 3, null, null, "NULL"),
            Field("empty", "Vacío", "texto", 4, string.Empty, string.Empty, "EMPTY"),
            Field("hidden", "No aplica", "texto", 5, null, "No aplica", "NOT_APPLICABLE", visible: false),
            Field("date", "Fecha", "fecha", 6, "2026-12-22", "22/12/2026", "VALUE"),
            Field("formula", "Texto importado", "texto", 7, "=HYPERLINK(\"https://invalid.example\")", "=HYPERLINK(\"https://invalid.example\")", "VALUE"),
            Field("unicode", "Área descriptiva", "texto", 8, "Gestión ágil, Ñandú", "Gestión ágil, Ñandú", "VALUE"),
            Field("blank", "Vacío legítimo", "texto", 9, null, null, "LEGIT_BLANK"),
            Field("formula_blank", "Fórmula vacía", "texto", 10, null, null, "LEGIT_FORMULA_BLANK"),
            Field("calculation_pending", "Cálculo pendiente", "texto", 11, null, null, "CALCULATION_PENDING"),
            Field("operational_pending", "Seguimiento pendiente", "texto", 12, null, null, "OPERATIONAL_PENDING"),
            Field("absent_control", "Control ausente", "texto", 13, null, null, "ABSENT_CONTROL_PROJECTED"),
            Field("area", "Área", "selector-catalogo", 14, "SGRH", "Sub Gerencia Recursos Humanos · histórica v1", "VALUE") with
            {
                CatalogoCodigo = "CAT_AREA",
                CatalogoRevisionId = 3101,
                CatalogoNombre = "Áreas · revisión 1"
            },
            Field("areas", "Áreas consolidadas", "catalogo-multiple", 15, new[] { "CUMP", "RP" },
                "Cumplimiento · Régimen Profesional", "VALUE") with
            {
                CatalogoCodigo = "CAT_AREA_CONSOLIDADA",
                CatalogoRevisionId = 3101,
                CatalogoNombre = "Áreas consolidadas · revisión 1"
            },
            Field("clasificacion", "Clasificación", "selector-catalogo", 16, "CLAVE_SIN_ETIQUETA", null, "VALUE") with
            {
                CatalogoCodigo = "CAT_CLASIFICACION",
                CatalogoRevisionId = 3101,
                CatalogoNombre = "Clasificación · revisión 1"
            }
        ]);
        DynamicEvaluationProjectionDto secondProjection = CreateProjection(second,
        [
            Field("campo_nuevo", "Campo nuevo V2", "texto", 1, "valor V2", "valor V2", "VALUE"),
            Field("area", "Área", "selector-catalogo", 2, "SGRH", "Sub Gerencia Recursos Humanos · histórica v2", "VALUE") with
            {
                CatalogoCodigo = "CAT_AREA",
                CatalogoRevisionId = 3201,
                CatalogoNombre = "Áreas · revisión 2"
            }
        ]);

        ArchivoReporteDto excel = await _exporter.CrearExcelEvaluacionesConsolidadasAsync(
            [first, second],
            new Dictionary<long, DynamicEvaluationProjectionDto> { [first.EvaId] = firstProjection, [second.EvaId] = secondProjection },
            CreateEmptyRelatedSnapshots([first, second]),
            "Modo=TODAS | Registrador=20",
            "Javier QA");
        ArchivoReporteDto pdf = await _exporter.CrearPdfEvaluacionesConsolidadasAsync(
            [first, second],
            new Dictionary<long, DynamicEvaluationProjectionDto> { [first.EvaId] = firstProjection, [second.EvaId] = secondProjection },
            CreateEmptyRelatedSnapshots([first, second]),
            "Modo=TODAS | Registrador=20",
            "Javier QA");

        string directory = Path.Combine(Path.GetTempPath(), "rl-p12-dynamic-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            string excelPath = Path.Combine(directory, "consolidado.xlsx");
            File.WriteAllBytes(excelPath, excel.Contenido);
            using ZipArchive zip = ZipFile.OpenRead(excelPath);
            Assert.DoesNotContain(zip.Entries, entry =>
                entry.FullName.Contains("vbaProject", StringComparison.OrdinalIgnoreCase)
                || entry.FullName.StartsWith("xl/externalLinks/", StringComparison.OrdinalIgnoreCase));
            XNamespace spreadsheet = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            XDocument workbook = XDocument.Load(zip.GetEntry("xl/workbook.xml")!.Open());
            string[] sheetNames = workbook.Descendants(spreadsheet + "sheet")
                .Select(sheet => (string?)sheet.Attribute("name") ?? string.Empty).ToArray();
            Assert.Equal(3, sheetNames.Length);
            Assert.Equal(sheetNames.Length, sheetNames.Distinct(StringComparer.OrdinalIgnoreCase).Count());
            Assert.Equal("Resumen", sheetNames[0]);
            string summaryXml = ReadEntry(zip, "xl/worksheets/sheet1.xml");
            Assert.Contains("701", summaryXml, StringComparison.Ordinal);
            Assert.Contains("702", summaryXml, StringComparison.Ordinal);
            Assert.Contains("Modo=TODAS", summaryXml, StringComparison.Ordinal);
            Assert.Contains("Javier QA", summaryXml, StringComparison.Ordinal);
            Assert.Contains("Q5", summaryXml, StringComparison.Ordinal);
            Assert.Contains("<v>5</v>", summaryXml, StringComparison.Ordinal);
            Assert.True(summaryXml.IndexOf("701", StringComparison.Ordinal) < summaryXml.IndexOf("702", StringComparison.Ordinal));

            string firstSheetXml = ReadEntry(zip, "xl/worksheets/sheet2.xml");
            string secondSheetXml = ReadEntry(zip, "xl/worksheets/sheet3.xml");
            Assert.Contains("Campo nuevo V2", secondSheetXml, StringComparison.Ordinal);
            Assert.DoesNotContain("Campo nuevo V2", firstSheetXml, StringComparison.Ordinal);
            Assert.Contains("Cero — Valor", firstSheetXml, StringComparison.Ordinal);
            Assert.Contains("Cero — Estado", firstSheetXml, StringComparison.Ordinal);
            Assert.Contains("No aplica", firstSheetXml, StringComparison.Ordinal);
            Assert.Contains("Texto opcional", firstSheetXml, StringComparison.Ordinal);
            Assert.Contains("Sin dato registrado", firstSheetXml, StringComparison.Ordinal);
            Assert.Contains("Vacío", firstSheetXml, StringComparison.Ordinal);
            Assert.Contains("Sin dato", firstSheetXml, StringComparison.Ordinal);
            Assert.Contains("Pendiente", firstSheetXml, StringComparison.Ordinal);
            Assert.Contains("Con valor", firstSheetXml, StringComparison.Ordinal);
            Assert.Contains("22/12/2026", firstSheetXml, StringComparison.Ordinal);
            Assert.Contains("Gestión ágil, Ñandú", firstSheetXml, StringComparison.Ordinal);
            Assert.Contains("Sub Gerencia Recursos Humanos · histórica v1", firstSheetXml, StringComparison.Ordinal);
            Assert.Contains("Cumplimiento · Régimen Profesional", firstSheetXml, StringComparison.Ordinal);
            Assert.Contains("Etiqueta no disponible", firstSheetXml, StringComparison.Ordinal);
            Assert.DoesNotContain("SGRH", firstSheetXml, StringComparison.Ordinal);
            Assert.DoesNotContain("CUMP", firstSheetXml, StringComparison.Ordinal);
            Assert.DoesNotContain("CLAVE_SIN_ETIQUETA", firstSheetXml, StringComparison.Ordinal);
            Assert.Equal("Sub Gerencia Recursos Humanos · histórica v1",
                ReadInlineCellText(XDocument.Parse(firstSheetXml), "Datos generales · Área — Valor", 5));
            Assert.Equal("Sub Gerencia Recursos Humanos · histórica v1",
                ReadInlineCellText(XDocument.Parse(firstSheetXml), "Datos generales · Área — Presentación", 5));
            Assert.Equal("Cumplimiento · Régimen Profesional",
                ReadInlineCellText(XDocument.Parse(firstSheetXml), "Datos generales · Áreas consolidadas — Valor", 5));
            Assert.Equal("Etiqueta no disponible",
                ReadInlineCellText(XDocument.Parse(firstSheetXml), "Datos generales · Clasificación — Valor", 5));
            Assert.Contains("Sub Gerencia Recursos Humanos · histórica v2", secondSheetXml, StringComparison.Ordinal);
            Assert.DoesNotContain("Sub Gerencia Recursos Humanos · histórica v1", secondSheetXml, StringComparison.Ordinal);
            Assert.DoesNotContain("SGRH", secondSheetXml, StringComparison.Ordinal);
            Assert.Equal("Sub Gerencia Recursos Humanos · histórica v2",
                ReadInlineCellText(XDocument.Parse(secondSheetXml), "Datos generales · Área — Valor", 5));
            Assert.Contains(first.RiesgoCodigo, summaryXml, StringComparison.Ordinal);
            Assert.DoesNotContain("Gestión ágil, Ñandú", summaryXml, StringComparison.Ordinal);
            Assert.DoesNotContain("<f", firstSheetXml, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("<v>0</v>", firstSheetXml, StringComparison.Ordinal);
            Assert.Contains("t=\"b\"", firstSheetXml, StringComparison.Ordinal);
            Assert.Contains("=HYPERLINK", firstSheetXml, StringComparison.Ordinal);

            string pdfPath = Path.Combine(directory, "consolidado.pdf");
            File.WriteAllBytes(pdfPath, pdf.Contenido);
            string pdfBytes = Encoding.Latin1.GetString(File.ReadAllBytes(pdfPath));
            Assert.StartsWith("%PDF-1.4", pdfBytes, StringComparison.Ordinal);
            Assert.Contains("701", pdfBytes, StringComparison.Ordinal);
            Assert.Contains("702", pdfBytes, StringComparison.Ordinal);
            Assert.Contains("FAMILIA / RIESGO", pdfBytes, StringComparison.Ordinal);
            Assert.Contains("Campo nuevo V2", pdfBytes, StringComparison.Ordinal);
            Assert.Contains("No aplica", pdfBytes, StringComparison.Ordinal);
            Assert.Contains("Sin dato", pdfBytes, StringComparison.Ordinal);
            Assert.Contains("Pendiente", pdfBytes, StringComparison.Ordinal);
            Assert.Contains("Modo=TODAS", pdfBytes, StringComparison.Ordinal);
            Assert.Contains("Evaluación ID", pdfBytes, StringComparison.Ordinal);
            Assert.DoesNotContain("EVA_ID", pdfBytes, StringComparison.Ordinal);
            Assert.DoesNotContain("VER_ID", pdfBytes, StringComparison.Ordinal);
            Assert.True(pdfBytes.IndexOf("701", StringComparison.Ordinal) < pdfBytes.IndexOf("702", StringComparison.Ordinal));
            Assert.EndsWith("%%EOF", pdfBytes, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Theory]
    [InlineData(10)]
    [InlineData(15)]
    [InlineData(25)]
    [InlineData(150)]
    public async Task DynamicForms_ExportEveryDeclaredFieldToPhysicalXlsxAndPdf(int fieldCount)
    {
        EvaluacionConsolidadaItemDto item = CreateItem(800 + fieldCount, 900 + fieldCount, 60, 70, "Formulario dinámico", 3, "V3");
        DynamicEvaluationFieldDto[] fields = Enumerable.Range(1, fieldCount)
            .Select(index => Field($"campo-{index:D3}", $"Campo {index:D3}", "texto", index,
                $"valor-á-{index:D3}", $"valor-á-{index:D3}", "VALUE"))
            .ToArray();
        DynamicEvaluationProjectionDto projection = CreateProjection(item, fields);

        ArchivoReporteDto excel = await _exporter.CrearExcelEvaluacionesConsolidadasAsync(
            [item],
            new Dictionary<long, DynamicEvaluationProjectionDto> { [item.EvaId] = projection },
            CreateEmptyRelatedSnapshots([item]),
            "Familia=60 | Versión=70",
            "Usuario de prueba");
        ArchivoReporteDto pdf = await _exporter.CrearPdfEvaluacionesConsolidadasAsync(
            [item],
            new Dictionary<long, DynamicEvaluationProjectionDto> { [item.EvaId] = projection },
            CreateEmptyRelatedSnapshots([item]),
            "Familia=60 | Versión=70",
            "Usuario de prueba");

        using var stream = new MemoryStream(excel.Contenido);
        using ZipArchive zip = new(stream, ZipArchiveMode.Read);
        XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        XDocument detail = XDocument.Load(zip.GetEntry("xl/worksheets/sheet2.xml")!.Open());
        XElement header = detail.Descendants(ns + "row").Single(row => (string?)row.Attribute("r") == "4");
        Assert.Equal(7 + fieldCount * 3, header.Elements(ns + "c").Count());
        string[] expectedHeaders =
        [
            "Evaluación ID", "Código de riesgo", "Riesgo", "Registrador ID", "Registrador", "Fecha de registro", "Estado",
            .. projection.Secciones.OrderBy(section => section.Orden)
                .SelectMany(section => section.Campos.OrderBy(field => field.Orden).SelectMany(field => new[]
                {
                    $"{section.Titulo} · {field.Etiqueta} — Valor",
                    $"{section.Titulo} · {field.Etiqueta} — Presentación",
                    $"{section.Titulo} · {field.Etiqueta} — Estado"
                }))
        ];
        string[] actualHeaders = header.Elements(ns + "c")
            .Select(cell => (string?)cell.Element(ns + "is")?.Element(ns + "t") ?? string.Empty)
            .ToArray();
        Assert.Equal(expectedHeaders, actualHeaders);
        string detailXml = detail.ToString(SaveOptions.DisableFormatting);
        Assert.Contains("Versión 3", detailXml, StringComparison.Ordinal);
        for (int index = 0; index < fields.Length; index++)
        {
            Assert.Contains($"Campo {index + 1:D3} — Valor", detailXml, StringComparison.Ordinal);
            Assert.Contains($"valor-á-{index + 1:D3}", detailXml, StringComparison.Ordinal);
        }
        Assert.DoesNotContain("<f", detailXml, StringComparison.OrdinalIgnoreCase);

        string pdfText = Encoding.Latin1.GetString(pdf.Contenido);
        Assert.StartsWith("%PDF-1.4", pdfText, StringComparison.Ordinal);
        Assert.Contains($"Campo {fieldCount:D3}", pdfText, StringComparison.Ordinal);
        Assert.Contains($"valor-á-{fieldCount:D3}", pdfText, StringComparison.Ordinal);
        Assert.Contains(item.EvaId.ToString(System.Globalization.CultureInfo.InvariantCulture), pdfText, StringComparison.Ordinal);
        Assert.Contains("/Count ", pdfText, StringComparison.Ordinal);
        if (fieldCount == 150)
            Assert.True(pdfText.Split("Evaluación ID", StringSplitOptions.None).Length - 1 > 1,
                "A multi-page PDF must repeat its table header and evaluation identity column.");
        Assert.EndsWith("%%EOF", pdfText, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(19)]
    [InlineData(83)]
    public async Task RiskMatrixExports_UseOnlyThePersistedDynamicFields(int fieldCount)
    {
        const long evaluationId = 1_980;
        const long riskId = 1_981;
        const long versionId = 1_982;
        var row = new RiesgoReporteFilaDto
        {
            EvaluacionId = evaluationId,
            RiesgoId = riskId,
            VersionFormularioId = versionId,
            CodigoRiesgo = $"RIESGO-{riskId}",
            EstadoEvaluacion = "APROBADA",
            FechaEvaluacion = new DateTime(2026, 12, 24, 12, 0, 0)
        };
        var evaluation = CreateItem(evaluationId, riskId, 1_983, versionId, "Familia dinámica", 7, "V7");
        DynamicEvaluationFieldDto[] fields = Enumerable.Range(1, fieldCount)
            .Select(index => index == 1
                ? Field($"campo-{index:D3}", $"Etiqueta visible {index:D3}", "selector-catalogo", index,
                    "SGRH", "Sub Gerencia de Recursos Humanos", "VALUE") with
                {
                    CatalogoCodigo = "CAT_AREA",
                    CatalogoRevisionId = 7001,
                    CatalogoNombre = "Áreas de prueba"
                }
                : Field($"campo-{index:D3}", $"Etiqueta visible {index:D3}", "texto", index,
                    $"valor dinámico {index:D3}", $"valor dinámico {index:D3}", "VALUE"))
            .ToArray();
        DynamicEvaluationProjectionDto projection = CreateProjection(evaluation, fields);
        var projections = new Dictionary<long, DynamicEvaluationProjectionDto> { [evaluationId] = projection };

        ArchivoReporteDto excel = await _exporter.CrearExcelMatrizDinamicaAsync(
            [row], projections, "Familia=1983 | Versión=1982");
        ArchivoReporteDto pdf = await _exporter.CrearPdfMatrizDinamicaAsync(
            [row], projections, "Familia=1983 | Versión=1982");

        using var workbookStream = new MemoryStream(excel.Contenido);
        using ZipArchive workbook = new(workbookStream, ZipArchiveMode.Read);
        XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        XDocument workbookDocument = XDocument.Load(workbook.GetEntry("xl/workbook.xml")!.Open());
        string[] visibleSheetNames = workbookDocument.Descendants(ns + "sheet")
            .Select(sheet => (string?)sheet.Attribute("name") ?? string.Empty).ToArray();
        Assert.Contains(visibleSheetNames, name => name.StartsWith("Familia dinámica_v7", StringComparison.Ordinal));
        Assert.DoesNotContain(visibleSheetNames, name => System.Text.RegularExpressions.Regex.IsMatch(
            name, @"_[A-F0-9]{8}(?:_\d+)?$", System.Text.RegularExpressions.RegexOptions.IgnoreCase));
        XDocument sheet = XDocument.Load(workbook.GetEntry("xl/worksheets/sheet1.xml")!.Open());
        XElement header = sheet.Descendants(ns + "row").Single(rowElement => (string?)rowElement.Attribute("r") == "4");
        Assert.Equal(5 + fieldCount * 3, header.Elements(ns + "c").Count());
        string[] expectedHeaders =
        [
            "Riesgo ID", "Evaluación ID", "Código de riesgo", "Estado de evaluación", "Fecha de evaluación",
            .. projection.Secciones.OrderBy(section => section.Orden)
                .SelectMany(section => section.Campos.OrderBy(field => field.Orden).SelectMany(field => new[]
                {
                    $"{section.Titulo} · {field.Etiqueta} — Valor",
                    $"{section.Titulo} · {field.Etiqueta} — Presentación",
                    $"{section.Titulo} · {field.Etiqueta} — Estado"
                }))
        ];
        string[] actualHeaders = header.Elements(ns + "c")
            .Select(cell => (string?)cell.Element(ns + "is")?.Element(ns + "t") ?? string.Empty)
            .ToArray();
        Assert.Equal(expectedHeaders, actualHeaders);
        string xlsxText = sheet.ToString(SaveOptions.DisableFormatting);
        for (int index = 0; index < fields.Length; index++)
        {
            Assert.Contains($"Etiqueta visible {index + 1:D3} — Valor", xlsxText, StringComparison.Ordinal);
            if (index == 0)
            {
                Assert.Contains("Sub Gerencia de Recursos Humanos", xlsxText, StringComparison.Ordinal);
                Assert.DoesNotContain("SGRH", xlsxText, StringComparison.Ordinal);
                Assert.Equal("Sub Gerencia de Recursos Humanos",
                    ReadInlineCellText(sheet, "Datos generales · Etiqueta visible 001 — Valor", 5));
                Assert.Equal("RIESGO-1981", ReadInlineCellText(sheet, "Código de riesgo", 5));
            }
            else
            {
                Assert.Contains($"valor dinámico {index + 1:D3}", xlsxText, StringComparison.Ordinal);
            }
        }

        string pdfBytes = Encoding.Latin1.GetString(pdf.Contenido);
        Assert.StartsWith("%PDF-1.4", pdfBytes, StringComparison.Ordinal);
        string pdfText = string.Join(" ", ReadPdfTextItems(pdfBytes));
        Assert.Contains("FAMILIA DINÁMICA", pdfText, StringComparison.Ordinal);
        Assert.Contains($"Etiqueta visible {fieldCount:D3}", pdfText, StringComparison.Ordinal);
        if (fieldCount == 1)
            Assert.Contains("Sub Gerencia de Recursos Humanos", pdfText, StringComparison.Ordinal);
        else
            Assert.Contains($"valor dinámico {fieldCount:D3}", pdfText, StringComparison.Ordinal);
        Assert.EndsWith("%%EOF", pdfBytes, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("#123B63")]
    [InlineData("#0F766E")]
    [InlineData("#B91C1C")]
    [InlineData("#1E293B")]
    [InlineData("#0284C7")]
    public async Task DynamicPdfAndExcelExports_PreserveTheConfiguredInstitutionalTheme(string themeHex)
    {
        InstitutionalReportPalette palette = InstitutionalReportStandard.CreatePalette(themeHex);
        Assert.Equal(themeHex.ToUpperInvariant(), palette.Navy);
        Assert.True(palette.HeaderText is "#FFFFFF" or "#000000");

        InstitutionalBrandingSnapshot branding = InstitutionalBrandingSnapshot.Canonical with { Palette = palette };
        var themedExporter = new MatricesRiesgosReportExportService(new FixedBrandingResolver(branding));
        EvaluacionConsolidadaItemDto item = CreateItem(1_900, 1_901, 1_902, 1_903, "Familia temática", 2, "V2");
        DynamicEvaluationProjectionDto projection = CreateProjection(item,
            [Field("nota", "Nota publicada", "texto", 1, "valor dinámico", "valor dinámico", "VALUE")]);

        ArchivoReporteDto excel = await themedExporter.CrearExcelEvaluacionesConsolidadasAsync(
            [item],
            new Dictionary<long, DynamicEvaluationProjectionDto> { [item.EvaId] = projection },
            CreateEmptyRelatedSnapshots([item]),
            $"Tema={themeHex}",
            "Usuario de prueba");
        ArchivoReporteDto pdf = await themedExporter.CrearPdfEvaluacionesConsolidadasAsync(
            [item],
            new Dictionary<long, DynamicEvaluationProjectionDto> { [item.EvaId] = projection },
            CreateEmptyRelatedSnapshots([item]),
            $"Tema={themeHex}",
            "Usuario de prueba");

        Assert.NotEmpty(excel.Contenido);
        Assert.StartsWith("%PDF-1.4", Encoding.Latin1.GetString(pdf.Contenido), StringComparison.Ordinal);
        Assert.Contains("Nota publicada", Encoding.Latin1.GetString(pdf.Contenido), StringComparison.Ordinal);
        using var stream = new MemoryStream(excel.Contenido);
        using ZipArchive workbook = new(stream, ZipArchiveMode.Read);
        Assert.Contains("xl/styles.xml", workbook.Entries.Select(entry => entry.FullName));
        Assert.Contains("xl/worksheets/sheet2.xml", workbook.Entries.Select(entry => entry.FullName));
    }

    [Fact]
    public async Task DynamicMatrixExport_FailsClosedWhenAProjectionUsesAnotherVersion()
    {
        RiesgoReporteFilaDto row = new()
        {
            EvaluacionId = 1_910,
            RiesgoId = 1_911,
            VersionFormularioId = 1_912,
            CodigoRiesgo = "RIESGO-1911",
            EstadoEvaluacion = "APROBADA"
        };
        EvaluacionConsolidadaItemDto item = CreateItem(
            row.EvaluacionId, row.RiesgoId, 1_913, row.VersionFormularioId + 1, "Familia dinámica", 2, "V2");
        DynamicEvaluationProjectionDto projection = CreateProjection(item,
            [Field("nota", "Nota", "texto", 1, "valor", "valor", "VALUE")]);

        await Assert.ThrowsAsync<ConsolidatedReportExportException>(() => _exporter.CrearExcelMatrizDinamicaAsync(
            [row], new Dictionary<long, DynamicEvaluationProjectionDto> { [row.EvaluacionId] = projection }));
        await Assert.ThrowsAsync<ConsolidatedReportExportException>(() => _exporter.CrearPdfMatrizDinamicaAsync(
            [row], new Dictionary<long, DynamicEvaluationProjectionDto> { [row.EvaluacionId] = projection }));
    }

    [Fact]
    public async Task P13PresentationParity_PhysicalXlsxAndPdfPreserveLabelsDatesWithoutShiftAndPersistedValues()
    {
        const string verJson = """
        {
          "catalogos": [
            {
              "codigo": "CAT_CERT_OPC",
              "nombre": "Opciones de Certificación",
              "elementos": [
                { "codigo": "OPCION_A", "valor": "Opción A", "orden": 1 },
                { "codigo": "OPCION_B", "valor": "Opción B", "orden": 2 }
              ]
            }
          ],
          "secciones": [
            {
              "id": "sec_1",
              "orden": 1,
              "titulo": "Certificación P13",
              "campos": [
                { "id": "f_opt", "clave": "selector_local", "etiqueta": "Selector local", "tipo": "selector-catalogo", "codigoCatalogo": "CAT_CERT_OPC", "orden": 1 },
                { "id": "f_unk", "clave": "selector_desconocido", "etiqueta": "Selector desconocido", "tipo": "selector-catalogo", "codigoCatalogo": "CAT_CERT_OPC", "orden": 2 },
                { "id": "f_date", "clave": "fecha_registro_campo", "etiqueta": "Fecha de captura", "tipo": "fecha", "orden": 3 },
                { "id": "f_date_null", "clave": "fecha_opcional", "etiqueta": "Fecha opcional", "tipo": "fecha", "orden": 4 },
                { "id": "f_zero", "clave": "conteo_cero", "etiqueta": "Conteo cero", "tipo": "numero", "orden": 5 },
                { "id": "f_obs", "clave": "observacion", "etiqueta": "Observación", "tipo": "texto", "orden": 6 }
              ]
            }
          ]
        }
        """;
        const string dataJson = """
        {
          "selector_local": "OPCION_B",
          "selector_desconocido": "COD_FUERA_CATALOGO",
          "fecha_registro_campo": "2026-12-22",
          "fecha_opcional": null,
          "conteo_cero": 0,
          "observacion": "Formulario sin cálculos"
        }
        """;

        EvaluacionConsolidadaItemDto item = CreateItem(116, 416, 49, 173, "CERTIFICACION", 1, "CERT_V1");
        var snapshot = new DynamicEvaluationSnapshot(
            EvaluationId: item.EvaId,
            RiskId: item.EvaRiesgoId,
            RiskCode: item.RiesgoCodigo,
            RiskName: item.RiesgoNombre,
            RiskDescription: "Evaluación sintética sin cálculos",
            FamilyId: item.FamiliaId,
            FamilyCode: item.FamiliaCodigo,
            FamilyName: item.FamiliaNombre,
            FamilyActive: item.FamiliaActiva,
            FamilyArchived: item.FamiliaArchivada,
            VersionId: item.EvaVersionId,
            VersionCode: item.VersionCodigo,
            VersionNumber: item.VersionNumero,
            VersionState: item.VersionEstado,
            VersionHash: DynamicEvaluationProjectionMapper.ComputeCanonicalSha256(verJson),
            VersionCurrent: item.VersionVigente,
            VersionJson: verJson,
            RegistradorId: item.RegistradorId,
            RegistradorNombre: item.RegistradorNombre,
            RegistradorEmail: null,
            Estado: item.Estado,
            FechaRegistro: item.FechaRegistro,
            VersionRow: 1,
            EvaluationDataJson: dataJson,
            EvaluationCalcJson: "{}",
            ControlesCount: 0,
            PlanesCount: 0,
            TieneProyeccionInstitucional: false,
            QueryCount: 3);

        DynamicEvaluationProjectionDto projection = new DynamicEvaluationProjectionMapper().Map(snapshot);
        ArchivoReporteDto excel = await _exporter.CrearExcelEvaluacionesConsolidadasAsync(
            [item],
            new Dictionary<long, DynamicEvaluationProjectionDto> { [item.EvaId] = projection },
            CreateEmptyRelatedSnapshots([item]),
            "Familia=49 | Versión=173",
            "Javier QA");
        ArchivoReporteDto pdf = await _exporter.CrearPdfEvaluacionesConsolidadasAsync(
            [item],
            new Dictionary<long, DynamicEvaluationProjectionDto> { [item.EvaId] = projection },
            CreateEmptyRelatedSnapshots([item]),
            "Familia=49 | Versión=173",
            "Javier QA");

        using (var excelStream = new MemoryStream(excel.Contenido))
        using (ZipArchive zip = new(excelStream, ZipArchiveMode.Read))
        {
            string stylesXml = ReadEntry(zip, "xl/styles.xml");
            Assert.Contains("formatCode=\"dd/mm/yyyy\"", stylesXml, StringComparison.Ordinal);

            string detailSheetXml = ReadEntry(zip, "xl/worksheets/sheet2.xml");
            string expectedOaDate = new DateOnly(2026, 12, 22).ToDateTime(TimeOnly.MinValue).ToOADate()
                .ToString(System.Globalization.CultureInfo.InvariantCulture);

            // Both user-facing columns show the versioned label; technical keys are not exposed as field values.
            Assert.Equal("Opción B",
                ReadInlineCellText(XDocument.Parse(detailSheetXml), "Certificación P13 · Selector local — Valor", 5));
            Assert.Equal("Opción B",
                ReadInlineCellText(XDocument.Parse(detailSheetXml), "Certificación P13 · Selector local — Presentación", 5));
            Assert.DoesNotContain("OPCION_B", detailSheetXml, StringComparison.Ordinal);
            Assert.DoesNotContain("COD_FUERA_CATALOGO", detailSheetXml, StringComparison.Ordinal);
            Assert.Contains("Opción B", detailSheetXml, StringComparison.Ordinal);
            Assert.Contains("Etiqueta no disponible", detailSheetXml, StringComparison.Ordinal);

            // Capture date keeps Excel DateOnly cell type/style (s="14") + dd/MM/yyyy visible text without day shift
            Assert.Contains($"s=\"14\"><v>{expectedOaDate}</v>", detailSheetXml, StringComparison.Ordinal);
            Assert.Contains("22/12/2026", detailSheetXml, StringComparison.Ordinal);
            Assert.DoesNotContain("2026-12-22", detailSheetXml, StringComparison.Ordinal);

            // Numeric zero, null state, no-calc text, and zero 82-field fallback
            Assert.Contains("<v>0</v>", detailSheetXml, StringComparison.Ordinal);
            Assert.Contains("Sin dato registrado", detailSheetXml, StringComparison.Ordinal);
            Assert.Contains("Formulario sin cálculos", detailSheetXml, StringComparison.Ordinal);
            Assert.DoesNotContain("<f", detailSheetXml, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Matriz Consolidada", ReadEntry(zip, "xl/workbook.xml"), StringComparison.Ordinal);
        }

        string pdfRaw = Encoding.Latin1.GetString(pdf.Contenido);
        string pdfText = System.Text.RegularExpressions.Regex.Replace(
            string.Join(" ", ReadPdfTextItems(pdfRaw)), @"\s+", " ");
        Assert.StartsWith("%PDF-1.4", pdfRaw, StringComparison.Ordinal);
        Assert.EndsWith("%%EOF", pdfRaw, StringComparison.Ordinal);
        Assert.Contains("Opción B", pdfText, StringComparison.Ordinal);
        Assert.Contains("22/12/2026", pdfText, StringComparison.Ordinal);
        Assert.DoesNotContain("2026-12-22", pdfRaw, StringComparison.Ordinal);
        Assert.Contains("Etiqueta no disponible", pdfText, StringComparison.Ordinal);
        Assert.Contains("Formulario sin cálculos", pdfText, StringComparison.Ordinal);
        Assert.DoesNotContain("Matriz completa 82 campos", pdfText, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task FifteenFilteredEvaluations_ArePresentInTheExportNotOnlyTheVisiblePage()
    {
        EvaluacionConsolidadaItemDto[] items = Enumerable.Range(1, 15)
            .Select(index => CreateItem(1_000 + index, 2_000 + index, 3_000, 4_000, "Una familia", 2, "V2"))
            .ToArray();
        Dictionary<long, DynamicEvaluationProjectionDto> projections = items.ToDictionary(
            item => item.EvaId,
            item => CreateProjection(item, [Field("comun", "Campo común", "texto", 1, item.EvaId.ToString(), item.EvaId.ToString(), "VALUE")]));

        ArchivoReporteDto excel = await _exporter.CrearExcelEvaluacionesConsolidadasAsync(
            items, projections,
            CreateEmptyRelatedSnapshots(items), "RegistrosPorPagina=10", "Usuario");
        using var stream = new MemoryStream(excel.Contenido);
        using ZipArchive zip = new(stream, ZipArchiveMode.Read);
        XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        XDocument summary = XDocument.Load(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open());
        XDocument detail = XDocument.Load(zip.GetEntry("xl/worksheets/sheet2.xml")!.Open());
        Assert.Equal(15, summary.Descendants(ns + "row").Count(row =>
            int.TryParse((string?)row.Attribute("r"), out int number) && number >= 5));
        Assert.Equal(15, detail.Descendants(ns + "row").Count(row =>
            int.TryParse((string?)row.Attribute("r"), out int number) && number >= 5));
        Assert.Contains("1015", summary.ToString(SaveOptions.DisableFormatting), StringComparison.Ordinal);
    }

    [Fact]
    public async Task MissingHistoricalProjection_FailsClosedWithoutReturningAFile()
    {
        EvaluacionConsolidadaItemDto item = CreateItem(1_200, 1_300, 1_400, 1_500, "Familia", 1, "V1");
        await Assert.ThrowsAsync<ConsolidatedReportExportException>(() =>
            _exporter.CrearExcelEvaluacionesConsolidadasAsync(
                [item], new Dictionary<long, DynamicEvaluationProjectionDto>(),
                CreateEmptyRelatedSnapshots([item]), "Sin filtros", "Usuario"));
    }

    [Fact]
    public async Task LargeFieldText_IsNotTruncatedAndExcelLimitFailsClosed()
    {
        const string ending = "CONTENIDO_COMPLETO_P12";
        string fullValue = new string('a', 32_768) + ending;
        EvaluacionConsolidadaItemDto item = CreateItem(1_300, 1_400, 1_500, 1_600, "Familia extensa", 1, "V1");
        DynamicEvaluationProjectionDto projection = CreateProjection(item,
            [Field("large", "Campo extenso", "texto", 1, fullValue, fullValue, "VALUE")]);
        var projections = new Dictionary<long, DynamicEvaluationProjectionDto> { [item.EvaId] = projection };

        await Assert.ThrowsAsync<ConsolidatedReportExportException>(() =>
            _exporter.CrearExcelEvaluacionesConsolidadasAsync(
                [item], projections,
                CreateEmptyRelatedSnapshots([item]), "Todos", "Usuario"));

        ArchivoReporteDto pdf = await _exporter.CrearPdfEvaluacionesConsolidadasAsync(
            [item], projections,
            CreateEmptyRelatedSnapshots([item]), "Todos", "Usuario");
        string text = Encoding.Latin1.GetString(pdf.Contenido);
        Assert.StartsWith("%PDF-1.4", text, StringComparison.Ordinal);
        string extractedText = string.Concat(ReadPdfTextItems(text));
        Assert.Contains(ending, extractedText, StringComparison.Ordinal);
        Assert.True(text.Split("Evaluación ID", StringSplitOptions.None).Length - 1 > 1,
            "Long PDF values must paginate with a repeated identity header.");
    }

    [Fact]
    public async Task InvalidXmlCharactersInDynamicHeaders_FailClosedWithoutCreatingAnInvalidWorkbook()
    {
        EvaluacionConsolidadaItemDto item = CreateItem(1_400, 1_500, 1_600, 1_700, "Familia", 1, "V1");
        DynamicEvaluationProjectionDto projection = CreateProjection(item,
            [Field("invalid", "Etiqueta\u0001inválida", "texto", 1, "valor", "valor", "VALUE")]);

        await Assert.ThrowsAsync<ConsolidatedReportExportException>(() =>
            _exporter.CrearExcelEvaluacionesConsolidadasAsync(
                [item],
                new Dictionary<long, DynamicEvaluationProjectionDto> { [item.EvaId] = projection },
                CreateEmptyRelatedSnapshots([item]),
                "Todos", "Usuario"));
    }

    [Fact]
    public async Task CancelledExport_DoesNotReturnAnIncompleteArtifact()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            _exporter.CrearPdfEvaluacionesConsolidadasAsync(
                Array.Empty<EvaluacionConsolidadaItemDto>(),
                new Dictionary<long, DynamicEvaluationProjectionDto>(),
                new Dictionary<long, InstitutionalProjectionSnapshot>(),
                "Sin filtros", "Usuario", cancellation.Token));
    }

    private static EvaluacionConsolidadaItemDto CreateItem(
        long evaluationId,
        long riskId,
        long familyId,
        long versionId,
        string familyName,
        int versionNumber,
        string versionCode) => new()
    {
        EvaId = evaluationId,
        EvaRiesgoId = riskId,
        RiesgoCodigo = $"RIESGO-{riskId}",
        RiesgoNombre = $"Riesgo de prueba {riskId}",
        FamiliaId = familyId,
        FamiliaCodigo = $"FAM-{familyId}",
        FamiliaNombre = familyName,
        FamiliaActiva = true,
        FamiliaArchivada = false,
        EvaVersionId = versionId,
        VersionCodigo = versionCode,
        VersionNumero = versionNumber,
        VersionEstado = "PUBLISHED",
        VersionVigente = versionNumber == 2,
        RegistradorId = 20,
        RegistradorNombre = "Registrador de prueba",
        Estado = "APROBADA",
        FechaRegistro = new DateTime(2026, 12, 22, 10, 15, 0)
    };

    private static IReadOnlyDictionary<long, InstitutionalProjectionSnapshot> CreateEmptyRelatedSnapshots(
        IReadOnlyList<EvaluacionConsolidadaItemDto> items) => items.ToDictionary(item => item.EvaId,
        item => new InstitutionalProjectionSnapshot(
            new EvaluacionRiesgoDto { EvaId = item.EvaId, EvaRiesgoId = item.EvaRiesgoId },
            new RiesgoDto { RieId = item.EvaRiesgoId, RieCodigo = item.RiesgoCodigo, RieNombre = item.RiesgoNombre },
            Array.Empty<RiesgoDto>(), Array.Empty<ControlRiesgoDto>(), new MitigacionBloque4Dto(), new MatrizBloque6Dto(), 1));

    private static DynamicEvaluationProjectionDto CreateProjection(
        EvaluacionConsolidadaItemDto item,
        IReadOnlyList<DynamicEvaluationFieldDto> fields)
    {
        DynamicEvaluationSectionDto[] sections = fields.Count == 0
            ? []
            : [new DynamicEvaluationSectionDto("seccion-principal", 1, "Datos generales", null, fields)];
        return new DynamicEvaluationProjectionDto(
            item.EvaId,
            item.EvaRiesgoId,
            item.RiesgoCodigo,
            item.RiesgoNombre,
            null,
            item.FamiliaId,
            item.FamiliaCodigo,
            item.FamiliaNombre,
            item.FamiliaActiva,
            item.FamiliaArchivada,
            item.EvaVersionId,
            item.VersionCodigo,
            item.VersionNumero,
            item.VersionEstado,
            new string('a', 64),
            item.VersionVigente,
            item.RegistradorId,
            item.RegistradorNombre,
            null,
            item.Estado,
            item.FechaRegistro,
            1,
            sections.Length,
            fields.Count,
            fields.Count(field => field.Visible),
            sections,
            new Dictionary<string, object?>(),
            new DynamicEvaluationComplementaryDto(0, 0, false));
    }

    private static DynamicEvaluationFieldDto Field(
        string key,
        string label,
        string type,
        int order,
        object? value,
        string? visibleValue,
        string state,
        bool visible = true) => new(
            key,
            key,
            label,
            null,
            type,
            order,
            false,
            false,
            true,
            visible,
            "ONE",
            "CAPTURED",
            value,
            visibleValue,
            state,
            null,
            null,
            null);

    private static string ReadEntry(ZipArchive archive, string entryName)
    {
        using Stream stream = archive.GetEntry(entryName)!.Open();
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    private static string ReadInlineCellText(XDocument sheet, string header, int dataRow)
    {
        XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        XElement headerCell = sheet.Descendants(ns + "row")
            .Single(row => (string?)row.Attribute("r") == "4")
            .Elements(ns + "c")
            .Single(cell => string.Equals((string?)cell.Element(ns + "is")?.Element(ns + "t"), header, StringComparison.Ordinal));
        string reference = (string?)headerCell.Attribute("r") ?? throw new InvalidDataException("La celda de encabezado no tiene referencia.");
        string column = new(reference.TakeWhile(char.IsLetter).ToArray());
        string dataReference = column + dataRow.ToString(System.Globalization.CultureInfo.InvariantCulture);
        XElement dataCell = sheet.Descendants(ns + "row")
            .Single(row => (string?)row.Attribute("r") == dataRow.ToString(System.Globalization.CultureInfo.InvariantCulture))
            .Elements(ns + "c")
            .Single(cell => string.Equals((string?)cell.Attribute("r"), dataReference, StringComparison.Ordinal));
        return (string?)dataCell.Element(ns + "is")?.Element(ns + "t") ?? string.Empty;
    }

    private static string[] ReadPdfTextItems(string pdfContent) =>
        System.Text.RegularExpressions.Regex.Matches(pdfContent, @"\(((?:\\.|[^\\)])*)\)\s*Tj", System.Text.RegularExpressions.RegexOptions.Singleline)
            .Cast<System.Text.RegularExpressions.Match>()
            .Select(match => System.Text.RegularExpressions.Regex.Replace(match.Groups[1].Value, @"\\([\\()])", "$1"))
            .ToArray();

    private sealed class FixedBrandingResolver(InstitutionalBrandingSnapshot branding) : IInstitutionalBrandingResolver
    {
        public Task<InstitutionalBrandingSnapshot> ResolveAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(branding);
    }
}
