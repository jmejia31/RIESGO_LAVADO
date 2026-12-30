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
    public async Task CrearAlertaAsync_Devuelve409ConflictCuandoCodigoEstaDuplicado()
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
        Assert.Equal(409, result.StatusCode);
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

    private sealed class FakeMonitoreoRepository : IMatricesRiesgosMonitoreoRepository
    {
        public int CrearAlertaCalls { get; private set; }
        public string? UltimoIndicadorPersistido { get; private set; }
        public Exception? ExcepcionCrearAlerta { get; init; }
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

        public Task<long> RegistrarAutomonitoreoAsync(AutomonitoreoGuardarDto dto, long usuarioId, string? ip) =>
            Task.FromResult(9L);

        public Task<ResumenMatricesOperativoDto> ObtenerResumenOperativoAsync() =>
            Task.FromResult(new ResumenMatricesOperativoDto());
    }
}
