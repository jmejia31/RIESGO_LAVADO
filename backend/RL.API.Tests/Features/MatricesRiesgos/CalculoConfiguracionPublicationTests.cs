using RL.API.Features.MatricesRiesgos.Application;
using RL.API.Features.MatricesRiesgos.Contracts;
using RL.API.Features.MatricesRiesgos.Domain;
using RL.API.Features.MatricesRiesgos.Persistence;
using RL.API.Shared.Results;
using RL.API.Tests.Support;
using Xunit;
using CatalogElement = RL.API.Features.Catalogos.Contracts.ElementoCatalogoMatricesDto;

namespace RL.API.Tests.Features.MatricesRiesgos;

public sealed class CalculoConfiguracionPublicationTests
{
    private const string Weight07Hash = "143d1489ed404f91b1e986dbe4cfab1deef58d07f03d241c4963e8e6051d4a76";
    private const string Weight015Hash = "352c5d8cd8171821e3393510210b47f820673ea6dfb4d9636b37c905a92154ca";

    [Fact]
    public async Task Publish_AllTenSeed25FunctionsAndThreeWeights_SucceedsWithEmptyPinsAndRejectsExtras()
    {
        CalculationConfigurationSnapshotDto snapshot = BuildSeed25BaseSnapshot(state: "APPROVED");
        ICalculoConfiguracionRepository repository = InterfaceStub.Create<ICalculoConfiguracionRepository>(out InterfaceStub stub);
        stub.On(nameof(ICalculoConfiguracionRepository.ObtenerSnapshotRuntimeAsync), _ => Task.FromResult(snapshot));
        stub.On(nameof(ICalculoConfiguracionRepository.PublicarRecursoCalculoAsync), _ => Task.FromResult(true));

        var service = new CalculoConfiguracionService(repository);

        foreach (FuncionVersionDto fnVersion in snapshot.VersionesFuncion)
        {
            ServiceResult result = await service.PublicarVersionRecursoAsync(
                "FUNCTION",
                fnVersion.Id,
                new PublicarRecursoCalculoDto
                {
                    HashEsperado = fnVersion.Hash,
                    VersionRow = fnVersion.VersionRow,
                    Motivo = "Publicación institucional controlada de función nativa",
                    Dependencias = []
                },
                usuarioId: 300,
                ip: "127.0.0.1");

            Assert.True(result.Success, $"Function version {fnVersion.Id} failed: {result.Message}");
        }

        foreach (ParametroVersionDto paramVersion in snapshot.VersionesParametro)
        {
            ServiceResult result = await service.PublicarVersionRecursoAsync(
                "PARAMETER",
                paramVersion.Id,
                new PublicarRecursoCalculoDto
                {
                    HashEsperado = paramVersion.Hash,
                    VersionRow = paramVersion.VersionRow,
                    Motivo = "Publicación institucional controlada de parámetro peso",
                    Dependencias = []
                },
                usuarioId: 300,
                ip: "127.0.0.1");

            Assert.True(result.Success, $"Parameter version {paramVersion.Id} failed: {result.Message}");
        }

        Assert.Equal(13, stub.CallsTo(nameof(ICalculoConfiguracionRepository.PublicarRecursoCalculoAsync)).Count);

        // Escenario A — Concurrencia: VersionRow desactualizada debe devolver HTTP 409 sin invocar persistencia.
        ParametroVersionDto targetParam = snapshot.VersionesParametro[0];
        ServiceResult staleConcurrency = await service.PublicarVersionRecursoAsync(
            "PARAMETER",
            targetParam.Id,
            new PublicarRecursoCalculoDto
            {
                HashEsperado = targetParam.Hash,
                VersionRow = targetParam.VersionRow - 1,
                Motivo = "Intento con VersionRow desactualizada en parámetro",
                Dependencias = []
            },
            usuarioId: 300,
            ip: "127.0.0.1");

        Assert.False(staleConcurrency.Success);
        Assert.Equal(409, staleConcurrency.StatusCode);
        Assert.Equal("La versión cambió desde que se cargó; actualice y vuelva a revisar.", staleConcurrency.Message);
        Assert.Equal(13, stub.CallsTo(nameof(ICalculoConfiguracionRepository.PublicarRecursoCalculoAsync)).Count);

        // Escenario B — Dependencia adicional no permitida en parámetro:
        // parámetro APPROVED con VersionRow real + función IF PUBLISHED con publicación durable válida.
        CalculationConfigurationSnapshotDto basePublished = BuildSeed25BaseSnapshot(state: "PUBLISHED");
        FuncionVersionDto publishedIf = basePublished.VersionesFuncion.Single(v => v.FuncionId == 1);
        var extraPinSnapshot = new CalculationConfigurationSnapshotDto
        {
            Funciones = basePublished.Funciones,
            VersionesFuncion = basePublished.VersionesFuncion,
            ArgumentosFuncion = basePublished.ArgumentosFuncion,
            Parametros = snapshot.Parametros,
            VersionesParametro = snapshot.VersionesParametro
        };
        string emptyDepHash = CalculoConfiguracionValidation.ComputeDependenciesHash([]);
        ICalculoConfiguracionRepository extraRepo = InterfaceStub.Create<ICalculoConfiguracionRepository>(out InterfaceStub extraStub);
        extraStub.On(nameof(ICalculoConfiguracionRepository.ObtenerSnapshotRuntimeAsync), _ => Task.FromResult(extraPinSnapshot));
        extraStub.On(nameof(ICalculoConfiguracionRepository.ObtenerPublicacionRecursoAsync), args =>
        {
            string kind = (string)args[0]!;
            long vId = (long)args[1]!;
            if (kind == "FUNCTION" && vId == publishedIf.Id)
            {
                return Task.FromResult<PersistedResourcePublication?>(
                    new PersistedResourcePublication(publishedIf.Id, "FUNCTION", publishedIf.Id, "IF", publishedIf.Version, publishedIf.Hash, emptyDepHash, []));
            }
            return Task.FromResult<PersistedResourcePublication?>(null);
        });
        extraStub.On(nameof(ICalculoConfiguracionRepository.PublicarRecursoCalculoAsync), _ => Task.FromResult(true));

        var extraService = new CalculoConfiguracionService(extraRepo);
        ServiceResult extraPin = await extraService.PublicarVersionRecursoAsync(
            "PARAMETER",
            targetParam.Id,
            new PublicarRecursoCalculoDto
            {
                HashEsperado = targetParam.Hash,
                VersionRow = targetParam.VersionRow,
                Motivo = "Intento con dependencia adicional no permitida en parámetro",
                Dependencias =
                [
                    new DependenciaRecursoCalculoDto
                    {
                        Tipo = "FUNCTION",
                        Codigo = "IF",
                        VersionId = publishedIf.Id,
                        Version = publishedIf.Version,
                        Hash = publishedIf.Hash
                    }
                ]
            },
            usuarioId: 300,
            ip: "127.0.0.1");

        Assert.False(extraPin.Success);
        Assert.Equal(400, extraPin.StatusCode);
        Assert.Equal("Una versión de parámetro no admite dependencias adicionales.", extraPin.Message);
        Assert.Empty(extraStub.CallsTo(nameof(ICalculoConfiguracionRepository.PublicarRecursoCalculoAsync)));
    }

    [Fact]
    public async Task Publish_All34OfficialFormulas_PassPublicationGateAndExactPinClosure()
    {
        CalculationConfigurationSnapshotDto baseSnapshot = BuildSeed25BaseSnapshot(state: "PUBLISHED");
        CatalogRevisionSnapshot[] catalogs = BuildCanonicalCalculationCatalogRevisions();
        Dictionary<string, FormulaDto> formulaMasters = new(StringComparer.OrdinalIgnoreCase);
        Dictionary<long, FormulaVersionDto> formulaVersionsByMaster = new();

        long idCounter = 500;
        foreach (InstitutionalFormulaDefinition item in InstitutionalFormulaDataset.All)
        {
            long masterId = ++idCounter;
            long versionId = masterId + 1000;
            string hash = CalculoConfiguracionValidation.Hash(item.SemanticExpression.Trim() + "|" + item.ResultType.Trim().ToUpperInvariant());
            formulaMasters[item.Code] = new FormulaDto
            {
                Id = masterId, Codigo = item.Code, Nombre = item.Code, Estado = "ACTIVE", VersionRow = 1
            };
            formulaVersionsByMaster[masterId] = new FormulaVersionDto
            {
                Id = versionId, FormulaId = masterId, Version = 1, Expresion = item.SemanticExpression,
                TipoResultado = item.ResultType, Estado = "APPROVED", Hash = hash, VersionRow = 2
            };
        }

        var fnByCode = baseSnapshot.Funciones.ToDictionary(
            f => f.Codigo,
            f => (Master: f, Version: baseSnapshot.VersionesFuncion.Single(v => v.FuncionId == f.Id)),
            StringComparer.OrdinalIgnoreCase);
        var paramByCode = baseSnapshot.Parametros.ToDictionary(
            p => p.Codigo,
            p => (Master: p, Version: baseSnapshot.VersionesParametro.Single(v => v.ParametroId == p.Id)),
            StringComparer.OrdinalIgnoreCase);
        var catByCode = catalogs.ToDictionary(c => c.Code, StringComparer.OrdinalIgnoreCase);

        string emptyDepHash = CalculoConfiguracionValidation.ComputeDependenciesHash([]);
        ICalculoConfiguracionRepository repository = InterfaceStub.Create<ICalculoConfiguracionRepository>(out InterfaceStub stub);
        stub.On(nameof(ICalculoConfiguracionRepository.ObtenerSnapshotRuntimeAsync), _ => Task.FromResult(baseSnapshot));
        stub.On(nameof(ICalculoConfiguracionRepository.ListarFormulasAsync), _ => Task.FromResult<IReadOnlyList<FormulaDto>>(formulaMasters.Values.ToArray()));
        stub.On(nameof(ICalculoConfiguracionRepository.ListarFormulaVersionesAsync), args =>
            Task.FromResult<IReadOnlyList<FormulaVersionDto>>([formulaVersionsByMaster[(long)args[0]!]]));
        stub.On(nameof(ICalculoConfiguracionRepository.ListarRevisionesCatalogoPersistidasAsync), _ =>
            Task.FromResult<IReadOnlyList<CatalogRevisionSnapshot>>(catalogs));
        stub.On(nameof(ICalculoConfiguracionRepository.ObtenerPublicacionRecursoAsync), args =>
        {
            string kind = (string)args[0]!;
            long vId = (long)args[1]!;
            if (kind == "FUNCTION")
            {
                var fn = baseSnapshot.VersionesFuncion.Single(v => v.Id == vId);
                var master = baseSnapshot.Funciones.Single(m => m.Id == fn.FuncionId);
                return Task.FromResult<PersistedResourcePublication?>(
                    new PersistedResourcePublication(vId, "FUNCTION", vId, master.Codigo, fn.Version, fn.Hash, emptyDepHash, []));
            }
            var param = baseSnapshot.VersionesParametro.Single(v => v.Id == vId);
            var pMaster = baseSnapshot.Parametros.Single(m => m.Id == param.ParametroId);
            return Task.FromResult<PersistedResourcePublication?>(
                new PersistedResourcePublication(vId, "PARAMETER", vId, pMaster.Codigo, param.Version, param.Hash, emptyDepHash, []));
        });
        stub.On(nameof(ICalculoConfiguracionRepository.PublicarRecursoCalculoAsync), _ => Task.FromResult(true));

        var service = new CalculoConfiguracionService(repository);
        var engine = new FormulaEngine();
        var registry = new DbDrivenFunctionRegistry(baseSnapshot.Funciones, baseSnapshot.VersionesFuncion, baseSnapshot.ArgumentosFuncion);
        var knownFields = InstitutionalFormulaReferenceResolver
            .ExpandAllowedNames(CampoCanonicoRegistry.Todos
                .SelectMany(f => new[] { f.ClaveCanonica, f.ClaveActual, f.ClaveBuilder })
                .Concat(InstitutionalCalculationContextKeys.Reserved))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (InstitutionalFormulaDefinition item in InstitutionalFormulaDataset.All)
        {
            FormulaDto master = formulaMasters[item.Code];
            FormulaVersionDto version = formulaVersionsByMaster[master.Id];
            FormulaExpressionAnalysis analysis = engine.AnalyzeExpression(version.Expresion, registry);

            var deps = new List<DependenciaRecursoCalculoDto>();
            foreach (string fnName in analysis.ReferencedFunctions)
            {
                var fn = fnByCode[fnName];
                deps.Add(new DependenciaRecursoCalculoDto
                {
                    Tipo = "FUNCTION", Codigo = fn.Master.Codigo, VersionId = fn.Version.Id, Version = fn.Version.Version, Hash = fn.Version.Hash
                });
            }
            foreach (string paramName in analysis.ReferencedNames.Where(n => !knownFields.Contains(n)))
            {
                var p = paramByCode[paramName];
                deps.Add(new DependenciaRecursoCalculoDto
                {
                    Tipo = "PARAMETER", Codigo = p.Master.Codigo, VersionId = p.Version.Id, Version = p.Version.Version, Hash = p.Version.Hash
                });
            }
            if (analysis.ReferencedCatalogs is not null)
            {
                foreach (string catCode in analysis.ReferencedCatalogs)
                {
                    CatalogRevisionSnapshot cat = catByCode[catCode];
                    deps.Add(new DependenciaRecursoCalculoDto
                    {
                        Tipo = "CATALOG", Codigo = cat.Code, VersionId = cat.CatalogId, Version = cat.Version,
                        Hash = cat.Hash, RevisionCatalogoId = cat.RevisionId, RuntimeHash = cat.RuntimeHash
                    });
                }
            }

            ServiceResult result = await service.PublicarVersionRecursoAsync(
                "FORMULA",
                version.Id,
                new PublicarRecursoCalculoDto
                {
                    HashEsperado = version.Hash,
                    VersionRow = version.VersionRow,
                    Motivo = $"Publicación institucional verificada de {item.Code}",
                    Dependencias = deps
                },
                usuarioId: 300,
                ip: "127.0.0.1");

            Assert.True(result.Success, $"Formula {item.Code} failed: {result.Message}");
        }

        Assert.Equal(34, stub.CallsTo(nameof(ICalculoConfiguracionRepository.PublicarRecursoCalculoAsync)).Count);
    }

    [Fact]
    public async Task Publish_AlreadyPublishedVersion_DelegatesDirectlyToDurableRetryPathWithoutRevalidatingLatestCatalogs()
    {
        CalculationConfigurationSnapshotDto snapshot = BuildSeed25BaseSnapshot(state: "PUBLISHED");
        FuncionVersionDto target = snapshot.VersionesFuncion[0];

        ICalculoConfiguracionRepository repository = InterfaceStub.Create<ICalculoConfiguracionRepository>(out InterfaceStub stub);
        stub.On(nameof(ICalculoConfiguracionRepository.ObtenerSnapshotRuntimeAsync), _ => Task.FromResult(snapshot));
        bool repositoryRetryResult = true;
        stub.On(nameof(ICalculoConfiguracionRepository.PublicarRecursoCalculoAsync), _ => Task.FromResult(repositoryRetryResult));

        var service = new CalculoConfiguracionService(repository);
        var request = new PublicarRecursoCalculoDto
        {
            HashEsperado = target.Hash,
            VersionRow = 1,
            Motivo = "Reintento exacto de publicación ya registrada",
            Dependencias = []
        };

        ServiceResult idempotent = await service.PublicarVersionRecursoAsync("FUNCTION", target.Id, request, usuarioId: 300, ip: "127.0.0.1");
        Assert.True(idempotent.Success);
        Assert.Equal(200, idempotent.StatusCode);
        Assert.Empty(stub.CallsTo(nameof(ICalculoConfiguracionRepository.ListarRevisionesCatalogoPersistidasAsync)));
        Assert.Empty(stub.CallsTo(nameof(ICalculoConfiguracionRepository.ObtenerPublicacionRecursoAsync)));

        repositoryRetryResult = false;
        ServiceResult conflict = await service.PublicarVersionRecursoAsync("FUNCTION", target.Id, request, usuarioId: 300, ip: "127.0.0.1");
        Assert.False(conflict.Success);
        Assert.Equal(409, conflict.StatusCode);
    }

    [Fact]
    public async Task Publish_FormulaCallingCompositeFunction_PreservesTransitivelyFrozenHistoricalCatalogRevisionAndDetectsConflicts()
    {
        CalculationConfigurationSnapshotDto baseSnapshot = BuildSeed25BaseSnapshot(state: "PUBLISHED");
        var lookupMaster = baseSnapshot.Funciones.Single(f => f.Codigo == "LOOKUP");
        var lookupVersion = baseSnapshot.VersionesFuncion.Single(v => v.FuncionId == lookupMaster.Id);

        CatalogSnapshot effLevelRev1 = new("CAT_EFECTIVIDAD_NIVEL", true,
        [
            new CatalogElement(1, "Inexistente", "0", 1, true),
            new CatalogElement(2, "Razonable", "2", 2, true)
        ]);
        CatalogSnapshot effLevelRev2 = new("CAT_EFECTIVIDAD_NIVEL", true,
        [
            new CatalogElement(1, "Inexistente", "0", 1, true),
            new CatalogElement(2, "Razonable", "3", 2, true)
        ]);

        var catRev1 = new CatalogRevisionSnapshot(50, 501, 1, "CAT_EFECTIVIDAD_NIVEL", CalculoConfiguracionValidation.Hash("rev1"), CatalogSnapshotHasher.Compute(effLevelRev1), effLevelRev1);
        var catRev2 = new CatalogRevisionSnapshot(50, 502, 2, "CAT_EFECTIVIDAD_NIVEL", CalculoConfiguracionValidation.Hash("rev2"), CatalogSnapshotHasher.Compute(effLevelRev2), effLevelRev2);

        const string compDsl = "LOOKUP(\"CAT_EFECTIVIDAD_NIVEL\", ESCALA, \"NUMBER\")";
        var compArg = new FuncionArgumentoDto { Id = 9001, FuncionVersionId = 901, Posicion = 1, Codigo = "ESCALA", Nombre = "Escala", Tipo = "TEXT", Requerido = true, Variadic = false };
        var compNormalized = CalculoConfiguracionValidation.ValidateFunctionVersion(new CrearFuncionVersionDto
        {
            Tipo = "COMPOSITE", TipoResultado = "DECIMAL", DefinicionDsl = compDsl, MinArity = 1, MaxArity = 1,
            Argumentos = [new FuncionArgumentoGuardarDto { Posicion = 1, Codigo = "ESCALA", Nombre = "Escala", Tipo = "TEXT", Requerido = true, Variadic = false }]
        });
        string compHash = CalculoConfiguracionValidation.Hash(string.Join("|", compNormalized.Tipo, "DECIMAL", compNormalized.Handler, compNormalized.Dsl, compNormalized.Signature));

        var compMaster = new FuncionDto { Id = 90, Codigo = "FN_EFF_COMP", Nombre = "Composite Eff", Categoria = "CONTROL", Estado = "ACTIVE", VersionRow = 1 };
        var compVersion = new FuncionVersionDto
        {
            Id = 901, FuncionId = 90, Version = 1, Tipo = "COMPOSITE", TipoResultado = "DECIMAL",
            SignatureJson = compNormalized.Signature, DefinicionDsl = compDsl, HandlerKey = null,
            MinArity = 1, MaxArity = 1, Estado = "PUBLISHED", Hash = compHash, VersionRow = 2
        };

        var extendedSnapshot = new CalculationConfigurationSnapshotDto
        {
            Funciones = baseSnapshot.Funciones.Concat([compMaster]).ToArray(),
            VersionesFuncion = baseSnapshot.VersionesFuncion.Concat([compVersion]).ToArray(),
            ArgumentosFuncion = baseSnapshot.ArgumentosFuncion.Concat([compArg]).ToArray(),
            Parametros = baseSnapshot.Parametros,
            VersionesParametro = baseSnapshot.VersionesParametro
        };

        var lookupPin = new DependenciaRecursoCalculoDto
        {
            Tipo = "FUNCTION", Codigo = "LOOKUP", VersionId = lookupVersion.Id, Version = 1, Hash = lookupVersion.Hash
        };
        var catRev1Pin = new DependenciaRecursoCalculoDto
        {
            Tipo = "CATALOG", Codigo = catRev1.Code, VersionId = catRev1.CatalogId, Version = catRev1.Version,
            Hash = catRev1.Hash, RevisionCatalogoId = catRev1.RevisionId, RuntimeHash = catRev1.RuntimeHash
        };
        var catRev2Pin = new DependenciaRecursoCalculoDto
        {
            Tipo = "CATALOG", Codigo = catRev2.Code, VersionId = catRev2.CatalogId, Version = catRev2.Version,
            Hash = catRev2.Hash, RevisionCatalogoId = catRev2.RevisionId, RuntimeHash = catRev2.RuntimeHash
        };
        var compPin = new DependenciaRecursoCalculoDto
        {
            Tipo = "FUNCTION", Codigo = compMaster.Codigo, VersionId = compVersion.Id, Version = 1, Hash = compHash
        };

        IReadOnlyList<DependenciaRecursoCalculoDto> compDurableDeps = CalculoConfiguracionValidation.CanonicalizePublicationDependencies([lookupPin, catRev1Pin]);
        string compDepHash = CalculoConfiguracionValidation.ComputeDependenciesHash(compDurableDeps);
        string emptyDepHash = CalculoConfiguracionValidation.ComputeDependenciesHash([]);

        const string formulaExpr = "FN_EFF_COMP(escala_preventivo)";
        string formulaHash = CalculoConfiguracionValidation.Hash(formulaExpr + "|DECIMAL");
        var formulaMaster = new FormulaDto { Id = 800, Codigo = "F_COMP_TEST", Nombre = "Test Comp", Estado = "ACTIVE", VersionRow = 1 };
        var formulaVersion = new FormulaVersionDto
        {
            Id = 8001, FormulaId = 800, Version = 1, Expresion = formulaExpr, TipoResultado = "DECIMAL",
            Estado = "APPROVED", Hash = formulaHash, VersionRow = 2
        };

        ICalculoConfiguracionRepository repository = InterfaceStub.Create<ICalculoConfiguracionRepository>(out InterfaceStub stub);
        stub.On(nameof(ICalculoConfiguracionRepository.ObtenerSnapshotRuntimeAsync), _ => Task.FromResult(extendedSnapshot));
        stub.On(nameof(ICalculoConfiguracionRepository.ListarFormulasAsync), _ => Task.FromResult<IReadOnlyList<FormulaDto>>([formulaMaster]));
        stub.On(nameof(ICalculoConfiguracionRepository.ListarFormulaVersionesAsync), _ => Task.FromResult<IReadOnlyList<FormulaVersionDto>>([formulaVersion]));
        // Latest catalog revision is NOW rev 2, while composite function froze rev 1!
        stub.On(nameof(ICalculoConfiguracionRepository.ListarRevisionesCatalogoPersistidasAsync), _ => Task.FromResult<IReadOnlyList<CatalogRevisionSnapshot>>([catRev2]));
        stub.On(nameof(ICalculoConfiguracionRepository.ObtenerRevisionCatalogoPorIdAsync), args =>
            Task.FromResult<CatalogRevisionSnapshot?>((long)args[0]! == 50 && (long)args[1]! == 501 ? catRev1 : null));
        stub.On(nameof(ICalculoConfiguracionRepository.ObtenerPublicacionRecursoAsync), args =>
        {
            long vId = (long)args[1]!;
            if (vId == compVersion.Id)
                return Task.FromResult<PersistedResourcePublication?>(new PersistedResourcePublication(701, "FUNCTION", compVersion.Id, compMaster.Codigo, 1, compHash, compDepHash, compDurableDeps));
            if (vId == lookupVersion.Id)
                return Task.FromResult<PersistedResourcePublication?>(new PersistedResourcePublication(700, "FUNCTION", lookupVersion.Id, "LOOKUP", 1, lookupVersion.Hash, emptyDepHash, []));
            return Task.FromResult<PersistedResourcePublication?>(null);
        });
        stub.On(nameof(ICalculoConfiguracionRepository.PublicarRecursoCalculoAsync), _ => Task.FromResult(true));

        var service = new CalculoConfiguracionService(repository);

        // Succeeds when preserving the exact transitively frozen rev 1!
        ServiceResult okResult = await service.PublicarVersionRecursoAsync(
            "FORMULA",
            formulaVersion.Id,
            new PublicarRecursoCalculoDto
            {
                HashEsperado = formulaHash,
                VersionRow = 2,
                Motivo = "Publicación preservando revisión transitiva congelada rev 1",
                Dependencias = [compPin, lookupPin, catRev1Pin]
            },
            usuarioId: 300,
            ip: "127.0.0.1");

        Assert.True(okResult.Success, okResult.Message);
        Assert.Single(stub.CallsTo(nameof(ICalculoConfiguracionRepository.ObtenerRevisionCatalogoPorIdAsync)));

        // Fails when trying to substitute rev 2 instead of the frozen transitive rev 1!
        ServiceResult mismatchResult = await service.PublicarVersionRecursoAsync(
            "FORMULA",
            formulaVersion.Id,
            new PublicarRecursoCalculoDto
            {
                HashEsperado = formulaHash,
                VersionRow = 2,
                Motivo = "Intento con revisión más reciente en vez de la congelada",
                Dependencias = [compPin, lookupPin, catRev2Pin]
            },
            usuarioId: 300,
            ip: "127.0.0.1");

        Assert.False(mismatchResult.Success);
        Assert.Equal(400, mismatchResult.StatusCode);

        // Fails when omitting a transitive pin!
        ServiceResult missingTransitive = await service.PublicarVersionRecursoAsync(
            "FORMULA",
            formulaVersion.Id,
            new PublicarRecursoCalculoDto
            {
                HashEsperado = formulaHash,
                VersionRow = 2,
                Motivo = "Intento omitiendo pin transitivo de catálogo",
                Dependencias = [compPin, lookupPin]
            },
            usuarioId: 300,
            ip: "127.0.0.1");

        Assert.False(missingTransitive.Success);
        Assert.Equal(400, missingTransitive.StatusCode);
    }

    private static CalculationConfigurationSnapshotDto BuildSeed25BaseSnapshot(string state)
    {
        var specs = new (long Id, string Code, string Handler, string ResultType, int Min, int? Max, string Sig, string Hash, (int Pos, string Code, string Type, bool Req, bool Var)[] Args)[]
        {
            (1, "IF", "IF_V1", "DECIMAL", 3, 3, """{"minArity":3,"maxArity":3,"arguments":[{"position":1,"code":"CONDITION","type":"BOOLEAN"},{"position":2,"code":"TRUE_VALUE","type":"VALUE"},{"position":3,"code":"FALSE_VALUE","type":"VALUE"}]}""", "9f3ed01e28f8a0186af06d4593c547d1fbbf8d5aad7d3715acc47cd4ec74cce5", [(1,"CONDITION","BOOLEAN",true,false),(2,"TRUE_VALUE","DECIMAL",true,false),(3,"FALSE_VALUE","DECIMAL",true,false)]),
            (2, "IFERROR", "IFERROR_V1", "DECIMAL", 2, 2, """{"minArity":2,"maxArity":2,"arguments":[{"position":1,"code":"VALUE","type":"VALUE"},{"position":2,"code":"FALLBACK","type":"VALUE"}]}""", "64773a17625b23dd78f0b793870d03bf39b6557b4229421143f34c92373da91e", [(1,"VALUE","DECIMAL",true,false),(2,"FALLBACK","DECIMAL",true,false)]),
            (3, "ROUND", "ROUND_V1", "DECIMAL", 2, 2, """{"minArity":2,"maxArity":2,"arguments":[{"position":1,"code":"VALUE","type":"DECIMAL"},{"position":2,"code":"DIGITS","type":"INTEGER"}]}""", "f5f79bf4c6c82242296087f0f380066b0424be21bfb1550f89e412c8af7e7b19", [(1,"VALUE","DECIMAL",true,false),(2,"DIGITS","INTEGER",true,false)]),
            (4, "ROUNDDOWN", "ROUNDDOWN_V1", "DECIMAL", 2, 2, """{"minArity":2,"maxArity":2,"arguments":[{"position":1,"code":"VALUE","type":"DECIMAL"},{"position":2,"code":"DIGITS","type":"INTEGER"}]}""", "033e03ffab642f7d213c3222954979f5b9a6870bf345dee0fe90eef1f62fac88", [(1,"VALUE","DECIMAL",true,false),(2,"DIGITS","INTEGER",true,false)]),
            (5, "MAX", "MAX_V1", "DECIMAL", 1, null, """{"minArity":1,"maxArity":null,"arguments":[{"position":1,"code":"VALUES","type":"DECIMAL","variadic":true}]}""", "8330ba1d886ada42be00159254588d383d263bcc78236f49cbaf9deb99a871d0", [(1,"VALUES","DECIMAL",true,true)]),
            (6, "MIN", "MIN_V1", "DECIMAL", 1, null, """{"minArity":1,"maxArity":null,"arguments":[{"position":1,"code":"VALUES","type":"DECIMAL","variadic":true}]}""", "fcdb1eacde731f2e4d15d9f23839a326b20d3ec538dccbcae3083c01eac5143d", [(1,"VALUES","DECIMAL",true,true)]),
            (7, "MOD", "MOD_V1", "DECIMAL", 2, 2, """{"minArity":2,"maxArity":2,"arguments":[{"position":1,"code":"VALUE","type":"DECIMAL"},{"position":2,"code":"DIVISOR","type":"DECIMAL"}]}""", "2b66d28d9d96a66a8514684f0440a3d3335a988d0b3e7fee18fbc96f6e661817", [(1,"VALUE","DECIMAL",true,false),(2,"DIVISOR","DECIMAL",true,false)]),
            (8, "OR", "OR_V1", "BOOLEAN", 1, null, """{"minArity":1,"maxArity":null,"arguments":[{"position":1,"code":"VALUES","type":"BOOLEAN","variadic":true}]}""", "f95176a968ca3bb693b978c7a70ace4bd2e8de4d7208eaa073e04b2fe9dd4da0", [(1,"VALUES","BOOLEAN",true,true)]),
            (9, "AND", "AND_V1", "BOOLEAN", 1, null, """{"minArity":1,"maxArity":null,"arguments":[{"position":1,"code":"VALUES","type":"BOOLEAN","variadic":true}]}""", "248c542f72b5898e7258fad9239d1a2fcaf8b179100d88d43438ad6951a0523f", [(1,"VALUES","BOOLEAN",true,true)]),
            (10, "LOOKUP", "LOOKUP_V1", "VALUE", 2, 3, """{"minArity":2,"maxArity":3,"arguments":[{"position":1,"code":"CATALOG","type":"TEXT"},{"position":2,"code":"INPUT","type":"VALUE"},{"position":3,"code":"RESULT_FIELD","type":"TEXT"}]}""", "4d8c042bd06b24c8a0e77b394fb8e9dceeabd9ea172dcd83ea03d2679389139b", [(1,"CATALOG","TEXT",true,false),(2,"INPUT","VALUE",true,false),(3,"RESULT_FIELD","TEXT",false,false)])
        };

        var functions = specs.Select(s => new FuncionDto { Id = s.Id, Codigo = s.Code, Nombre = s.Code, Categoria = "NATIVE", Estado = "ACTIVE", VersionRow = 1 }).ToArray();
        var fnVersions = specs.Select(s => new FuncionVersionDto
        {
            Id = s.Id + 100, FuncionId = s.Id, Version = 1, Tipo = "NATIVE", TipoResultado = s.ResultType,
            SignatureJson = s.Sig, HandlerKey = s.Handler, MinArity = s.Min, MaxArity = s.Max,
            Estado = state, Hash = s.Hash, VersionRow = 2
        }).ToArray();
        var fnArgs = specs.SelectMany(s => s.Args.Select(a => new FuncionArgumentoDto
        {
            Id = (s.Id + 100) * 10 + a.Pos, FuncionVersionId = s.Id + 100, Posicion = a.Pos,
            Codigo = a.Code, Nombre = a.Code, Tipo = a.Type, Requerido = a.Req, Variadic = a.Var
        })).ToArray();

        var parameters = new[]
        {
            new ParametroDto { Id = 1, Codigo = "PESO_PREVENTIVO", Nombre = "Peso preventivo", Tipo = "DECIMAL", Estado = "ACTIVE", VersionRow = 1 },
            new ParametroDto { Id = 2, Codigo = "PESO_DETECTIVO", Nombre = "Peso detectivo", Tipo = "DECIMAL", Estado = "ACTIVE", VersionRow = 1 },
            new ParametroDto { Id = 3, Codigo = "PESO_CORRECTIVO", Nombre = "Peso correctivo", Tipo = "DECIMAL", Estado = "ACTIVE", VersionRow = 1 }
        };
        var paramVersions = new[]
        {
            new ParametroVersionDto { Id = 201, ParametroId = 1, Version = 1, Tipo = "DECIMAL", ValorDecimal = 0.70m, Estado = state, Hash = Weight07Hash, VersionRow = 2 },
            new ParametroVersionDto { Id = 202, ParametroId = 2, Version = 1, Tipo = "DECIMAL", ValorDecimal = 0.15m, Estado = state, Hash = Weight015Hash, VersionRow = 2 },
            new ParametroVersionDto { Id = 203, ParametroId = 3, Version = 1, Tipo = "DECIMAL", ValorDecimal = 0.15m, Estado = state, Hash = Weight015Hash, VersionRow = 2 }
        };

        return new CalculationConfigurationSnapshotDto
        {
            Funciones = functions, VersionesFuncion = fnVersions, ArgumentosFuncion = fnArgs,
            Parametros = parameters, VersionesParametro = paramVersions
        };
    }

    private static CatalogRevisionSnapshot[] BuildCanonicalCalculationCatalogRevisions()
    {
        CatalogSnapshot riskLevels = MatrizRiesgosCatalogoCanonico.CrearSnapshotNivelRiesgo();
        string[] scales = ["Inexistente", "Inefectivo", "Razonable", "Parcialmente Efectivo", "Moderado", "Alta Efectividad"];
        string[] levels = ["0", "1", "2", "3", "4", "5"];
        string[] percentages = ["0", "0", "0.3", "0.5", "0.85", "0.9"];

        CatalogSnapshot effScale = new("CAT_EFECTIVIDAD_ESCALA", true,
            scales.Select((s, i) => new CatalogElement(i + 1, s, s, i + 1, true)).ToArray());
        CatalogSnapshot effLevel = new("CAT_EFECTIVIDAD_NIVEL", true,
            scales.Select((s, i) => new CatalogElement(i + 1, s, levels[i], i + 1, true)).ToArray());
        CatalogSnapshot effPct = new("CAT_EFECTIVIDAD_PORCENTAJE", true,
            scales.Select((s, i) => new CatalogElement(i + 1, s, percentages[i], i + 1, true)).ToArray());

        return
        [
            new(10, 101, 1, riskLevels.Code, CalculoConfiguracionValidation.Hash(riskLevels.Code), CatalogSnapshotHasher.Compute(riskLevels), riskLevels),
            new(11, 102, 1, effScale.Code, CalculoConfiguracionValidation.Hash(effScale.Code), CatalogSnapshotHasher.Compute(effScale), effScale),
            new(12, 103, 1, effLevel.Code, CalculoConfiguracionValidation.Hash(effLevel.Code), CatalogSnapshotHasher.Compute(effLevel), effLevel),
            new(13, 104, 1, effPct.Code, CalculoConfiguracionValidation.Hash(effPct.Code), CatalogSnapshotHasher.Compute(effPct), effPct)
        ];
    }
}
