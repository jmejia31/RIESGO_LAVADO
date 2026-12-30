using System.Globalization;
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
            string[] headers = ["Riesgo ID", "Evaluación ID", "Código de riesgo", "Estado de evaluación", "Fecha de evaluación"];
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
                group.Rows[0].Projection.VersionNumber, usedSheetNames);
            IReadOnlyList<DynamicExportField> fields = ObtenerCamposExportables(group.Rows[0].Projection);
            string[] headers = [
                "Riesgo ID", "Evaluación ID", "Código de riesgo", "Estado de evaluación", "Fecha de evaluación",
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
                    MatrizRiesgosCatalogoCanonico.ObtenerEtiquetaEstadoEvaluacion(row.EstadoEvaluacion),
                    row.FechaEvaluacion
                ];
                foreach (DynamicExportField field in rowFields)
                {
                    DynamicFieldValues fieldValues = ObtenerValoresCampo(field.Field);
                    values.Add(ObtenerValorExcelVisible(field.Field, fieldValues));
                    values.Add(fieldValues.DisplayValue);
                    values.Add(fieldValues.StateLabel);
                }
                rows.Add(values);
            }
            string title = $"{group.Rows[0].Projection.FamilyName} — Versión {group.Rows[0].Projection.VersionNumber} — campos del formulario";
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
            document.AddSection($"{first.FamilyName} — Versión {first.VersionNumber}");
            foreach ((RiesgoReporteFilaDto row, DynamicEvaluationProjectionDto projection) in group.Rows)
            {
                cancellationToken.ThrowIfCancellationRequested();
                document.AddSection($"Evaluación ID {row.EvaluacionId} — Código de riesgo {row.CodigoRiesgo}");
                document.AddKeyValueGrid([
                    ("Riesgo", projection.RiskName),
                    ("Estado", MatrizRiesgosCatalogoCanonico.ObtenerEtiquetaEstadoEvaluacion(row.EstadoEvaluacion)),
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
                group.Rows[0].Projection.VersionNumber, usedSheetNames);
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
                MatrizRiesgosCatalogoCanonico.ObtenerEtiquetaEstadoVersion(projection.VersionState),
                projection.VersionCurrent ? "Vigente" : "Histórica",
                item.RegistradorId.ToString(CultureInfo.InvariantCulture),
                item.RegistradorNombre,
                item.FechaRegistro,
                MatrizRiesgosCatalogoCanonico.ObtenerEtiquetaEstadoEvaluacion(item.Estado),
                sheetName,
                dataRow
            ]);
        }

        if (summaryRows.Count == 0)
            summaryRows.Add(["Sin información"]);

        EnsureExcelLimits("Resumen", summaryRows.Count, 17);
        EnsureExcelSheetText("Resumen", "Evaluaciones consolidadas — resumen autorizado",
            ["Evaluación ID", "Riesgo ID", "Código de riesgo", "Riesgo", "Familia ID", "Código de familia",
                "Familia", "Versión ID", "Versión", "Estado de versión", "Vigencia", "Registrador ID",
                "Registrador", "Fecha de registro", "Estado de evaluación", "Hoja de datos", "Fila de datos"], metadata);
        EnsureExcelCellValues("Resumen", summaryRows);
        workbook.AddSheet(
            "Resumen",
            "Evaluaciones consolidadas — resumen autorizado",
            ["Evaluación ID", "Riesgo ID", "Código de riesgo", "Riesgo", "Familia ID", "Código de familia",
                "Familia", "Versión ID", "Versión", "Estado de versión", "Vigencia", "Registrador ID",
                "Registrador", "Fecha de registro", "Estado de evaluación", "Hoja de datos", "Fila de datos"],
            summaryRows,
            metadata: metadata);

        foreach (ExportGroup group in groups)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyList<DynamicExportField> fields = ObtenerCamposExportables(group.Rows[0].Projection);
            string[] headers = [
                "Evaluación ID", "Código de riesgo", "Riesgo", "Registrador ID", "Registrador",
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
                    MatrizRiesgosCatalogoCanonico.ObtenerEtiquetaEstadoEvaluacion(row.Item.Estado)
                ];
                foreach (DynamicExportField field in rowFields)
                {
                    DynamicFieldValues valuesForField = ObtenerValoresCampo(field.Field);
                    values.Add(ObtenerValorExcelVisible(field.Field, valuesForField));
                    values.Add(valuesForField.DisplayValue);
                    values.Add(valuesForField.StateLabel);
                }
                rowsDynamic.Add(values);
            }

            EnsureExcelLimits(group.SheetName, rowsDynamic.Count, headers.Length);
            string dynamicTitle = $"{group.Rows[0].Projection.FamilyName} — Versión {group.Rows[0].Projection.VersionNumber} — campos del formulario";
            EnsureExcelSheetText(group.SheetName, dynamicTitle, headers, metadata);
            EnsureExcelCellValues(group.SheetName, rowsDynamic);
            workbook.AddSheet(group.SheetName, dynamicTitle, headers, rowsDynamic,
                InstitutionalReportOrientation.Landscape, metadata);
        }

        foreach (IGrouping<string, ExportRelatedValue> relationGroup in relatedValues.GroupBy(row => row.EntityType, StringComparer.Ordinal))
        {
            cancellationToken.ThrowIfCancellationRequested();
            string relationSheetName = CrearNombreHojaRelacion(relationGroup.Key, usedSheetNames);
            List<IReadOnlyList<object?>> relationRows = relationGroup.Select(row => (IReadOnlyList<object?>)[
                row.EvaluationId.ToString(CultureInfo.InvariantCulture),
                row.EntityId.ToString(CultureInfo.InvariantCulture),
                row.ParentEntityId?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                row.Ordinal,
                row.FieldKey,
                ResolverValorRelacionadoVisible(row),
                FormatearValorRelacion(ResolverValorRelacionadoVisible(row)),
                TraducirEstadoRelacionado(row.State),
                EtiquetaProcedenciaRelacion(row.Source)
            ]).ToList();
            EnsureExcelLimits(relationSheetName, relationRows.Count, 9);
            string relationTitle = "Datos relacionados — " + EtiquetaTipoRelacion(relationGroup.Key);
            string[] relationHeaders = ["Evaluación ID", "Entidad ID", "Entidad padre ID", "Orden", "Campo", "Valor",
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
                    ResolverEtiquetaResultado(proyeccionesDinamicas[item.EvaId], entry.Key),
                    ValorPersistidoExportable(entry.Value)
                ])).ToList();
        if (calculationRows.Count > 0)
        {
            EnsureExcelLimits("Cálculos", calculationRows.Count, 7);
            EnsureExcelSheetText("Cálculos", "Resultados de cálculo persistidos — sin recálculo",
                ["Evaluación ID", "Familia ID", "Familia", "Versión ID", "Versión", "Resultado", "Valor persistido"], metadata);
            EnsureExcelCellValues("Cálculos", calculationRows);
            workbook.AddSheet("Cálculos", "Resultados de cálculo persistidos — sin recálculo",
                ["Evaluación ID", "Familia ID", "Familia", "Versión ID", "Versión", "Resultado", "Valor persistido"],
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
                document.AddSection($"{projection.FamilyName} — Versión {projection.VersionNumber}");
                previousGroup = groupKey;
            }

            document.AddSection($"Evaluación ID {item.EvaId} — Código de riesgo {projection.RiskCode}");
            document.AddKeyValueGrid(
            [
                ("Riesgo", projection.RiskName),
                ("Registrador", item.RegistradorNombre),
                ("Fecha de registro", item.FechaRegistro.ToString(InstitutionalReportStandard.DateTimeFormat, CultureInfo.InvariantCulture)),
                ("Estado", MatrizRiesgosCatalogoCanonico.ObtenerEtiquetaEstadoEvaluacion(item.Estado)),
                ("Estado de versión", MatrizRiesgosCatalogoCanonico.ObtenerEtiquetaEstadoVersion(projection.VersionState)),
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
                    document.AddTable(["Evaluación ID", "Campo", "Valor", "Estado"], fields, [1.2m, 2.2m, 3.6m, 1.2m], 8.5m);
            }

            if (projection.ResumenCalculosPersistidos.Count > 0)
            {
                document.AddSection("Resultados de cálculo persistidos");
                string[][] results = projection.ResumenCalculosPersistidos
                    .OrderBy(entry => entry.Key, StringComparer.Ordinal)
                    .Select(entry => new[] { ResolverEtiquetaResultado(projection, entry.Key), FormatearObjetoVisible(entry.Value) }).ToArray();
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
                    document.AddSection(EtiquetaTipoRelacion(relationGroup.Key));
                    List<IReadOnlyList<string>> rows = new();
                    foreach (ExportRelatedValue row in relationGroup)
                        AgregarFilasPdfRelacion(rows, row);
                    document.AddTable(
                        ["Evaluación ID", "Entidad ID", "Entidad padre ID", "Orden", "Campo", "Valor", "Estado", "Procedencia"],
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

            HashSet<long> controlIds = snapshot.Controls
                .Where(control => control.ConEvaluacionId == item.EvaId)
                .Select(control => control.ConId)
                .ToHashSet();
            foreach (DynamicEvaluationControlDto control in snapshot.ControlProyecciones.OrderBy(control => control.ControlId))
            {
                if (control.EvaluationId != item.EvaId || !controlIds.Contains(control.ControlId))
                    throw new ConsolidatedReportExportException("El historial de efectividad está asociado a otra evaluación.");
                foreach ((DynamicControlEffectivenessHistoryDto history, int index) in control.HistorialEfectividad
                    .OrderByDescending(history => history.Id).Select((history, index) => (history, index)))
                {
                    AgregarRelacion(rows, item.EvaId, "EFECTIVIDAD_CONTROL", history.Id, control.ControlId,
                        index + 1, "RL_MR_EVALUACIONES_CONTROL",
                        ("Efectividad registrada (%)", history.Efectividad), ("Comentario", history.Comentario));
                }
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
                    ("Estado administrativo", monitoring.MonActivo ? "Activo" : "Inactivo"),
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

    private static object? ResolverValorRelacionadoVisible(ExportRelatedValue relation)
    {
        if (relation.Value is double doubleValue && !double.IsFinite(doubleValue)
            || relation.Value is float singleValue && !float.IsFinite(singleValue))
            return "Dato no disponible";
        if (relation.Value is not string value || value.Length == 0) return relation.Value;
        if (NormalizarValorNumericoNoFinito(value) == "Dato no disponible") return "Dato no disponible";

        string? catalogId = (relation.EntityType, relation.FieldKey) switch
        {
            ("CONTROL", "Tipo") or ("CONTROL_MONITOREO", "Tipo") => "CONTROL_TYPE",
            ("CONTROL", "Automatización") => "CONTROL_AUTOMATION",
            ("CONTROL", "Estado de monitoreo") or ("CONTROL_MONITOREO", "Estado de monitoreo") => "MONITORING_CONTROL_STATUS",
            ("AUTOMONITOREO", "Estado de riesgo") => "MONITORING_RISK_STATUS",
            ("AUTOMONITOREO", "Estado de controles") => "MONITORING_CONTROL_STATUS",
            _ => null
        };
        if (catalogId is not null)
        {
            if (catalogId is "MONITORING_RISK_STATUS" or "MONITORING_CONTROL_STATUS")
                return MatricesRiesgosMonitoreoService.ResolverEtiquetaLecturaAutomonitoreo(catalogId, value);
            return MatrizRiesgosCatalogoCanonico.EsValorValido(catalogId, value)
                ? MatrizRiesgosCatalogoCanonico.ObtenerEtiqueta(catalogId, value)
                : "Etiqueta no disponible";
        }

        bool isOperationalState = (relation.EntityType, relation.FieldKey) is
            ("CONTROL", "Estado") or ("PLAN", "Estado") or ("ACTIVIDAD", "Estado") or ("ALERTA", "Estado");
        if (!isOperationalState) return relation.Value;
        return MatrizRiesgosCatalogoCanonico.ObtenerEtiquetaEstadoOperativo(value) ?? "Etiqueta no disponible";
    }

    private static string FormatearValorRelacion(object? value)
    {
        if (value is null) return "Sin dato registrado";
        if (value is string text && text.Length == 0) return "Vacío";
        if (value is bool boolean) return boolean ? "Sí" : "No";
        return FormatearObjetoVisible(value);
    }

    private static string TraducirEstadoRelacionado(string state) => state switch
    {
        "NULL" => "Sin dato registrado",
        "EMPTY" => "Vacío",
        "VALUE" => "Con valor",
        _ => "Estado no disponible"
    };

    private static string EtiquetaTipoRelacion(string entityType) => entityType switch
    {
        "CONTROL" => "Control",
        "EFECTIVIDAD_CONTROL" => "Efectividad de control",
        "PLAN" => "Plan de mitigación",
        "ACTIVIDAD" => "Actividad",
        "AUTOMONITOREO" => "Automonitoreo",
        "ALERTA" => "Señal de alerta",
        "CONTROL_MONITOREO" => "Seguimiento de control",
        "EVIDENCIA_CONTROL" => "Evidencia de control",
        _ => "Relación"
    };

    private static string EtiquetaProcedenciaRelacion(string source) => source switch
    {
        "RL_MR_CONTROLES_RIESGO" => "Control de riesgo",
        "RL_MR_EVALUACIONES_CONTROL" => "Efectividad de control",
        "RL_MR_PLANES" => "Plan de mitigación",
        "RL_MR_ACTIVIDADES" => "Actividad de mitigación",
        "RL_MR_AUTOMONITOREO" => "Automonitoreo",
        "RL_MR_SENALES_ALERTA" => "Señal de alerta",
        "RL_MR_EVIDENCIAS_VINCULOS/RL_MR_EVIDENCIAS" => "Evidencia vinculada",
        _ => "Fuente no disponible"
    };

    private static string ResolverEtiquetaResultado(DynamicEvaluationProjectionDto projection, string stableKey)
    {
        DynamicEvaluationFieldDto? field = projection.Secciones
            .SelectMany(section => section.Campos)
            .FirstOrDefault(candidate =>
                string.Equals(candidate.Clave, stableKey, StringComparison.OrdinalIgnoreCase)
                || string.Equals(candidate.CampoId, stableKey, StringComparison.OrdinalIgnoreCase));
        if (field is not null && EsEtiquetaVisible(field.Etiqueta, stableKey, field.CampoId))
            return TextoVisibleUtf8Normalizer.Normalizar(field.Etiqueta.Trim());

        CampoCanonicoRegistro? canonical = field?.CampoCanonicoId is long id
            && CampoCanonicoRegistry.TryGet(id, out CampoCanonicoRegistro? byId)
                ? byId
                : CampoCanonicoRegistry.Todos.FirstOrDefault(candidate =>
                    string.Equals(candidate.ClaveCanonica, stableKey, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(candidate.ClaveActual, stableKey, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(candidate.ClaveBuilder, stableKey, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(canonical?.Etiqueta)
            && EsEtiquetaVisible(canonical.Etiqueta, stableKey, field?.CampoId))
            return TextoVisibleUtf8Normalizer.Normalizar(canonical.Etiqueta.Trim());

        return "Resultado calculado";
    }

    private static bool EsEtiquetaVisible(string? label, string stableKey, string? fieldId) =>
        !string.IsNullOrWhiteSpace(label)
        && !string.Equals(label.Trim(), stableKey, StringComparison.OrdinalIgnoreCase)
        && (string.IsNullOrWhiteSpace(fieldId)
            || !string.Equals(label.Trim(), fieldId.Trim(), StringComparison.OrdinalIgnoreCase));

    private static void AgregarFilasPdfRelacion(ICollection<IReadOnlyList<string>> rows, ExportRelatedValue relation)
    {
        const int safeCellCharacters = 600;
        string[] fieldParts = DividirTexto(relation.FieldKey, safeCellCharacters);
        string[] valueParts = DividirTexto(FormatearValorRelacion(ResolverValorRelacionadoVisible(relation)), safeCellCharacters);
        int rowCount = Math.Max(fieldParts.Length, valueParts.Length);
        string baseFieldLabel = fieldParts.Length > 0 ? fieldParts[0].Trim() : string.Empty;
        for (int index = 0; index < rowCount; index++)
        {
            string fieldLabel = index < fieldParts.Length ? fieldParts[index] : baseFieldLabel;
            if (index > 0 && !string.IsNullOrWhiteSpace(fieldLabel))
                fieldLabel = $"{fieldLabel} (continuación {index + 1}/{rowCount})";
            rows.Add([
                relation.EvaluationId.ToString(CultureInfo.InvariantCulture),
                relation.EntityId.ToString(CultureInfo.InvariantCulture),
                relation.ParentEntityId?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                relation.Ordinal.ToString(CultureInfo.InvariantCulture),
                fieldLabel,
                index < valueParts.Length ? valueParts[index] : string.Empty,
                index == 0 ? TraducirEstadoRelacionado(relation.State) : "Continuación",
                EtiquetaProcedenciaRelacion(relation.Source)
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

        if (field.Valor is IEnumerable<InstitutionalPlanProjectionValueDto> planValues)
        {
            string formattedPlans = FormatearProyeccionPlanes(planValues, field.CampoCanonicoId);
            return new DynamicFieldValues(formattedPlans, TextoVisibleUtf8Normalizer.Normalizar(formattedPlans), stateLabel);
        }

        if (field.Valor is JsonElement jsonArray && TryFormatearProyeccionPlanesJson(jsonArray, field.CampoCanonicoId, out string formattedJsonPlans))
        {
            return new DynamicFieldValues(formattedJsonPlans, TextoVisibleUtf8Normalizer.Normalizar(formattedJsonPlans), stateLabel);
        }

        object? typed = ConvertJsonValue(field.Valor);
        if (typed is double doubleValue && !double.IsFinite(doubleValue)
            || typed is float singleValue && !float.IsFinite(singleValue))
            return new DynamicFieldValues("Dato no disponible", "Dato no disponible", "Dato no disponible");
        if (typed is string typedText && NormalizarValorNumericoNoFinito(typedText) == "Dato no disponible")
            return new DynamicFieldValues("Dato no disponible", "Dato no disponible", "Dato no disponible");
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

        string? display = NormalizarValorNumericoNoFinito(field.ValorVisible);
        if (display is null)
        {
            display = field.Estado.ToUpperInvariant() switch
            {
                "NULL" => "Sin dato registrado",
                "EMPTY" => "Vacío",
                "NOT_CAPTURED" => "No capturado",
                "PENDING" => "Pendiente",
                "CALCULATION_PENDING" or "OPERATIONAL_PENDING" => "Pendiente",
                "LEGIT_BLANK" when field.CampoCanonicoId == 42 => "Sin actividades registradas",
                "LEGIT_BLANK" or "LEGIT_FORMULA_BLANK" => "Sin dato",
                "ABSENT_CONTROL_PROJECTED" or "NOT_APPLICABLE" => "No aplica",
                _ when field.CatalogoCodigo is not null && typed is string => "Etiqueta no disponible",
                _ => typed is null ? "" : FormatearObjetoVisible(typed)
            };
        }
        else if (display.Length == 0 && field.Estado.Equals("EMPTY", StringComparison.OrdinalIgnoreCase))
        {
            display = "Vacío";
        }
        string normalizedDisplay = NormalizarEstadoMonitoreoVisible(field.CampoCanonicoId, TextoVisibleUtf8Normalizer.Normalizar(display));
        return new DynamicFieldValues(typed, normalizedDisplay, stateLabel);
    }

    private static string NormalizarEstadoMonitoreoVisible(long? campoCanonicoId, string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return value;
        string? catalogId = campoCanonicoId switch
        {
            71 => "MONITORING_RISK_STATUS",
            72 or 75 or 78 => "MONITORING_CONTROL_STATUS",
            _ => null
        };
        if (catalogId is null) return value;

        string[] lines = value.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            System.Text.RegularExpressions.Match numbered = System.Text.RegularExpressions.Regex.Match(
                line, @"^(\s*\d+\.\s+)(.+)$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);
            if (numbered.Success)
            {
                string rawPart = numbered.Groups[2].Value.Trim();
                lines[i] = numbered.Groups[1].Value + MatricesRiesgosMonitoreoService.ResolverEtiquetaLecturaAutomonitoreo(catalogId, rawPart);
            }
            else
            {
                lines[i] = MatricesRiesgosMonitoreoService.ResolverEtiquetaLecturaAutomonitoreo(catalogId, line);
            }
        }
        return string.Join("\n", lines);
    }

    private static object? ObtenerValorExcelVisible(DynamicEvaluationFieldDto field, DynamicFieldValues values)
    {
        if (values.TypedValue is null || !string.Equals(field.Estado, "VALUE", StringComparison.OrdinalIgnoreCase))
            return values.TypedValue;

        string? display = values.DisplayValue;
        if (display is null) return values.TypedValue;

        if (values.TypedValue is string persistedText
            && !string.Equals(persistedText, display, StringComparison.Ordinal))
            return display;

        if (field.CatalogoCodigo is not null
            && !string.Equals(FormatearObjetoVisible(values.TypedValue), display, StringComparison.Ordinal))
            return display;

        return values.TypedValue;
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
        if (converted is null) return "Sin dato registrado";
        if (converted is double doubleValue && !double.IsFinite(doubleValue)
            || converted is float singleValue && !float.IsFinite(singleValue))
            return "Dato no disponible";
        if (converted is DateOnly dateOnly)
            return dateOnly.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        if (converted is DateTime dateTime)
            return dateTime.ToString(InstitutionalReportStandard.DateTimeFormat, CultureInfo.InvariantCulture);
        if (converted is decimal decimalValue)
            return FormatearNumeroNormalizado(decimalValue);
        if (converted is double finiteDouble)
            return FormatearNumeroNormalizado(Convert.ToDecimal(finiteDouble, CultureInfo.InvariantCulture));
        if (converted is float finiteFloat)
            return FormatearNumeroNormalizado(Convert.ToDecimal(finiteFloat, CultureInfo.InvariantCulture));
        return NormalizarValorNumericoNoFinito(Convert.ToString(converted, CultureInfo.InvariantCulture))
            ?? string.Empty;
    }

    private static object? ValorPersistidoExportable(object? value)
    {
        object? converted = ConvertJsonValue(value);
        if (converted is double doubleValue && !double.IsFinite(doubleValue)
            || converted is float singleValue && !float.IsFinite(singleValue)) return "Dato no disponible";
        if (converted is decimal dec) return NormalizarArtefactoDecimal(dec);
        if (converted is double finiteDbl) return NormalizarArtefactoDecimal(Convert.ToDecimal(finiteDbl, CultureInfo.InvariantCulture));
        if (converted is float finiteFlt) return NormalizarArtefactoDecimal(Convert.ToDecimal(finiteFlt, CultureInfo.InvariantCulture));
        return converted is string text && NormalizarValorNumericoNoFinito(text) == "Dato no disponible"
            ? "Dato no disponible"
            : converted;
    }

    private static decimal NormalizarArtefactoDecimal(decimal value)
    {
        if (value == 0m) return 0m;
        decimal rounded = Math.Round(value, 6, MidpointRounding.AwayFromZero);
        return Math.Abs(value - rounded) < 0.0000000001m ? (rounded == 0m ? 0m : rounded) : value;
    }

    private static string FormatearNumeroNormalizado(decimal value)
    {
        decimal normalized = NormalizarArtefactoDecimal(value);
        if (normalized == 0m) return "0";
        decimal rounded = Math.Round(normalized, 6, MidpointRounding.AwayFromZero);
        if (Math.Abs(normalized - rounded) < 0.0000000001m)
        {
            return rounded.ToString("0.######", CultureInfo.InvariantCulture);
        }
        return normalized.ToString("G29", CultureInfo.InvariantCulture);
    }

    private static string FormatearProyeccionPlanes(
        IEnumerable<InstitutionalPlanProjectionValueDto> items,
        long? campoCanonicoId)
    {
        List<string> lines = new();
        foreach (InstitutionalPlanProjectionValueDto item in items)
        {
            string formatted = FormatearValorElementoPlan(item.Value, campoCanonicoId);
            lines.Add($"Plan {item.PlanOrdinalIndex}: {formatted}");
        }
        return lines.Count == 0 ? "Sin dato" : string.Join("\n", lines);
    }

    private static bool TryFormatearProyeccionPlanesJson(
        JsonElement element,
        long? campoCanonicoId,
        out string formatted)
    {
        formatted = string.Empty;
        if (element.ValueKind != JsonValueKind.Array || element.GetArrayLength() == 0)
            return false;

        List<string> lines = new();
        foreach (JsonElement item in element.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object) return false;
            JsonElement ordinalProp = default;
            JsonElement valueProp = default;
            bool hasOrdinal = false;
            bool hasValue = false;
            foreach (JsonProperty prop in item.EnumerateObject())
            {
                if (prop.Name.Equals("planOrdinalIndex", StringComparison.OrdinalIgnoreCase))
                {
                    ordinalProp = prop.Value;
                    hasOrdinal = true;
                }
                else if (prop.Name.Equals("value", StringComparison.OrdinalIgnoreCase))
                {
                    valueProp = prop.Value;
                    hasValue = true;
                }
            }
            if (!hasOrdinal || !hasValue || ordinalProp.ValueKind != JsonValueKind.Number)
                return false;
            int ordinal = ordinalProp.GetInt32();
            object? raw = ConvertJsonValue(valueProp);
            lines.Add($"Plan {ordinal}: {FormatearValorElementoPlan(raw, campoCanonicoId)}");
        }

        formatted = string.Join("\n", lines);
        return true;
    }

    private static string FormatearValorElementoPlan(object? rawValue, long? campoCanonicoId)
    {
        if (rawValue is null) return "Sin dato";
        if (rawValue is DateOnly dateOnly) return dateOnly.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        if (rawValue is DateTime dateTime) return dateTime.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        if (rawValue is decimal dec)
        {
            return campoCanonicoId == 49
                ? dec.ToString("#,##0.00", CultureInfo.InvariantCulture)
                : FormatearNumeroNormalizado(dec);
        }
        if (rawValue is double dbl && double.IsFinite(dbl))
        {
            decimal d = Convert.ToDecimal(dbl, CultureInfo.InvariantCulture);
            return campoCanonicoId == 49
                ? d.ToString("#,##0.00", CultureInfo.InvariantCulture)
                : FormatearNumeroNormalizado(d);
        }
        if (rawValue is int or long)
        {
            decimal d = Convert.ToDecimal(rawValue, CultureInfo.InvariantCulture);
            return campoCanonicoId == 49
                ? d.ToString("#,##0.00", CultureInfo.InvariantCulture)
                : d.ToString("0", CultureInfo.InvariantCulture);
        }
        string text = Convert.ToString(rawValue, CultureInfo.InvariantCulture)?.Trim() ?? string.Empty;
        if (text.Length == 0) return "Sin dato";
        if (DynamicEvaluationProjectionMapper.TryParseCaptureDateOnly(text, out DateOnly parsedDate))
        {
            return parsedDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        }
        if (DateTime.TryParseExact(text,
            ["yyyy-MM-dd'T'HH:mm:ss", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF", "yyyy-MM-dd'T'HH:mm:ssK", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK"],
            CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime parsedIso))
        {
            return parsedIso.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        }
        return TextoVisibleUtf8Normalizer.Normalizar(text);
    }

    private static string? NormalizarValorNumericoNoFinito(string? value)
    {
        if (value is null) return null;
        string trimmed = value.Trim();
        return System.Text.RegularExpressions.Regex.IsMatch(trimmed, @"^[+-]?(?:NaN|Infinity)\s*%?$", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant)
            ? "Dato no disponible"
            : TextoVisibleUtf8Normalizer.Normalizar(value);
    }

    private static void AgregarFilasPdfCampo(
        ICollection<IReadOnlyList<string>> rows,
        long evaluationId,
        string label,
        string value,
        string state)
    {
        const int safeCellCharacters = 600;
        string[] labelParts = DividirTexto(label, safeCellCharacters);
        string[] valueParts = DividirTexto(value, safeCellCharacters);
        int rowCount = Math.Max(labelParts.Length, valueParts.Length);
        string baseLabel = labelParts.Length > 0 ? labelParts[0].Trim() : string.Empty;
        for (int index = 0; index < rowCount; index++)
        {
            string rowLabel = index < labelParts.Length ? labelParts[index] : baseLabel;
            if (index > 0 && !string.IsNullOrWhiteSpace(rowLabel))
                rowLabel = $"{rowLabel} (continuación {index + 1}/{rowCount})";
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
        List<string> pieces = new();
        int start = 0;
        while (start < value.Length)
        {
            int length = Math.Min(maximumCharacters, value.Length - start);
            int end = start + length;
            if (end < value.Length)
            {
                int boundary = end;
                while (boundary > start && !char.IsWhiteSpace(value[boundary - 1])) boundary--;
                if (boundary > start) end = boundary;
            }
            pieces.Add(value[start..end]);
            start = end;
        }
        return pieces.ToArray();
    }

    private static string TraducirEstadoCampo(string state) => state.Trim().ToUpperInvariant() switch
    {
        "VALUE" => "Con valor",
        "NULL" => "Sin dato registrado",
        "EMPTY" => "Vacío",
        "NOT_APPLICABLE" or "ABSENT_CONTROL_PROJECTED" => "No aplica",
        "NOT_CAPTURED" => "No capturado",
        "PENDING" or "CALCULATION_PENDING" or "OPERATIONAL_PENDING" => "Pendiente",
        "LEGIT_BLANK" or "LEGIT_FORMULA_BLANK" => "Sin dato",
        _ => throw new ConsolidatedReportExportException("La proyección contiene un estado de campo no reconocido.")
    };

    private static bool EsCampoSoloFecha(string tipo) => tipo.Trim().ToLowerInvariant() is "fecha" or "date";

    private static bool EsCampoFecha(string tipo) => tipo.Trim().ToLowerInvariant() is "fecha" or "date" or "datetime" or "fecha-hora";

    private static string CrearNombreHoja(string familyName, int versionNumber, ISet<string> usedNames)
    {
        string safeName = new string((familyName ?? "Familia")
            .Where(character => !char.IsControl(character) && character is not ('\\' or '/' or '?' or '*' or '[' or ']' or ':'))
            .ToArray()).Trim().Trim('\'');
        if (string.IsNullOrWhiteSpace(safeName)) safeName = "Familia";
        string baseName = $"{safeName}_v{versionNumber.ToString(CultureInfo.InvariantCulture)}";
        for (int collisionNumber = 1; ; collisionNumber++)
        {
            string suffix = collisionNumber == 1 ? string.Empty : $"_{collisionNumber.ToString(CultureInfo.InvariantCulture)}";
            int prefixLength = Math.Max(1, 31 - suffix.Length);
            string prefix = baseName.Length > prefixLength ? baseName[..prefixLength] : baseName;
            string candidate = prefix + suffix;
            if (usedNames.Add(candidate)) return candidate;
        }
    }

    private static string CrearNombreHojaRelacion(string entityType, ISet<string> usedNames)
    {
        string safeEntityType = new string(EtiquetaTipoRelacion(entityType)
            .Where(character => !char.IsControl(character) && character is not ('\\' or '/' or '?' or '*' or '[' or ']' or ':'))
            .ToArray()).Trim().Trim('\'');
        if (string.IsNullOrWhiteSpace(safeEntityType)) safeEntityType = "Relacion";

        string namePrefix = $"Relaciones {safeEntityType}";
        for (int collisionNumber = 1; ; collisionNumber++)
        {
            string suffix = collisionNumber == 1 ? string.Empty : $" {collisionNumber.ToString(CultureInfo.InvariantCulture)}";
            int prefixLength = Math.Max(1, 31 - suffix.Length);
            string prefix = namePrefix.Length > prefixLength ? namePrefix[..prefixLength] : namePrefix;
            string candidate = prefix + suffix;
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

    private static string DescribirFiltros(string? filtros) =>
        string.IsNullOrWhiteSpace(filtros) ? "Sin filtros" : filtros.Trim();

}
