using Microsoft.Extensions.Logging;
using Oracle.ManagedDataAccess.Client;
using RL.API.Features.MatricesRiesgos.Contracts;
using RL.API.Features.MatricesRiesgos.Domain;
using RL.API.Features.MatricesRiesgos.Persistence;
using RL.API.Shared.Results;

namespace RL.API.Features.MatricesRiesgos.Application;

public interface IMatricesRiesgosMonitoreoService
{
    Task<ServiceResult<IReadOnlyList<SenalAlertaDto>>> ListarAlertasAsync(long evaluacionId);
    Task<ServiceResult<long>> CrearAlertaAsync(SenalAlertaGuardarDto dto, long usuarioId, string? ip);
    Task<ServiceResult> ActualizarAlertaAsync(long alertaId, SenalAlertaGuardarDto dto, long usuarioId, string? ip);
    Task<ServiceResult> CambiarEstadoAlertaAsync(long alertaId, SenalAlertaEstadoDto dto, long usuarioId, string? ip);
    Task<ServiceResult<IReadOnlyList<AutomonitoreoDto>>> ListarAutomonitoreoAsync(long evaluacionId);
    Task<ServiceResult<MatrizBloque6Dto>> ObtenerBloque6Async(long evaluacionId, long usuarioId);
    Task<ServiceResult> ActualizarObservacionAsync(long evaluacionId, bool esArea, ObservacionMonitoreoGuardarDto dto, long usuarioId, string? ip);
    Task<ServiceResult> ActualizarMonitoreoControlAsync(long controlId, ControlMonitoreoActualizarDto dto, long usuarioId, string? ip);
    Task<ServiceResult<long>> RegistrarAutomonitoreoAsync(AutomonitoreoGuardarDto dto, long usuarioId, string? ip);
    Task<ServiceResult> ActualizarAutomonitoreoAsync(long monId, AutomonitoreoGuardarDto dto, long usuarioId, string? ip);
    Task<ServiceResult> CambiarEstadoAutomonitoreoAsync(long monId, AutomonitoreoEstadoDto dto, long usuarioId, string? ip);
    Task<ServiceResult<ResumenMatricesOperativoDto>> ObtenerResumenOperativoAsync();
}

public sealed class MatricesRiesgosMonitoreoService : IMatricesRiesgosMonitoreoService
{
    public const int IndicadorAlertaMaxLength = 2000;
    public const int ResultadoAutomonitoreoMaxLength = 2000;
    private static readonly HashSet<string> EstadosAlerta = new(StringComparer.OrdinalIgnoreCase) { "ACTIVO", "INACTIVO" };
    private readonly IMatricesRiesgosMonitoreoRepository _repo;
    private readonly ILogger<MatricesRiesgosMonitoreoService>? _logger;

    public MatricesRiesgosMonitoreoService(
        IMatricesRiesgosMonitoreoRepository repo,
        ILogger<MatricesRiesgosMonitoreoService>? logger = null)
    {
        _repo = repo;
        _logger = logger;
    }

    public async Task<ServiceResult<IReadOnlyList<SenalAlertaDto>>> ListarAlertasAsync(long evaluacionId) =>
        evaluacionId <= 0
            ? ServiceResult<IReadOnlyList<SenalAlertaDto>>.BadRequest("La evaluación es obligatoria.")
            : ServiceResult<IReadOnlyList<SenalAlertaDto>>.Ok(await _repo.ListarAlertasAsync(evaluacionId));

    public async Task<ServiceResult<long>> CrearAlertaAsync(SenalAlertaGuardarDto dto, long usuarioId, string? ip)
    {
        string? error = ValidarAlerta(dto);
        if (error is not null) return ServiceResult<long>.BadRequest(error);
        dto.AleCodigo = dto.AleCodigo.Trim();
        dto.AleIndicador = TextoVisibleUtf8Normalizer.Normalizar(dto.AleIndicador.Trim());
        if (dto.AleIndicador.Length > IndicadorAlertaMaxLength)
            return ServiceResult<long>.BadRequest($"El indicador debe contener entre 1 y {IndicadorAlertaMaxLength} caracteres.");
        try
        {
            return ServiceResult<long>.Ok(await _repo.CrearAlertaAsync(dto, usuarioId, ip), "Señal de alerta creada correctamente.");
        }
        catch (InvalidOperationException ex)
        {
            return ServiceResult<long>.BadRequest(ex.Message);
        }
        catch (OracleException ex)
        {
            return MapearErrorOracle(ex, "crear la señal de alerta", "Ya existe una señal de alerta con el mismo código para esta evaluación.");
        }
    }

    public async Task<ServiceResult> ActualizarAlertaAsync(long alertaId, SenalAlertaGuardarDto dto, long usuarioId, string? ip)
    {
        if (alertaId <= 0) return ServiceResult.BadRequest("El ID de la alerta es obligatorio.");
        string? error = ValidarAlerta(dto);
        if (error is not null) return ServiceResult.BadRequest(error);
        dto.AleCodigo = dto.AleCodigo.Trim();
        dto.AleIndicador = TextoVisibleUtf8Normalizer.Normalizar(dto.AleIndicador.Trim());
        if (dto.AleIndicador.Length > IndicadorAlertaMaxLength)
            return ServiceResult.BadRequest($"El indicador debe contener entre 1 y {IndicadorAlertaMaxLength} caracteres.");
        try
        {
            bool actualizado = await _repo.ActualizarAlertaAsync(alertaId, dto, usuarioId, ip);
            return actualizado ? ServiceResult.Ok("Señal de alerta actualizada correctamente.") : ServiceResult.NotFound("La señal de alerta no existe.");
        }
        catch (InvalidOperationException ex)
        {
            return ServiceResult.BadRequest(ex.Message);
        }
        catch (OracleException ex)
        {
            var mapped = MapearErrorOracle(ex, "actualizar la señal de alerta", "Ya existe una señal de alerta con el mismo código para esta evaluación.");
            return new ServiceResult(false, mapped.Message, mapped.StatusCode);
        }
    }

    public async Task<ServiceResult> CambiarEstadoAlertaAsync(long alertaId, SenalAlertaEstadoDto dto, long usuarioId, string? ip)
    {
        if (alertaId <= 0) return ServiceResult.BadRequest("El ID de la alerta es obligatorio.");
        string estado = dto.AleEstado?.Trim() ?? string.Empty;
        if (!EstadosAlerta.Contains(estado)) return ServiceResult.BadRequest("El estado de alerta debe ser ACTIVO o INACTIVO.");
        bool actualizado = await _repo.CambiarEstadoAlertaAsync(alertaId, estado, usuarioId, ip);
        return actualizado ? ServiceResult.Ok("Estado de alerta actualizado.") : ServiceResult.NotFound("La alerta no existe.");
    }

    public async Task<ServiceResult<IReadOnlyList<AutomonitoreoDto>>> ListarAutomonitoreoAsync(long evaluacionId)
    {
        if (evaluacionId <= 0) return ServiceResult<IReadOnlyList<AutomonitoreoDto>>.BadRequest("La evaluación es obligatoria.");
        IReadOnlyList<AutomonitoreoDto> records = await _repo.ListarAutomonitoreoAsync(evaluacionId);
        foreach (AutomonitoreoDto record in records)
        {
            record.MonEstadoRiesgo = ResolverEtiquetaLecturaAutomonitoreo("MONITORING_RISK_STATUS", record.MonEstadoRiesgo);
            record.MonEstadoContr = ResolverEtiquetaLecturaAutomonitoreo("MONITORING_CONTROL_STATUS", record.MonEstadoContr);
        }
        return ServiceResult<IReadOnlyList<AutomonitoreoDto>>.Ok(records);
    }

    public async Task<ServiceResult<MatrizBloque6Dto>> ObtenerBloque6Async(long evaluacionId, long usuarioId) =>
        evaluacionId <= 0 || usuarioId <= 0
            ? ServiceResult<MatrizBloque6Dto>.BadRequest("La evaluación y el usuario son obligatorios.")
            : ServiceResult<MatrizBloque6Dto>.Ok(await _repo.ObtenerBloque6Async(evaluacionId, usuarioId));

    public async Task<ServiceResult> ActualizarObservacionAsync(long evaluacionId, bool esArea, ObservacionMonitoreoGuardarDto dto, long usuarioId, string? ip)
    {
        if (evaluacionId <= 0) return ServiceResult.BadRequest("La evaluación es obligatoria.");
        if (dto is null) return ServiceResult.BadRequest("El contenido de la observación es obligatorio.");
        if (dto.Texto?.Length > 2000) return ServiceResult.BadRequest("La observación no puede exceder 2000 caracteres.");
        if (dto.Texto is not null && TextoVisibleUtf8Normalizer.ContieneMojibake(dto.Texto)) return ServiceResult.BadRequest("La observación contiene caracteres de codificación inválidos.");
        string? texto = string.IsNullOrWhiteSpace(dto.Texto) ? null : TextoVisibleUtf8Normalizer.Normalizar(dto.Texto.Trim());
        if (!string.IsNullOrWhiteSpace(texto) && texto.Length > 2000) return ServiceResult.BadRequest("La observación no puede exceder 2000 caracteres.");
        try
        {
            bool actualizado = await _repo.ActualizarObservacionAsync(evaluacionId, esArea, texto, usuarioId, ip);
            return actualizado ? ServiceResult.Ok("Observación actualizada.") : ServiceResult.NotFound("No existe un registro de automonitoreo para la evaluación.");
        }
        catch (UnauthorizedAccessException ex) { return ServiceResult.Forbidden(ex.Message); }
    }

    public async Task<ServiceResult> ActualizarMonitoreoControlAsync(long controlId, ControlMonitoreoActualizarDto dto, long usuarioId, string? ip)
    {
        if (controlId <= 0 || dto.EvaluacionId <= 0) return ServiceResult.BadRequest("El control y la evaluación son obligatorios.");
        if (!string.IsNullOrWhiteSpace(dto.EstadoMonitoreo)
            && (!MatrizRiesgosCatalogoCanonico.EsValorValido("MONITORING_CONTROL_STATUS", dto.EstadoMonitoreo)
                || TextoVisibleUtf8Normalizer.ContieneMojibake(dto.EstadoMonitoreo)))
            return ServiceResult.BadRequest("El estado de monitoreo debe pertenecer al catálogo institucional.");
        if (!MatrizRiesgosCatalogoCanonico.EsPorcentajeEfectividadValido(dto.EfectividadMonitoreo))
            return ServiceResult.BadRequest("La efectividad de monitoreo debe estar entre 0 y 100.");
        string? estado = string.IsNullOrWhiteSpace(dto.EstadoMonitoreo)
            ? null
            : MatrizRiesgosCatalogoCanonico.ObtenerClavePersistente("MONITORING_CONTROL_STATUS", dto.EstadoMonitoreo);
        bool actualizado = await _repo.ActualizarMonitoreoControlAsync(controlId, dto.EvaluacionId, estado, dto.EfectividadMonitoreo, usuarioId, ip);
        return actualizado ? ServiceResult.Ok("Seguimiento del control actualizado.") : ServiceResult.NotFound("El control no pertenece a la evaluación indicada.");
    }

    public async Task<ServiceResult<long>> RegistrarAutomonitoreoAsync(AutomonitoreoGuardarDto dto, long usuarioId, string? ip)
    {
        string? error = ValidarAutomonitoreo(dto);
        if (error is not null) return ServiceResult<long>.BadRequest(error);
        dto.MonEstadoRiesgo = MatrizRiesgosCatalogoCanonico.ObtenerClavePersistente("MONITORING_RISK_STATUS", dto.MonEstadoRiesgo);
        dto.MonEstadoContr = MatrizRiesgosCatalogoCanonico.ObtenerClavePersistente("MONITORING_CONTROL_STATUS", dto.MonEstadoContr);
        dto.MonResultado = TextoVisibleUtf8Normalizer.Normalizar(dto.MonResultado.Trim());
        try
        {
            return ServiceResult<long>.Ok(await _repo.RegistrarAutomonitoreoAsync(dto, usuarioId, ip), "Automonitoreo registrado correctamente.");
        }
        catch (InvalidOperationException ex)
        {
            return ServiceResult<long>.BadRequest(ex.Message);
        }
        catch (OracleException ex)
        {
            return MapearErrorOracle(ex, "registrar el automonitoreo", "Conflicto de integridad al registrar el automonitoreo.");
        }
    }

    public async Task<ServiceResult> ActualizarAutomonitoreoAsync(long monId, AutomonitoreoGuardarDto dto, long usuarioId, string? ip)
    {
        if (monId <= 0) return ServiceResult.BadRequest("El ID del automonitoreo es obligatorio.");
        string? error = ValidarAutomonitoreo(dto);
        if (error is not null) return ServiceResult.BadRequest(error);
        dto.MonEstadoRiesgo = MatrizRiesgosCatalogoCanonico.ObtenerClavePersistente("MONITORING_RISK_STATUS", dto.MonEstadoRiesgo);
        dto.MonEstadoContr = MatrizRiesgosCatalogoCanonico.ObtenerClavePersistente("MONITORING_CONTROL_STATUS", dto.MonEstadoContr);
        dto.MonResultado = TextoVisibleUtf8Normalizer.Normalizar(dto.MonResultado.Trim());
        if (dto.MonResultado.Length > ResultadoAutomonitoreoMaxLength)
            return ServiceResult.BadRequest($"El resultado es obligatorio y no puede exceder {ResultadoAutomonitoreoMaxLength} caracteres.");
        try
        {
            bool actualizado = await _repo.ActualizarAutomonitoreoAsync(monId, dto, usuarioId, ip);
            return actualizado ? ServiceResult.Ok("Automonitoreo actualizado correctamente.") : ServiceResult.NotFound("El registro de automonitoreo no existe.");
        }
        catch (InvalidOperationException ex)
        {
            return ServiceResult.BadRequest(ex.Message);
        }
        catch (OracleException ex)
        {
            var mapped = MapearErrorOracle(ex, "actualizar el automonitoreo", "Conflicto de integridad al actualizar el automonitoreo.");
            return new ServiceResult(false, mapped.Message, mapped.StatusCode);
        }
    }

    public async Task<ServiceResult> CambiarEstadoAutomonitoreoAsync(long monId, AutomonitoreoEstadoDto dto, long usuarioId, string? ip)
    {
        if (monId <= 0) return ServiceResult.BadRequest("El ID del automonitoreo es obligatorio.");
        if (dto is null || dto.EvaluacionId <= 0) return ServiceResult.BadRequest("La evaluación es obligatoria.");
        try
        {
            bool actualizado = await _repo.CambiarEstadoAutomonitoreoAsync(monId, dto.EvaluacionId, dto.Activo, usuarioId, ip);
            return actualizado
                ? ServiceResult.Ok(dto.Activo ? "Automonitoreo activado correctamente." : "Automonitoreo inactivado correctamente.")
                : ServiceResult.NotFound("El registro de automonitoreo no existe.");
        }
        catch (InvalidOperationException ex)
        {
            return ServiceResult.BadRequest(ex.Message);
        }
        catch (OracleException ex)
        {
            var mapped = MapearErrorOracle(ex, "cambiar el estado del automonitoreo", "Conflicto de integridad al cambiar el estado del automonitoreo.");
            return new ServiceResult(false, mapped.Message, mapped.StatusCode);
        }
    }

    public async Task<ServiceResult<ResumenMatricesOperativoDto>> ObtenerResumenOperativoAsync() =>
        ServiceResult<ResumenMatricesOperativoDto>.Ok(await _repo.ObtenerResumenOperativoAsync());

    internal static string ResolverEtiquetaLecturaAutomonitoreo(string catalogId, string? rawValue)
    {
        if (string.IsNullOrWhiteSpace(rawValue)) return string.Empty;
        string valor = TextoVisibleUtf8Normalizer.Normalizar(rawValue.Trim());
        if (MatrizRiesgosCatalogoCanonico.EsValorValido(catalogId, valor))
            return MatrizRiesgosCatalogoCanonico.ObtenerEtiqueta(catalogId, valor);
        if (string.Equals(catalogId, "MONITORING_CONTROL_STATUS", StringComparison.Ordinal)
            && string.Equals(valor, "REQUIERE_ACTUALIZACION", StringComparison.OrdinalIgnoreCase))
            return MatrizRiesgosCatalogoCanonico.ObtenerEtiqueta("MONITORING_CONTROL_STATUS", "REQUIERE_ACTUALIZACIÓN");
        if (string.Equals(valor, "PENDIENTE", StringComparison.OrdinalIgnoreCase))
            return MatrizRiesgosCatalogoCanonico.ObtenerEtiquetaEstadoOperativo("PENDIENTE") ?? "Pendiente";
        return valor;
    }

    private ServiceResult<long> MapearErrorOracle(OracleException ex, string operacion, string mensajeConflicto)
    {
        _logger?.LogError(ex, "Error Oracle ORA-{OracleNumber:D5} al {Operacion}.", ex.Number, operacion);
        return ex.Number switch
        {
            1 => ServiceResult<long>.Conflict(mensajeConflicto),
            12899 => ServiceResult<long>.BadRequest("Uno de los campos excede la longitud máxima permitida en base de datos."),
            2290 => ServiceResult<long>.BadRequest("Uno de los valores enviados no cumple las restricciones institucionales permitidas."),
            2291 => ServiceResult<long>.BadRequest("La evaluación o referencia asociada no existe o no se encuentra disponible."),
            _ => throw ex
        };
    }

    private static string? ValidarAlerta(SenalAlertaGuardarDto? dto)
    {
        if (dto is null) return "Los datos de la señal de alerta son obligatorios.";
        if (dto.AleEvaluacionId <= 0) return "La evaluación es obligatoria.";
        string codigo = dto.AleCodigo?.Trim() ?? string.Empty;
        string indicador = dto.AleIndicador?.Trim() ?? string.Empty;
        string estado = dto.AleEstado?.Trim() ?? string.Empty;
        if (codigo.Length is < 1 or > 50) return "El código de alerta debe contener entre 1 y 50 caracteres.";
        if (TextoVisibleUtf8Normalizer.ContieneMojibake(codigo)) return "El código de alerta contiene caracteres de codificación inválidos.";
        if (indicador.Length is < 1 or > IndicadorAlertaMaxLength) return $"El indicador debe contener entre 1 y {IndicadorAlertaMaxLength} caracteres.";
        if (TextoVisibleUtf8Normalizer.ContieneMojibake(indicador)) return "El indicador contiene caracteres de codificación inválidos.";
        if (!EstadosAlerta.Contains(estado)) return "El estado de alerta debe ser ACTIVO o INACTIVO.";
        return null;
    }

    private static string? ValidarAutomonitoreo(AutomonitoreoGuardarDto? dto)
    {
        if (dto is null) return "Los datos del automonitoreo son obligatorios.";
        if (dto.MonEvaluacionId <= 0) return "La evaluación es obligatoria.";
        if (string.IsNullOrWhiteSpace(dto.MonEstadoRiesgo) || dto.MonEstadoRiesgo.Trim().Length > 30) return "El estado de riesgo es obligatorio y no puede exceder 30 caracteres.";
        if (!MatrizRiesgosCatalogoCanonico.EsValorValido("MONITORING_RISK_STATUS", dto.MonEstadoRiesgo)) return "El estado del riesgo no pertenece al catálogo institucional.";
        if (string.IsNullOrWhiteSpace(dto.MonEstadoContr) || dto.MonEstadoContr.Trim().Length > 30) return "El estado de controles es obligatorio y no puede exceder 30 caracteres.";
        if (!MatrizRiesgosCatalogoCanonico.EsValorValido("MONITORING_CONTROL_STATUS", dto.MonEstadoContr)) return "El estado de controles no pertenece al catálogo institucional.";
        if (string.IsNullOrWhiteSpace(dto.MonResultado) || dto.MonResultado.Trim().Length > ResultadoAutomonitoreoMaxLength) return $"El resultado es obligatorio y no puede exceder {ResultadoAutomonitoreoMaxLength} caracteres.";
        if (TextoVisibleUtf8Normalizer.ContieneMojibake(dto.MonResultado)) return "El resultado contiene caracteres de codificación inválidos.";
        return null;
    }
}
