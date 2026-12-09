using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using RL.API.Features.MatricesRiesgos.Contracts;

namespace RL.API.Features.MatricesRiesgos.Domain;

public static partial class CalculoConfiguracionValidation
{
    private static readonly HashSet<string> Types = new(StringComparer.OrdinalIgnoreCase)
    { "INTEGER", "DECIMAL", "BOOLEAN", "TEXT", "DATE" };

    private static readonly HashSet<string> AllowedCalculationCatalogRoles = new(StringComparer.OrdinalIgnoreCase)
    { "CALCULO", "CALCULATION", "BOTH", "MIXTO", "CALCULO_Y_CAPTURA", "RISK_LEVEL", "CONTROL_EFFECTIVENESS", "CONTROL_WEIGHT" };

    private static readonly HashSet<string> AllowedDependencyTypes = new(StringComparer.OrdinalIgnoreCase)
    { "FUNCTION", "PARAMETER", "CATALOG" };

    private static readonly IReadOnlyDictionary<string, InstitutionalNativeSeedSpec> InstitutionalNativeSeedSpecs =
        new Dictionary<string, InstitutionalNativeSeedSpec>(StringComparer.OrdinalIgnoreCase)
        {
            ["IF"] = new(
                "IF_V1", "DECIMAL", 3, 3,
                """{"minArity":3,"maxArity":3,"arguments":[{"position":1,"code":"CONDITION","type":"BOOLEAN"},{"position":2,"code":"TRUE_VALUE","type":"VALUE"},{"position":3,"code":"FALSE_VALUE","type":"VALUE"}]}""",
                [new(1, "CONDITION", "BOOLEAN", true, false), new(2, "TRUE_VALUE", "DECIMAL", true, false), new(3, "FALSE_VALUE", "DECIMAL", true, false)]),
            ["IFERROR"] = new(
                "IFERROR_V1", "DECIMAL", 2, 2,
                """{"minArity":2,"maxArity":2,"arguments":[{"position":1,"code":"VALUE","type":"VALUE"},{"position":2,"code":"FALLBACK","type":"VALUE"}]}""",
                [new(1, "VALUE", "DECIMAL", true, false), new(2, "FALLBACK", "DECIMAL", true, false)]),
            ["ROUND"] = new(
                "ROUND_V1", "DECIMAL", 2, 2,
                """{"minArity":2,"maxArity":2,"arguments":[{"position":1,"code":"VALUE","type":"DECIMAL"},{"position":2,"code":"DIGITS","type":"INTEGER"}]}""",
                [new(1, "VALUE", "DECIMAL", true, false), new(2, "DIGITS", "INTEGER", true, false)]),
            ["ROUNDDOWN"] = new(
                "ROUNDDOWN_V1", "DECIMAL", 2, 2,
                """{"minArity":2,"maxArity":2,"arguments":[{"position":1,"code":"VALUE","type":"DECIMAL"},{"position":2,"code":"DIGITS","type":"INTEGER"}]}""",
                [new(1, "VALUE", "DECIMAL", true, false), new(2, "DIGITS", "INTEGER", true, false)]),
            ["MAX"] = new(
                "MAX_V1", "DECIMAL", 1, null,
                """{"minArity":1,"maxArity":null,"arguments":[{"position":1,"code":"VALUES","type":"DECIMAL","variadic":true}]}""",
                [new(1, "VALUES", "DECIMAL", true, true)]),
            ["MIN"] = new(
                "MIN_V1", "DECIMAL", 1, null,
                """{"minArity":1,"maxArity":null,"arguments":[{"position":1,"code":"VALUES","type":"DECIMAL","variadic":true}]}""",
                [new(1, "VALUES", "DECIMAL", true, true)]),
            ["MOD"] = new(
                "MOD_V1", "DECIMAL", 2, 2,
                """{"minArity":2,"maxArity":2,"arguments":[{"position":1,"code":"VALUE","type":"DECIMAL"},{"position":2,"code":"DIVISOR","type":"DECIMAL"}]}""",
                [new(1, "VALUE", "DECIMAL", true, false), new(2, "DIVISOR", "DECIMAL", true, false)]),
            ["OR"] = new(
                "OR_V1", "BOOLEAN", 1, null,
                """{"minArity":1,"maxArity":null,"arguments":[{"position":1,"code":"VALUES","type":"BOOLEAN","variadic":true}]}""",
                [new(1, "VALUES", "BOOLEAN", true, true)]),
            ["AND"] = new(
                "AND_V1", "BOOLEAN", 1, null,
                """{"minArity":1,"maxArity":null,"arguments":[{"position":1,"code":"VALUES","type":"BOOLEAN","variadic":true}]}""",
                [new(1, "VALUES", "BOOLEAN", true, true)]),
            ["LOOKUP"] = new(
                "LOOKUP_V1", "VALUE", 2, 3,
                """{"minArity":2,"maxArity":3,"arguments":[{"position":1,"code":"CATALOG","type":"TEXT"},{"position":2,"code":"INPUT","type":"VALUE"},{"position":3,"code":"RESULT_FIELD","type":"TEXT"}]}""",
                [new(1, "CATALOG", "TEXT", true, false), new(2, "INPUT", "VALUE", true, false), new(3, "RESULT_FIELD", "TEXT", false, false)])
        };

    private static readonly IReadOnlyDictionary<string, IReadOnlySet<string>> AllowedVersionTransitions =
        new Dictionary<string, IReadOnlySet<string>>(StringComparer.OrdinalIgnoreCase)
        {
            ["DRAFT"] = new HashSet<string>(["IN_REVIEW"], StringComparer.OrdinalIgnoreCase),
            ["IN_REVIEW"] = new HashSet<string>(["DRAFT", "APPROVED"], StringComparer.OrdinalIgnoreCase),
            ["APPROVED"] = new HashSet<string>(["DRAFT", "PUBLISHED"], StringComparer.OrdinalIgnoreCase),
            ["PUBLISHED"] = new HashSet<string>(["RETIRED"], StringComparer.OrdinalIgnoreCase),
            ["RETIRED"] = new HashSet<string>(["ARCHIVED"], StringComparer.OrdinalIgnoreCase),
            ["ARCHIVED"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        };

    [GeneratedRegex("^[A-Z][A-Z0-9_]{0,79}$", RegexOptions.CultureInvariant)]
    private static partial Regex CodeRegex();

    [GeneratedRegex("^[0-9A-Fa-f]{64}$", RegexOptions.CultureInvariant)]
    private static partial Regex Sha256Regex();

    public static bool IsValidSha256(string? value) =>
        !string.IsNullOrWhiteSpace(value) && Sha256Regex().IsMatch(value.Trim());

    public static string NormalizeCode(string? value, string field)
    {
        string code = value?.Trim().ToUpperInvariant() ?? string.Empty;
        if (!CodeRegex().IsMatch(code)) throw new InvalidOperationException($"{field} inválido.");
        return code;
    }

    public static string NormalizeFormulaName(string? value)
    {
        string name = value?.Trim() ?? string.Empty;
        if (name.Length is < 1 or > 150) throw new InvalidOperationException("El nombre descriptivo debe contener entre 1 y 150 caracteres.");
        return name;
    }

    public static string? NormalizeFormulaDescription(string? value)
    {
        string description = value?.Trim() ?? string.Empty;
        if (description.Length > 1000) throw new InvalidOperationException("La descripción de la fórmula no puede exceder 1000 caracteres.");
        return description.Length == 0 ? null : description;
    }

    public static void ValidateFormulaVersion(string expression, string type)
    {
        if (string.IsNullOrWhiteSpace(expression) || expression.Length > FormulaEngine.MaxExpressionLength)
            throw new InvalidOperationException("La expresión debe contener entre 1 y 4096 caracteres.");
        if (string.IsNullOrWhiteSpace(type) || type.Trim().Length > 20)
            throw new InvalidOperationException("El tipo de resultado es obligatorio.");
    }

    public static bool IsSupportedFunctionResultType(string? resultType, string functionType, string? handlerKey)
    {
        string normalized = resultType?.Trim().ToUpperInvariant() ?? string.Empty;
        if (Types.Contains(normalized)) return true;
        return normalized == "VALUE"
            && string.Equals(functionType, "NATIVE", StringComparison.OrdinalIgnoreCase)
            && string.Equals(handlerKey, "LOOKUP_V1", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsSupportedFunctionArgumentType(string? argumentType, string functionType, string? handlerKey, string argumentCode, int position)
    {
        string normalized = argumentType?.Trim().ToUpperInvariant() ?? string.Empty;
        if (Types.Contains(normalized)) return true;
        if (normalized != "VALUE" || !string.Equals(functionType, "NATIVE", StringComparison.OrdinalIgnoreCase))
            return false;

        string normalizedHandler = handlerKey?.Trim().ToUpperInvariant() ?? string.Empty;
        string normalizedCode = argumentCode.Trim().ToUpperInvariant();
        return (normalizedHandler == "LOOKUP_V1" && position == 2 && normalizedCode == "INPUT")
            || (normalizedHandler == "IF_V1" && ((position == 2 && normalizedCode == "TRUE_VALUE") || (position == 3 && normalizedCode == "FALSE_VALUE")))
            || (normalizedHandler == "IFERROR_V1" && ((position == 1 && normalizedCode == "VALUE") || (position == 2 && normalizedCode == "FALLBACK")));
    }

    public static (string Tipo, string? Handler, string? Dsl, string Signature) ValidateFunctionVersion(CrearFuncionVersionDto dto)
    {
        string type = dto.Tipo.Trim().ToUpperInvariant();
        if (type is not ("NATIVE" or "COMPOSITE")) throw new InvalidOperationException("El tipo de función debe ser NATIVE o COMPOSITE.");
        string? handler = string.IsNullOrWhiteSpace(dto.HandlerKey) ? null : NormalizeCode(dto.HandlerKey, "HandlerKey");
        string? dsl = string.IsNullOrWhiteSpace(dto.DefinicionDsl) ? null : dto.DefinicionDsl.Trim();
        if (type == "NATIVE" && (handler is null || dsl is not null)) throw new InvalidOperationException("Una función NATIVE requiere HandlerKey y no admite DSL.");
        if (type == "COMPOSITE" && (handler is not null || dsl is null)) throw new InvalidOperationException("Una función COMPOSITE requiere DSL y no admite HandlerKey.");
        if (!IsSupportedFunctionResultType(dto.TipoResultado, type, handler))
            throw new InvalidOperationException("Tipo de resultado de función no soportado.");
        if (dsl?.Length > FormulaEngine.MaxExpressionLength) throw new InvalidOperationException("El DSL excede el límite de 4096 caracteres.");
        if (dto.MinArity < 0 || dto.MaxArity is < 0 || (dto.MaxArity.HasValue && dto.MaxArity.Value < dto.MinArity)) throw new InvalidOperationException("La aridad de la función es inválida.");
        if (dto.Argumentos.Count == 0 && dto.MinArity > 0) throw new InvalidOperationException("La firma debe declarar sus argumentos.");
        var args = dto.Argumentos.OrderBy(a => a.Posicion).ToList();
        if (args.Select(a => a.Posicion).Distinct().Count() != args.Count || args.Select(a => a.Codigo.Trim().ToUpperInvariant()).Distinct().Count() != args.Count)
            throw new InvalidOperationException("Los argumentos no pueden repetir posición ni código.");
        foreach (var arg in args)
        {
            string normalizedArgCode = NormalizeCode(arg.Codigo, "Código de argumento");
            if (!IsSupportedFunctionArgumentType(arg.Tipo, type, handler, normalizedArgCode, arg.Posicion))
                throw new InvalidOperationException("Tipo de argumento no soportado.");
            if (arg.Requerido && !string.IsNullOrWhiteSpace(arg.ValorDefaultJson)) throw new InvalidOperationException("Un argumento requerido no puede tener valor por defecto.");
            if (!string.IsNullOrWhiteSpace(arg.ValorDefaultJson)) JsonDocument.Parse(arg.ValorDefaultJson);
        }
        string signature = JsonSerializer.Serialize(new { minArity = dto.MinArity, maxArity = dto.MaxArity, arguments = args.Select(a => new { position = a.Posicion, code = a.Codigo.Trim().ToUpperInvariant(), type = a.Tipo.Trim().ToUpperInvariant(), required = a.Requerido, variadic = a.Variadic }) });
        return (type, handler, dsl, signature);
    }

    public static void ValidatePersistedFunctionVersionForPublication(
        string functionCode,
        FuncionVersionDto version,
        IReadOnlyList<FuncionArgumentoDto> arguments)
    {
        ArgumentNullException.ThrowIfNull(version);
        ArgumentNullException.ThrowIfNull(arguments);

        var candidate = new CrearFuncionVersionDto
        {
            Tipo = version.Tipo,
            TipoResultado = version.TipoResultado,
            SignatureJson = version.SignatureJson,
            DefinicionDsl = version.DefinicionDsl,
            HandlerKey = version.HandlerKey,
            MinArity = version.MinArity,
            MaxArity = version.MaxArity,
            Argumentos = arguments.Select(item => new FuncionArgumentoGuardarDto
            {
                Posicion = item.Posicion,
                Codigo = item.Codigo,
                Nombre = item.Nombre,
                Tipo = item.Tipo,
                Requerido = item.Requerido,
                Variadic = item.Variadic,
                ValorDefaultJson = item.ValorDefaultJson,
                Descripcion = item.Descripcion
            }).ToList()
        };

        var normalized = ValidateFunctionVersion(candidate);
        string resultType = version.TipoResultado.Trim().ToUpperInvariant();
        string canonicalHash = Hash(string.Join("|", normalized.Tipo, resultType, normalized.Handler, normalized.Dsl, normalized.Signature));

        if (string.Equals(normalized.Signature, version.SignatureJson, StringComparison.Ordinal)
            && canonicalHash.Equals(version.Hash, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (IsAuthenticInstitutionalNativeVersion(functionCode, version, arguments))
        {
            return;
        }

        throw new InvalidOperationException("El hash o la firma de la versión de función no coincide con sus argumentos y definición.");
    }

    private static bool IsAuthenticInstitutionalNativeVersion(
        string functionCode,
        FuncionVersionDto version,
        IReadOnlyList<FuncionArgumentoDto> arguments)
    {
        if (version.Version != 1
            || !string.Equals(version.Tipo?.Trim(), "NATIVE", StringComparison.OrdinalIgnoreCase)
            || !string.IsNullOrEmpty(version.DefinicionDsl)
            || string.IsNullOrWhiteSpace(version.SignatureJson))
        {
            return false;
        }

        string normalizedCode = functionCode?.Trim().ToUpperInvariant() ?? string.Empty;
        if (!InstitutionalNativeSeedSpecs.TryGetValue(normalizedCode, out InstitutionalNativeSeedSpec? spec))
            return false;

        if (!string.Equals(version.HandlerKey?.Trim(), spec.HandlerKey, StringComparison.Ordinal)
            || !string.Equals(version.TipoResultado?.Trim(), spec.ResultType, StringComparison.Ordinal)
            || version.MinArity != spec.MinArity
            || version.MaxArity != spec.MaxArity
            || !string.Equals(version.SignatureJson, spec.HistoricalSignatureJson, StringComparison.Ordinal))
        {
            return false;
        }

        string expectedHash = Hash(string.Join("|", "NATIVE", spec.ResultType, spec.HandlerKey, string.Empty, spec.HistoricalSignatureJson));
        if (!expectedHash.Equals(version.Hash, StringComparison.OrdinalIgnoreCase))
            return false;

        FuncionArgumentoDto[] ordered = arguments.OrderBy(item => item.Posicion).ToArray();
        if (ordered.Length != spec.Arguments.Count)
            return false;

        for (int index = 0; index < ordered.Length; index++)
        {
            FuncionArgumentoDto actual = ordered[index];
            InstitutionalNativeSeedArg expected = spec.Arguments[index];
            if (actual.Posicion != expected.Position
                || !string.Equals(actual.Codigo?.Trim(), expected.Code, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(actual.Tipo?.Trim(), expected.Type, StringComparison.OrdinalIgnoreCase)
                || actual.Requerido != expected.Required
                || actual.Variadic != expected.Variadic
                || !string.IsNullOrWhiteSpace(actual.ValorDefaultJson))
            {
                return false;
            }
        }

        return true;
    }

    public static decimal NormalizeDecimal(decimal value)
    {
        if (value == 0m) return 0m;
        string text = value.ToString(CultureInfo.InvariantCulture);
        if (text.Contains('.', StringComparison.Ordinal))
            text = text.TrimEnd('0').TrimEnd('.');
        return decimal.Parse(text, CultureInfo.InvariantCulture);
    }

    public static string ComputeParameterHash(
        string type,
        int? valorEntero,
        decimal? valorDecimal,
        bool? valorBooleano,
        string? valorTexto,
        DateTime? valorFecha)
    {
        string normalizedType = type.Trim().ToUpperInvariant();
        decimal? normalizedDecimal = valorDecimal.HasValue ? NormalizeDecimal(valorDecimal.Value) : null;
        string content = JsonSerializer.Serialize(new
        {
            type = normalizedType,
            ValorEntero = valorEntero,
            ValorDecimal = normalizedDecimal,
            ValorBooleano = valorBooleano,
            ValorTexto = valorTexto,
            ValorFecha = valorFecha
        });
        return Hash(content);
    }

    public static string ValidateParameterVersion(CrearParametroVersionDto dto)
    {
        string type = dto.Tipo.Trim().ToUpperInvariant();
        if (!Types.Contains(type)) throw new InvalidOperationException("Tipo de parámetro no soportado.");
        int populated = (dto.ValorEntero.HasValue ? 1 : 0) + (dto.ValorDecimal.HasValue ? 1 : 0) + (dto.ValorBooleano.HasValue ? 1 : 0) + (dto.ValorTexto is not null ? 1 : 0) + (dto.ValorFecha.HasValue ? 1 : 0);
        if (populated != 1) throw new InvalidOperationException("La versión debe contener exactamente un valor tipado.");
        bool valid = type switch
        {
            "INTEGER" => dto.ValorEntero.HasValue && !dto.ValorDecimal.HasValue && !dto.ValorBooleano.HasValue && dto.ValorTexto is null && !dto.ValorFecha.HasValue,
            "DECIMAL" => dto.ValorDecimal.HasValue && !dto.ValorEntero.HasValue && !dto.ValorBooleano.HasValue && dto.ValorTexto is null && !dto.ValorFecha.HasValue,
            "BOOLEAN" => dto.ValorBooleano.HasValue && !dto.ValorEntero.HasValue && !dto.ValorDecimal.HasValue && dto.ValorTexto is null && !dto.ValorFecha.HasValue,
            "TEXT" => dto.ValorTexto is not null && !dto.ValorEntero.HasValue && !dto.ValorDecimal.HasValue && !dto.ValorBooleano.HasValue && !dto.ValorFecha.HasValue,
            "DATE" => dto.ValorFecha.HasValue && !dto.ValorEntero.HasValue && !dto.ValorDecimal.HasValue && !dto.ValorBooleano.HasValue && dto.ValorTexto is null,
            _ => false
        };
        if (!valid) throw new InvalidOperationException("El valor no corresponde al tipo declarado.");
        return type;
    }

    public static IReadOnlyList<DependenciaRecursoCalculoDto> CanonicalizePublicationDependencies(
        IReadOnlyList<DependenciaRecursoCalculoDto>? dependencies)
    {
        if (dependencies is null || dependencies.Count > 500)
            throw new InvalidOperationException("La lista de dependencias contiene pins incompletos o inválidos.");

        var normalized = new List<DependenciaRecursoCalculoDto>(dependencies.Count);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (DependenciaRecursoCalculoDto? pin in dependencies)
        {
            if (pin is null || string.IsNullOrWhiteSpace(pin.Tipo) || string.IsNullOrWhiteSpace(pin.Codigo))
                throw new InvalidOperationException("La lista de dependencias contiene pins incompletos o inválidos.");

            string depType = pin.Tipo.Trim().ToUpperInvariant();
            string depCode = pin.Codigo.Trim().ToUpperInvariant();
            if (!AllowedDependencyTypes.Contains(depType) || depCode.Length > 80 || pin.VersionId <= 0 || pin.Version <= 0 || !IsValidSha256(pin.Hash))
                throw new InvalidOperationException("La lista de dependencias contiene pins incompletos o inválidos.");

            string? runtimeHash = string.IsNullOrWhiteSpace(pin.RuntimeHash) ? null : pin.RuntimeHash.Trim().ToLowerInvariant();
            if (depType == "CATALOG")
            {
                if (!pin.RevisionCatalogoId.HasValue || pin.RevisionCatalogoId.Value <= 0 || !IsValidSha256(runtimeHash))
                    throw new InvalidOperationException("La dependencia de catálogo requiere una revisión y un hash runtime exactos.");
            }
            else if (pin.RevisionCatalogoId.HasValue || runtimeHash is not null)
            {
                throw new InvalidOperationException("Una dependencia de cálculo no admite metadatos de revisión de catálogo.");
            }

            string key = $"{depType}|{depCode}";
            if (!seen.Add(key))
                throw new InvalidOperationException("No se permiten dependencias duplicadas para el mismo tipo y código.");

            normalized.Add(new DependenciaRecursoCalculoDto
            {
                Tipo = depType,
                Codigo = depCode,
                VersionId = pin.VersionId,
                Version = pin.Version,
                Hash = pin.Hash.Trim().ToLowerInvariant(),
                RevisionCatalogoId = pin.RevisionCatalogoId,
                RuntimeHash = runtimeHash
            });
        }

        return normalized
            .OrderBy(item => item.Tipo, StringComparer.Ordinal)
            .ThenBy(item => item.Codigo, StringComparer.Ordinal)
            .ToArray();
    }

    public static string ComputeDependenciesHash(IReadOnlyList<DependenciaRecursoCalculoDto> canonicalDependencies)
    {
        ArgumentNullException.ThrowIfNull(canonicalDependencies);
        IEnumerable<string> lines = canonicalDependencies
            .OrderBy(item => item.Tipo, StringComparer.Ordinal)
            .ThenBy(item => item.Codigo, StringComparer.Ordinal)
            .Select(item => string.Join("|",
                item.Tipo.Trim().ToUpperInvariant(),
                item.Codigo.Trim().ToUpperInvariant(),
                item.VersionId.ToString(CultureInfo.InvariantCulture),
                item.Version.ToString(CultureInfo.InvariantCulture),
                item.Hash.Trim().ToLowerInvariant(),
                item.RevisionCatalogoId?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                item.RuntimeHash?.Trim().ToLowerInvariant() ?? string.Empty));
        return Hash(string.Join("\n", lines));
    }

    public static bool ArePublicationDependencySetsEqual(
        IReadOnlyList<DependenciaRecursoCalculoDto> left,
        IReadOnlyList<DependenciaRecursoCalculoDto> right)
    {
        IReadOnlyList<DependenciaRecursoCalculoDto> canonicalLeft = CanonicalizePublicationDependencies(left);
        IReadOnlyList<DependenciaRecursoCalculoDto> canonicalRight = CanonicalizePublicationDependencies(right);
        if (canonicalLeft.Count != canonicalRight.Count) return false;
        for (int index = 0; index < canonicalLeft.Count; index++)
        {
            DependenciaRecursoCalculoDto a = canonicalLeft[index];
            DependenciaRecursoCalculoDto b = canonicalRight[index];
            if (!string.Equals(a.Tipo, b.Tipo, StringComparison.Ordinal)
                || !string.Equals(a.Codigo, b.Codigo, StringComparison.Ordinal)
                || a.VersionId != b.VersionId
                || a.Version != b.Version
                || !string.Equals(a.Hash, b.Hash, StringComparison.Ordinal)
                || a.RevisionCatalogoId != b.RevisionCatalogoId
                || !string.Equals(a.RuntimeHash, b.RuntimeHash, StringComparison.Ordinal))
            {
                return false;
            }
        }
        return true;
    }

    public static bool IsCatalogRoleEligibleForCalculation(string? semanticRole)
    {
        if (string.IsNullOrWhiteSpace(semanticRole)) return true;
        return AllowedCalculationCatalogRoles.Contains(semanticRole.Trim());
    }

    public static void ValidateCalculationCatalogSnapshot(CatalogSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        string code = snapshot.Code?.Trim().ToUpperInvariant() ?? string.Empty;
        if (code.Length == 0 || !snapshot.Active)
            throw new InvalidOperationException($"El catálogo de cálculo '{snapshot.Code}' no está activo o carece de código.");

        var activeElements = snapshot.Elements.Where(element => element.Activo).ToArray();
        if (activeElements.Length == 0)
            throw new InvalidOperationException($"El catálogo de cálculo '{code}' no contiene elementos activos.");

        var activeCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var element in activeElements)
        {
            if (string.IsNullOrWhiteSpace(element.Codigo) || !activeCodes.Add(element.Codigo.Trim()))
                throw new InvalidOperationException($"El catálogo de cálculo '{code}' contiene códigos de elemento vacíos o duplicados.");
        }

        if (code == "CAT_NIVEL_RIESGO")
        {
            CatalogSnapshot canonical = MatrizRiesgosCatalogoCanonico.CrearSnapshotNivelRiesgo();
            if (activeElements.Length != canonical.Elements.Count)
                throw new InvalidOperationException("El catálogo CAT_NIVEL_RIESGO debe contener exactamente los 9 niveles canónicos (1..9) activos.");

            var expectedByKey = canonical.Elements.ToDictionary(item => item.Codigo.Trim(), item => item.Valor.Trim(), StringComparer.Ordinal);
            foreach (var element in activeElements)
            {
                string key = element.Codigo.Trim();
                if (!expectedByKey.TryGetValue(key, out string? expectedLabel)
                    || !string.Equals(element.Valor.Trim(), expectedLabel, StringComparison.Ordinal))
                {
                    throw new InvalidOperationException($"El catálogo CAT_NIVEL_RIESGO no coincide con el contrato canónico 1..9 para la clave '{key}'.");
                }
            }
        }
        else if (code == "CAT_EFECTIVIDAD_NIVEL")
        {
            foreach (var element in activeElements)
            {
                if (!int.TryParse(element.Valor.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int level) || level < 0)
                    throw new InvalidOperationException($"El catálogo CAT_EFECTIVIDAD_NIVEL requiere niveles enteros no negativos; valor inválido '{element.Valor}' en '{element.Codigo}'.");
            }
        }
        else if (code == "CAT_EFECTIVIDAD_PORCENTAJE")
        {
            foreach (var element in activeElements)
            {
                if (!double.TryParse(element.Valor.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double ratio)
                    || !double.IsFinite(ratio) || ratio is < 0d or > 1d)
                    throw new InvalidOperationException($"El catálogo CAT_EFECTIVIDAD_PORCENTAJE requiere proporciones decimales entre 0 y 1; valor inválido '{element.Valor}' en '{element.Codigo}'.");
            }
        }
        else if (code == "CAT_EFECTIVIDAD_ESCALA")
        {
            foreach (var element in activeElements)
            {
                if (string.IsNullOrWhiteSpace(element.Valor))
                    throw new InvalidOperationException($"El catálogo CAT_EFECTIVIDAD_ESCALA requiere etiquetas no vacías para '{element.Codigo}'.");
            }
        }
    }

    public static bool IsAllowedVersionTransition(string? currentState, string? targetState)
    {
        string current = currentState?.Trim().ToUpperInvariant() ?? string.Empty;
        string target = targetState?.Trim().ToUpperInvariant() ?? string.Empty;
        return AllowedVersionTransitions.TryGetValue(current, out IReadOnlySet<string>? targets)
            && targets.Contains(target);
    }

    public static void ValidateVersionTransition(string? currentState, string? targetState)
    {
        if (!IsAllowedVersionTransition(currentState, targetState))
            throw new InvalidOperationException($"La transición de versión {currentState} a {targetState} no está permitida.");
    }

    public static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();

    private sealed record InstitutionalNativeSeedArg(int Position, string Code, string Type, bool Required, bool Variadic);

    private sealed record InstitutionalNativeSeedSpec(
        string HandlerKey,
        string ResultType,
        int MinArity,
        int? MaxArity,
        string HistoricalSignatureJson,
        IReadOnlyList<InstitutionalNativeSeedArg> Arguments);
}
