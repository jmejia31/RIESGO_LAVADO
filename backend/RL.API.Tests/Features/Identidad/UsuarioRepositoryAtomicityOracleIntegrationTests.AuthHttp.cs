using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using Oracle.ManagedDataAccess.Client;
using RL.API.Features.Auditoria.Persistence;
using RL.API.Features.Configuracion.Persistence;
using RL.API.Features.Identidad;
using RL.API.Features.Identidad.Application;
using RL.API.Features.Identidad.Contracts;
using RL.API.Features.Identidad.Integrations.ActiveDirectory;
using RL.API.Features.Identidad.Integrations.Email;
using RL.API.Features.Identidad.Persistence;
using RL.API.Infrastructure.Database;
using RL.API.Infrastructure.RateLimiting;
using RL.API.Tests.Support;
using Xunit;

namespace RL.API.Tests.Features.Identidad;

public sealed partial class UsuarioRepositoryAtomicityOracleIntegrationTests
{
    private const string RefreshCookieName = "RL-RefreshToken";

    [F61AuthOracleRequiredFact]
    [Trait("Category", "P0FOracleIntegration")]
    public async Task AuthHttpEnforcesCsrfRotatesAndRevokesInDisposableOracleXe()
    {
        string connectionString = OracleTestDatabaseProfile.RequireLocalXeConnection(
            Environment.GetEnvironmentVariable("P0F_ORACLE_CONNECTION_STRING"));
        ValidarDestinoDisposableXe(connectionString);
        await using var connection = new OracleConnection(connectionString);
        await connection.OpenAsync();
        foreach (string table in new[] { "RL_USUARIOS", "RL_ROLES", "RL_DOMINIO", "RL_AUDITORIA" })
            Assert.False(await TableExistsAsync(connection, table), "Requires a clean disposable identity schema.");
        Assert.False(await SequenceExistsAsync(connection, "SEQ_RL_AUDITORIA"));

        Fixture fixture = await EnsureFixtureAsync(connection);
        var created = new Stack<string>();
        string email = $"f61-{Guid.NewGuid():N}@example.invalid";
        string password = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        try
        {
            await CreateAuthObjectAsync("TABLE RL_ROLES (ROL_ID NUMBER PRIMARY KEY, ROL_NOMBRE VARCHAR2(50), ROL_DESCRIPCION VARCHAR2(200))", "TABLE RL_ROLES PURGE");
            await CreateAuthObjectAsync("TABLE RL_DOMINIO (DOM_ID NUMBER PRIMARY KEY, DOM_NOMBRE VARCHAR2(100))", "TABLE RL_DOMINIO PURGE");
            await CreateAuthObjectAsync("TABLE RL_AUDITORIA (AUD_ID NUMBER PRIMARY KEY, AUD_TABLA VARCHAR2(50), AUD_REGISTRO_ID VARCHAR2(50), AUD_ACCION VARCHAR2(10), AUD_DATOS_ANT CLOB, AUD_DATOS_NVO CLOB, AUD_USR_ID NUMBER, AUD_USR_EMAIL VARCHAR2(150), AUD_IP VARCHAR2(45), AUD_FECHA DATE, AUD_MODULO VARCHAR2(50))", "TABLE RL_AUDITORIA PURGE");
            await CreateAuthObjectAsync("SEQUENCE SEQ_RL_AUDITORIA", "SEQUENCE SEQ_RL_AUDITORIA");
            await ExecuteAsync(connection, "ALTER TABLE RL_USUARIOS ADD (USR_INTENTOS_FALLIDOS NUMBER DEFAULT 0, USR_FECHA_BLOQUEO DATE)");
            await ExecuteAsync(connection, "INSERT INTO RL_ROLES (ROL_ID, ROL_NOMBRE) VALUES (:role, 'ANALISTA')", ("role", fixture.RoleId));

            var repository = new UsuarioRepository(new OracleDbContext(connectionString));
            long userId = await repository.CrearAsync(new CrearUsuarioDto
            {
                Nombre = "QA",
                Apellido = "Sintética",
                Email = email,
                RolId = fixture.RoleId,
                EsUsuarioDominio = 0
            }, BCrypt.Net.BCrypt.HashPassword(password), "BCRYPT");
            // This fixture represents a previously activated local QA account.
            await ExecuteAsync(connection,
                "UPDATE RL_USUARIOS SET USR_DEBE_CAMBIAR_PASS=0, USR_FECHA_CLAVE_TEMP=NULL WHERE USR_ID=:id",
                ("id", userId));

            await using var app = CreateAuthHost(connectionString);
            await app.StartAsync();
            var origin = new Uri(app.Urls.Single());
            var cookies = new CookieContainer();
            using var client = new HttpClient(new HttpClientHandler { CookieContainer = cookies }) { BaseAddress = origin };
            using var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
            using var session = await login.Content.ReadFromJsonAsync<JsonDocument>();
            string access = session!.RootElement.GetProperty("datos").GetProperty("accessToken").GetString()!;
            using var profile = new HttpRequestMessage(HttpMethod.Get, "/api/auth/perfil");
            profile.Headers.Authorization = new AuthenticationHeaderValue("Bearer", access);
            using var authenticatedProfile = await client.SendAsync(profile);
            Assert.Equal(HttpStatusCode.OK, authenticatedProfile.StatusCode);

            var authPath = new Uri(origin, "/api/auth/");
            string Csrf() => cookies.GetCookies(authPath)["XSRF-TOKEN"]!.Value;
            Task<HttpResponseMessage> PostAsync(string action, string? csrf) => SendAuthRequestAsync(client, action, csrf);
            var refreshCookie = cookies.GetCookies(authPath)[RefreshCookieName];
            Assert.True(refreshCookie?.HttpOnly);
            Assert.True(login.Headers.GetValues("Set-Cookie").Any(value =>
                value.StartsWith(RefreshCookieName + "=", StringComparison.Ordinal) &&
                value.Contains("samesite=strict", StringComparison.OrdinalIgnoreCase)),
                "The refresh cookie must use SameSite=Strict.");

            using var csrfMissing = await PostAsync("logout", null);
            using var csrfInvalid = await PostAsync("refresh", "invalid-fixture-csrf");
            Assert.Equal(HttpStatusCode.BadRequest, csrfMissing.StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, csrfInvalid.StatusCode);

            string initialCsrf = Csrf();
            var refresh = await Task.WhenAll(PostAsync("refresh", initialCsrf), PostAsync("refresh", initialCsrf));
            var statuses = refresh.Select(response => response.StatusCode).Order().ToArray();
            foreach (var response in refresh)
                response.Dispose();
            Assert.Equal(HttpStatusCode.OK, statuses[0]);
            Assert.Contains(statuses[1], new[] { HttpStatusCode.OK, HttpStatusCode.Unauthorized });
            Assert.Equal(1, await ScalarAsync(connection,
                "SELECT COUNT(*) FROM RL_REFRESH_TOKENS WHERE RFT_USR_ID=:id AND RFT_REVOCADO=0", ("id", userId)));

            string finalCsrf = Csrf();
            var priorCookies = new CookieContainer();
            foreach (Cookie cookie in cookies.GetCookies(authPath))
                priorCookies.Add(authPath, cookie);
            using var prior = new HttpClient(new HttpClientHandler { CookieContainer = priorCookies }) { BaseAddress = origin };
            using var logout = await PostAsync("logout", finalCsrf);
            Assert.Equal(HttpStatusCode.OK, logout.StatusCode);
            using var logoutBody = await logout.Content.ReadFromJsonAsync<JsonDocument>();
            Assert.True(logoutBody!.RootElement.GetProperty("revocadaEnServidor").GetBoolean());
            Assert.True(cookies.GetCookies(authPath)[RefreshCookieName] is null, "The refresh cookie must be cleared.");
            Assert.True(cookies.GetCookies(authPath)["XSRF-TOKEN"] is null, "The XSRF request cookie must be cleared.");
            Assert.True(cookies.GetCookies(authPath)["RL-Antiforgery"] is null, "The antiforgery cookie must be cleared.");
            Assert.Equal(0, await ScalarAsync(connection,
                "SELECT COUNT(*) FROM RL_REFRESH_TOKENS WHERE RFT_USR_ID=:id AND RFT_REVOCADO=0", ("id", userId)));

            using var rejected = await SendAuthRequestAsync(prior, "refresh", finalCsrf);
            Assert.Equal(HttpStatusCode.Unauthorized, rejected.StatusCode);
            using var duplicateLogout = await SendAuthRequestAsync(prior, "logout", finalCsrf);
            Assert.Equal(HttpStatusCode.OK, duplicateLogout.StatusCode);
            using var duplicateBody = await duplicateLogout.Content.ReadFromJsonAsync<JsonDocument>();
            Assert.False(duplicateBody!.RootElement.GetProperty("revocadaEnServidor").GetBoolean());
            Assert.Equal(1, await ScalarAsync(connection,
                "SELECT COUNT(*) FROM RL_AUDITORIA WHERE AUD_USR_ID=:id AND AUD_ACCION='LOGOUT'", ("id", userId)));

            using var newLogin = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
            Assert.Equal(HttpStatusCode.OK, newLogin.StatusCode);
            using var renewed = await PostAsync("refresh", Csrf());
            Assert.Equal(HttpStatusCode.OK, renewed.StatusCode);
            string refreshCodes = string.Join(',', statuses.Select(status => (int)status));
            Console.WriteLine(
                $"F61_HTTP_LOGIN=200 PROFILE=200 CSRF_MISSING=400 CSRF_INVALID=400 REFRESH_CONCURRENT={refreshCodes} " +
                "LOGOUT=200 COOKIES_CLEARED=3 ACTIVE_AFTER_LOGOUT=0 REVOKED_REFRESH=401 " +
                "EFFECTIVE_LOGOUT_AUDITS=1 NEW_LOGIN=200 NEW_REFRESH=200");
        }
        finally
        {
            await DeleteUserByEmailAsync(connection, email);
            while (created.TryPop(out string? statement))
                await ExecuteAsync(connection, statement);
            if (fixture.CreatedModuleId.HasValue)
                await ExecuteAsync(connection, "DELETE FROM RL_MODULOS WHERE MOD_ID = :id", ("id", fixture.CreatedModuleId.Value));
            await DropFixtureObjectsAsync(connection, fixture);
        }

        async Task CreateAuthObjectAsync(string create, string drop)
        {
            await ExecuteAsync(connection, "CREATE " + create);
            created.Push("DROP " + drop);
        }
    }

    private static WebApplication CreateAuthHost(string connectionString)
    {
        const string issuer = "riesgo-sintetico-f61";
        const string audience = "riesgo-sintetico-f61";
        var signingKey = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = Environments.Development });
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:SecretKey"] = signingKey,
            ["Jwt:Issuer"] = issuer,
            ["Jwt:Audience"] = audience
        });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddControllersWithViews()
            .ConfigureApplicationPartManager(manager =>
                manager.ApplicationParts.Add(new AssemblyPart(typeof(AuthController).Assembly)));
        builder.Services.AddAntiforgery(options =>
        {
            options.HeaderName = "X-XSRF-TOKEN";
            options.Cookie.Name = "RL-Antiforgery";
            options.Cookie.Path = "/api/auth";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Strict;
        });
        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
        {
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                ValidIssuer = issuer,
                ValidAudience = audience,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
                ClockSkew = TimeSpan.Zero
            };
        });
        builder.Services.AddApplicationRateLimiting(builder.Configuration);
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddSingleton(new OracleDbContext(connectionString));
        builder.Services.AddScoped<IUsuarioRepository, UsuarioRepository>();
        builder.Services.AddScoped<IAuditoriaRepository, AuditoriaRepository>();
        builder.Services.AddScoped<IConfiguracionRepository, ConfiguracionRepository>();
        builder.Services.AddScoped<IActivoDirectorioService, ActiveDirectorioService>();
        builder.Services.AddScoped<IEmailService, EmailService>();
        builder.Services.AddScoped<IAuthService, AuthService>();
        var app = builder.Build();
        app.Use(async (context, next) =>
        {
            try { await next(context); }
            catch (Exception error)
            {
                string code = error is OracleException oracle ? $" ORACLE_CODE={oracle.Number}" : string.Empty;
                Console.WriteLine($"F61_HTTP_EXCEPTION path={context.Request.Path} type={error.GetType().Name} method={error.TargetSite?.Name}{code}");
                throw;
            }
        });
        app.UseAuthentication();
        app.UseRateLimiter();
        app.UseAuthorization();
        app.MapControllers();
        return app;
    }

    private static async Task<HttpResponseMessage> SendAuthRequestAsync(HttpClient client, string action, string? csrf)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/" + action);
        if (csrf is not null)
            request.Headers.Add("X-XSRF-TOKEN", csrf);
        return await client.SendAsync(request);
    }
}

[AttributeUsage(AttributeTargets.Method)]
public sealed class F61AuthOracleRequiredFactAttribute : FactAttribute
{
    public F61AuthOracleRequiredFactAttribute()
    {
        if (!string.Equals(Environment.GetEnvironmentVariable("RL_F61_AUTH_XE_REQUIRED"), "true", StringComparison.OrdinalIgnoreCase))
            Skip = "Requires the dedicated, clean Oracle XE identity fixture.";
    }
}
