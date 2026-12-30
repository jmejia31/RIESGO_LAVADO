using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RL.API.Core.Security;
using RL.API.Features.Auditoria.Persistence;
using RL.API.Features.Identidad;
using RL.API.Features.Identidad.Application;
using RL.API.Features.Identidad.Contracts;
using RL.API.Features.Identidad.Persistence;
using Xunit;

namespace RL.API.Tests.Features.Identidad;

public sealed class RolesControllerAuthorizationTests
{
    [Fact]
    public async Task ExigeRolAdministradorYModuloDosEnTodosLosEndpointsDeRoles()
    {
        var store = new MutableAuthStore();
        store.Set(1001, new CurrentUserAuthorizationSnapshot(true, [2]));  // Admin con módulo 2
        store.Set(1002, new CurrentUserAuthorizationSnapshot(true, [5]));  // Admin sin módulo 2
        store.Set(1003, new CurrentUserAuthorizationSnapshot(true, [2]));  // Supervisor con módulo 2
        store.Set(1004, new CurrentUserAuthorizationSnapshot(true, [2]));  // Analista con módulo 2

        var fakeRepo = new InMemoryRolRepository();
        var audit = new RecordingAuditoriaRepository();
        var service = new RolService(fakeRepo, audit);

        await using var host = await StartHostAsync(store, service);
        using var client = new HttpClient { BaseAddress = host.BaseAddress };

        // 401 anónimo
        using var anon = await SendAsync(client, HttpMethod.Get, "/api/roles", null, null, null);
        Assert.Equal(HttpStatusCode.Unauthorized, anon.StatusCode);

        // 403 Administrador sin módulo 2
        using var adminNoMod = await SendAsync(client, HttpMethod.Get, "/api/roles", 1002, SystemRoles.Administrador, "5");
        Assert.Equal(HttpStatusCode.Forbidden, adminNoMod.StatusCode);

        // 403 Supervisor y Analista aunque tengan módulo 2
        using var sup = await SendAsync(client, HttpMethod.Get, "/api/roles", 1003, SystemRoles.Supervisor, "2");
        Assert.Equal(HttpStatusCode.Forbidden, sup.StatusCode);

        using var ana = await SendAsync(client, HttpMethod.Post, "/api/roles", 1004, SystemRoles.Analista, "2", new CrearRolDto { RolNombre = "AUDITOR" });
        Assert.Equal(HttpStatusCode.Forbidden, ana.StatusCode);

        // 200 Administrador con módulo 2
        using var okList = await SendAsync(client, HttpMethod.Get, "/api/roles", 1001, SystemRoles.Administrador, "2");
        Assert.Equal(HttpStatusCode.OK, okList.StatusCode);

        using var okCreate = await SendAsync(client, HttpMethod.Post, "/api/roles", 1001, SystemRoles.Administrador, "2", new CrearRolDto
        {
            RolNombre = "AUDITOR INTERNO",
            RolDescripcion = "Revisión institucional"
        });
        Assert.Equal(HttpStatusCode.Created, okCreate.StatusCode);
    }

    [Fact]
    public async Task ProtegeAdministradorReglasDuplicadosDesactivacionEliminacionYRegistraAuditoria()
    {
        var repo = new InMemoryRolRepository();
        var audit = new RecordingAuditoriaRepository();
        var service = new RolService(repo, audit);

        // Crear rol nuevo
        var creado = await service.CrearAsync(new CrearRolDto { RolNombre = "  Auditor  ", RolDescripcion = "  Perfil auditoría  " }, 1, "admin@ihss.hn", "127.0.0.1");
        Assert.Equal("Auditor", creado.RolNombre);
        Assert.Equal("Perfil auditoría", creado.RolDescripcion);
        Assert.True(creado.RolActivo);
        Assert.Contains(audit.Entries, e => e.Tabla == "RL_ROLES" && e.Accion == "INSERT" && e.Modulo == "AdminRoles");

        // Rechazar duplicado ignorando mayúsculas y espacios
        await Assert.ThrowsAsync<RolConflictException>(() =>
            service.CrearAsync(new CrearRolDto { RolNombre = "  AUDITOR " }, 1, "admin@ihss.hn", "127.0.0.1"));

        // Proteger ROL_ID = 1 (ADMINISTRADOR): no renombrar, no desactivar, no eliminar, sí editar descripción
        await Assert.ThrowsAsync<RolConflictException>(() =>
            service.ActualizarAsync(1, new ActualizarRolDto { RolNombre = "SUPERADMIN", RolDescripcion = "x" }, 1, "admin@ihss.hn", "127.0.0.1"));
        await Assert.ThrowsAsync<RolConflictException>(() =>
            service.ActualizarEstadoAsync(1, false, 1, "admin@ihss.hn", "127.0.0.1"));
        await Assert.ThrowsAsync<RolConflictException>(() =>
            service.EliminarAsync(1, 1, "admin@ihss.hn", "127.0.0.1"));

        var adminDescUpdated = await service.ActualizarAsync(1, new ActualizarRolDto { RolNombre = "ADMINISTRADOR", RolDescripcion = "Descripción actualizada" }, 1, "admin@ihss.hn", "127.0.0.1");
        Assert.NotNull(adminDescUpdated);
        Assert.Equal("ADMINISTRADOR", adminDescUpdated!.RolNombre);
        Assert.Equal("Descripción actualizada", adminDescUpdated.RolDescripcion);

        // ANALISTA (ROL_ID=3) tiene 2 usuarios activos -> no puede desactivarse ni eliminarse
        await Assert.ThrowsAsync<RolConflictException>(() =>
            service.ActualizarEstadoAsync(3, false, 1, "admin@ihss.hn", "127.0.0.1"));
        await Assert.ThrowsAsync<RolConflictException>(() =>
            service.EliminarAsync(3, 1, "admin@ihss.hn", "127.0.0.1"));

        // SUPERVISOR (ROL_ID=2) tiene 0 usuarios -> puede editarse, desactivarse, reactivarse y eliminarse
        var supUpdated = await service.ActualizarAsync(2, new ActualizarRolDto { RolNombre = "SUPERVISOR CUMPLIMIENTO", RolDescripcion = "Desc" }, 1, "admin@ihss.hn", "127.0.0.1");
        Assert.Equal("SUPERVISOR CUMPLIMIENTO", supUpdated!.RolNombre);

        var supOff = await service.ActualizarEstadoAsync(2, false, 1, "admin@ihss.hn", "127.0.0.1");
        Assert.False(supOff!.RolActivo);
        Assert.False(await repo.ExisteRolActivoAsync(2));

        var supOn = await service.ActualizarEstadoAsync(2, true, 1, "admin@ihss.hn", "127.0.0.1");
        Assert.True(supOn!.RolActivo);

        // Eliminar rol nuevo sin usuarios -> OK y audita DELETE
        Assert.True(await service.EliminarAsync(creado.RolId, 1, "admin@ihss.hn", "127.0.0.1"));
        Assert.Contains(audit.Entries, e => e.Tabla == "RL_ROLES" && e.Accion == "DELETE" && e.Modulo == "AdminRoles");
        Assert.Null(await service.ObtenerPorIdAsync(creado.RolId));
    }

    [Fact]
    public async Task EndpointsDevuelven409EnConflictosY404EnRolInexistente()
    {
        var store = new MutableAuthStore();
        store.Set(1001, new CurrentUserAuthorizationSnapshot(true, [2]));
        var repo = new InMemoryRolRepository();
        var audit = new RecordingAuditoriaRepository();
        var service = new RolService(repo, audit);

        await using var host = await StartHostAsync(store, service);
        using var client = new HttpClient { BaseAddress = host.BaseAddress };

        using var notFound = await SendAsync(client, HttpMethod.Get, "/api/roles/999", 1001, SystemRoles.Administrador, "2");
        Assert.Equal(HttpStatusCode.NotFound, notFound.StatusCode);

        using var delAdmin = await SendAsync(client, HttpMethod.Delete, "/api/roles/1", 1001, SystemRoles.Administrador, "2");
        Assert.Equal(HttpStatusCode.Conflict, delAdmin.StatusCode);

        using var offAdmin = await SendAsync(client, HttpMethod.Put, "/api/roles/1/estado", 1001, SystemRoles.Administrador, "2", new EstadoRolDto { Activo = false });
        Assert.Equal(HttpStatusCode.Conflict, offAdmin.StatusCode);

        using var offAnalista = await SendAsync(client, HttpMethod.Put, "/api/roles/3/estado", 1001, SystemRoles.Administrador, "2", new EstadoRolDto { Activo = false });
        Assert.Equal(HttpStatusCode.Conflict, offAnalista.StatusCode);

        using var delAnalista = await SendAsync(client, HttpMethod.Delete, "/api/roles/3", 1001, SystemRoles.Administrador, "2");
        Assert.Equal(HttpStatusCode.Conflict, delAnalista.StatusCode);

        using var renameAdmin = await SendAsync(client, HttpMethod.Put, "/api/roles/1", 1001, SystemRoles.Administrador, "2", new ActualizarRolDto { RolNombre = "OTRO", RolDescripcion = "x" });
        Assert.Equal(HttpStatusCode.Conflict, renameAdmin.StatusCode);
    }

    private static async Task<HttpResponseMessage> SendAsync(
        HttpClient client,
        HttpMethod method,
        string path,
        long? userId,
        string? role,
        string? modules,
        object? body = null)
    {
        using var req = new HttpRequestMessage(method, path);
        if (userId.HasValue)
        {
            req.Headers.Add("X-Test-UserId", userId.Value.ToString(CultureInfo.InvariantCulture));
            req.Headers.Add("X-Test-Role", role ?? string.Empty);
            req.Headers.Add("X-Test-Modules", modules ?? string.Empty);
        }

        if (body is not null)
        {
            req.Content = JsonContent.Create(body);
        }

        return await client.SendAsync(req);
    }

    private static async Task<TestHost> StartHostAsync(ICurrentUserAuthorizationStore store, IRolService rolService)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Services.AddSingleton(store);
        builder.Services.AddSingleton(rolService);
        builder.Services
            .AddAuthentication("Test")
            .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>("Test", _ => { });
        builder.Services.AddAuthorization();
        builder.Services.AddControllers().AddApplicationPart(typeof(RolesController).Assembly);

        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();

        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        return new TestHost(app, new Uri(address));
    }

    private sealed class TestHost(WebApplication app, Uri baseAddress) : IAsyncDisposable
    {
        public Uri BaseAddress { get; } = baseAddress;
        public async ValueTask DisposeAsync()
        {
            await app.StopAsync();
            await app.DisposeAsync();
        }
    }

    private sealed class MutableAuthStore : ICurrentUserAuthorizationStore
    {
        private readonly Dictionary<long, CurrentUserAuthorizationSnapshot> _snapshots = new();
        public void Set(long userId, CurrentUserAuthorizationSnapshot snapshot) => _snapshots[userId] = snapshot;
        public Task<CurrentUserAuthorizationSnapshot?> GetCurrentAsync(long userId, CancellationToken cancellationToken = default)
            => Task.FromResult(_snapshots.TryGetValue(userId, out var s) ? s : null);
    }

    private sealed class TestAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue("X-Test-UserId", out var userId))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, userId.ToString()),
                new(ClaimTypes.Email, "admin@example.invalid"),
                new(ClaimTypes.Role, Request.Headers["X-Test-Role"].ToString()),
                new("modulos", Request.Headers["X-Test-Modules"].ToString())
            };
            var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "Test"));
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, "Test")));
        }
    }

    private sealed class RecordingAuditoriaRepository : IAuditoriaRepository
    {
        public List<(string Tabla, string RegistroId, string Accion, string? Modulo)> Entries { get; } = new();
        public Task RegistrarAsync(string tabla, string registroId, string accion, string? datosAnt, string? datosNvo, long? usrId, string? email, string? ip, string? modulo)
        {
            Entries.Add((tabla, registroId, accion, modulo));
            return Task.CompletedTask;
        }

        public Task<(List<RL.API.Features.Auditoria.Contracts.AuditoriaDto> Datos, int Total)> ObtenerBitacoraPaginadaAsync(
            int pagina, int limite, string? buscar, string? accion, string? modulo, string? tabla, DateTime? fechaInicio, DateTime? fechaFin)
            => Task.FromResult((new List<RL.API.Features.Auditoria.Contracts.AuditoriaDto>(), 0));
    }

    private sealed class InMemoryRolRepository : IRolRepository
    {
        private int _nextId = 4;
        private readonly List<RolResumenDto> _roles =
        [
            new() { RolId = 1, RolNombre = "ADMINISTRADOR", RolDescripcion = "Administrador Global del Sistema", RolActivo = true, EsReservado = true, TotalUsuarios = 3, UsuariosActivos = 3, RolFechaCreacion = DateTime.UtcNow },
            new() { RolId = 2, RolNombre = "SUPERVISOR", RolDescripcion = "Supervisor de Cumplimiento", RolActivo = true, EsReservado = false, TotalUsuarios = 0, UsuariosActivos = 0, RolFechaCreacion = DateTime.UtcNow },
            new() { RolId = 3, RolNombre = "ANALISTA", RolDescripcion = "Analista de Riesgos", RolActivo = true, EsReservado = false, TotalUsuarios = 2, UsuariosActivos = 2, RolFechaCreacion = DateTime.UtcNow }
        ];

        public Task<RolesPaginadosDto> ListarPaginadoAsync(ConsultaRolesPaginadaDto consulta, CancellationToken cancellationToken = default)
            => Task.FromResult(new RolesPaginadosDto { Items = _roles.ToList(), Pagina = 1, TamanoPagina = 25, TotalRegistros = _roles.Count, TotalPaginas = 1 });

        public Task<RolResumenDto?> ObtenerPorIdAsync(int rolId, CancellationToken cancellationToken = default)
            => Task.FromResult(_roles.FirstOrDefault(r => r.RolId == rolId));

        public Task<IReadOnlyList<RolUsuarioAsociadoDto>> ListarUsuariosAsociadosAsync(int rolId, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<RolUsuarioAsociadoDto>>([]);

        public Task<bool> ExisteNombreDuplicadoAsync(string nombreNormalizado, int? excluirRolId = null, CancellationToken cancellationToken = default)
            => Task.FromResult(_roles.Any(r => (!excluirRolId.HasValue || r.RolId != excluirRolId.Value)
                && string.Equals(r.RolNombre.Trim(), nombreNormalizado.Trim(), StringComparison.OrdinalIgnoreCase)));

        public Task<bool> ExisteRolActivoAsync(int rolId, CancellationToken cancellationToken = default)
            => Task.FromResult(_roles.Any(r => r.RolId == rolId && r.RolActivo));

        public Task<int> CrearAsync(string nombre, string? descripcion, CancellationToken cancellationToken = default)
        {
            int id = _nextId++;
            _roles.Add(new RolResumenDto { RolId = id, RolNombre = nombre, RolDescripcion = descripcion, RolActivo = true, RolFechaCreacion = DateTime.UtcNow });
            return Task.FromResult(id);
        }

        public Task<bool> ActualizarAsync(int rolId, string nombre, string? descripcion, CancellationToken cancellationToken = default)
        {
            var r = _roles.FirstOrDefault(x => x.RolId == rolId);
            if (r is null) return Task.FromResult(false);
            r.RolNombre = nombre;
            r.RolDescripcion = descripcion;
            return Task.FromResult(true);
        }

        public Task<bool> ActualizarEstadoAsync(int rolId, bool activo, CancellationToken cancellationToken = default)
        {
            var r = _roles.FirstOrDefault(x => x.RolId == rolId);
            if (r is null) return Task.FromResult(false);
            r.RolActivo = activo;
            return Task.FromResult(true);
        }

        public Task<bool> EliminarAsync(int rolId, CancellationToken cancellationToken = default)
            => Task.FromResult(_roles.RemoveAll(r => r.RolId == rolId) > 0);
    }
}
