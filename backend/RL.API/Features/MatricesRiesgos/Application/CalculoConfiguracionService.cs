using System.Data;
using System.Text.Json;
using Oracle.ManagedDataAccess.Client;
using RL.API.Features.MatricesRiesgos.Contracts;
using RL.API.Features.MatricesRiesgos.Domain;
using RL.API.Features.MatricesRiesgos.Persistence;
using RL.API.Shared.Results;

namespace RL.API.Features.MatricesRiesgos.Application;

public sealed class CalculoConfiguracionService : ICalculoConfiguracionService
{
    private static readonly HashSet<string> VersionStates = new(StringComparer.OrdinalIgnoreCase)
    { "DRAFT", "IN_REVIEW", "APPROVED", "PUBLISHED", "RETIRED", "ARCHIVED" };

    private readonly ICalculoConfiguracionRepository _repository;
    private readonly FormulaEngine _formulaEngine = new();

    public CalculoConfiguracionService(ICalculoConfiguracionRepository repository)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
    }

    public async Task<ServiceResult<IReadOnlyList<FormulaDto>>> ListarFormulasAsync(bool incluirInactivas)
    {
        var formulas = await _repository.ListarFormulasAsync(incluirInactivas);
        return ServiceResult<IReadOnlyList<FormulaDto>>.Ok(formulas.Select(InstitutionalFormulaTraceabilityMapper.Enrich).ToArray());
    }

    public async Task<ServiceResult<FormulaDto>> ObtenerFormulaAsync(long id)
    {
        if (id <= 0) return ServiceResult<FormulaDto>.BadRequest("El ID de fórmula es inválido.");
        var formula = await _repository.ObtenerFormulaAsync(id);
        return formula is null
            ? ServiceResult<FormulaDto>.NotFound("No se encontró la fórmula.")
            : ServiceResult<FormulaDto>.Ok(InstitutionalFormulaTraceabilityMapper.Enrich(formula));
    }

    public async Task<ServiceResult<long>> CrearFormulaAsync(CrearFormulaDto dto, long usuarioId, string? ip)
    {
        try
        {
            dto.Codigo = CalculoConfiguracionValidation.NormalizeCode(dto.Codigo, "Código");
            CalculoConfiguracionValidation.ValidateFormulaVersion(dto.VersionInicial.Expresion, dto.VersionInicial.TipoResultado);
            return ServiceResult<long>.Ok(await _repository.CrearFormulaAsync(dto, usuarioId, ip));
        }
        catch (Exception ex) { return Failure<long>(ex); }
    }

    public async Task<ServiceResult<long>> CrearFormulaVersionAsync(long id, CrearFormulaVersionDto dto, long usuarioId, string? ip)
    {
        if (id <= 0) return ServiceResult<long>.BadRequest("El ID de fórmula es inválido.");
        try { CalculoConfiguracionValidation.ValidateFormulaVersion(dto.Expresion, dto.TipoResultado); return ServiceResult<long>.Ok(await _repository.CrearFormulaVersionAsync(id, dto, usuarioId, ip)); }
        catch (Exception ex) { return Failure<long>(ex); }
    }

    public async Task<ServiceResult> ActualizarFormulaBorradorAsync(long id, ActualizarFormulaBorradorDto dto, long usuarioId, string? ip)
    {
        try { CalculoConfiguracionValidation.ValidateFormulaVersion(dto.Expresion, dto.TipoResultado); return await Changed(await _repository.ActualizarFormulaBorradorAsync(id, dto, usuarioId, ip)); }
        catch (Exception ex) { return Failure(ex); }
    }

    public async Task<ServiceResult> ActualizarFormulaMetadataAsync(long id, ActualizarFormulaMetadataDto dto, long usuarioId, string? ip)
    {
        if (id <= 0 || dto is null) return ServiceResult.BadRequest("La fórmula y sus metadatos son obligatorios.");
        try
        {
            dto.Nombre = CalculoConfiguracionValidation.NormalizeFormulaName(dto.Nombre);
            dto.Descripcion = CalculoConfiguracionValidation.NormalizeFormulaDescription(dto.Descripcion);
            return await Changed(await _repository.ActualizarFormulaMetadataAsync(id, dto, usuarioId, ip));
        }
        catch (Exception ex) { return Failure(ex); }
    }

    public async Task<ServiceResult<IReadOnlyList<FormulaVersionDto>>> ListarFormulaVersionesAsync(long id) => id <= 0
        ? ServiceResult<IReadOnlyList<FormulaVersionDto>>.BadRequest("El ID de fórmula es inválido.")
        : ServiceResult<IReadOnlyList<FormulaVersionDto>>.Ok(await _repository.ListarFormulaVersionesAsync(id));

    public async Task<ServiceResult> CambiarEstadoFormulaVersionAsync(long id, CambiarEstadoConfiguracionDto dto, long usuarioId, string? ip) =>
        await ChangeVersion(id, dto, (version, state, row) => _repository.CambiarEstadoFormulaVersionAsync(version, new CambiarEstadoConfiguracionDto { Estado = state, VersionRow = row }, usuarioId, ip));

    public async Task<ServiceResult> DescartarFormulaVersionAsync(long id, CambiarEstadoConfiguracionDto dto, long usuarioId, string? ip) =>
        await DiscardVersion(id, dto, (version, row) => _repository.DescartarFormulaVersionAsync(version, new CambiarEstadoConfiguracionDto { Estado = "ARCHIVED", VersionRow = row }, usuarioId, ip));

    public async Task<ServiceResult> EliminarFormulaVersionAsync(long id, EliminarBorradorConfiguracionDto dto, long usuarioId, string? ip) =>
        await DeleteDraftVersion(id, dto, (version, request) => _repository.EliminarFormulaVersionAsync(version, request, usuarioId, ip));

    public async Task<ServiceResult<IReadOnlyList<FormulaUsageDto>>> ListarFormulaUsagesAsync(long id) => id <= 0
        ? ServiceResult<IReadOnlyList<FormulaUsageDto>>.BadRequest("El ID de fórmula es inválido.")
        : ServiceResult<IReadOnlyList<FormulaUsageDto>>.Ok(await _repository.ListarFormulaUsagesAsync(id));

    public async Task<ServiceResult<IReadOnlyList<RecursoCalculoUsoDto>>> ListarRecursoUsagesAsync(string tipo, long id)
    {
        string kind = (tipo ?? string.Empty).Trim().ToUpperInvariant();
        if (id <= 0 || kind is not ("FUNCTION" or "PARAMETER" or "CATALOG"))
            return ServiceResult<IReadOnlyList<RecursoCalculoUsoDto>>.BadRequest("El tipo o ID del recurso no es válido.");
        try { return ServiceResult<IReadOnlyList<RecursoCalculoUsoDto>>.Ok(await _repository.ListarRecursoUsagesAsync(kind, id)); }
        catch (Exception ex) { return Failure<IReadOnlyList<RecursoCalculoUsoDto>>(ex); }
    }

    public async Task<ServiceResult<PublicacionRecursoDetalleDto>> ObtenerDetallePublicacionAsync(string tipo, long versionId)
    {
        string kind = (tipo ?? string.Empty).Trim().ToUpperInvariant();
        if (versionId <= 0 || kind is not ("FORMULA" or "FUNCTION" or "PARAMETER"))
            return ServiceResult<PublicacionRecursoDetalleDto>.BadRequest("El tipo o la versión del recurso no son válidos.");
        try
        {
            PersistedResourcePublication? publication = await _repository.ObtenerPublicacionRecursoAsync(kind, versionId);
            if (publication is null)
                return ServiceResult<PublicacionRecursoDetalleDto>.Ok(new PublicacionRecursoDetalleDto { Tipo = kind, VersionId = versionId });
            IReadOnlyList<DependenciaPublicadaDetalleDto> dependencies =
                await _repository.ListarDependenciasPublicacionAsync(publication.PublicationId);
            return ServiceResult<PublicacionRecursoDetalleDto>.Ok(new PublicacionRecursoDetalleDto
            {
                Tipo = publication.ResourceType,
                VersionId = publication.VersionId,
                PublicacionId = publication.PublicationId,
                Codigo = publication.Code,
                Version = publication.Version,
                Hash = publication.Hash,
                HashDependencias = publication.DependenciesHash,
                Dependencias = dependencies
            });
        }
        catch (Exception ex) { return Failure<PublicacionRecursoDetalleDto>(ex); }
    }

    public async Task<ServiceResult> CrearFormulaUsoAsync(CrearFormulaUsoDto dto, long usuarioId, string? ip)
    {
        if (dto.VersionFormularioId <= 0 || dto.FormulaVersionId <= 0 || string.IsNullOrWhiteSpace(dto.CampoClave))
            return ServiceResult.BadRequest("La versión de formulario, la versión de fórmula y el campo son obligatorios.");
        try { return await Changed(await _repository.CrearFormulaUsoAsync(dto, usuarioId, ip)); }
        catch (Exception ex) { return Failure(ex); }
    }

    public async Task<ServiceResult> ReemplazarFormulaUsosAsync(long versionFormularioId, ReemplazarFormulaUsosDto dto, long usuarioId, string? ip)
    {
        if (versionFormularioId <= 0 || dto is null) return ServiceResult.BadRequest("La versión de formulario y los usos son obligatorios.");
        var usos = dto.Usos ?? new List<CrearFormulaUsoDto>();
        var campos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var uso in usos)
        {
            if (uso.VersionFormularioId != 0 && uso.VersionFormularioId != versionFormularioId)
                return ServiceResult.BadRequest("Todos los usos deben pertenecer a la versión de formulario indicada.");
            if (uso.FormulaVersionId <= 0 || string.IsNullOrWhiteSpace(uso.CampoClave) || uso.CampoClave.Trim().Length > 150)
                return ServiceResult.BadRequest("Cada uso requiere una versión de fórmula y un campo contractual válidos.");
            if (!campos.Add(uso.CampoClave.Trim()))
                return ServiceResult.BadRequest("No se permiten dos fórmulas para el mismo campo contractual.");
        }
        try { return await Changed(await _repository.ReemplazarFormulaUsosAsync(versionFormularioId, usos, usuarioId, ip)); }
        catch (Exception ex) { return Failure(ex); }
    }

    public async Task<ServiceResult<IReadOnlyList<FormulaManualRegistroDto>>> RegistrarFormulasManualesAsync(RegistrarFormulasManualesDto dto, long usuarioId, string? ip)
    {
        if (dto is null || string.IsNullOrWhiteSpace(dto.DefinicionFormularioJson))
            return ServiceResult<IReadOnlyList<FormulaManualRegistroDto>>.BadRequest("La definición del formulario es obligatoria para registrar fórmulas manuales.");

        var formulas = dto.Formulas ?? new List<RegistrarFormulaManualDto>();
        if (formulas.Count == 0) return ServiceResult<IReadOnlyList<FormulaManualRegistroDto>>.Ok(Array.Empty<FormulaManualRegistroDto>());
        if (formulas.Count > 100) return ServiceResult<IReadOnlyList<FormulaManualRegistroDto>>.BadRequest("La cantidad de fórmulas manuales excede el límite permitido.");

        try
        {
            var normalizadas = new List<RegistrarFormulaManualDto>(formulas.Count);
            var claves = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (RegistrarFormulaManualDto formula in formulas)
            {
                string clave = formula.CampoClave?.Trim() ?? string.Empty;
                string expresion = formula.Expresion?.Trim() ?? string.Empty;
                string nombre = formula.Nombre?.Trim() ?? string.Empty;
                string tipo = formula.TipoResultado?.Trim().ToUpperInvariant() ?? string.Empty;
                if (clave.Length == 0 || clave.Length > 150 || expresion.Length == 0 || nombre.Length == 0)
                    return ServiceResult<IReadOnlyList<FormulaManualRegistroDto>>.BadRequest("Cada fórmula manual requiere campo, nombre y expresión.");
                if (!claves.Add(clave))
                    return ServiceResult<IReadOnlyList<FormulaManualRegistroDto>>.BadRequest("No se permiten dos fórmulas manuales para el mismo campo.");
                CalculoConfiguracionValidation.ValidateFormulaVersion(expresion, tipo);
                normalizadas.Add(new RegistrarFormulaManualDto { CampoClave = clave, Expresion = expresion, Nombre = nombre, TipoResultado = tipo });
            }

            string? targetError = ValidarTargetsManuales(dto.DefinicionFormularioJson, normalizadas);
            if (targetError is not null)
                return ServiceResult<IReadOnlyList<FormulaManualRegistroDto>>.BadRequest(targetError);

            var expressions = normalizadas.ToDictionary(item => item.CampoClave, item => item.Expresion, StringComparer.OrdinalIgnoreCase);
            var resultTypes = normalizadas.ToDictionary(item => item.CampoClave, item => item.TipoResultado, StringComparer.OrdinalIgnoreCase);
            IReadOnlyList<FormulaDiagnostic> diagnostics = _formulaEngine.ValidateManualDefinition(dto.DefinicionFormularioJson, expressions, resultTypes);
            if (diagnostics.Count > 0)
            {
                string detail = string.Join("; ", diagnostics.Select(error => $"{error.Field}: {error.Code}"));
                return ServiceResult<IReadOnlyList<FormulaManualRegistroDto>>.BadRequest($"La fórmula manual no supera la validación institucional: {detail}.");
            }

            return ServiceResult<IReadOnlyList<FormulaManualRegistroDto>>.Ok(
                await _repository.RegistrarFormulasManualesAsync(normalizadas, usuarioId, ip),
                "Fórmulas manuales validadas y registradas como borrador.");
        }
        catch (Exception ex) { return Failure<IReadOnlyList<FormulaManualRegistroDto>>(ex); }
    }

    public async Task<ServiceResult> CambiarEstadoFormulaAsync(long id, CambiarEstadoConfiguracionDto dto, long usuarioId, string? ip, bool esAdministrador)
    {
        if (id <= 0 || dto is null || !IsMasterState(dto.Estado)) return ServiceResult.BadRequest("Estado de fórmula inválido.");
        try { return await Changed(await _repository.CambiarEstadoFormulaAsync(id, dto.Estado.Trim().ToUpperInvariant(), dto.VersionRow, usuarioId, ip, esAdministrador)); }
        catch (Exception ex) { return Failure(ex); }
    }

    public async Task<ServiceResult<IReadOnlyList<FuncionDto>>> ListarFuncionesAsync(bool incluirInactivas) =>
        ServiceResult<IReadOnlyList<FuncionDto>>.Ok(await _repository.ListarFuncionesAsync(incluirInactivas));

    public async Task<ServiceResult<FuncionDto>> ObtenerFuncionAsync(long id) => id <= 0
        ? ServiceResult<FuncionDto>.BadRequest("El ID de función es inválido.")
        : await Found(_repository.ObtenerFuncionAsync(id), "No se encontró la función.");

    public async Task<ServiceResult<long>> CrearFuncionAsync(CrearFuncionDto dto, long usuarioId, string? ip)
    {
        try { dto.Codigo = CalculoConfiguracionValidation.NormalizeCode(dto.Codigo, "Código"); CalculoConfiguracionValidation.ValidateFunctionVersion(dto.VersionInicial); return ServiceResult<long>.Ok(await _repository.CrearFuncionAsync(dto, usuarioId, ip)); }
        catch (Exception ex) { return Failure<long>(ex); }
    }

    public async Task<ServiceResult<long>> CrearFuncionVersionAsync(long id, CrearFuncionVersionDto dto, long usuarioId, string? ip)
    {
        if (id <= 0) return ServiceResult<long>.BadRequest("El ID de función es inválido.");
        try { CalculoConfiguracionValidation.ValidateFunctionVersion(dto); return ServiceResult<long>.Ok(await _repository.CrearFuncionVersionAsync(id, dto, usuarioId, ip)); }
        catch (Exception ex) { return Failure<long>(ex); }
    }

    public async Task<ServiceResult> ActualizarFuncionBorradorAsync(long id, ActualizarFuncionBorradorDto dto, long usuarioId, string? ip)
    {
        try { CalculoConfiguracionValidation.ValidateFunctionVersion(dto); return await Changed(await _repository.ActualizarFuncionBorradorAsync(id, dto, usuarioId, ip)); }
        catch (Exception ex) { return Failure(ex); }
    }

    public async Task<ServiceResult> ActualizarFuncionMetadataAsync(long id, ActualizarFuncionMetadataDto dto, long usuarioId, string? ip)
    {
        if (id <= 0 || dto is null) return ServiceResult.BadRequest("La función y sus metadatos son obligatorios.");
        try
        {
            dto.Nombre = CalculoConfiguracionValidation.NormalizeFormulaName(dto.Nombre);
            dto.Descripcion = CalculoConfiguracionValidation.NormalizeFormulaDescription(dto.Descripcion);
            return await Changed(await _repository.ActualizarFuncionMetadataAsync(id, dto, usuarioId, ip));
        }
        catch (Exception ex) { return Failure(ex); }
    }

    public async Task<ServiceResult> CambiarEstadoFuncionAsync(long id, CambiarEstadoConfiguracionDto dto, long usuarioId, string? ip, bool esAdministrador)
    {
        if (id <= 0 || dto is null || !IsMasterState(dto.Estado)) return ServiceResult.BadRequest("Estado de función inválido.");
        try { return await Changed(await _repository.CambiarEstadoFuncionAsync(id, dto.Estado.Trim().ToUpperInvariant(), dto.VersionRow, usuarioId, ip, esAdministrador)); }
        catch (Exception ex) { return Failure(ex); }
    }

    public async Task<ServiceResult> CambiarEstadoFuncionVersionAsync(long id, CambiarEstadoConfiguracionDto dto, long usuarioId, string? ip) =>
        await ChangeVersion(id, dto, (version, state, row) => _repository.CambiarEstadoFuncionVersionAsync(version, new CambiarEstadoConfiguracionDto { Estado = state, VersionRow = row }, usuarioId, ip));

    public async Task<ServiceResult> DescartarFuncionVersionAsync(long id, CambiarEstadoConfiguracionDto dto, long usuarioId, string? ip) =>
        await DiscardVersion(id, dto, (version, row) => _repository.DescartarFuncionVersionAsync(version, new CambiarEstadoConfiguracionDto { Estado = "ARCHIVED", VersionRow = row }, usuarioId, ip));

    public async Task<ServiceResult> EliminarFuncionVersionAsync(long id, EliminarBorradorConfiguracionDto dto, long usuarioId, string? ip) =>
        await DeleteDraftVersion(id, dto, (version, request) => _repository.EliminarFuncionVersionAsync(version, request, usuarioId, ip));

    public async Task<ServiceResult<IReadOnlyList<FuncionVersionDto>>> ListarFuncionVersionesAsync(long id) => id <= 0
        ? ServiceResult<IReadOnlyList<FuncionVersionDto>>.BadRequest("El ID de función es inválido.")
        : ServiceResult<IReadOnlyList<FuncionVersionDto>>.Ok(await _repository.ListarFuncionVersionesAsync(id));

    public async Task<ServiceResult<IReadOnlyList<FuncionArgumentoDto>>> ListarFuncionArgumentosAsync(long id) => id <= 0
        ? ServiceResult<IReadOnlyList<FuncionArgumentoDto>>.BadRequest("El ID de versión es inválido.")
        : ServiceResult<IReadOnlyList<FuncionArgumentoDto>>.Ok(await _repository.ListarFuncionArgumentosAsync(id));

    public async Task<ServiceResult<IReadOnlyList<ParametroDto>>> ListarParametrosAsync(bool incluirInactivas) =>
        ServiceResult<IReadOnlyList<ParametroDto>>.Ok(await _repository.ListarParametrosAsync(incluirInactivas));

    public async Task<ServiceResult<ParametroDto>> ObtenerParametroAsync(long id) => id <= 0
        ? ServiceResult<ParametroDto>.BadRequest("El ID de parámetro es inválido.")
        : await Found(_repository.ObtenerParametroAsync(id), "No se encontró el parámetro.");

    public async Task<ServiceResult<long>> CrearParametroAsync(CrearParametroDto dto, long usuarioId, string? ip)
    {
        try { dto.Codigo = CalculoConfiguracionValidation.NormalizeCode(dto.Codigo, "Código"); CalculoConfiguracionValidation.ValidateParameterVersion(dto.VersionInicial); return ServiceResult<long>.Ok(await _repository.CrearParametroAsync(dto, usuarioId, ip)); }
        catch (Exception ex) { return Failure<long>(ex); }
    }

    public async Task<ServiceResult<long>> CrearParametroVersionAsync(long id, CrearParametroVersionDto dto, long usuarioId, string? ip)
    {
        if (id <= 0) return ServiceResult<long>.BadRequest("El ID de parámetro es inválido.");
        try { CalculoConfiguracionValidation.ValidateParameterVersion(dto); return ServiceResult<long>.Ok(await _repository.CrearParametroVersionAsync(id, dto, usuarioId, ip)); }
        catch (Exception ex) { return Failure<long>(ex); }
    }

    public async Task<ServiceResult> ActualizarParametroBorradorAsync(long id, ActualizarParametroBorradorDto dto, long usuarioId, string? ip)
    {
        try { CalculoConfiguracionValidation.ValidateParameterVersion(dto); return await Changed(await _repository.ActualizarParametroBorradorAsync(id, dto, usuarioId, ip)); }
        catch (Exception ex) { return Failure(ex); }
    }

    public async Task<ServiceResult> ActualizarParametroMetadataAsync(long id, ActualizarParametroMetadataDto dto, long usuarioId, string? ip)
    {
        if (id <= 0 || dto is null) return ServiceResult.BadRequest("El parámetro y sus metadatos son obligatorios.");
        try
        {
            dto.Nombre = CalculoConfiguracionValidation.NormalizeFormulaName(dto.Nombre);
            dto.Descripcion = CalculoConfiguracionValidation.NormalizeFormulaDescription(dto.Descripcion);
            return await Changed(await _repository.ActualizarParametroMetadataAsync(id, dto, usuarioId, ip));
        }
        catch (Exception ex) { return Failure(ex); }
    }

    public async Task<ServiceResult> CambiarEstadoParametroAsync(long id, CambiarEstadoConfiguracionDto dto, long usuarioId, string? ip, bool esAdministrador)
    {
        if (id <= 0 || dto is null || !IsMasterState(dto.Estado)) return ServiceResult.BadRequest("Estado de parámetro inválido.");
        try { return await Changed(await _repository.CambiarEstadoParametroAsync(id, dto.Estado.Trim().ToUpperInvariant(), dto.VersionRow, usuarioId, ip, esAdministrador)); }
        catch (Exception ex) { return Failure(ex); }
    }

    public async Task<ServiceResult> CambiarEstadoParametroVersionAsync(long id, CambiarEstadoConfiguracionDto dto, long usuarioId, string? ip) =>
        await ChangeVersion(id, dto, (version, state, row) => _repository.CambiarEstadoParametroVersionAsync(version, new CambiarEstadoConfiguracionDto { Estado = state, VersionRow = row }, usuarioId, ip));

    public async Task<ServiceResult> DescartarParametroVersionAsync(long id, CambiarEstadoConfiguracionDto dto, long usuarioId, string? ip) =>
        await DiscardVersion(id, dto, (version, row) => _repository.DescartarParametroVersionAsync(version, new CambiarEstadoConfiguracionDto { Estado = "ARCHIVED", VersionRow = row }, usuarioId, ip));

    public async Task<ServiceResult> EliminarParametroVersionAsync(long id, EliminarBorradorConfiguracionDto dto, long usuarioId, string? ip) =>
        await DeleteDraftVersion(id, dto, (version, request) => _repository.EliminarParametroVersionAsync(version, request, usuarioId, ip));

    public async Task<ServiceResult<IReadOnlyList<DependenciaRecursoCalculoDto>>> ListarDependenciasPublicablesAsync()
    {
        try
        {
            CalculationConfigurationSnapshotDto snapshot = await _repository.ObtenerSnapshotRuntimeAsync();
            var dependencies = new List<DependenciaRecursoCalculoDto>();
            foreach (FuncionVersionDto version in snapshot.VersionesFuncion.Where(item => item.Estado.Equals("PUBLISHED", StringComparison.OrdinalIgnoreCase)))
            {
                FuncionDto? master = snapshot.Funciones.SingleOrDefault(item => item.Id == version.FuncionId && item.Estado.Equals("ACTIVE", StringComparison.OrdinalIgnoreCase));
                if (master is not null) dependencies.Add(new() { Tipo = "FUNCTION", Codigo = master.Codigo, VersionId = version.Id, Version = version.Version, Hash = version.Hash });
            }
            foreach (ParametroVersionDto version in snapshot.VersionesParametro.Where(item => item.Estado.Equals("PUBLISHED", StringComparison.OrdinalIgnoreCase)))
            {
                ParametroDto? master = snapshot.Parametros.SingleOrDefault(item => item.Id == version.ParametroId && item.Estado.Equals("ACTIVE", StringComparison.OrdinalIgnoreCase));
                if (master is not null) dependencies.Add(new() { Tipo = "PARAMETER", Codigo = master.Codigo, VersionId = version.Id, Version = version.Version, Hash = version.Hash });
            }
            foreach (CatalogRevisionSnapshot revision in await _repository.ListarRevisionesCatalogoPersistidasAsync())
                dependencies.Add(new() { Tipo = "CATALOG", Codigo = revision.Code, VersionId = revision.CatalogId, Version = revision.Version,
                    Hash = revision.Hash, RevisionCatalogoId = revision.RevisionId, RuntimeHash = revision.RuntimeHash });
            return ServiceResult<IReadOnlyList<DependenciaRecursoCalculoDto>>.Ok(dependencies
                .OrderBy(item => item.Tipo, StringComparer.Ordinal).ThenBy(item => item.Codigo, StringComparer.OrdinalIgnoreCase).ToArray());
        }
        catch (Exception ex) when (ex is InvalidOperationException or KeyNotFoundException or OracleException)
        { return Failure<IReadOnlyList<DependenciaRecursoCalculoDto>>(ex); }
    }

    public async Task<ServiceResult> PublicarVersionRecursoAsync(string tipo, long versionId, PublicarRecursoCalculoDto dto, long usuarioId, string? ip)
    {
        try
        {
            string kind = tipo?.Trim().ToUpperInvariant() ?? string.Empty;
            if (kind is not ("FORMULA" or "FUNCTION" or "PARAMETER") || versionId <= 0 || dto is null || usuarioId <= 0)
                return ServiceResult.BadRequest("La identidad del recurso o del actor de publicación es inválida.");
            if (!CalculoConfiguracionValidation.IsValidSha256(dto.HashEsperado)
                || dto.VersionRow < 1 || string.IsNullOrWhiteSpace(dto.Motivo)
                || dto.Motivo.Trim().Length < 10 || dto.Motivo.Trim().Length > 500)
                return ServiceResult.BadRequest("La publicación requiere hash SHA-256, versión de fila y motivo válidos.");

            IReadOnlyList<DependenciaRecursoCalculoDto> canonicalDependencies =
                CalculoConfiguracionValidation.CanonicalizePublicationDependencies(dto.Dependencias);
            var canonicalDto = new PublicarRecursoCalculoDto
            {
                HashEsperado = dto.HashEsperado.Trim().ToLowerInvariant(),
                VersionRow = dto.VersionRow,
                Motivo = dto.Motivo.Trim(),
                Dependencias = canonicalDependencies.ToList()
            };

            CalculationConfigurationSnapshotDto snapshot = await _repository.ObtenerSnapshotRuntimeAsync();
            FormulaDto? formulaMaster = null;
            FormulaVersionDto? formulaVersion = null;
            FuncionDto? functionMaster = null;
            FuncionVersionDto? functionVersion = null;
            ParametroDto? parameterMaster = null;
            ParametroVersionDto? parameterVersion = null;
            string currentState;
            int currentVersionRow;
            string currentHash;

            if (kind == "FORMULA")
            {
                FormulaDto[] masters = (await _repository.ListarFormulasAsync(incluirInactivas: true)).ToArray();
                (formulaMaster, formulaVersion) = await FindFormulaVersion(masters, versionId);
                if (formulaMaster is null || formulaVersion is null || !formulaMaster.Estado.Equals("ACTIVE", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("No se encontró una versión de fórmula activa.");
                currentState = formulaVersion.Estado;
                currentVersionRow = formulaVersion.VersionRow;
                currentHash = formulaVersion.Hash;
            }
            else if (kind == "FUNCTION")
            {
                functionVersion = snapshot.VersionesFuncion.SingleOrDefault(item => item.Id == versionId);
                functionMaster = functionVersion is null ? null : snapshot.Funciones.SingleOrDefault(item => item.Id == functionVersion.FuncionId);
                if (functionVersion is null || functionMaster is null || !functionMaster.Estado.Equals("ACTIVE", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("No se encontró una versión de función activa.");
                currentState = functionVersion.Estado;
                currentVersionRow = functionVersion.VersionRow;
                currentHash = functionVersion.Hash;
            }
            else
            {
                parameterVersion = snapshot.VersionesParametro.SingleOrDefault(item => item.Id == versionId);
                parameterMaster = parameterVersion is null ? null : snapshot.Parametros.SingleOrDefault(item => item.Id == parameterVersion.ParametroId);
                if (parameterVersion is null || parameterMaster is null || !parameterMaster.Estado.Equals("ACTIVE", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("No se encontró una versión de parámetro activa.");
                currentState = parameterVersion.Estado;
                currentVersionRow = parameterVersion.VersionRow;
                currentHash = parameterVersion.Hash;
            }

            // 30.A: Reconcile durable exact retry for an already-published version without
            // re-running promotion Gate or revalidating against latest catalog revisions.
            if (currentState.Equals("PUBLISHED", StringComparison.OrdinalIgnoreCase))
            {
                bool reconciled = await _repository.PublicarRecursoCalculoAsync(kind, versionId, canonicalDto, usuarioId, ip);
                return reconciled
                    ? ServiceResult.Ok("La versión ya se encontraba publicada con el mismo intento exacto; respuesta idempotente confirmada.")
                    : ServiceResult.Conflict("La versión ya fue publicada con un intento, actor, motivo, hash o conjunto de dependencias distinto.");
            }

            if (!currentState.Equals("APPROVED", StringComparison.OrdinalIgnoreCase))
                return ServiceResult.BadRequest("Solo una versión aprobada puede publicarse mediante el Publication Gate.");
            if (currentVersionRow != canonicalDto.VersionRow || !currentHash.Equals(canonicalDto.HashEsperado, StringComparison.OrdinalIgnoreCase))
                return ServiceResult.Conflict("La versión cambió desde que se cargó; actualice y vuelva a revisar.");

            var registry = new DbDrivenFunctionRegistry(snapshot.Funciones, snapshot.VersionesFuncion, snapshot.ArgumentosFuncion);
            var parameterVersions = new Dictionary<string, ParameterVersionDefinition>(StringComparer.OrdinalIgnoreCase);
            var functionPins = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var parameterPins = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var catalogPins = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var requestedCatalogs = new List<CatalogRevisionSnapshot>();
            var publicationsByKey = new Dictionary<string, PersistedResourcePublication>(StringComparer.Ordinal);
            var frozenTransitiveCatalogRevisions = new HashSet<(long CatalogId, long RevisionId)>();
            var requestByKey = canonicalDependencies.ToDictionary(item => $"{item.Tipo}|{item.Codigo}", StringComparer.Ordinal);

            foreach (DependenciaRecursoCalculoDto pin in canonicalDependencies.Where(item => item.Tipo is "FUNCTION" or "PARAMETER"))
            {
                if (pin.Tipo == "FUNCTION")
                {
                    FuncionVersionDto? version = snapshot.VersionesFuncion.SingleOrDefault(item => item.Id == pin.VersionId);
                    FuncionDto? master = version is null ? null : snapshot.Funciones.SingleOrDefault(item => item.Id == version.FuncionId);
                    if (version is null || master is null || !master.Codigo.Equals(pin.Codigo, StringComparison.OrdinalIgnoreCase)
                        || !master.Estado.Equals("ACTIVE", StringComparison.OrdinalIgnoreCase)
                        || version.Version != pin.Version || !version.Estado.Equals("PUBLISHED", StringComparison.OrdinalIgnoreCase)
                        || !version.Hash.Equals(pin.Hash, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException($"La dependencia de función {pin.Codigo}@{pin.Version} no coincide con una versión publicada e íntegra.");
                    functionPins.Add(master.Codigo, version.Version);
                }
                else
                {
                    ParametroVersionDto? version = snapshot.VersionesParametro.SingleOrDefault(item => item.Id == pin.VersionId);
                    ParametroDto? master = version is null ? null : snapshot.Parametros.SingleOrDefault(item => item.Id == version.ParametroId);
                    if (version is null || master is null || !master.Codigo.Equals(pin.Codigo, StringComparison.OrdinalIgnoreCase)
                        || !master.Estado.Equals("ACTIVE", StringComparison.OrdinalIgnoreCase)
                        || version.Version != pin.Version || !version.Estado.Equals("PUBLISHED", StringComparison.OrdinalIgnoreCase)
                        || !version.Hash.Equals(pin.Hash, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException($"La dependencia de parámetro {pin.Codigo}@{pin.Version} no coincide con una versión publicada e íntegra.");
                    parameterPins.Add(master.Codigo, version.Version);
                    FormulaValue value = version.Tipo.Trim().ToUpperInvariant() switch
                    {
                        "INTEGER" when version.ValorEntero.HasValue => FormulaValue.NumberValue(version.ValorEntero.Value),
                        "DECIMAL" when version.ValorDecimal.HasValue => FormulaValue.NumberValue((double)version.ValorDecimal.Value),
                        "BOOLEAN" when version.ValorBooleano.HasValue => FormulaValue.BooleanValue(version.ValorBooleano.Value),
                        "TEXT" when version.ValorTexto is not null => FormulaValue.TextValue(version.ValorTexto),
                        "DATE" when version.ValorFecha.HasValue => FormulaValue.DateValue(version.ValorFecha.Value),
                        _ => throw new InvalidOperationException($"El valor publicado de {master.Codigo} no coincide con su tipo.")
                    };
                    parameterVersions.Add(master.Codigo, new ParameterVersionDefinition(master.Codigo, version.Version, version.Tipo, value, version.Estado, version.Hash));
                }

                PersistedResourcePublication? publication = await _repository.ObtenerPublicacionRecursoAsync(pin.Tipo, pin.VersionId);
                if (publication is null)
                    throw new InvalidOperationException($"La dependencia publicada {pin.Codigo}@{pin.Version} no cuenta con una publicación física verificable en RL_MR_CALC_PUBLICACIONES.");
                if (!publication.Code.Equals(pin.Codigo, StringComparison.OrdinalIgnoreCase)
                    || publication.Version != pin.Version
                    || !publication.Hash.Equals(pin.Hash, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException($"La publicación física de {pin.Codigo}@{pin.Version} no coincide con su identidad o hash.");

                IReadOnlyList<DependenciaRecursoCalculoDto> persistedDeps =
                    CalculoConfiguracionValidation.CanonicalizePublicationDependencies(publication.Dependencies);
                if (!CalculoConfiguracionValidation.ComputeDependenciesHash(persistedDeps).Equals(publication.DependenciesHash, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException($"Los pins durables de la dependencia {pin.Codigo}@{pin.Version} están incompletos o alterados.");
                if (pin.Tipo == "PARAMETER" && persistedDeps.Count != 0)
                    throw new InvalidOperationException($"El parámetro publicado {pin.Codigo}@{pin.Version} contiene dependencias no permitidas.");

                publicationsByKey[$"{pin.Tipo}|{pin.Codigo}"] = publication with { Dependencies = persistedDeps };
                foreach (DependenciaRecursoCalculoDto transitive in persistedDeps)
                {
                    if (!requestByKey.TryGetValue($"{transitive.Tipo}|{transitive.Codigo}", out DependenciaRecursoCalculoDto? requestedPin)
                        || !PinsMatch(requestedPin, transitive))
                        throw new InvalidOperationException($"La solicitud debe conservar exactamente el pin transitivo durable {transitive.Tipo} {transitive.Codigo}@{transitive.Version} fijado al publicar {pin.Codigo}@{pin.Version}.");
                    if (transitive.Tipo == "CATALOG" && transitive.RevisionCatalogoId.HasValue)
                        frozenTransitiveCatalogRevisions.Add((transitive.VersionId, transitive.RevisionCatalogoId.Value));
                }
            }

            IReadOnlyList<CatalogRevisionSnapshot>? latestCatalogRevisions = null;
            foreach (DependenciaRecursoCalculoDto pin in canonicalDependencies.Where(item => item.Tipo == "CATALOG"))
            {
                bool isFrozenTransitive = pin.RevisionCatalogoId.HasValue
                    && frozenTransitiveCatalogRevisions.Contains((pin.VersionId, pin.RevisionCatalogoId.Value));
                CatalogRevisionSnapshot? revision;
                if (isFrozenTransitive)
                {
                    revision = await _repository.ObtenerRevisionCatalogoPorIdAsync(pin.VersionId, pin.RevisionCatalogoId!.Value);
                }
                else
                {
                    latestCatalogRevisions ??= await _repository.ListarRevisionesCatalogoPersistidasAsync();
                    revision = latestCatalogRevisions.SingleOrDefault(item => item.RevisionId == pin.RevisionCatalogoId);
                }

                if (revision is null || revision.CatalogId != pin.VersionId || revision.Version != pin.Version
                    || !revision.Code.Equals(pin.Codigo, StringComparison.OrdinalIgnoreCase)
                    || !revision.Hash.Equals(pin.Hash, StringComparison.OrdinalIgnoreCase)
                    || !revision.RuntimeHash.Equals(pin.RuntimeHash, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException($"La revisión persistida del catálogo {pin.Codigo} no coincide con sus hashes e identidad.");
                CalculoConfiguracionValidation.ValidateCalculationCatalogSnapshot(revision.Snapshot);
                catalogPins.Add(revision.Code, revision.RuntimeHash);
                requestedCatalogs.Add(revision);
            }

            var pinning = new CalculationPinning(functionPins, parameterPins, catalogPins, published: true);
            ICalculationLookup lookup = new CatalogCalculationLookup(requestedCatalogs.Select(item => item.Snapshot));
            var gate = new PublicationGate(_formulaEngine);
            HashSet<string> knownFieldKeys = InstitutionalFormulaReferenceResolver
                .ExpandAllowedNames(CampoCanonicoRegistry.Todos
                    .SelectMany(field => new[] { field.ClaveCanonica, field.ClaveActual, field.ClaveBuilder })
                    .Concat(InstitutionalCalculationContextKeys.Reserved))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            PublicationValidationResult validation;
            if (kind == "FORMULA")
            {
                string formulaHash = CalculoConfiguracionValidation.Hash(formulaVersion!.Expresion.Trim() + "|" + formulaVersion.TipoResultado.Trim().ToUpperInvariant());
                if (!formulaHash.Equals(formulaVersion.Hash, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("El hash de la versión de fórmula no coincide con su expresión y tipo.");
                validation = gate.Validate(formulaVersion, registry, parameterVersions, pinning, lookup, knownFields: knownFieldKeys);
                EnsureExactPins(formulaVersion.Expresion, registry, pinning, canonicalDependencies, publicationsByKey, knownFieldKeys);
            }
            else if (kind == "FUNCTION")
            {
                FuncionArgumentoDto[] args = snapshot.ArgumentosFuncion.Where(item => item.FuncionVersionId == versionId).ToArray();
                CalculoConfiguracionValidation.ValidatePersistedFunctionVersionForPublication(functionMaster!.Codigo, functionVersion!, args);
                validation = gate.ValidateFunctionVersion(functionMaster.Codigo, functionVersion!, args, registry, parameterVersions, pinning, lookup);
                if (functionVersion!.Tipo.Equals("COMPOSITE", StringComparison.OrdinalIgnoreCase))
                    EnsureExactPins(functionVersion.DefinicionDsl ?? string.Empty, registry, pinning, canonicalDependencies, publicationsByKey,
                        args.Select(item => item.Codigo).ToHashSet(StringComparer.OrdinalIgnoreCase));
                else if (canonicalDependencies.Count != 0)
                    throw new InvalidOperationException("Una función nativa no admite pins de dependencia adicionales.");
            }
            else
            {
                if (canonicalDependencies.Count != 0)
                    throw new InvalidOperationException("Una versión de parámetro no admite dependencias adicionales.");
                validation = gate.ValidateParameterVersion(parameterVersion!, pinning);
            }

            if (!validation.CanPublish)
                return ServiceResult.BadRequest("La versión no superó el Publication Gate: " + string.Join("; ", validation.Errors.Select(item => $"{item.Field}:{item.Code}")));

            bool published = await _repository.PublicarRecursoCalculoAsync(kind, versionId, canonicalDto, usuarioId, ip);
            return published ? ServiceResult.Ok("La versión superó Publication Gate y su publicación quedó auditada.")
                : ServiceResult.Conflict("La versión o sus dependencias cambiaron durante la publicación; no se modificó ningún estado.");
        }
        catch (Exception ex) when (ex is InvalidOperationException or KeyNotFoundException or FormulaRuntimeException or ArgumentException or OracleException)
        { return Failure(ex); }
    }

    private async Task<(FormulaDto? Master, FormulaVersionDto? Version)> FindFormulaVersion(IReadOnlyList<FormulaDto> masters, long versionId)
    {
        foreach (FormulaDto master in masters)
        {
            FormulaVersionDto? version = (await _repository.ListarFormulaVersionesAsync(master.Id)).SingleOrDefault(item => item.Id == versionId);
            if (version is not null) return (master, version);
        }
        return (null, null);
    }

    private void EnsureExactPins(
        string expression,
        IFunctionRegistry registry,
        CalculationPinning pinning,
        IReadOnlyList<DependenciaRecursoCalculoDto> dependencies,
        IReadOnlyDictionary<string, PersistedResourcePublication> publicationsByKey,
        IReadOnlySet<string>? knownFields = null)
    {
        var expectedFunctions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var expectedParameters = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var expectedCatalogs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var transitiveExpected = new Dictionary<string, DependenciaRecursoCalculoDto>(StringComparer.Ordinal);
        var requestByKey = dependencies.ToDictionary(item => $"{item.Tipo}|{item.Codigo}", StringComparer.Ordinal);
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var activePath = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int maxDepth = new CalculationRuntimeLimits().MaxDependencyDepth;

        Collect(expression, knownFields ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase), depth: 0);

        var actualFunctions = dependencies.Where(item => item.Tipo.Equals("FUNCTION", StringComparison.OrdinalIgnoreCase)).Select(item => item.Codigo).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var actualParameters = dependencies.Where(item => item.Tipo.Equals("PARAMETER", StringComparison.OrdinalIgnoreCase)).Select(item => item.Codigo).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!expectedFunctions.SetEquals(actualFunctions) || !expectedParameters.SetEquals(actualParameters))
            throw new InvalidOperationException("Los pins de función o parámetro no coinciden exactamente con las dependencias de la expresión.");
        var actualCatalogs = dependencies.Where(item => item.Tipo.Equals("CATALOG", StringComparison.OrdinalIgnoreCase)).Select(item => item.Codigo).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!expectedCatalogs.SetEquals(actualCatalogs))
            throw new InvalidOperationException("Los pins de catálogo no coinciden exactamente con los LOOKUP directos y transitivos de la expresión.");

        void Collect(string source, IReadOnlySet<string> fields, int depth)
        {
            if (depth > maxDepth)
                throw new InvalidOperationException("La profundidad de dependencias excede el límite permitido.");

            FormulaExpressionAnalysis analysis = _formulaEngine.AnalyzeExpression(source, registry);
            foreach (string name in analysis.ReferencedNames.Where(name => !fields.Contains(name))) expectedParameters.Add(name);
            if (analysis.ReferencedCatalogs is { } catalogs)
                foreach (string catalog in catalogs) expectedCatalogs.Add(catalog);
            foreach (string name in analysis.ReferencedFunctions)
            {
                int? version = pinning.FunctionVersion(name);
                if (!version.HasValue) throw new InvalidOperationException($"La función {name} no tiene pin de versión.");
                expectedFunctions.Add(name);
                FunctionVersionDefinition definition = registry.Resolve(name, version, requirePinned: true);
                string fnKey = $"FUNCTION|{definition.Code.Trim().ToUpperInvariant()}";
                if (!publicationsByKey.TryGetValue(fnKey, out PersistedResourcePublication? pub))
                    throw new InvalidOperationException($"La dependencia de función {definition.Identity} carece de publicación durable verificable.");

                if (!definition.IsComposite)
                {
                    if (pub.Dependencies.Count != 0)
                        throw new InvalidOperationException($"La función nativa publicada {definition.Identity} contiene dependencias inválidas.");
                    continue;
                }

                if (!activePath.Add(definition.Identity))
                    throw new InvalidOperationException($"Se detectó un ciclo de dependencias transitivas que involucra a {definition.Identity}.");

                try
                {
                    var pubDepsByKey = pub.Dependencies.ToDictionary(item => $"{item.Tipo}|{item.Codigo}", StringComparer.Ordinal);
                    foreach (DependenciaRecursoCalculoDto dep in pub.Dependencies)
                    {
                        string depKey = $"{dep.Tipo}|{dep.Codigo}";
                        if (transitiveExpected.TryGetValue(depKey, out DependenciaRecursoCalculoDto? existing) && !PinsMatch(existing, dep))
                            throw new InvalidOperationException($"Conflicto de dependencias transitivas para {dep.Tipo} {dep.Codigo}: las dependencias publicadas fijan versiones o hashes incompatibles.");
                        transitiveExpected[depKey] = dep;

                        if (!requestByKey.TryGetValue(depKey, out DependenciaRecursoCalculoDto? requested) || !PinsMatch(requested, dep))
                            throw new InvalidOperationException($"El pin transitivo {dep.Tipo} {dep.Codigo}@{dep.Version} no coincide con la publicación durable de {definition.Identity}.");

                        if (dep.Tipo == "FUNCTION") expectedFunctions.Add(dep.Codigo);
                        else if (dep.Tipo == "PARAMETER") expectedParameters.Add(dep.Codigo);
                        else if (dep.Tipo == "CATALOG") expectedCatalogs.Add(dep.Codigo);
                    }

                    if (string.IsNullOrWhiteSpace(definition.DefinitionDsl))
                        throw new InvalidOperationException($"La función compuesta {definition.Identity} no tiene definición DSL.");

                    var arguments = definition.Arguments.Select(argument => argument.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);
                    FormulaExpressionAnalysis nestedAnalysis = _formulaEngine.AnalyzeExpression(definition.DefinitionDsl, registry);
                    foreach (string nestedFn in nestedAnalysis.ReferencedFunctions)
                        if (!pubDepsByKey.ContainsKey($"FUNCTION|{nestedFn.Trim().ToUpperInvariant()}"))
                            throw new InvalidOperationException($"La publicación durable de {definition.Identity} omite su dependencia de función {nestedFn}.");
                    foreach (string nestedParam in nestedAnalysis.ReferencedNames.Where(item => !arguments.Contains(item)))
                        if (!pubDepsByKey.ContainsKey($"PARAMETER|{nestedParam.Trim().ToUpperInvariant()}"))
                            throw new InvalidOperationException($"La publicación durable de {definition.Identity} omite su dependencia de parámetro {nestedParam}.");
                    if (nestedAnalysis.ReferencedCatalogs is { } nestedCatalogs)
                        foreach (string nestedCat in nestedCatalogs)
                            if (!pubDepsByKey.ContainsKey($"CATALOG|{nestedCat.Trim().ToUpperInvariant()}"))
                                throw new InvalidOperationException($"La publicación durable de {definition.Identity} omite su dependencia de catálogo {nestedCat}.");

                    if (visited.Add(definition.Identity))
                        Collect(definition.DefinitionDsl, arguments, depth + 1);
                }
                finally
                {
                    activePath.Remove(definition.Identity);
                }
            }
        }
    }

    private static bool PinsMatch(DependenciaRecursoCalculoDto a, DependenciaRecursoCalculoDto b) =>
        string.Equals(a.Tipo, b.Tipo, StringComparison.OrdinalIgnoreCase)
        && string.Equals(a.Codigo, b.Codigo, StringComparison.OrdinalIgnoreCase)
        && a.VersionId == b.VersionId
        && a.Version == b.Version
        && string.Equals(a.Hash, b.Hash, StringComparison.OrdinalIgnoreCase)
        && a.RevisionCatalogoId == b.RevisionCatalogoId
        && string.Equals(a.RuntimeHash ?? string.Empty, b.RuntimeHash ?? string.Empty, StringComparison.OrdinalIgnoreCase);

    public async Task<ServiceResult<IReadOnlyList<ParametroVersionDto>>> ListarParametroVersionesAsync(long id) => id <= 0
        ? ServiceResult<IReadOnlyList<ParametroVersionDto>>.BadRequest("El ID de parámetro es inválido.")
        : ServiceResult<IReadOnlyList<ParametroVersionDto>>.Ok(await _repository.ListarParametroVersionesAsync(id));

    private static bool IsMasterState(string? state) => state?.Trim().ToUpperInvariant() is "ACTIVE" or "INACTIVE" or "RETIRED";

    private static string? ValidarTargetsManuales(string json, IReadOnlyList<RegistrarFormulaManualDto> formulas)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            JsonElement root = document.RootElement;
            if (root.TryGetProperty("definicionFormulario", out JsonElement nested)) root = nested;
            var fields = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
            if (root.TryGetProperty("secciones", out JsonElement sections) && sections.ValueKind == JsonValueKind.Array)
                foreach (JsonElement section in sections.EnumerateArray())
                    if (section.TryGetProperty("campos", out JsonElement items) && items.ValueKind == JsonValueKind.Array)
                        foreach (JsonElement field in items.EnumerateArray())
                        {
                            string? key = JsonText(field, "clave") ?? JsonText(field, "rutaDatos") ?? JsonText(field, "identificador");
                            if (!string.IsNullOrWhiteSpace(key)) fields.TryAdd(key, field);
                        }

            foreach (RegistrarFormulaManualDto formula in formulas)
            {
                if (!fields.TryGetValue(formula.CampoClave, out JsonElement field))
                    return $"El campo '{formula.CampoClave}' no existe en la definición del formulario.";
                string type = (JsonText(field, "tipo") ?? string.Empty).Trim().ToLowerInvariant().Replace('_', '-');
                if (type is not ("formula" or "calculado" or "calculo-sistema" or "texto-calculado"))
                    return $"El campo '{formula.CampoClave}' no es un campo calculado compatible.";
                if (TieneMetadataCentralManual(field))
                    return $"El campo '{formula.CampoClave}' contiene identidad de fórmula central; desvincúlela antes de usar fórmula manual.";
            }
            return null;
        }
        catch (JsonException ex) { return $"La definición del formulario no es JSON válida: {ex.Message}"; }
    }

    private static string? JsonText(JsonElement element, string property) =>
        element.TryGetProperty(property, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()?.Trim()
            : null;

    private static bool TieneMetadataCentralManual(JsonElement field)
    {
        foreach (string property in new[] { "formulaId", "formulaVersionId", "formulaCodigo", "formulaVersion" })
        {
            if (!field.TryGetProperty(property, out JsonElement value) || value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
                continue;

            if (value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(value.GetString())) return true;
            if (value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out decimal number) && number != 0) return true;
            if (value.ValueKind is JsonValueKind.True or JsonValueKind.False) return true;
        }
        return false;
    }
    private static async Task<ServiceResult> ChangeVersion(long id, CambiarEstadoConfiguracionDto dto, Func<long, string, int, Task<bool>> change)
    {
        if (dto is null) return ServiceResult.BadRequest("El estado de versión es obligatorio.");
        if (dto.Estado?.Trim().Equals("PUBLISHED", StringComparison.OrdinalIgnoreCase) == true)
            return ServiceResult.BadRequest("La publicación requiere validación del Publication Gate único.");
        if (id <= 0 || string.IsNullOrWhiteSpace(dto.Estado) || !VersionStates.Contains(dto.Estado)) return ServiceResult.BadRequest("Estado de versión inválido.");
        try { return await Changed(await change(id, dto.Estado.Trim().ToUpperInvariant(), dto.VersionRow)); }
        catch (Exception ex) { return Failure(ex); }
    }
    private static async Task<ServiceResult> DiscardVersion(long id, CambiarEstadoConfiguracionDto dto, Func<long, int, Task<bool>> discard)
    {
        if (dto is null || id <= 0 || dto.VersionRow < 1 || !string.Equals(dto.Estado?.Trim(), "ARCHIVED", StringComparison.OrdinalIgnoreCase))
            return ServiceResult.BadRequest("El descarte requiere una versión de fila válida.");
        try { return await Changed(await discard(id, dto.VersionRow)); }
        catch (Exception ex) { return Failure(ex); }
    }
    private static async Task<ServiceResult> DeleteDraftVersion(long id, EliminarBorradorConfiguracionDto dto, Func<long, EliminarBorradorConfiguracionDto, Task<bool>> delete)
    {
        if (dto is null || id <= 0 || dto.VersionRow < 1)
            return ServiceResult.BadRequest("La eliminación requiere una versión de fila válida.");
        try { return await Changed(await delete(id, dto)); }
        catch (Exception ex) { return Failure(ex); }
    }
    private static async Task<ServiceResult<T>> Found<T>(Task<T?> task, string message) where T : class => (await task) is { } item
        ? ServiceResult<T>.Ok(item)
        : ServiceResult<T>.NotFound(message);
    private static Task<ServiceResult> Changed(bool changed) => Task.FromResult(changed ? ServiceResult.Ok() : ServiceResult.Conflict("El recurso no existe, no está en borrador o fue modificado por otra operación."));
    private static ServiceResult Failure(Exception ex) => ex switch
    {
        CalculoConfiguracionAuthorizationException => ServiceResult.Forbidden(ex.Message),
        CalculoConfiguracionConflictException => ServiceResult.Conflict(ex.Message),
        InvalidOperationException or FormulaRuntimeException or ArgumentException => ServiceResult.BadRequest(ex.Message),
        KeyNotFoundException => ServiceResult.NotFound(ex.Message),
        OracleException oracle when oracle.Number is 1 or 2291 or 2292 => ServiceResult.Conflict("La operación viola una regla de integridad o un recurso ya existe."),
        DBConcurrencyException => ServiceResult.Conflict("El recurso fue modificado por otra operación."),
        _ => throw ex
    };
    private static ServiceResult<T> Failure<T>(Exception ex) => ex switch
    {
        CalculoConfiguracionConflictException => ServiceResult<T>.Conflict(ex.Message),
        InvalidOperationException => ServiceResult<T>.BadRequest(ex.Message),
        KeyNotFoundException => ServiceResult<T>.NotFound(ex.Message),
        OracleException oracle when oracle.Number is 1 or 2291 or 2292 => ServiceResult<T>.Conflict("La operación viola una regla de integridad o un recurso ya existe."),
        DBConcurrencyException => ServiceResult<T>.Conflict("El recurso fue modificado por otra operación."),
        _ => throw ex
    };
}

public static class InstitutionalFormulaTraceabilityMapper
{
    public static FormulaDto Enrich(FormulaDto formula)
    {
        ArgumentNullException.ThrowIfNull(formula);
        var definition = InstitutionalFormulaDataset.All.SingleOrDefault(item =>
            string.Equals(item.Code, formula.Codigo, StringComparison.OrdinalIgnoreCase));
        formula.ReferenciaInstitucional = definition is null ? null : new ReferenciaFormulaInstitucionalDto
        {
            Numero = definition.Number,
            TargetField = definition.TargetField,
            SourceCell = definition.SourceCell,
            ExcelColumn = ExtractExcelColumn(definition.SourceCell)
        };
        return formula;
    }

    private static string ExtractExcelColumn(string sourceCell)
    {
        var separator = sourceCell.LastIndexOf('!');
        var address = separator >= 0 ? sourceCell[(separator + 1)..] : string.Empty;
        var column = new string(address.TakeWhile(char.IsLetter).ToArray());
        if (column.Length == 0 || !address.AsSpan(column.Length).ToString().All(char.IsDigit))
            throw new InvalidOperationException($"La celda fuente institucional '{sourceCell}' no tiene formato válido.");
        return column;
    }
}
