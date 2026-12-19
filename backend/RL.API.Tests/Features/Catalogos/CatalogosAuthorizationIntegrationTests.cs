using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using RL.API.Core.Security;
using RL.API.Features.Catalogos;
using RL.API.Features.Catalogos.Application;
using RL.API.Features.Catalogos.Contracts;
using Xunit;

namespace RL.API.Tests.Features.Catalogos;

public sealed class CatalogosAuthorizationIntegrationTests
{
    private const string Issuer = "catalogos-auth-tests";
    private const string Audience = "catalogos-auth-client";
    private const string SigningSecret = "catalogos-auth-signing-key-32-bytes-minimum";

    [Fact]
    public void CatalogosMatrices_DeclaraElContratoDeModuloYGobernanzaDePublicacion()
    {
        var controller = typeof(CatalogosController);
        var expected = new Dictionary<string, bool>(StringComparer.Ordinal)
        {
            [nameof(CatalogosController.Matrices)] = false,
            [nameof(CatalogosController.BibliotecaAprobada)] = false,
            [nameof(CatalogosController.BibliotecaAdministracion)] = false,
            [nameof(CatalogosController.CrearMatriz)] = false,
            [nameof(CatalogosController.CrearVersion)] = false,
            [nameof(CatalogosController.EnviarARevision)] = false,
            [nameof(CatalogosController.Aprobar)] = true,
            [nameof(CatalogosController.Retirar)] = false,
            [nameof(CatalogosController.EliminarBorrador)] = false,
            [nameof(CatalogosController.Activar)] = true,
            [nameof(CatalogosController.Desactivar)] = false,
            [nameof(CatalogosController.ActualizarMatriz)] = false,
            [nameof(CatalogosController.CrearElemento)] = false,
            [nameof(CatalogosController.ActualizarElemento)] = false,
            [nameof(CatalogosController.ReordenarElementos)] = false
        };

        foreach ((string name, bool adminOnly) in expected)
        {
            MethodInfo method = controller.GetMethod(name)!;
            ModuloAuthorizeAttribute module = Assert.IsType<ModuloAuthorizeAttribute>(method.GetCustomAttribute<ModuloAuthorizeAttribute>());
            Assert.Equal(new[] { 2, 10 }, ReadRequiredModules(module));
            Assert.Equal(adminOnly ? SystemRoles.Administrador : null, method.GetCustomAttribute<AuthorizeAttribute>()?.Roles);
        }
    }

    [Fact]
    public async Task CatalogosMatrices_AutorizaModulo2OModulo10SinRestriccionesPorRolEnLecturaOrdinaria()
    {
        (WebApplication app, CatalogoAuthorizationStub stub) = await StartApplicationAsync();
        await using (app)
        {
            using var client = new HttpClient { BaseAddress = GetAddress(app) };

            Assert.Equal(HttpStatusCode.Unauthorized, await SendAsync(client, HttpMethod.Get, "/api/catalogos/matrices", null));
            Assert.Equal(HttpStatusCode.Forbidden, await SendAsync(client, HttpMethod.Get, "/api/catalogos/matrices", Token("ANALISTA", "9")));
            Assert.Equal(HttpStatusCode.OK, await SendAsync(client, HttpMethod.Get, "/api/catalogos/matrices", Token("ANALISTA", "2")));
            Assert.Equal(HttpStatusCode.OK, await SendAsync(client, HttpMethod.Get, "/api/catalogos/matrices", Token("ANALISTA", "10")));

            Assert.Equal(HttpStatusCode.OK, await SendAsync(client, HttpMethod.Get, "/api/catalogos/matrices?incluirInactivos=true", Token("ANALISTA", "10")));
            Assert.Equal(HttpStatusCode.OK, await SendAsync(client, HttpMethod.Get, "/api/catalogos/matrices?incluirInactivos=true", Token("ADMINISTRADOR", "10")));
            Assert.Equal(HttpStatusCode.OK, await SendAsync(client, HttpMethod.Get, "/api/catalogos/matrices/biblioteca/administracion", Token("ANALISTA", "2")));
            Assert.Equal(HttpStatusCode.OK, await SendAsync(client, HttpMethod.Get, "/api/catalogos/matrices/biblioteca/administracion", Token("ADMINISTRADOR", "10")));
            Assert.Equal(4, stub.MatricesCalls);
        }
    }

    [Fact]
    public async Task CatalogosMatrices_RechazaCadaCombinacionSinInvocarServicioYNoCruzaModulos()
    {
        (WebApplication app, CatalogoAuthorizationStub stub) = await StartApplicationAsync();
        await using (app)
        {
            using var client = new HttpClient { BaseAddress = GetAddress(app) };
            var consultas = new[]
            {
                (HttpMethod.Get, "/api/catalogos/matrices"),
                (HttpMethod.Get, "/api/catalogos/matrices/biblioteca")
            };
            foreach ((HttpMethod method, string path) in consultas)
            {
                await AssertStatusWithoutServiceCall(client, stub, method, path, "not-a-jwt", HttpStatusCode.Unauthorized);
                await AssertStatusWithoutServiceCall(client, stub, method, path, Token("ANALISTA", "2", expired: true), HttpStatusCode.Unauthorized);
                foreach (string role in new[] { "ANALISTA", "SUPERVISOR", "ADMINISTRADOR" })
                {
                    foreach (string modules in new[] { "2", "10", "2,10" })
                        Assert.Equal(HttpStatusCode.OK, await SendAsync(client, method, path, Token(role, modules)));
                    await AssertDeniedWithoutServiceCall(client, stub, method, path, Token(role, "9"));
                    await AssertDeniedWithoutServiceCall(client, stub, method, path, Token(role, null));
                    await AssertDeniedWithoutServiceCall(client, stub, method, path, Token(role, "inválido"));
                }
            }

            foreach (string role in new[] { "ANALISTA", "SUPERVISOR", "ADMINISTRADOR" })
                Assert.Equal(HttpStatusCode.OK, await SendAsync(client, HttpMethod.Get, "/api/catalogos/matrices?incluirInactivos=true", Token(role, "2,10")));
            Assert.Equal(HttpStatusCode.OK, await SendAsync(client, HttpMethod.Get, "/api/catalogos/matrices?incluirInactivos=true", Token("ADMINISTRADOR", "2")));
            Assert.Equal(HttpStatusCode.OK, await SendAsync(client, HttpMethod.Get, "/api/catalogos/matrices?incluirInactivos=true", Token("ADMINISTRADOR", "10")));
            await AssertDeniedWithoutServiceCall(client, stub, HttpMethod.Get, "/api/catalogos/matrices?incluirInactivos=true", Token("ADMINISTRADOR", "9"));

            foreach (string role in new[] { "ANALISTA", "SUPERVISOR", "ADMINISTRADOR" })
                foreach (string modules in new[] { "2", "10", "2,10" })
                    Assert.Equal(HttpStatusCode.OK, await SendAsync(client, HttpMethod.Get, "/api/catalogos/matrices/biblioteca/administracion", Token(role, modules)));

            var mutations = new (HttpMethod Method, string Path, string Body)[]
            {
                (HttpMethod.Post, "/api/catalogos/matrices", "{\"codigo\":\"CAT_AUTH_MATRIX\",\"nombre\":\"Autorizado\"}"),
                (HttpMethod.Post, "/api/catalogos/matrices/1/versiones", ""),
                (HttpMethod.Post, "/api/catalogos/matrices/1/revision", "{}"),
                (HttpMethod.Post, "/api/catalogos/matrices/1/devolver-borrador", "{}"),
                (HttpMethod.Post, "/api/catalogos/matrices/1/aprobar", "{}"),
                (HttpMethod.Post, "/api/catalogos/matrices/1/retirar", "{}"),
                (HttpMethod.Post, "/api/catalogos/matrices/1/eliminar-borrador", "{}"),
                (HttpMethod.Post, "/api/catalogos/matrices/1/activar", "{}"),
                (HttpMethod.Post, "/api/catalogos/matrices/1/desactivar", "{}"),
                (HttpMethod.Put, "/api/catalogos/matrices/1", "{\"nombre\":\"Autorizado\",\"activo\":true}"),
                (HttpMethod.Post, "/api/catalogos/matrices/1/elementos", "{\"codigo\":\"A\",\"valor\":\"Activo\",\"orden\":1}"),
                (HttpMethod.Put, "/api/catalogos/matrices/elementos/1", "{\"valor\":\"Activo\",\"orden\":1,\"activo\":true}"),
                (HttpMethod.Post, "/api/catalogos/matrices/1/elementos/reordenar", "{\"elementoId\":1,\"vecinoId\":2,\"elementoOrdenEsperado\":1,\"vecinoOrdenEsperado\":2}")
            };
            foreach ((HttpMethod method, string path, string body) in mutations)
            {
                bool reserved = path.EndsWith("/aprobar", StringComparison.Ordinal)
                    || path.EndsWith("/activar", StringComparison.Ordinal);
                foreach (string role in new[] { "ANALISTA", "SUPERVISOR" })
                {
                    if (reserved)
                        await AssertDeniedWithoutServiceCall(client, stub, method, path, Token(role, "2,10"), body);
                    else
                        Assert.Equal(HttpStatusCode.OK, await SendAsync(client, method, path, Token(role, "2,10"), body));
                }
                foreach (string modules in new[] { "2", "10", "2,10" })
                    Assert.Equal(HttpStatusCode.OK, await SendAsync(client, method, path, Token("ADMINISTRADOR", modules), body));
                await AssertDeniedWithoutServiceCall(client, stub, method, path, Token("ADMINISTRADOR", "9"), body);
                await AssertDeniedWithoutServiceCall(client, stub, method, path, Token("ADMINISTRADOR", null), body);
                await AssertDeniedWithoutServiceCall(client, stub, method, path, Token("ADMINISTRADOR", "inválido"), body);
            }

            await AssertDeniedWithoutServiceCall(client, stub, HttpMethod.Get, "/api/catalogos/roles", Token("ADMINISTRADOR", "10"));
            Assert.Equal(HttpStatusCode.OK, await SendAsync(client, HttpMethod.Get, "/api/catalogos/roles", Token("ADMINISTRADOR", "2")));
            Assert.True(stub.ServiceCalls > 0);
        }
    }

    [Fact]
    public async Task CatalogosMatrices_RolesConModuloPuedenGestionarBorradoresYSoloAdminApruebaOActiva()
    {
        (WebApplication app, CatalogoAuthorizationStub stub) = await StartApplicationAsync();
        await using (app)
        {
            using var client = new HttpClient { BaseAddress = GetAddress(app) };
            var routes = new (HttpMethod Method, string Path, string Body)[]
            {
                (HttpMethod.Post, "/api/catalogos/matrices", "{\"codigo\":\"CAT_AUTH\",\"nombre\":\"Autorizado\"}"),
                (HttpMethod.Post, "/api/catalogos/matrices/1/versiones", ""),
                (HttpMethod.Post, "/api/catalogos/matrices/1/revision", "{}"),
                (HttpMethod.Post, "/api/catalogos/matrices/1/devolver-borrador", "{}"),
                (HttpMethod.Post, "/api/catalogos/matrices/1/aprobar", "{}"),
                (HttpMethod.Post, "/api/catalogos/matrices/1/retirar", "{}"),
                (HttpMethod.Post, "/api/catalogos/matrices/1/eliminar-borrador", "{}"),
                (HttpMethod.Post, "/api/catalogos/matrices/1/activar", "{}"),
                (HttpMethod.Post, "/api/catalogos/matrices/1/desactivar", "{}"),
                (HttpMethod.Put, "/api/catalogos/matrices/1", "{\"nombre\":\"Autorizado\",\"activo\":true}"),
                (HttpMethod.Post, "/api/catalogos/matrices/1/elementos", "{\"codigo\":\"A\",\"valor\":\"Activo\",\"orden\":1}"),
                (HttpMethod.Put, "/api/catalogos/matrices/elementos/1", "{\"valor\":\"Activo\",\"orden\":1,\"activo\":true}"),
                (HttpMethod.Post, "/api/catalogos/matrices/1/elementos/reordenar", "{\"elementoId\":1,\"vecinoId\":2,\"elementoOrdenEsperado\":1,\"vecinoOrdenEsperado\":2}")
            };

            foreach ((HttpMethod method, string path, string body) in routes)
            {
                bool reserved = path.EndsWith("/aprobar", StringComparison.Ordinal)
                    || path.EndsWith("/activar", StringComparison.Ordinal);
                if (reserved)
                    await AssertDeniedWithoutServiceCall(client, stub, method, path, Token("ANALISTA", "10"), body);
                else
                    Assert.Equal(HttpStatusCode.OK, await SendAsync(client, method, path, Token("ANALISTA", "10"), body));
                Assert.Equal(HttpStatusCode.OK, await SendAsync(client, method, path, Token("ADMINISTRADOR", "10"), body));
            }

            int llamadasEsperadas = routes.Length * 2 - routes.Count(route =>
                route.Path.EndsWith("/aprobar", StringComparison.Ordinal)
                || route.Path.EndsWith("/activar", StringComparison.Ordinal));
            Assert.Equal(llamadasEsperadas, stub.MutationCalls);
            Assert.Equal(llamadasEsperadas, stub.ServiceCalls);
        }
    }

    private static async Task<(WebApplication App, CatalogoAuthorizationStub Stub)> StartApplicationAsync()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddControllers().AddApplicationPart(typeof(CatalogosController).Assembly);
        var stub = new CatalogoAuthorizationStub();
        builder.Services.AddSingleton<ICatalogoService>(stub);
        builder.Services.AddSingleton<ICurrentUserAuthorizationStore, CatalogosCurrentAuthorizationStore>();
        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options => options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = Issuer,
                ValidateAudience = true,
                ValidAudience = Audience,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SigningSecret)),
                ClockSkew = TimeSpan.Zero
            });
        builder.Services.AddAuthorization();

        WebApplication app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();
        return (app, stub);
    }

    private static Uri GetAddress(WebApplication app)
    {
        var server = app.Services.GetRequiredService<IServer>();
        return new Uri(Assert.Single(server.Features.Get<IServerAddressesFeature>()!.Addresses));
    }

    private static async Task<HttpStatusCode> SendAsync(HttpClient client, HttpMethod method, string path, string? token, string body = "")
    {
        using var request = new HttpRequestMessage(method, path);
        if (method != HttpMethod.Get)
            request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        if (token is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using HttpResponseMessage response = await client.SendAsync(request);
        return response.StatusCode;
    }

    private static async Task AssertDeniedWithoutServiceCall(HttpClient client, CatalogoAuthorizationStub stub, HttpMethod method, string path, string? token, string body = "")
        => await AssertStatusWithoutServiceCall(client, stub, method, path, token, HttpStatusCode.Forbidden, body);

    private static async Task AssertStatusWithoutServiceCall(HttpClient client, CatalogoAuthorizationStub stub, HttpMethod method, string path, string? token, HttpStatusCode expected, string body = "")
    {
        int before = stub.ServiceCalls;
        HttpStatusCode status = await SendAsync(client, method, path, token, body);
        Assert.Equal(expected, status);
        Assert.Equal(before, stub.ServiceCalls);
    }

    private static string Token(string role, string? modules, bool expired = false)
    {
        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, UserIdForModules(modules).ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new Claim(ClaimTypes.Role, role)
        };
        if (modules is not null) claims.Add(new Claim("modulos", modules));
        var credentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SigningSecret)), SecurityAlgorithms.HmacSha256);
        var jwt = new JwtSecurityToken(Issuer, Audience, claims,
            expired ? DateTime.UtcNow.AddMinutes(-10) : DateTime.UtcNow.AddMinutes(-1),
            expired ? DateTime.UtcNow.AddMinutes(-5) : DateTime.UtcNow.AddMinutes(5), credentials);
        return new JwtSecurityTokenHandler().WriteToken(jwt);
    }

    private static long UserIdForModules(string? modules) => modules switch
    {
        "2" => 27,
        "10" => 28,
        "2,10" => 29,
        "9" => 30,
        null => 31,
        _ => 32
    };

    private sealed class CatalogosCurrentAuthorizationStore : ICurrentUserAuthorizationStore
    {
        private static readonly IReadOnlyDictionary<long, CurrentUserAuthorizationSnapshot> Snapshots =
            new Dictionary<long, CurrentUserAuthorizationSnapshot>
            {
                [27] = new(true, new[] { 2 }),
                [28] = new(true, new[] { 10 }),
                [29] = new(true, new[] { 2, 10 }),
                [30] = new(true, new[] { 9 }),
                [31] = new(true, Array.Empty<int>()),
                [32] = new(true, Array.Empty<int>())
            };

        public Task<CurrentUserAuthorizationSnapshot?> GetCurrentAsync(long userId, CancellationToken cancellationToken = default)
        {
            Snapshots.TryGetValue(userId, out CurrentUserAuthorizationSnapshot? snapshot);
            return Task.FromResult(snapshot);
        }
    }

    private static int[] ReadRequiredModules(ModuloAuthorizeAttribute attribute)
    {
        var field = typeof(ModuloAuthorizeAttribute).GetField("_moduloIds", BindingFlags.Instance | BindingFlags.NonPublic);
        return Assert.IsType<HashSet<int>>(field!.GetValue(attribute)).Order().ToArray();
    }

    private sealed class CatalogoAuthorizationStub : ICatalogoService
    {
        public int MutationCalls { get; private set; }
        public int MatricesCalls { get; private set; }
        public int ServiceCalls { get; private set; }

        public Task<List<KeyValuePair<int, string>>> ObtenerRolesAsync() => Record(new List<KeyValuePair<int, string>>());
        public Task<List<KeyValuePair<int, string>>> ObtenerDominiosAsync() => Record(new List<KeyValuePair<int, string>>());
        public Task<List<Modulo>> ObtenerModulosAsync() => Record(new List<Modulo>());
        public Task<List<CatalogoMatricesDto>> ListarMatricesAsync(bool incluirInactivos)
        {
            MatricesCalls++;
            ServiceCalls++;
            return Task.FromResult(new List<CatalogoMatricesDto>());
        }
        public Task<List<CatalogoMatricesDto>> ListarBibliotecaAprobadaAsync() => Record(new List<CatalogoMatricesDto>());
        public Task<CatalogoBibliotecaAdministracionDto> ListarBibliotecaAdministracionAsync() => Record(new CatalogoBibliotecaAdministracionDto(false, Array.Empty<CatalogoMatricesDto>()));
        public Task<long> CrearCatalogoMatricesAsync(CrearCatalogoMatricesDto dto, long usuarioId) => Mutate(1L);
        public Task<long> CrearVersionCatalogoAsync(long catalogoId, long usuarioId) => Mutate(2L);
        public Task<bool> EnviarARevisionAsync(long catalogoId, long usuarioId, CatalogoAprobacionDto dto) => Mutate(true);
        public Task<bool> DevolverABorradorAsync(long catalogoId, long usuarioId, CatalogoAprobacionDto dto) => Mutate(true);
        public Task<bool> AprobarCatalogoAsync(long catalogoId, long usuarioId, CatalogoAprobacionDto dto) => Mutate(true);
        public Task<bool> RetirarCatalogoAsync(long catalogoId, long usuarioId, CatalogoAprobacionDto dto) => Mutate(true);
        public Task<bool> EliminarBorradorCatalogoAsync(long catalogoId, long usuarioId, CatalogoAprobacionDto dto) => Mutate(true);
        public Task<bool> CambiarActivacionCatalogoAsync(long catalogoId, long usuarioId, bool activar, CatalogoAprobacionDto dto) => Mutate(true);
        public Task<bool> ActualizarCatalogoMatricesAsync(long id, ActualizarCatalogoMatricesDto dto, long usuarioId) => Mutate(true);
        public Task<long> CrearElementoCatalogoMatricesAsync(long catalogoId, CrearElementoCatalogoMatricesDto dto, long usuarioId) => Mutate(3L);
        public Task<bool> ActualizarElementoCatalogoMatricesAsync(long id, ActualizarElementoCatalogoMatricesDto dto, long usuarioId) => Mutate(true);
        public Task<bool> ReordenarElementosCatalogoMatricesAsync(long catalogoId, ReordenarElementosCatalogoMatricesDto dto, long usuarioId) => Mutate(true);

        private Task<T> Mutate<T>(T value)
        {
            MutationCalls++;
            ServiceCalls++;
            return Task.FromResult(value);
        }

        private Task<T> Record<T>(T value)
        {
            ServiceCalls++;
            return Task.FromResult(value);
        }
    }
}
