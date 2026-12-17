using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using RL.API.Features.Auditoria.Persistence;
using RL.API.Features.MatricesRiesgos.Application;
using RL.API.Features.MatricesRiesgos.Contracts;
using RL.API.Features.MatricesRiesgos.Domain;
using RL.API.Features.MatricesRiesgos.Persistence;
using RL.API.Shared.Results;
using RL.API.Tests.Support;
using Xunit;

namespace RL.API.Tests.Features.MatricesRiesgos;

public sealed class EvaluacionesMultifamiliaReusoP05Tests
{
    [Theory]
    [InlineData("vri", "vri")]
    [InlineData("vrr", "vrr")]
    [InlineData("nivelResidual", "nivelresidual")]
    public void Normalizer_PermiteOrdenOperativoVriVrrYNivelResidual(string entrada, string esperado)
    {
        bool ok = ConsultaEvaluacionesConsolidadasNormalizer.TryNormalizar(
            new ConsultaEvaluacionesConsolidadasDto
            {
                Modo = "PREDETERMINADA",
                OrdenarPor = entrada,
                Orden = "desc"
            },
            out ConsultaEvaluacionesConsolidadasNormalizada? norm,
            out string? error);

        Assert.True(ok, error);
        Assert.NotNull(norm);
        Assert.Equal(esperado, norm!.OrdenarPor);
        Assert.Equal("desc", norm.Orden);
    }

    [Fact]
    public async Task ListarEvaluacionesPaginadas_ConModoFamilia_ReutilizaMotorP05YProyectaCamposYContadoresServidor()
    {
        IMatricesRiesgosRepository repoInstance = InterfaceStub.Create<IMatricesRiesgosRepository>(out InterfaceStub repo);
        repo.On(nameof(IMatricesRiesgosRepository.ObtenerFamiliaFormularioPorIdAsync), args =>
        {
            Assert.Equal(22L, args[0]);
            return Task.FromResult<FamiliaFormularioDto?>(new FamiliaFormularioDto
            {
                FamId = 22,
                FamCodigo = "PRUEBA",
                FamNombre = "Prueba",
                FamActivo = true
            });
        });
        repo.On(nameof(IMatricesRiesgosRepository.ObtenerVersionFormularioAsync), args =>
        {
            Assert.Equal(202L, args[0]);
            return Task.FromResult<VersionFormularioDto?>(new VersionFormularioDto
            {
                VerId = 202,
                VerFamiliaId = 22,
                VerCodigo = "PRUEBA_V2",
                VerVersion = 2,
                VerEstado = "PUBLISHED",
                VerVigente = true
            });
        });

        bool p05Invocado = false;
        repo.On(nameof(IMatricesRiesgosRepository.ListarEvaluacionesConsolidadasAsync), args =>
        {
            p05Invocado = true;
            var filtro = Assert.IsType<ConsultaEvaluacionesConsolidadasNormalizada>(args[0]);
            Assert.Equal("FAMILIA", filtro.Modo);
            Assert.Equal(22L, filtro.FamiliaId);
            Assert.Equal(202L, filtro.VersionId);
            Assert.Equal(77L, filtro.RegistradorId);
            Assert.Equal("BORRADOR", filtro.Estado);
            Assert.Equal("114", filtro.Buscar);
            Assert.Equal(new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Unspecified), filtro.FechaRegistroDesdeInclusiva);
            Assert.Equal(new DateTime(2026, 12, 18, 0, 0, 0, DateTimeKind.Unspecified), filtro.FechaRegistroHastaExclusiva);
            Assert.Equal(22L, args[1]);
            Assert.Equal("PRUEBA", args[2]);
            Assert.Equal("Prueba", args[3]);
            Assert.Equal(false, args[4]);

            return Task.FromResult(new EvaluacionesConsolidadasPaginadasDto
            {
                Items = new List<EvaluacionConsolidadaItemDto>
                {
                    new()
                    {
                        EvaId = 114,
                        EvaRiesgoId = 7,
                        RiesgoCodigo = "ROTR-AFIL-2",
                        RiesgoNombre = "Riesgo Prueba",
                        FamiliaId = 22,
                        FamiliaCodigo = "PRUEBA",
                        FamiliaNombre = "Prueba",
                        FamiliaActiva = true,
                        FamiliaArchivada = false,
                        EvaVersionId = 202,
                        VersionCodigo = "PRUEBA_V2",
                        VersionNumero = 2,
                        VersionEstado = "PUBLISHED",
                        VersionVigente = true,
                        RegistradorId = 77,
                        RegistradorNombre = "Analista UAT",
                        Estado = "BORRADOR",
                        FechaRegistro = new DateTime(2026, 12, 17, 14, 30, 0),
                        TieneProyeccion = true,
                        Vri = 12,
                        Vrr = 4,
                        NivelResidual = "BAJO"
                    }
                },
                Pagina = 1,
                RegistrosPorPagina = 10,
                TotalEvaluaciones = 14,
                TotalRiesgos = 5,
                TotalBorrador = 9,
                TotalEnRevision = 3,
                TotalAprobadas = 2,
                ModoAplicado = "FAMILIA",
                FamiliaResueltaId = 22,
                FamiliaResueltaCodigo = "PRUEBA",
                FamiliaResueltaNombre = "Prueba",
                SinFamiliaPredeterminada = false,
                VersionResueltaId = 202,
                Opciones = new EvaluacionesConsolidadasOpcionesDto
                {
                    Familias = new List<FamiliaOpcionConsolidadaDto>
                    {
                        new() { FamiliaId = 22, Codigo = "PRUEBA", Nombre = "Prueba", Activa = true, TotalEvaluaciones = 14 }
                    }
                }
            });
        });

        MatricesRiesgosAppService app = CrearAppService(repoInstance);
        ServiceResult<EvaluacionesPaginadasDto> result = await app.ListarEvaluacionesPaginadasAsync(
            new ConsultaEvaluacionPaginadaDto
            {
                Modo = "FAMILIA",
                FamiliaId = 22,
                VersionId = 202,
                RegistradorId = 77,
                FechaRegistroDesde = "2026-12-01",
                FechaRegistroHasta = "2026-12-17",
                Estado = "BORRADOR",
                Buscar = "114",
                Pagina = 1,
                RegistrosPorPagina = 10,
                IncluirOpciones = true
            });

        Assert.True(p05Invocado);
        Assert.True(result.Success, result.Message);
        Assert.NotNull(result.Data);
        EvaluacionesPaginadasDto datos = result.Data!;
        Assert.Equal(14, datos.TotalRegistros);
        Assert.Equal(2, datos.TotalPaginas);
        Assert.Equal(9, datos.TotalBorrador);
        Assert.Equal(3, datos.TotalEnRevision);
        Assert.Equal(2, datos.TotalAprobadas);
        Assert.Equal("FAMILIA", datos.ModoAplicado);
        Assert.Equal(22L, datos.FamiliaResueltaId);
        Assert.Equal("Prueba", datos.FamiliaResueltaNombre);
        Assert.NotNull(datos.Opciones);
        Assert.Single(datos.Opciones!.Familias);

        EvaluacionRiesgoResumenDto item = Assert.Single(datos.Items);
        Assert.Equal(114L, item.EvaId);
        Assert.Equal(22L, item.FamiliaId);
        Assert.Equal("Prueba", item.FamiliaNombre);
        Assert.Equal("v2", item.VersionEtiqueta);
        Assert.True(item.VersionVigente);
        Assert.Equal(77L, item.RegistradorId);
        Assert.Equal("Analista UAT", item.RegistradorNombre);
        Assert.Equal(12, item.Vri);
        Assert.Equal(4, item.Vrr);
        Assert.Equal("BAJO", item.NivelResidual);
    }

    [Fact]
    public async Task ListarEvaluacionesPaginadas_PredeterminadaSinFamiliaConfigurada_FallaCerradoSinMezclar()
    {
        IMatricesRiesgosRepository repoInstance = InterfaceStub.Create<IMatricesRiesgosRepository>(out InterfaceStub repo);
        repo.On(nameof(IMatricesRiesgosRepository.ObtenerFamiliaPredeterminadaAsync), _ =>
            Task.FromResult<FamiliaPredeterminadaDto?>(new FamiliaPredeterminadaDto { Configurada = false }));
        repo.On(nameof(IMatricesRiesgosRepository.ListarEvaluacionesConsolidadasAsync), args =>
        {
            Assert.Equal(true, args[4]);
            return Task.FromResult(new EvaluacionesConsolidadasPaginadasDto
            {
                Items = new List<EvaluacionConsolidadaItemDto>(),
                Pagina = 1,
                RegistrosPorPagina = 10,
                TotalEvaluaciones = 0,
                ModoAplicado = "PREDETERMINADA",
                SinFamiliaPredeterminada = true,
                Opciones = new EvaluacionesConsolidadasOpcionesDto()
            });
        });

        MatricesRiesgosAppService app = CrearAppService(repoInstance);
        ServiceResult<EvaluacionesPaginadasDto> result = await app.ListarEvaluacionesPaginadasAsync(
            new ConsultaEvaluacionPaginadaDto
            {
                Modo = "PREDETERMINADA",
                IncluirOpciones = true
            });

        Assert.True(result.Success);
        Assert.True(result.Data!.SinFamiliaPredeterminada);
        Assert.Empty(result.Data.Items);
        Assert.Equal(0, result.Data.TotalRegistros);
    }

    [Fact]
    public async Task ListarEvaluacionesPaginadas_VersionDeOtraFamilia_RetornaBadRequest400()
    {
        IMatricesRiesgosRepository repoInstance = InterfaceStub.Create<IMatricesRiesgosRepository>(out InterfaceStub repo);
        repo.On(nameof(IMatricesRiesgosRepository.ObtenerFamiliaFormularioPorIdAsync), _ =>
            Task.FromResult<FamiliaFormularioDto?>(new FamiliaFormularioDto
            {
                FamId = 22,
                FamCodigo = "PRUEBA",
                FamNombre = "Prueba",
                FamActivo = true
            }));
        repo.On(nameof(IMatricesRiesgosRepository.ObtenerVersionFormularioAsync), _ =>
            Task.FromResult<VersionFormularioDto?>(new VersionFormularioDto
            {
                VerId = 99,
                VerFamiliaId = 1,
                VerCodigo = "MP01",
                VerVersion = 1,
                VerEstado = "PUBLISHED",
                VerVigente = true
            }));

        MatricesRiesgosAppService app = CrearAppService(repoInstance);
        ServiceResult<EvaluacionesPaginadasDto> result = await app.ListarEvaluacionesPaginadasAsync(
            new ConsultaEvaluacionPaginadaDto
            {
                Modo = "FAMILIA",
                FamiliaId = 22,
                VersionId = 99
            });

        Assert.False(result.Success);
        Assert.Equal(400, result.StatusCode);
    }

    [Fact]
    public async Task ListarEvaluacionesPaginadas_RangoFechasInvalido_RetornaBadRequest400()
    {
        IMatricesRiesgosRepository repoInstance = InterfaceStub.Create<IMatricesRiesgosRepository>(out _);
        MatricesRiesgosAppService app = CrearAppService(repoInstance);

        ServiceResult<EvaluacionesPaginadasDto> result = await app.ListarEvaluacionesPaginadasAsync(
            new ConsultaEvaluacionPaginadaDto
            {
                Modo = "TODAS_AUTORIZADAS",
                FechaRegistroDesde = "2026-12-20",
                FechaRegistroHasta = "2026-12-01"
            });

        Assert.False(result.Success);
        Assert.Equal(400, result.StatusCode);
    }

    [Fact]
    public async Task ListarEvaluacionesPaginadas_SinParametrosMultifamilia_PreservaRutaLegacyCompatible()
    {
        IMatricesRiesgosRepository repoInstance = InterfaceStub.Create<IMatricesRiesgosRepository>(out InterfaceStub repo);
        bool legacyInvocado = false;
        repo.On(nameof(IMatricesRiesgosRepository.ListarEvaluacionesPaginadasAsync), _ =>
        {
            legacyInvocado = true;
            return Task.FromResult(new EvaluacionesPaginadasDto
            {
                Items = new List<EvaluacionRiesgoResumenDto>(),
                Pagina = 1,
                RegistrosPorPagina = 10,
                TotalRegistros = 0
            });
        });

        MatricesRiesgosAppService app = CrearAppService(repoInstance);
        ServiceResult<EvaluacionesPaginadasDto> result = await app.ListarEvaluacionesPaginadasAsync(
            new ConsultaEvaluacionPaginadaDto { Pagina = 1, RegistrosPorPagina = 10, Buscar = "RIE-001" });

        Assert.True(legacyInvocado);
        Assert.True(result.Success);
    }

    private static MatricesRiesgosAppService CrearAppService(IMatricesRiesgosRepository repo)
    {
        IFormularioValidador validador = InterfaceStub.Create<IFormularioValidador>(out _);
        IMatricesRiesgoService calculador = InterfaceStub.Create<IMatricesRiesgoService>(out _);
        IAuditoriaRepository auditoria = InterfaceStub.Create<IAuditoriaRepository>(out InterfaceStub auditoriaStub);
        auditoriaStub.On("RegistrarAsync", _ => Task.CompletedTask);
        return MatricesRiesgosTestFactory.CreateAppService(repo, validador, calculador, auditoria);
    }
}
