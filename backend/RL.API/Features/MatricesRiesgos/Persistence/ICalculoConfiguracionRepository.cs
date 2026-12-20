using RL.API.Features.MatricesRiesgos.Contracts;
using RL.API.Features.MatricesRiesgos.Domain;

namespace RL.API.Features.MatricesRiesgos.Persistence;

public interface ICalculoConfiguracionRepository
{
    Task<IReadOnlyList<FormulaDto>> ListarFormulasAsync(bool incluirInactivas);
    Task<FormulaDto?> ObtenerFormulaAsync(long id);
    Task<long> CrearFormulaAsync(CrearFormulaDto dto, long usuarioId, string? ip);
    Task<long> CrearFormulaVersionAsync(long formulaId, CrearFormulaVersionDto dto, long usuarioId, string? ip);
    Task<bool> ActualizarFormulaBorradorAsync(long versionId, ActualizarFormulaBorradorDto dto, long usuarioId, string? ip);
    Task<bool> ActualizarFormulaMetadataAsync(long formulaId, ActualizarFormulaMetadataDto dto, long usuarioId, string? ip);
    Task<bool> CrearFormulaUsoAsync(CrearFormulaUsoDto dto, long usuarioId, string? ip);
    Task<bool> ReemplazarFormulaUsosAsync(long versionFormularioId, IReadOnlyList<CrearFormulaUsoDto> usos, long usuarioId, string? ip);
    Task<IReadOnlyList<FormulaManualRegistroDto>> RegistrarFormulasManualesAsync(IReadOnlyList<RegistrarFormulaManualDto> formulas, long usuarioId, string? ip);
    Task<IReadOnlyList<FormulaVersionDto>> ListarFormulaVersionesAsync(long formulaId);
    Task<bool> CambiarEstadoFormulaVersionAsync(long versionId, CambiarEstadoConfiguracionDto dto, long usuarioId, string? ip);
    Task<bool> DescartarFormulaVersionAsync(long versionId, CambiarEstadoConfiguracionDto dto, long usuarioId, string? ip);
    Task<bool> EliminarFormulaVersionAsync(long versionId, EliminarBorradorConfiguracionDto dto, long usuarioId, string? ip);
    Task<IReadOnlyList<FormulaUsageDto>> ListarFormulaUsagesAsync(long formulaId);
    Task<IReadOnlyList<RecursoCalculoUsoDto>> ListarRecursoUsagesAsync(string tipo, long id) => Task.FromResult<IReadOnlyList<RecursoCalculoUsoDto>>(Array.Empty<RecursoCalculoUsoDto>());
    Task<IReadOnlyList<FormulaBindingDto>> ListarFormulaBindingsPorVersionFormularioAsync(long versionFormularioId);
    Task<CalculationConfigurationSnapshotDto> ObtenerSnapshotRuntimeAsync();
    Task<bool> CambiarEstadoFormulaAsync(long formulaId, string estado, int versionRow, long usuarioId, string? ip, bool esAdministrador);

    Task<IReadOnlyList<FuncionDto>> ListarFuncionesAsync(bool incluirInactivas);
    Task<FuncionDto?> ObtenerFuncionAsync(long id);
    Task<long> CrearFuncionAsync(CrearFuncionDto dto, long usuarioId, string? ip);
    Task<long> CrearFuncionVersionAsync(long funcionId, CrearFuncionVersionDto dto, long usuarioId, string? ip);
    Task<bool> ActualizarFuncionBorradorAsync(long versionId, ActualizarFuncionBorradorDto dto, long usuarioId, string? ip);
    Task<bool> ActualizarFuncionMetadataAsync(long functionId, ActualizarFuncionMetadataDto dto, long usuarioId, string? ip);
    Task<bool> CambiarEstadoFuncionAsync(long functionId, string estado, int versionRow, long usuarioId, string? ip, bool esAdministrador);
    Task<bool> CambiarEstadoFuncionVersionAsync(long versionId, CambiarEstadoConfiguracionDto dto, long usuarioId, string? ip);
    Task<bool> DescartarFuncionVersionAsync(long versionId, CambiarEstadoConfiguracionDto dto, long usuarioId, string? ip);
    Task<bool> EliminarFuncionVersionAsync(long versionId, EliminarBorradorConfiguracionDto dto, long usuarioId, string? ip);
    Task<IReadOnlyList<FuncionVersionDto>> ListarFuncionVersionesAsync(long funcionId);
    Task<IReadOnlyList<FuncionArgumentoDto>> ListarFuncionArgumentosAsync(long versionId);

    Task<IReadOnlyList<ParametroDto>> ListarParametrosAsync(bool incluirInactivos);
    Task<ParametroDto?> ObtenerParametroAsync(long id);
    Task<long> CrearParametroAsync(CrearParametroDto dto, long usuarioId, string? ip);
    Task<long> CrearParametroVersionAsync(long parametroId, CrearParametroVersionDto dto, long usuarioId, string? ip);
    Task<bool> ActualizarParametroBorradorAsync(long versionId, ActualizarParametroBorradorDto dto, long usuarioId, string? ip);
    Task<bool> ActualizarParametroMetadataAsync(long parameterId, ActualizarParametroMetadataDto dto, long usuarioId, string? ip);
    Task<bool> CambiarEstadoParametroAsync(long parameterId, string estado, int versionRow, long usuarioId, string? ip, bool esAdministrador);
    Task<bool> CambiarEstadoParametroVersionAsync(long versionId, CambiarEstadoConfiguracionDto dto, long usuarioId, string? ip);
    Task<bool> DescartarParametroVersionAsync(long versionId, CambiarEstadoConfiguracionDto dto, long usuarioId, string? ip);
    Task<bool> EliminarParametroVersionAsync(long versionId, EliminarBorradorConfiguracionDto dto, long usuarioId, string? ip);
    Task<IReadOnlyList<ParametroVersionDto>> ListarParametroVersionesAsync(long parametroId);
    Task<IReadOnlyList<CatalogRevisionSnapshot>> ListarRevisionesCatalogoPersistidasAsync();
    Task<CatalogRevisionSnapshot?> ObtenerRevisionCatalogoPorIdAsync(long catalogId, long revisionId);
    Task<PersistedResourcePublication?> ObtenerPublicacionRecursoAsync(string tipo, long versionId);
    Task<IReadOnlyList<DependenciaPublicadaDetalleDto>> ListarDependenciasPublicacionAsync(long publicationId);
    Task<bool> PublicarRecursoCalculoAsync(string tipo, long versionId, PublicarRecursoCalculoDto dto, long usuarioId, string? ip);
}
