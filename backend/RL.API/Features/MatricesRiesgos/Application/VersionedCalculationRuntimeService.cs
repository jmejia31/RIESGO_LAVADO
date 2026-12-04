using System.Text.Json;
using System.Text.RegularExpressions;
using System.Globalization;
using RL.API.Features.Catalogos.Contracts;
using RL.API.Features.MatricesRiesgos.Contracts;
using RL.API.Features.MatricesRiesgos.Domain;
using RL.API.Features.MatricesRiesgos.Persistence;
using CatalogElement = RL.API.Features.Catalogos.Contracts.ElementoCatalogoMatricesDto;

namespace RL.API.Features.MatricesRiesgos.Application;

public sealed record GovernedCalculationResult(bool IsGoverned, FormulaEvaluationResult? Evaluation);

/// <summary>Construye el único runtime pinneado de una versión de formulario y evalúa sus bindings FUS.</summary>
public sealed class VersionedCalculationRuntimeService
{
    private static readonly Regex Sha256 = new("^[0-9A-Fa-f]{64}$", RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private readonly ICalculoConfiguracionRepository _configuration;
    private readonly DbDrivenCalculationRuntimeFactory _factory;
    private readonly FormulaEngine _engine;
    private readonly PublicationGate _publicationGate;

    public VersionedCalculationRuntimeService(ICalculoConfiguracionRepository configuration, DbDrivenCalculationRuntimeFactory factory, FormulaEngine? engine = null)
    {
        _configuration = configuration;
        _factory = factory;
        _engine = engine ?? new FormulaEngine();
        _publicationGate = new PublicationGate(_engine);
    }

    public async Task<GovernedCalculationResult> CalculateAsync(
        long versionFormularioId,
        string definitionJson,
        string answersJson,
        IReadOnlyDictionary<string, bool>? controlPresence = null,
        IReadOnlyDictionary<string, FormulaValue>? supplementalContext = null,
        Func<Task<string?>>? loadRiskMasterName = null)
    {
        IReadOnlyList<FormulaBindingDto> bindings = await _configuration.ListarFormulaBindingsPorVersionFormularioAsync(versionFormularioId);
        IReadOnlyList<CentralFormulaDeclaration> declarations;
        try
        {
            declarations = ReadCentralFormulaDeclarations(definitionJson);
            ValidateCentralFormulaBindingParity(declarations, bindings);
        }
        catch (JsonException exception)
        {
            throw new InvalidOperationException("La definición del formulario contiene JSON inválido.", exception);
        }
        if (bindings.Count == 0) return new(false, null);

        (IReadOnlyList<GovernedFormulaBinding> formulas, FormulaRuntimeOptions runtime, HashSet<string> targets) =
            await PrepareAsync(versionFormularioId, definitionJson, bindings, declarations.Count > 0);
        IReadOnlyList<FormulaDiagnostic> diagnostics = _engine.ValidateGovernedDefinition(definitionJson, formulas, runtime);
        if (diagnostics.Count > 0)
            throw new InvalidOperationException(string.Join("; ", diagnostics.Select(diagnostic => $"{diagnostic.Field}: {diagnostic.Message}")));

        using JsonDocument answers = JsonDocument.Parse(string.IsNullOrWhiteSpace(answersJson) ? "{}" : answersJson);
        if (answers.RootElement.ValueKind != JsonValueKind.Object)
            throw new InvalidOperationException("Las respuestas de una versión gobernada deben ser un objeto JSON.");
        Dictionary<string, string> declaredFields = ReadFieldKeys(definitionJson);
        foreach (JsonProperty property in answers.RootElement.EnumerateObject())
        {
            if (!declaredFields.ContainsKey(property.Name))
                throw new InvalidOperationException($"La respuesta '{property.Name}' no está declarada en la versión del formulario.");
            if (InstitutionalCalculationContextKeys.Reserved.Contains(property.Name))
                throw new InvalidOperationException($"La respuesta '{property.Name}' es contexto reservado del cálculo y no puede enviarla el cliente.");
            if (targets.Contains(property.Name))
                throw new InvalidOperationException($"El resultado calculado '{property.Name}' no puede enviarse como respuesta del cliente.");
        }

        var context = new Dictionary<string, FormulaValue>(StringComparer.OrdinalIgnoreCase);
        if (controlPresence is not null)
            foreach ((string key, bool present) in controlPresence)
            {
                if (!InstitutionalCalculationContextKeys.Reserved.Contains(key))
                    throw new InvalidOperationException("El contexto suplementario contiene una clave no autorizada.");
                context[key] = present ? FormulaValue.TextValue("1") : FormulaValue.TextValue(string.Empty);
            }
        if (supplementalContext is not null)
            foreach ((string key, FormulaValue value) in supplementalContext)
            {
                if (!InstitutionalCalculationContextKeys.Reserved.Contains(key))
                    throw new InvalidOperationException("El contexto suplementario contiene una clave no autorizada.");
                context[key] = value;
            }

        if (!context.ContainsKey(InstitutionalCalculationContextKeys.RiskMasterName)
            && formulas.Any(formula => _engine.AnalyzeExpression(formula.Expression, runtime.Registry)
                .ReferencedNames.Contains(InstitutionalCalculationContextKeys.RiskMasterName)))
        {
            string? officialName = loadRiskMasterName is null ? null : await loadRiskMasterName();
            if (string.IsNullOrWhiteSpace(officialName))
                throw new InvalidOperationException("No se pudo recuperar el nombre oficial del riesgo maestro requerido por el cálculo.");
            context[InstitutionalCalculationContextKeys.RiskMasterName] = FormulaValue.TextValue(officialName);
        }

        FormulaEvaluationResult result = _engine.EvaluateGoverned(definitionJson, answersJson, formulas, runtime, context);
        return new(true, result);
    }

    public async Task<IReadOnlyList<FormulaDiagnostic>> ValidateForPublicationAsync(long versionFormularioId, string definitionJson)
    {
        IReadOnlyList<FormulaBindingDto> bindings = await _configuration.ListarFormulaBindingsPorVersionFormularioAsync(versionFormularioId);
        try
        {
            IReadOnlyList<CentralFormulaDeclaration> declarations = ReadCentralFormulaDeclarations(definitionJson);
            if (bindings.Count == 0 && declarations.Count > 0)
                return [new(FormulaErrorCode.FORMULA_ARGUMENT_INVALID, "RL_MR_FORMULA_USOS", "La definición declara fórmulas centrales pero no tiene vinculaciones persistidas.")];
            ValidateCentralFormulaBindingParity(declarations, bindings);
            if (bindings.Count == 0) return [];
            (IReadOnlyList<GovernedFormulaBinding> formulas, FormulaRuntimeOptions runtime, _) =
                await PrepareAsync(versionFormularioId, definitionJson, bindings, declarations.Count > 0);
            IReadOnlyList<FormulaDiagnostic> runtimeDiagnostics = _engine.ValidateGovernedDefinition(definitionJson, formulas, runtime);
            return _publicationGate.ValidatePublishedRuntimeBindings(formulas, runtime.Pinning!, runtimeDiagnostics).Errors;
        }
        catch (Exception exception) when (exception is InvalidOperationException or FormulaRuntimeException or JsonException)
        {
            return [new(FormulaErrorCode.FORMULA_ARGUMENT_INVALID, "runtimeCalculo", exception.Message)];
        }
    }

    /// <summary>
    /// Reconciles executable formula usages from the persisted central declarations
    /// when an administrator explicitly publishes a form. Draft formulas are never
    /// promoted here: the repository accepts only active, published formula versions.
    /// </summary>
    public async Task<IReadOnlyList<FormulaDiagnostic>> ReconcileFormulaUsagesForPublicationAsync(
        long versionFormularioId,
        string definitionJson,
        long usuarioId,
        string? ip)
    {
        try
        {
            IReadOnlyList<CentralFormulaDeclaration> declarations = ReadCentralFormulaDeclarations(definitionJson);
            // Legacy inline formula usages are intentionally left alone during migration.
            if (declarations.Count == 0) return [];

            IReadOnlyList<FormulaBindingDto> current = await _configuration.ListarFormulaBindingsPorVersionFormularioAsync(versionFormularioId);
            try
            {
                ValidateCentralFormulaBindingParity(declarations, current);
                return [];
            }
            catch (InvalidOperationException)
            {
                IReadOnlyList<CrearFormulaUsoDto> expected = declarations.Select(declaration => new CrearFormulaUsoDto
                {
                    VersionFormularioId = versionFormularioId,
                    CampoClave = declaration.TargetField,
                    FormulaVersionId = declaration.FormulaVersionId
                }).ToArray();

                // This operation is transactional and rechecks that every formula
                // version is ACTIVE/PUBLISHED. On any failure, the previous FUS set remains intact.
                await _configuration.ReemplazarFormulaUsosAsync(versionFormularioId, expected, usuarioId, ip);
                IReadOnlyList<FormulaBindingDto> persisted = await _configuration.ListarFormulaBindingsPorVersionFormularioAsync(versionFormularioId);
                ValidateCentralFormulaBindingParity(declarations, persisted);
                return [];
            }
        }
        catch (Exception exception) when (exception is InvalidOperationException or FormulaRuntimeException or JsonException or KeyNotFoundException)
        {
            return [new(
                FormulaErrorCode.FORMULA_ARGUMENT_INVALID,
                "RL_MR_FORMULA_USOS",
                $"No se pudieron reconciliar las vinculaciones ejecutables con las declaraciones del formulario. Verifique que cada versión exacta esté PUBLICADA y activa; no se publicaron fórmulas en borrador. Detalle: {exception.Message}")];
        }
    }

    private static void ValidateCentralFormulaBindingParity(
        IReadOnlyList<CentralFormulaDeclaration> declarations,
        IReadOnlyList<FormulaBindingDto> bindings)
    {
        // Historical inline definitions can still have repository bindings
        // while they are being migrated.  The strict parity rule applies as
        // soon as the definition declares a central formula identity.
        if (declarations.Count == 0) return;

        if (declarations.Count != bindings.Count)
            throw new InvalidOperationException("La definición central y RL_MR_FORMULA_USOS no tienen la misma cantidad de vinculaciones.");

        foreach (CentralFormulaDeclaration declaration in declarations)
        {
            int matches = bindings.Count(binding =>
                binding.CampoClave.Equals(declaration.TargetField, StringComparison.OrdinalIgnoreCase)
                && binding.FormulaVersionId == declaration.FormulaVersionId
                && binding.FormulaCodigo.Equals(declaration.FormulaCodigo, StringComparison.OrdinalIgnoreCase)
                && binding.FormulaVersion == declaration.FormulaVersion);
            if (matches != 1)
                throw new InvalidOperationException($"La vinculación central de '{declaration.TargetField}' no coincide exactamente con RL_MR_FORMULA_USOS.");
        }
    }

    private static IReadOnlyList<CentralFormulaDeclaration> ReadCentralFormulaDeclarations(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        JsonElement root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
            throw new InvalidOperationException("La definición del formulario debe ser un objeto JSON.");
        if (root.TryGetProperty("definicionFormulario", out JsonElement nested)) root = nested;
        var declarations = new List<CentralFormulaDeclaration>();
        var targets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (root.ValueKind != JsonValueKind.Object)
            throw new InvalidOperationException("La definición interna del formulario debe ser un objeto JSON.");
        if (!root.TryGetProperty("secciones", out JsonElement sections) || sections.ValueKind != JsonValueKind.Array)
            return declarations;

        foreach (JsonElement section in sections.EnumerateArray())
        {
            if (!section.TryGetProperty("campos", out JsonElement fields) || fields.ValueKind != JsonValueKind.Array) continue;
            foreach (JsonElement field in fields.EnumerateArray())
            {
                string? mode = GetText(field, "formulaModo");
                bool hasCentralMetadata = field.TryGetProperty("formulaId", out _)
                    || field.TryGetProperty("formulaVersionId", out _)
                    || field.TryGetProperty("formulaCodigo", out _)
                    || field.TryGetProperty("formulaVersion", out _);
                if (!string.Equals(mode, "central", StringComparison.OrdinalIgnoreCase) && !hasCentralMetadata)
                    continue;

                string? target = GetText(field, "clave") ?? GetText(field, "rutaDatos") ?? GetText(field, "identificador");
                string? code = GetText(field, "formulaCodigo");
                if (string.Equals(mode, "manual", StringComparison.OrdinalIgnoreCase)
                    || string.IsNullOrWhiteSpace(target)
                    || string.IsNullOrWhiteSpace(code)
                    || !field.TryGetProperty("formulaVersionId", out JsonElement versionId)
                    || versionId.ValueKind != JsonValueKind.Number
                    || !versionId.TryGetInt64(out long parsedVersionId)
                    || parsedVersionId <= 0
                    || !field.TryGetProperty("formulaVersion", out JsonElement versionJson)
                    || versionJson.ValueKind != JsonValueKind.Number
                    || !versionJson.TryGetInt32(out int version)
                    || version <= 0)
                    throw new InvalidOperationException($"La declaración central de '{target}' debe identificar el código, ID y número de versión de la fórmula.");
                if (!targets.Add(target))
                    throw new InvalidOperationException($"La declaración central de '{target}' está duplicada.");
                declarations.Add(new(target, parsedVersionId, code, version));
            }
        }
        return declarations;
    }

    private sealed record CentralFormulaDeclaration(
        string TargetField,
        long FormulaVersionId,
        string FormulaCodigo,
        int FormulaVersion);

    internal static async Task<string?> LoadRiskMasterNameAsync(IMatricesRiesgosGestionRepository? repository, long riskId) =>
        repository is not null && riskId > 0
            ? (await repository.ObtenerRiesgoAsync(riskId))?.RieNombre
            : null;

    private async Task<(IReadOnlyList<GovernedFormulaBinding> Bindings, FormulaRuntimeOptions Runtime, HashSet<string> Targets)> PrepareAsync(
        long versionFormularioId,
        string definitionJson,
        IReadOnlyList<FormulaBindingDto> sourceBindings,
        bool declaresCentralFormulas)
    {
        Dictionary<string, string> fields = ReadFieldKeys(definitionJson);
        var targets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var formulas = new List<GovernedFormulaBinding>();
        foreach (FormulaBindingDto binding in sourceBindings)
        {
            string target = binding.CampoClave.Trim();
            if (binding.VersionFormularioId != versionFormularioId
                || string.IsNullOrWhiteSpace(target)
                || !targets.Add(target)
                || !fields.ContainsKey(target))
                throw new InvalidOperationException($"El binding de fórmula para '{target}' es inválido, duplicado o no está declarado en el formulario.");
            if (!binding.EstadoFormula.Equals("ACTIVE", StringComparison.OrdinalIgnoreCase)
                || !binding.EstadoVersion.Equals("PUBLISHED", StringComparison.OrdinalIgnoreCase)
                || !Sha256.IsMatch(binding.Hash))
                throw new InvalidOperationException($"La dependencia {binding.FormulaCodigo}@{binding.FormulaVersion} no está activa/publicada o carece de hash SHA-256 válido.");
            formulas.Add(new(target, binding.FormulaCodigo, binding.FormulaVersion, binding.Expresion,
                binding.TipoResultado, binding.EstadoVersion, binding.EstadoFormula, binding.Hash));
        }

        (Dictionary<string, int> functions, Dictionary<string, int> parameters, IReadOnlyList<CatalogSnapshot> catalogs,
            Dictionary<string, string> catalogPins) = ReadRuntimePins(definitionJson);
        ValidateEffectivenessCatalogParity(catalogs);
        var formulaVersions = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (IGrouping<string, GovernedFormulaBinding> group in formulas.GroupBy(binding => binding.FormulaCode, StringComparer.OrdinalIgnoreCase))
        {
            int[] versions = group.Select(binding => binding.FormulaVersion).Distinct().ToArray();
            if (versions.Length != 1) throw new InvalidOperationException($"Los bindings de '{group.Key}' fijan versiones incompatibles.");
            formulaVersions.Add(group.Key, versions[0]);
        }
        var pinning = new CalculationPinning(functions, parameters, catalogPins,
            published: true, formulaVersions: formulaVersions);
        FormulaRuntimeOptions runtime = await _factory.CreatePublishedAsync(pinning, catalogs);
        if (declaresCentralFormulas)
        {
            foreach (GovernedFormulaBinding binding in formulas)
            {
                InstitutionalFormulaDefinition? institutional = InstitutionalFormulaDataset.All.FirstOrDefault(definition =>
                    definition.Code.Equals(binding.FormulaCode, StringComparison.OrdinalIgnoreCase));
                if (institutional is null) continue;
                if (!institutional.TargetField.Equals(binding.TargetField, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException($"La fórmula institucional '{binding.FormulaCode}' no corresponde al destino '{binding.TargetField}'.");
                FormulaExpressionAnalysis analysis = _engine.AnalyzeExpression(binding.Expression, runtime.Registry);
                if (analysis.ReferencedNames.Any(name => InstitutionalFormulaReferenceResolver.HasDeclaredAliasCollision(name, fields)))
                    throw new InvalidOperationException($"La fórmula institucional '{binding.FormulaCode}' tiene un alias ambiguo con una clave canónica del formulario.");
            }
        }
        return (formulas, runtime, targets);
    }

    private static void ValidateEffectivenessCatalogParity(IReadOnlyList<CatalogSnapshot> catalogs)
    {
        string[] codes = ["CAT_EFECTIVIDAD_ESCALA", "CAT_EFECTIVIDAD_NIVEL", "CAT_EFECTIVIDAD_PORCENTAJE"];
        Dictionary<string, CatalogSnapshot> byCode = catalogs.ToDictionary(catalog => catalog.Code, StringComparer.OrdinalIgnoreCase);
        CatalogSnapshot[] present = codes.Where(byCode.ContainsKey).Select(code => byCode[code]).ToArray();
        if (present.Length == 0) return;
        if (present.Length != codes.Length)
            throw new InvalidOperationException("Los tres catálogos de efectividad deben estar presentes como un conjunto versionado.");

        CatalogElement[] scale = Ordered(present[0]);
        CatalogElement[] levels = Ordered(present[1]);
        CatalogElement[] percentages = Ordered(present[2]);
        if (scale.Length == 0 || levels.Length != scale.Length || percentages.Length != scale.Length)
            throw new InvalidOperationException("Los catálogos de efectividad deben tener la misma cantidad de elementos.");

        for (int index = 0; index < scale.Length; index++)
        {
            if (!scale[index].Activo || !levels[index].Activo || !percentages[index].Activo
                || !scale[index].Codigo.Equals(levels[index].Codigo, StringComparison.Ordinal)
                || !scale[index].Codigo.Equals(percentages[index].Codigo, StringComparison.Ordinal))
                throw new InvalidOperationException("Los catálogos de efectividad deben conservar exactamente el mismo conjunto y orden de códigos activos.");
            if (!int.TryParse(levels[index].Valor, NumberStyles.Integer, CultureInfo.InvariantCulture, out _)
                || !double.TryParse(percentages[index].Valor, NumberStyles.Float, CultureInfo.InvariantCulture, out double ratio)
                || !double.IsFinite(ratio) || ratio is < 0d or > 1d)
                throw new InvalidOperationException("Los niveles deben ser enteros y los porcentajes de efectividad deben ser proporciones entre 0 y 1.");
        }

        static CatalogElement[] Ordered(CatalogSnapshot catalog) => catalog.Elements
            .OrderBy(element => element.Orden)
            .ThenBy(element => element.Codigo, StringComparer.Ordinal)
            .ToArray();
    }

    private static Dictionary<string, string> ReadFieldKeys(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        JsonElement root = document.RootElement;
        if (root.TryGetProperty("definicionFormulario", out JsonElement nested)) root = nested;
        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!root.TryGetProperty("secciones", out JsonElement sections) || sections.ValueKind != JsonValueKind.Array)
            throw new InvalidOperationException("La definición gobernada no tiene secciones de formulario.");
        foreach (JsonElement section in sections.EnumerateArray())
            if (section.TryGetProperty("campos", out JsonElement items) && items.ValueKind == JsonValueKind.Array)
                foreach (JsonElement field in items.EnumerateArray())
                {
                    string? key = GetText(field, "clave") ?? GetText(field, "rutaDatos") ?? GetText(field, "identificador");
                    if (string.IsNullOrWhiteSpace(key) || !fields.TryAdd(key, key))
                        throw new InvalidOperationException("La definición gobernada contiene una clave vacía o duplicada.");
                }
        return fields;
    }

    private static (Dictionary<string, int> Functions, Dictionary<string, int> Parameters, IReadOnlyList<CatalogSnapshot> Catalogs,
        Dictionary<string, string> CatalogPins) ReadRuntimePins(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        JsonElement root = document.RootElement;
        if (!root.TryGetProperty("runtimeCalculo", out JsonElement runtime) || runtime.ValueKind != JsonValueKind.Object)
            throw new InvalidOperationException("La versión gobernada no declara runtimeCalculo.");
        var functions = ReadVersions(runtime, "funciones");
        var parameters = ReadVersions(runtime, "parametros");
        if (!runtime.TryGetProperty("catalogos", out JsonElement hashes) || hashes.ValueKind != JsonValueKind.Object)
            throw new InvalidOperationException("runtimeCalculo.catalogos debe declarar los snapshots fijados.");
        var catalogs = ReadCatalogs(root);
        var catalogPins = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        Dictionary<string, CatalogSnapshot> byCode = catalogs.ToDictionary(catalog => catalog.Code, StringComparer.OrdinalIgnoreCase);
        foreach (JsonProperty hash in hashes.EnumerateObject())
        {
            if (hash.Value.ValueKind != JsonValueKind.String || hash.Value.GetString() is not string digest
                || !Sha256.IsMatch(digest) || !catalogPins.TryAdd(hash.Name, digest))
                throw new InvalidOperationException($"El pin de catálogo '{hash.Name}' es inválido o está duplicado.");
            if (!byCode.TryGetValue(hash.Name, out CatalogSnapshot? catalog))
                throw new InvalidOperationException($"Falta el snapshot versionado del catálogo '{hash.Name}'.");
            if (!CatalogSnapshotHasher.Compute(catalog).Equals(digest, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"El hash del snapshot '{hash.Name}' no coincide con runtimeCalculo.");
        }
        return (functions, parameters, catalogs, catalogPins);
    }

    private static Dictionary<string, int> ReadVersions(JsonElement runtime, string propertyName)
    {
        if (!runtime.TryGetProperty(propertyName, out JsonElement versions) || versions.ValueKind != JsonValueKind.Object)
            throw new InvalidOperationException($"runtimeCalculo.{propertyName} debe ser un objeto de versiones fijadas.");
        var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (JsonProperty version in versions.EnumerateObject())
            if (string.IsNullOrWhiteSpace(version.Name) || !version.Value.TryGetInt32(out int number) || number < 1 || !result.TryAdd(version.Name, number))
                throw new InvalidOperationException($"La versión fijada '{propertyName}.{version.Name}' es inválida o duplicada.");
        return result;
    }

    private static IReadOnlyList<CatalogSnapshot> ReadCatalogs(JsonElement root)
    {
        var catalogs = new List<CatalogSnapshot>();
        if (!root.TryGetProperty("catalogos", out JsonElement values) || values.ValueKind != JsonValueKind.Array)
            throw new InvalidOperationException("La versión gobernada debe declarar sus catálogos en VER_JSON.");
        foreach (JsonElement catalog in values.EnumerateArray())
        {
            string code = GetText(catalog, "codigo") ?? string.Empty;
            bool active = !catalog.TryGetProperty("activo", out JsonElement activeJson) || activeJson.ValueKind != JsonValueKind.False;
            if (string.IsNullOrWhiteSpace(code) || !catalog.TryGetProperty("elementos", out JsonElement items) || items.ValueKind != JsonValueKind.Array)
                throw new InvalidOperationException("Un catálogo versionado carece de código o elementos.");
            var elements = new List<CatalogElement>();
            long id = 1;
            foreach (JsonElement item in items.EnumerateArray())
            {
                string itemCode = GetText(item, "codigo") ?? string.Empty;
                string value = GetText(item, "valor") ?? string.Empty;
                int order = item.TryGetProperty("orden", out JsonElement orderJson) && orderJson.TryGetInt32(out int parsedOrder) ? parsedOrder : 0;
                bool itemActive = !item.TryGetProperty("activo", out JsonElement itemActiveJson) || itemActiveJson.ValueKind != JsonValueKind.False;
                if (string.IsNullOrWhiteSpace(itemCode) || !elements.All(element => !element.Codigo.Equals(itemCode, StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidOperationException($"El catálogo '{code}' tiene un código de elemento vacío o duplicado.");
                elements.Add(new(id++, itemCode, value, order, itemActive));
            }
            catalogs.Add(new(code, active, elements));
        }
        if (catalogs.Select(catalog => catalog.Code).Distinct(StringComparer.OrdinalIgnoreCase).Count() != catalogs.Count)
            throw new InvalidOperationException("La definición contiene códigos de catálogo duplicados.");
        return catalogs;
    }

    private static string? GetText(JsonElement element, string property) =>
        element.TryGetProperty(property, out JsonElement value) && value.ValueKind == JsonValueKind.String ? value.GetString()?.Trim() : null;
}
