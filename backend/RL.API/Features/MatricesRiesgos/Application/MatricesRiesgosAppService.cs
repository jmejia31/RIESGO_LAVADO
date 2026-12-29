using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Oracle.ManagedDataAccess.Client;
using RL.API.Features.Auditoria.Persistence;
using RL.API.Features.MatricesRiesgos.Contracts;
using RL.API.Features.MatricesRiesgos.Domain;
using RL.API.Features.MatricesRiesgos.Persistence;
using RL.API.Infrastructure.Files;
using RL.API.Shared.Results;

namespace RL.API.Features.MatricesRiesgos.Application;

public sealed class MatricesRiesgosAppService : IMatricesRiesgosAppService
{
    private readonly IMatricesRiesgosRepository _repo;
    private readonly IFormularioValidador _validador;
    private readonly IMatricesRiesgoService _calculador;
    private readonly IAuditoriaRepository _auditoriaRepo;
    private readonly VersionedCalculationRuntimeService _versionedRuntime;
    private readonly IMatricesRiesgosMitigacionRepository _controlsRepository;
    private readonly ILogger<MatricesRiesgosAppService> _logger;
    private readonly IMatricesRiesgosGestionRepository? _riskRepository;
    private readonly IMatricesRiesgosMonitoreoRepository? _monitoreoRepository;

    public MatricesRiesgosAppService(
        IMatricesRiesgosRepository repo,
        IFormularioValidador validador,
        IMatricesRiesgoService calculador,
        IAuditoriaRepository auditoriaRepo,
        VersionedCalculationRuntimeService versionedRuntime,
        IMatricesRiesgosMitigacionRepository controlsRepository,
        ILogger<MatricesRiesgosAppService>? logger = null,
        IMatricesRiesgosGestionRepository? riskRepository = null,
        IMatricesRiesgosMonitoreoRepository? monitoreoRepository = null)
    {
        _repo = repo ?? throw new ArgumentNullException(nameof(repo));
        _validador = validador ?? throw new ArgumentNullException(nameof(validador));
        _calculador = calculador ?? throw new ArgumentNullException(nameof(calculador));
        _auditoriaRepo = auditoriaRepo ?? throw new ArgumentNullException(nameof(auditoriaRepo));
        _versionedRuntime = versionedRuntime ?? throw new ArgumentNullException(nameof(versionedRuntime));
        _controlsRepository = controlsRepository ?? throw new ArgumentNullException(nameof(controlsRepository));
        _logger = logger ?? NullLogger<MatricesRiesgosAppService>.Instance;
        _riskRepository = riskRepository;
        _monitoreoRepository = monitoreoRepository;
    }

    public async Task<ServiceResult<VersionFormularioDto>> ObtenerVersionVigenteFormularioAsync(string? familiaCodigo)
    {
        if (string.IsNullOrWhiteSpace(familiaCodigo))
        {
            FamiliaPredeterminadaDto? predeterminada = await _repo.ObtenerFamiliaPredeterminadaAsync();
            if (predeterminada is null || !predeterminada.Configurada || string.IsNullOrWhiteSpace(predeterminada.FamiliaCodigo))
            {
                return ServiceResult<VersionFormularioDto>.NotFound(
                    "No existe una familia de formulario predeterminada configurada.");
            }

            familiaCodigo = predeterminada.FamiliaCodigo;
        }

        VersionFormularioDto? version = await _repo.ObtenerVersionVigenteFormularioAsync(familiaCodigo);
        return version is null
            ? ServiceResult<VersionFormularioDto>.NotFound($"No existe una versión publicada y vigente para la familia '{familiaCodigo}'.")
            : ServiceResult<VersionFormularioDto>.Ok(version);
    }

    public async Task<ServiceResult<VersionFormularioDto>> ObtenerVersionFormularioAsync(long versionId)
    {
        VersionFormularioDto? version = await _repo.ObtenerVersionFormularioAsync(versionId);
        return version is null
            ? ServiceResult<VersionFormularioDto>.NotFound($"No se encontró la versión de formulario con ID {versionId}.")
            : ServiceResult<VersionFormularioDto>.Ok(version);
    }

    public async Task<ServiceResult<long>> CrearBorradorFormularioAsync(
        long familiaId,
        string codigoFormulario,
        string jsonConfig,
        long usuarioId)
    {
        if (string.IsNullOrWhiteSpace(jsonConfig))
        {
            return ServiceResult<long>.BadRequest("La definición del formulario es obligatoria.");
        }

        string? errorDefinicion = ValidarDefinicionFormulario(jsonConfig, codigoFormulario);
        if (errorDefinicion is not null) return ServiceResult<long>.BadRequest(errorDefinicion);

        try
        {
            long id = await _repo.CrearBorradorFormularioAsync(familiaId, codigoFormulario, jsonConfig, usuarioId);
            return ServiceResult<long>.Ok(id, "Borrador de formulario creado exitosamente.");
        }
        catch (KeyNotFoundException ex) { return ServiceResult<long>.NotFound(ex.Message); }
        catch (InvalidOperationException ex) { return ServiceResult<long>.Conflict(ex.Message); }
    }

    public async Task<ServiceResult<long>> ClonarVersionFormularioAsync(long versionOrigenId, long usuarioId)
    {
        try
        {
            long id = await _repo.ClonarVersionFormularioAsync(versionOrigenId, usuarioId);
            return ServiceResult<long>.Ok(id, "Versión clonada como borrador exitosamente.");
        }
        catch (KeyNotFoundException ex)
        {
            return ServiceResult<long>.NotFound(ex.Message);
        }
    }
    public async Task<ServiceResult> ActualizarBorradorFormularioAsync(
        long versionId,
        string jsonConfig,
        string hashEsperado,
        IReadOnlyList<BajaCatalogoBorradorDto> catalogosRetirar,
        long usuarioId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(jsonConfig))
        {
            return ServiceResult.BadRequest("La definición del formulario es obligatoria.");
        }

        if (string.IsNullOrWhiteSpace(hashEsperado) || hashEsperado.Length != 64 || !hashEsperado.All(Uri.IsHexDigit))
            return ServiceResult.BadRequest("Se requiere el hash SHA-256 de la versión que abrió el editor.");

        if (catalogosRetirar is null || catalogosRetirar.Any(item => item is null
            || item.CatalogoId <= 0 || string.IsNullOrWhiteSpace(item.Codigo)
            || item.Revision <= 0 || string.IsNullOrWhiteSpace(item.Hash)
            || item.Hash.Length != 64 || !item.Hash.All(Uri.IsHexDigit)))
            return ServiceResult.BadRequest("La solicitud de baja contiene una identidad, revisión o hash de catálogo inválidos.");

        string? errorDefinicion = ValidarDefinicionFormulario(jsonConfig);
        if (errorDefinicion is not null) return ServiceResult.BadRequest(errorDefinicion);

        bool actualizado;
        try
        {
            actualizado = await _repo.ActualizarBorradorFormularioAsync(
                versionId,
                jsonConfig,
                CalcularHashSha256(jsonConfig),
                hashEsperado,
                catalogosRetirar,
                usuarioId,
                cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return ServiceResult.Conflict(ex.Message);
        }
        catch (OracleException ex) when (cancellationToken.IsCancellationRequested && ex.Number == 1013)
        {
            throw new OperationCanceledException("La actualización del borrador fue cancelada.", ex, cancellationToken);
        }
        catch (OracleException ex) when (ex.Number == 1)
        {
            return ServiceResult.Conflict("El catálogo fue creado o modificado por otra operación. Recargue el borrador y vuelva a intentarlo.");
        }

        return actualizado
            ? ServiceResult.Ok("Borrador actualizado exitosamente.")
            : ServiceResult.BadRequest("No se pudo actualizar. Verifique que la versión exista y permanezca en DRAFT.");
    }

    private static string? ValidarDefinicionFormulario(string jsonConfig, string? codigoEsperado = null)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(jsonConfig);
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return "La definición debe ser un objeto JSON de formulario, no una cadena o envoltorio HTTP.";

            if (root.TryGetProperty("jsonConfig", out _)
                || root.TryGetProperty("hashEsperado", out _)
                || root.TryGetProperty("catalogosRetirar", out _))
                return "El cuerpo recibido corresponde a una solicitud de guardado, no a una definición de formulario. No se guardó ningún cambio.";

            JsonElement definition = root;
            bool hasNestedDefinition = root.TryGetProperty("definicionFormulario", out JsonElement nested);
            if (hasNestedDefinition)
            {
                if (nested.ValueKind != JsonValueKind.Object)
                    return "La propiedad definicionFormulario debe contener un objeto JSON válido.";
                definition = nested;
            }

            if (!string.IsNullOrWhiteSpace(codigoEsperado))
            {
                JsonElement[] owners = hasNestedDefinition ? new[] { root, definition } : new[] { root };
                foreach (JsonElement owner in owners)
                {
                    if (!owner.TryGetProperty("codigoFormulario", out JsonElement code)) continue;
                    if (code.ValueKind != JsonValueKind.String
                        || !string.Equals(code.GetString()?.Trim(), codigoEsperado.Trim(), StringComparison.OrdinalIgnoreCase))
                        return "El código del formulario no coincide con la familia de destino. No se guardó ningún cambio.";
                }
            }

            if (!definition.TryGetProperty("secciones", out JsonElement sections)
                || sections.ValueKind != JsonValueKind.Array)
                return "La definición no contiene una colección de secciones válida; no se guardó ningún cambio.";

            return null;
        }
        catch (JsonException)
        {
            return "La definición del formulario contiene JSON inválido. No se guardó ningún cambio.";
        }
    }

    public async Task<ServiceResult<ResultadoRecuperacionCatalogosDto>> RecuperarCatalogosAprobadosAsync(long versionId, string hashEsperado, long usuarioId)
    {
        if (string.IsNullOrWhiteSpace(hashEsperado)) return ServiceResult<ResultadoRecuperacionCatalogosDto>.BadRequest("Se requiere el hash actual del borrador para proteger la recuperación concurrente.");
        try
        {
            ResultadoRecuperacionCatalogosDto? result = await _repo.RecuperarCatalogosAprobadosAsync(versionId, hashEsperado, usuarioId);
            return result is null
                ? ServiceResult<ResultadoRecuperacionCatalogosDto>.NotFound($"No se encontró el borrador de formulario ID {versionId}.")
                : result.Conflictos.Count > 0
                    ? ServiceResult<ResultadoRecuperacionCatalogosDto>.Conflict($"Hay códigos de catálogo con snapshots distintos: {string.Join(", ", result.Conflictos)}. No se reemplazó la configuración existente.")
                    : ServiceResult<ResultadoRecuperacionCatalogosDto>.Ok(result, result.Agregados == 0 ? "El borrador ya contiene los catálogos aprobados disponibles." : $"Se agregaron {result.Agregados} catálogo(s) aprobado(s) al borrador.");
        }
        catch (InvalidOperationException ex) { return ServiceResult<ResultadoRecuperacionCatalogosDto>.Conflict(ex.Message); }
    }

    public async Task<ServiceResult<RecuperacionFuenteCatalogosDto>> RecuperarCatalogosLegadosMp01V1Async(long usuarioId)
    {
        try
        {
            RecuperacionFuenteCatalogosDto result = await _repo.RecuperarCatalogosLegadosMp01V1Async(usuarioId);
            return ServiceResult<RecuperacionFuenteCatalogosDto>.Ok(result, "Se verificó y reconcilió la biblioteca física desde MP01 v1 sin modificar la versión fuente.");
        }
        catch (InvalidOperationException ex)
        {
            return ServiceResult<RecuperacionFuenteCatalogosDto>.Conflict(ex.Message);
        }
    }

    public async Task<ServiceResult> PublicarVersionFormularioAsync(long versionId, long usuarioId)
    {
        VersionFormularioDto? version = await _repo.ObtenerVersionFormularioAsync(versionId);
        if (version is null)
        {
            return ServiceResult.NotFound($"No se encontró la versión de formulario con ID {versionId}.");
        }

        if (!version.VerEstado.Equals("DRAFT", StringComparison.OrdinalIgnoreCase)
            && !version.VerEstado.Equals("APPROVED", StringComparison.OrdinalIgnoreCase))
        {
            return ServiceResult.BadRequest("Solo una versión DRAFT o APPROVED puede publicarse.");
        }

        // C03: Validar que la familia asociada exista y esté activa
        FamiliaFormularioDto? familia = await _repo.ObtenerFamiliaFormularioPorIdAsync(version.VerFamiliaId);
        if (familia is null)
        {
            return ServiceResult.BadRequest($"La familia de formulario asociada ID {version.VerFamiliaId} no existe.");
        }

        if (familia.FamArchivada)
        {
            return ServiceResult.Conflict($"No se puede publicar una version en la familia '{familia.FamCodigo}' porque se encuentra archivada.");
        }

        if (!familia.FamActivo)
        {
            return ServiceResult.BadRequest($"No se puede publicar una versión en la familia '{familia.FamCodigo}' porque se encuentra inactiva.");
        }

        FormularioDefinitionValidationResult definicion =
            await _validador.ValidarDefinicionPublicableAsync(version.VerJson);
        if (!definicion.Valido)
        {
            return ServiceResult.BadRequest(
                $"La definición no puede publicarse porque no cumple el contrato del formulario: {string.Join("; ", definicion.Errores.ConvertAll(e => e.Mensaje))}");
        }

        IReadOnlyList<FormulaDiagnostic> bindingErrors =
            await _versionedRuntime.ReconcileFormulaUsagesForPublicationAsync(versionId, version.VerJson, usuarioId, null);
        if (bindingErrors.Count > 0)
            return ServiceResult.BadRequest("La versión no puede publicarse: " +
                string.Join("; ", bindingErrors.Select(error => $"{error.Field}: {error.Message}")));

        (string effectiveVerJson, IReadOnlyList<FormulaDiagnostic> runtimeBuildErrors) =
            await _versionedRuntime.EnsureRuntimeCalculoForPublicationAsync(versionId, version.VerJson);
        if (runtimeBuildErrors.Count > 0)
            return ServiceResult.BadRequest("La versión no puede publicarse porque el runtime gobernado está incompleto: " +
                string.Join("; ", runtimeBuildErrors.Select(error => $"{error.Field}: {error.Code} — {error.Message}")));

        {
            IReadOnlyList<FormulaDiagnostic> runtimeErrors = await _versionedRuntime.ValidateForPublicationAsync(versionId, effectiveVerJson);
            if (runtimeErrors.Count > 0)
                return ServiceResult.BadRequest("La versión no puede publicarse porque el runtime gobernado está incompleto: " +
                    string.Join("; ", runtimeErrors.Select(error => $"{error.Field}: {error.Code} — {error.Message}")));
        }

        string? updatedVerJson = string.Equals(effectiveVerJson, version.VerJson, StringComparison.Ordinal)
            ? null
            : effectiveVerJson;

        bool publicado = await _repo.PublicarVersionFormularioAsync(
            versionId,
            CalcularHashSha256(effectiveVerJson),
            usuarioId,
            updatedVerJson);

        return publicado
            ? ServiceResult.Ok("Versión publicada y activada como vigente.")
            : ServiceResult.BadRequest("No fue posible publicar la versión del formulario.");
    }

    public async Task<ServiceResult> CambiarEstadoVigenciaFormularioAsync(
        long versionId,
        bool vigente,
        long usuarioId)
    {
        // C04: Validar existencia y estado PUBLISHED antes de delegar al repositorio
        VersionFormularioDto? version = await _repo.ObtenerVersionFormularioAsync(versionId);
        if (version is null)
        {
            return ServiceResult.NotFound($"No se encontró la versión de formulario con ID {versionId}.");
        }

        if (!version.VerEstado.Equals("PUBLISHED", StringComparison.OrdinalIgnoreCase))
        {
            return ServiceResult.BadRequest("Solo las versiones en estado PUBLISHED pueden cambiar su estado de vigencia.");
        }

        if (!vigente && version.VerVigente)
        {
            FamiliaFormularioDto? familia = await _repo.ObtenerFamiliaFormularioPorIdAsync(version.VerFamiliaId);
            if (familia?.FamPredeterminada == true && familia.TieneVersionVigente)
            {
                return ServiceResult.BadRequest(
                    "No se puede retirar la única versión publicada y vigente de la familia predeterminada.");
            }
        }

        if (vigente && !string.IsNullOrWhiteSpace(version.VerJson))
        {
            FamiliaFormularioDto? familia = await _repo.ObtenerFamiliaFormularioPorIdAsync(version.VerFamiliaId);
            if (familia is null)
                return ServiceResult.BadRequest("No se puede reactivar la version porque su familia ya no existe.");
            if (familia.FamArchivada || !familia.FamActivo)
                return ServiceResult.Conflict("No se puede reactivar una version historica mientras su familia este archivada o inactiva.");

            if (!string.IsNullOrWhiteSpace(version.VerHash)
                && !CalcularHashSha256(version.VerJson).Equals(version.VerHash, StringComparison.OrdinalIgnoreCase))
                return ServiceResult.Conflict("La version historica no puede reactivarse porque su hash no coincide con la definicion persistida.");

            FormularioDefinitionValidationResult definicion =
                await _validador.ValidarDefinicionPublicableAsync(version.VerJson);
            if (!definicion.Valido)
                return ServiceResult.BadRequest("La version historica no cumple actualmente el contrato del formulario y permanece bloqueada.");

            IReadOnlyList<FormulaDiagnostic> runtimeErrors =
                await _versionedRuntime.ValidateForPublicationAsync(versionId, version.VerJson);
            if (runtimeErrors.Count > 0)
                return ServiceResult.BadRequest("La version historica no puede reactivarse porque sus dependencias de runtime ya no son validas.");
        }

        bool actualizado = await _repo.CambiarEstadoVigenciaFormularioAsync(versionId, vigente, usuarioId);
        return actualizado
            ? ServiceResult.Ok("Vigencia actualizada correctamente.")
            : ServiceResult.BadRequest("No se pudo actualizar la vigencia de la versión especificada.");
    }

    public async Task<ServiceResult> EliminarVersionFormularioAsync(long versionId)
    {
        VersionFormularioDto? v = await _repo.ObtenerVersionFormularioAsync(versionId);
        if (v is null)
        {
            return ServiceResult.NotFound($"No se encontró el formulario con ID {versionId}.");
        }

        // C01: Solo DRAFT no vigente puede eliminarse
        if (!v.VerEstado.Equals("DRAFT", StringComparison.OrdinalIgnoreCase) || v.VerVigente)
        {
            return ServiceResult.BadRequest("Las versiones publicadas forman parte del historial y no pueden eliminarse. Solo los borradores (DRAFT) no vigentes pueden eliminarse.");
        }

        try
        {
            bool eliminado = await _repo.EliminarVersionFormularioAsync(versionId);
            return eliminado
                ? ServiceResult.Ok("Formulario eliminado correctamente.")
                : ServiceResult.Conflict("La versión no pudo eliminarse porque cambió de estado o fue modificada por otra operación.");
        }
        catch (InvalidOperationException ex)
        {
            return ServiceResult.Conflict(ex.Message);
        }
        catch (OracleException ex) when (ex.Number == 2292)
        {
            return ServiceResult.Conflict("No se puede eliminar la versión porque tiene dependencias persistidas. Conserve la versión para mantener la integridad histórica.");
        }
    }

    public async Task<ServiceResult<List<VersionFormularioDto>>> ListarHistorialVersionesFormularioAsync(string familiaCodigo)
    {
        List<VersionFormularioDto> versiones = await _repo.ListarHistorialVersionesFormularioAsync(familiaCodigo);
        return ServiceResult<List<VersionFormularioDto>>.Ok(versiones);
    }

    public async Task<ServiceResult<FamiliasFormularioPaginadasDto>> ListarFamiliasFormularioPaginadasAsync(ConsultaFamiliasFormularioPaginadaDto filtro)
    {
        filtro ??= new ConsultaFamiliasFormularioPaginadaDto();
        var resultado = await _repo.ListarFamiliasFormularioPaginadasAsync(filtro);
        return ServiceResult<FamiliasFormularioPaginadasDto>.Ok(resultado);
    }

    public async Task<ServiceResult<FamiliaFormularioDto>> ObtenerFamiliaFormularioPorIdAsync(long famId)
    {
        if (famId <= 0)
        {
            return ServiceResult<FamiliaFormularioDto>.BadRequest("El ID de familia especificado es inválido.");
        }

        FamiliaFormularioDto? familia = await _repo.ObtenerFamiliaFormularioPorIdAsync(famId);
        return familia is null
            ? ServiceResult<FamiliaFormularioDto>.NotFound($"No se encontró la familia de formulario con ID {famId}.")
            : ServiceResult<FamiliaFormularioDto>.Ok(familia);
    }

    public async Task<ServiceResult<long>> CrearFamiliaFormularioAsync(CrearFamiliaFormularioDto dto)
    {
        if (dto is null)
        {
            return ServiceResult<long>.BadRequest("Los datos de la familia son obligatorios.");
        }

        string codigoNormalizado = (dto.FamCodigo ?? string.Empty).Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(codigoNormalizado) || codigoNormalizado.Length < 3 || codigoNormalizado.Length > 50)
        {
            return ServiceResult<long>.BadRequest("El código de la familia debe tener entre 3 y 50 caracteres.");
        }

        if (codigoNormalizado.Any(c => !char.IsLetterOrDigit(c) && c != '_'))
        {
            return ServiceResult<long>.BadRequest("El código de la familia solo permite letras, números y guion bajo.");
        }

        string nombreNormalizado = (dto.FamNombre ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(nombreNormalizado))
        {
            return ServiceResult<long>.BadRequest("El nombre de la familia es obligatorio.");
        }

        FamiliaFormularioDto? existente = await _repo.ObtenerFamiliaFormularioPorCodigoAsync(codigoNormalizado);
        if (existente is not null)
        {
            return ServiceResult<long>.Conflict($"Ya existe una familia de formulario registrada con el código '{codigoNormalizado}'.");
        }

        long famId = await _repo.CrearFamiliaFormularioAsync(
            codigoNormalizado,
            nombreNormalizado,
            dto.FamDescripcion?.Trim(),
            famActivo: true);

        return ServiceResult<long>.Ok(famId, "Familia de formulario creada exitosamente.");
    }

    //Actualizar Familia de Formulario
    public async Task<ServiceResult> ActualizarFamiliaFormularioAsync(long famId, ActualizarFamiliaFormularioDto dto)
    {
        if (famId <= 0)
        {
            return ServiceResult.BadRequest("El ID de familia especificado es inválido.");
        }

        if (dto is null)
        {
            return ServiceResult.BadRequest("Los datos a actualizar son obligatorios.");
        }
        //Verificar que la familia exista
        FamiliaFormularioDto? existente = await _repo.ObtenerFamiliaFormularioPorIdAsync(famId);
        if (existente is null)
        {
            return ServiceResult.NotFound($"No se encontró la familia de formulario con ID {famId}.");
        }
        if (existente.FamArchivada)
        {
            return ServiceResult.Conflict("La familia archivada solo puede modificarse mediante restauración administrativa.");
        }
//Validar que el nombre no sea nulo o vacio
        string nombreNormalizado = (dto.FamNombre ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(nombreNormalizado))
        {
            return ServiceResult.BadRequest("El nombre de la familia es obligatorio.");
        }
        //Validar que si se esta desactivando la familia, no sea la predeterminada
        if (!dto.FamActivo && existente.FamPredeterminada)
        {
            return ServiceResult.BadRequest(
                "Esta familia es actualmente la predeterminada. Establezca otra familia como predeterminada antes de desactivarla.");
        }
        //Validar que si se esta desactivando la familia, no tenga una version publicada vigente

        if (!dto.FamActivo && existente.TieneVersionVigente)
        {
            return ServiceResult.BadRequest("No se puede desactivar la familia mientras posea una versión publicada vigente.");
        }
        //Actualizar la familia
        bool actualizado = await _repo.ActualizarFamiliaFormularioAsync(
            famId,
            nombreNormalizado,
            dto.FamDescripcion?.Trim(),
            dto.FamActivo);

        return actualizado
            ? ServiceResult.Ok("Familia de formulario actualizada correctamente.")
            : ServiceResult.BadRequest("No se pudo actualizar la familia de formulario.");
    }

    public async Task<ServiceResult> DesactivarFamiliaFormularioAsync(long famId)
    {
        if (famId <= 0)
        {
            return ServiceResult.BadRequest("El ID de familia especificado es inválido.");
        }

        FamiliaFormularioDto? existente = await _repo.ObtenerFamiliaFormularioPorIdAsync(famId);
        if (existente is null)
        {
            return ServiceResult.NotFound($"No se encontró la familia de formulario con ID {famId}.");
        }

        if (existente.FamPredeterminada)
        {
            return ServiceResult.BadRequest(
                "Esta familia es actualmente la predeterminada. Establezca otra familia como predeterminada antes de desactivarla.");
        }

        bool desactivado = await _repo.DesactivarFamiliaFormularioAtomicoAsync(famId);
        return desactivado
            ? ServiceResult.Ok("Familia de formulario desactivada exitosamente.")
            : ServiceResult.BadRequest("No se pudo desactivar la familia. Verifique que no posea una versión publicada vigente.");
    }

    public async Task<ServiceResult<EvaluacionRiesgoDto>> ObtenerEvaluacionAsync(long evaId)
    {
        EvaluacionRiesgoDto? evaluacion = await _repo.ObtenerEvaluacionAsync(evaId);
        if (evaluacion is null)
        {
            return ServiceResult<EvaluacionRiesgoDto>.NotFound($"No se encontró la evaluación con ID {evaId}.");
        }

        await ReconstruirCalculosFaltantesEnLecturaAsync(evaluacion);
        return ServiceResult<EvaluacionRiesgoDto>.Ok(evaluacion);
    }

    private async Task ReconstruirCalculosFaltantesEnLecturaAsync(EvaluacionRiesgoDto evaluacion)
    {
        if (evaluacion.EvaVersionId <= 0 || string.IsNullOrWhiteSpace(evaluacion.EvaDataJson)) return;
        try
        {
            VersionFormularioDto? version = await _repo.ObtenerVersionFormularioAsync(evaluacion.EvaVersionId);
            if (version is null || string.IsNullOrWhiteSpace(version.VerJson)) return;

            IReadOnlyList<ControlRiesgoDto> controles = evaluacion.EvaId > 0
                ? await _controlsRepository.ListarControlesAsync(evaluacion.EvaId)
                : Array.Empty<ControlRiesgoDto>();
            IReadOnlyDictionary<string, bool> presence = CrearContextoPresenciaControles(controles);

            string? merged = await DynamicEvaluationProjectionService.TryMergeMissingCalculationsAsync(
                evaluacion.EvaVersionId,
                version.VerJson,
                evaluacion.EvaDataJson,
                evaluacion.EvaDataCalcJson,
                presence,
                loadRiskMasterName: () => VersionedCalculationRuntimeService.LoadRiskMasterNameAsync(_riskRepository, evaluacion.EvaRiesgoId),
                _versionedRuntime);
            if (merged is not null)
            {
                evaluacion.EvaDataCalcJson = merged;
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or FormulaRuntimeException or JsonException)
        {
            // No bloquear la apertura de una evaluación existente si una fórmula histórica no puede reconstruirse.
        }
    }

    public async Task<ServiceResult<EvaluacionesPaginadasDto>> ListarEvaluacionesPaginadasAsync(
        ConsultaEvaluacionPaginadaDto filtro)
    {
        if (UsaConsultaMultifamiliaP05(filtro))
        {
            var consultaP05 = new ConsultaEvaluacionesConsolidadasDto
            {
                Pagina = filtro.Pagina,
                RegistrosPorPagina = filtro.RegistrosPorPagina,
                Modo = filtro.Modo,
                FamiliaId = filtro.FamiliaId,
                VersionId = filtro.VersionId,
                RiesgoId = filtro.RiesgoId,
                ModoRegistrador = filtro.ModoRegistrador,
                RegistradorId = filtro.RegistradorId,
                FechaRegistroDesde = filtro.FechaRegistroDesde,
                FechaRegistroHasta = filtro.FechaRegistroHasta,
                Estado = filtro.Estado,
                Buscar = filtro.Buscar,
                OrdenarPor = string.IsNullOrWhiteSpace(filtro.OrdenarPor) ? "id" : filtro.OrdenarPor,
                Orden = string.IsNullOrWhiteSpace(filtro.Orden) ? "asc" : filtro.Orden,
                IncluirOpciones = filtro.IncluirOpciones ?? true
            };

            ServiceResult<EvaluacionesConsolidadasPaginadasDto> resultadoP05 =
                await EjecutarConsultaEvaluacionesConsolidadasAsync(consultaP05, paraExportacion: false);

            if (!resultadoP05.Success || resultadoP05.Data is null)
            {
                return new ServiceResult<EvaluacionesPaginadasDto>(
                    false,
                    default,
                    resultadoP05.Message ?? "No se pudieron consultar las evaluaciones.",
                    resultadoP05.StatusCode);
            }

            EvaluacionesConsolidadasPaginadasDto datos = resultadoP05.Data;
            return ServiceResult<EvaluacionesPaginadasDto>.Ok(new EvaluacionesPaginadasDto
            {
                Items = datos.Items.Select(item => new EvaluacionRiesgoResumenDto
                {
                    EvaId = item.EvaId,
                    EvaRiesgoId = item.EvaRiesgoId,
                    RiesgoCodigo = item.RiesgoCodigo,
                    RiesgoNombre = item.RiesgoNombre,
                    EvaVersionId = item.EvaVersionId,
                    VersionCodigo = item.VersionCodigo,
                    VersionNumero = item.VersionNumero,
                    VersionEtiqueta = item.VersionEtiqueta,
                    VersionVigente = item.VersionVigente,
                    FamiliaId = item.FamiliaId,
                    FamiliaCodigo = item.FamiliaCodigo,
                    FamiliaNombre = item.FamiliaNombre,
                    FamiliaArchivada = item.FamiliaArchivada,
                    RegistradorId = item.RegistradorId,
                    RegistradorNombre = item.RegistradorNombre,
                    Estado = item.Estado,
                    Vri = item.Vri,
                    Vrr = item.Vrr,
                    NivelResidual = item.NivelResidual,
                    FechaEval = item.FechaRegistro
                }).ToList(),
                Pagina = datos.Pagina,
                RegistrosPorPagina = datos.RegistrosPorPagina,
                TotalRegistros = datos.TotalEvaluaciones,
                ModoAplicado = datos.ModoAplicado,
                FamiliaResueltaId = datos.FamiliaResueltaId,
                FamiliaResueltaCodigo = datos.FamiliaResueltaCodigo,
                FamiliaResueltaNombre = datos.FamiliaResueltaNombre,
                SinFamiliaPredeterminada = datos.SinFamiliaPredeterminada,
                VersionResueltaId = datos.VersionResueltaId,
                Opciones = datos.Opciones,
                TotalBorrador = datos.TotalBorrador,
                TotalEnRevision = datos.TotalEnRevision,
                TotalAprobadas = datos.TotalAprobadas
            });
        }

        EvaluacionesPaginadasDto evaluaciones = await _repo.ListarEvaluacionesPaginadasAsync(filtro);
        return ServiceResult<EvaluacionesPaginadasDto>.Ok(evaluaciones);
    }

    private static bool UsaConsultaMultifamiliaP05(ConsultaEvaluacionPaginadaDto? filtro) =>
        filtro is not null && (
            !string.IsNullOrWhiteSpace(filtro.Modo)
            || filtro.FamiliaId.HasValue
            || filtro.VersionId.HasValue
            || filtro.RegistradorId.HasValue
            || !string.IsNullOrWhiteSpace(filtro.ModoRegistrador)
            || !string.IsNullOrWhiteSpace(filtro.FechaRegistroDesde)
            || !string.IsNullOrWhiteSpace(filtro.FechaRegistroHasta)
            || filtro.IncluirOpciones == true);

    public Task<ServiceResult<EvaluacionesConsolidadasPaginadasDto>> ListarEvaluacionesConsolidadasAsync(
        ConsultaEvaluacionesConsolidadasDto filtro,
        CancellationToken cancellationToken = default) =>
        EjecutarConsultaEvaluacionesConsolidadasAsync(filtro, paraExportacion: false, cancellationToken);

    public Task<ServiceResult<EvaluacionesConsolidadasPaginadasDto>> ListarEvaluacionesConsolidadasParaExportacionAsync(
        ConsultaEvaluacionesConsolidadasDto filtro,
        CancellationToken cancellationToken = default) =>
        EjecutarConsultaEvaluacionesConsolidadasAsync(filtro, paraExportacion: true, cancellationToken);

    private async Task<ServiceResult<EvaluacionesConsolidadasPaginadasDto>> EjecutarConsultaEvaluacionesConsolidadasAsync(
        ConsultaEvaluacionesConsolidadasDto filtro,
        bool paraExportacion,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!ConsultaEvaluacionesConsolidadasNormalizer.TryNormalizar(
                filtro,
                out ConsultaEvaluacionesConsolidadasNormalizada? normalizada,
                out string? error)
            || normalizada is null)
        {
            return ServiceResult<EvaluacionesConsolidadasPaginadasDto>.BadRequest(
                error ?? "Los parámetros de consulta de evaluaciones consolidadas no son válidos.");
        }

        long? familiaResueltaId = null;
        string? familiaResueltaCodigo = null;
        string? familiaResueltaNombre = null;
        bool sinFamiliaPredeterminada = false;

        if (normalizada.Modo == ConsultaEvaluacionesConsolidadasNormalizer.ModoPredeterminada)
        {
            FamiliaPredeterminadaDto? predeterminada = await _repo.ObtenerFamiliaPredeterminadaAsync(cancellationToken);
            if (predeterminada is null || !predeterminada.Configurada || !predeterminada.FamiliaId.HasValue)
            {
                if (normalizada.VersionId.HasValue)
                {
                    return ServiceResult<EvaluacionesConsolidadasPaginadasDto>.BadRequest(
                        "La versión especificada no es válida porque no existe una familia predeterminada disponible.");
                }

                sinFamiliaPredeterminada = true;
            }
            else
            {
                familiaResueltaId = predeterminada.FamiliaId.Value;
                familiaResueltaCodigo = predeterminada.FamiliaCodigo;
                familiaResueltaNombre = predeterminada.FamiliaNombre;
            }
        }
        else if (normalizada.Modo == ConsultaEvaluacionesConsolidadasNormalizer.ModoFamilia)
        {
            FamiliaFormularioDto? familia = await _repo.ObtenerFamiliaFormularioPorIdAsync(normalizada.FamiliaId!.Value, cancellationToken);
            if (familia is null)
            {
                return ServiceResult<EvaluacionesConsolidadasPaginadasDto>.BadRequest(
                    "La familia especificada no es válida.");
            }

            familiaResueltaId = familia.FamId;
            familiaResueltaCodigo = familia.FamCodigo;
            familiaResueltaNombre = familia.FamNombre;
        }

        if (normalizada.VersionId.HasValue)
        {
            VersionFormularioDto? version = await _repo.ObtenerVersionFormularioAsync(normalizada.VersionId.Value, cancellationToken);
            if (version is null || !familiaResueltaId.HasValue || version.VerFamiliaId != familiaResueltaId.Value)
            {
                return ServiceResult<EvaluacionesConsolidadasPaginadasDto>.BadRequest(
                    "La versión especificada no es válida para la familia seleccionada.");
            }
        }

        EvaluacionesConsolidadasPaginadasDto resultado = paraExportacion
            ? await _repo.ListarEvaluacionesConsolidadasParaExportacionAsync(
                normalizada,
                familiaResueltaId,
                familiaResueltaCodigo,
                familiaResueltaNombre,
                sinFamiliaPredeterminada,
                cancellationToken)
            : await _repo.ListarEvaluacionesConsolidadasAsync(
                normalizada,
                familiaResueltaId,
                familiaResueltaCodigo,
                familiaResueltaNombre,
                sinFamiliaPredeterminada,
                cancellationToken);

        return ServiceResult<EvaluacionesConsolidadasPaginadasDto>.Ok(resultado);
    }

    public async Task<ServiceResult<long>> CrearEvaluacionAsync(
        EvaluacionRiesgoDto dto,
        long usuarioId,
        string? ip)
    {
        VersionFormularioDto? version = await _repo.ObtenerVersionFormularioAsync(dto.EvaVersionId);
        if (version is null)
        {
            return ServiceResult<long>.BadRequest($"La versión de formulario ID {dto.EvaVersionId} no existe.");
        }

        if (!version.VerEstado.Equals("PUBLISHED", StringComparison.OrdinalIgnoreCase)
            || !version.VerVigente)
        {
            return ServiceResult<long>.BadRequest("La evaluación debe originarse en una versión publicada y vigente.");
        }

        ServiceResult? validacion = await ValidarYCalcularEvaluacionAsync(
            dto, version.VerJson, version.VerId, CrearContextoPresenciaControles(Array.Empty<ControlRiesgoDto>()));
        if (validacion is not null)
        {
            return new ServiceResult<long>(false, null, validacion.Message, validacion.StatusCode);
        }

        string? errorObs = ValidarObservacionesEvaluacion(dto);
        if (errorObs is not null) return ServiceResult<long>.BadRequest(errorObs);

        try
        {
            long id = await _repo.CrearEvaluacionAsync(dto, usuarioId, ip);
            await PersistirObservacionesDesdeEvaluacionAsync(id, dto, usuarioId, ip);
            return ServiceResult<long>.Ok(id, "Evaluación creada y calculada exitosamente.");
        }
        catch (KeyNotFoundException ex)
        {
            return ServiceResult<long>.BadRequest(ex.Message);
        }
        catch (InvalidOperationException ex)
        {
            return ServiceResult<long>.BadRequest(ex.Message);
        }
    }

    public async Task<ServiceResult> ActualizarEvaluacionAsync(
        EvaluacionRiesgoDto dto,
        long usuarioId,
        string? ip)
    {
        EvaluacionRiesgoDto? evaluacionPersistida = await _repo.ObtenerEvaluacionAsync(dto.EvaId);
        if (evaluacionPersistida is null)
        {
            return ServiceResult.NotFound($"No se encontró la evaluación con ID {dto.EvaId}.");
        }

        if (dto.EvaVersionId != evaluacionPersistida.EvaVersionId)
        {
            return ServiceResult.BadRequest($"El EvaVersionId recibido ({dto.EvaVersionId}) no coincide con el persistido en la evaluación ({evaluacionPersistida.EvaVersionId}).");
        }

        if (!string.Equals(evaluacionPersistida.EvaEstado, "BORRADOR", StringComparison.OrdinalIgnoreCase))
        {
            return ServiceResult.BadRequest($"No se permite modificar una evaluación en estado '{evaluacionPersistida.EvaEstado}'. Solo se permite editar evaluaciones en estado BORRADOR.");
        }

        VersionFormularioDto? version = await _repo.ObtenerVersionFormularioAsync(evaluacionPersistida.EvaVersionId);
        if (version is null)
        {
            return ServiceResult.BadRequest($"La versión de formulario ID {evaluacionPersistida.EvaVersionId} asociada a la evaluación no existe.");
        }

        if (!PrepararPayloadHistorico(dto, evaluacionPersistida.EvaDataJson, version.VerJson,
                out string respuestasFormularioJson, out string respuestasPreservadasJson, out string? errorPayload))
        {
            return ServiceResult.BadRequest(errorPayload ?? "El payload contiene propiedades no permitidas.");
        }

        dto.EvaDataJson = respuestasPreservadasJson;
        ServiceResult? normalizacion = NormalizarRespuestaRiesgo(dto);
        if (normalizacion is not null) return normalizacion;
        respuestasPreservadasJson = dto.EvaDataJson;

        string payloadOriginal = dto.EvaDataJson;
        dto.EvaDataJson = respuestasFormularioJson;
        IReadOnlyDictionary<string, bool> controlPresence =
            CrearContextoPresenciaControles(await _controlsRepository.ListarControlesAsync(dto.EvaId));
        ServiceResult? validacion = await ValidarYCalcularEvaluacionAsync(dto, version.VerJson, version.VerId, controlPresence);
        if (validacion is not null)
        {
            dto.EvaDataJson = payloadOriginal;
            return validacion;
        }

        dto.EvaDataJson = respuestasPreservadasJson;

        string? errorObsAct = ValidarObservacionesEvaluacion(dto);
        if (errorObsAct is not null) return ServiceResult.BadRequest(errorObsAct);

        try
        {
            bool actualizado = await _repo.ActualizarEvaluacionAsync(dto, usuarioId, ip);
            if (actualizado)
            {
                await PersistirObservacionesDesdeEvaluacionAsync(dto.EvaId, dto, usuarioId, ip);
            }
            return actualizado
                ? ServiceResult.Ok("Evaluación actualizada y calculada exitosamente.")
                : ServiceResult.NotFound($"No se encontró la evaluación con ID {dto.EvaId}.");
        }
        catch (DBConcurrencyException)
        {
            return new ServiceResult(false, "La evaluación fue modificada por otra operación. Recargue e intente nuevamente.", 409);
        }
        catch (InvalidOperationException ex)
        {
            return ServiceResult.BadRequest(ex.Message);
        }
    }

    public async Task<ServiceResult<long>> GuardarBorradorEvaluacionAsync(
        EvaluacionRiesgoDto dto,
        long usuarioId,
        string? ip)
    {
        VersionFormularioDto? version = await _repo.ObtenerVersionFormularioAsync(dto.EvaVersionId);
        if (version is null || !version.VerEstado.Equals("PUBLISHED", StringComparison.OrdinalIgnoreCase) || !version.VerVigente)
        {
            return ServiceResult<long>.BadRequest("El borrador debe originarse en una versión publicada y vigente.");
        }

        FormularioValidationResult validacion = await _validador.ValidarRespuestasAsync(
            dto.EvaDataJson,
            version.VerJson,
            permitirObligatoriosPendientes: true);
        if (!validacion.Valido)
        {
            return ServiceResult<long>.BadRequest(FormatearErroresValidacion(validacion));
        }

        ServiceResult? calculo = await ValidarYCalcularEvaluacionAsync(
            dto,
            version.VerJson,
            version.VerId,
            CrearContextoPresenciaControles(Array.Empty<ControlRiesgoDto>()),
            permitirObligatoriosPendientes: validacion.ObligatoriosPendientes.Count > 0);
        if (calculo is not null)
        {
            return new ServiceResult<long>(false, null, calculo.Message, calculo.StatusCode);
        }

        string? errorObsBorrador = ValidarObservacionesEvaluacion(dto);
        if (errorObsBorrador is not null) return ServiceResult<long>.BadRequest(errorObsBorrador);

        try
        {
            long id = await _repo.CrearEvaluacionAsync(dto, usuarioId, ip);
            await PersistirObservacionesDesdeEvaluacionAsync(id, dto, usuarioId, ip);
            return ServiceResult<long>.Ok(id, "Borrador de evaluación guardado.");
        }
        catch (KeyNotFoundException ex)
        {
            return ServiceResult<long>.BadRequest(ex.Message);
        }
        catch (InvalidOperationException ex)
        {
            return ServiceResult<long>.BadRequest(ex.Message);
        }
    }

    public async Task<ServiceResult> ActualizarBorradorEvaluacionAsync(
        EvaluacionRiesgoDto dto,
        long usuarioId,
        string? ip)
    {
        EvaluacionRiesgoDto? persisted = await _repo.ObtenerEvaluacionAsync(dto.EvaId);
        if (persisted is null) return ServiceResult.NotFound($"No se encontró la evaluación con ID {dto.EvaId}.");
        if (!persisted.EvaEstado.Equals("BORRADOR", StringComparison.OrdinalIgnoreCase))
            return ServiceResult.BadRequest("Solo se pueden guardar borradores mientras la evaluación está en estado BORRADOR.");
        if (dto.EvaVersionId != persisted.EvaVersionId)
            return ServiceResult.BadRequest("La versión del formulario no puede cambiar durante la edición del borrador.");
        if (dto.EvaRiesgoId != persisted.EvaRiesgoId)
            return ServiceResult.BadRequest("El riesgo asociado no puede cambiar durante la edición del borrador.");

        if (dto.EvaVersionRow != persisted.EvaVersionRow)
            return new ServiceResult(false, "La evaluación fue modificada por otra sesión. Recargue los datos antes de continuar.", 409);

        dto.EvaEstado = persisted.EvaEstado;
        dto.EvaActivo = persisted.EvaActivo;
        dto.EvaFechaEval = persisted.EvaFechaEval;
        dto.EvaUsrEval = persisted.EvaUsrEval;

        VersionFormularioDto? version = await _repo.ObtenerVersionFormularioAsync(persisted.EvaVersionId);
        if (version is null)
            return ServiceResult.BadRequest("La versión del formulario asociada al borrador ya no está disponible.");

        if (!PrepararPayloadHistorico(dto, persisted.EvaDataJson, version.VerJson,
                out string respuestasFormularioJson, out string respuestasPreservadasJson, out string? errorPayload))
            return ServiceResult.BadRequest(errorPayload ?? "El payload contiene propiedades no permitidas.");

        dto.EvaDataJson = respuestasPreservadasJson;
        ServiceResult? normalizacion = NormalizarRespuestaRiesgo(dto);
        if (normalizacion is not null) return normalizacion;
        respuestasPreservadasJson = dto.EvaDataJson;

        string payloadOriginal = dto.EvaDataJson;
        dto.EvaDataJson = respuestasFormularioJson;

        FormularioValidationResult validacion = await _validador.ValidarRespuestasAsync(
            dto.EvaDataJson,
            version.VerJson,
            permitirObligatoriosPendientes: true);
        if (!validacion.Valido)
        {
            dto.EvaDataJson = payloadOriginal;
            return ServiceResult.BadRequest(FormatearErroresValidacion(validacion));
        }

        IReadOnlyDictionary<string, bool> controlPresence =
            CrearContextoPresenciaControles(await _controlsRepository.ListarControlesAsync(dto.EvaId));
        ServiceResult? calculo = await ValidarYCalcularEvaluacionAsync(
            dto,
            version.VerJson,
            version.VerId,
            controlPresence,
            permitirObligatoriosPendientes: validacion.ObligatoriosPendientes.Count > 0);
        if (calculo is not null)
        {
            dto.EvaDataJson = payloadOriginal;
            return calculo;
        }

        dto.EvaDataJson = respuestasPreservadasJson;

        string? errorObsBorradorAct = ValidarObservacionesEvaluacion(dto);
        if (errorObsBorradorAct is not null) return ServiceResult.BadRequest(errorObsBorradorAct);

        try
        {
            bool updated = await _repo.ActualizarEvaluacionAsync(dto, usuarioId, ip);
            if (updated)
            {
                await PersistirObservacionesDesdeEvaluacionAsync(dto.EvaId, dto, usuarioId, ip);
            }
            return updated ? ServiceResult.Ok("Borrador actualizado.") : ServiceResult.NotFound($"No se encontró la evaluación con ID {dto.EvaId}.");
        }
        catch (DBConcurrencyException)
        {
            return new ServiceResult(false, "La evaluación fue modificada por otra operación. Recargue e intente nuevamente.", 409);
        }
        catch (InvalidOperationException ex)
        {
            return ServiceResult.BadRequest(ex.Message);
        }
    }

    private static string? ValidarObservacionesEvaluacion(EvaluacionRiesgoDto dto)
    {
        if (dto.ActualizarObservacionesArea)
        {
            if (dto.EvaObservacionesArea?.Length > 2000) return "Las Observaciones del Área no pueden exceder 2000 caracteres.";
            if (dto.EvaObservacionesArea is not null && TextoVisibleUtf8Normalizer.ContieneMojibake(dto.EvaObservacionesArea))
                return "Las Observaciones del Área contienen caracteres de codificación inválidos.";
        }
        if (dto.ActualizarObservacionesUgr)
        {
            if (dto.EvaObservacionesUgr?.Length > 2000) return "Las Observaciones UGR no pueden exceder 2000 caracteres.";
            if (dto.EvaObservacionesUgr is not null && TextoVisibleUtf8Normalizer.ContieneMojibake(dto.EvaObservacionesUgr))
                return "Las Observaciones UGR contienen caracteres de codificación inválidos.";
        }
        return null;
    }

    private async Task PersistirObservacionesDesdeEvaluacionAsync(long evaluacionId, EvaluacionRiesgoDto dto, long usuarioId, string? ip)
    {
        if (_monitoreoRepository is null) return;
        if (dto.ActualizarObservacionesArea)
        {
            string? textoArea = string.IsNullOrWhiteSpace(dto.EvaObservacionesArea)
                ? null
                : TextoVisibleUtf8Normalizer.Normalizar(dto.EvaObservacionesArea.Trim());
            await _monitoreoRepository.GuardarObservacionDesdeEvaluacionAsync(evaluacionId, true, textoArea, usuarioId, ip);
        }
        if (dto.ActualizarObservacionesUgr)
        {
            string? textoUgr = string.IsNullOrWhiteSpace(dto.EvaObservacionesUgr)
                ? null
                : TextoVisibleUtf8Normalizer.Normalizar(dto.EvaObservacionesUgr.Trim());
            await _monitoreoRepository.GuardarObservacionDesdeEvaluacionAsync(evaluacionId, false, textoUgr, usuarioId, ip);
        }
    }

    private static bool PrepararPayloadHistorico(
        EvaluacionRiesgoDto dto,
        string jsonPersistido,
        string definicionFormulario,
        out string respuestasFormularioJson,
        out string respuestasPreservadasJson,
        out string? error)
    {
        respuestasFormularioJson = "{}";
        respuestasPreservadasJson = "{}";
        error = null;

        try
        {
            JsonObject persistidas = JsonNode.Parse(string.IsNullOrWhiteSpace(jsonPersistido) ? "{}" : jsonPersistido) as JsonObject
                ?? throw new JsonException("Las respuestas persistidas deben ser un objeto JSON.");
            JsonObject recibidas = JsonNode.Parse(string.IsNullOrWhiteSpace(dto.EvaDataJson) ? "{}" : dto.EvaDataJson) as JsonObject
                ?? throw new JsonException("Las respuestas recibidas deben ser un objeto JSON.");
            using JsonDocument definicion = JsonDocument.Parse(definicionFormulario);
            HashSet<string> camposFormulario = ObtenerClavesFormulario(definicion.RootElement);
            var formulario = new JsonObject();
            JsonObject combinado = (JsonObject)persistidas.DeepClone();

            foreach ((string clave, JsonNode? valor) in recibidas)
            {
                if (camposFormulario.Contains(clave))
                {
                    formulario[clave] = valor?.DeepClone();
                    string clavePersistida = combinado.Select(prop => prop.Key)
                        .FirstOrDefault(prop => string.Equals(prop, clave, StringComparison.OrdinalIgnoreCase)) ?? clave;
                    combinado[clavePersistida] = valor?.DeepClone();
                    continue;
                }

                KeyValuePair<string, JsonNode?> previa = persistidas.FirstOrDefault(prop =>
                    string.Equals(prop.Key, clave, StringComparison.OrdinalIgnoreCase));
                if (previa.Key is null || !JsonNode.DeepEquals(previa.Value, valor))
                {
                    error = $"La propiedad '{clave}' no está definida como campo editable y no puede agregarse ni modificarse.";
                    return false;
                }
            }

            // Un campo editable omitido por una versión antigua del cliente conserva su valor previo.
            foreach ((string clave, JsonNode? valor) in persistidas)
            {
                if (camposFormulario.Contains(clave) && !recibidas.Any(prop =>
                        string.Equals(prop.Key, clave, StringComparison.OrdinalIgnoreCase)))
                {
                    formulario[clave] = valor?.DeepClone();
                    combinado[clave] = valor?.DeepClone();
                }
            }

            respuestasFormularioJson = formulario.ToJsonString();
            respuestasPreservadasJson = combinado.ToJsonString();
            return true;
        }
        catch (JsonException)
        {
            error = "Las respuestas de la evaluación no contienen objetos JSON válidos.";
            return false;
        }
    }

    private static HashSet<string> ObtenerClavesFormulario(JsonElement definicion)
    {
        var claves = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (definicion.ValueKind != JsonValueKind.Object)
            return claves;

        JsonElement root = definicion;
        if (root.TryGetProperty("definicionFormulario", out JsonElement nested)
            && nested.ValueKind == JsonValueKind.Object)
        {
            root = nested;
        }

        if (!root.TryGetProperty("secciones", out JsonElement secciones)
            || secciones.ValueKind != JsonValueKind.Array)
            return claves;

        foreach (JsonElement seccion in secciones.EnumerateArray())
        {
            if (seccion.ValueKind != JsonValueKind.Object
                || !seccion.TryGetProperty("campos", out JsonElement campos)
                || campos.ValueKind != JsonValueKind.Array)
                continue;

            foreach (JsonElement campo in campos.EnumerateArray())
            {
                if (campo.ValueKind != JsonValueKind.Object) continue;
                foreach (string nombre in new[] { "clave", "rutaDatos", "identificador", "id" })
                {
                    if (campo.TryGetProperty(nombre, out JsonElement valor)
                        && valor.ValueKind == JsonValueKind.String
                        && !string.IsNullOrWhiteSpace(valor.GetString()))
                        claves.Add(valor.GetString()!);
                }
            }
        }

        return claves;
    }

    private static string FormatearErroresValidacion(FormularioValidationResult validacion)
    {
        var errores = validacion.Errores.Select(error => $"Campo '{error.Campo}': {error.Mensaje}");
        return "Error de validación de respuestas:\n" + string.Join("\n", errores);
    }

    public async Task<ServiceResult<CalculoPreviewEvaluacionDto>> PrevisualizarCalculoEvaluacionAsync(EvaluacionRiesgoDto dto)
    {
        VersionFormularioDto? version = await _repo.ObtenerVersionFormularioAsync(dto.EvaVersionId);
        if (version is null)
            return ServiceResult<CalculoPreviewEvaluacionDto>.BadRequest("La versión seleccionada no existe.");

        if (dto.EvaId > 0)
        {
            EvaluacionRiesgoDto? persisted = await _repo.ObtenerEvaluacionAsync(dto.EvaId);
            if (persisted is null)
                return ServiceResult<CalculoPreviewEvaluacionDto>.NotFound("No se encontró la evaluación para previsualizar el cálculo.");
            if (persisted.EvaVersionId != dto.EvaVersionId || persisted.EvaRiesgoId != dto.EvaRiesgoId)
                return ServiceResult<CalculoPreviewEvaluacionDto>.BadRequest("La identidad o versión de la evaluación no coincide con la persistida.");
        }

        FormularioValidationResult validacion = await _validador.ValidarRespuestasAsync(
            dto.EvaDataJson,
            version.VerJson,
            permitirObligatoriosPendientes: true);
        if (!validacion.Valido)
            return ServiceResult<CalculoPreviewEvaluacionDto>.BadRequest(FormatearErroresValidacion(validacion));

        IReadOnlyDictionary<string, bool> presence = dto.EvaId > 0
            ? CrearContextoPresenciaControles(await _controlsRepository.ListarControlesAsync(dto.EvaId))
            : CrearContextoPresenciaControles(Array.Empty<ControlRiesgoDto>());
        var copy = new EvaluacionRiesgoDto
        {
            EvaId = dto.EvaId,
            EvaRiesgoId = dto.EvaRiesgoId,
            EvaVersionId = dto.EvaVersionId,
            EvaDataJson = dto.EvaDataJson,
            EvaEstado = "BORRADOR"
        };
        var calculosPendientes = new List<string>();
        ServiceResult? calculo = await ValidarYCalcularEvaluacionAsync(
            copy,
            version.VerJson,
            version.VerId,
            presence,
            permitirObligatoriosPendientes: true,
            calculosPendientes: calculosPendientes);
        if (calculo is not null)
            return new ServiceResult<CalculoPreviewEvaluacionDto>(false, null, calculo.Message, calculo.StatusCode);

        return ServiceResult<CalculoPreviewEvaluacionDto>.Ok(new(
            validacion.ObligatoriosPendientes.Count == 0 && calculosPendientes.Count == 0,
            copy.EvaDataCalcJson,
            copy.EvaVri,
            copy.EvaEtp,
            copy.EvaVrr,
            validacion.ObligatoriosPendientes,
            calculosPendientes));
    }

    public async Task<ServiceResult> TransicionarEstadoEvaluacionAsync(
        long evaId,
        string nuevoEstado,
        string? motivo,
        long usuarioId,
        string? ip)
    {
        EvaluacionRiesgoDto? evaluacion = await _repo.ObtenerEvaluacionAsync(evaId);
        if (evaluacion is null)
        {
            return ServiceResult.NotFound($"No se encontró la evaluación ID {evaId}.");
        }

        string actual = evaluacion.EvaEstado.ToUpperInvariant();
        string nuevo = nuevoEstado.Trim().ToUpperInvariant();
        bool permitida = EvaluacionWorkflow.EsTransicionPermitida(actual, nuevo);

        if (!permitida)
        {
            return ServiceResult.BadRequest($"Transición inválida: no se permite pasar de '{actual}' a '{nuevo}'.");
        }

        bool actualizado = await _repo.TransicionarEstadoEvaluacionAsync(
            evaId,
            nuevo,
            motivo,
            usuarioId,
            ip);

        return actualizado
            ? ServiceResult.Ok($"Transición a '{nuevo}' realizada exitosamente.")
            : ServiceResult.BadRequest("No se pudo realizar la transición de estado.");
    }

    public async Task<ServiceResult<List<FlujoEvaluacionDto>>> ObtenerFlujosEvaluacionAsync(long evaId) =>
        ServiceResult<List<FlujoEvaluacionDto>>.Ok(await _repo.ObtenerFlujosEvaluacionAsync(evaId));

    public async Task<ServiceResult<TransicionesEvaluacionDto>> ObtenerTransicionesEvaluacionAsync(long evaId)
    {
        EvaluacionRiesgoDto? evaluacion = await _repo.ObtenerEvaluacionAsync(evaId);
        if (evaluacion is null)
            return ServiceResult<TransicionesEvaluacionDto>.NotFound($"No se encontró la evaluación ID {evaId}.");

        string estadoActual = evaluacion.EvaEstado.Trim().ToUpperInvariant();
        return ServiceResult<TransicionesEvaluacionDto>.Ok(new(
            estadoActual,
            EvaluacionWorkflow.ObtenerDestinosPermitidos(estadoActual)));
    }

    public async Task<ServiceResult<EvidenciaDto>> CargarArchivoEvidenciaFisicaAsync(IFormFile archivo, long usuarioId)
    {
        var validationError = FileUploadPolicyValidator.Validate(archivo, FileUploadPolicies.Evidence());
        if (validationError is not null)
            return ServiceResult<EvidenciaDto>.BadRequest(validationError);

        string nombreOriginal = Path.GetFileName(archivo.FileName);
        string extension = Path.GetExtension(nombreOriginal).ToLowerInvariant();
        string uploadsPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "App_Data", "Evidencias");
        Directory.CreateDirectory(uploadsPath);
        string nombreFisico = $"{Guid.NewGuid()}{extension}";
        string? rutaCompleta = FileUploadPolicyValidator.ResolveSafePath(uploadsPath, nombreFisico);
        if (rutaCompleta is null)
            return ServiceResult<EvidenciaDto>.BadRequest("No se pudo resolver una ruta segura para guardar la evidencia.");

        string rutaRelativa = Path.Combine("App_Data", "Evidencias", nombreFisico);
        var journal = new DurableFileOperationJournal(uploadsPath);
        DurableFileOperationJournal.Lease? operation = null;
        try
        {
            operation = await journal.BeginAsync(
                DurableFileOperationType.MatrixEvidenceUpload,
                nombreFisico,
                rutaRelativa);

            await using (var stream = new FileStream(operation.PendingPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, FileOptions.WriteThrough))
            {
                await archivo.CopyToAsync(stream);
                stream.Flush(flushToDisk: true);
            }

            string hash;
            using (var sha = SHA256.Create())
            await using (var stream = File.OpenRead(operation.PendingPath))
            {
                hash = Convert.ToHexString(await sha.ComputeHashAsync(stream)).ToLowerInvariant();
            }

            var dto = new EvidenciaRegistroDto
            {
                EviNombreArchivo = archivo.FileName,
                EviExtension = extension.TrimStart('.'),
                EviTamano = archivo.Length,
                EviHash = hash,
                EviRuta = rutaRelativa,
                EviUsrCreacion = usuarioId
            };

            long id = await _repo.RegistrarEvidenciaFisicaAsync(dto, usuarioId);
            if (File.Exists(operation.TargetPath))
                throw new IOException("The generated evidence path is already occupied.");
            File.Move(operation.PendingPath, operation.TargetPath);
            await operation.CompleteAsync();

            EvidenciaDto? evidencia = await _repo.ObtenerEvidenciaFisicaAsync(id);
            return evidencia is null
                ? new ServiceResult<EvidenciaDto>(false, null, "La evidencia fue registrada pero no pudo recuperarse.", 500)
                : ServiceResult<EvidenciaDto>.Ok(evidencia, "Evidencia cargada correctamente.");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.TraceError("No se pudo cargar la evidencia física para el usuario {0} ({1}).", usuarioId, ex.GetType().Name);
            // Leave the flushed journal and pending payload for Oracle-backed recovery.
            return new ServiceResult<EvidenciaDto>(false, null, "No se pudo cargar la evidencia.", 500);
        }
        finally
        {
            if (operation is not null)
                await operation.DisposeAsync();
        }
    }
    public async Task<ServiceResult<EvidenciaDto>> ObtenerEvidenciaFisicaAsync(long evidenciaId)
    {
        EvidenciaDto? evidencia = await _repo.ObtenerEvidenciaFisicaAsync(evidenciaId);
        return evidencia is null
            ? ServiceResult<EvidenciaDto>.NotFound($"No se encontró la evidencia con ID {evidenciaId}.")
            : ServiceResult<EvidenciaDto>.Ok(evidencia);
    }

    public async Task<ServiceResult<EvidenciaDescargaDto>> DescargarEvidenciaFisicaAsync(long evidenciaId)
    {
        if (evidenciaId <= 0)
            return ServiceResult<EvidenciaDescargaDto>.BadRequest("El identificador de la evidencia debe ser válido.");

        EvidenciaDto? evidencia = await _repo.ObtenerEvidenciaFisicaAsync(evidenciaId);
        if (evidencia is null)
            return ServiceResult<EvidenciaDescargaDto>.NotFound($"No se encontró la evidencia con ID {evidenciaId}.");

        string uploadsPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "App_Data", "Evidencias");
        string nombreFisico = Path.GetFileName(evidencia.EviRuta ?? string.Empty);
        if (string.IsNullOrWhiteSpace(nombreFisico))
            return ServiceResult<EvidenciaDescargaDto>.NotFound("La evidencia no posee un archivo físico asociado.");

        string? rutaCompleta = FileUploadPolicyValidator.ResolveSafePath(uploadsPath, nombreFisico);
        if (rutaCompleta is null || !File.Exists(rutaCompleta))
            return ServiceResult<EvidenciaDescargaDto>.NotFound("El archivo físico de la evidencia solicitada no está disponible.");

        string nombreDescarga = Path.GetFileName(evidencia.EviNombreArchivo);
        if (string.IsNullOrWhiteSpace(nombreDescarga))
            nombreDescarga = nombreFisico;

        byte[] contenido = await File.ReadAllBytesAsync(rutaCompleta);
        return ServiceResult<EvidenciaDescargaDto>.Ok(new EvidenciaDescargaDto
        {
            NombreArchivo = nombreDescarga,
            ContentType = ResolverMimeEvidencia(evidencia.EviExtension, nombreDescarga),
            Contenido = contenido
        });
    }

    private static string ResolverMimeEvidencia(string? extension, string nombreArchivo)
    {
        string ext = (string.IsNullOrWhiteSpace(extension) ? Path.GetExtension(nombreArchivo) : extension)
            .Trim().TrimStart('.').ToLowerInvariant();
        return ext switch
        {
            "pdf" => "application/pdf",
            "png" => "image/png",
            "jpg" or "jpeg" => "image/jpeg",
            "webp" => "image/webp",
            "gif" => "image/gif",
            "xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            "xls" => "application/vnd.ms-excel",
            "docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            "doc" => "application/msword",
            "csv" => "text/csv",
            "txt" => "text/plain",
            _ => "application/octet-stream"
        };
    }

    public async Task<ServiceResult> VincularEvidenciaAsync(VincularEvidenciaDto dto, long usuarioId, string? ip)
    {
        if (dto.EvidenciaId <= 0 || dto.EntidadId <= 0)
            return ServiceResult.BadRequest("La evidencia y la entidad destino son obligatorias.");

        try
        {
            return ResponderVinculo(await _repo.VincularEvidenciaAsync(dto, usuarioId, ip));
        }
        catch (KeyNotFoundException ex)
        {
            return ServiceResult.NotFound(ex.Message);
        }
        catch (InvalidOperationException ex)
        {
            return ServiceResult.BadRequest(ex.Message);
        }
    }

    public async Task<ServiceResult> DesvincularEvidenciaAsync(DesvincularEvidenciaDto dto, long usuarioId, string? ip)
    {
        if (dto.EvidenciaId <= 0 || dto.EntidadId <= 0)
            return ServiceResult.BadRequest("La evidencia y la entidad destino son obligatorias.");
        try
        {
            return await _repo.DesvincularEvidenciaAsync(dto, usuarioId, ip)
                ? ServiceResult.Ok("Evidencia desvinculada; el archivo se conserva para otros vínculos o eliminación segura si queda huérfano.")
                : ServiceResult.NotFound("No existe el vínculo de evidencia indicado.");
        }
        catch (InvalidOperationException ex) { return ServiceResult.BadRequest(ex.Message); }
    }

    public async Task<ServiceResult> EliminarEvidenciaAsync(long evidenciaId, long usuarioId, string? ip)
    {
        EvidenciaDto? evidencia = await _repo.ObtenerEvidenciaFisicaAsync(evidenciaId);
        if (evidencia is null)
        {
            return ServiceResult.Ok("La evidencia no existe o ya fue eliminada.");
        }

        DurableFileOperationJournal.Lease? operation = null;
        string raizEvidencias = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "App_Data", "Evidencias"));
        string? rutaEnCuarentena = null;
        Func<Task<bool>> prepararEliminacionArchivo = async () =>
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(evidencia.EviRuta))
                {
                    string ruta = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, evidencia.EviRuta));
                    string prefijoRaiz = raizEvidencias.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                    if (!ruta.StartsWith(prefijoRaiz, StringComparison.OrdinalIgnoreCase))
                        return false;

                    string rutaRelativa = Path.GetRelativePath(raizEvidencias, ruta);
                    operation = await new DurableFileOperationJournal(raizEvidencias).BeginAsync(
                        DurableFileOperationType.MatrixEvidenceDelete,
                        rutaRelativa,
                        evidencia.EviRuta,
                        evidenciaId,
                        File.Exists(ruta));
                    rutaEnCuarentena = operation.PendingPath;
                    if (File.Exists(ruta))
                    {
                        File.Move(ruta, rutaEnCuarentena);
                    }
                }
                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("No se pudo poner en cuarentena la evidencia {0} antes del commit Oracle ({1}).", evidenciaId, ex.GetType().Name);
                return false;
            }
        };

        ResultadoEliminacionEvidencia resultado;
        try
        {
            resultado = await _repo.EliminarEvidenciaSeguraAsync(
                evidenciaId,
                prepararEliminacionArchivo,
                usuarioId,
                ip);
        }
        catch (Exception ex)
        {
            if (operation is not null)
                await operation.DisposeAsync();
            System.Diagnostics.Trace.TraceError("Falló la eliminación de evidencia {0}; el journal durable resolverá el estado Oracle al recuperarse ({1}).", evidenciaId, ex.GetType().Name);
            return new ServiceResult(false, "No se pudo eliminar la evidencia.", 500);
        }

        if (resultado == ResultadoEliminacionEvidencia.Exito && rutaEnCuarentena is not null)
        {
            try
            {
                File.Delete(rutaEnCuarentena);
                rutaEnCuarentena = null;
                if (operation is not null)
                    await operation.CompleteAsync();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("La evidencia {0} se eliminó de Oracle, pero su archivo en cuarentena requiere limpieza ({1}).", evidenciaId, ex.GetType().Name);
            }
        }

        if (operation is not null)
            await operation.DisposeAsync();

        switch (resultado)
        {
            case ResultadoEliminacionEvidencia.Exito:
                await _auditoriaRepo.RegistrarAsync(
                    "RL_MR_EVIDENCIAS",
                    evidenciaId.ToString(),
                    "DELETE",
                    $"Eliminación física exitosa de {evidencia.EviNombreArchivo}.",
                    null,
                    usuarioId,
                    null,
                    ip,
                    "MatricesRiesgos");
                return ServiceResult.Ok("Evidencia eliminada correctamente.");
            case ResultadoEliminacionEvidencia.NoExiste:
                return ServiceResult.Ok("La evidencia no existe o ya fue eliminada.");
            case ResultadoEliminacionEvidencia.TieneVinculos:
                return ServiceResult.BadRequest("La evidencia tiene vínculos activos y no puede eliminarse.");
            case ResultadoEliminacionEvidencia.FalloDisco:
                return ServiceResult.BadRequest("Falló la eliminación física; el registro Oracle se mantiene.");
            case ResultadoEliminacionEvidencia.FalloCommit:
                await _auditoriaRepo.RegistrarAsync(
                    "RL_MR_EVIDENCIAS",
                    evidenciaId.ToString(),
                    "ERROR_COMPENSACION_EVIDENCIA",
                    $"Falló la confirmación Oracle al eliminar {evidencia.EviNombreArchivo}; la reconciliación durable resolverá el archivo según el estado persistido.",
                    null,
                    usuarioId,
                    null,
                    ip,
                    "MatricesRiesgos");
                return new ServiceResult(false, "Falló la confirmación Oracle al eliminar la evidencia.", 500);
            default:
                return ServiceResult.BadRequest("Resultado de eliminación desconocido.");
        }
    }

    public async Task<ServiceResult<FamiliaPredeterminadaDto>> ObtenerFamiliaPredeterminadaAsync()
    {
        FamiliaPredeterminadaDto? familia = await _repo.ObtenerFamiliaPredeterminadaAsync();
        return ServiceResult<FamiliaPredeterminadaDto>.Ok(familia ?? new FamiliaPredeterminadaDto());
    }

    public async Task<ServiceResult> EstablecerFamiliaPredeterminadaAsync(long famId, long usuarioId, string? ip)
    {
        if (famId <= 0)
        {
            return ServiceResult.BadRequest("El ID de familia especificado es inválido.");
        }

        ResultadoFamiliaPredeterminada resultado = await _repo.EstablecerFamiliaPredeterminadaAsync(famId, usuarioId, ip);
        return resultado switch
        {
            ResultadoFamiliaPredeterminada.Exito => ServiceResult.Ok("Familia de formulario predeterminada establecida exitosamente."),
            ResultadoFamiliaPredeterminada.NoExiste => ServiceResult.NotFound($"No se encontró la familia de formulario con ID {famId}."),
            ResultadoFamiliaPredeterminada.Conflicto => ServiceResult.Conflict("La familia predeterminada cambió concurrentemente. Intente nuevamente."),
            ResultadoFamiliaPredeterminada.Inactiva or ResultadoFamiliaPredeterminada.SinVersionVigente => ServiceResult.BadRequest(
                "La familia debe estar activa y contar con una versión publicada y vigente antes de establecerla como predeterminada."),
            _ => ServiceResult.BadRequest("No se pudo establecer la familia predeterminada.")
        };
    }

    public async Task<ServiceResult<ReporteMatricesPaginadoDto>> ObtenerConsolidadoPaginadoAsync(FiltroReporteMatricesDto filtro)
    {
        ReporteMatricesPaginadoDto resultado = await _repo.ObtenerConsolidadoPaginadoAsync(filtro);
        return ServiceResult<ReporteMatricesPaginadoDto>.Ok(resultado);
    }

    public async Task<ServiceResult<IReadOnlyList<RiesgoReporteFilaDto>>> ObtenerConsolidadoParaExportacionAsync(FiltroReporteMatricesDto filtro)
    {
        IReadOnlyList<RiesgoReporteFilaDto> filas = await _repo.ObtenerConsolidadoParaExportacionAsync(filtro);
        return ServiceResult<IReadOnlyList<RiesgoReporteFilaDto>>.Ok(filas);
    }

    public async Task<ServiceResult<MetodologiaFormularioDto>> ObtenerMetodologiaDinamicaVigenteAsync()
    {
        FamiliaPredeterminadaDto? predeterminada = await _repo.ObtenerFamiliaPredeterminadaAsync();
        if (predeterminada is null
            || !predeterminada.Configurada
            || !predeterminada.TieneVersionVigente
            || !predeterminada.VersionVigenteId.HasValue)
        {
            return ServiceResult<MetodologiaFormularioDto>.NotFound(
                "No existe una familia de formulario predeterminada con version publicada y vigente.");
        }

        MetodologiaFormularioDto? metodologia = await _repo.ObtenerMetodologiaDinamicaPorVersionAsync(
            predeterminada.VersionVigenteId.Value);
        return metodologia is null
            ? ServiceResult<MetodologiaFormularioDto>.NotFound("No existe una metodología dinámica publicada y vigente.")
            : ServiceResult<MetodologiaFormularioDto>.Ok(metodologia);
    }

    public async Task<ServiceResult<MetodologiaFormularioDto>> ObtenerMetodologiaDinamicaPorVersionAsync(long versionId)
    {
        MetodologiaFormularioDto? metodologia = await _repo.ObtenerMetodologiaDinamicaPorVersionAsync(versionId);
        return metodologia is null
            ? ServiceResult<MetodologiaFormularioDto>.NotFound($"No existe una metodología dinámica para la versión ID {versionId}.")
            : ServiceResult<MetodologiaFormularioDto>.Ok(metodologia);
    }

    private async Task<ServiceResult?> ValidarYCalcularEvaluacionAsync(
        EvaluacionRiesgoDto dto,
        string definicionFormulario,
        long versionFormularioId,
        IReadOnlyDictionary<string, bool>? controlPresence = null,
        bool permitirObligatoriosPendientes = false,
        ICollection<string>? calculosPendientes = null)
    {
        ServiceResult? validacionRespuesta = NormalizarRespuestaRiesgo(dto, permitirObligatoriosPendientes);
        if (validacionRespuesta is not null)
        {
            return validacionRespuesta;
        }

        var validacion = await _validador.ValidarRespuestasAsync(
            dto.EvaDataJson,
            definicionFormulario,
            permitirObligatoriosPendientes);
        if (!validacion.Valido)
        {
            var errores = new List<string>();
            foreach (var error in validacion.Errores)
            {
                errores.Add($"Campo '{error.Campo}': {error.Mensaje}");
            }
            return ServiceResult.BadRequest("Error de validación de respuestas:\n" + string.Join("\n", errores));
        }

        {
            try
            {
                GovernedCalculationResult governed = await _versionedRuntime.CalculateAsync(
                    versionFormularioId, definicionFormulario, dto.EvaDataJson, controlPresence,
                    loadRiskMasterName: () => VersionedCalculationRuntimeService.LoadRiskMasterNameAsync(_riskRepository, dto.EvaRiesgoId),
                    allowPendingDependencies: permitirObligatoriosPendientes);
                if (governed.IsGoverned)
                {
                    FormulaEvaluationResult calculation = governed.Evaluation!;
                    if (!calculation.Success)
                        return ServiceResult.BadRequest("Error de cálculo gobernado: " + string.Join("; ", calculation.Errors.Select(error => error.Code.ToString())));
                    dto.EvaDataCalcJson = JsonSerializer.Serialize(calculation.Values);
                    dto.EvaVri = ObtenerEnteroCalculadoCanonico(calculation.Values, definicionFormulario, 12, "valor_riesgo_inherente", "vri", "vri_calculado");
                    dto.EvaEtp = ObtenerDecimalCalculadoCanonico(calculation.Values, definicionFormulario, 33, "efectividad_total_ponderada", "etp", "etp_calculado");
                    dto.EvaVrr = ObtenerEnteroCalculadoCanonico(calculation.Values, definicionFormulario, 37, "valor_riesgo_residual", "vrr", "vrr_calculado");
                    if (calculosPendientes is not null)
                        foreach (string pendingField in calculation.PendingFields) calculosPendientes.Add(pendingField);
                    return null;
                }
            }
            catch (FormulaRuntimeException ex)
            {
                return ServiceResult.BadRequest("Runtime gobernado inválido: " + ex.Code);
            }
            catch (InvalidOperationException ex)
            {
                return ServiceResult.BadRequest("Runtime gobernado inválido: " + ex.Message);
            }
        }

        // Clasificación explícita por contrato para formularios sin vinculaciones gobernadas:
        // nunca degradar silenciosamente un contrato matemático inválido a SIN_CALCULO,
        // ni imponer frecuencia/impacto inherente a formularios legítimamente sin cálculo.
        EvaluationCalculationClassification contract =
            EvaluationCalculationContractClassifier.Classify(definicionFormulario, hasGovernedBindings: false, answersJson: dto.EvaDataJson);

        if (contract.Mode == EvaluationCalculationMode.Inconsistente)
        {
            return ServiceResult.BadRequest(
                contract.ErrorMessage ?? "La configuración matemática de la versión del formulario es inconsistente.");
        }

        if (contract.Mode == EvaluationCalculationMode.SinCalculo)
        {
            dto.EvaDataCalcJson = "{}";
            dto.EvaVri = null;
            dto.EvaEtp = null;
            dto.EvaVrr = null;
            return null;
        }

        if (contract.Mode == EvaluationCalculationMode.InlineDsl)
        {
            // El motor DSL es autoritativo para definiciones inline históricas sin formula usages.
            // El payload de cálculos recibido del cliente nunca participa en este flujo.
            var motor = new FormulaEngine();
            FormulaEvaluationResult evaluacionFormula = motor.Evaluate(
                definicionFormulario,
                dto.EvaDataJson,
                permitirObligatoriosPendientes);
            if (!evaluacionFormula.Success)
            {
                return ServiceResult.BadRequest(
                    "Error de cálculo: " + string.Join("; ", evaluacionFormula.Errors.Select(e => e.Code.ToString())));
            }

            if (evaluacionFormula.Values.Count == 0
                && !(permitirObligatoriosPendientes && evaluacionFormula.PendingFields.Count > 0))
            {
                return ServiceResult.BadRequest("La definición declara fórmulas inline pero no produjo resultados de cálculo.");
            }

            dto.EvaDataCalcJson = JsonSerializer.Serialize(evaluacionFormula.Values);
            dto.EvaVri = ObtenerEnteroCalculadoCanonico(evaluacionFormula.Values, definicionFormulario, 12, "vri", "vri_calculado");
            dto.EvaEtp = ObtenerDecimalCalculadoCanonico(evaluacionFormula.Values, definicionFormulario, 33, "etp", "etp_calculado");
            dto.EvaVrr = ObtenerEnteroCalculadoCanonico(evaluacionFormula.Values, definicionFormulario, 37, "vrr", "vrr_calculado");
            if (calculosPendientes is not null)
                foreach (string pendingField in evaluacionFormula.PendingFields) calculosPendientes.Add(pendingField);
            return null;
        }

        // Contrato INSTITUCIONAL_LEGACY explícito (declara frecuencia_inherente e impacto_inherente).
        // Preview never feeds missing legacy values into the historical calculator's zero defaults.
        if (permitirObligatoriosPendientes && validacion.ObligatoriosPendientes.Count > 0)
        {
            dto.EvaDataCalcJson = "{}";
            dto.EvaVri = null;
            dto.EvaEtp = null;
            dto.EvaVrr = null;
            return null;
        }

        var variables = ExtraerVariablesCalculo(dto.EvaDataJson);
        var calculo = _calculador.CalcularYValidarRiesgo(
            variables.Frecuencia,
            variables.Impacto,
            variables.Preventivo,
            variables.Detectivo,
            variables.Correctivo,
            variables.FrecuenciaResidual,
            variables.ImpactoResidual);

        if (!calculo.Success || calculo.Data is null)
        {
            return ServiceResult.BadRequest(calculo.Message ?? "No fue posible calcular la evaluación.");
        }

        dto.EvaVri = calculo.Data.Vri;
        dto.EvaEtp = calculo.Data.Etp;
        dto.EvaVrr = calculo.Data.Vrr;
        dto.EvaDataCalcJson = JsonSerializer.Serialize(calculo.Data);
        return null;
    }

    private static IReadOnlyDictionary<string, bool> CrearContextoPresenciaControles(IReadOnlyList<ControlRiesgoDto> controls) =>
        new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase)
        {
            [InstitutionalCalculationContextKeys.PreventiveControl] = controls.Any(control => control.ConTipo.Equals("PREVENTIVO", StringComparison.OrdinalIgnoreCase)),
            [InstitutionalCalculationContextKeys.DetectiveControl] = controls.Any(control => control.ConTipo.Equals("DETECTIVO", StringComparison.OrdinalIgnoreCase)),
            [InstitutionalCalculationContextKeys.CorrectiveControl] = controls.Any(control => control.ConTipo.Equals("CORRECTIVO", StringComparison.OrdinalIgnoreCase))
        };

    private static ServiceResult? NormalizarRespuestaRiesgo(
        EvaluacionRiesgoDto evaluacion,
        bool permitirObligatoriosPendientes = false)
    {
        if (string.IsNullOrWhiteSpace(evaluacion.EvaDataJson)) return null;

        try
        {
            using JsonDocument document = JsonDocument.Parse(evaluacion.EvaDataJson);
            if (document.RootElement.ValueKind != JsonValueKind.Object) return null;
            Dictionary<string, JsonElement> properties = document.RootElement.EnumerateObject()
                .ToDictionary(property => property.Name, property => property.Value.Clone(), StringComparer.Ordinal);

            foreach (string propName in new[] { "respuesta_riesgo", "respuestaRiesgo" })
            {
                if (properties.TryGetValue(propName, out JsonElement prop))
                {
                    if (prop.ValueKind == JsonValueKind.Null)
                    {
                        continue;
                    }

                    if (prop.ValueKind != JsonValueKind.String)
                    {
                        return ServiceResult.BadRequest($"El campo '{propName}' debe ser una cadena de texto.");
                    }

                    string valor = prop.GetString() ?? string.Empty;
                    if (string.IsNullOrWhiteSpace(valor))
                    {
                        if (permitirObligatoriosPendientes) continue;
                        return ServiceResult.BadRequest($"El campo '{propName}' no puede ser vacío. Valores válidos: EVITAR, MITIGAR, TRANSFERIR, ACEPTAR.");
                    }

                    string canonicalKey;
                    try
                    {
                        canonicalKey = MatrizRiesgosCatalogoCanonico.NormalizarClave("RISK_RESPONSE", valor);
                    }
                    catch (InvalidOperationException)
                    {
                        return ServiceResult.BadRequest($"El valor '{valor}' para '{propName}' no es válido. Los valores canónicos permitidos son: EVITAR, MITIGAR, TRANSFERIR, ACEPTAR.");
                    }
                    properties[propName] = JsonSerializer.Deserialize<JsonElement>(JsonSerializer.Serialize(canonicalKey));
                }
            }

            evaluacion.EvaDataJson = JsonSerializer.Serialize(properties);
        }
        catch (JsonException)
        {
            return ServiceResult.BadRequest("El JSON de respuestas de evaluación no es válido.");
        }

        return null;
    }

    private static int? ObtenerEnteroCalculado(IReadOnlyDictionary<string, object?> valores, params string[] claves)
    {
        foreach (string clave in claves)
            if (valores.TryGetValue(clave, out object? valor) && valor is not null && int.TryParse(Convert.ToString(valor, System.Globalization.CultureInfo.InvariantCulture), out int entero))
                return entero;
        return null;
    }

    private static int? ObtenerEnteroCalculadoCanonico(
        IReadOnlyDictionary<string, object?> valores,
        string definicionFormulario,
        long campoCanonicoId,
        params string[] clavesLegacy)
    {
        string? claveVersion = CampoCanonicoRegistry.ResolverClaveEnVersion(definicionFormulario, campoCanonicoId);
        return claveVersion is null
            ? ObtenerEnteroCalculado(valores, clavesLegacy)
            : ObtenerEnteroCalculado(valores, claveVersion);
    }

    private static decimal? ObtenerDecimalCalculado(IReadOnlyDictionary<string, object?> valores, params string[] claves)
    {
        foreach (string clave in claves)
            if (valores.TryGetValue(clave, out object? valor) && valor is not null && decimal.TryParse(Convert.ToString(valor, System.Globalization.CultureInfo.InvariantCulture), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out decimal numero))
                return numero;
        return null;
    }

    private static decimal? ObtenerDecimalCalculadoCanonico(
        IReadOnlyDictionary<string, object?> valores,
        string definicionFormulario,
        long campoCanonicoId,
        params string[] clavesLegacy)
    {
        string? claveVersion = CampoCanonicoRegistry.ResolverClaveEnVersion(definicionFormulario, campoCanonicoId);
        return claveVersion is null
            ? ObtenerDecimalCalculado(valores, clavesLegacy)
            : ObtenerDecimalCalculado(valores, claveVersion);
    }

    private static ServiceResult ResponderVinculo(bool exito) =>
        exito
            ? ServiceResult.Ok("Evidencia vinculada correctamente.")
            : ServiceResult.BadRequest("No se pudo vincular la evidencia.");

    private static string CalcularHashSha256(string contenido)
    {
        using var sha = SHA256.Create();
        return Convert.ToHexString(sha.ComputeHash(Encoding.UTF8.GetBytes(contenido))).ToLowerInvariant();
    }

    private static VariablesCalculo ExtraerVariablesCalculo(string respuestas)
    {
        using JsonDocument document = JsonDocument.Parse(respuestas);
        JsonElement root = document.RootElement;
        return new VariablesCalculo(
            LeerEntero(root, "frecuencia_inherente"),
            LeerEntero(root, "impacto_inherente"),
            LeerDecimal(root, "controles_preventivo"),
            LeerDecimal(root, "controles_detectivo"),
            LeerDecimal(root, "controles_correctivo"),
            LeerEntero(root, "frecuencia_residual"),
            LeerEntero(root, "impacto_residual"));
    }

    private static int LeerEntero(JsonElement root, string propiedad)
    {
        if (!root.TryGetProperty(propiedad, out JsonElement value)) return 0;
        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int numero)) return numero;
        return value.ValueKind == JsonValueKind.String && int.TryParse(value.GetString(), out numero) ? numero : 0;
    }

    private static decimal LeerDecimal(JsonElement root, string propiedad)
    {
        if (!root.TryGetProperty(propiedad, out JsonElement value)) return 0m;
        if (value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out decimal numero)) return numero;
        return value.ValueKind == JsonValueKind.String && decimal.TryParse(value.GetString(), out numero) ? numero : 0m;
    }

    private sealed record VariablesCalculo(
        int Frecuencia,
        int Impacto,
        decimal Preventivo,
        decimal Detectivo,
        decimal Correctivo,
        int FrecuenciaResidual,
        int ImpactoResidual);
}
