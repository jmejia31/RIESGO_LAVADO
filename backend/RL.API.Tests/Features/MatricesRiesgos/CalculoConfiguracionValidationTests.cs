using Microsoft.AspNetCore.Mvc;
using RL.API.Features.Catalogos.Contracts;
using RL.API.Features.MatricesRiesgos;
using RL.API.Features.MatricesRiesgos.Contracts;
using RL.API.Features.MatricesRiesgos.Domain;
using Xunit;
using CatalogElement = RL.API.Features.Catalogos.Contracts.ElementoCatalogoMatricesDto;

namespace RL.API.Tests.Features.MatricesRiesgos;

public sealed class CalculoConfiguracionValidationTests
{
    [Fact]
    public void NormalizeCode_TrimAndUppercase_CanonizesStableCode()
    {
        Assert.Equal("PESO_PREVENTIVO", CalculoConfiguracionValidation.NormalizeCode(" peso_preventivo ", "Código"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("with space")]
    [InlineData("1_START")]
    public void NormalizeCode_RejectsInvalidCode(string code)
    {
        Assert.Throws<InvalidOperationException>(() => CalculoConfiguracionValidation.NormalizeCode(code, "Código"));
    }

    [Fact]
    public void NativeFunction_RequiresHandlerAndRejectsDsl()
    {
        var withoutHandler = new CrearFuncionVersionDto
        {
            Tipo = "NATIVE",
            TipoResultado = "DECIMAL",
            MinArity = 1,
            Argumentos = [new FuncionArgumentoGuardarDto { Posicion = 1, Codigo = "VALUE", Nombre = "Value" }]
        };
        Assert.Throws<InvalidOperationException>(() => CalculoConfiguracionValidation.ValidateFunctionVersion(withoutHandler));

        var withDsl = new CrearFuncionVersionDto
        {
            Tipo = "NATIVE",
            TipoResultado = "DECIMAL",
            HandlerKey = "SAFE_V1",
            DefinicionDsl = "1",
            MinArity = 0
        };
        Assert.Throws<InvalidOperationException>(() => CalculoConfiguracionValidation.ValidateFunctionVersion(withDsl));
    }

    [Fact]
    public void CompositeFunction_RequiresDslAndDoesNotAcceptHandler()
    {
        var dto = new CrearFuncionVersionDto
        {
            Tipo = "COMPOSITE",
            TipoResultado = "DECIMAL",
            DefinicionDsl = "MAX(1, VALUE)",
            MinArity = 1,
            Argumentos = [new FuncionArgumentoGuardarDto { Posicion = 1, Codigo = "VALUE", Nombre = "Value" }]
        };

        var normalized = CalculoConfiguracionValidation.ValidateFunctionVersion(dto);

        Assert.Equal("COMPOSITE", normalized.Tipo);
        Assert.Null(normalized.Handler);
    }

    [Fact]
    public void FunctionArguments_RejectDuplicatePositionAndCode()
    {
        var dto = new CrearFuncionVersionDto
        {
            Tipo = "NATIVE",
            TipoResultado = "DECIMAL",
            HandlerKey = "SAFE_V1",
            MinArity = 2,
            Argumentos =
            [
                new FuncionArgumentoGuardarDto { Posicion = 1, Codigo = "VALUE", Nombre = "Value" },
                new FuncionArgumentoGuardarDto { Posicion = 1, Codigo = "OTHER", Nombre = "Other" }
            ]
        };

        Assert.Throws<InvalidOperationException>(() => CalculoConfiguracionValidation.ValidateFunctionVersion(dto));
    }

    [Theory]
    [InlineData("INTEGER", 10, null, null, null, null)]
    [InlineData("BOOLEAN", null, null, true, null, null)]
    [InlineData("TEXT", null, null, null, "texto", null)]
    public void ParameterVersion_AcceptsExactlyMatchingTypedValue(string type, int? integerValue, decimal? decimalValue, bool? booleanValue, string? textValue, DateTime? dateValue)
    {
        var dto = new CrearParametroVersionDto
        {
            Tipo = type,
            ValorEntero = integerValue,
            ValorDecimal = decimalValue,
            ValorBooleano = booleanValue,
            ValorTexto = textValue,
            ValorFecha = dateValue
        };

        Assert.Equal(type, CalculoConfiguracionValidation.ValidateParameterVersion(dto));
    }

    [Fact]
    public void ParameterVersion_AcceptsDecimalValue()
    {
        Assert.Equal("DECIMAL", CalculoConfiguracionValidation.ValidateParameterVersion(new CrearParametroVersionDto { Tipo = "DECIMAL", ValorDecimal = 10.5m }));
    }

    [Fact]
    public void ParameterVersion_RejectsIncoherentTypeAndValue()
    {
        var dto = new CrearParametroVersionDto { Tipo = "INTEGER", ValorDecimal = 1.2m };

        Assert.Throws<InvalidOperationException>(() => CalculoConfiguracionValidation.ValidateParameterVersion(dto));
    }

    [Fact]
    public void Hash_IsDeterministicSha256Hex()
    {
        string first = CalculoConfiguracionValidation.Hash("NATIVE|DECIMAL|ROUND_V1");
        string second = CalculoConfiguracionValidation.Hash("NATIVE|DECIMAL|ROUND_V1");

        Assert.Equal(first, second);
        Assert.Matches("^[0-9a-f]{64}$", first);
    }

    [Theory]
    [InlineData("DRAFT", "IN_REVIEW")]
    [InlineData("IN_REVIEW", "DRAFT")]
    [InlineData("IN_REVIEW", "APPROVED")]
    [InlineData("APPROVED", "DRAFT")]
    [InlineData("APPROVED", "PUBLISHED")]
    [InlineData("PUBLISHED", "RETIRED")]
    [InlineData("RETIRED", "ARCHIVED")]
    public void VersionLifecycle_AllowsOnlyApprovedTransitions(string current, string target)
    {
        Assert.True(CalculoConfiguracionValidation.IsAllowedVersionTransition(current, target));
    }

    [Theory]
    [InlineData("PUBLISHED", "DRAFT")]
    [InlineData("PUBLISHED", "IN_REVIEW")]
    [InlineData("PUBLISHED", "APPROVED")]
    [InlineData("RETIRED", "DRAFT")]
    [InlineData("ARCHIVED", "DRAFT")]
    [InlineData("DRAFT", "PUBLISHED")]
    public void VersionLifecycle_RejectsUnsafeTransitions(string current, string target)
    {
        Assert.False(CalculoConfiguracionValidation.IsAllowedVersionTransition(current, target));
        Assert.Throws<InvalidOperationException>(() =>
            CalculoConfiguracionValidation.ValidateVersionTransition(current, target));
    }

    [Fact]
    public void Controller_UsesSingleCalculationConfigurationRoute()
    {
        var route = Assert.Single(typeof(CalculoConfiguracionController)
            .GetCustomAttributes(typeof(RouteAttribute), inherit: true)
            .Cast<RouteAttribute>());

        Assert.Equal("api/matrices-riesgos/configuracion-calculo", route.Template);
    }

    [Fact]
    public void NativeSeed25_AllTenFunctionsPassPersistedPublicationValidationAndTamperingIsRejected()
    {
        var specs = new (string Code, string Handler, string ResultType, int Min, int? Max, string Signature, string ExpectedHash, FuncionArgumentoDto[] Args)[]
        {
            ("IF", "IF_V1", "DECIMAL", 3, 3,
                """{"minArity":3,"maxArity":3,"arguments":[{"position":1,"code":"CONDITION","type":"BOOLEAN"},{"position":2,"code":"TRUE_VALUE","type":"VALUE"},{"position":3,"code":"FALSE_VALUE","type":"VALUE"}]}""",
                "9f3ed01e28f8a0186af06d4593c547d1fbbf8d5aad7d3715acc47cd4ec74cce5",
                [ArgDto(1, "CONDITION", "BOOLEAN", true, false), ArgDto(2, "TRUE_VALUE", "DECIMAL", true, false), ArgDto(3, "FALSE_VALUE", "DECIMAL", true, false)]),
            ("IFERROR", "IFERROR_V1", "DECIMAL", 2, 2,
                """{"minArity":2,"maxArity":2,"arguments":[{"position":1,"code":"VALUE","type":"VALUE"},{"position":2,"code":"FALLBACK","type":"VALUE"}]}""",
                "64773a17625b23dd78f0b793870d03bf39b6557b4229421143f34c92373da91e",
                [ArgDto(1, "VALUE", "DECIMAL", true, false), ArgDto(2, "FALLBACK", "DECIMAL", true, false)]),
            ("ROUND", "ROUND_V1", "DECIMAL", 2, 2,
                """{"minArity":2,"maxArity":2,"arguments":[{"position":1,"code":"VALUE","type":"DECIMAL"},{"position":2,"code":"DIGITS","type":"INTEGER"}]}""",
                "f5f79bf4c6c82242296087f0f380066b0424be21bfb1550f89e412c8af7e7b19",
                [ArgDto(1, "VALUE", "DECIMAL", true, false), ArgDto(2, "DIGITS", "INTEGER", true, false)]),
            ("ROUNDDOWN", "ROUNDDOWN_V1", "DECIMAL", 2, 2,
                """{"minArity":2,"maxArity":2,"arguments":[{"position":1,"code":"VALUE","type":"DECIMAL"},{"position":2,"code":"DIGITS","type":"INTEGER"}]}""",
                "033e03ffab642f7d213c3222954979f5b9a6870bf345dee0fe90eef1f62fac88",
                [ArgDto(1, "VALUE", "DECIMAL", true, false), ArgDto(2, "DIGITS", "INTEGER", true, false)]),
            ("MAX", "MAX_V1", "DECIMAL", 1, null,
                """{"minArity":1,"maxArity":null,"arguments":[{"position":1,"code":"VALUES","type":"DECIMAL","variadic":true}]}""",
                "8330ba1d886ada42be00159254588d383d263bcc78236f49cbaf9deb99a871d0",
                [ArgDto(1, "VALUES", "DECIMAL", true, true)]),
            ("MIN", "MIN_V1", "DECIMAL", 1, null,
                """{"minArity":1,"maxArity":null,"arguments":[{"position":1,"code":"VALUES","type":"DECIMAL","variadic":true}]}""",
                "fcdb1eacde731f2e4d15d9f23839a326b20d3ec538dccbcae3083c01eac5143d",
                [ArgDto(1, "VALUES", "DECIMAL", true, true)]),
            ("MOD", "MOD_V1", "DECIMAL", 2, 2,
                """{"minArity":2,"maxArity":2,"arguments":[{"position":1,"code":"VALUE","type":"DECIMAL"},{"position":2,"code":"DIVISOR","type":"DECIMAL"}]}""",
                "2b66d28d9d96a66a8514684f0440a3d3335a988d0b3e7fee18fbc96f6e661817",
                [ArgDto(1, "VALUE", "DECIMAL", true, false), ArgDto(2, "DIVISOR", "DECIMAL", true, false)]),
            ("OR", "OR_V1", "BOOLEAN", 1, null,
                """{"minArity":1,"maxArity":null,"arguments":[{"position":1,"code":"VALUES","type":"BOOLEAN","variadic":true}]}""",
                "f95176a968ca3bb693b978c7a70ace4bd2e8de4d7208eaa073e04b2fe9dd4da0",
                [ArgDto(1, "VALUES", "BOOLEAN", true, true)]),
            ("AND", "AND_V1", "BOOLEAN", 1, null,
                """{"minArity":1,"maxArity":null,"arguments":[{"position":1,"code":"VALUES","type":"BOOLEAN","variadic":true}]}""",
                "248c542f72b5898e7258fad9239d1a2fcaf8b179100d88d43438ad6951a0523f",
                [ArgDto(1, "VALUES", "BOOLEAN", true, true)]),
            ("LOOKUP", "LOOKUP_V1", "VALUE", 2, 3,
                """{"minArity":2,"maxArity":3,"arguments":[{"position":1,"code":"CATALOG","type":"TEXT"},{"position":2,"code":"INPUT","type":"VALUE"},{"position":3,"code":"RESULT_FIELD","type":"TEXT"}]}""",
                "4d8c042bd06b24c8a0e77b394fb8e9dceeabd9ea172dcd83ea03d2679389139b",
                [ArgDto(1, "CATALOG", "TEXT", true, false), ArgDto(2, "INPUT", "VALUE", true, false), ArgDto(3, "RESULT_FIELD", "TEXT", false, false)])
        };

        Assert.Equal(10, specs.Length);
        Assert.Equal(18, specs.Sum(item => item.Args.Length));

        foreach (var spec in specs)
        {
            var version = new FuncionVersionDto
            {
                Id = 1, FuncionId = 1, Version = 1, Tipo = "NATIVE", TipoResultado = spec.ResultType,
                SignatureJson = spec.Signature, HandlerKey = spec.Handler, MinArity = spec.Min, MaxArity = spec.Max,
                Estado = "APPROVED", Hash = spec.ExpectedHash, VersionRow = 1
            };

            CalculoConfiguracionValidation.ValidatePersistedFunctionVersionForPublication(spec.Code, version, spec.Args);

            var tamperedHash = new FuncionVersionDto
            {
                Id = 1, FuncionId = 1, Version = 1, Tipo = "NATIVE", TipoResultado = spec.ResultType,
                SignatureJson = spec.Signature, HandlerKey = spec.Handler, MinArity = spec.Min, MaxArity = spec.Max,
                Estado = "APPROVED", Hash = new string('a', 64), VersionRow = 1
            };
            Assert.Throws<InvalidOperationException>(() =>
                CalculoConfiguracionValidation.ValidatePersistedFunctionVersionForPublication(spec.Code, tamperedHash, spec.Args));

            var v2Compact = new FuncionVersionDto
            {
                Id = 2, FuncionId = 1, Version = 2, Tipo = "NATIVE", TipoResultado = spec.ResultType,
                SignatureJson = spec.Signature, HandlerKey = spec.Handler, MinArity = spec.Min, MaxArity = spec.Max,
                Estado = "APPROVED", Hash = spec.ExpectedHash, VersionRow = 1
            };
            Assert.Throws<InvalidOperationException>(() =>
                CalculoConfiguracionValidation.ValidatePersistedFunctionVersionForPublication(spec.Code, v2Compact, spec.Args));
        }

        // VALUE is strictly disallowed in arbitrary composite or non-allowlisted native contexts.
        var badComposite = new CrearFuncionVersionDto
        {
            Tipo = "COMPOSITE",
            TipoResultado = "VALUE",
            DefinicionDsl = "X",
            MinArity = 1,
            MaxArity = 1,
            Argumentos = [new FuncionArgumentoGuardarDto { Posicion = 1, Codigo = "X", Nombre = "X", Tipo = "DECIMAL" }]
        };
        Assert.Throws<InvalidOperationException>(() => CalculoConfiguracionValidation.ValidateFunctionVersion(badComposite));

        var badNativeArg = new CrearFuncionVersionDto
        {
            Tipo = "NATIVE",
            TipoResultado = "DECIMAL",
            HandlerKey = "ROUND_V1",
            MinArity = 2,
            MaxArity = 2,
            Argumentos =
            [
                new FuncionArgumentoGuardarDto { Posicion = 1, Codigo = "VALUE", Nombre = "Value", Tipo = "VALUE" },
                new FuncionArgumentoGuardarDto { Posicion = 2, Codigo = "DIGITS", Nombre = "Digits", Tipo = "INTEGER" }
            ]
        };
        Assert.Throws<InvalidOperationException>(() => CalculoConfiguracionValidation.ValidateFunctionVersion(badNativeArg));
    }

    [Fact]
    public void ParameterHash_NormalizesTrailingZerosDeterministicallyForWeights()
    {
        const string expected07 = "143d1489ed404f91b1e986dbe4cfab1deef58d07f03d241c4963e8e6051d4a76";
        const string expected015 = "352c5d8cd8171821e3393510210b47f820673ea6dfb4d9636b37c905a92154ca";

        string hash070 = CalculoConfiguracionValidation.ComputeParameterHash("DECIMAL", null, 0.70m, null, null, null);
        string hash07 = CalculoConfiguracionValidation.ComputeParameterHash("DECIMAL", null, 0.7m, null, null, null);
        string hash07000 = CalculoConfiguracionValidation.ComputeParameterHash("DECIMAL", null, 0.7000m, null, null, null);
        string hash015 = CalculoConfiguracionValidation.ComputeParameterHash("DECIMAL", null, 0.15m, null, null, null);
        string hash0150 = CalculoConfiguracionValidation.ComputeParameterHash("DECIMAL", null, 0.150m, null, null, null);
        string hash071 = CalculoConfiguracionValidation.ComputeParameterHash("DECIMAL", null, 0.71m, null, null, null);

        Assert.Equal(expected07, hash070);
        Assert.Equal(expected07, hash07);
        Assert.Equal(expected07, hash07000);
        Assert.Equal(expected015, hash015);
        Assert.Equal(expected015, hash0150);
        Assert.NotEqual(expected07, hash071);

        var gate = new PublicationGate();
        var weight070 = new ParametroVersionDto
        {
            Id = 1, ParametroId = 1, Version = 1, Tipo = "DECIMAL", ValorDecimal = 0.70m,
            Estado = "APPROVED", Hash = expected07, VersionRow = 1
        };
        Assert.True(gate.ValidateParameterVersion(weight070, new(new Dictionary<string, int>(), new Dictionary<string, int>(), published: true)).CanPublish);
    }

    [Fact]
    public void CalculationCatalogValidation_EnforcesCanonicalRiskLevelsEffectivenessSemanticsAndRoles()
    {
        Assert.True(CalculoConfiguracionValidation.IsCatalogRoleEligibleForCalculation(null));
        Assert.True(CalculoConfiguracionValidation.IsCatalogRoleEligibleForCalculation("CALCULO"));
        Assert.True(CalculoConfiguracionValidation.IsCatalogRoleEligibleForCalculation("RISK_LEVEL"));
        Assert.False(CalculoConfiguracionValidation.IsCatalogRoleEligibleForCalculation("CAPTURA"));
        Assert.False(CalculoConfiguracionValidation.IsCatalogRoleEligibleForCalculation("SELECCION_FORMULARIO"));

        CalculoConfiguracionValidation.ValidateCalculationCatalogSnapshot(MatrizRiesgosCatalogoCanonico.CrearSnapshotNivelRiesgo());

        var legacyFourBandRisk = new CatalogSnapshot("CAT_NIVEL_RIESGO", true,
        [
            new CatalogElement(1, "BAJO", "Bajo", 1, true),
            new CatalogElement(2, "MEDIO", "Medio", 2, true),
            new CatalogElement(3, "ALTO", "Alto", 3, true),
            new CatalogElement(4, "CRITICO", "Crítico", 4, true)
        ]);
        Assert.Throws<InvalidOperationException>(() =>
            CalculoConfiguracionValidation.ValidateCalculationCatalogSnapshot(legacyFourBandRisk));

        var invalidPercentage = new CatalogSnapshot("CAT_EFECTIVIDAD_PORCENTAJE", true,
        [
            new CatalogElement(1, "Alta Efectividad", "1.25", 1, true)
        ]);
        Assert.Throws<InvalidOperationException>(() =>
            CalculoConfiguracionValidation.ValidateCalculationCatalogSnapshot(invalidPercentage));

        var invalidLevel = new CatalogSnapshot("CAT_EFECTIVIDAD_NIVEL", true,
        [
            new CatalogElement(1, "Razonable", "dos", 1, true)
        ]);
        Assert.Throws<InvalidOperationException>(() =>
            CalculoConfiguracionValidation.ValidateCalculationCatalogSnapshot(invalidLevel));
    }

    [Fact]
    public void PublicationDependencies_CanonicalizeDeterministicallyAndRejectDuplicatesOrMalformedPins()
    {
        string hashA = new('a', 64);
        string hashB = new('b', 64);
        string runtimeB = new('c', 64);

        var orderOne = CalculoConfiguracionValidation.CanonicalizePublicationDependencies(
        [
            new DependenciaRecursoCalculoDto { Tipo = " catalog ", Codigo = " cat_nivel_riesgo ", VersionId = 10, Version = 1, Hash = hashB.ToUpperInvariant(), RevisionCatalogoId = 20, RuntimeHash = runtimeB.ToUpperInvariant() },
            new DependenciaRecursoCalculoDto { Tipo = "function", Codigo = "if", VersionId = 1, Version = 1, Hash = hashA }
        ]);
        var orderTwo = CalculoConfiguracionValidation.CanonicalizePublicationDependencies(
        [
            new DependenciaRecursoCalculoDto { Tipo = "FUNCTION", Codigo = "IF", VersionId = 1, Version = 1, Hash = hashA },
            new DependenciaRecursoCalculoDto { Tipo = "CATALOG", Codigo = "CAT_NIVEL_RIESGO", VersionId = 10, Version = 1, Hash = hashB, RevisionCatalogoId = 20, RuntimeHash = runtimeB }
        ]);

        Assert.Equal(
            CalculoConfiguracionValidation.ComputeDependenciesHash(orderOne),
            CalculoConfiguracionValidation.ComputeDependenciesHash(orderTwo));
        Assert.True(CalculoConfiguracionValidation.ArePublicationDependencySetsEqual(orderOne, orderTwo));

        Assert.Throws<InvalidOperationException>(() => CalculoConfiguracionValidation.CanonicalizePublicationDependencies(
        [
            new DependenciaRecursoCalculoDto { Tipo = "FUNCTION", Codigo = "IF", VersionId = 1, Version = 1, Hash = hashA },
            new DependenciaRecursoCalculoDto { Tipo = "function", Codigo = "if", VersionId = 2, Version = 2, Hash = hashA }
        ]));

        Assert.Throws<InvalidOperationException>(() => CalculoConfiguracionValidation.CanonicalizePublicationDependencies(
        [
            new DependenciaRecursoCalculoDto { Tipo = "CATALOG", Codigo = "CAT_NIVEL_RIESGO", VersionId = 10, Version = 1, Hash = hashB }
        ]));
    }

    private static FuncionArgumentoDto ArgDto(int position, string code, string type, bool required, bool variadic) => new()
    {
        Id = position, FuncionVersionId = 1, Posicion = position, Codigo = code, Nombre = code,
        Tipo = type, Requerido = required, Variadic = variadic
    };
}
