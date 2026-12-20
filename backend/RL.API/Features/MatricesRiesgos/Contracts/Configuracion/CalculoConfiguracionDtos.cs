using System.ComponentModel.DataAnnotations;

namespace RL.API.Features.MatricesRiesgos.Contracts;

public sealed class FormulaDto
{
    public long Id { get; set; }
    public string Codigo { get; set; } = string.Empty;
    public string Nombre { get; set; } = string.Empty;
    public string? Descripcion { get; set; }
    public string Estado { get; set; } = string.Empty;
    public DateTime FechaCreacion { get; set; }
    public int VersionRow { get; set; }
    public ReferenciaFormulaInstitucionalDto? ReferenciaInstitucional { get; set; }
}

public sealed class ReferenciaFormulaInstitucionalDto
{
    public int Numero { get; set; }
    public string TargetField { get; set; } = string.Empty;
    public string SourceCell { get; set; } = string.Empty;
    public string ExcelColumn { get; set; } = string.Empty;
}

public sealed class FormulaVersionDto
{
    public long Id { get; set; }
    public long FormulaId { get; set; }
    public int Version { get; set; }
    public string Expresion { get; set; } = string.Empty;
    public string TipoResultado { get; set; } = string.Empty;
    public string Estado { get; set; } = string.Empty;
    public string Hash { get; set; } = string.Empty;
    public DateTime? FechaInicio { get; set; }
    public DateTime? FechaFin { get; set; }
    public DateTime FechaCreacion { get; set; }
    public int VersionRow { get; set; }
}

public sealed class FormulaUsageDto
{
    public long Id { get; set; }
    public long VersionFormularioId { get; set; }
    public string CampoClave { get; set; } = string.Empty;
    public long FormulaVersionId { get; set; }
    public int FormulaVersion { get; set; }
    public string FormulaCodigo { get; set; } = string.Empty;
    public string? FormulaNombre { get; set; }
    public string? FormulaNombreFuente { get; set; }
    public string? FormularioCodigo { get; set; }
    public int? FormularioVersion { get; set; }
    public string? FormularioEstado { get; set; }
    public string? FamiliaNombre { get; set; }
    public string? FamiliaNombreFuente { get; set; }
    public string? CampoNombre { get; set; }
}

public sealed class RecursoCalculoUsoDto
{
    public long? PublicacionId { get; init; }
    public string ConsumidorTipo { get; init; } = string.Empty;
    public long ConsumidorVersionId { get; init; }
    public string ConsumidorCodigo { get; init; } = string.Empty;
    public string? ConsumidorNombre { get; init; }
    public string? ConsumidorNombreFuente { get; init; }
    public int ConsumidorVersion { get; init; }
    public string ConsumidorHash { get; init; } = string.Empty;
    public string TipoRelacion { get; init; } = "PIN_DURABLE";
    public long? RecursoVersionId { get; init; }
    public long? VersionFormularioId { get; init; }
    public int? FormularioVersion { get; init; }
    public string? FormularioCodigo { get; init; }
    public string? FormularioEstado { get; init; }
    public string? FamiliaNombre { get; init; }
    public string? FamiliaNombreFuente { get; init; }
    public string? CampoClave { get; init; }
    public string? CampoNombre { get; init; }
    public long? RevisionCatalogoId { get; init; }
    public string? RuntimeHash { get; init; }
}

public sealed class DependenciaPublicadaDetalleDto
{
    public string Tipo { get; init; } = string.Empty;
    public string Codigo { get; init; } = string.Empty;
    public long VersionId { get; init; }
    public int Version { get; init; }
    public string Hash { get; init; } = string.Empty;
    public long? RevisionCatalogoId { get; init; }
    public string? RuntimeHash { get; init; }
    public string? NombreFuncional { get; init; }
    public string? NombreFuente { get; init; }
}

public sealed class PublicacionRecursoDetalleDto
{
    public string Tipo { get; init; } = string.Empty;
    public long VersionId { get; init; }
    public long? PublicacionId { get; init; }
    public string? Codigo { get; init; }
    public int? Version { get; init; }
    public string? Hash { get; init; }
    public string? HashDependencias { get; init; }
    public IReadOnlyList<DependenciaPublicadaDetalleDto> Dependencias { get; init; } = Array.Empty<DependenciaPublicadaDetalleDto>();
}

public sealed class CalculoConfiguracionConflictException(string message) : InvalidOperationException(message);

public sealed class CalculoConfiguracionAuthorizationException(string message) : Exception(message);

public sealed class FormulaBindingDto
{
    public long VersionFormularioId { get; set; }
    public string CampoClave { get; set; } = string.Empty;
    public long FormulaVersionId { get; set; }
    public string FormulaCodigo { get; set; } = string.Empty;
    public int FormulaVersion { get; set; }
    public string Expresion { get; set; } = string.Empty;
    public string TipoResultado { get; set; } = string.Empty;
    public string EstadoVersion { get; set; } = string.Empty;
    public string EstadoFormula { get; set; } = string.Empty;
    public string Hash { get; set; } = string.Empty;
}

public sealed class CalculationConfigurationSnapshotDto
{
    public IReadOnlyList<FuncionDto> Funciones { get; init; } = Array.Empty<FuncionDto>();
    public IReadOnlyList<FuncionVersionDto> VersionesFuncion { get; init; } = Array.Empty<FuncionVersionDto>();
    public IReadOnlyList<FuncionArgumentoDto> ArgumentosFuncion { get; init; } = Array.Empty<FuncionArgumentoDto>();
    public IReadOnlyList<ParametroDto> Parametros { get; init; } = Array.Empty<ParametroDto>();
    public IReadOnlyList<ParametroVersionDto> VersionesParametro { get; init; } = Array.Empty<ParametroVersionDto>();
}

public sealed class CrearFormulaDto
{
    [Required, StringLength(80)] public string Codigo { get; set; } = string.Empty;
    [Required, StringLength(150)] public string Nombre { get; set; } = string.Empty;
    [StringLength(1000)] public string? Descripcion { get; set; }
    [Required] public CrearFormulaVersionDto VersionInicial { get; set; } = new();
}

public sealed class CrearFormulaVersionDto
{
    [Required] public string Expresion { get; set; } = string.Empty;
    [Required, StringLength(20)] public string TipoResultado { get; set; } = "DECIMAL";
}

public sealed class ActualizarFormulaBorradorDto
{
    [Required] public string Expresion { get; set; } = string.Empty;
    [Required, StringLength(20)] public string TipoResultado { get; set; } = "DECIMAL";
    public int VersionRow { get; set; }
}

public sealed class ActualizarFormulaMetadataDto
{
    [Required, StringLength(150)] public string Nombre { get; set; } = string.Empty;
    [StringLength(1000)] public string? Descripcion { get; set; }
    public int VersionRow { get; set; }
}

public sealed class CrearFormulaUsoDto
{
    [Required] public long VersionFormularioId { get; set; }
    [Required, StringLength(150)] public string CampoClave { get; set; } = string.Empty;
    [Required] public long FormulaVersionId { get; set; }
}

public sealed class ReemplazarFormulaUsosDto
{
    public List<CrearFormulaUsoDto> Usos { get; set; } = new();
}

public sealed class RegistrarFormulaManualDto
{
    [Required, StringLength(150)] public string CampoClave { get; set; } = string.Empty;
    [Required] public string Expresion { get; set; } = string.Empty;
    [Required, StringLength(150)] public string Nombre { get; set; } = string.Empty;
    [Required, StringLength(20)] public string TipoResultado { get; set; } = "DECIMAL";
}

public sealed class RegistrarFormulasManualesDto
{
    [Required] public string DefinicionFormularioJson { get; set; } = string.Empty;
    [Required] public List<RegistrarFormulaManualDto> Formulas { get; set; } = new();
}

public sealed class FormulaManualRegistroDto
{
    public string CampoClave { get; set; } = string.Empty;
    public long FormulaId { get; set; }
    public long FormulaVersionId { get; set; }
    public int FormulaVersion { get; set; }
    public string Codigo { get; set; } = string.Empty;
    public string Nombre { get; set; } = string.Empty;
    public string Expresion { get; set; } = string.Empty;
    public string TipoResultado { get; set; } = string.Empty;
    public string Estado { get; set; } = string.Empty;
    public string Hash { get; set; } = string.Empty;
    public bool Reutilizada { get; set; }
    public bool Creada { get; set; }
}

public sealed class CambiarEstadoConfiguracionDto
{
    [Required, StringLength(20)] public string Estado { get; set; } = string.Empty;
    public int VersionRow { get; set; }
}

public sealed class EliminarBorradorConfiguracionDto
{
    [Range(1, int.MaxValue)] public int VersionRow { get; set; }
}

public sealed class PublicarRecursoCalculoDto
{
    [Required, StringLength(64)] public string HashEsperado { get; set; } = string.Empty;
    [Range(1, int.MaxValue)] public int VersionRow { get; set; }
    [Required, StringLength(500), MinLength(10)] public string Motivo { get; set; } = string.Empty;
    public List<DependenciaRecursoCalculoDto> Dependencias { get; set; } = new();
}

public sealed class DependenciaRecursoCalculoDto
{
    [Required, RegularExpression("^(FUNCTION|PARAMETER|CATALOG)$")] public string Tipo { get; set; } = string.Empty;
    [Required, StringLength(80)] public string Codigo { get; set; } = string.Empty;
    [Range(1, long.MaxValue)] public long VersionId { get; set; }
    [Range(1, int.MaxValue)] public int Version { get; set; }
    [Required, RegularExpression("^[0-9A-Fa-f]{64}$")] public string Hash { get; set; } = string.Empty;
    public long? RevisionCatalogoId { get; set; }
    public string? RuntimeHash { get; set; }
}

public sealed class FuncionDto
{
    public long Id { get; set; }
    public string Codigo { get; set; } = string.Empty;
    public string Nombre { get; set; } = string.Empty;
    public string? Descripcion { get; set; }
    public string Categoria { get; set; } = string.Empty;
    public string Estado { get; set; } = string.Empty;
    public int VersionRow { get; set; }
}

public sealed class ActualizarFuncionMetadataDto
{
    [Required, StringLength(150)] public string Nombre { get; set; } = string.Empty;
    [StringLength(1000)] public string? Descripcion { get; set; }
    [Range(1, int.MaxValue)] public int VersionRow { get; set; }
}

public sealed class FuncionVersionDto
{
    public long Id { get; set; }
    public long FuncionId { get; set; }
    public int Version { get; set; }
    public string Tipo { get; set; } = string.Empty;
    public string TipoResultado { get; set; } = string.Empty;
    public string? SignatureJson { get; set; }
    public string? DefinicionDsl { get; set; }
    public string? HandlerKey { get; set; }
    public int MinArity { get; set; }
    public int? MaxArity { get; set; }
    public string Estado { get; set; } = string.Empty;
    public string Hash { get; set; } = string.Empty;
    public int VersionRow { get; set; }
}

public sealed class FuncionArgumentoDto
{
    public long Id { get; set; }
    public long FuncionVersionId { get; set; }
    public int Posicion { get; set; }
    public string Codigo { get; set; } = string.Empty;
    public string Nombre { get; set; } = string.Empty;
    public string Tipo { get; set; } = string.Empty;
    public bool Requerido { get; set; }
    public bool Variadic { get; set; }
    public string? ValorDefaultJson { get; set; }
    public string? Descripcion { get; set; }
}

public sealed class CrearFuncionDto
{
    [Required, StringLength(80)] public string Codigo { get; set; } = string.Empty;
    [Required, StringLength(150)] public string Nombre { get; set; } = string.Empty;
    [StringLength(1000)] public string? Descripcion { get; set; }
    [StringLength(50)] public string Categoria { get; set; } = "CALCULO";
    [Required] public CrearFuncionVersionDto VersionInicial { get; set; } = new();
}

public class CrearFuncionVersionDto
{
    [Required, StringLength(12)] public string Tipo { get; set; } = "NATIVE";
    [Required, StringLength(20)] public string TipoResultado { get; set; } = "DECIMAL";
    public string? SignatureJson { get; set; }
    public string? DefinicionDsl { get; set; }
    public string? HandlerKey { get; set; }
    [Range(0, 999)] public int MinArity { get; set; }
    [Range(0, 999)] public int? MaxArity { get; set; }
    public List<FuncionArgumentoGuardarDto> Argumentos { get; set; } = new();
}

public sealed class ActualizarFuncionBorradorDto : CrearFuncionVersionDto
{
    public int VersionRow { get; set; }
}

public sealed class FuncionArgumentoGuardarDto
{
    [Range(1, 999)] public int Posicion { get; set; }
    [Required, StringLength(80)] public string Codigo { get; set; } = string.Empty;
    [Required, StringLength(150)] public string Nombre { get; set; } = string.Empty;
    [Required, StringLength(20)] public string Tipo { get; set; } = "DECIMAL";
    public bool Requerido { get; set; } = true;
    public bool Variadic { get; set; }
    public string? ValorDefaultJson { get; set; }
    [StringLength(500)] public string? Descripcion { get; set; }
}

public sealed class CrearParametroDto
{
    [Required, StringLength(80)] public string Codigo { get; set; } = string.Empty;
    [Required, StringLength(150)] public string Nombre { get; set; } = string.Empty;
    [StringLength(1000)] public string? Descripcion { get; set; }
    [Required] public CrearParametroVersionDto VersionInicial { get; set; } = new();
}

public sealed class ParametroDto
{
    public long Id { get; set; }
    public string Codigo { get; set; } = string.Empty;
    public string Nombre { get; set; } = string.Empty;
    public string? Descripcion { get; set; }
    public string Tipo { get; set; } = string.Empty;
    public string Estado { get; set; } = string.Empty;
    public int VersionRow { get; set; }
}

public sealed class ActualizarParametroMetadataDto
{
    [Required, StringLength(150)] public string Nombre { get; set; } = string.Empty;
    [StringLength(1000)] public string? Descripcion { get; set; }
    [Range(1, int.MaxValue)] public int VersionRow { get; set; }
}

public sealed class ParametroVersionDto
{
    public long Id { get; set; }
    public long ParametroId { get; set; }
    public int Version { get; set; }
    public string Tipo { get; set; } = string.Empty;
    public int? ValorEntero { get; set; }
    public decimal? ValorDecimal { get; set; }
    public bool? ValorBooleano { get; set; }
    public string? ValorTexto { get; set; }
    public DateTime? ValorFecha { get; set; }
    public string Estado { get; set; } = string.Empty;
    public string Hash { get; set; } = string.Empty;
    public int VersionRow { get; set; }
}

public class CrearParametroVersionDto
{
    [Required, StringLength(20)] public string Tipo { get; set; } = "DECIMAL";
    public int? ValorEntero { get; set; }
    public decimal? ValorDecimal { get; set; }
    public bool? ValorBooleano { get; set; }
    [StringLength(2000)] public string? ValorTexto { get; set; }
    public DateTime? ValorFecha { get; set; }
}

public sealed class ActualizarParametroBorradorDto : CrearParametroVersionDto
{
    public int VersionRow { get; set; }
}
