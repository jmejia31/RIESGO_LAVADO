using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Reflection;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using RL.API.Features.Auditoria.Contracts;
using RL.API.Features.Auditoria.Persistence;
using RL.API.Features.Configuracion.Contracts;
using RL.API.Features.Configuracion.Persistence;
using RL.API.Features.Identidad;
using RL.API.Features.Identidad.Application;
using RL.API.Features.Identidad.Contracts;
using RL.API.Features.Identidad.Domain;
using RL.API.Features.Identidad.Integrations.ActiveDirectory;
using RL.API.Features.Identidad.Integrations.Email;
using RL.API.Features.Identidad.Persistence;
using RL.API.Core.Security;
using Xunit;

namespace RL.API.Tests.Features.Identidad;

public sealed class IdentidadModuleCharacterizationTests
{
    [Fact]
    public void AuthController_ConservaRutaAnonimosYAdministracionModuloDos()
    {
        var type = typeof(AuthController);
        var route = Assert.Single(type.GetCustomAttributes(typeof(RouteAttribute), true).Cast<RouteAttribute>());
        var login = type.GetMethod(nameof(AuthController.Login))!;
        var refresh = type.GetMethod(nameof(AuthController.Refresh))!;
        var recuperar = type.GetMethod(nameof(AuthController.RecuperarPassword))!;
        var perfil = type.GetMethod(nameof(AuthController.Perfil))!;
        var crear = type.GetMethod(nameof(AuthController.CrearUsuario))!;
        var listado = type.GetMethod(nameof(AuthController.ListarUsuariosPaginado))!;

        Assert.Equal("api/[controller]", route.Template);
        Assert.NotNull(login.GetCustomAttributes(typeof(AllowAnonymousAttribute), true).SingleOrDefault());
        Assert.NotNull(refresh.GetCustomAttributes(typeof(AllowAnonymousAttribute), true).SingleOrDefault());
        Assert.Empty(refresh.GetParameters());
        Assert.NotNull(refresh.GetCustomAttributes(typeof(ValidateAntiForgeryTokenAttribute), true).SingleOrDefault());
        Assert.NotNull(type.GetMethod(nameof(AuthController.Logout))!.GetCustomAttributes(typeof(ValidateAntiForgeryTokenAttribute), true).SingleOrDefault());
        Assert.NotNull(recuperar.GetCustomAttributes(typeof(AllowAnonymousAttribute), true).SingleOrDefault());
        Assert.NotNull(perfil.GetCustomAttributes(typeof(AuthorizeAttribute), true).SingleOrDefault());
        var listAuthorize = Assert.Single(listado.GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>());
        Assert.Null(listAuthorize.Roles);
        Assert.Equal(new[] { 2 }, ObtenerModulos(Assert.Single(listado.GetCustomAttributes(typeof(ModuloAuthorizeAttribute), true).Cast<ModuloAuthorizeAttribute>())));
        var crearAuthorize = Assert.Single(crear.GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>());
        Assert.Null(crearAuthorize.Roles);
        Assert.Equal(new[] { 2 }, ObtenerModulos(Assert.Single(crear.GetCustomAttributes(typeof(ModuloAuthorizeAttribute), true).Cast<ModuloAuthorizeAttribute>())));
        Assert.NotNull(crear.GetCustomAttributes(typeof(AuditRequiredAttribute), true).SingleOrDefault());
    }

    [Fact]
    public async Task AuthController_ListadoDevuelveLaProyeccionACompletaSinSecretos()
    {
        var expected = new UsuariosPaginadosDto
        {
            Pagina = 1,
            TamanoPagina = 25,
            TotalRegistros = 1,
            TotalPaginas = 1,
            Items =
            [
                new UsuarioInfoDto
                {
                    Id = 9123,
                    Nombre = "Ana",
                    Apellido = "Pérez",
                    Email = "ana@example.invalid",
                    Rol = SystemRoles.Supervisor,
                    RolId = 2,
                    EsUsuarioDominio = 1,
                    UsuarioDominio = "ana.perez",
                    Dominio = "IHSS",
                    DominioId = 7,
                    Dni = "0000000000000",
                    ModulosIds = [2, 5],
                    DebeCambiarPassword = false
                }
            ]
        };
        var controller = CrearController(new AuthServiceFake { UsuariosListado = expected }, new ActivoDirectorioServiceFake());

        var result = Assert.IsType<OkObjectResult>(await controller.ListarUsuariosPaginado(new ConsultaUsuariosPaginadaDto()));
        var json = Newtonsoft.Json.JsonConvert.SerializeObject(result.Value);

        Assert.Contains("ana@example.invalid", json, StringComparison.Ordinal);
        Assert.Contains("0000000000000", json, StringComparison.Ordinal);
        Assert.Contains("ana.perez", json, StringComparison.Ordinal);
        Assert.Contains("\"modulosIds\":[2,5]", json, StringComparison.Ordinal);
        Assert.DoesNotContain("passwordHash", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("passwordSalt", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("refreshToken", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("secret", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void AuthController_MutacionesDeUsuariosMantienenGatesPrivilegiadosYAuditoria()
    {
        foreach (string methodName in new[]
        {
            nameof(AuthController.CrearUsuario),
            nameof(AuthController.ActualizarUsuario),
            nameof(AuthController.CambiarEstadoUsuario),
            nameof(AuthController.ValidarDominio)
        })
        {
            var method = typeof(AuthController).GetMethod(methodName)!;
            var authorize = Assert.Single(method.GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>());
            Assert.Null(authorize.Roles);
            Assert.Equal(new[] { 2 }, ObtenerModulos(Assert.Single(method.GetCustomAttributes(typeof(ModuloAuthorizeAttribute), true).Cast<ModuloAuthorizeAttribute>())));
            if (methodName != nameof(AuthController.ValidarDominio))
                Assert.NotNull(method.GetCustomAttributes(typeof(AuditRequiredAttribute), true).SingleOrDefault());
        }
    }

    [Fact]
    public void Perfil_ConservaClaimsPublicosYModulosNumericos()
    {
        var controller = CrearController(new AuthServiceFake(), new ActivoDirectorioServiceFake());
        controller.HttpContext.User = CrearUsuarioClaims();

        var result = Assert.IsType<OkObjectResult>(controller.Perfil());
        var json = JsonSerializer.Serialize(result.Value);

        Assert.Contains("\"uid\":\"uid-seguro\"", json, StringComparison.Ordinal);
        Assert.Contains("\"rol\":\"ADMINISTRADOR\"", json, StringComparison.Ordinal);
        Assert.Contains("\"modulosIds\":[2,5,9]", json, StringComparison.Ordinal);
        Assert.Contains("\"debeCambiarPassword\":true", json, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AuthService_LoginLocal_ConservaClaimsYVigenciaJwt()
    {
        var usuario = CrearUsuarioLocal("ClaveSegura123!");
        var repository = new UsuarioRepositoryFake { UsuarioPorLogin = usuario };
        var auditoria = new AuditoriaRepositoryFake();
        var service = CrearServicio(repository, auditoria, new ConfiguracionRepositoryFake());
        var inicio = DateTime.UtcNow;

        var response = await service.LoginAsync(new LoginRequestDto { Email = usuario.UsrEmail, Password = "ClaveSegura123!" }, "127.0.0.8");

        Assert.NotNull(response);
        var token = new JwtSecurityTokenHandler().ReadJwtToken(response.AccessToken);
        Assert.Equal("sgrla-tests", token.Issuer);
        Assert.Contains("sgrla-client", token.Audiences);
        Assert.Equal("2,5,9", token.Claims.Single(c => c.Type == "modulos").Value);
        Assert.Equal("1", token.Claims.Single(c => c.Type == "debe_cambiar_pass").Value);
        Assert.InRange(response.ExpiresAt, inicio.AddMinutes(29), inicio.AddMinutes(31));
        Assert.InRange(response.RefreshTokenExpiresAt, inicio.AddDays(4.9), inicio.AddDays(5.1));
        Assert.Equal(response.RefreshToken, repository.RefreshTokenGuardado);
        Assert.Equal(5d, repository.RefreshTokenExpirationDays);
        Assert.InRange(response.RefreshTokenExpiresAt, DateTime.UtcNow.AddDays(4.9), DateTime.UtcNow.AddDays(5.1));
        Assert.Contains(auditoria.Registros, item => item.Accion == "LOGIN" && item.DatosNuevos!.Contains("EXITOSO", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AuthService_LoginInvalido_IncrementaIntentosYAuditaSinEmitirToken()
    {
        var usuario = CrearUsuarioLocal("ClaveCorrecta123!");
        usuario.UsrIntentosFallidos = 1;
        var repository = new UsuarioRepositoryFake { UsuarioPorLogin = usuario };
        var auditoria = new AuditoriaRepositoryFake();
        var configuracion = new ConfiguracionRepositoryFake { Configuracion = new ConfigSistema { MaxIntentos = 5 } };
        var service = CrearServicio(repository, auditoria, configuracion);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.LoginAsync(new LoginRequestDto { Email = usuario.UsrEmail, Password = "Incorrecta" }, "127.0.0.9"));

        Assert.Contains("2 de 5", error.Message, StringComparison.Ordinal);
        Assert.Equal((2, null), repository.UltimoIntentoFallido);
        Assert.Null(repository.RefreshTokenGuardado);
        Assert.Contains(auditoria.Registros, item => item.Accion == "LOGIN" && item.DatosNuevos!.Contains("INTENTO_2_DE_5", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AuthController_Login_NoExponeDetallesDeInfraestructura()
    {
        var controller = CrearController(
            new AuthServiceFake { ExcepcionLogin = new InvalidOperationException("ORA-28000: la cuenta está bloqueada https://oracle.example/error") },
            new ActivoDirectorioServiceFake());

        var result = await controller.Login(new LoginRequestDto { Email = "ana@ihss.hn", Password = "ClaveSegura123!" });

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        var json = JsonSerializer.Serialize(badRequest.Value);
        using var documento = JsonDocument.Parse(json);
        Assert.DoesNotContain("ORA-28000", json, StringComparison.Ordinal);
        Assert.DoesNotContain("oracle.example", json, StringComparison.Ordinal);
        Assert.Contains("No fue posible iniciar sesión", documento.RootElement.GetProperty("mensaje").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AuthController_Login_EntregaRefreshSoloEnCookieHttpOnly()
    {
        var controller = CrearController(new AuthServiceFake
        {
            LoginResponse = CrearLoginResponse("access", "refresh")
        }, new ActivoDirectorioServiceFake());

        var result = await controller.Login(new LoginRequestDto { Email = "ana@ihss.hn", Password = "ClaveSegura123!" });

        var ok = Assert.IsType<OkObjectResult>(result);
        var json = JsonSerializer.Serialize(ok.Value);
        Assert.DoesNotContain("refresh", json, StringComparison.OrdinalIgnoreCase);
        var setCookie = Assert.Single(controller.Response.Headers.SetCookie.ToArray());
        Assert.Contains("RL-RefreshToken=refresh", setCookie, StringComparison.Ordinal);
        Assert.Contains("path=/api/auth", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("httponly", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("domain=", setCookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task AuthController_Login_EmiteRequestTokenAngularSeparadoYConPathRaiz()
    {
        var controller = CrearController(
            new AuthServiceFake { LoginResponse = CrearLoginResponse("access", "refresh") },
            new ActivoDirectorioServiceFake(),
            new AntiforgeryFake());

        await controller.Login(new LoginRequestDto { Email = "ana@ihss.hn", Password = "ClaveSegura123!" });

        var cookies = controller.Response.Headers.SetCookie.ToArray();
        var xsrf = cookies.Single(value => value!.StartsWith("XSRF-TOKEN=", StringComparison.Ordinal));
        var internalCookie = cookies.Single(value => value!.StartsWith("RL-Antiforgery=", StringComparison.Ordinal));
        Assert.Contains("XSRF-TOKEN=request-token", xsrf, StringComparison.Ordinal);
        Assert.Contains("path=/", xsrf, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("httponly", xsrf, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("httponly", internalCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/api/auth", internalCookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task AuthController_Login_RefreshCookieUsaVigenciaRefreshYNoAccessToken()
    {
        var response = CrearLoginResponse("access", "refresh");
        response.ExpiresAt = DateTime.UtcNow.AddMinutes(30);
        response.RefreshTokenExpiresAt = DateTime.UtcNow.AddDays(5);
        var controller = CrearController(
            new AuthServiceFake { LoginResponse = response },
            new ActivoDirectorioServiceFake());

        await controller.Login(new LoginRequestDto { Email = "ana@ihss.hn", Password = "ClaveSegura123!" });

        var refreshCookie = controller.Response.Headers.SetCookie
            .Single(value => value!.StartsWith("RL-RefreshToken=", StringComparison.Ordinal));
        var parsed = SetCookieHeaderValue.Parse(refreshCookie!);
        Assert.True(parsed.Expires.HasValue);
        Assert.InRange(parsed.Expires!.Value, DateTimeOffset.UtcNow.AddDays(4.9), DateTimeOffset.UtcNow.AddDays(5.1));
        Assert.True(parsed.Expires > DateTimeOffset.UtcNow.AddHours(1));
    }

    [Fact]
    public async Task AuthController_Refresh_RenuevaRequestTokenHastaVigenciaDelRefresh()
    {
        var response = CrearLoginResponse("access-renovado", "refresh-renovado");
        response.RefreshTokenExpiresAt = DateTime.UtcNow.AddDays(5);
        var antiforgery = new AntiforgeryFake();
        var controller = CrearController(
            new AuthServiceFake { RefreshResponse = response },
            new ActivoDirectorioServiceFake(),
            antiforgery);
        controller.HttpContext.Request.Headers.Cookie = "RL-RefreshToken=refresh-anterior";

        var result = await controller.Refresh();

        Assert.IsType<OkObjectResult>(result);
        Assert.Equal(1, antiforgery.GetAndStoreTokensCalls);
        var xsrf = controller.Response.Headers.SetCookie
            .Single(value => value!.StartsWith("XSRF-TOKEN=", StringComparison.Ordinal));
        var parsed = SetCookieHeaderValue.Parse(xsrf!);
        Assert.True(parsed.Expires > DateTimeOffset.UtcNow.AddDays(4.9));
    }

    [Fact]
    public async Task AuthController_Logout_RevocaLaSesionYExponeResultadoReal()
    {
        var auth = new AuthServiceFake { LogoutResult = true };
        var controller = CrearController(auth, new ActivoDirectorioServiceFake());
        controller.HttpContext.Request.Headers.Cookie = "RL-RefreshToken=refresh-activo";

        var result = await controller.Logout();

        var ok = Assert.IsType<OkObjectResult>(result);
        var json = JsonSerializer.Serialize(ok.Value);
        Assert.Contains("\"revocadaEnServidor\":true", json, StringComparison.Ordinal);
        Assert.Equal("refresh-activo", auth.LogoutToken);
        Assert.Contains(controller.Response.Headers.SetCookie.ToArray(), cookie => cookie!.StartsWith("RL-RefreshToken=;", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AuthService_Logout_NoConfirmaRevocacionSiLaActualizacionNoAfectaLaFila()
    {
        var repository = new UsuarioRepositoryFake
        {
            UsuarioIdPorRefreshToken = 27,
            RevocationSucceeds = false
        };
        var auditoria = new AuditoriaRepositoryFake();
        var service = CrearServicio(repository, auditoria, new ConfiguracionRepositoryFake());

        var result = await service.LogoutAsync("refresh-concurrente");

        Assert.False(result);
        Assert.Empty(repository.TokensRevocados);
        Assert.DoesNotContain(auditoria.Registros, item => item.Accion == "LOGOUT");
    }

    [Fact]
    public async Task AuthService_RefreshReconstruyeRolYModulosVigentesEnJwtSinRelogin()
    {
        var usuario = new Usuario
        {
            UsrId = 27,
            UsrNombre = "Javier",
            UsrApellido = "QA",
            UsrEmail = "javier.qa@example.invalid",
            UsrRolId = 3,
            Rol = new Rol { RolId = 3, RolNombre = SystemRoles.Analista },
            UsrActivo = true,
            ModulosIds = [2]
        };
        var repository = new UsuarioRepositoryFake
        {
            UsuarioPorId = usuario,
            UsuarioIdPorRefreshToken = 27,
            RefreshTokenValido = "r1"
        };
        var service = CrearServicio(repository, new AuditoriaRepositoryFake(), new ConfiguracionRepositoryFake());

        // Simular cambio realizado por otra sesión ADMINISTRADOR: ANALISTA -> SUPERVISOR y alta de módulo 10
        usuario.UsrRolId = 2;
        usuario.Rol = new Rol { RolId = 2, RolNombre = SystemRoles.Supervisor };
        usuario.ModulosIds = [2, 10];

        var refreshed = await service.RefreshTokenAsync("r1", "127.0.0.1");
        Assert.NotNull(refreshed);
        var handler = new JwtSecurityTokenHandler();
        var jwt1 = handler.ReadJwtToken(refreshed!.AccessToken);
        Assert.Equal(SystemRoles.Supervisor, jwt1.Claims.First(c => c.Type == ClaimTypes.Role).Value);
        Assert.Equal("2", jwt1.Claims.First(c => c.Type == "rol_id").Value);
        Assert.Equal("2,10", jwt1.Claims.First(c => c.Type == "modulos").Value);

        // Revocación de módulo 2 (o desactivación global): el siguiente refresh ya no incluye 2
        usuario.ModulosIds = [10];
        var refreshed2 = await service.RefreshTokenAsync("r1", "127.0.0.1");
        Assert.NotNull(refreshed2);
        var jwt2 = handler.ReadJwtToken(refreshed2!.AccessToken);
        Assert.Equal("10", jwt2.Claims.First(c => c.Type == "modulos").Value);
    }

    [Fact]
    public async Task AuthService_Logout_AuditaSoloCuandoLaRevocacionAfectaLaFila()
    {
        var repository = new UsuarioRepositoryFake
        {
            UsuarioIdPorRefreshToken = 27,
            RevocationSucceeds = true
        };
        var auditoria = new AuditoriaRepositoryFake();
        var service = CrearServicio(repository, auditoria, new ConfiguracionRepositoryFake());

        var result = await service.LogoutAsync("refresh-activo");

        Assert.True(result);
        Assert.Equal(new[] { "refresh-activo" }, repository.TokensRevocados);
        Assert.Contains(auditoria.Registros, item => item.Accion == "LOGOUT");
    }

    [Fact]
    public void AuthController_Antiforgery_EmiteRequestTokenSinExponerSesion()
    {
        var antiforgery = new AntiforgeryFake();
        var controller = CrearController(
            new AuthServiceFake(),
            new ActivoDirectorioServiceFake(),
            antiforgery);

        var result = controller.Antiforgery();

        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.Contains("success", JsonSerializer.Serialize(ok.Value), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(1, antiforgery.GetAndStoreTokensCalls);
        Assert.Contains(
            controller.Response.Headers.SetCookie.ToArray(),
            value => value!.StartsWith("XSRF-TOKEN=", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AuthController_RefreshRechazado_NoBorraCookiesDeOtraRotacion()
    {
        var controller = CrearController(
            new AuthServiceFake(),
            new ActivoDirectorioServiceFake());
        controller.HttpContext.Request.Headers.Cookie = "RL-RefreshToken=refresh-concurrente";

        var result = await controller.Refresh();

        Assert.IsType<UnauthorizedObjectResult>(result);
        Assert.Empty(controller.Response.Headers.SetCookie.ToString());
    }

    [Fact]
    public async Task AuthService_RefreshValido_RevocaYRotaToken()
    {
        const string tokenAnterior = "refresh-token-anterior";
        var usuario = CrearUsuarioLocal("ClaveSegura123!");
        var repository = new UsuarioRepositoryFake
        {
            UsuarioIdPorRefreshToken = usuario.UsrId,
            RefreshTokenValido = tokenAnterior,
            UsuarioPorId = usuario
        };
        var service = CrearServicio(repository, new AuditoriaRepositoryFake(), new ConfiguracionRepositoryFake());

        var response = await service.RefreshTokenAsync(tokenAnterior, "127.0.0.10");

        Assert.NotNull(response);
        Assert.Equal(new[] { tokenAnterior }, repository.TokensRevocados);
        Assert.Equal(response.RefreshToken, repository.RefreshTokenGuardado);
        Assert.Equal(5d, repository.RefreshTokenExpirationDays);
        Assert.NotEqual(tokenAnterior, response.RefreshToken);
        Assert.Equal(usuario.UsrId, response.Usuario.Id);
    }

    [Fact]
    public async Task AuthService_RefreshInexistente_NoRevocaNiGeneraToken()
    {
        var repository = new UsuarioRepositoryFake();
        var service = CrearServicio(repository, new AuditoriaRepositoryFake(), new ConfiguracionRepositoryFake());

        var response = await service.RefreshTokenAsync("token-inexistente", "127.0.0.11");

        Assert.Null(response);
        Assert.Empty(repository.TokensRevocados);
        Assert.Null(repository.RefreshTokenGuardado);
    }

    [Fact]
    public async Task RefreshRotationLossReturnsNoTokens()
    {
        const string tokenAnterior = "refresh-token-anterior";
        var usuario = CrearUsuarioLocal("ClaveSegura123!");
        var repository = new UsuarioRepositoryFake
        {
            UsuarioIdPorRefreshToken = usuario.UsrId,
            RefreshTokenValido = tokenAnterior,
            UsuarioPorId = usuario,
            RotationSucceeds = false
        };
        var service = CrearServicio(repository, new AuditoriaRepositoryFake(), new ConfiguracionRepositoryFake());

        var response = await service.RefreshTokenAsync(tokenAnterior, "127.0.0.13");

        Assert.Null(response);
        Assert.Empty(repository.TokensRevocados);
        Assert.Null(repository.RefreshTokenGuardado);
    }

    [Fact]
    public async Task TokenExpirationsUseInvariantCulture()
    {
        var originalCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("es-HN");
            var usuario = CrearUsuarioLocal("ClaveSegura123!");
            var repository = new UsuarioRepositoryFake { UsuarioPorLogin = usuario };
            var service = CrearServicio(
                repository,
                new AuditoriaRepositoryFake(),
                new ConfiguracionRepositoryFake(),
                accessTokenMinutes: "30.5",
                refreshTokenExpirationDays: "5.5");

            var inicio = DateTime.UtcNow;
            var response = await service.LoginAsync(
                new LoginRequestDto { Email = usuario.UsrEmail, Password = "ClaveSegura123!" },
                "127.0.0.14");

            Assert.NotNull(response);
            Assert.InRange(response.ExpiresAt, inicio.AddMinutes(29.5), inicio.AddMinutes(31.5));
            Assert.Equal(5.5d, repository.RefreshTokenExpirationDays);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    [Fact]
    public async Task AuthService_RefreshDeUsuarioInactivo_RevocaTokenSinRotarlo()
    {
        const string tokenAnterior = "refresh-token-inactivo";
        var usuario = CrearUsuarioLocal("ClaveSegura123!");
        usuario.UsrActivo = false;
        var repository = new UsuarioRepositoryFake
        {
            UsuarioIdPorRefreshToken = usuario.UsrId,
            RefreshTokenValido = tokenAnterior,
            UsuarioPorId = usuario
        };
        var service = CrearServicio(repository, new AuditoriaRepositoryFake(), new ConfiguracionRepositoryFake());

        var response = await service.RefreshTokenAsync(tokenAnterior, "127.0.0.12");

        Assert.Null(response);
        Assert.Equal(new[] { tokenAnterior }, repository.TokensRevocados);
        Assert.Null(repository.RefreshTokenGuardado);
    }

    private static AuthController CrearController(
        IAuthService auth,
        IActivoDirectorioService ad,
        IAntiforgery? antiforgery = null)
    {
        var controller = new AuthController(auth, ad, NullLogger<AuthController>.Instance, antiforgery)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        return controller;
    }

    private static LoginResponseDto CrearLoginResponse(string accessToken, string refreshToken) => new()
    {
        AccessToken = accessToken,
        RefreshToken = refreshToken,
        ExpiresAt = DateTime.UtcNow.AddDays(1),
        RefreshTokenExpiresAt = DateTime.UtcNow.AddDays(5),
        Usuario = new UsuarioInfoDto { Id = 27, Nombre = "Ana", Apellido = "Perez", Email = "ana@ihss.hn" }
    };

    private sealed class AntiforgeryFake : IAntiforgery
    {
        public int GetAndStoreTokensCalls { get; private set; }

        public AntiforgeryTokenSet GetAndStoreTokens(HttpContext httpContext)
        {
            GetAndStoreTokensCalls++;
            httpContext.Response.Cookies.Append("RL-Antiforgery", "cookie-token", new CookieOptions
            {
                HttpOnly = true,
                Path = "/api/auth",
                SameSite = Microsoft.AspNetCore.Http.SameSiteMode.Strict,
                Secure = true
            });
            return new("request-token", "cookie-token", "__RequestVerificationToken", "X-XSRF-TOKEN");
        }

        public AntiforgeryTokenSet GetTokens(HttpContext httpContext) =>
            new("request-token", "cookie-token", "__RequestVerificationToken", "X-XSRF-TOKEN");

        public Task<bool> IsRequestValidAsync(HttpContext httpContext) => Task.FromResult(true);
        public Task ValidateRequestAsync(HttpContext httpContext) => Task.CompletedTask;
        public void SetCookieTokenAndHeader(HttpContext httpContext) { }
    }

    private static AuthService CrearServicio(
        IUsuarioRepository usuarios,
        IAuditoriaRepository auditoria,
        IConfiguracionRepository configuracion,
        string accessTokenMinutes = "30",
        string refreshTokenExpirationDays = "5")
    {
        var values = new Dictionary<string, string?>
        {
            ["Jwt:SecretKey"] = "clave-de-prueba-segura-con-32-caracteres-minimo-2026",
            ["Jwt:Issuer"] = "sgrla-tests",
            ["Jwt:Audience"] = "sgrla-client",
            ["Jwt:AccessTokenExpirationMinutes"] = accessTokenMinutes,
            ["Jwt:RefreshTokenExpirationDays"] = refreshTokenExpirationDays
        };
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        return new AuthService(usuarios, auditoria, configuration, new ActivoDirectorioServiceFake(), configuracion, new EmailServiceFake());
    }

    private static ClaimsPrincipal CrearUsuarioClaims()
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, "27"),
            new Claim("uid", "uid-seguro"),
            new Claim(ClaimTypes.Name, "Ana Pérez"),
            new Claim(ClaimTypes.GivenName, "Ana"),
            new Claim(ClaimTypes.Surname, "Pérez"),
            new Claim(ClaimTypes.Email, "ana@ihss.hn"),
            new Claim(ClaimTypes.Role, "ADMINISTRADOR"),
            new Claim("rol_id", "1"),
            new Claim("es_dom", "0"),
            new Claim("modulos", "2, 5, invalido, 9"),
            new Claim("debe_cambiar_pass", "1")
        };
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "Test"));
    }

    private static Usuario CrearUsuarioLocal(string password) => new()
    {
        UsrId = 27,
        UsrNombre = "Ana",
        UsrApellido = "Pérez",
        UsrEmail = "ana@ihss.hn",
        UsrPasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
        UsrPasswordSalt = "BCRYPT",
        UsrRolId = 1,
        UsrActivo = true,
        EsUsuarioDominio = 0,
        UsrDebeCambiarPass = 1,
        ModulosIds = new List<int> { 2, 5, 9 },
        Rol = new Rol { RolId = 1, RolNombre = "ADMINISTRADOR", RolActivo = true }
    };

    private static int[] ObtenerModulos(ModuloAuthorizeAttribute attribute)
    {
        var field = typeof(ModuloAuthorizeAttribute).GetField("_moduloIds", BindingFlags.Instance | BindingFlags.NonPublic)!;
        return Assert.IsType<HashSet<int>>(field.GetValue(attribute)).OrderBy(id => id).ToArray();
    }

    private sealed class AuthServiceFake : IAuthService
    {
        public Exception? ExcepcionLogin { get; init; }
        public LoginResponseDto? LoginResponse { get; init; }
        public LoginResponseDto? RefreshResponse { get; init; }
        public bool LogoutResult { get; init; }
        public UsuariosPaginadosDto? UsuariosListado { get; init; }
        public string? LogoutToken { get; private set; }
        public Task<LoginResponseDto?> LoginAsync(LoginRequestDto dto, string ip)
        {
            if (ExcepcionLogin is not null) return Task.FromException<LoginResponseDto?>(ExcepcionLogin);
            return Task.FromResult(LoginResponse);
        }
        public Task<LoginResponseDto?> RefreshTokenAsync(string refreshToken, string ip) => Task.FromResult(RefreshResponse);
        public Task<bool> LogoutAsync(string refreshToken) { LogoutToken = refreshToken; return Task.FromResult(LogoutResult); }
        public Task<bool> CambiarPasswordAsync(long usrId, CambiarPasswordDto dto) => Task.FromResult(false);
        public Task<UsuarioInfoDto?> CrearUsuarioAsync(CrearUsuarioDto dto, long creadoPor) => Task.FromResult<UsuarioInfoDto?>(null);
        public Task<bool> ActualizarUsuarioAsync(string uid, ActualizarUsuarioDto dto, long actualizadoPor) => Task.FromResult(false);
        public Task<UsuariosPaginadosDto> ListarUsuariosPaginadoAsync(ConsultaUsuariosPaginadaDto dto) => Task.FromResult(UsuariosListado ?? new UsuariosPaginadosDto { Pagina = 1, TamanoPagina = dto.TamanoPagina, TotalRegistros = 0, TotalPaginas = 0 });
        public Task<bool> ActualizarEstadoUsuarioAsync(string uid, bool activo, long actualizadoPor) => Task.FromResult(false);
        public Task<bool> RecuperarPasswordAsync(string email) => Task.FromResult(false);
    }

    private sealed class UsuarioRepositoryFake : IUsuarioRepository
    {
        public Usuario? UsuarioPorLogin { get; init; }
        public Usuario? UsuarioPorId { get; init; }
        public long? UsuarioIdPorRefreshToken { get; init; }
        public string? RefreshTokenValido { get; init; }
        public string? RefreshTokenGuardado { get; private set; }
        public double RefreshTokenExpirationDays { get; private set; }
        public bool RotationSucceeds { get; init; } = true;
        public bool RevocationSucceeds { get; init; } = true;
        public (int Intentos, DateTime? Bloqueo)? UltimoIntentoFallido { get; private set; }
        public List<string> TokensRevocados { get; } = new();

        public Task<Usuario?> ObtenerPorEmailAsync(string email) => Task.FromResult<Usuario?>(null);
        public Task<Usuario?> ObtenerPorLoginAsync(string identifier) => Task.FromResult(UsuarioPorLogin);
        public Task<Usuario?> ObtenerPorIdAsync(long id) => Task.FromResult(UsuarioPorId);
        public Task<long> CrearAsync(CrearUsuarioDto dto, string hash, string salt) => Task.FromResult(0L);
        public Task<bool> ActualizarPasswordAsync(long usrId, string hash, string salt) => Task.FromResult(false);
        public Task<bool> ForzarCambioPasswordAsync(long usrId, string hash, string salt) => Task.FromResult(false);
        public Task<long?> BuscarUsuarioIdPorRefreshTokenAsync(string token) => Task.FromResult(UsuarioIdPorRefreshToken);
        public Task<string?> ObtenerRefreshTokenAsync(long usrId, string token) => Task.FromResult(token == RefreshTokenValido ? token : null);
        public Task GuardarRefreshTokenAsync(long usrId, string token, double expirationDays, string? ip) { RefreshTokenGuardado = token; RefreshTokenExpirationDays = expirationDays; return Task.CompletedTask; }
        public Task<bool> RotarRefreshTokenAsync(long usrId, string tokenActual, string tokenNuevo, double expirationDays, string? ip)
        {
            if (!RotationSucceeds) return Task.FromResult(false);
            TokensRevocados.Add(tokenActual);
            RefreshTokenGuardado = tokenNuevo;
            RefreshTokenExpirationDays = expirationDays;
            return Task.FromResult(true);
        }
        public Task<bool> RevocarRefreshTokenAsync(string token)
        {
            if (!RevocationSucceeds) return Task.FromResult(false);
            TokensRevocados.Add(token);
            return Task.FromResult(true);
        }
        public Task RevocarTodosTokensAsync(long usrId) => Task.CompletedTask;
        public Task<UsuariosPaginadosDto> ListarPaginadoAsync(ConsultaUsuariosPaginadaDto dto) => Task.FromResult(new UsuariosPaginadosDto { Pagina = 1, TamanoPagina = dto.TamanoPagina, TotalRegistros = 0, TotalPaginas = 0 });
        public Task<bool> ActualizarAsync(long id, ActualizarUsuarioDto dto, string? hash, string? salt) => Task.FromResult(false);
        public Task<bool> ActualizarEstadoAsync(long id, bool activo) => Task.FromResult(false);
        public Task<List<int>> ObtenerModulosIdsPorUsuarioAsync(long usrId) => Task.FromResult(new List<int>());
        public Task<List<int>> ObtenerModulosActivosIdsPorUsuarioAsync(long usrId) => Task.FromResult(UsuarioPorId?.ModulosIds ?? UsuarioPorLogin?.ModulosIds ?? new List<int>());
        public Task RegistrarIntentoFallidoAsync(long usrId, int nuevosIntentos, DateTime? fechaBloqueo) { UltimoIntentoFallido = (nuevosIntentos, fechaBloqueo); return Task.CompletedTask; }
        public Task RestablecerIntentosAsync(long usrId) => Task.CompletedTask;
    }

    private sealed class AuditoriaRepositoryFake : IAuditoriaRepository
    {
        public List<AuditoriaRegistro> Registros { get; } = new();
        public Task RegistrarAsync(string tabla, string registroId, string accion, string? datosAnt, string? datosNvo, long? usrId, string? email, string? ip, string? modulo) { Registros.Add(new AuditoriaRegistro(accion, datosNvo)); return Task.CompletedTask; }
        public Task<(List<AuditoriaDto> Datos, int Total)> ObtenerBitacoraPaginadaAsync(int pagina, int limite, string? buscar, string? accion, string? modulo, string? tabla, DateTime? fechaInicio, DateTime? fechaFin) => Task.FromResult((new List<AuditoriaDto>(), 0));
    }

    private sealed class ConfiguracionRepositoryFake : IConfiguracionRepository
    {
        public ConfigSistema? Configuracion { get; init; }
        public Task<ConfigSistema?> ObtenerConfigSistemaAsync() => Task.FromResult(Configuracion);
        public Task<List<LoginSlide>> ObtenerSlidesAsync() => Task.FromResult(new List<LoginSlide>());
        public Task<List<LoginSlide>> ObtenerTodosSlidesAsync() => Task.FromResult(new List<LoginSlide>());
        public Task<bool> GuardarConfigSistemaAsync(ConfigSistema config) => Task.FromResult(false);
        public Task<bool> CrearSlideAsync(LoginSlide slide) => Task.FromResult(false);
        public Task<bool> ActualizarSlideAsync(LoginSlide slide) => Task.FromResult(false);
        public Task<bool> EliminarSlideAsync(int id) => Task.FromResult(false);
    }

    private sealed class ActivoDirectorioServiceFake : IActivoDirectorioService
    {
        public Task<ResultadoValidacionAdDto> ValidarUsuarioAsync(string usuario, string dominio) => Task.FromResult(new ResultadoValidacionAdDto());
        public Task<bool> AutenticarAsync(string usuario, string dominio, string password) => Task.FromResult(false);
    }

    private sealed class EmailServiceFake : IEmailService
    {
        public Task EnviarCorreoAsync(string destinatario, string asunto, string cuerpo, bool esHtml = true) => Task.CompletedTask;
    }

    private sealed record AuditoriaRegistro(string Accion, string? DatosNuevos);
}
