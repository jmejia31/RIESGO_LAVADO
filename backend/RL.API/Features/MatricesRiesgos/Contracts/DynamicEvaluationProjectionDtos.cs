namespace RL.API.Features.MatricesRiesgos.Contracts;

public sealed record DynamicEvaluationFieldDto(
    string CampoId,
    string Clave,
    string Etiqueta,
    long? CampoCanonicoId,
    string Tipo,
    int Orden,
    bool Requerido,
    bool EsCalculado,
    bool SoloLectura,
    bool Visible,
    string Cardinalidad,
    string Origen,
    object? Valor,
    string? ValorVisible,
    string Estado,
    string? CatalogoCodigo,
    long? CatalogoRevisionId,
    string? CatalogoNombre)
{
    public int AnchoColumnas { get; init; } = 1;
}

public sealed record DynamicEvaluationSectionDto(
    string SeccionId,
    int Orden,
    string Titulo,
    string? Descripcion,
    IReadOnlyList<DynamicEvaluationFieldDto> Campos)
{
    public int ColumnasPorFila { get; init; } = 2;
}

public sealed record DynamicEvaluationComplementaryDto(
    int ControlesCount,
    int PlanesCount,
    bool TieneProyeccionInstitucional);

public sealed record DynamicControlEffectivenessHistoryDto(
    long Id,
    decimal Efectividad,
    string? Comentario);

public sealed record DynamicEvaluationControlDto(
    long EvaluationId,
    long ControlId,
    string Tipo,
    string Descripcion,
    string Automatizacion,
    string Estado,
    string? EstadoMonitoreo,
    decimal? EfectividadMonitoreo,
    IReadOnlyList<DynamicControlEffectivenessHistoryDto> HistorialEfectividad);

public sealed record DynamicEvaluationProjectionDto(
    long EvaluationId,
    long RiskId,
    string RiskCode,
    string RiskName,
    string? RiskDescription,
    long FamilyId,
    string FamilyCode,
    string FamilyName,
    bool FamilyActive,
    bool FamilyArchived,
    long VersionId,
    string VersionCode,
    int VersionNumber,
    string VersionState,
    string VersionHash,
    bool VersionCurrent,
    long RegistradorId,
    string RegistradorNombre,
    string? RegistradorEmail,
    string Estado,
    DateTime FechaRegistro,
    int VersionRow,
    int TotalSecciones,
    int TotalCampos,
    int TotalCamposVisibles,
    IReadOnlyList<DynamicEvaluationSectionDto> Secciones,
    IReadOnlyDictionary<string, object?> ResumenCalculosPersistidos,
    DynamicEvaluationComplementaryDto DatosComplementarios)
{
    public IReadOnlyList<DynamicEvaluationControlDto> Controles { get; init; } = Array.Empty<DynamicEvaluationControlDto>();
}
