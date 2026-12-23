using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using RL.API.Core.Security;
using RL.API.Features.Auditoria.Persistence;
using RL.API.Features.MatricesRiesgos;
using RL.API.Features.MatricesRiesgos.Application;
using RL.API.Features.MatricesRiesgos.Contracts;
using RL.API.Features.MatricesRiesgos.Domain;
using RL.API.Features.MatricesRiesgos.Persistence;
using RL.API.Infrastructure.Caching;
using RL.API.Shared.Results;
using RL.API.Tests.Support;
using Xunit;

namespace RL.API.Tests.Features.MatricesRiesgos;

public sealed class MatricesRiesgosP05EvaluacionesConsolidadasTests
{
    [Fact]
    public void Normalizer_OmiteModo_UsaPredeterminadaYValoresPorDefecto()
    {
        bool ok = ConsultaEvaluacionesConsolidadasNormalizer.TryNormalizar(
            new ConsultaEvaluacionesConsolidadasDto(),
            out ConsultaEvaluacionesConsolidadasNormalizada? norm,
            out string? error);

        Assert.True(ok, error);
        Assert.NotNull(norm);
        Assert.Equal("PREDETERMINADA", norm!.Modo);
        Assert.Equal(1, norm.Pagina);
        Assert.Equal(10, norm.RegistrosPorPagina);
        Assert.Equal("fecharegistro", norm.OrdenarPor);
        Assert.Equal("desc", norm.Orden);
        Assert.True(norm.IncluirOpciones);
    }

    [Theory]
    [InlineData("2026-03-31", "2026-03-31", 2026, 3, 31, 2026, 4, 1)]
    [InlineData("2025-12-31", "2026-01-01", 2025, 12, 31, 2026, 1, 2)]
    [InlineData("2024-02-28", "2024-02-29", 2024, 2, 28, 2024, 3, 1)]
    public void Normalizer_H04A_FechasCalendarioInclusivasSeConviertenASemiabiertoSinDobleDesplazamiento(
        string desde,
        string hasta,
        int y1, int m1, int d1,
        int y2, int m2, int d2)
    {
        bool ok = ConsultaEvaluacionesConsolidadasNormalizer.TryNormalizar(
            new ConsultaEvaluacionesConsolidadasDto
            {
                Modo = "TODAS_AUTORIZADAS",
                FechaRegistroDesde = desde,
                FechaRegistroHasta = hasta
            },
            out ConsultaEvaluacionesConsolidadasNormalizada? norm,
            out string? error);

        Assert.True(ok, error);
        Assert.NotNull(norm);
        Assert.Equal(new DateTime(y1, m1, d1, 0, 0, 0, DateTimeKind.Unspecified), norm!.FechaRegistroDesdeInclusiva);
        Assert.Equal(DateTimeKind.Unspecified, norm.FechaRegistroDesdeInclusiva!.Value.Kind);
        Assert.Equal(new DateTime(y2, m2, d2, 0, 0, 0, DateTimeKind.Unspecified), norm.FechaRegistroHastaExclusiva);
        Assert.Equal(DateTimeKind.Unspecified, norm.FechaRegistroHastaExclusiva!.Value.Kind);
    }

    [Theory]
    [InlineData("INVALIDO", null, null, null, null, "fechaRegistro", "desc", 1, 10)]
    [InlineData("PREDETERMINADA", 5L, null, null, null, "fechaRegistro", "desc", 1, 10)]
    [InlineData("FAMILIA", null, null, null, null, "fechaRegistro", "desc", 1, 10)]
    [InlineData("FAMILIA", 0L, null, null, null, "fechaRegistro", "desc", 1, 10)]
    [InlineData("TODAS_AUTORIZADAS", 5L, null, null, null, "fechaRegistro", "desc", 1, 10)]
    [InlineData("TODAS_AUTORIZADAS", null, 12L, null, null, "fechaRegistro", "desc", 1, 10)]
    [InlineData("TODAS_AUTORIZADAS", null, null, "2026-04-10", "2026-04-01", "fechaRegistro", "desc", 1, 10)]
    [InlineData("TODAS_AUTORIZADAS", null, null, "2026-02-30", null, "fechaRegistro", "desc", 1, 10)]
    [InlineData("TODAS_AUTORIZADAS", null, null, "16/12/2026", null, "fechaRegistro", "desc", 1, 10)]
    [InlineData("TODAS_AUTORIZADAS", null, null, null, "2026-13-01", "fechaRegistro", "desc", 1, 10)]
    [InlineData("TODAS_AUTORIZADAS", null, null, null, null, "fechaRegistro; DROP TABLE RL_MR_RIESGOS", "desc", 1, 10)]
    [InlineData("TODAS_AUTORIZADAS", null, null, null, null, "fechaRegistro", "desc; --", 1, 10)]
    [InlineData("TODAS_AUTORIZADAS", null, null, null, null, "fechaRegistro", "desc", 0, 10)]
    [InlineData("TODAS_AUTORIZADAS", null, null, null, null, "fechaRegistro", "desc", 1, 0)]
    [InlineData("TODAS_AUTORIZADAS", null, null, null, null, "fechaRegistro", "desc", 1, 201)]
    public void Normalizer_CombinacionesInvalidas_RechazaConError(
        string modo,
        long? familiaId,
        long? versionId,
        string? fechaDesde,
        string? fechaHasta,
        string ordenarPor,
        string orden,
        int pagina,
        int registrosPorPagina)
    {
        bool ok = ConsultaEvaluacionesConsolidadasNormalizer.TryNormalizar(
            new ConsultaEvaluacionesConsolidadasDto
            {
                Modo = modo,
                FamiliaId = familiaId,
                VersionId = versionId,
                FechaRegistroDesde = fechaDesde,
                FechaRegistroHasta = fechaHasta,
                OrdenarPor = ordenarPor,
                Orden = orden,
                Pagina = pagina,
                RegistrosPorPagina = registrosPorPagina
            },
            out ConsultaEvaluacionesConsolidadasNormalizada? norm,
            out string? error);

        Assert.False(ok);
        Assert.Null(norm);
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    [Fact]
    public void Normalizer_EstadoInvalidoYBuscarExcesivo_RechazaConError()
    {
        Assert.False(ConsultaEvaluacionesConsolidadasNormalizer.TryNormalizar(
            new ConsultaEvaluacionesConsolidadasDto { Estado = "INVALIDO" },
            out _,
            out _));

        Assert.False(ConsultaEvaluacionesConsolidadasNormalizer.TryNormalizar(
            new ConsultaEvaluacionesConsolidadasDto { Buscar = new string('A', 201) },
            out _,
            out _));
    }

    [Fact]
    public async Task AppService_PredeterminadaConVersionHistoricaDeMismaFamilia_H01A_PermiteConsulta()
    {
        IMatricesRiesgosRepository repoInstance = InterfaceStub.Create<IMatricesRiesgosRepository>(out InterfaceStub repo);
        repo.On(nameof(IMatricesRiesgosRepository.ObtenerFamiliaPredeterminadaAsync), _ =>
            Task.FromResult<FamiliaPredeterminadaDto?>(new FamiliaPredeterminadaDto
            {
                Configurada = true,
                FamiliaId = 10,
                FamiliaCodigo = "FAM_A",
                FamiliaNombre = "Familia A"
            }));
        repo.On(nameof(IMatricesRiesgosRepository.ObtenerVersionFormularioAsync), _ =>
            Task.FromResult<VersionFormularioDto?>(new VersionFormularioDto
            {
                VerId = 101,
                VerFamiliaId = 10,
                VerCodigo = "FAM_A_V1",
                VerVersion = 1,
                VerEstado = "RETIRED",
                VerVigente = false
            }));
        repo.On(nameof(IMatricesRiesgosRepository.ListarEvaluacionesConsolidadasAsync), args =>
        {
            var f = (ConsultaEvaluacionesConsolidadasNormalizada)args[0]!;
            Assert.Equal("PREDETERMINADA", f.Modo);
            Assert.Equal(101L, f.VersionId);
            Assert.Equal(10L, args[1]);
            Assert.False((bool)args[4]!);

            return Task.FromResult(new EvaluacionesConsolidadasPaginadasDto
            {
                ModoAplicado = "PREDETERMINADA",
                FamiliaResueltaId = 10,
                FamiliaResueltaCodigo = "FAM_A",
                FamiliaResueltaNombre = "Familia A",
                VersionResueltaId = 101,
                TotalEvaluaciones = 10,
                TotalRiesgos = 8,
                Pagina = 1,
                RegistrosPorPagina = 10
            });
        });

        var service = CrearAppService(repoInstance);
        ServiceResult<EvaluacionesConsolidadasPaginadasDto> result = await service.ListarEvaluacionesConsolidadasAsync(
            new ConsultaEvaluacionesConsolidadasDto
            {
                Modo = "PREDETERMINADA",
                VersionId = 101
            });

        Assert.True(result.Success);
        Assert.Equal(200, result.StatusCode);
        Assert.Equal(10, result.Data!.TotalEvaluaciones);
        Assert.Equal(8, result.Data.TotalRiesgos);
        Assert.Equal(101, result.Data.VersionResueltaId);
    }

    [Fact]
    public async Task AppService_VersionCruzadaDeOtraFamilia_Devuelve400SinRevelarRecursosAjenos()
    {
        IMatricesRiesgosRepository repoInstance = InterfaceStub.Create<IMatricesRiesgosRepository>(out InterfaceStub repo);
        repo.On(nameof(IMatricesRiesgosRepository.ObtenerFamiliaPredeterminadaAsync), _ =>
            Task.FromResult<FamiliaPredeterminadaDto?>(new FamiliaPredeterminadaDto
            {
                Configurada = true,
                FamiliaId = 10,
                FamiliaCodigo = "FAM_A",
                FamiliaNombre = "Familia A"
            }));
        repo.On(nameof(IMatricesRiesgosRepository.ObtenerVersionFormularioAsync), _ =>
            Task.FromResult<VersionFormularioDto?>(new VersionFormularioDto
            {
                VerId = 201,
                VerFamiliaId = 20,
                VerCodigo = "FAM_SECRETA_B_V1",
                VerVersion = 1,
                VerEstado = "PUBLISHED",
                VerVigente = true
            }));

        var service = CrearAppService(repoInstance);
        ServiceResult<EvaluacionesConsolidadasPaginadasDto> result = await service.ListarEvaluacionesConsolidadasAsync(
            new ConsultaEvaluacionesConsolidadasDto
            {
                Modo = "PREDETERMINADA",
                VersionId = 201
            });

        Assert.False(result.Success);
        Assert.Equal(400, result.StatusCode);
        Assert.DoesNotContain("FAM_SECRETA_B", result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("20", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task AppService_SinFamiliaPredeterminada_RetornaEstadoExplicitoSinFallbackSilencioso()
    {
        IMatricesRiesgosRepository repoInstance = InterfaceStub.Create<IMatricesRiesgosRepository>(out InterfaceStub repo);
        repo.On(nameof(IMatricesRiesgosRepository.ObtenerFamiliaPredeterminadaAsync), _ =>
            Task.FromResult<FamiliaPredeterminadaDto?>(null));
        repo.On(nameof(IMatricesRiesgosRepository.ListarEvaluacionesConsolidadasAsync), args =>
        {
            Assert.Null(args[1]);
            Assert.True((bool)args[4]!);
            return Task.FromResult(new EvaluacionesConsolidadasPaginadasDto
            {
                ModoAplicado = "PREDETERMINADA",
                SinFamiliaPredeterminada = true,
                TotalEvaluaciones = 0,
                TotalRiesgos = 0,
                Pagina = 1,
                RegistrosPorPagina = 10
            });
        });

        var service = CrearAppService(repoInstance);
        ServiceResult<EvaluacionesConsolidadasPaginadasDto> result = await service.ListarEvaluacionesConsolidadasAsync(
            new ConsultaEvaluacionesConsolidadasDto { Modo = "PREDETERMINADA" });

        Assert.True(result.Success);
        Assert.True(result.Data!.SinFamiliaPredeterminada);
        Assert.Empty(result.Data.Items);
        Assert.Equal(0, result.Data.TotalEvaluaciones);
        Assert.Equal(0, result.Data.TotalRiesgos);

        ServiceResult<EvaluacionesConsolidadasPaginadasDto> conVersion = await service.ListarEvaluacionesConsolidadasAsync(
            new ConsultaEvaluacionesConsolidadasDto { Modo = "PREDETERMINADA", VersionId = 101 });
        Assert.False(conVersion.Success);
        Assert.Equal(400, conVersion.StatusCode);
    }

    [Fact]
    public async Task AppService_FamiliaArchivadaExistente_EsConsultableEnSoloLectura()
    {
        IMatricesRiesgosRepository repoInstance = InterfaceStub.Create<IMatricesRiesgosRepository>(out InterfaceStub repo);
        repo.On(nameof(IMatricesRiesgosRepository.ObtenerFamiliaFormularioPorIdAsync), _ =>
            Task.FromResult<FamiliaFormularioDto?>(new FamiliaFormularioDto
            {
                FamId = 40,
                FamCodigo = "FAM_ARCH",
                FamNombre = "Familia Archivada",
                FamActivo = false,
                FamArchivada = true
            }));
        repo.On(nameof(IMatricesRiesgosRepository.ListarEvaluacionesConsolidadasAsync), args =>
        {
            Assert.Equal(40L, args[1]);
            Assert.False((bool)args[4]!);
            return Task.FromResult(new EvaluacionesConsolidadasPaginadasDto
            {
                ModoAplicado = "FAMILIA",
                FamiliaResueltaId = 40,
                FamiliaResueltaCodigo = "FAM_ARCH",
                TotalEvaluaciones = 2,
                TotalRiesgos = 2
            });
        });

        var service = CrearAppService(repoInstance);
        ServiceResult<EvaluacionesConsolidadasPaginadasDto> result = await service.ListarEvaluacionesConsolidadasAsync(
            new ConsultaEvaluacionesConsolidadasDto { Modo = "FAMILIA", FamiliaId = 40 });

        Assert.True(result.Success);
        Assert.Equal(40L, result.Data!.FamiliaResueltaId);
        Assert.Equal(2, result.Data.TotalEvaluaciones);
    }

    [Fact]
    public async Task CachedAppService_NoMezclaCacheEntreConsultasDeEvaluacionesConsolidadas()
    {
        int llamadas = 0;
        IMatricesRiesgosRepository repo = InterfaceStub.Create<IMatricesRiesgosRepository>(out InterfaceStub repoStub);
        repoStub.On(nameof(IMatricesRiesgosRepository.ListarEvaluacionesConsolidadasAsync), _ =>
        {
            llamadas++;
            return Task.FromResult(new EvaluacionesConsolidadasPaginadasDto { TotalEvaluaciones = llamadas });
        });

        MatricesRiesgosAppService inner = CrearAppService(repo);
        IApplicationCache cache = InterfaceStub.Create<IApplicationCache>(out _);
        var cached = new CachedMatricesRiesgosAppService(inner, cache, new ApplicationCacheSettings());

        var r1 = await cached.ListarEvaluacionesConsolidadasAsync(new ConsultaEvaluacionesConsolidadasDto { Modo = "TODAS_AUTORIZADAS" });
        var r2 = await cached.ListarEvaluacionesConsolidadasAsync(new ConsultaEvaluacionesConsolidadasDto { Modo = "TODAS_AUTORIZADAS" });

        Assert.Equal(2, llamadas);
        Assert.Equal(1, r1.Data!.TotalEvaluaciones);
        Assert.Equal(2, r2.Data!.TotalEvaluaciones);
    }

    [Fact]
    public async Task Controller_ListarEvaluacionesConsolidadas_ContratoHttpYAutorizacionPorModulo10SinRestriccionPorRol()
    {
        MethodInfo method = typeof(MatricesRiesgosController)
            .GetMethod(nameof(MatricesRiesgosController.ListarEvaluacionesConsolidadas))!;
        HttpGetAttribute httpGet = Assert.IsType<HttpGetAttribute>(method.GetCustomAttribute<HttpGetAttribute>());
        Assert.Equal("evaluaciones/consolidadas", httpGet.Template);
        Assert.Empty(method.GetCustomAttributes<AuthorizeAttribute>(inherit: false));

        ModuloAuthorizeAttribute moduleGuard = Assert.IsType<ModuloAuthorizeAttribute>(
            typeof(MatricesRiesgosController).GetCustomAttribute<ModuloAuthorizeAttribute>(inherit: true));

        // 401 sin autenticación
        AuthorizationFilterContext anon = CrearContextoAutorizacion(new ClaimsPrincipal(new ClaimsIdentity()), true, []);
        await moduleGuard.OnAuthorizationAsync(anon);
        Assert.Equal(StatusCodes.Status401Unauthorized, Assert.IsType<UnauthorizedObjectResult>(anon.Result).StatusCode);

        // 403 con módulo 2 pero sin módulo 10
        AuthorizationFilterContext soloMod2 = CrearContextoAutorizacion(CrearUsuario(SystemRoles.Administrador, "2"), true, [2]);
        await moduleGuard.OnAuthorizationAsync(soloMod2);
        Assert.Equal(StatusCodes.Status403Forbidden, Assert.IsType<ObjectResult>(soloMod2.Result).StatusCode);

        // 403 cuando módulo 10 fue revocado en vivo (claim viejo con 10, BD actual sin 10)
        AuthorizationFilterContext revocado = CrearContextoAutorizacion(CrearUsuario(SystemRoles.Analista, "10"), true, [2]);
        await moduleGuard.OnAuthorizationAsync(revocado);
        Assert.Equal(StatusCodes.Status403Forbidden, Assert.IsType<ObjectResult>(revocado.Result).StatusCode);

        // 200 permitido para cualquier rol activo con módulo 10 efectivo (incluyendo roles futuros)
        foreach (string rol in new[] { SystemRoles.Administrador, SystemRoles.Supervisor, SystemRoles.Analista, "AUDITOR_INSTITUCIONAL" })
        {
            AuthorizationFilterContext permitido = CrearContextoAutorizacion(CrearUsuario(rol, ""), true, [10]);
            await moduleGuard.OnAuthorizationAsync(permitido);
            Assert.Null(permitido.Result);
        }

        // Respuesta 200 y 400 del controlador
        IMatricesRiesgosAppService serviceInstance = InterfaceStub.Create<IMatricesRiesgosAppService>(out InterfaceStub serviceStub);
        serviceStub.On(nameof(IMatricesRiesgosAppService.ListarEvaluacionesConsolidadasAsync), args =>
        {
            var dto = (ConsultaEvaluacionesConsolidadasDto)args[0]!;
            if (dto.Modo == "INVALIDO")
            {
                return Task.FromResult(ServiceResult<EvaluacionesConsolidadasPaginadasDto>.BadRequest("Modo inválido"));
            }

            return Task.FromResult(ServiceResult<EvaluacionesConsolidadasPaginadasDto>.Ok(
                new EvaluacionesConsolidadasPaginadasDto
                {
                    TotalEvaluaciones = 3,
                    TotalRiesgos = 2,
                    Items = new List<EvaluacionConsolidadaItemDto>
                    {
                        new() { EvaId = 500, EvaRiesgoId = 10, EvaVersionId = 999, VersionNumero = 2 }
                    }
                }));
        });

        var controller = new MatricesRiesgosController(serviceInstance, NullLogger<MatricesRiesgosController>.Instance);
        OkObjectResult ok = Assert.IsType<OkObjectResult>(
            await controller.ListarEvaluacionesConsolidadas(new ConsultaEvaluacionesConsolidadasDto()));
        object envelope = Assert.IsAssignableFrom<object>(ok.Value);
        PropertyInfo dataProp = envelope.GetType().GetProperty("datos") ?? envelope.GetType().GetProperty("data")!;
        EvaluacionesConsolidadasPaginadasDto payload = Assert.IsType<EvaluacionesConsolidadasPaginadasDto>(dataProp.GetValue(envelope));
        Assert.Equal(3, payload.TotalEvaluaciones);
        Assert.Equal(2, payload.TotalRiesgos);
        Assert.Equal("v2", payload.Items[0].VersionEtiqueta);

        ObjectResult bad = Assert.IsType<ObjectResult>(
            await controller.ListarEvaluacionesConsolidadas(new ConsultaEvaluacionesConsolidadasDto { Modo = "INVALIDO" }));
        Assert.Equal(StatusCodes.Status400BadRequest, bad.StatusCode);
    }

    [Fact]
    public void EndpointsLegacy_EvaluacionesYConsolidadoPaginado_PermanecenIntactos()
    {
        MethodInfo legacyEvaluaciones = typeof(MatricesRiesgosController)
            .GetMethod(nameof(MatricesRiesgosController.ListarEvaluacionesPaginadas))!;
        Assert.Equal("evaluaciones", Assert.IsType<HttpGetAttribute>(legacyEvaluaciones.GetCustomAttribute<HttpGetAttribute>()).Template);

        MethodInfo legacyConsolidado = typeof(MatricesRiesgosController)
            .GetMethod(nameof(MatricesRiesgosController.ObtenerConsolidadoPaginado))!;
        Assert.Equal("consolidado/paginado", Assert.IsType<HttpGetAttribute>(legacyConsolidado.GetCustomAttribute<HttpGetAttribute>()).Template);
    }

    [Fact]
    public async Task Cancelacion_PropagaMismoCancellationTokenPorControllerCacheAppServiceYRepositorio_YPreservaErroresReales()
    {
        var observedTokens = new List<CancellationToken>();
        IMatricesRiesgosRepository repo = InterfaceStub.Create<IMatricesRiesgosRepository>(out InterfaceStub repoStub);
        repoStub.On(nameof(IMatricesRiesgosRepository.ObtenerFamiliaFormularioPorIdAsync), args =>
        {
            observedTokens.Add((CancellationToken)args[1]!);
            return Task.FromResult<FamiliaFormularioDto?>(new FamiliaFormularioDto { FamId = 10, FamCodigo = "FAM10", FamNombre = "Familia 10" });
        });
        repoStub.On(nameof(IMatricesRiesgosRepository.ObtenerVersionFormularioAsync), args =>
        {
            observedTokens.Add((CancellationToken)args[1]!);
            return Task.FromResult<VersionFormularioDto?>(new VersionFormularioDto { VerId = 20, VerFamiliaId = 10, VerVersion = 1 });
        });
        repoStub.On(nameof(IMatricesRiesgosRepository.ListarEvaluacionesConsolidadasAsync), args =>
        {
            var token = (CancellationToken)args[5]!;
            observedTokens.Add(token);
            token.ThrowIfCancellationRequested();
            return Task.FromResult(new EvaluacionesConsolidadasPaginadasDto { TotalEvaluaciones = 1, TotalRiesgos = 1 });
        });

        IApplicationCache cache = InterfaceStub.Create<IApplicationCache>(out _);
        var cached = new CachedMatricesRiesgosAppService(CrearAppService(repo), cache, new ApplicationCacheSettings());
        var controller = new MatricesRiesgosController(cached, NullLogger<MatricesRiesgosController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        using var activeCts = new CancellationTokenSource();
        var filtro = new ConsultaEvaluacionesConsolidadasDto { Modo = "FAMILIA", FamiliaId = 10, VersionId = 20 };
        OkObjectResult ok = Assert.IsType<OkObjectResult>(
            await controller.ListarEvaluacionesConsolidadas(filtro, activeCts.Token));
        Assert.Equal(StatusCodes.Status200OK, ok.StatusCode);
        Assert.Equal(3, observedTokens.Count);
        Assert.All(observedTokens, token => Assert.Equal(activeCts.Token, token));

        // Cancelación previa: propaga OperationCanceledException sin convertir en HTTP 500 ni consultar repositorio
        observedTokens.Clear();
        using var cancelledCts = new CancellationTokenSource();
        cancelledCts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            controller.ListarEvaluacionesConsolidadas(filtro, cancelledCts.Token));
        Assert.Empty(observedTokens);

        // Cancelación en curso durante ejecución de repositorio
        using var inFlightCts = new CancellationTokenSource();
        repoStub.On(nameof(IMatricesRiesgosRepository.ListarEvaluacionesConsolidadasAsync), args =>
        {
            var token = (CancellationToken)args[5]!;
            inFlightCts.Cancel();
            token.ThrowIfCancellationRequested();
            return Task.FromResult(new EvaluacionesConsolidadasPaginadasDto());
        });
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            controller.ListarEvaluacionesConsolidadas(filtro, inFlightCts.Token));

        // Error real inesperado (sin cancelación de cliente): mantiene respuesta segura HTTP 500
        repoStub.On(nameof(IMatricesRiesgosRepository.ListarEvaluacionesConsolidadasAsync), _ =>
            Task.FromException<EvaluacionesConsolidadasPaginadasDto>(new InvalidOperationException("Fallo real Oracle")));
        using var errorCts = new CancellationTokenSource();
        ObjectResult error500 = Assert.IsType<ObjectResult>(
            await controller.ListarEvaluacionesConsolidadas(filtro, errorCts.Token));
        Assert.Equal(StatusCodes.Status500InternalServerError, error500.StatusCode);
    }

    [Fact]
    public async Task CancelacionExportacion_PropagaMismoCancellationTokenDesdeReportesControllerHastaConsultaInicial_SinEntregarArchivoParcial()
    {
        var observedExportTokens = new List<CancellationToken>();
        IMatricesRiesgosAppService appStubInstance = InterfaceStub.Create<IMatricesRiesgosAppService>(out InterfaceStub appStub);
        appStub.On(nameof(IMatricesRiesgosAppService.ListarEvaluacionesConsolidadasParaExportacionAsync), args =>
        {
            var token = (CancellationToken)args[1]!;
            observedExportTokens.Add(token);
            token.ThrowIfCancellationRequested();
            return Task.FromResult(ServiceResult<EvaluacionesConsolidadasPaginadasDto>.Ok(
                new EvaluacionesConsolidadasPaginadasDto { TotalEvaluaciones = 0, TotalRiesgos = 0 }));
        });
        IMatricesRiesgosReportExportService exportInstance = InterfaceStub.Create<IMatricesRiesgosReportExportService>(out InterfaceStub exportStub);
        int exportCalls = 0;
        exportStub.On(nameof(IMatricesRiesgosReportExportService.CrearExcelEvaluacionesConsolidadasAsync), _ =>
        {
            exportCalls++;
            return Task.FromResult(new ArchivoReporteDto(Array.Empty<byte>(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "vacio.xlsx"));
        });
        exportStub.On(nameof(IMatricesRiesgosReportExportService.CrearPdfEvaluacionesConsolidadasAsync), _ =>
        {
            exportCalls++;
            return Task.FromResult(new ArchivoReporteDto(Array.Empty<byte>(), "application/pdf", "vacio.pdf"));
        });
        IInstitutionalProjectionService projInstance = InterfaceStub.Create<IInstitutionalProjectionService>(out _);

        var reportesController = new MatricesRiesgosReportesController(appStubInstance, exportInstance, projInstance)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = CrearUsuario(SystemRoles.Analista, "10") }
            }
        };

        using var cancelledCts = new CancellationTokenSource();
        cancelledCts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            reportesController.DescargarEvaluacionesConsolidadasExcel(new ConsultaEvaluacionesConsolidadasDto(), cancelledCts.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            reportesController.DescargarEvaluacionesConsolidadasPdf(new ConsultaEvaluacionesConsolidadasDto(), cancelledCts.Token));

        Assert.Equal(2, observedExportTokens.Count);
        Assert.All(observedExportTokens, token => Assert.Equal(cancelledCts.Token, token));
        Assert.Equal(0, exportCalls);
    }

    private static MatricesRiesgosAppService CrearAppService(IMatricesRiesgosRepository repo)
    {
        IFormularioValidador validador = InterfaceStub.Create<IFormularioValidador>(out _);
        IMatricesRiesgoService calculador = InterfaceStub.Create<IMatricesRiesgoService>(out _);
        IAuditoriaRepository auditoria = InterfaceStub.Create<IAuditoriaRepository>(out InterfaceStub auditoriaStub);
        auditoriaStub.On("RegistrarAsync", _ => Task.CompletedTask);
        return MatricesRiesgosTestFactory.CreateAppService(repo, validador, calculador, auditoria);
    }

    private static ClaimsPrincipal CrearUsuario(string rol, string modulosClaim)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, "42"),
            new(ClaimTypes.Role, rol),
            new("modulos", modulosClaim)
        };
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"));
    }

    private static AuthorizationFilterContext CrearContextoAutorizacion(
        ClaimsPrincipal user,
        bool usuarioActivo,
        int[] modulosActuales)
    {
        var services = new ServiceCollection();
        services.AddSingleton<ICurrentUserAuthorizationStore>(
            new FakeAuthorizationStore(usuarioActivo, modulosActuales));
        var httpContext = new DefaultHttpContext
        {
            User = user,
            RequestServices = services.BuildServiceProvider()
        };

        var actionContext = new ActionContext(
            httpContext,
            new RouteData(),
            new ActionDescriptor(),
            new ModelStateDictionary());

        return new AuthorizationFilterContext(actionContext, new List<IFilterMetadata>());
    }

    private sealed class FakeAuthorizationStore(bool usuarioActivo, IReadOnlyCollection<int> modulosActuales)
        : ICurrentUserAuthorizationStore
    {
        public Task<CurrentUserAuthorizationSnapshot?> GetCurrentAsync(long userId, System.Threading.CancellationToken cancellationToken = default) =>
            Task.FromResult<CurrentUserAuthorizationSnapshot?>(new(usuarioActivo, modulosActuales));
    }
}
