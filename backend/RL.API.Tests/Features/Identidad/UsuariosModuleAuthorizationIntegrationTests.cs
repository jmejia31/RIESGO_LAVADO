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
using RL.API.Features.Identidad;
using RL.API.Features.Identidad.Application;
using RL.API.Features.Identidad.Contracts;
using RL.API.Features.Identidad.Integrations.ActiveDirectory;
using RL.API.Features.MatricesRiesgos;
using Xunit;

namespace RL.API.Tests.Features.Identidad;

public sealed class UsuariosModuleAuthorizationIntegrationTests
{
    [Theory]
    [InlineData(SystemRoles.Administrador, 2001)]
    [InlineData(SystemRoles.Supervisor, 2002)]
    [InlineData(SystemRoles.Analista, 2003)]
    [InlineData("AUDITOR_EXTERNO", 2004)]
    public async Task CualquierRolConModuloDosVigentePuedeEjecutarTodasLasOperacionesDelModulo(string rol, long userId)
    {
        var store = new MutableAuthorizationStore();
        store.Set(userId, new CurrentUserAuthorizationSnapshot(true, [2]));
        var authService = new RecordingAuthService();
        var adService = new RecordingAdService();

        await using var host = await StartHostAsync(store, authService, adService);
        using var client = new HttpClient { BaseAddress = host.BaseAddress };

        using var listResponse = await SendAsync(client, HttpMethod.Get, "/api/auth/usuarios/paginado?pagina=1&tamanoPagina=25", userId, rol, "2");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);

        using var createResponse = await SendAsync(client, HttpMethod.Post, "/api/auth/usuarios", userId, rol, "2", new CrearUsuarioDto
        {
            Nombre = "Nuevo",
            Apellido = "Usuario",
            Email = "nuevo@example.invalid",
            RolId = 2,
            ModulosIds = [2]
        });
        Assert.Equal(HttpStatusCode.OK, createResponse.StatusCode);

        using var updateResponse = await SendAsync(client, HttpMethod.Put, "/api/auth/usuarios/uid-test", userId, rol, "2", new ActualizarUsuarioDto
        {
            Nombre = "Editado",
            Apellido = "Usuario",
            Email = "editado@example.invalid",
            RolId = 1,
            ModulosIds = [2, 5]
        });
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);

        using var statusResponse = await SendAsync(client, HttpMethod.Put, "/api/auth/usuarios/uid-test/estado", userId, rol, "2", new EstadoUsuarioDto
        {
            Activo = false
        });
        Assert.Equal(HttpStatusCode.OK, statusResponse.StatusCode);

        using var adResponse = await SendAsync(client, HttpMethod.Get, "/api/auth/validar-dominio?usuario=demo&dominio=IHSS", userId, rol, "2");
        Assert.Equal(HttpStatusCode.OK, adResponse.StatusCode);

        Assert.Equal(1, authService.ListCalls);
        Assert.Equal(1, authService.CreateCalls);
        Assert.Equal(1, authService.UpdateCalls);
        Assert.Equal(1, authService.StatusCalls);
        Assert.Equal(1, adService.Calls);
    }

    [Fact]
    public async Task DeniegaLecturaYEscrituraSinModuloDosUsuarioInactivoRevocacionVivaYEscalamientoLateral()
    {
        var store = new MutableAuthorizationStore();
        store.Set(3001, new CurrentUserAuthorizationSnapshot(true, [5]));       // Administrador sin módulo 2
        store.Set(3002, new CurrentUserAuthorizationSnapshot(false, [2]));      // Usuario inactivo con token previo
        store.Set(3003, new CurrentUserAuthorizationSnapshot(true, []));        // Módulo 2 revocado con token previo "2"
        store.Set(3004, new CurrentUserAuthorizationSnapshot(true, [2]));       // Solo módulo 2 (sin módulo 10)

        var authService = new RecordingAuthService();
        var adService = new RecordingAdService();

        await using var host = await StartHostAsync(store, authService, adService);
        using var client = new HttpClient { BaseAddress = host.BaseAddress };

        await AssertAllEndpointsDeniedAsync(client, null, null, null, HttpStatusCode.Unauthorized);
        await AssertAllEndpointsDeniedAsync(client, 3001, SystemRoles.Administrador, "5", HttpStatusCode.Forbidden);
        await AssertAllEndpointsDeniedAsync(client, 3002, SystemRoles.Supervisor, "2", HttpStatusCode.Unauthorized);
        await AssertAllEndpointsDeniedAsync(client, 3003, SystemRoles.Analista, "2", HttpStatusCode.Forbidden);

        Assert.Equal(0, authService.ListCalls);
        Assert.Equal(0, authService.CreateCalls);
        Assert.Equal(0, authService.UpdateCalls);
        Assert.Equal(0, authService.StatusCalls);
        Assert.Equal(0, adService.Calls);

        // Sin escalamiento lateral hacia otros módulos (módulo 10)
        using var lateralResponse = await SendAsync(client, HttpMethod.Get, "/api/matrices-riesgos/formularios/historial", 3004, SystemRoles.Supervisor, "2");
        Assert.Equal(HttpStatusCode.Forbidden, lateralResponse.StatusCode);
    }

    private static async Task AssertAllEndpointsDeniedAsync(
        HttpClient client,
        long? userId,
        string? role,
        string? tokenModules,
        HttpStatusCode expectedStatus)
    {
        using var r1 = await SendAsync(client, HttpMethod.Get, "/api/auth/usuarios/paginado?pagina=1&tamanoPagina=25", userId, role, tokenModules);
        Assert.Equal(expectedStatus, r1.StatusCode);

        using var r2 = await SendAsync(client, HttpMethod.Post, "/api/auth/usuarios", userId, role, tokenModules, new CrearUsuarioDto
        {
            Nombre = "Denegado",
            Apellido = "Prueba",
            Email = "denegado@example.invalid",
            RolId = 2,
            ModulosIds = [2]
        });
        Assert.Equal(expectedStatus, r2.StatusCode);

        using var r3 = await SendAsync(client, HttpMethod.Put, "/api/auth/usuarios/uid-test", userId, role, tokenModules, new ActualizarUsuarioDto
        {
            Nombre = "Denegado",
            Apellido = "Prueba",
            Email = "denegado@example.invalid",
            RolId = 2,
            ModulosIds = [2]
        });
        Assert.Equal(expectedStatus, r3.StatusCode);

        using var r4 = await SendAsync(client, HttpMethod.Put, "/api/auth/usuarios/uid-test/estado", userId, role, tokenModules, new EstadoUsuarioDto { Activo = false });
        Assert.Equal(expectedStatus, r4.StatusCode);

        using var r5 = await SendAsync(client, HttpMethod.Get, "/api/auth/validar-dominio?usuario=demo", userId, role, tokenModules);
        Assert.Equal(expectedStatus, r5.StatusCode);
    }

    private static Task<HttpResponseMessage> SendAsync(
        HttpClient client,
        HttpMethod method,
        string path,
        long? userId,
        string? role,
        string? tokenModules,
        object? body = null)
    {
        var request = new HttpRequestMessage(method, path);
        if (userId.HasValue)
            request.Headers.Add("X-Test-UserId", userId.Value.ToString(CultureInfo.InvariantCulture));
        if (!string.IsNullOrWhiteSpace(role))
            request.Headers.Add("X-Test-Role", role);
        if (tokenModules is not null)
            request.Headers.Add("X-Test-Modules", tokenModules);
        if (body is not null)
            request.Content = JsonContent.Create(body);
        return client.SendAsync(request);
    }

    private static async Task<HostHandle> StartHostAsync(
        ICurrentUserAuthorizationStore store,
        IAuthService authService,
        IActivoDirectorioService adService)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseKestrel().UseUrls("http://127.0.0.1:0");
        builder.Services.AddAuthentication("TestAuth")
            .AddScheme<AuthenticationSchemeOptions, HeaderAuthHandler>("TestAuth", _ => { });
        builder.Services.AddAuthorization();
        builder.Services.AddSingleton(store);
        builder.Services.AddSingleton(authService);
        builder.Services.AddSingleton(adService);
        builder.Services.AddControllers()
            .AddApplicationPart(typeof(AuthController).Assembly)
            .AddApplicationPart(typeof(MatricesRiesgosController).Assembly);

        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();

        string address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        return new HostHandle(app, new Uri(address));
    }

    private sealed class HostHandle(WebApplication app, Uri baseAddress) : IAsyncDisposable
    {
        public Uri BaseAddress { get; } = baseAddress;
        public ValueTask DisposeAsync() => app.DisposeAsync();
    }

    private sealed class HeaderAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            string? userId = Request.Headers["X-Test-UserId"].FirstOrDefault();
            if (string.IsNullOrWhiteSpace(userId))
                return Task.FromResult(AuthenticateResult.NoResult());

            var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, userId) };
            string? role = Request.Headers["X-Test-Role"].FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(role))
                claims.Add(new Claim(ClaimTypes.Role, role));
            string? modules = Request.Headers["X-Test-Modules"].FirstOrDefault();
            if (modules is not null)
                claims.Add(new Claim("modulos", modules));

            var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name));
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name)));
        }
    }

    private sealed class MutableAuthorizationStore : ICurrentUserAuthorizationStore
    {
        private readonly Dictionary<long, CurrentUserAuthorizationSnapshot> _snapshots = new();
        public void Set(long userId, CurrentUserAuthorizationSnapshot snapshot) => _snapshots[userId] = snapshot;
        public Task<CurrentUserAuthorizationSnapshot?> GetCurrentAsync(long userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_snapshots.TryGetValue(userId, out var snapshot) ? snapshot : null);
    }

    private sealed class RecordingAuthService : IAuthService
    {
        public int ListCalls { get; private set; }
        public int CreateCalls { get; private set; }
        public int UpdateCalls { get; private set; }
        public int StatusCalls { get; private set; }

        public Task<LoginResponseDto?> LoginAsync(LoginRequestDto dto, string ipOrigen) => throw new NotSupportedException();
        public Task<LoginResponseDto?> RefreshTokenAsync(string refreshToken, string ipOrigen) => throw new NotSupportedException();
        public Task<bool> LogoutAsync(string refreshToken) => throw new NotSupportedException();
        public Task<bool> CambiarPasswordAsync(long usuarioId, CambiarPasswordDto dto) => throw new NotSupportedException();
        public Task<bool> RecuperarPasswordAsync(string email) => throw new NotSupportedException();

        public Task<UsuariosPaginadosDto> ListarUsuariosPaginadoAsync(ConsultaUsuariosPaginadaDto consulta)
        {
            ListCalls++;
            return Task.FromResult(new UsuariosPaginadosDto { Pagina = 1, TamanoPagina = 25, TotalRegistros = 0, TotalPaginas = 0, Items = [] });
        }

        public Task<UsuarioInfoDto?> CrearUsuarioAsync(CrearUsuarioDto dto, long creadoPor)
        {
            CreateCalls++;
            return Task.FromResult<UsuarioInfoDto?>(new UsuarioInfoDto { Id = 10, Nombre = dto.Nombre, Apellido = dto.Apellido, Email = dto.Email, RolId = dto.RolId, ModulosIds = dto.ModulosIds });
        }

        public Task<bool> ActualizarUsuarioAsync(string uid, ActualizarUsuarioDto dto, long actualizadoPor)
        {
            UpdateCalls++;
            return Task.FromResult(true);
        }

        public Task<bool> ActualizarEstadoUsuarioAsync(string uid, bool activo, long actualizadoPor)
        {
            StatusCalls++;
            return Task.FromResult(true);
        }
    }

    private sealed class RecordingAdService : IActivoDirectorioService
    {
        public int Calls { get; private set; }
        public Task<bool> AutenticarAsync(string usuario, string password, string dominio = "") => Task.FromResult(false);
        public Task<ResultadoValidacionAdDto> ValidarUsuarioAsync(string usuario, string dominio = "")
        {
            Calls++;
            return Task.FromResult(new ResultadoValidacionAdDto { Existe = true, Activo = true, Bloqueado = false });
        }
    }
}
