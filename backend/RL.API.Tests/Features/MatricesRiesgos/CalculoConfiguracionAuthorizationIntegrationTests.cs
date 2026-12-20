using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Reflection;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.IdentityModel.Tokens;
using Microsoft.Extensions.DependencyInjection;
using RL.API.Core.Security;
using RL.API.Features.MatricesRiesgos;
using RL.API.Features.MatricesRiesgos.Application;
using RL.API.Features.MatricesRiesgos.Contracts;
using RL.API.Shared.Results;
using RL.API.Tests.Support;
using Xunit;

namespace RL.API.Tests.Features.MatricesRiesgos;

public sealed class CalculoConfiguracionAuthorizationIntegrationTests
{
    private const string Issuer = "calculo-auth-tests";
    private const string Audience = "calculo-auth-test-client";
    private const string SigningSecret = "local-test-signing-key-32-bytes-minimum";
    private static readonly string[] TestRoles = ["ANALISTA", "SUPERVISOR", "ADMINISTRADOR"];
    private static readonly (string HttpMethod, string Template)[] ExpectedAdminOnlyRoutes =
    [
        ("POST", "recursos/{tipo}/{versionId:long}/publicar"),
    ];

    [Fact]
    public async Task EveryMutation_RequiresAuthenticationAndModule10WithPublicationGovernanceForAdmin()
    {
        var controller = typeof(CalculoConfiguracionController);
        Assert.NotNull(controller.GetCustomAttribute<AuthorizeAttribute>());
        ModuloAuthorizeAttribute moduleGuard = Assert.IsType<ModuloAuthorizeAttribute>(
            controller.GetCustomAttribute<ModuloAuthorizeAttribute>());
        Assert.Equal(new[] { 10 }, ReadRequiredModules(moduleGuard));

        var endpoints = controller.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Select(method => (Method: method, Http: method.GetCustomAttribute<HttpMethodAttribute>()))
            .Where(item => item.Http is not null)
            .ToArray();
        Assert.Equal(42, endpoints.Length);
        Assert.Contains(endpoints, item => item.Http!.HttpMethods.Contains("GET")
            && item.Http.Template == "recursos/{tipo}/{versionId:long}/detalle-publicacion");
        var mutationEndpoints = endpoints.Where(item => item.Http!.HttpMethods.Any(method => method != "GET")).ToArray();
        Assert.Equal(28, mutationEndpoints.Length);
        Assert.Equal(14, endpoints.Count(item => item.Http!.HttpMethods.All(method => method == "GET")));
        Assert.Equal(11, mutationEndpoints.Count(item => item.Http!.Template!.StartsWith("formulas", StringComparison.Ordinal)
            || item.Http.Template.StartsWith("formula-", StringComparison.Ordinal)));
        Assert.Equal(8, mutationEndpoints.Count(item => item.Http!.Template!.StartsWith("funciones", StringComparison.Ordinal)
            || item.Http.Template.StartsWith("funcion-versiones", StringComparison.Ordinal)));
        Assert.Equal(8, mutationEndpoints.Count(item => item.Http!.Template!.StartsWith("parametros", StringComparison.Ordinal)
            || item.Http.Template.StartsWith("parametro-versiones", StringComparison.Ordinal)));
        Assert.Equal(1, mutationEndpoints.Count(item => item.Http!.Template!.StartsWith("recursos/", StringComparison.Ordinal)));

        var expectedAdminSet = ExpectedAdminOnlyRoutes.ToHashSet();
        var discoveredAdminRoutes = new HashSet<(string HttpMethod, string Template)>();
        Assert.All(endpoints, item =>
        {
            Assert.Null(item.Method.GetCustomAttribute<AllowAnonymousAttribute>());
            string httpMethod = Assert.Single(item.Http!.HttpMethods);
            string template = item.Http.Template!;
            bool adminOnly = expectedAdminSet.Contains((httpMethod, template));
            string? roles = item.Method.GetCustomAttribute<AuthorizeAttribute>()?.Roles;
            if (!adminOnly)
            {
                Assert.Null(roles);
            }
            else
            {
                Assert.Equal(SystemRoles.Administrador, roles);
                discoveredAdminRoutes.Add((httpMethod, template));
            }
        });
        Assert.Equal(
            ExpectedAdminOnlyRoutes.OrderBy(r => r.HttpMethod, StringComparer.Ordinal).ThenBy(r => r.Template, StringComparer.Ordinal).ToArray(),
            discoveredAdminRoutes.OrderBy(r => r.HttpMethod, StringComparer.Ordinal).ThenBy(r => r.Template, StringComparer.Ordinal).ToArray());

        var mutations = mutationEndpoints
            .SelectMany(item => item.Http!.HttpMethods.Select(httpMethod =>
                (item.Method, HttpMethod: httpMethod, RawTemplate: item.Http.Template!, Template: BuildRoute(item.Http.Template))))
            .ToArray();
        Assert.Equal(28, mutations.Length);

        var adminGetRoute = Assert.Single(endpoints
            .Where(item => item.Http!.HttpMethods.Contains("GET", StringComparer.Ordinal)
                && string.Equals(item.Http.Template, "recursos/dependencias-publicables", StringComparison.Ordinal))
            .Select(item => BuildRoute(item.Http!.Template)));
        Assert.Equal("/api/matrices-riesgos/configuracion-calculo/recursos/dependencias-publicables", adminGetRoute);

        (WebApplication app, InterfaceStub stub) = await StartTestApplicationAsync();
        await using (app)
        {
            using var client = new HttpClient { BaseAddress = GetAddress(app) };

            foreach (var mutation in mutations)
            {
                Assert.Equal(HttpStatusCode.Unauthorized,
                    await SendAsync(client, mutation.HttpMethod, mutation.Template, token: null));

                Assert.Equal(HttpStatusCode.Forbidden,
                    await SendAsync(client, mutation.HttpMethod, mutation.Template, CreateToken("ANALISTA", "9")));

                Assert.Equal(HttpStatusCode.Forbidden,
                    await SendAsync(client, mutation.HttpMethod, mutation.Template, CreateToken("ANALISTA", modules: null)));

                bool adminOnly = expectedAdminSet.Contains((mutation.HttpMethod, mutation.RawTemplate));
                foreach (string role in TestRoles)
                {
                    // Malformed JSON yields 400 only after both authentication and module authorization pass.
                    Assert.Equal(adminOnly && role != "ADMINISTRADOR" ? HttpStatusCode.Forbidden : HttpStatusCode.BadRequest,
                        await SendAsync(client, mutation.HttpMethod, mutation.Template, CreateToken(role, "10")));
                }

                Assert.Equal(HttpStatusCode.Forbidden,
                    await SendAsync(client, mutation.HttpMethod, mutation.Template, CreateToken("ADMINISTRADOR", "inválido")));
            }

            (HttpStatusCode unauthGetStatus, _) = await SendGetAsync(client, adminGetRoute, token: null);
            Assert.Equal(HttpStatusCode.Unauthorized, unauthGetStatus);

            (HttpStatusCode wrongModuleGetStatus, _) = await SendGetAsync(client, adminGetRoute, CreateToken("ANALISTA", "9"));
            Assert.Equal(HttpStatusCode.Forbidden, wrongModuleGetStatus);

            (HttpStatusCode missingModuleGetStatus, _) = await SendGetAsync(client, adminGetRoute, CreateToken("ANALISTA", modules: null));
            Assert.Equal(HttpStatusCode.Forbidden, missingModuleGetStatus);

            (HttpStatusCode analystGetStatus, string analystGetBody) = await SendGetAsync(client, adminGetRoute, CreateToken("ANALISTA", "10"));
            Assert.Equal(HttpStatusCode.OK, analystGetStatus);
            Assert.Contains("FN_AUTH_TEST", analystGetBody, StringComparison.Ordinal);

            (HttpStatusCode supervisorGetStatus, _) = await SendGetAsync(client, adminGetRoute, CreateToken("SUPERVISOR", "10"));
            Assert.Equal(HttpStatusCode.OK, supervisorGetStatus);

            (HttpStatusCode invalidModuleGetStatus, _) = await SendGetAsync(client, adminGetRoute, CreateToken("ADMINISTRADOR", "inválido"));
            Assert.Equal(HttpStatusCode.Forbidden, invalidModuleGetStatus);

            Assert.Equal(2, stub.CallsTo(nameof(ICalculoConfiguracionService.ListarDependenciasPublicablesAsync)).Count);

            (HttpStatusCode adminGetStatus, string adminGetBody) = await SendGetAsync(client, adminGetRoute, CreateToken("ADMINISTRADOR", "10"));
            Assert.Equal(HttpStatusCode.OK, adminGetStatus);
            using JsonDocument responseJson = JsonDocument.Parse(adminGetBody);
            Assert.True(responseJson.RootElement.GetProperty("success").GetBoolean());
            JsonElement item = Assert.Single(responseJson.RootElement.GetProperty("datos").EnumerateArray());
            Assert.Equal("FUNCTION", item.GetProperty("tipo").GetString());
            Assert.Equal("FN_AUTH_TEST", item.GetProperty("codigo").GetString());
            Assert.Equal(101L, item.GetProperty("versionId").GetInt64());
            Assert.Equal(3, stub.CallsTo(nameof(ICalculoConfiguracionService.ListarDependenciasPublicablesAsync)).Count);

            foreach (string kind in new[] { "FUNCTION", "PARAMETER", "CATALOG" })
            {
                string usageRoute = $"/api/matrices-riesgos/configuracion-calculo/recursos/{kind}/101/usos";
                (HttpStatusCode usageUnauthenticated, _) = await SendGetAsync(client, usageRoute, token: null);
                Assert.Equal(HttpStatusCode.Unauthorized, usageUnauthenticated);
                (HttpStatusCode usageAnalyst, _) = await SendGetAsync(client, usageRoute, CreateToken("ANALISTA", "10"));
                Assert.Equal(HttpStatusCode.OK, usageAnalyst);
                (HttpStatusCode usageWrongModule, _) = await SendGetAsync(client, usageRoute, CreateToken("ADMINISTRADOR", "9"));
                Assert.Equal(HttpStatusCode.Forbidden, usageWrongModule);
                (HttpStatusCode usageStatus, string usageBody) = await SendGetAsync(client, usageRoute, CreateToken("ADMINISTRADOR", "10"));
                Assert.Equal(HttpStatusCode.OK, usageStatus);
                using JsonDocument usageJson = JsonDocument.Parse(usageBody);
                Assert.True(usageJson.RootElement.GetProperty("success").GetBoolean());
                Assert.Equal("FN_CONSUMER", Assert.Single(usageJson.RootElement.GetProperty("datos").EnumerateArray()).GetProperty("consumidorCodigo").GetString());
            }

            (HttpStatusCode invalidUsageStatus, _) = await SendGetAsync(client, "/api/matrices-riesgos/configuracion-calculo/recursos/UNKNOWN/101/usos", CreateToken("ADMINISTRADOR", "10"));
            Assert.Equal(HttpStatusCode.BadRequest, invalidUsageStatus);
            foreach (long invalidId in new[] { 0L, -1L })
            {
                (HttpStatusCode invalidIdStatus, _) = await SendGetAsync(
                    client,
                    $"/api/matrices-riesgos/configuracion-calculo/recursos/FUNCTION/{invalidId}/usos",
                    CreateToken("ADMINISTRADOR", "10"));
                Assert.Equal(HttpStatusCode.BadRequest, invalidIdStatus);
            }

            // Analyst and administrator reads are both allowed inside module 10;
            // invalid type and identifiers still reach service contract validation.
            Assert.Equal(9, stub.CallsTo(nameof(ICalculoConfiguracionService.ListarRecursoUsagesAsync)).Count);
        }
    }

    [Fact]
    public async Task VersionTransitions_UseModuleForOrdinaryStatesAndReserveApprovalAndPublicationForAdmin()
    {
        (WebApplication app, InterfaceStub stub) = await StartTestApplicationAsync();
        await using (app)
        {
            using var client = new HttpClient { BaseAddress = GetAddress(app) };
            var versionRoutes = new (string Route, string ServiceMethod, string ActionMethod)[]
            {
                ("/api/matrices-riesgos/configuracion-calculo/formula-versiones/61/estado",
                    nameof(ICalculoConfiguracionService.CambiarEstadoFormulaVersionAsync), nameof(CalculoConfiguracionController.CambiarEstadoFormulaVersion)),
                ("/api/matrices-riesgos/configuracion-calculo/funcion-versiones/61/estado",
                    nameof(ICalculoConfiguracionService.CambiarEstadoFuncionVersionAsync), nameof(CalculoConfiguracionController.CambiarEstadoFuncionVersion)),
                ("/api/matrices-riesgos/configuracion-calculo/parametro-versiones/61/estado",
                    nameof(ICalculoConfiguracionService.CambiarEstadoParametroVersionAsync), nameof(CalculoConfiguracionController.CambiarEstadoParametroVersion))
            };

            foreach (var versionRoute in versionRoutes)
            {
                MethodInfo action = typeof(CalculoConfiguracionController).GetMethod(versionRoute.ActionMethod)!;
                Assert.NotNull(action.GetCustomAttribute<AuditRequiredAttribute>());
                Assert.Null(action.GetCustomAttribute<AuthorizeAttribute>()?.Roles);

                stub.On(versionRoute.ServiceMethod, arguments =>
                {
                    Assert.Equal(61L, Assert.IsType<long>(arguments[0]));
                    CambiarEstadoConfiguracionDto request = Assert.IsType<CambiarEstadoConfiguracionDto>(arguments[1]);
                    Assert.Contains(request.Estado, new[] { "IN_REVIEW", "DRAFT", "APPROVED" });
                    Assert.Equal(27L, Assert.IsType<long>(arguments[2]));
                    return Task.FromResult(ServiceResult.Ok("Transición ordinaria aceptada por el servicio de prueba."));
                });

                foreach (string role in TestRoles)
                {
                    string token = CreateToken(role, "10");
                    foreach (string state in new[] { "IN_REVIEW", "DRAFT" })
                        Assert.Equal(HttpStatusCode.OK, await SendStateAsync(client, versionRoute.Route, token, state));

                    if (role == "ADMINISTRADOR")
                    {
                        Assert.Equal(HttpStatusCode.OK, await SendStateAsync(client, versionRoute.Route, token, "APPROVED"));
                        Assert.Equal(HttpStatusCode.BadRequest, await SendStateAsync(client, versionRoute.Route, token, "PUBLISHED"));
                    }
                    else
                    {
                        Assert.Equal(HttpStatusCode.Forbidden, await SendStateAsync(client, versionRoute.Route, token, "APPROVED"));
                        Assert.Equal(HttpStatusCode.Forbidden, await SendStateAsync(client, versionRoute.Route, token, "PUBLISHED"));
                    }
                }

                Assert.Equal(7, stub.CallsTo(versionRoute.ServiceMethod).Count);
            }
        }
    }

    private static async Task<(WebApplication App, InterfaceStub Stub)> StartTestApplicationAsync()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services
            .AddControllers()
            .AddApplicationPart(typeof(CalculoConfiguracionController).Assembly);
        builder.Services.AddSingleton<ICurrentUserAuthorizationStore, CalculoCurrentAuthorizationStore>();
        ICalculoConfiguracionService serviceProxy = InterfaceStub.Create<ICalculoConfiguracionService>(out InterfaceStub stub);
        stub.On(
            nameof(ICalculoConfiguracionService.ListarDependenciasPublicablesAsync),
            _ => Task.FromResult(ServiceResult<IReadOnlyList<DependenciaRecursoCalculoDto>>.Ok(
                new[]
                {
                    new DependenciaRecursoCalculoDto
                    {
                        Tipo = "FUNCTION",
                        Codigo = "FN_AUTH_TEST",
                        VersionId = 101,
                        Version = 1,
                        Hash = new string('a', 64)
                    }
                },
                "Dependencias publicables de prueba.")));
        stub.On(
            nameof(ICalculoConfiguracionService.ListarRecursoUsagesAsync),
            arguments =>
            {
                string kind = Assert.IsType<string>(arguments[0]).Trim().ToUpperInvariant();
                long id = Assert.IsType<long>(arguments[1]);
                if (id <= 0 || kind is not ("FUNCTION" or "PARAMETER" or "CATALOG"))
                    return Task.FromResult(ServiceResult<IReadOnlyList<RecursoCalculoUsoDto>>.BadRequest("El tipo o ID del recurso no es válido."));

                return Task.FromResult(ServiceResult<IReadOnlyList<RecursoCalculoUsoDto>>.Ok(
                    new[]
                    {
                        new RecursoCalculoUsoDto
                        {
                            PublicacionId = 501,
                            ConsumidorTipo = "FORMULA",
                            ConsumidorVersionId = 601,
                            ConsumidorCodigo = "FN_CONSUMER",
                            ConsumidorVersion = 1,
                            ConsumidorHash = new string('b', 64),
                            TipoRelacion = "PIN_DURABLE"
                        }
                    },
                    "Usos durables de prueba."));
            });
        builder.Services.AddSingleton<ICalculoConfiguracionService>(serviceProxy);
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
        string address = Assert.Single(server.Features.Get<IServerAddressesFeature>()!.Addresses);
        return new Uri(address);
    }

    private static async Task<HttpStatusCode> SendAsync(HttpClient client, string method, string route, string? token)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), route);
        request.Content = new StringContent("{invalid-json", Encoding.UTF8, "application/json");
        if (token is not null)
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        using HttpResponseMessage response = await client.SendAsync(request);
        return response.StatusCode;
    }

    private static async Task<HttpStatusCode> SendStateAsync(HttpClient client, string route, string token, string state)
    {
        using var request = new HttpRequestMessage(HttpMethod.Patch, route)
        {
            Content = new StringContent(
                JsonSerializer.Serialize(new CambiarEstadoConfiguracionDto { Estado = state, VersionRow = 1 }),
                Encoding.UTF8,
                "application/json")
        };
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        using HttpResponseMessage response = await client.SendAsync(request);
        return response.StatusCode;
    }

    private static async Task<(HttpStatusCode StatusCode, string Body)> SendGetAsync(HttpClient client, string route, string? token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, route);
        if (token is not null)
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        using HttpResponseMessage response = await client.SendAsync(request);
        string body = await response.Content.ReadAsStringAsync();
        return (response.StatusCode, body);
    }

    private static string CreateToken(string role, string? modules)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, UserIdForModules(modules).ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new(ClaimTypes.Role, role)
        };
        if (modules is not null)
            claims.Add(new Claim("modulos", modules));

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SigningSecret)),
            SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(Issuer, Audience, claims, DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddMinutes(5), credentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static long UserIdForModules(string? modules) => modules switch
    {
        "10" => 27,
        "9" => 28,
        null => 29,
        _ => 30
    };

    private sealed class CalculoCurrentAuthorizationStore : ICurrentUserAuthorizationStore
    {
        private static readonly IReadOnlyDictionary<long, CurrentUserAuthorizationSnapshot> Snapshots =
            new Dictionary<long, CurrentUserAuthorizationSnapshot>
            {
                [27] = new(true, new[] { 10 }),
                [28] = new(true, new[] { 9 }),
                [29] = new(true, Array.Empty<int>()),
                [30] = new(true, Array.Empty<int>())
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
        Assert.NotNull(field);
        return Assert.IsType<HashSet<int>>(field!.GetValue(attribute)).Order().ToArray();
    }

    private static string BuildRoute(string? actionTemplate)
    {
        string controllerTemplate = typeof(CalculoConfiguracionController).GetCustomAttribute<RouteAttribute>()!.Template!;
        string action = System.Text.RegularExpressions.Regex.Replace(actionTemplate ?? string.Empty, "\\{[^}]+\\}", "1");
        return $"/{controllerTemplate}/{action}";
    }
}
