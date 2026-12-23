using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using RL.API.Features.MatricesRiesgos.Contracts;

namespace RL.API.Features.MatricesRiesgos.Persistence;

public enum ResultadoEliminacionEvidencia
{
    Exito,
    NoExiste,
    TieneVinculos,
    FalloDisco,
    FalloCommit
}

public enum ResultadoFamiliaPredeterminada
{
    Exito,
    NoExiste,
    Inactiva,
    SinVersionVigente,
    Conflicto
}

public interface IMatricesRiesgosRepository
{
    Task<VersionFormularioDto?> ObtenerVersionVigenteFormularioAsync(string familiaCodigo);
    Task<VersionFormularioDto?> ObtenerVersionFormularioAsync(long versionId, CancellationToken cancellationToken = default);
    Task<long> CrearBorradorFormularioAsync(long familiaId, string codigoFormulario, string jsonConfig, long usuarioId);
    Task<long> ClonarVersionFormularioAsync(long versionOrigenId, long usuarioId);
    Task<bool> ActualizarBorradorFormularioAsync(
        long versionId,
        string jsonConfig,
        string hash,
        string hashEsperado,
        IReadOnlyList<BajaCatalogoBorradorDto> catalogosRetirar,
        long usuarioId,
        CancellationToken cancellationToken = default);
    Task<ResultadoRecuperacionCatalogosDto?> RecuperarCatalogosAprobadosAsync(long versionId, string hashEsperado, long usuarioId);
    Task<RecuperacionFuenteCatalogosDto> RecuperarCatalogosLegadosMp01V1Async(long usuarioId);
    Task<bool> PublicarVersionFormularioAsync(long versionId, string hash, long usuarioId, string? updatedVerJson = null);
    Task<bool> CambiarEstadoVigenciaFormularioAsync(long versionId, bool vigente, long usuarioId);
    Task<bool> EliminarVersionFormularioAsync(long versionId);
    Task<List<VersionFormularioDto>> ListarHistorialVersionesFormularioAsync(string familiaCodigo);

    Task<FamiliasFormularioPaginadasDto> ListarFamiliasFormularioPaginadasAsync(ConsultaFamiliasFormularioPaginadaDto filtro);
    Task<FamiliaFormularioDto?> ObtenerFamiliaFormularioPorIdAsync(long famId, CancellationToken cancellationToken = default);
    Task<FamiliaFormularioDto?> ObtenerFamiliaFormularioPorCodigoAsync(string famCodigo);
    Task<FamiliaPredeterminadaDto?> ObtenerFamiliaPredeterminadaAsync(CancellationToken cancellationToken = default);
    Task<ResultadoFamiliaPredeterminada> EstablecerFamiliaPredeterminadaAsync(long famId, long usuarioId, string? ip);
    Task<long> CrearFamiliaFormularioAsync(string famCodigo, string famNombre, string? famDescripcion, bool famActivo);
    Task<bool> ActualizarFamiliaFormularioAsync(long famId, string famNombre, string? famDescripcion, bool famActivo);
    Task<bool> DesactivarFamiliaFormularioAtomicoAsync(long famId);

    Task<EvaluacionRiesgoDto?> ObtenerEvaluacionAsync(long evaId);
    Task<EvaluacionesPaginadasDto> ListarEvaluacionesPaginadasAsync(ConsultaEvaluacionPaginadaDto filtro);
    Task<EvaluacionesConsolidadasPaginadasDto> ListarEvaluacionesConsolidadasAsync(
        Domain.ConsultaEvaluacionesConsolidadasNormalizada filtro,
        long? familiaResueltaId,
        string? familiaResueltaCodigo,
        string? familiaResueltaNombre,
        bool sinFamiliaPredeterminada,
        CancellationToken cancellationToken = default);
    Task<EvaluacionesConsolidadasPaginadasDto> ListarEvaluacionesConsolidadasParaExportacionAsync(
        Domain.ConsultaEvaluacionesConsolidadasNormalizada filtro,
        long? familiaResueltaId,
        string? familiaResueltaCodigo,
        string? familiaResueltaNombre,
        bool sinFamiliaPredeterminada,
        CancellationToken cancellationToken = default) =>
        ListarEvaluacionesConsolidadasAsync(
            filtro,
            familiaResueltaId,
            familiaResueltaCodigo,
            familiaResueltaNombre,
            sinFamiliaPredeterminada,
            cancellationToken);
    Task<long> CrearEvaluacionAsync(EvaluacionRiesgoDto dto, long usuarioId, string? ip);
    Task<bool> ActualizarEvaluacionAsync(EvaluacionRiesgoDto dto, long usuarioId, string? ip);
    Task<bool> TransicionarEstadoEvaluacionAsync(long evaId, string nuevoEstado, string? motivo, long usuarioId, string? ip);
    Task<List<FlujoEvaluacionDto>> ObtenerFlujosEvaluacionAsync(long evaId);

    Task<long> RegistrarEvidenciaFisicaAsync(EvidenciaRegistroDto dto, long usuarioId);
    Task<EvidenciaDto?> ObtenerEvidenciaFisicaAsync(long evidenciaId);
    Task<bool> VincularEvidenciaAsync(VincularEvidenciaDto dto, long usuarioId, string? ip);
    Task<bool> DesvincularEvidenciaAsync(DesvincularEvidenciaDto dto, long usuarioId, string? ip) => Task.FromException<bool>(new NotSupportedException("La desvinculación de evidencias no está implementada en este repositorio."));
    Task<ResultadoEliminacionEvidencia> EliminarEvidenciaSeguraAsync(long evidenciaId, Func<Task<bool>> eliminarArchivoFisico, long usuarioId, string? ip);

    Task<ReporteMatricesPaginadoDto> ObtenerConsolidadoPaginadoAsync(FiltroReporteMatricesDto filtro);
    Task<IReadOnlyList<RiesgoReporteFilaDto>> ObtenerConsolidadoParaExportacionAsync(FiltroReporteMatricesDto filtro);
    Task<MetodologiaFormularioDto?> ObtenerMetodologiaDinamicaVigenteAsync();
    Task<MetodologiaFormularioDto?> ObtenerMetodologiaDinamicaPorVersionAsync(long versionId);
}
