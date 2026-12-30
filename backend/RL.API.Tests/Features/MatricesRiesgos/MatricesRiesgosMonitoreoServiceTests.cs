using RL.API.Features.MatricesRiesgos.Application;
using RL.API.Features.MatricesRiesgos.Contracts;
using RL.API.Features.MatricesRiesgos.Persistence;
using Xunit;

namespace RL.API.Tests.Features.MatricesRiesgos;

public sealed class MatricesRiesgosMonitoreoServiceTests
{
    [Fact]
    public async Task CrearAlertaAsync_AdmiteIndicadorUnicodeDe2000CaracteresConTildesEneYSaltosDeLinea()
    {
        var repo = new FakeMonitoreoRepository();
        var service = new MatricesRiesgosMonitoreoService(repo);
        string prefijo = "Señal institucional de prevención LA/FT: acción, verificación, diseño y actualización.\n";
        string indicadorExtenso = prefijo + new string('á', 2000 - prefijo.Length);
        Assert.Equal(2000, indicadorExtenso.Length);

        var result = await service.CrearAlertaAsync(new SenalAlertaGuardarDto
        {
            AleEvaluacionId = 116,
            AleCodigo = "RO001-SA-001",
            AleIndicador = indicadorExtenso,
            AleEstado = "ACTIVO"
        }, 4, "127.0.0.1");

        Assert.True(result.Success);
        Assert.Equal(201, result.Data);
        Assert.Equal(indicadorExtenso, repo.UltimoIndicadorPersistido);
    }

    [Fact]
    public async Task CrearAlertaAsync_RechazaIndicadorMayorA2000CaracteresConBadRequestClaro()
    {
        var repo = new FakeMonitoreoRepository();
        var service = new MatricesRiesgosMonitoreoService(repo);

        var result = await service.CrearAlertaAsync(new SenalAlertaGuardarDto
        {
            AleEvaluacionId = 116,
            AleCodigo = "RO001-SA-002",
            AleIndicador = new string('x', 2001),
            AleEstado = "ACTIVO"
        }, 4, "127.0.0.1");

        Assert.False(result.Success);
        Assert.Equal(400, result.StatusCode);
        Assert.Contains("2000", result.Message);
        Assert.Equal(0, repo.CrearAlertaCalls);
    }

    [Fact]
    public async Task CrearAlertaAsync_Devuelve400CuandoCodigoEstaDuplicado()
    {
        var repo = new FakeMonitoreoRepository
        {
            ExcepcionCrearAlerta = new InvalidOperationException("Ya existe la señal 'RO001-SA-001' para la evaluación.")
        };
        var service = new MatricesRiesgosMonitoreoService(repo);

        var result = await service.CrearAlertaAsync(new SenalAlertaGuardarDto
        {
            AleEvaluacionId = 116,
            AleCodigo = "RO001-SA-001",
            AleIndicador = "Indicador válido",
            AleEstado = "ACTIVO"
        }, 4, "127.0.0.1");

        Assert.False(result.Success);
        Assert.Equal(400, result.StatusCode);
        Assert.Contains("RO001-SA-001", result.Message);
    }

    [Fact]
    public async Task ListarAutomonitoreoAsync_ResuelveRegistrosHistoricosPendienteYRequiereActualizacionSinHttp500()
    {
        var repo = new FakeMonitoreoRepository
        {
            Automonitoreos =
            [
                new()
                {
                    MonId = 8, MonEvaluacionId = 116,
                    MonEstadoRiesgo = "MITIGADO", MonEstadoContr = "NO_SE_MANTIENE",
                    MonResultado = "Seguimiento reciente", MonUsrId = 4, MonFecha = DateTime.UtcNow
                },
                new()
                {
                    MonId = 6, MonEvaluacionId = 116,
                    MonEstadoRiesgo = "NUEVO", MonEstadoContr = "REQUIERE_ACTUALIZACION",
                    MonResultado = "Registro inicial de automonitoreo", MonUsrId = 4, MonFecha = DateTime.UtcNow.AddMinutes(-10)
                },
                new()
                {
                    MonId = 5, MonEvaluacionId = 116,
                    MonEstadoRiesgo = "PENDIENTE", MonEstadoContr = "PENDIENTE",
                    MonResultado = "Observación registrada", MonUsrId = 4, MonFecha = DateTime.UtcNow.AddMinutes(-20)
                }
            ]
        };
        var service = new MatricesRiesgosMonitoreoService(repo);

        var result = await service.ListarAutomonitoreoAsync(116);

        Assert.True(result.Success);
        Assert.NotNull(result.Data);
        Assert.Equal(3, result.Data!.Count);
        Assert.Equal("Mitigado", result.Data[0].MonEstadoRiesgo);
        Assert.Equal("No se mantiene", result.Data[0].MonEstadoContr);
        Assert.Equal("Nuevo", result.Data[1].MonEstadoRiesgo);
        Assert.Equal("Requiere actualización", result.Data[1].MonEstadoContr);
        Assert.Equal("Pendiente", result.Data[2].MonEstadoRiesgo);
        Assert.Equal("Pendiente", result.Data[2].MonEstadoContr);
    }

    [Fact]
    public async Task RegistrarAutomonitoreoAsync_AceptaEstadosCanonicosYRechazaPendienteOInvalidosEnEscritura()
    {
        var repo = new FakeMonitoreoRepository();
        var service = new MatricesRiesgosMonitoreoService(repo);

        var ok = await service.RegistrarAutomonitoreoAsync(new AutomonitoreoGuardarDto
        {
            MonEvaluacionId = 116,
            MonEstadoRiesgo = "NUEVO",
            MonEstadoContr = "REQUIERE_ACTUALIZACIÓN",
            MonResultado = "Verificación periódica de controles institucionales."
        }, 4, "127.0.0.1");
        Assert.True(ok.Success);
        Assert.Equal(9, ok.Data);

        var pendiente = await service.RegistrarAutomonitoreoAsync(new AutomonitoreoGuardarDto
        {
            MonEvaluacionId = 116,
            MonEstadoRiesgo = "PENDIENTE",
            MonEstadoContr = "SE_MANTIENE",
            MonResultado = "No permitido en alta manual."
        }, 4, "127.0.0.1");
        Assert.False(pendiente.Success);
        Assert.Equal(400, pendiente.StatusCode);

        var sinResultado = await service.RegistrarAutomonitoreoAsync(new AutomonitoreoGuardarDto
        {
            MonEvaluacionId = 116,
            MonEstadoRiesgo = "MITIGADO",
            MonEstadoContr = "SE_MANTIENE",
            MonResultado = "   "
        }, 4, "127.0.0.1");
        Assert.False(sinResultado.Success);
        Assert.Equal(400, sinResultado.StatusCode);
    }

    [Fact]
    public async Task RegistrarYActualizarAutomonitoreo_CumpleLimites1999_2000_2001YEdicionAuditada()
    {
        var repo = new FakeMonitoreoRepository();
        var service = new MatricesRiesgosMonitoreoService(repo);
        string prefijo = "Seguimiento institucional LA/FT con tildes y eñes (acción, verificación, diseño).\n";
        string texto1999 = prefijo + new string('ó', 1999 - prefijo.Length);
        string texto2000 = prefijo + new string('ó', 2000 - prefijo.Length);
        string texto2001 = prefijo + new string('ó', 2001 - prefijo.Length);

        Assert.True((await service.RegistrarAutomonitoreoAsync(new AutomonitoreoGuardarDto
        {
            MonEvaluacionId = 116,
            MonEstadoRiesgo = "NUEVO",
            MonEstadoContr = "SE_MANTIENE",
            MonResultado = texto1999
        }, 4, "127.0.0.1")).Success);

        Assert.True((await service.RegistrarAutomonitoreoAsync(new AutomonitoreoGuardarDto
        {
            MonEvaluacionId = 116,
            MonEstadoRiesgo = "MITIGADO",
            MonEstadoContr = "REQUIERE_ACTUALIZACIÓN",
            MonResultado = texto2000
        }, 4, "127.0.0.1")).Success);
        Assert.Equal(texto2000, repo.UltimoResultadoPersistido);

        var exceso = await service.RegistrarAutomonitoreoAsync(new AutomonitoreoGuardarDto
        {
            MonEvaluacionId = 116,
            MonEstadoRiesgo = "VIGENTE",
            MonEstadoContr = "SE_MANTIENE",
            MonResultado = texto2001
        }, 4, "127.0.0.1");
        Assert.False(exceso.Success);
        Assert.Equal(400, exceso.StatusCode);
        Assert.Contains("2000", exceso.Message);

        var editOk = await service.ActualizarAutomonitoreoAsync(6, new AutomonitoreoGuardarDto
        {
            MonEvaluacionId = 116,
            MonEstadoRiesgo = "VIGENTE",
            MonEstadoContr = "SE_MANTIENE",
            MonResultado = texto2000
        }, 4, "127.0.0.1");
        Assert.True(editOk.Success);
        Assert.Equal(6, repo.UltimoMonIdActualizado);

        repo.ActualizarAutomonitoreoResultado = false;
        var notFound = await service.ActualizarAutomonitoreoAsync(999, new AutomonitoreoGuardarDto
        {
            MonEvaluacionId = 116,
            MonEstadoRiesgo = "VIGENTE",
            MonEstadoContr = "SE_MANTIENE",
            MonResultado = "Texto válido"
        }, 4, "127.0.0.1");
        Assert.False(notFound.Success);
        Assert.Equal(404, notFound.StatusCode);
    }

    [Fact]
    public async Task CambiarEstadoAutomonitoreoAsync_ActivaInactivaValidaPertenenciaYNotFound()
    {
        var repo = new FakeMonitoreoRepository();
        var service = new MatricesRiesgosMonitoreoService(repo);

        var inactivar = await service.CambiarEstadoAutomonitoreoAsync(
            6, new AutomonitoreoEstadoDto { EvaluacionId = 116, Activo = false }, 4, "127.0.0.1");
        Assert.True(inactivar.Success);
        Assert.Equal(6, repo.UltimoMonIdEstado);
        Assert.False(repo.UltimoMonActivo);

        var activar = await service.CambiarEstadoAutomonitoreoAsync(
            6, new AutomonitoreoEstadoDto { EvaluacionId = 116, Activo = true }, 4, "127.0.0.1");
        Assert.True(activar.Success);
        Assert.True(repo.UltimoMonActivo);

        var invalido = await service.CambiarEstadoAutomonitoreoAsync(
            0, new AutomonitoreoEstadoDto { EvaluacionId = 116, Activo = false }, 4, "127.0.0.1");
        Assert.False(invalido.Success);
        Assert.Equal(400, invalido.StatusCode);

        repo.ExcepcionEstadoAutomonitoreo = new InvalidOperationException("El registro de automonitoreo no pertenece a la evaluación indicada.");
        var otraEval = await service.CambiarEstadoAutomonitoreoAsync(
            6, new AutomonitoreoEstadoDto { EvaluacionId = 999, Activo = false }, 4, "127.0.0.1");
        Assert.False(otraEval.Success);
        Assert.Equal(400, otraEval.StatusCode);

        repo.ExcepcionEstadoAutomonitoreo = null;
        repo.CambiarEstadoAutomonitoreoResultado = false;
        var notFound = await service.CambiarEstadoAutomonitoreoAsync(
            999, new AutomonitoreoEstadoDto { EvaluacionId = 116, Activo = false }, 4, "127.0.0.1");
        Assert.False(notFound.Success);
        Assert.Equal(404, notFound.StatusCode);
    }

    [Fact]
    public async Task ActualizarAlertaAsync_Valida2000CaracteresYNotFound()
    {
        var repo = new FakeMonitoreoRepository();
        var service = new MatricesRiesgosMonitoreoService(repo);
        string texto2000 = "Señal actualizada con ñ y acentos: " + new string('é', 2000 - 35);

        var ok = await service.ActualizarAlertaAsync(12, new SenalAlertaGuardarDto
        {
            AleEvaluacionId = 116,
            AleCodigo = "RO001-SA-001",
            AleIndicador = texto2000,
            AleEstado = "ACTIVO"
        }, 4, "127.0.0.1");
        Assert.True(ok.Success);
        Assert.Equal(12, repo.UltimaAlertaIdActualizada);
        Assert.Equal(texto2000, repo.UltimoIndicadorPersistido);

        repo.ActualizarAlertaResultado = false;
        var notFound = await service.ActualizarAlertaAsync(999, new SenalAlertaGuardarDto
        {
            AleEvaluacionId = 116,
            AleCodigo = "RO001-SA-001",
            AleIndicador = "Indicador válido",
            AleEstado = "INACTIVO"
        }, 4, "127.0.0.1");
        Assert.False(notFound.Success);
        Assert.Equal(404, notFound.StatusCode);
    }

    private sealed class FakeMonitoreoRepository : IMatricesRiesgosMonitoreoRepository
    {
        public int CrearAlertaCalls { get; private set; }
        public string? UltimoIndicadorPersistido { get; private set; }
        public string? UltimoResultadoPersistido { get; private set; }
        public long? UltimaAlertaIdActualizada { get; private set; }
        public long? UltimoMonIdActualizado { get; private set; }
        public long? UltimoMonIdEstado { get; private set; }
        public bool? UltimoMonActivo { get; private set; }
        public bool ActualizarAlertaResultado { get; set; } = true;
        public bool ActualizarAutomonitoreoResultado { get; set; } = true;
        public bool CambiarEstadoAutomonitoreoResultado { get; set; } = true;
        public Exception? ExcepcionCrearAlerta { get; init; }
        public Exception? ExcepcionEstadoAutomonitoreo { get; set; }
        public List<AutomonitoreoDto> Automonitoreos { get; init; } = [];

        public Task<IReadOnlyList<SenalAlertaDto>> ListarAlertasAsync(long evaluacionId) =>
            Task.FromResult<IReadOnlyList<SenalAlertaDto>>([]);

        public Task<long> CrearAlertaAsync(SenalAlertaGuardarDto dto, long usuarioId, string? ip)
        {
            CrearAlertaCalls++;
            if (ExcepcionCrearAlerta is not null) throw ExcepcionCrearAlerta;
            UltimoIndicadorPersistido = dto.AleIndicador;
            return Task.FromResult(201L);
        }

        public Task<bool> ActualizarAlertaAsync(long alertaId, SenalAlertaGuardarDto dto, long usuarioId, string? ip)
        {
            UltimaAlertaIdActualizada = alertaId;
            UltimoIndicadorPersistido = dto.AleIndicador;
            return Task.FromResult(ActualizarAlertaResultado);
        }

        public Task<bool> CambiarEstadoAlertaAsync(long alertaId, string estado, long usuarioId, string? ip) =>
            Task.FromResult(true);

        public Task<IReadOnlyList<AutomonitoreoDto>> ListarAutomonitoreoAsync(long evaluacionId) =>
            Task.FromResult<IReadOnlyList<AutomonitoreoDto>>(Automonitoreos);

        public Task<MatrizBloque6Dto> ObtenerBloque6Async(long evaluacionId, long usuarioId) =>
            Task.FromResult(new MatrizBloque6Dto());

        public Task<bool> ActualizarObservacionAsync(long evaluacionId, bool esArea, string? texto, long usuarioId, string? ip) =>
            Task.FromResult(true);

        public Task<bool> ActualizarMonitoreoControlAsync(long controlId, long evaluacionId, string? estado, decimal? efectividad, long usuarioId, string? ip) =>
            Task.FromResult(true);

        public Task<long> RegistrarAutomonitoreoAsync(AutomonitoreoGuardarDto dto, long usuarioId, string? ip)
        {
            UltimoResultadoPersistido = dto.MonResultado;
            return Task.FromResult(9L);
        }

        public Task<bool> ActualizarAutomonitoreoAsync(long monId, AutomonitoreoGuardarDto dto, long usuarioId, string? ip)
        {
            UltimoMonIdActualizado = monId;
            UltimoResultadoPersistido = dto.MonResultado;
            return Task.FromResult(ActualizarAutomonitoreoResultado);
        }

        public Task<bool> CambiarEstadoAutomonitoreoAsync(long monId, long evaluacionId, bool activo, long usuarioId, string? ip)
        {
            if (ExcepcionEstadoAutomonitoreo is not null) throw ExcepcionEstadoAutomonitoreo;
            UltimoMonIdEstado = monId;
            UltimoMonActivo = activo;
            return Task.FromResult(CambiarEstadoAutomonitoreoResultado);
        }

        public Task<ResumenMatricesOperativoDto> ObtenerResumenOperativoAsync() =>
            Task.FromResult(new ResumenMatricesOperativoDto());
    }
}
