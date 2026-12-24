using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Xml;
using RL.API.Features.MatricesRiesgos.Contracts;
using RL.API.Features.MatricesRiesgos.Domain;
using RL.API.Features.MatricesRiesgos.Persistence;
using RL.API.Infrastructure.Reporting;

namespace RL.API.Features.MatricesRiesgos.Application;

public interface IMatricesRiesgosReportExportService
{
    ArchivoReporteDto CrearExcelMatrizCompleta(
        IReadOnlyList<RiesgoReporteFilaDto> filas,
        IReadOnlyDictionary<long, InstitutionalEvaluationProjectionDto> proyecciones,
        string? filtros = null,
        CancellationToken cancellationToken = default);
    Task<ArchivoReporteDto> CrearExcelMatrizCompletaAsync(
        IReadOnlyList<RiesgoReporteFilaDto> filas,
        IReadOnlyDictionary<long, InstitutionalEvaluationProjectionDto> proyecciones,
        string? filtros = null,
        CancellationToken cancellationToken = default);
    ArchivoReporteDto CrearPdfMatrizCompleta(
        IReadOnlyList<RiesgoReporteFilaDto> filas,
        IReadOnlyDictionary<long, InstitutionalEvaluationProjectionDto> proyecciones,
        string? filtros = null,
        CancellationToken cancellationToken = default);
    Task<ArchivoReporteDto> CrearPdfMatrizCompletaAsync(
        IReadOnlyList<RiesgoReporteFilaDto> filas,
        IReadOnlyDictionary<long, InstitutionalEvaluationProjectionDto> proyecciones,
        string? filtros = null,
        CancellationToken cancellationToken = default);
    Task<ArchivoReporteDto> CrearExcelMatrizDinamicaAsync(
        IReadOnlyList<RiesgoReporteFilaDto> filas,
        IReadOnlyDictionary<long, DynamicEvaluationProjectionDto> proyecciones,
        string? filtros = null,
        CancellationToken cancellationToken = default);
    Task<ArchivoReporteDto> CrearPdfMatrizDinamicaAsync(
        IReadOnlyList<RiesgoReporteFilaDto> filas,
        IReadOnlyDictionary<long, DynamicEvaluationProjectionDto> proyecciones,
        string? filtros = null,
        CancellationToken cancellationToken = default);
    Task<ArchivoReporteDto> CrearExcelEvaluacionesConsolidadasAsync(
        IReadOnlyList<EvaluacionConsolidadaItemDto> evaluaciones,
        IReadOnlyDictionary<long, DynamicEvaluationProjectionDto> proyeccionesDinamicas,
        IReadOnlyDictionary<long, InstitutionalProjectionSnapshot> relaciones,
        string? filtros,
        string? generadoPor,
        CancellationToken cancellationToken = default);
    Task<ArchivoReporteDto> CrearPdfEvaluacionesConsolidadasAsync(
        IReadOnlyList<EvaluacionConsolidadaItemDto> evaluaciones,
        IReadOnlyDictionary<long, DynamicEvaluationProjectionDto> proyeccionesDinamicas,
        IReadOnlyDictionary<long, InstitutionalProjectionSnapshot> relaciones,
        string? filtros,
        string? generadoPor,
        CancellationToken cancellationToken = default);
}

public sealed class ConsolidatedReportExportException : Exception
{
    public ConsolidatedReportExportException(string message) : base(message)
    {
    }

    public ConsolidatedReportExportException(string message, Exception innerException) : base(message, innerException)
    {
    }
}

/// <summary>
/// Adaptador de Matrices al estándar institucional compartido de reportería.
/// El backend genera los bytes; la UI solo descarga el archivo resultante.
/// </summary>
public sealed class MatricesRiesgosReportExportService : IMatricesRiesgosReportExportService
{
    private const int ExcelMaximumRows = 1_048_576;
    private const int ExcelMaximumColumns = 16_384;
    private const int ExcelMaximumCellCharacters = 32_767;
    private readonly IInstitutionalBrandingResolver? _brandingResolver;

    public MatricesRiesgosReportExportService(IInstitutionalBrandingResolver? brandingResolver = null)
    {
        _brandingResolver = brandingResolver;
    }

    public ArchivoReporteDto CrearExcelMatrizCompleta(
        IReadOnlyList<RiesgoReporteFilaDto> filas,
        IReadOnlyDictionary<long, InstitutionalEvaluationProjectionDto> proyecciones,
        string? filtros = null,
        CancellationToken cancellationToken = default)
        => CrearExcelMatrizCompletaCore(filas, proyecciones, filtros, InstitutionalBrandingSnapshot.Canonical);

    public async Task<ArchivoReporteDto> CrearExcelMatrizCompletaAsync(
        IReadOnlyList<RiesgoReporteFilaDto> filas,
        IReadOnlyDictionary<long, InstitutionalEvaluationProjectionDto> proyecciones,
        string? filtros = null,
        CancellationToken cancellationToken = default)
    {
        var branding = _brandingResolver is null
            ? InstitutionalBrandingSnapshot.Canonical
            : await _brandingResolver.ResolveAsync(cancellationToken).ConfigureAwait(false);
        return CrearExcelMatrizCompletaCore(filas, proyecciones, filtros, branding);
    }

    private ArchivoReporteDto CrearExcelMatrizCompletaCore(
        IReadOnlyList<RiesgoReporteFilaDto> filas,
        IReadOnlyDictionary<long, InstitutionalEvaluationProjectionDto> proyecciones,
        string? filtros,
        InstitutionalBrandingSnapshot branding)
    {
        IReadOnlyList<InstitutionalProjectionFieldDefinitionDto> catalog = new InstitutionalProjectionMapper().GetFieldCatalog();
        ValidarProyecciones(filas, proyecciones, catalog);
        var workbook = new InstitutionalXlsxWorkbook(branding);
        var emptyRow = Enumerable.Repeat<object?>(string.Empty, catalog.Count).ToArray();
        emptyRow[0] = "Sin información";
        var rows = filas.Count == 0
            ? new[] { (IReadOnlyList<object?>)emptyRow }
            : filas.Select(row => MapearProyeccionExcel(proyecciones[row.EvaluacionId], catalog)).ToArray();
        workbook.AddSheet(
            "Matriz Consolidada",
            "Matriz Consolidada de Riesgos — Matriz completa 82 campos",
            catalog.Select(field => field.FieldLabel).ToArray(),
            rows,
            InstitutionalReportOrientation.Landscape,
            $"Filtros aplicados: {DescribirFiltros(filtros)}");
        return new ArchivoReporteDto(
            workbook.ToBytes(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"Matriz_Riesgos_Completa_{DateTime.UtcNow:yyyyMMdd_HHmmss}.xlsx");
    }

    public ArchivoReporteDto CrearPdfMatrizCompleta(
        IReadOnlyList<RiesgoReporteFilaDto> filas,
        IReadOnlyDictionary<long, InstitutionalEvaluationProjectionDto> proyecciones,
        string? filtros = null,
        CancellationToken cancellationToken = default)
        => CrearPdfMatrizCompletaCore(filas, proyecciones, filtros, InstitutionalBrandingSnapshot.Canonical);

    public async Task<ArchivoReporteDto> CrearPdfMatrizCompletaAsync(
        IReadOnlyList<RiesgoReporteFilaDto> filas,
        IReadOnlyDictionary<long, InstitutionalEvaluationProjectionDto> proyecciones,
        string? filtros = null,
        CancellationToken cancellationToken = default)
    {
        var branding = _brandingResolver is null
            ? InstitutionalBrandingSnapshot.Canonical
            : await _brandingResolver.ResolveAsync(cancellationToken).ConfigureAwait(false);
        return CrearPdfMatrizCompletaCore(filas, proyecciones, filtros, branding);
    }

    public async Task<ArchivoReporteDto> CrearExcelMatrizDinamicaAsync(
        IReadOnlyList<RiesgoReporteFilaDto> filas,
        IReadOnlyDictionary<long, DynamicEvaluationProjectionDto> proyecciones,
        string? filtros = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filas);
        ArgumentNullException.ThrowIfNull(proyecciones);
        cancellationToken.ThrowIfCancellationRequested();
        InstitutionalBrandingSnapshot branding = _brandingResolver is null
            ? InstitutionalBrandingSnapshot.Canonical
            : await _brandingResolver.ResolveAsync(cancellationToken).ConfigureAwait(false);

        IReadOnlyList<DynamicReportGroup> groups = CrearGruposMatrizDinamica(filas, proyecciones);
        var workbook = new InstitutionalXlsxWorkbook(branding);
        string metadata = $"Filtros aplicados: {DescribirFiltros(filtros)}";
        var usedSheetNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (groups.Count == 0)
        {
            string[] headers = ["RIE_ID", "EVA_ID", "Código de riesgo", "Estado de evaluación", "Fecha de evaluación"];
            IReadOnlyList<object?>[] empty = [["Sin información"]];
            EnsureExcelSheetText("Matriz Consolidada", "Matriz Consolidada de Riesgos", headers, metadata);
            EnsureExcelCellValues("Matriz Consolidada", empty);
            workbook.AddSheet("Matriz Consolidada", "Matriz Consolidada de Riesgos", headers, empty,
                InstitutionalReportOrientation.Landscape, metadata);
        }

        foreach (DynamicReportGroup group in groups)
        {
            cancellationToken.ThrowIfCancellationRequested();
            group.SheetName = CrearNombreHoja(group.Rows[0].Projection.FamilyName,
                group.FamilyId, group.VersionId, usedSheetNames);
            IReadOnlyList<DynamicExportField> fields = ObtenerCamposExportables(group.Rows[0].Projection);
            string[] headers = [
                "RIE_ID", "EVA_ID", "Código de riesgo", "Estado de evaluación", "Fecha de evaluación",
                .. fields.SelectMany(field => new[] { $"{field.Header} — Valor", $"{field.Header} — Presentación", $"{field.Header} — Estado" })
            ];
            List<IReadOnlyList<object?>> rows = new(group.Rows.Count);
            foreach ((RiesgoReporteFilaDto row, DynamicEvaluationProjectionDto projection) in group.Rows)
            {
                cancellationToken.ThrowIfCancellationRequested();
                IReadOnlyList<DynamicExportField> rowFields = ObtenerCamposExportables(projection);
                if (!fields.Select(field => field.Header).SequenceEqual(rowFields.Select(field => field.Header), StringComparer.Ordinal))
                    throw new ConsolidatedReportExportException("La estructura cambió dentro de una misma versión del formulario.");
                List<object?> values = [
                    row.RiesgoId.ToString(CultureInfo.InvariantCulture),
                    row.EvaluacionId.ToString(CultureInfo.InvariantCulture),
                    row.CodigoRiesgo,
                    row.EstadoEvaluacion,
                    row.FechaEvaluacion
                ];
                foreach (DynamicExportField field in rowFields)
                {
                    DynamicFieldValues fieldValues = ObtenerValoresCampo(field.Field);
                    values.Add(fieldValues.TypedValue);
                    values.Add(fieldValues.DisplayValue);
                    values.Add(fieldValues.StateLabel);
                }
                rows.Add(values);
            }
            string title = $"{group.Rows[0].Projection.FamilyName} — {group.Rows[0].Projection.VersionCode} — campos del formulario";
            EnsureExcelLimits(group.SheetName, rows.Count, headers.Length);
            EnsureExcelSheetText(group.SheetName, title, headers, metadata);
            EnsureExcelCellValues(group.SheetName, rows);
            workbook.AddSheet(group.SheetName, title, headers, rows, InstitutionalReportOrientation.Landscape, metadata);
        }

        return new ArchivoReporteDto(workbook.ToBytes(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"Matriz_Riesgos_Dinamica_{DateTime.UtcNow:yyyyMMdd_HHmmss}.xlsx");
    }

    public async Task<ArchivoReporteDto> CrearPdfMatrizDinamicaAsync(
        IReadOnlyList<RiesgoReporteFilaDto> filas,
        IReadOnlyDictionary<long, DynamicEvaluationProjectionDto> proyecciones,
        string? filtros = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filas);
        ArgumentNullException.ThrowIfNull(proyecciones);
        cancellationToken.ThrowIfCancellationRequested();
        InstitutionalBrandingSnapshot branding = _brandingResolver is null
            ? InstitutionalBrandingSnapshot.Canonical
            : await _brandingResolver.ResolveAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<DynamicReportGroup> groups = CrearGruposMatrizDinamica(filas, proyecciones);
        var document = new InstitutionalPdfDocument("Matriz Consolidada de Riesgos", "Matrices de Riesgos",
            InstitutionalReportStandard.ResolveOrientation(4), DateTime.Now, branding);
        document.AddSection("Resumen de consulta");
        document.AddParagraph(DescribirFiltros(filtros));
        document.AddKpis([("Evaluaciones", filas.Count.ToString(CultureInfo.InvariantCulture)),
            ("Familias/versiones", groups.Count.ToString(CultureInfo.InvariantCulture))]);
        if (filas.Count == 0)
        {
            document.AddSection("Sin información");
        }
        foreach (DynamicReportGroup group in groups)
        {
            cancellationToken.ThrowIfCancellationRequested();
            DynamicEvaluationProjectionDto first = group.Rows[0].Projection;
            document.AddSection($"{first.FamilyName} — {first.VersionCode}");
            foreach ((RiesgoReporteFilaDto row, DynamicEvaluationProjectionDto projection) in group.Rows)
            {
                cancellationToken.ThrowIfCancellationRequested();
                document.AddSection($"Evaluación {row.EvaluacionId} — {row.CodigoRiesgo}");
                document.AddKeyValueGrid([
                    ("Riesgo", projection.RiskName),
                    ("Estado", row.EstadoEvaluacion),
                    ("Fecha de evaluación", row.FechaEvaluacion?.ToString(InstitutionalReportStandard.DateTimeFormat, CultureInfo.InvariantCulture) ?? "Sin fecha")
                ], preserveLabelCase: true);
                foreach (DynamicEvaluationSectionDto section in projection.Secciones.OrderBy(item => item.Orden))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    document.AddSection(section.Titulo);
                    List<IReadOnlyList<string>> values = [];
                    foreach (DynamicEvaluationFieldDto field in section.Campos.OrderBy(item => item.Orden))
                    {
                        DynamicFieldValues fieldValues = ObtenerValoresCampo(field);
                        values.Add([field.Etiqueta, fieldValues.DisplayValue ?? string.Empty, fieldValues.StateLabel]);
                    }
                    if (values.Count > 0)
                        document.AddTable(["Campo", "Valor", "Estado"], values, [2.4m, 3.8m, 1.2m], 8.5m);
                }
            }
        }
        cancellationToken.ThrowIfCancellationRequested();
        return new ArchivoReporteDto(document.ToBytes(), "application/pdf",
            $"Matriz_Riesgos_Dinamica_{DateTime.UtcNow:yyyyMMdd_HHmmss}.pdf");
    }

    public async Task<ArchivoReporteDto> CrearExcelEvaluacionesConsolidadasAsync(
        IReadOnlyList<EvaluacionConsolidadaItemDto> evaluaciones,
        IReadOnlyDictionary<long, DynamicEvaluationProjectionDto> proyeccionesDinamicas,
        IReadOnlyDictionary<long, InstitutionalProjectionSnapshot> relaciones,
        string? filtros,
        string? generadoPor,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evaluaciones);
        ArgumentNullException.ThrowIfNull(proyeccionesDinamicas);
        ArgumentNullException.ThrowIfNull(relaciones);
        cancellationToken.ThrowIfCancellationRequested();

        InstitutionalBrandingSnapshot branding = _brandingResolver is null
            ? InstitutionalBrandingSnapshot.Canonical
            : await _brandingResolver.ResolveAsync(cancellationToken).ConfigureAwait(false);
        return CrearExcelEvaluacionesConsolidadasCore(
            evaluaciones, proyeccionesDinamicas, relaciones,
            filtros, generadoPor, branding, cancellationToken);
    }

    public async Task<ArchivoReporteDto> CrearPdfEvaluacionesConsolidadasAsync(
        IReadOnlyList<EvaluacionConsolidadaItemDto> evaluaciones,
        IReadOnlyDictionary<long, DynamicEvaluationProjectionDto> proyeccionesDinamicas,
        IReadOnlyDictionary<long, InstitutionalProjectionSnapshot> relaciones,
        string? filtros,
        string? generadoPor,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evaluaciones);
        ArgumentNullException.ThrowIfNull(proyeccionesDinamicas);
        ArgumentNullException.ThrowIfNull(relaciones);
        cancellationToken.ThrowIfCancellationRequested();

        InstitutionalBrandingSnapshot branding = _brandingResolver is null
            ? InstitutionalBrandingSnapshot.Canonical
            : await _brandingResolver.ResolveAsync(cancellationToken).ConfigureAwait(false);
        return CrearPdfEvaluacionesConsolidadasCore(
            evaluaciones, proyeccionesDinamicas, relaciones,
            filtros, generadoPor, branding, cancellationToken);
    }

    private static ArchivoReporteDto CrearExcelEvaluacionesConsolidadasCore(
        IReadOnlyList<EvaluacionConsolidadaItemDto> evaluaciones,
        IReadOnlyDictionary<long, DynamicEvaluationProjectionDto> proyeccionesDinamicas,
        IReadOnlyDictionary<long, InstitutionalProjectionSnapshot> relaciones,
        string? filtros,
        string? generadoPor,
        InstitutionalBrandingSnapshot branding,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<ExportGroup> groups = CrearGrupos(evaluaciones, proyeccionesDinamicas);
        IReadOnlyList<ExportRelatedValue> relatedValues = CrearRegistrosRelacionados(evaluaciones, relaciones);
        string metadata = CrearMetadata(evaluaciones, proyeccionesDinamicas, filtros, generadoPor,
            relatedValues.DistinctBy(row => (row.EntityType, row.EntityId)).Count());
        var workbook = new InstitutionalXlsxWorkbook(branding);
        var usedSheetNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Resumen",
            "Cálculos"
        };

        foreach (ExportGroup group in groups)
        {
            cancellationToken.ThrowIfCancellationRequested();
            group.SheetName = CrearNombreHoja(group.Rows[0].Projection.FamilyName,
                group.FamilyId, group.VersionId, usedSheetNames);
        }

        Dictionary<long, (string SheetName, int DataRow)> rowLocations = groups
            .SelectMany(group => group.Rows.Select((row, index) =>
                (row.Item.EvaId, Location: (group.SheetName, index + 5))))
            .ToDictionary(entry => entry.EvaId, entry => entry.Location);

        List<object?[]> summaryRows = new(evaluaciones.Count);
        foreach (EvaluacionConsolidadaItemDto item in evaluaciones)
        {
            cancellationToken.ThrowIfCancellationRequested();
            DynamicEvaluationProjectionDto projection = proyeccionesDinamicas[item.EvaId];
            (string sheetName, int dataRow) = rowLocations[item.EvaId];
            summaryRows.Add(
            [
                item.EvaId.ToString(CultureInfo.InvariantCulture),
                item.EvaRiesgoId.ToString(CultureInfo.InvariantCulture),
                item.RiesgoCodigo,
                item.RiesgoNombre,
                item.FamiliaId.ToString(CultureInfo.InvariantCulture),
                item.FamiliaCodigo,
                item.FamiliaNombre,
                item.EvaVersionId.ToString(CultureInfo.InvariantCulture),
                item.VersionEtiqueta,
                projection.VersionState,
                projection.VersionCurrent ? "Vigente" : "Histórica",
                item.RegistradorId.ToString(CultureInfo.InvariantCulture),
                item.RegistradorNombre,
                item.FechaRegistro,
                item.Estado,
                sheetName,
                dataRow
            ]);
        }

        if (summaryRows.Count == 0)
            summaryRows.Add(["Sin información"]);

        EnsureExcelLimits("Resumen", summaryRows.Count, 17);
        EnsureExcelSheetText("Resumen", "Evaluaciones consolidadas — resumen autorizado",
            ["EVA_ID", "RIE_ID", "Código de riesgo", "Riesgo", "FAM_ID", "Código de familia",
                "Familia", "VER_ID", "Versión", "Estado de versión", "Vigencia", "Registrador ID",
                "Registrador", "Fecha de registro", "Estado de evaluación", "Hoja de datos", "Fila de datos"], metadata);
        EnsureExcelCellValues("Resumen", summaryRows);
        workbook.AddSheet(
            "Resumen",
            "Evaluaciones consolidadas — resumen autorizado",
            ["EVA_ID", "RIE_ID", "Código de riesgo", "Riesgo", "FAM_ID", "Código de familia",
                "Familia", "VER_ID", "Versión", "Estado de versión", "Vigencia", "Registrador ID",
                "Registrador", "Fecha de registro", "Estado de evaluación", "Hoja de datos", "Fila de datos"],
            summaryRows,
            metadata: metadata);

        foreach (ExportGroup group in groups)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyList<DynamicExportField> fields = ObtenerCamposExportables(group.Rows[0].Projection);
            string[] headers = [
                "EVA_ID", "Código de riesgo", "Riesgo", "Registrador ID", "Registrador",
                "Fecha de registro", "Estado", .. fields.SelectMany(field => new[]
                {
                    $"{field.Header} — Valor",
                    $"{field.Header} — Presentación",
                    $"{field.Header} — Estado"
                })
            ];
            List<IReadOnlyList<object?>> rowsDynamic = new(group.Rows.Count);
            foreach (ExportRow row in group.Rows)
            {
                cancellationToken.ThrowIfCancellationRequested();
                IReadOnlyList<DynamicExportField> rowFields = ObtenerCamposExportables(row.Projection);
                if (!fields.Select(field => field.Header).SequenceEqual(rowFields.Select(field => field.Header), StringComparer.Ordinal))
                    throw new ConsolidatedReportExportException("La estructura cambió dentro de una misma versión del formulario.");

                List<object?> values =
                [
                    row.Item.EvaId.ToString(CultureInfo.InvariantCulture),
                    row.Item.RiesgoCodigo,
                    row.Item.RiesgoNombre,
                    row.Item.RegistradorId.ToString(CultureInfo.InvariantCulture),
                    row.Item.RegistradorNombre,
                    row.Item.FechaRegistro,
                    row.Item.Estado
                ];
                foreach (DynamicExportField field in rowFields)
                {
                    DynamicFieldValues valuesForField = ObtenerValoresCampo(field.Field);
                    values.Add(valuesForField.TypedValue);
                    values.Add(valuesForField.DisplayValue);
                    values.Add(valuesForField.StateLabel);
                }
                rowsDynamic.Add(values);
            }

            EnsureExcelLimits(group.SheetName, rowsDynamic.Count, headers.Length);
            string dynamicTitle = $"{group.Rows[0].Projection.FamilyName} — {group.Rows[0].Projection.VersionCode} — campos del formulario";
            EnsureExcelSheetText(group.SheetName, dynamicTitle, headers, metadata);
            EnsureExcelCellValues(group.SheetName, rowsDynamic);
            workbook.AddSheet(group.SheetName, dynamicTitle, headers, rowsDynamic,
                InstitutionalReportOrientation.Landscape, metadata);
        }

        int relationSheetIndex = 0;
        foreach (IGrouping<string, ExportRelatedValue> relationGroup in relatedValues.GroupBy(row => row.EntityType, StringComparer.Ordinal))
        {
            cancellationToken.ThrowIfCancellationRequested();
            string relationSheetName = CrearNombreHojaRelacion(relationGroup.Key, ++relationSheetIndex, usedSheetNames);
            List<IReadOnlyList<object?>> relationRows = relationGroup.Select(row => (IReadOnlyList<object?>)[
                row.EvaluationId.ToString(CultureInfo.InvariantCulture),
                row.EntityId.ToString(CultureInfo.InvariantCulture),
                row.ParentEntityId?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                row.Ordinal,
                row.FieldKey,
                row.Value,
                FormatearValorRelacion(row.Value),
                row.State,
                row.Source
            ]).ToList();
            EnsureExcelLimits(relationSheetName, relationRows.Count, 9);
            const string relationTitlePrefix = "Relaciones P10 — ";
            string relationTitle = relationTitlePrefix + relationGroup.Key;
            string[] relationHeaders = ["EVA_ID", "Entidad ID", "Entidad padre ID", "Orden de exportación", "Campo", "Valor tipado",
                "Presentación", "Estado", "Procedencia"];
            EnsureExcelSheetText(relationSheetName, relationTitle, relationHeaders, metadata);
            EnsureExcelCellValues(relationSheetName, relationRows);
            workbook.AddSheet(relationSheetName, relationTitle, relationHeaders,
                relationRows, InstitutionalReportOrientation.Landscape, metadata);
        }

        List<IReadOnlyList<object?>> calculationRows = evaluaciones
            .SelectMany(item => proyeccionesDinamicas[item.EvaId].ResumenCalculosPersistidos
                .OrderBy(entry => entry.Key, StringComparer.Ordinal)
                .Select(entry => (IReadOnlyList<object?>)[
                    item.EvaId.ToString(CultureInfo.InvariantCulture),
                    item.FamiliaId.ToString(CultureInfo.InvariantCulture),
                    item.FamiliaNombre,
                    item.EvaVersionId.ToString(CultureInfo.InvariantCulture),
                    item.VersionEtiqueta,
                    entry.Key,
                    ConvertJsonValue(entry.Value)
                ])).ToList();
        if (calculationRows.Count > 0)
        {
            EnsureExcelLimits("Cálculos", calculationRows.Count, 7);
            EnsureExcelSheetText("Cálculos", "Resultados de cálculo persistidos — sin recálculo",
                ["EVA_ID", "FAM_ID", "Familia", "VER_ID", "Versión", "Resultado", "Valor persistido"], metadata);
            EnsureExcelCellValues("Cálculos", calculationRows);
            workbook.AddSheet("Cálculos", "Resultados de cálculo persistidos — sin recálculo",
                ["EVA_ID", "FAM_ID", "Familia", "VER_ID", "Versión", "Resultado", "Valor persistido"],
                calculationRows, metadata: metadata);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new ArchivoReporteDto(
            workbook.ToBytes(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"Evaluaciones_Consolidadas_{DateTime.UtcNow:yyyyMMdd_HHmmss}.xlsx");
    }

    private static ArchivoReporteDto CrearPdfEvaluacionesConsolidadasCore(
        IReadOnlyList<EvaluacionConsolidadaItemDto> evaluaciones,
        IReadOnlyDictionary<long, DynamicEvaluationProjectionDto> proyeccionesDinamicas,
        IReadOnlyDictionary<long, InstitutionalProjectionSnapshot> relaciones,
        string? filtros,
        string? generadoPor,
        InstitutionalBrandingSnapshot branding,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<ExportGroup> groups = CrearGrupos(evaluaciones, proyeccionesDinamicas);
        IReadOnlyList<ExportRelatedValue> relatedValues = CrearRegistrosRelacionados(evaluaciones, relaciones);
        var document = new InstitutionalPdfDocument(
            "Evaluaciones Consolidadas",
            "Matrices de Riesgos",
            InstitutionalReportStandard.ResolveOrientation(6),
            DateTime.Now,
            branding);
        document.AddSection("Resumen de consulta");
        document.AddParagraph(DescribirFiltros(filtros));
        document.AddKpis(
        [
            ("Evaluaciones", evaluaciones.Count.ToString(CultureInfo.InvariantCulture)),
            ("Riesgos distintos", evaluaciones.Select(item => item.EvaRiesgoId).Distinct().Count().ToString(CultureInfo.InvariantCulture)),
            ("Familias/versiones", groups.Count.ToString(CultureInfo.InvariantCulture)),
            ("Registros relacionados", relatedValues.DistinctBy(row => (row.EntityType, row.EntityId)).Count().ToString(CultureInfo.InvariantCulture))
        ]);
        document.AddKeyValueGrid(
        [
            ("Generado por", TextoVisibleUtf8Normalizer.Normalizar(string.IsNullOrWhiteSpace(generadoPor) ? "Usuario autenticado" : generadoPor.Trim())),
            ("Generado", DateTime.Now.ToString(InstitutionalReportStandard.DateTimeFormat, CultureInfo.InvariantCulture)),
            ("Alcance", "Todos los registros autorizados que coinciden con los filtros aplicados")
        ], preserveLabelCase: true);

        if (evaluaciones.Count == 0)
        {
            document.AddSection("Sin información");
        }

        (long FamilyId, long VersionId)? previousGroup = null;
        foreach (EvaluacionConsolidadaItemDto item in evaluaciones)
        {
            cancellationToken.ThrowIfCancellationRequested();
            DynamicEvaluationProjectionDto projection = proyeccionesDinamicas[item.EvaId];
            var groupKey = (item.FamiliaId, item.EvaVersionId);
            if (previousGroup != groupKey)
            {
                document.AddSection($"{projection.FamilyName} — {projection.VersionCode} (FAM_ID {projection.FamilyId}; VER_ID {projection.VersionId})");
                previousGroup = groupKey;
            }

            document.AddSection($"Evaluación {item.EvaId} — {projection.RiskCode}");
            document.AddKeyValueGrid(
            [
                ("Riesgo", projection.RiskName),
                ("Registrador", item.RegistradorNombre),
                ("Fecha de registro", item.FechaRegistro.ToString(InstitutionalReportStandard.DateTimeFormat, CultureInfo.InvariantCulture)),
                ("Estado", item.Estado),
                ("Estado de versión", projection.VersionState),
                ("Vigencia", projection.VersionCurrent ? "Vigente" : "Histórica"),
                ("Controles relacionados", projection.DatosComplementarios.ControlesCount.ToString(CultureInfo.InvariantCulture)),
                ("Planes relacionados", projection.DatosComplementarios.PlanesCount.ToString(CultureInfo.InvariantCulture))
            ], preserveLabelCase: true);

            foreach (DynamicEvaluationSectionDto section in projection.Secciones.OrderBy(section => section.Orden))
            {
                cancellationToken.ThrowIfCancellationRequested();
                document.AddSection(section.Titulo);
                List<IReadOnlyList<string>> fields = new();
                foreach (DynamicEvaluationFieldDto field in section.Campos.OrderBy(field => field.Orden))
                {
                    DynamicFieldValues values = ObtenerValoresCampo(field);
                    AgregarFilasPdfCampo(fields, item.EvaId, field.Etiqueta,
                        values.DisplayValue ?? string.Empty, values.StateLabel);
                }
                if (fields.Count > 0)
                    document.AddTable(["EVA_ID", "Campo", "Valor", "Estado"], fields, [1.2m, 2.2m, 3.6m, 1.2m], 8.5m);
            }

            if (projection.ResumenCalculosPersistidos.Count > 0)
            {
                document.AddSection("Resultados de cálculo persistidos");
                string[][] results = projection.ResumenCalculosPersistidos
                    .OrderBy(entry => entry.Key, StringComparer.Ordinal)
                    .Select(entry => new[] { entry.Key, FormatearObjetoVisible(entry.Value) }).ToArray();
                document.AddTable(["Resultado", "Valor persistido"], results, [2m, 4m], 8.5m);
            }

            IGrouping<string, ExportRelatedValue>[] relatedGroups = relatedValues
                .Where(row => row.EvaluationId == item.EvaId)
                .GroupBy(row => row.EntityType, StringComparer.Ordinal)
                .ToArray();
            if (relatedGroups.Length > 0)
            {
                document.AddSection("Relaciones vinculadas");
                foreach (IGrouping<string, ExportRelatedValue> relationGroup in relatedGroups)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    document.AddSection(relationGroup.Key);
                    List<IReadOnlyList<string>> rows = new();
                    foreach (ExportRelatedValue row in relationGroup)
                        AgregarFilasPdfRelacion(rows, row);
                    document.AddTable(
                        ["EVA_ID", "Entidad ID", "Entidad padre", "Orden de exportación", "Campo", "Valor", "Estado", "Procedencia"],
                        rows, [1.1m, 1.1m, 1.2m, 0.7m, 1.6m, 2.5m, 1.1m, 1.6m], 7.5m);
                }
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new ArchivoReporteDto(document.ToBytes(), "application/pdf",
            $"Evaluaciones_Consolidadas_{DateTime.UtcNow:yyyyMMdd_HHmmss}.pdf");
    }

    private static IReadOnlyList<ExportGroup> CrearGrupos(
        IReadOnlyList<EvaluacionConsolidadaItemDto> evaluaciones,
        IReadOnlyDictionary<long, DynamicEvaluationProjectionDto> proyeccionesDinamicas)
    {
        long[] ids = evaluaciones.Select(item => item.EvaId).ToArray();
        if (ids.Any(id => id <= 0) || ids.Distinct().Count() != ids.Length)
            throw new ConsolidatedReportExportException("El conjunto de evaluaciones no tiene identidades únicas válidas.");
        if (proyeccionesDinamicas.Count != ids.Length || ids.Any(id => !proyeccionesDinamicas.ContainsKey(id)))
            throw new ConsolidatedReportExportException("La proyección histórica no coincide con el conjunto filtrado.");

        foreach (EvaluacionConsolidadaItemDto item in evaluaciones)
        {
            DynamicEvaluationProjectionDto projection = proyeccionesDinamicas[item.EvaId];
            if (projection.EvaluationId != item.EvaId || projection.RiskId != item.EvaRiesgoId
                || projection.FamilyId != item.FamiliaId || projection.VersionId != item.EvaVersionId
                || projection.RegistradorId != item.RegistradorId
                || !string.Equals(projection.RiskCode, item.RiesgoCodigo, StringComparison.Ordinal)
                || !string.Equals(projection.RiskName, item.RiesgoNombre, StringComparison.Ordinal)
                || !string.Equals(projection.FamilyCode, item.FamiliaCodigo, StringComparison.Ordinal)
                || !string.Equals(projection.FamilyName, item.FamiliaNombre, StringComparison.Ordinal)
                || projection.FamilyActive != item.FamiliaActiva
                || projection.FamilyArchived != item.FamiliaArchivada
                || !string.Equals(projection.VersionCode, item.VersionCodigo, StringComparison.Ordinal)
                || projection.VersionNumber != item.VersionNumero
                || !string.Equals(projection.VersionState, item.VersionEstado, StringComparison.Ordinal)
                || projection.VersionCurrent != item.VersionVigente
                || !string.Equals(projection.RegistradorNombre, item.RegistradorNombre, StringComparison.Ordinal)
                || !string.Equals(projection.RegistradorEmail, item.RegistradorEmail, StringComparison.Ordinal)
                || !string.Equals(projection.Estado, item.Estado, StringComparison.Ordinal)
                || projection.FechaRegistro != item.FechaRegistro)
                throw new ConsolidatedReportExportException("La proyección histórica cambió o no corresponde exactamente al filtro consultado.");
        }

        var groups = new List<ExportGroup>();
        var byKey = new Dictionary<(long FamilyId, long VersionId), ExportGroup>();
        foreach ((EvaluacionConsolidadaItemDto item, int index) in evaluaciones.Select((item, index) => (item, index)))
        {
            DynamicEvaluationProjectionDto projection = proyeccionesDinamicas[item.EvaId];
            var key = (item.FamiliaId, item.EvaVersionId);
            if (!byKey.TryGetValue(key, out ExportGroup? group))
            {
                group = new ExportGroup(item.FamiliaId, item.EvaVersionId);
                byKey.Add(key, group);
                groups.Add(group);
            }
            else if (!string.Equals(group.SchemaSignature, CrearFirmaEsquema(projection), StringComparison.Ordinal))
            {
                throw new ConsolidatedReportExportException("Una misma familia y versión devolvió contratos de formulario incompatibles.");
            }

            if (group.SchemaSignature is null)
                group.SchemaSignature = CrearFirmaEsquema(projection);
            group.Rows.Add(new ExportRow(item, projection, index));
        }

        return groups;
    }

    private static IReadOnlyList<DynamicReportGroup> CrearGruposMatrizDinamica(
        IReadOnlyList<RiesgoReporteFilaDto> filas,
        IReadOnlyDictionary<long, DynamicEvaluationProjectionDto> proyecciones)
    {
        long[] ids = filas.Select(row => row.EvaluacionId).ToArray();
        if (ids.Any(id => id <= 0) || ids.Distinct().Count() != ids.Length
            || proyecciones.Count != ids.Length || ids.Any(id => !proyecciones.ContainsKey(id)))
            throw new ConsolidatedReportExportException("Las proyecciones dinámicas no coinciden exactamente con las evaluaciones filtradas.");

        var groups = new List<DynamicReportGroup>();
        var byVersion = new Dictionary<(long FamilyId, long VersionId), DynamicReportGroup>();
        foreach (RiesgoReporteFilaDto row in filas)
        {
            if (!proyecciones.TryGetValue(row.EvaluacionId, out DynamicEvaluationProjectionDto? projection)
                || projection is null)
                throw new ConsolidatedReportExportException("No se recibió la proyección dinámica de una evaluación seleccionada.");
            if (projection.EvaluationId != row.EvaluacionId || projection.RiskId != row.RiesgoId
                || projection.VersionId != row.VersionFormularioId)
                throw new ConsolidatedReportExportException("La proyección dinámica no corresponde a la evaluación, riesgo y versión consultados.");

            var key = (projection.FamilyId, projection.VersionId);
            if (!byVersion.TryGetValue(key, out DynamicReportGroup? group))
            {
                group = new DynamicReportGroup(projection.FamilyId, projection.VersionId, CrearFirmaEsquema(projection));
                byVersion.Add(key, group);
                groups.Add(group);
            }
            else if (!string.Equals(group.SchemaSignature, CrearFirmaEsquema(projection), StringComparison.Ordinal))
            {
                throw new ConsolidatedReportExportException("Una misma familia y versión devolvió estructuras dinámicas incompatibles.");
            }
            group.Rows.Add((row, projection));
        }
        return groups;
    }

    private static IReadOnlyList<ExportRelatedValue> CrearRegistrosRelacionados(
        IReadOnlyList<EvaluacionConsolidadaItemDto> evaluaciones,
        IReadOnlyDictionary<long, InstitutionalProjectionSnapshot> relaciones)
    {
        long[] expectedIds = evaluaciones.Select(item => item.EvaId).Order().ToArray();
        long[] actualIds = relaciones.Keys.Order().ToArray();
        if (!expectedIds.SequenceEqual(actualIds))
            throw new ConsolidatedReportExportException("Las relaciones no corresponden al conjunto autorizado de evaluaciones.");

        var rows = new List<ExportRelatedValue>();
        foreach (EvaluacionConsolidadaItemDto item in evaluaciones)
        {
            InstitutionalProjectionSnapshot snapshot = relaciones[item.EvaId];
            if (snapshot.Evaluation.EvaId != item.EvaId || snapshot.Evaluation.EvaRiesgoId != item.EvaRiesgoId
                || snapshot.Risk.RieId != item.EvaRiesgoId)
                throw new ConsolidatedReportExportException("Una relación P08/P10 no corresponde a la evaluación y riesgo filtrados.");

            foreach ((ControlRiesgoDto control, int index) in snapshot.Controls.OrderBy(control => control.ConId).Select((control, index) => (control, index)))
            {
                if (control.ConEvaluacionId != item.EvaId)
                    throw new ConsolidatedReportExportException("Un control P10 está asociado a una evaluación diferente.");
                AgregarRelacion(rows, item.EvaId, "CONTROL", control.ConId, null, index + 1, "RL_MR_CONTROLES_RIESGO",
                    ("Tipo", control.ConTipo), ("Descripción", control.ConDescripcion),
                    ("Automatización", control.ConAutomatizacion), ("Estado", control.ConEstado),
                    ("Estado de monitoreo", control.ConEstadoMonitoreo), ("Efectividad de monitoreo", control.ConEfectividadMonitoreo));
            }

            foreach ((PlanMitigacionDto plan, int planIndex) in snapshot.Mitigation.Planes.OrderBy(plan => plan.PlaId).Select((plan, index) => (plan, index)))
            {
                if (plan.PlaEvaluacionId != item.EvaId || plan.Actividades.Any(activity => activity.ActPlanId != plan.PlaId))
                    throw new ConsolidatedReportExportException("Un plan o actividad P10 tiene una relación histórica incompatible.");
                AgregarRelacion(rows, item.EvaId, "PLAN", plan.PlaId, null, planIndex + 1, "RL_MR_PLANES",
                    ("Descripción", plan.PlaDescripcion), ("Avance", plan.PlaAvance), ("Presupuesto", plan.PlaPresupuesto),
                    ("Fecha de inicio", plan.PlaFechaInicio), ("Fecha de fin", plan.PlaFechaFin),
                    ("Estado", plan.PlaEstado), ("Monitoreo y seguimiento", plan.PlaMonitoreoSeguimiento),
                    ("Responsables", plan.PlaResponsables), ("Recursos", plan.PlaRecursos),
                    ("Cantidad de actividades", plan.CantidadActividades));
                foreach ((ActividadPlanDto activity, int activityIndex) in plan.Actividades.OrderBy(activity => activity.ActId).Select((activity, index) => (activity, index)))
                    AgregarRelacion(rows, item.EvaId, "ACTIVIDAD", activity.ActId, plan.PlaId, activityIndex + 1, "RL_MR_ACTIVIDADES",
                        ("Descripción", activity.ActDescripcion), ("Responsable", activity.ActResponsable),
                        ("Avance", activity.ActAvance), ("Fecha de inicio", activity.ActFechaInicio),
                        ("Fecha de fin", activity.ActFechaFin), ("Estado", activity.ActEstado));
            }

            foreach ((AutomonitoreoDto monitoring, int index) in snapshot.Automonitoreos
                .OrderBy(monitoring => monitoring.MonFecha).ThenBy(monitoring => monitoring.MonId)
                .Select((monitoring, index) => (monitoring, index)))
            {
                if (monitoring.MonEvaluacionId != item.EvaId)
                    throw new ConsolidatedReportExportException("Un registro de automonitoreo está asociado a otra evaluación.");
                AgregarRelacion(rows, item.EvaId, "AUTOMONITOREO", monitoring.MonId, null, index + 1, "RL_MR_AUTOMONITOREO",
                    ("Estado de riesgo", monitoring.MonEstadoRiesgo), ("Estado de controles", monitoring.MonEstadoContr),
                    ("Resultado", monitoring.MonResultado), ("Registrador ID", monitoring.MonUsrId),
                    ("Fecha", monitoring.MonFecha), ("Observaciones del área", monitoring.MonObservacionesArea),
                    ("Observaciones UGR", monitoring.MonObservacionesUgr));
            }

            foreach ((SenalAlertaDto alert, int index) in snapshot.Monitoring.SenalesAlerta.OrderBy(alert => alert.AleId).Select((alert, index) => (alert, index)))
            {
                if (alert.AleEvaluacionId != item.EvaId)
                    throw new ConsolidatedReportExportException("Una alerta P10 está asociada a otra evaluación.");
                AgregarRelacion(rows, item.EvaId, "ALERTA", alert.AleId, null, index + 1, "RL_MR_SENALES_ALERTA",
                    ("Código", alert.AleCodigo), ("Indicador", alert.AleIndicador),
                    ("Estado", alert.AleEstado), ("Fecha de disparo", alert.AleFechaDisparo));
            }

            foreach ((ControlMonitoreoMatrizDto control, int index) in snapshot.Monitoring.Controles.OrderBy(control => control.ControlId).Select((control, index) => (control, index)))
            {
                AgregarRelacion(rows, item.EvaId, "CONTROL_MONITOREO", control.ControlId, null, index + 1, "RL_MR_CONTROLES_RIESGO",
                    ("Tipo", control.Tipo), ("Descripción", control.Descripcion),
                    ("Estado de monitoreo", control.EstadoMonitoreo), ("Efectividad", control.EfectividadMonitoreo));
                foreach ((EvidenciaMatrizDto evidence, int evidenceIndex) in control.Evidencias.OrderBy(evidence => evidence.FechaCreacion).ThenBy(evidence => evidence.Id)
                    .Select((evidence, index) => (evidence, index)))
                    AgregarRelacion(rows, item.EvaId, "EVIDENCIA_CONTROL", evidence.Id, control.ControlId, evidenceIndex + 1,
                        "RL_MR_EVIDENCIAS_VINCULOS/RL_MR_EVIDENCIAS",
                        ("Nombre de archivo", evidence.NombreArchivo), ("Fecha de creación", evidence.FechaCreacion));
            }
        }
        return rows;
    }

    private static void AgregarRelacion(
        ICollection<ExportRelatedValue> rows,
        long evaluationId,
        string entityType,
        long entityId,
        long? parentEntityId,
        int ordinal,
        string source,
        params (string FieldKey, object? Value)[] fields)
    {
        foreach ((string fieldKey, object? value) in fields)
        {
            object? safeValue = value is string text ? TextoVisibleUtf8Normalizer.Normalizar(text) : value;
            string state = safeValue is null ? "NULL"
                : safeValue is string empty && empty.Length == 0 ? "EMPTY"
                : "VALUE";
            rows.Add(new ExportRelatedValue(evaluationId, entityType, entityId, parentEntityId,
                ordinal, fieldKey, safeValue, state, source));
        }
    }

    private static string FormatearValorRelacion(object? value)
    {
        if (value is null) return "Nulo";
        if (value is string text && text.Length == 0) return "Vacío";
        if (value is bool boolean) return boolean ? "Sí" : "No";
        return FormatearObjetoVisible(value);
    }

    private static void AgregarFilasPdfRelacion(ICollection<IReadOnlyList<string>> rows, ExportRelatedValue relation)
    {
        string[] fieldParts = DividirTexto(relation.FieldKey, 240);
        string[] valueParts = DividirTexto(FormatearValorRelacion(relation.Value), 240);
        int rowCount = Math.Max(fieldParts.Length, valueParts.Length);
        for (int index = 0; index < rowCount; index++)
        {
            string fieldLabel = index < fieldParts.Length ? fieldParts[index] : string.Empty;
            if (index > 0 && fieldLabel.Length > 0) fieldLabel += " (continuación)";
            rows.Add([
                relation.EvaluationId.ToString(CultureInfo.InvariantCulture),
                relation.EntityId.ToString(CultureInfo.InvariantCulture),
                relation.ParentEntityId?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                relation.Ordinal.ToString(CultureInfo.InvariantCulture),
                fieldLabel,
                index < valueParts.Length ? valueParts[index] : string.Empty,
                index == 0 ? relation.State : "Continuación",
                relation.Source
            ]);
        }
    }

    private static string CrearFirmaEsquema(DynamicEvaluationProjectionDto projection) =>
        JsonSerializer.Serialize(projection.Secciones.OrderBy(section => section.Orden).Select(section => new
        {
            section.SeccionId,
            section.Orden,
            section.Titulo,
            section.Descripcion,
            Campos = section.Campos.OrderBy(field => field.Orden).Select(field => new
            {
                field.CampoId,
                field.Clave,
                field.CampoCanonicoId,
                field.Etiqueta,
                field.Tipo,
                field.Orden,
                field.Requerido,
                field.EsCalculado,
                field.SoloLectura,
                field.Cardinalidad,
                field.Origen,
                field.CatalogoCodigo,
                field.CatalogoRevisionId,
                field.CatalogoNombre
            })
        }));

    private static IReadOnlyList<DynamicExportField> ObtenerCamposExportables(DynamicEvaluationProjectionDto projection)
    {
        var used = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var result = new List<DynamicExportField>();
        foreach (DynamicEvaluationSectionDto section in projection.Secciones.OrderBy(section => section.Orden))
        {
            foreach (DynamicEvaluationFieldDto field in section.Campos.OrderBy(field => field.Orden))
            {
                string label = string.IsNullOrWhiteSpace(section.Titulo)
                    ? field.Etiqueta
                    : $"{section.Titulo} · {field.Etiqueta}";
                string baseLabel = string.IsNullOrWhiteSpace(label) ? "Campo" : label.Trim();
                int occurrence = used.TryGetValue(baseLabel, out int count) ? count + 1 : 1;
                used[baseLabel] = occurrence;
                result.Add(new DynamicExportField(occurrence == 1 ? baseLabel : $"{baseLabel} ({occurrence})", field));
            }
        }
        return result;
    }

    private static DynamicFieldValues ObtenerValoresCampo(DynamicEvaluationFieldDto field)
    {
        string stateLabel = TraducirEstadoCampo(field.Estado);
        if (!field.Visible || string.Equals(field.Estado, "NOT_APPLICABLE", StringComparison.OrdinalIgnoreCase))
            return new DynamicFieldValues("No aplica", "No aplica", stateLabel);

        object? typed = ConvertJsonValue(field.Valor);
        if (typed is string dateText)
        {
            if (EsCampoSoloFecha(field.Tipo)
                && DynamicEvaluationProjectionMapper.TryParseCaptureDateOnly(dateText, out DateOnly parsedDateOnly))
            {
                typed = parsedDateOnly;
            }
            else if (EsCampoFecha(field.Tipo)
                && DateTime.TryParseExact(dateText,
                    ["yyyy-MM-dd", "yyyy-MM-dd'T'HH:mm:ss", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF",
                        "yyyy-MM-dd'T'HH:mm:ssK", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK", "dd/MM/yyyy"],
                    CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime parsedDate))
            {
                typed = parsedDate;
            }
        }

        string? display = field.ValorVisible;
        if (display is null)
        {
            display = field.Estado.ToUpperInvariant() switch
            {
                "NULL" => "Nulo",
                "EMPTY" => "Vacío",
                "NOT_CAPTURED" => "No capturado",
                "PENDING" => "Pendiente",
                "CALCULATION_PENDING" or "OPERATIONAL_PENDING" => "Pendiente",
                "LEGIT_BLANK" or "LEGIT_FORMULA_BLANK" => "Sin dato",
                "ABSENT_CONTROL_PROJECTED" or "NOT_APPLICABLE" => "No aplica",
                _ => typed is null ? "" : FormatearObjetoVisible(typed)
            };
        }
        else if (display.Length == 0 && field.Estado.Equals("EMPTY", StringComparison.OrdinalIgnoreCase))
        {
            display = "Vacío";
        }
        return new DynamicFieldValues(typed, TextoVisibleUtf8Normalizer.Normalizar(display), stateLabel);
    }

    private static object? ConvertJsonValue(object? value)
    {
        if (value is not JsonElement element)
        {
            if (value is System.Collections.IDictionary
                || value is System.Collections.IEnumerable and not string)
                return JsonSerializer.Serialize(value);
            return value;
        }
        return element.ValueKind switch
        {
            JsonValueKind.Null or JsonValueKind.Undefined => null,
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Number when element.TryGetInt64(out long integer) => integer,
            JsonValueKind.Number when element.TryGetDecimal(out decimal number) => number,
            JsonValueKind.Number => element.GetDouble(),
            JsonValueKind.String => element.GetString(),
            _ => element.GetRawText()
        };
    }

    private static string FormatearObjetoVisible(object? value)
    {
        object? converted = ConvertJsonValue(value);
        if (converted is null) return "Nulo";
        if (converted is DateOnly dateOnly)
            return dateOnly.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        if (converted is DateTime dateTime)
            return dateTime.ToString(InstitutionalReportStandard.DateTimeFormat, CultureInfo.InvariantCulture);
        return TextoVisibleUtf8Normalizer.Normalizar(Convert.ToString(converted, CultureInfo.InvariantCulture) ?? string.Empty);
    }

    private static void AgregarFilasPdfCampo(
        ICollection<IReadOnlyList<string>> rows,
        long evaluationId,
        string label,
        string value,
        string state)
    {
        const int safeCellCharacters = 240;
        string[] labelParts = DividirTexto(label, safeCellCharacters);
        string[] valueParts = DividirTexto(value, safeCellCharacters);
        int rowCount = Math.Max(labelParts.Length, valueParts.Length);
        for (int index = 0; index < rowCount; index++)
        {
            string rowLabel = index < labelParts.Length ? labelParts[index] : string.Empty;
            if (index > 0 && !string.IsNullOrWhiteSpace(rowLabel)) rowLabel = $"{rowLabel} (continuación)";
            rows.Add([
                evaluationId.ToString(CultureInfo.InvariantCulture),
                rowLabel,
                index < valueParts.Length ? valueParts[index] : string.Empty,
                index == 0 ? state : "Continuación"
            ]);
        }
    }

    private static string[] DividirTexto(string value, int maximumCharacters)
    {
        if (string.IsNullOrEmpty(value)) return [string.Empty];
        int count = (value.Length + maximumCharacters - 1) / maximumCharacters;
        string[] pieces = new string[count];
        for (int index = 0; index < count; index++)
        {
            int start = index * maximumCharacters;
            pieces[index] = value.Substring(start, Math.Min(maximumCharacters, value.Length - start));
        }
        return pieces;
    }

    private static string TraducirEstadoCampo(string state) => state.Trim().ToUpperInvariant() switch
    {
        "VALUE" => "Con valor",
        "NULL" => "Nulo",
        "EMPTY" => "Vacío",
        "NOT_APPLICABLE" or "ABSENT_CONTROL_PROJECTED" => "No aplica",
        "NOT_CAPTURED" => "No capturado",
        "PENDING" or "CALCULATION_PENDING" or "OPERATIONAL_PENDING" => "Pendiente",
        "LEGIT_BLANK" or "LEGIT_FORMULA_BLANK" => "Sin dato",
        _ => throw new ConsolidatedReportExportException("La proyección contiene un estado de campo no reconocido.")
    };

    private static bool EsCampoSoloFecha(string tipo) => tipo.Trim().ToLowerInvariant() is "fecha" or "date";

    private static bool EsCampoFecha(string tipo) => tipo.Trim().ToLowerInvariant() is "fecha" or "date" or "datetime" or "fecha-hora";

    private static string CrearNombreHoja(string familyName, long familyId, long versionId, ISet<string> usedNames)
    {
        string safeName = new string((familyName ?? "Familia")
            .Where(character => !char.IsControl(character) && character is not ('\\' or '/' or '?' or '*' or '[' or ']' or ':'))
            .ToArray()).Trim().Trim('\'');
        if (string.IsNullOrWhiteSpace(safeName)) safeName = "Familia";
        string identity = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{familyId}:{versionId}")))
            .Substring(0, 8);
        for (int suffixNumber = 0; ; suffixNumber++)
        {
            string suffix = suffixNumber == 0 ? $"_{identity}" : $"_{identity}_{suffixNumber}";
            int prefixLength = Math.Max(1, 31 - suffix.Length - 3);
            string versioned = $"{safeName}_v{versionId}";
            string prefix = versioned.Length > prefixLength ? versioned[..prefixLength] : versioned;
            string candidate = $"{prefix}_{identity}{(suffixNumber == 0 ? string.Empty : $"_{suffixNumber}")}";
            candidate = candidate.Length > 31 ? candidate[..31] : candidate;
            if (usedNames.Add(candidate)) return candidate;
        }
    }

    private static string CrearNombreHojaRelacion(string entityType, int index, ISet<string> usedNames)
    {
        string safeEntityType = new string((entityType ?? string.Empty)
            .Where(character => !char.IsControl(character) && character is not ('\\' or '/' or '?' or '*' or '[' or ']' or ':'))
            .ToArray()).Trim().Trim('\'');
        if (string.IsNullOrWhiteSpace(safeEntityType)) safeEntityType = "Relacion";

        string namePrefix = $"Relaciones_{safeEntityType}";
        for (int collisionNumber = 0; ; collisionNumber++)
        {
            string suffix = collisionNumber == 0
                ? $"_{index:D2}"
                : $"_{index:D2}_{collisionNumber}";
            int prefixLength = Math.Max(1, 31 - suffix.Length);
            string prefix = namePrefix.Length > prefixLength ? namePrefix[..prefixLength] : namePrefix;
            string candidate = $"{prefix}{suffix}";
            if (usedNames.Add(candidate)) return candidate;
        }
    }

    private static void EnsureExcelLimits(string sheetName, int rows, int columns)
    {
        if (rows > ExcelMaximumRows - 4)
            throw new ConsolidatedReportExportException($"La hoja '{sheetName}' supera el límite físico de filas de Excel.");
        if (columns <= 0 || columns > ExcelMaximumColumns)
            throw new ConsolidatedReportExportException($"La hoja '{sheetName}' supera el límite físico de columnas de Excel.");
    }

    private static void EnsureExcelCellValues(string sheetName, IEnumerable<IReadOnlyList<object?>> rows)
    {
        foreach (IReadOnlyList<object?> row in rows)
        {
            foreach (object? value in row)
            {
                if (ConvertJsonValue(value) is string text)
                {
                    if (text.Length > ExcelMaximumCellCharacters)
                        throw new ConsolidatedReportExportException(
                            $"La hoja '{sheetName}' contiene un valor superior al límite físico de texto de Excel. No se truncó información.");
                    try
                    {
                        XmlConvert.VerifyXmlChars(text);
                    }
                    catch (XmlException exception)
                    {
                        throw new ConsolidatedReportExportException(
                            $"La hoja '{sheetName}' contiene caracteres incompatibles con el formato físico de Excel.", exception);
                    }
                }
            }
        }
    }

    private static void EnsureExcelSheetText(
        string sheetName,
        string title,
        IReadOnlyList<string> headers,
        string? metadata)
    {
        EnsureExcelTextValue(sheetName, sheetName, 31);
        EnsureExcelTextValue(sheetName, title, ExcelMaximumCellCharacters);
        if (metadata is not null)
            EnsureExcelTextValue(sheetName, metadata, ExcelMaximumCellCharacters);
        foreach (string header in headers)
            EnsureExcelTextValue(sheetName, header, ExcelMaximumCellCharacters);
    }

    private static void EnsureExcelTextValue(string sheetName, string value, int maximumCharacters)
    {
        if (value.Length > maximumCharacters)
            throw new ConsolidatedReportExportException(
                $"La hoja '{sheetName}' contiene texto superior al límite físico de Excel. No se truncó información.");
        try
        {
            XmlConvert.VerifyXmlChars(value);
        }
        catch (XmlException exception)
        {
            throw new ConsolidatedReportExportException(
                $"La hoja '{sheetName}' contiene caracteres incompatibles con el formato físico de Excel.", exception);
        }
    }

    private static string CrearMetadata(
        IReadOnlyList<EvaluacionConsolidadaItemDto> evaluaciones,
        IReadOnlyDictionary<long, DynamicEvaluationProjectionDto> proyecciones,
        string? filtros,
        string? generadoPor,
        int registrosRelacionados)
    {
        string actor = string.IsNullOrWhiteSpace(generadoPor) ? "Usuario autenticado" : TextoVisibleUtf8Normalizer.Normalizar(generadoPor.Trim());
        string generatedAt = DateTime.Now.ToString(InstitutionalReportStandard.DateTimeFormat, CultureInfo.InvariantCulture);
        return $"Filtros aplicados: {DescribirFiltros(filtros)} | Total de evaluaciones: {evaluaciones.Count} | " +
               $"Riesgos distintos: {evaluaciones.Select(item => item.EvaRiesgoId).Distinct().Count()} | " +
               $"Versiones incluidas: {proyecciones.Values.Select(item => item.VersionId).Distinct().Count()} | " +
               $"Registros relacionados: {registrosRelacionados} | " +
               $"Generado por: {actor} | Generado: {generatedAt}";
    }

    private sealed class ExportGroup(long familyId, long versionId)
    {
        public long FamilyId { get; } = familyId;
        public long VersionId { get; } = versionId;
        public string? SchemaSignature { get; set; }
        public string SheetName { get; set; } = string.Empty;
        public List<ExportRow> Rows { get; } = [];
    }

    private sealed class DynamicReportGroup(long familyId, long versionId, string schemaSignature)
    {
        public long FamilyId { get; } = familyId;
        public long VersionId { get; } = versionId;
        public string SchemaSignature { get; } = schemaSignature;
        public string SheetName { get; set; } = string.Empty;
        public List<(RiesgoReporteFilaDto Row, DynamicEvaluationProjectionDto Projection)> Rows { get; } = [];
    }

    private sealed record ExportRow(
        EvaluacionConsolidadaItemDto Item,
        DynamicEvaluationProjectionDto Projection,
        int SourceIndex);
    private sealed record DynamicExportField(string Header, DynamicEvaluationFieldDto Field);
    private sealed record DynamicFieldValues(object? TypedValue, string? DisplayValue, string StateLabel);
    private sealed record ExportRelatedValue(
        long EvaluationId,
        string EntityType,
        long EntityId,
        long? ParentEntityId,
        int Ordinal,
        string FieldKey,
        object? Value,
        string State,
        string Source);

    private ArchivoReporteDto CrearPdfMatrizCompletaCore(
        IReadOnlyList<RiesgoReporteFilaDto> filas,
        IReadOnlyDictionary<long, InstitutionalEvaluationProjectionDto> proyecciones,
        string? filtros,
        InstitutionalBrandingSnapshot branding)
    {
        IReadOnlyList<InstitutionalProjectionFieldDefinitionDto> catalog = new InstitutionalProjectionMapper().GetFieldCatalog();
        ValidarProyecciones(filas, proyecciones, catalog);
        var orientation = InstitutionalReportStandard.ResolveOrientation(catalog.Count);
        var document = new InstitutionalPdfDocument(
            "Matriz Consolidada de Riesgos — Matriz completa 82 campos",
            "Matrices de Riesgos",
            orientation,
            DateTime.Now,
            branding);
        document.AddSection("Filtros aplicados");
        document.AddParagraph(DescribirFiltros(filtros));
        if (filas.Count == 0)
            document.AddSection("Sin información");
        foreach (RiesgoReporteFilaDto fila in filas)
        {
            InstitutionalEvaluationProjectionDto projection = proyecciones[fila.EvaluacionId];
            document.AddSection($"{projection.RiskCode} — Evaluación {projection.EvaluationId}");
            document.AddKeyValueGrid(projection.Fields.Select(field =>
                (field.FieldLabel, FormatearValorVisible(field.Value, field.State))), preserveLabelCase: true);
        }
        return new ArchivoReporteDto(document.ToBytes(), "application/pdf",
            $"Matriz_Riesgos_Completa_{DateTime.UtcNow:yyyyMMdd_HHmmss}.pdf");
    }

    private static void ValidarProyecciones(
        IReadOnlyList<RiesgoReporteFilaDto> filas,
        IReadOnlyDictionary<long, InstitutionalEvaluationProjectionDto> proyecciones,
        IReadOnlyList<InstitutionalProjectionFieldDefinitionDto> catalog)
    {
        if (catalog.Count != 82 || catalog.Where((field, index) => field.FieldNumber != index + 1).Any())
            throw new InvalidOperationException("El catálogo institucional no contiene exactamente 82 campos ordenados.");
        if (filas.Select(row => row.EvaluacionId).Distinct().Count() != filas.Count)
            throw new InvalidOperationException("La exportación contiene evaluaciones duplicadas.");
        if (filas.Count != proyecciones.Count || filas.Any(row => !proyecciones.ContainsKey(row.EvaluacionId)))
            throw new InvalidOperationException("El conjunto de proyecciones no coincide exactamente con las evaluaciones ya seleccionadas por el consolidado.");

        foreach (RiesgoReporteFilaDto row in filas)
        {
            InstitutionalEvaluationProjectionDto projection = proyecciones[row.EvaluacionId];
            // RiskCode in the consolidated row is a historical projection snapshot, while the
            // canonical 82-field model uses the current risk master code. Risk/evaluation IDs
            // are the stable identity and must match; requiring the display codes to match
            // would reject valid exports after a risk code change.
            if (projection.EvaluationId != row.EvaluacionId || projection.RiskId != row.RiesgoId
                || projection.Fields.Count != catalog.Count)
                throw new InvalidOperationException("La proyección 82 no coincide con el riesgo/evaluación o el conteo canónico.");
            for (int index = 0; index < catalog.Count; index++)
                if (projection.Fields[index].FieldNumber != catalog[index].FieldNumber
                    || !string.Equals(projection.Fields[index].FieldLabel, catalog[index].FieldLabel, StringComparison.Ordinal))
                    throw new InvalidOperationException($"La proyección del riesgo {row.RiesgoId} no respeta el catálogo 82 en la posición {index + 1}.");
        }
    }

    private static IReadOnlyList<object?> MapearProyeccionExcel(
        InstitutionalEvaluationProjectionDto projection,
        IReadOnlyList<InstitutionalProjectionFieldDefinitionDto> catalog)
    {
        if (projection.Fields.Count != catalog.Count) throw new InvalidOperationException("La fila Excel no contiene 82 valores.");
        return projection.Fields.Select(field => ValorExcel(field.Value, field.State)).ToArray();
    }

    private static object ValorExcel(object? value, string state)
    {
        if (value is null) return EstadoSinValor(state);
        if (value is InstitutionalPlanProjectionValueDto[] plans)
            return string.Join(Environment.NewLine, plans.Select(plan => $"{plan.PlanOrdinalIndex}. {FormatearValorVisible(plan.Value, plan.State)}"));
        if (value is string[] strings) return string.Join(Environment.NewLine, strings);
        if (value is System.Text.Json.JsonElement element) return element.ToString();
        return value is string text ? TextoVisibleUtf8Normalizer.Normalizar(text) : value;
    }

    private static string FormatearValorVisible(object? value, string state)
    {
        if (value is null) return EstadoSinValor(state);
        if (value is InstitutionalPlanProjectionValueDto[] plans)
            return string.Join(Environment.NewLine, plans.Select(plan => $"{plan.PlanOrdinalIndex}. {FormatearValorVisible(plan.Value, plan.State)}"));
        if (value is string[] strings) return string.Join(Environment.NewLine, strings);
        if (value is System.Text.Json.JsonElement element) return element.ToString();
        return TextoVisibleUtf8Normalizer.Normalizar(Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty);
    }

    private static string EstadoSinValor(string state) => state switch
    {
        "NOT_APPLICABLE" or "ABSENT_CONTROL_PROJECTED" => "No aplica",
        "LEGIT_BLANK" or "LEGIT_FORMULA_BLANK" or "OPERATIONAL_PENDING" or "CALCULATION_PENDING" => "Sin dato",
        _ => throw new InvalidOperationException($"Estado semántico no reconocido para exportación: {state}.")
    };

    private static string DescribirFiltros(string? filtros) =>
        string.IsNullOrWhiteSpace(filtros) ? "Sin filtros" : filtros.Trim();

}
