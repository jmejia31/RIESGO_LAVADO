#pragma warning disable CA1416
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using RL.API.Infrastructure.Files;
using RL.API.Features.Auditoria.Persistence;
using RL.API.Features.MatricesRiesgos.Application;
using RL.API.Features.MatricesRiesgos.Contracts;
using RL.API.Features.MatricesRiesgos.Domain;
using RL.API.Features.MatricesRiesgos.Persistence;
using RL.API.Shared.Results;
using RL.API.Tests.Support;
using Xunit;

namespace RL.API.Tests.Features.MatricesRiesgos;

[Collection("Shared evidence filesystem")]
public sealed class MatricesRiesgosApplicationCoverageTests
{
    [Fact]
    public async Task ObtenerVersionVigente_SinRegistro_Retorna404()
    {
        MatricesRiesgosAppService service = CrearServicio(out InterfaceStub repo, out _, out _);
        repo.On(nameof(IMatricesRiesgosRepository.ObtenerVersionVigenteFormularioAsync), _ =>
            Task.FromResult<VersionFormularioDto?>(null));

        ServiceResult<VersionFormularioDto> result = await service.ObtenerVersionVigenteFormularioAsync("MATRIZ_RIESGOS_LAFT");

        Assert.False(result.Success);
        Assert.Equal(404, result.StatusCode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ObtenerVersionPorId_ConYSinRegistro_ConservaEstado(bool existe)
    {
        MatricesRiesgosAppService service = CrearServicio(out InterfaceStub repo, out _, out _);
        repo.On(nameof(IMatricesRiesgosRepository.ObtenerVersionFormularioAsync), _ =>
            Task.FromResult(existe
                ? new VersionFormularioDto { VerId = 7, VerCodigo = "FORM_7" }
                : null));

        ServiceResult<VersionFormularioDto> result = await service.ObtenerVersionFormularioAsync(7);

        Assert.Equal(existe, result.Success);
        Assert.Equal(existe ? 200 : 404, result.StatusCode);
    }

    [Fact]
    public async Task CrearBorrador_Vacio_Retorna400()
    {
        MatricesRiesgosAppService service = CrearServicio(out _, out _, out _);

        ServiceResult<long> result = await service.CrearBorradorFormularioAsync(1, "FORM", " ", 9);

        Assert.False(result.Success);
        Assert.Equal(400, result.StatusCode);
    }

    [Fact]
    public async Task CrearBorrador_Valido_RetornaId()
    {
        MatricesRiesgosAppService service = CrearServicio(out InterfaceStub repo, out _, out _);
        repo.On(nameof(IMatricesRiesgosRepository.CrearBorradorFormularioAsync), _ => Task.FromResult(71L));

        ServiceResult<long> result = await service.CrearBorradorFormularioAsync(1, "FORM", "{\"secciones\":[]}", 9);

        Assert.True(result.Success);
        Assert.Equal(71, result.Data);
    }

    [Fact]
    public async Task ClonarVersion_NoExiste_Retorna404()
    {
        MatricesRiesgosAppService service = CrearServicio(out InterfaceStub repo, out _, out _);
        repo.On(nameof(IMatricesRiesgosRepository.ClonarVersionFormularioAsync), _ =>
            throw new KeyNotFoundException("Versión no encontrada"));

        ServiceResult<long> result = await service.ClonarVersionFormularioAsync(90, 9);

        Assert.False(result.Success);
        Assert.Equal(404, result.StatusCode);
    }

    [Theory]
    [InlineData("", false, 400)]
    [InlineData("{invalido", false, 400)]
    [InlineData("{\"secciones\":[]}", false, 400)]
    [InlineData("{\"secciones\":[]}", true, 200)]
    public async Task ActualizarBorrador_ValidaContenidoYResultado(
        string contenido,
        bool actualizado,
        int statusEsperado)
    {
        MatricesRiesgosAppService service = CrearServicio(out InterfaceStub repo, out _, out _);
        repo.On(nameof(IMatricesRiesgosRepository.ActualizarBorradorFormularioAsync), _ => Task.FromResult(actualizado));

        ServiceResult result = await service.ActualizarBorradorFormularioAsync(3, contenido, 9);

        Assert.Equal(statusEsperado, result.StatusCode);
        Assert.Equal(statusEsperado == 200, result.Success);
    }

    [Fact]
    public async Task ActualizarBorrador_ConflictoDeCatalogoConcurrente_Retorna409()
    {
        MatricesRiesgosAppService service = CrearServicio(out InterfaceStub repo, out _, out _);
        repo.On(nameof(IMatricesRiesgosRepository.ActualizarBorradorFormularioAsync), _ =>
            throw new InvalidOperationException("El catálogo cambió durante otra operación."));

        ServiceResult result = await service.ActualizarBorradorFormularioAsync(3, "{\"secciones\":[]}", 9);

        Assert.False(result.Success);
        Assert.Equal(409, result.StatusCode);
    }

    [Fact]
    public async Task PublicarVersion_NoExiste_Retorna404()
    {
        MatricesRiesgosAppService service = CrearServicio(out InterfaceStub repo, out _, out _);
        repo.On(nameof(IMatricesRiesgosRepository.ObtenerVersionFormularioAsync), _ =>
            Task.FromResult<VersionFormularioDto?>(null));

        ServiceResult result = await service.PublicarVersionFormularioAsync(5, 9);

        Assert.Equal(404, result.StatusCode);
    }

    [Theory]
    [InlineData("ARCHIVED")]
    [InlineData("PUBLISHED")]
    [InlineData("RETIRED")]
    public async Task PublicarVersion_EstadoNoPermitido_Retorna400(string estado)
    {
        MatricesRiesgosAppService service = CrearServicio(out InterfaceStub repo, out _, out _);
        repo.On(nameof(IMatricesRiesgosRepository.ObtenerVersionFormularioAsync), _ =>
            Task.FromResult<VersionFormularioDto?>(new VersionFormularioDto
            {
                VerId = 5,
                VerEstado = estado,
                VerJson = "{}"
            }));

        ServiceResult result = await service.PublicarVersionFormularioAsync(5, 9);

        Assert.Equal(400, result.StatusCode);
    }

    [Theory]
    [InlineData("DRAFT", true, 200)]
    [InlineData("APPROVED", false, 400)]
    public async Task PublicarVersion_PropagaResultadoRepositorio(string estado, bool publicado, int statusEsperado)
    {
        MatricesRiesgosAppService service = CrearServicio(out InterfaceStub repo, out _, out _);
        repo.On(nameof(IMatricesRiesgosRepository.ObtenerVersionFormularioAsync), _ =>
            Task.FromResult<VersionFormularioDto?>(new VersionFormularioDto
            {
                VerId = 5,
                VerFamiliaId = 1,
                VerEstado = estado,
                VerJson = "{\"secciones\":[]}"
            }));
        repo.On(nameof(IMatricesRiesgosRepository.ObtenerFamiliaFormularioPorIdAsync), _ =>
            Task.FromResult<FamiliaFormularioDto?>(new FamiliaFormularioDto { FamId = 1, FamCodigo = "FAM_A", FamActivo = true }));
        repo.On(nameof(IMatricesRiesgosRepository.PublicarVersionFormularioAsync), _ => Task.FromResult(publicado));

        ServiceResult result = await service.PublicarVersionFormularioAsync(5, 9);

        Assert.Equal(statusEsperado, result.StatusCode);
    }

    [Theory]
    [InlineData(true, 200)]
    [InlineData(false, 400)]
    public async Task CambiarVigencia_PropagaResultado(bool actualizado, int statusEsperado)
    {
        MatricesRiesgosAppService service = CrearServicio(out InterfaceStub repo, out _, out _);
        repo.On(nameof(IMatricesRiesgosRepository.ObtenerVersionFormularioAsync), _ =>
            Task.FromResult<VersionFormularioDto?>(new VersionFormularioDto { VerId = 5, VerEstado = "PUBLISHED" }));
        repo.On(nameof(IMatricesRiesgosRepository.CambiarEstadoVigenciaFormularioAsync), _ => Task.FromResult(actualizado));

        ServiceResult result = await service.CambiarEstadoVigenciaFormularioAsync(5, true, 9);

        Assert.Equal(statusEsperado, result.StatusCode);
    }

    [Fact]
    public async Task ListarVersiones_RetornaColeccion()
    {
        MatricesRiesgosAppService service = CrearServicio(out InterfaceStub repo, out _, out _);
        repo.On(nameof(IMatricesRiesgosRepository.ListarHistorialVersionesFormularioAsync), _ =>
            Task.FromResult(new List<VersionFormularioDto>
            {
                new() { VerId = 1 },
                new() { VerId = 2 }
            }));

        ServiceResult<List<VersionFormularioDto>> result = await service.ListarHistorialVersionesFormularioAsync("FORM");

        Assert.True(result.Success);
        Assert.Equal(2, result.Data!.Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ObtenerEvaluacion_ConYSinRegistro(bool existe)
    {
        MatricesRiesgosAppService service = CrearServicio(out InterfaceStub repo, out _, out _);
        repo.On(nameof(IMatricesRiesgosRepository.ObtenerEvaluacionAsync), _ =>
            Task.FromResult(existe ? new EvaluacionRiesgoDto { EvaId = 8 } : null));

        ServiceResult<EvaluacionRiesgoDto> result = await service.ObtenerEvaluacionAsync(8);

        Assert.Equal(existe, result.Success);
        Assert.Equal(existe ? 200 : 404, result.StatusCode);
    }

    [Fact]
    public async Task ListarEvaluaciones_RetornaColeccion()
    {
        MatricesRiesgosAppService service = CrearServicio(out InterfaceStub repo, out _, out _);
        repo.On(nameof(IMatricesRiesgosRepository.ListarEvaluacionesPaginadasAsync), _ =>
            Task.FromResult(new EvaluacionesPaginadasDto
            {
                Items = new List<EvaluacionRiesgoResumenDto> { new() { EvaId = 1, RiesgoCodigo = "RIE-001" } },
                Pagina = 1,
                RegistrosPorPagina = 20,
                TotalRegistros = 1
            }));

        ServiceResult<EvaluacionesPaginadasDto> result = await service.ListarEvaluacionesPaginadasAsync(
            new ConsultaEvaluacionPaginadaDto { Pagina = 1, RegistrosPorPagina = 20 });

        Assert.True(result.Success);
        Assert.Single(result.Data!.Items);
        Assert.Equal(1, result.Data.TotalRegistros);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ObtenerMetodologiaPorVersion_RetornaResultadoEsperado(bool existe)
    {
        MatricesRiesgosAppService service = CrearServicio(out InterfaceStub repo, out _, out _);
        repo.On(nameof(IMatricesRiesgosRepository.ObtenerMetodologiaDinamicaPorVersionAsync), _ =>
            Task.FromResult(existe ? new MetodologiaFormularioDto { VersionFormularioId = 42, Codigo = "FORM_V1" } : null));

        ServiceResult<MetodologiaFormularioDto> result = await service.ObtenerMetodologiaDinamicaPorVersionAsync(42);

        Assert.Equal(existe, result.Success);
        Assert.Equal(existe ? 200 : 404, result.StatusCode);
    }

    [Fact]
    public async Task CrearEvaluacion_VersionInexistente_Retorna400()
    {
        MatricesRiesgosAppService service = CrearServicio(out InterfaceStub repo, out _, out _);
        repo.On(nameof(IMatricesRiesgosRepository.ObtenerVersionFormularioAsync), _ =>
            Task.FromResult<VersionFormularioDto?>(null));

        ServiceResult<long> result = await service.CrearEvaluacionAsync(new EvaluacionRiesgoDto { EvaVersionId = 4 }, 9, null);

        Assert.Equal(400, result.StatusCode);
    }

    [Fact]
    public async Task GuardarBorradorEvaluacion_Parcial_PersisteSinAceptarCalculosDelCliente()
    {
        MatricesRiesgosAppService service = CrearServicio(out InterfaceStub repo, out InterfaceStub validador, out _);
        PrepararVersionPublicada(repo);
        validador.On(nameof(IFormularioValidador.ValidarRespuestasAsync), _ =>
        {
            var resultado = new FormularioValidationResult();
            resultado.ObligatoriosPendientes.Add("frecuencia_inherente");
            return Task.FromResult(resultado);
        });

        EvaluacionRiesgoDto dto = EvaluacionBase();
        dto.EvaDataCalcJson = """{"vri":999}""";
        dto.EvaVri = 999;
        dto.EvaVrr = 999;
        repo.On(nameof(IMatricesRiesgosRepository.CrearEvaluacionAsync), args =>
        {
            var persisted = (EvaluacionRiesgoDto)args[0]!;
            Assert.Equal("{}", persisted.EvaDataCalcJson);
            Assert.Null(persisted.EvaVri);
            Assert.Null(persisted.EvaEtp);
            Assert.Null(persisted.EvaVrr);
            return Task.FromResult(71L);
        });

        ServiceResult<long> result = await service.GuardarBorradorEvaluacionAsync(dto, 9, null);

        Assert.True(result.Success);
        Assert.Equal(71L, result.Data);
    }

    [Fact]
    public async Task GuardarBorradorEvaluacion_EstructuraInvalida_NoPersiste()
    {
        MatricesRiesgosAppService service = CrearServicio(out InterfaceStub repo, out InterfaceStub validador, out _);
        PrepararVersionPublicada(repo);
        validador.On(nameof(IFormularioValidador.ValidarRespuestasAsync), _ =>
        {
            var resultado = new FormularioValidationResult();
            resultado.Errores.Add(new FormularioValidationError("frecuencia_inherente", "Debe ser numérico."));
            return Task.FromResult(resultado);
        });

        ServiceResult<long> result = await service.GuardarBorradorEvaluacionAsync(EvaluacionBase(), 9, null);

        Assert.False(result.Success);
        Assert.Equal(400, result.StatusCode);
        Assert.Empty(repo.CallsTo(nameof(IMatricesRiesgosRepository.CrearEvaluacionAsync)));
    }

    [Fact]
    public async Task ActualizarBorradorEvaluacion_VersionObsoleta_Retorna409SinPersistir()
    {
        MatricesRiesgosAppService service = CrearServicio(out InterfaceStub repo, out _, out _);
        EvaluacionRiesgoDto persisted = EvaluacionBase();
        persisted.EvaEstado = "BORRADOR";
        persisted.EvaVersionRow = 2;
        repo.On(nameof(IMatricesRiesgosRepository.ObtenerEvaluacionAsync), _ => Task.FromResult<EvaluacionRiesgoDto?>(persisted));

        EvaluacionRiesgoDto client = EvaluacionBase();
        client.EvaVersionRow = 1;
        ServiceResult result = await service.ActualizarBorradorEvaluacionAsync(client, 9, null);

        Assert.Equal(409, result.StatusCode);
        Assert.Contains("otra sesión", result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(1, client.EvaVersionRow);
        Assert.Empty(repo.CallsTo(nameof(IMatricesRiesgosRepository.ActualizarEvaluacionAsync)));
    }

    [Fact]
    public async Task ActualizarBorradorEvaluacion_VersionActual_EnvíaAlRepositorioLaVersionEsperada()
    {
        MatricesRiesgosAppService service = CrearServicio(out InterfaceStub repo, out InterfaceStub validador, out _);
        EvaluacionRiesgoDto persisted = EvaluacionBase();
        persisted.EvaEstado = "BORRADOR";
        persisted.EvaVersionRow = 2;
        persisted.EvaFechaEval = new DateTime(2026, 1, 1);
        repo.On(nameof(IMatricesRiesgosRepository.ObtenerEvaluacionAsync), _ => Task.FromResult<EvaluacionRiesgoDto?>(persisted));
        repo.On(nameof(IMatricesRiesgosRepository.ObtenerVersionFormularioAsync), _ => Task.FromResult<VersionFormularioDto?>(new()
        {
            VerId = 10, VerEstado = "PUBLISHED", VerVigente = true,
            VerJson = "{\"secciones\":[{\"campos\":[{\"clave\":\"frecuencia_inherente\"},{\"clave\":\"impacto_inherente\"},{\"clave\":\"frecuencia_residual\"},{\"clave\":\"impacto_residual\"}]}]}"
        }));
        validador.On(nameof(IFormularioValidador.ValidarRespuestasAsync), _ => Task.FromResult(new FormularioValidationResult
        {
            ObligatoriosPendientes = { "campo_pendiente" }
        }));
        repo.On(nameof(IMatricesRiesgosRepository.ActualizarEvaluacionAsync), arguments =>
        {
            Assert.Equal(2, ((EvaluacionRiesgoDto)arguments[0]!).EvaVersionRow);
            return Task.FromResult(true);
        });

        EvaluacionRiesgoDto client = EvaluacionBase();
        client.EvaVersionRow = 2;
        ServiceResult result = await service.ActualizarBorradorEvaluacionAsync(client, 9, null);

        Assert.True(result.Success);
        Assert.Equal(2, client.EvaVersionRow);
        Assert.Single(repo.CallsTo(nameof(IMatricesRiesgosRepository.ActualizarEvaluacionAsync)));
    }

    [Fact]
    public async Task ActualizarBorradorEvaluacion_PreservaClavesHistoricasYValidaSoloCamposDeVersion()
    {
        MatricesRiesgosAppService service = CrearServicio(out InterfaceStub repo, out InterfaceStub validador, out _);
        EvaluacionRiesgoDto persisted = EvaluacionBase();
        persisted.EvaEstado = "BORRADOR";
        persisted.EvaVersionRow = 2;
        persisted.EvaDataJson = "{\"frecuencia_inherente\":4,\"ordinal\":87,\"rieCodigo\":\"R-LEGACY\"}";
        repo.On(nameof(IMatricesRiesgosRepository.ObtenerEvaluacionAsync), _ => Task.FromResult<EvaluacionRiesgoDto?>(persisted));
        repo.On(nameof(IMatricesRiesgosRepository.ObtenerVersionFormularioAsync), _ => Task.FromResult<VersionFormularioDto?>(new()
        {
            VerId = 10, VerJson = "{\"secciones\":[{\"campos\":[{\"clave\":\"frecuencia_inherente\"}]}]}"
        }));
        validador.On(nameof(IFormularioValidador.ValidarRespuestasAsync), _ => Task.FromResult(new FormularioValidationResult
        {
            ObligatoriosPendientes = { "campo_pendiente" }
        }));
        repo.On(nameof(IMatricesRiesgosRepository.ActualizarEvaluacionAsync), arguments =>
        {
            var updated = (EvaluacionRiesgoDto)arguments[0]!;
            Assert.Contains("\"frecuencia_inherente\":5", updated.EvaDataJson, StringComparison.Ordinal);
            Assert.Contains("\"ordinal\":87", updated.EvaDataJson, StringComparison.Ordinal);
            Assert.Contains("R-LEGACY", updated.EvaDataJson, StringComparison.Ordinal);
            Assert.Contains("\"frecuencia_inherente\":5", validador.CallsTo(nameof(IFormularioValidador.ValidarRespuestasAsync))[0].Arguments[0] as string, StringComparison.Ordinal);
            return Task.FromResult(true);
        });

        EvaluacionRiesgoDto client = EvaluacionBase();
        client.EvaVersionRow = 2;
        client.EvaDataJson = "{\"frecuencia_inherente\":5}";
        ServiceResult result = await service.ActualizarBorradorEvaluacionAsync(client, 9, null);

        Assert.True(result.Success);
    }

    [Theory]
    [InlineData("{\"frecuencia_inherente\":5,\"hack_field\":\"x\"}")]
    [InlineData("{\"frecuencia_inherente\":5,\"ordinal\":88}")]
    public async Task ActualizarBorradorEvaluacion_RechazaInyeccionYMutacionDeClaveHistorica(string payload)
    {
        MatricesRiesgosAppService service = CrearServicio(out InterfaceStub repo, out _, out _);
        EvaluacionRiesgoDto persisted = EvaluacionBase();
        persisted.EvaEstado = "BORRADOR";
        persisted.EvaVersionRow = 2;
        persisted.EvaDataJson = "{\"frecuencia_inherente\":4,\"ordinal\":87}";
        repo.On(nameof(IMatricesRiesgosRepository.ObtenerEvaluacionAsync), _ => Task.FromResult<EvaluacionRiesgoDto?>(persisted));
        repo.On(nameof(IMatricesRiesgosRepository.ObtenerVersionFormularioAsync), _ => Task.FromResult<VersionFormularioDto?>(new()
        {
            VerId = 10, VerJson = "{\"secciones\":[{\"campos\":[{\"clave\":\"frecuencia_inherente\"}]}]}"
        }));
        EvaluacionRiesgoDto client = EvaluacionBase();
        client.EvaVersionRow = 2;
        client.EvaDataJson = payload;

        ServiceResult result = await service.ActualizarBorradorEvaluacionAsync(client, 9, null);

        Assert.Equal(400, result.StatusCode);
        Assert.Empty(repo.CallsTo(nameof(IMatricesRiesgosRepository.ActualizarEvaluacionAsync)));
    }

    [Fact]
    public async Task PrevisualizarCalculoEvaluacion_Valido_UsaRuntimeYNoPersiste()
    {
        MatricesRiesgosAppService service = CrearServicio(out InterfaceStub repo, out InterfaceStub validador, out InterfaceStub calculador);
        PrepararVersionPublicada(repo);
        PrepararValidacionCorrecta(validador);
        PrepararCalculoCorrecto(calculador);
        EvaluacionRiesgoDto dto = EvaluacionBase();
        dto.EvaId = 0;
        dto.EvaDataCalcJson = """{"vri":999}""";
        dto.EvaVri = 999;

        ServiceResult<CalculoPreviewEvaluacionDto> result = await service.PrevisualizarCalculoEvaluacionAsync(dto);

        Assert.True(result.Success);
        Assert.True(result.Data!.Listo);
        Assert.Equal(7, result.Data.EvaVri);
        Assert.Equal(4, result.Data.EvaVrr);
        Assert.NotEqual(dto.EvaDataCalcJson, result.Data.EvaDataCalcJson);
        Assert.Empty(repo.CallsTo(nameof(IMatricesRiesgosRepository.CrearEvaluacionAsync)));
        Assert.Empty(repo.CallsTo(nameof(IMatricesRiesgosRepository.ActualizarEvaluacionAsync)));
    }

    [Fact]
    public async Task PrevisualizarCalculoEvaluacion_ObligatoriosPendientes_NoCalculaNiPersiste()
    {
        MatricesRiesgosAppService service = CrearServicio(out InterfaceStub repo, out InterfaceStub validador, out InterfaceStub calculador);
        PrepararVersionPublicada(repo);
        validador.On(nameof(IFormularioValidador.ValidarRespuestasAsync), _ =>
        {
            var validation = new FormularioValidationResult();
            validation.ObligatoriosPendientes.Add("frecuencia_inherente");
            return Task.FromResult(validation);
        });
        EvaluacionRiesgoDto dto = EvaluacionBase();
        dto.EvaId = 0;

        ServiceResult<CalculoPreviewEvaluacionDto> result = await service.PrevisualizarCalculoEvaluacionAsync(dto);

        Assert.True(result.Success);
        Assert.False(result.Data!.Listo);
        Assert.Contains("frecuencia_inherente", result.Data.ObligatoriosPendientes);
        Assert.Empty(calculador.CallsTo(nameof(IMatricesRiesgoService.CalcularYValidarRiesgo)));
        Assert.Empty(repo.CallsTo(nameof(IMatricesRiesgosRepository.CrearEvaluacionAsync)));
    }

    [Fact]
    public async Task PrevisualizarCalculoEvaluacion_CalculaFormulaDisponibleAunqueOtroObligatorioEstePendiente()
    {
        MatricesRiesgosAppService service = CrearServicio(out InterfaceStub repo, out InterfaceStub validador, out _);
        repo.On(nameof(IMatricesRiesgosRepository.ObtenerVersionFormularioAsync), _ =>
            Task.FromResult<VersionFormularioDto?>(new VersionFormularioDto
            {
                VerId = 10,
                VerEstado = "PUBLISHED",
                VerVigente = true,
                VerJson = """
                    {"secciones":[{"clave":"s","campos":[
                      {"clave":"entrada","tipo":"numero"},
                      {"clave":"dato_pendiente","tipo":"texto","obligatorio":true},
                      {"clave":"resultado_v2","tipo":"formula","formula":"entrada * 3"}
                    ]}]}
                    """
            }));
        validador.On(nameof(IFormularioValidador.ValidarRespuestasAsync), _ =>
        {
            var validation = new FormularioValidationResult();
            validation.ObligatoriosPendientes.Add("dato_pendiente");
            return Task.FromResult(validation);
        });
        EvaluacionRiesgoDto dto = EvaluacionBase();
        dto.EvaId = 0;
        dto.EvaDataJson = "{\"entrada\":5}";

        ServiceResult<CalculoPreviewEvaluacionDto> result = await service.PrevisualizarCalculoEvaluacionAsync(dto);

        Assert.True(result.Success);
        Assert.False(result.Data!.Listo);
        Assert.Contains("dato_pendiente", result.Data.ObligatoriosPendientes);
        Assert.Contains("\"resultado_v2\":15", result.Data.EvaDataCalcJson);
        Assert.Empty(repo.CallsTo(nameof(IMatricesRiesgosRepository.CrearEvaluacionAsync)));
        Assert.Empty(repo.CallsTo(nameof(IMatricesRiesgosRepository.ActualizarEvaluacionAsync)));
    }

    [Fact]
    public async Task PrevisualizarCalculoEvaluacion_ProyectaEscalaresPorClaveDinamicaDeLaVersion()
    {
        MatricesRiesgosAppService service = CrearServicio(out InterfaceStub repo, out InterfaceStub validador, out _);
        repo.On(nameof(IMatricesRiesgosRepository.ObtenerVersionFormularioAsync), _ =>
            Task.FromResult<VersionFormularioDto?>(new VersionFormularioDto
            {
                VerId = 10,
                VerEstado = "PUBLISHED",
                VerVigente = true,
                VerJson = """
                    {"secciones":[{"clave":"s","campos":[
                      {"clave":"frecuencia_v2","tipo":"numero"},
                      {"clave":"impacto_v2","tipo":"numero"},
                      {"clave":"vri_resultado_v2","campoCanonicoId":12,"tipo":"formula","formula":"frecuencia_v2 * impacto_v2"},
                      {"clave":"etp_resultado_v2","campoCanonicoId":33,"tipo":"formula","formula":"0.25"},
                      {"clave":"vrr_resultado_v2","campoCanonicoId":37,"tipo":"formula","formula":"vri_resultado_v2 - 2"}
                    ]}]}
                    """
            }));
        PrepararValidacionCorrecta(validador);
        EvaluacionRiesgoDto dto = EvaluacionBase();
        dto.EvaId = 0;
        dto.EvaDataJson = "{\"frecuencia_v2\":3,\"impacto_v2\":5}";

        ServiceResult<CalculoPreviewEvaluacionDto> result = await service.PrevisualizarCalculoEvaluacionAsync(dto);

        Assert.True(result.Success);
        Assert.True(result.Data!.Listo);
        Assert.Equal(15, result.Data.EvaVri);
        Assert.Equal(0.25m, result.Data.EvaEtp);
        Assert.Equal(13, result.Data.EvaVrr);
        Assert.Contains("\"vri_resultado_v2\":15", result.Data.EvaDataCalcJson);
        Assert.Empty(repo.CallsTo(nameof(IMatricesRiesgosRepository.CrearEvaluacionAsync)));
    }

    [Fact]
    public async Task CrearEvaluacion_PersisteResultadosEnLasClavesDinamicasDeLaVersion()
    {
        MatricesRiesgosAppService service = CrearServicio(out InterfaceStub repo, out InterfaceStub validador, out _);
        repo.On(nameof(IMatricesRiesgosRepository.ObtenerVersionFormularioAsync), _ =>
            Task.FromResult<VersionFormularioDto?>(new VersionFormularioDto
            {
                VerId = 10,
                VerEstado = "PUBLISHED",
                VerVigente = true,
                VerJson = """
                    {"secciones":[{"clave":"s","campos":[
                      {"clave":"entrada_version_b","tipo":"numero"},
                      {"clave":"vri_version_b","campoCanonicoId":12,"tipo":"formula","formula":"entrada_version_b * 3"},
                      {"clave":"nivel_vri_version_b","campoCanonicoId":13,"tipo":"formula","formula":"IF(vri_version_b >= 15, \"Riesgo alto\", \"Riesgo bajo\")"},
                      {"clave":"etp_version_b","campoCanonicoId":33,"tipo":"formula","formula":"0.25"},
                      {"clave":"vrr_version_b","campoCanonicoId":37,"tipo":"formula","formula":"vri_version_b - 2"}
                    ]}]}
                    """
            }));
        PrepararValidacionCorrecta(validador);
        EvaluacionRiesgoDto? persistida = null;
        repo.On(nameof(IMatricesRiesgosRepository.CrearEvaluacionAsync), args =>
        {
            persistida = (EvaluacionRiesgoDto)args[0]!;
            return Task.FromResult(119L);
        });
        EvaluacionRiesgoDto dto = EvaluacionBase();
        dto.EvaId = 0;
        dto.EvaDataJson = "{\"entrada_version_b\":5}";

        ServiceResult<long> result = await service.CrearEvaluacionAsync(dto, 9, null);

        Assert.True(result.Success, result.Message);
        Assert.Equal(119L, result.Data);
        Assert.NotNull(persistida);
        Assert.Equal(15, persistida!.EvaVri);
        Assert.Equal(0.25m, persistida.EvaEtp);
        Assert.Equal(13, persistida.EvaVrr);
        Assert.Contains("\"vri_version_b\":15", persistida.EvaDataCalcJson);
        Assert.Contains("\"nivel_vri_version_b\":\"Riesgo alto\"", persistida.EvaDataCalcJson);
        Assert.Contains("\"etp_version_b\":0.25", persistida.EvaDataCalcJson);
        Assert.Contains("\"vrr_version_b\":13", persistida.EvaDataCalcJson);
    }

    [Fact]
    public async Task CrearEvaluacion_RespuestasInvalidas_Retorna400ConDetalle()
    {
        MatricesRiesgosAppService service = CrearServicio(out InterfaceStub repo, out InterfaceStub validador, out _);
        PrepararVersionPublicada(repo);
        validador.On(nameof(IFormularioValidador.ValidarRespuestasAsync), _ =>
        {
            var resultado = new FormularioValidationResult();
            resultado.Errores.Add(new FormularioValidationError("area_principal", "Campo obligatorio"));
            return Task.FromResult(resultado);
        });

        ServiceResult<long> result = await service.CrearEvaluacionAsync(EvaluacionBase(), 9, null);

        Assert.Equal(400, result.StatusCode);
        Assert.Contains("area_principal", result.Message);
    }

    [Fact]
    public async Task CrearEvaluacion_CalculoFalla_Retorna400()
    {
        MatricesRiesgosAppService service = CrearServicio(out InterfaceStub repo, out InterfaceStub validador, out InterfaceStub calculador);
        PrepararVersionPublicada(repo);
        PrepararValidacionCorrecta(validador);
        calculador.On(nameof(IMatricesRiesgoService.CalcularYValidarRiesgo), _ =>
            ServiceResult<CalculoRiesgoResultadoDto>.BadRequest("Cálculo inválido"));

        ServiceResult<long> result = await service.CrearEvaluacionAsync(EvaluacionBase(), 9, null);

        Assert.Equal(400, result.StatusCode);
        Assert.Equal("Cálculo inválido", result.Message);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CrearEvaluacion_ExcepcionesFuncionales_Retornan400(bool riesgoInexistente)
    {
        MatricesRiesgosAppService service = CrearServicio(out InterfaceStub repo, out InterfaceStub validador, out InterfaceStub calculador);
        PrepararVersionPublicada(repo);
        PrepararValidacionCorrecta(validador);
        PrepararCalculoCorrecto(calculador);
        repo.On(nameof(IMatricesRiesgosRepository.CrearEvaluacionAsync), _ =>
        {
            if (riesgoInexistente) throw new KeyNotFoundException("Riesgo inexistente");
            throw new InvalidOperationException("Regla inactiva");
        });

        ServiceResult<long> result = await service.CrearEvaluacionAsync(EvaluacionBase(), 9, null);

        Assert.Equal(400, result.StatusCode);
    }

    [Fact]
    public async Task ActualizarEvaluacion_RepositorioNoEncuentra_Retorna404()
    {
        MatricesRiesgosAppService service = CrearServicio(out InterfaceStub repo, out InterfaceStub validador, out InterfaceStub calculador);
        PrepararVersionPublicada(repo);
        PrepararValidacionCorrecta(validador);
        PrepararCalculoCorrecto(calculador);
        repo.On(nameof(IMatricesRiesgosRepository.ActualizarEvaluacionAsync), _ => Task.FromResult(false));

        ServiceResult result = await service.ActualizarEvaluacionAsync(EvaluacionBase(), 9, null);

        Assert.Equal(404, result.StatusCode);
    }

    [Fact]
    public async Task ActualizarEvaluacion_ErrorFuncional_Retorna400()
    {
        MatricesRiesgosAppService service = CrearServicio(out InterfaceStub repo, out InterfaceStub validador, out InterfaceStub calculador);
        PrepararVersionPublicada(repo);
        PrepararValidacionCorrecta(validador);
        PrepararCalculoCorrecto(calculador);
        repo.On(nameof(IMatricesRiesgosRepository.ActualizarEvaluacionAsync), _ =>
            throw new InvalidOperationException("Proyección inválida"));

        ServiceResult result = await service.ActualizarEvaluacionAsync(EvaluacionBase(), 9, null);

        Assert.Equal(400, result.StatusCode);
    }

    [Fact]
    public async Task Transicionar_EvaluacionNoExiste_Retorna404()
    {
        MatricesRiesgosAppService service = CrearServicio(out InterfaceStub repo, out _, out _);
        repo.On(nameof(IMatricesRiesgosRepository.ObtenerEvaluacionAsync), _ =>
            Task.FromResult<EvaluacionRiesgoDto?>(null));

        ServiceResult result = await service.TransicionarEstadoEvaluacionAsync(1, "EN_REVISION", null, 9, null);

        Assert.Equal(404, result.StatusCode);
    }

    [Theory]
    [InlineData("BORRADOR", "BORRADOR")]
    [InlineData("CERRADA", "CERRADA")]
    [InlineData("RECHAZADA", "NO_CANONICO")]
    public async Task Transicionar_RutaNoPermitida_Retorna400(string actual, string nuevo)
    {
        MatricesRiesgosAppService service = CrearServicio(out InterfaceStub repo, out _, out _);
        repo.On(nameof(IMatricesRiesgosRepository.ObtenerEvaluacionAsync), _ =>
            Task.FromResult<EvaluacionRiesgoDto?>(new EvaluacionRiesgoDto { EvaId = 1, EvaEstado = actual }));

        ServiceResult result = await service.TransicionarEstadoEvaluacionAsync(1, nuevo, null, 9, null);

        Assert.Equal(400, result.StatusCode);
    }

    [Fact]
    public async Task Transicionar_RepositorioRechaza_Retorna400()
    {
        MatricesRiesgosAppService service = CrearServicio(out InterfaceStub repo, out _, out _);
        repo.On(nameof(IMatricesRiesgosRepository.ObtenerEvaluacionAsync), _ =>
            Task.FromResult<EvaluacionRiesgoDto?>(new EvaluacionRiesgoDto { EvaId = 1, EvaEstado = "BORRADOR" }));
        repo.On(nameof(IMatricesRiesgosRepository.TransicionarEstadoEvaluacionAsync), _ => Task.FromResult(false));

        ServiceResult result = await service.TransicionarEstadoEvaluacionAsync(1, "EN_REVISION", null, 9, null);

        Assert.Equal(400, result.StatusCode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ObtenerEvidencia_ConYSinRegistro(bool existe)
    {
        MatricesRiesgosAppService service = CrearServicio(out InterfaceStub repo, out _, out _);
        repo.On(nameof(IMatricesRiesgosRepository.ObtenerEvidenciaFisicaAsync), _ =>
            Task.FromResult(existe ? new EvidenciaDto { EviId = 3 } : null));

        ServiceResult<EvidenciaDto> result = await service.ObtenerEvidenciaFisicaAsync(3);

        Assert.Equal(existe, result.Success);
        Assert.Equal(existe ? 200 : 404, result.StatusCode);
    }

    [Fact]
    public async Task CargarEvidencia_Valida_RegistraYRecupera()
    {
        MatricesRiesgosAppService service = CrearServicio(out InterfaceStub repo, out _, out _);
        repo.On(nameof(IMatricesRiesgosRepository.RegistrarEvidenciaFisicaAsync), _ => Task.FromResult(33L));
        repo.On(nameof(IMatricesRiesgosRepository.ObtenerEvidenciaFisicaAsync), _ =>
            Task.FromResult<EvidenciaDto?>(new EvidenciaDto { EviId = 33, EviNombreArchivo = "prueba.pdf" }));
        var contenido = new MemoryStream(Encoding.UTF8.GetBytes("%PDF-1.4\n%%EOF"));
        var archivo = new FormFile(contenido, 0, contenido.Length, "archivo", "prueba.pdf")
        {
            Headers = new HeaderDictionary { ["Content-Type"] = "application/pdf" }
        };

        ServiceResult<EvidenciaDto> result = await service.CargarArchivoEvidenciaFisicaAsync(archivo, 9);

        Assert.True(result.Success);
        Assert.Equal(33, result.Data!.EviId);
        LimpiarEvidenciasDePrueba();
    }

    [Fact]
    public async Task CargarEvidencia_RepositorioFalla_LimpiaYRetorna500()
    {
        MatricesRiesgosAppService service = CrearServicio(out InterfaceStub repo, out _, out _);
        repo.On(nameof(IMatricesRiesgosRepository.RegistrarEvidenciaFisicaAsync), _ =>
            throw new InvalidOperationException("Fallo de persistencia"));
        var contenido = new MemoryStream(Encoding.UTF8.GetBytes("%PDF-1.4\n%%EOF"));
        var archivo = new FormFile(contenido, 0, contenido.Length, "archivo", "fallo.pdf")
        {
            Headers = new HeaderDictionary { ["Content-Type"] = "application/pdf" }
        };

        ServiceResult<EvidenciaDto> result = await service.CargarArchivoEvidenciaFisicaAsync(archivo, 9);

        Assert.False(result.Success);
        Assert.Equal(500, result.StatusCode);
        LimpiarEvidenciasDePrueba();
    }

    [Fact]
    public async Task CargarEvidencia_ExtensionNoPermitida_RetornaBadRequestSinPersistir()
    {
        MatricesRiesgosAppService service = CrearServicio(out InterfaceStub repo, out _, out _);
        var contenido = new MemoryStream(Encoding.UTF8.GetBytes("malicioso"));
        var archivo = new FormFile(contenido, 0, contenido.Length, "archivo", "malware.exe");

        ServiceResult<EvidenciaDto> result = await service.CargarArchivoEvidenciaFisicaAsync(archivo, 9);

        Assert.False(result.Success);
        Assert.Equal(400, result.StatusCode);
        Assert.Empty(repo.CallsTo(nameof(IMatricesRiesgosRepository.RegistrarEvidenciaFisicaAsync)));
    }

    [Fact]
    public async Task EliminarEvidencia_Inexistente_EsIdempotente()
    {
        MatricesRiesgosAppService service = CrearServicio(out InterfaceStub repo, out _, out _);
        repo.On(nameof(IMatricesRiesgosRepository.ObtenerEvidenciaFisicaAsync), _ =>
            Task.FromResult<EvidenciaDto?>(null));

        ServiceResult result = await service.EliminarEvidenciaAsync(4, 9, null);

        Assert.True(result.Success);
    }

    [Theory]
    [InlineData(ResultadoEliminacionEvidencia.TieneVinculos, 400)]
    [InlineData(ResultadoEliminacionEvidencia.FalloDisco, 400)]
    [InlineData(ResultadoEliminacionEvidencia.FalloCommit, 500)]
    [InlineData(ResultadoEliminacionEvidencia.NoExiste, 200)]
    public async Task EliminarEvidencia_PropagaResultado(
        ResultadoEliminacionEvidencia resultadoRepositorio,
        int statusEsperado)
    {
        MatricesRiesgosAppService service = CrearServicio(out InterfaceStub repo, out _, out _);
        repo.On(nameof(IMatricesRiesgosRepository.ObtenerEvidenciaFisicaAsync), _ =>
            Task.FromResult<EvidenciaDto?>(new EvidenciaDto
            {
                EviId = 4,
                EviNombreArchivo = "evidencia.pdf",
                EviRuta = string.Empty
            }));
        repo.On(nameof(IMatricesRiesgosRepository.EliminarEvidenciaSeguraAsync), _ =>
            Task.FromResult(resultadoRepositorio));

        ServiceResult result = await service.EliminarEvidenciaAsync(4, 9, null);

        Assert.Equal(statusEsperado, result.StatusCode);
    }

    [Fact]
    public async Task EliminarEvidencia_Exito_RegistraAuditoria()
    {
        MatricesRiesgosAppService service = CrearServicio(out InterfaceStub repo, out _, out _);
        repo.On(nameof(IMatricesRiesgosRepository.ObtenerEvidenciaFisicaAsync), _ =>
            Task.FromResult<EvidenciaDto?>(new EvidenciaDto
            {
                EviId = 4,
                EviNombreArchivo = "evidencia.pdf",
                EviRuta = string.Empty
            }));
        repo.On(nameof(IMatricesRiesgosRepository.EliminarEvidenciaSeguraAsync), _ =>
            Task.FromResult(ResultadoEliminacionEvidencia.Exito));

        ServiceResult result = await service.EliminarEvidenciaAsync(4, 9, "127.0.0.1");

        Assert.True(result.Success);
    }

    [Fact]
    public async Task EliminarEvidencia_FalloCommitOracle_ReconciliacionDurableRestauraArchivo()
    {
        MatricesRiesgosAppService service = CrearServicio(out InterfaceStub repo, out _, out _);
        string directory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "App_Data", "Evidencias");
        Directory.CreateDirectory(directory);
        string fileName = $"block12-{Guid.NewGuid():N}.pdf";
        string relativePath = Path.Combine("App_Data", "Evidencias", fileName);
        string fullPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, relativePath);
        await File.WriteAllTextAsync(fullPath, "controlled evidence fixture");

        repo.On(nameof(IMatricesRiesgosRepository.ObtenerEvidenciaFisicaAsync), _ =>
            Task.FromResult<EvidenciaDto?>(new EvidenciaDto { EviId = 412, EviNombreArchivo = fileName, EviRuta = relativePath }));
        repo.On(nameof(IMatricesRiesgosRepository.EliminarEvidenciaSeguraAsync), arguments => CommitAfterQuarantineAsync(arguments));

        async Task<ResultadoEliminacionEvidencia> CommitAfterQuarantineAsync(object?[] arguments)
        {
            var quarantine = (Func<Task<bool>>)arguments[1]!;
            bool staged = await quarantine();
            return staged ? ResultadoEliminacionEvidencia.FalloCommit : ResultadoEliminacionEvidencia.FalloDisco;
        }

        try
        {
            ServiceResult result = await service.EliminarEvidenciaAsync(412, 9, null);

            Assert.Equal(500, result.StatusCode);
            Assert.False(File.Exists(fullPath));
            Assert.NotEmpty(Directory.GetFiles(directory, fileName + ".pending-delete-*"));

            var journal = new DurableFileOperationJournal(directory);
            int recovered = await journal.RecoverPendingAsync(
                (_, _) => Task.FromResult(true),
                Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance);

            Assert.Equal(1, recovered);
            Assert.True(File.Exists(fullPath));
            Assert.Equal("controlled evidence fixture", await File.ReadAllTextAsync(fullPath));
            Assert.Empty(Directory.GetFiles(directory, fileName + ".pending-delete-*"));
        }
        finally
        {
            if (File.Exists(fullPath)) File.Delete(fullPath);
            foreach (string quarantined in Directory.GetFiles(directory, fileName + ".pending-delete-*")) File.Delete(quarantined);
        }
    }

    [Fact]
    public async Task MetodologiaInexistente_Retorna404()
    {
        MatricesRiesgosAppService service = CrearServicio(out InterfaceStub repo, out _, out _);
        repo.On(nameof(IMatricesRiesgosRepository.ObtenerFamiliaPredeterminadaAsync), _ =>
            Task.FromResult<FamiliaPredeterminadaDto?>(null));

        ServiceResult<MetodologiaFormularioDto> result = await service.ObtenerMetodologiaDinamicaVigenteAsync();

        Assert.Equal(404, result.StatusCode);
    }

    private static EvaluacionRiesgoDto EvaluacionBase() => new()
    {
        EvaId = 1,
        EvaRiesgoId = 5,
        EvaVersionId = 10,
        EvaDataJson = "{\"frecuencia_inherente\":4,\"impacto_inherente\":4,\"frecuencia_residual\":2,\"impacto_residual\":3}",
        EvaVersionRow = 1
    };

    private static void PrepararVersionPublicada(InterfaceStub repo)
    {
        repo.On(nameof(IMatricesRiesgosRepository.ObtenerEvaluacionAsync), _ =>
            Task.FromResult<EvaluacionRiesgoDto?>(new EvaluacionRiesgoDto
            {
                EvaId = 5,
                EvaRiesgoId = 1,
                EvaVersionId = 10,
                EvaEstado = "BORRADOR"
            }));
        repo.On(nameof(IMatricesRiesgosRepository.ObtenerVersionFormularioAsync), _ =>
            Task.FromResult<VersionFormularioDto?>(new VersionFormularioDto
            {
                VerId = 10,
                VerEstado = "PUBLISHED",
                VerVigente = true,
                VerJson = "{\"secciones\":[{\"campos\":[{\"clave\":\"frecuencia_inherente\"},{\"clave\":\"impacto_inherente\"},{\"clave\":\"frecuencia_residual\"},{\"clave\":\"impacto_residual\"}]}]}"
            }));
    }

    private static void PrepararValidacionCorrecta(InterfaceStub validador)
    {
        validador.On(nameof(IFormularioValidador.ValidarRespuestasAsync), _ =>
            Task.FromResult(new FormularioValidationResult()));
    }

    [Fact]
    public async Task GuardarBorradorConObligatoriosPendientes_PersisteCalculosDisponiblesYObtenerRecuperaFaltantes()
    {
        const string definicionInline = """
        {
          "codigoFormulario": "FORM_BORRADOR_CALC",
          "nombreFormulario": "Formulario Dinámico Borrador",
          "secciones": [{
            "clave": "s1",
            "titulo": "Sección 1",
            "orden": 1,
            "campos": [
              {"clave":"obligatorio_pendiente","etiqueta":"Obligatorio Pendiente","tipo":"texto","obligatorio":true,"orden":1},
              {"clave":"entrada_x","etiqueta":"Entrada X","tipo":"numero","obligatorio":false,"orden":2},
              {"clave":"entrada_y","etiqueta":"Entrada Y","tipo":"numero","obligatorio":false,"orden":3},
              {"clave":"total_xy","etiqueta":"Total XY","tipo":"formula","formula":"entrada_x + entrada_y","orden":4}
            ]
          }],
          "catalogos": []
        }
        """;

        MatricesRiesgosAppService service = CrearServicio(out InterfaceStub repoStub, out InterfaceStub validadorStub, out _);
        validadorStub.On(nameof(IFormularioValidador.ValidarRespuestasAsync), _ =>
        {
            var result = new FormularioValidationResult();
            result.ObligatoriosPendientes.Add("obligatorio_pendiente");
            return Task.FromResult(result);
        });
        repoStub.On(nameof(IMatricesRiesgosRepository.ObtenerVersionFormularioAsync), _ => Task.FromResult<VersionFormularioDto?>(new VersionFormularioDto
        {
            VerId = 77,
            VerFamiliaId = 1,
            VerCodigo = "FORM_BORRADOR_CALC",
            VerVersion = 1,
            VerEstado = "PUBLISHED",
            VerVigente = true,
            VerJson = definicionInline
        }));

        EvaluacionRiesgoDto? persistedDraft = null;
        repoStub.On(nameof(IMatricesRiesgosRepository.CrearEvaluacionAsync), args =>
        {
            persistedDraft = (EvaluacionRiesgoDto)args[0]!;
            return Task.FromResult(901L);
        });

        var draft = new EvaluacionRiesgoDto
        {
            EvaRiesgoId = 10,
            EvaVersionId = 77,
            EvaEstado = "BORRADOR",
            EvaDataJson = """{"entrada_x":3,"entrada_y":5}"""
        };

        ServiceResult<long> saveResult = await service.GuardarBorradorEvaluacionAsync(draft, 1, "127.0.0.1");
        Assert.True(saveResult.Success, saveResult.Message);
        Assert.NotNull(persistedDraft);
        Assert.Contains("\"total_xy\":8", persistedDraft!.EvaDataCalcJson, StringComparison.Ordinal);

        // Existing evaluation in DB with empty EvaDataCalcJson must recover calculation on read
        repoStub.On(nameof(IMatricesRiesgosRepository.ObtenerEvaluacionAsync), _ => Task.FromResult<EvaluacionRiesgoDto?>(new EvaluacionRiesgoDto
        {
            EvaId = 901,
            EvaRiesgoId = 10,
            EvaVersionId = 77,
            EvaEstado = "BORRADOR",
            EvaDataJson = """{"entrada_x":3,"entrada_y":5}""",
            EvaDataCalcJson = "{}"
        }));

        ServiceResult<EvaluacionRiesgoDto> readResult = await service.ObtenerEvaluacionAsync(901);
        Assert.True(readResult.Success, readResult.Message);
        Assert.Contains("\"total_xy\":8", readResult.Data!.EvaDataCalcJson, StringComparison.Ordinal);
    }

    private static void PrepararCalculoCorrecto(InterfaceStub calculador)
    {
        calculador.On(nameof(IMatricesRiesgoService.CalcularYValidarRiesgo), _ =>
            ServiceResult<CalculoRiesgoResultadoDto>.Ok(new CalculoRiesgoResultadoDto
            {
                Vri = 7,
                Etp = 25m,
                Vrr = 4
            }));
    }

    private static MatricesRiesgosAppService CrearServicio(
        out InterfaceStub repoStub,
        out InterfaceStub validadorStub,
        out InterfaceStub calculadorStub)
    {
        IMatricesRiesgosRepository repo = InterfaceStub.Create<IMatricesRiesgosRepository>(out repoStub);
        IFormularioValidador validador = InterfaceStub.Create<IFormularioValidador>(out validadorStub);
        IMatricesRiesgoService calculador = InterfaceStub.Create<IMatricesRiesgoService>(out calculadorStub);
        IAuditoriaRepository auditoria = InterfaceStub.Create<IAuditoriaRepository>(out InterfaceStub auditoriaStub);
        auditoriaStub.On("RegistrarAsync", _ => Task.CompletedTask);
        return MatricesRiesgosTestFactory.CreateAppService(repo, validador, calculador, auditoria);
    }

    private static void LimpiarEvidenciasDePrueba()
    {
        string ruta = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "App_Data", "Evidencias");
        if (Directory.Exists(ruta))
        {
            try { Directory.Delete(ruta, recursive: true); } catch { }
        }
    }
}
