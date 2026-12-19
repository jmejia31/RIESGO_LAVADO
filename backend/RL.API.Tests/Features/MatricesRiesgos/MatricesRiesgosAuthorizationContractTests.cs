using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using RL.API.Core.Security;
using RL.API.Features.MatricesRiesgos;
using Xunit;

namespace RL.API.Tests.Features.MatricesRiesgos;

public sealed class MatricesRiesgosAuthorizationContractTests
{
    private static readonly string[] AccionesOrdinariasFormulario =
    {
        nameof(MatricesRiesgosController.CrearBorradorFormulario),
        nameof(MatricesRiesgosController.ClonarVersionFormulario),
        nameof(MatricesRiesgosController.ActualizarBorradorFormulario),
        nameof(MatricesRiesgosController.RecuperarCatalogosAprobados),
        nameof(MatricesRiesgosController.EliminarVersionFormulario),
        nameof(MatricesRiesgosController.CrearFamiliaFormulario),
        nameof(MatricesRiesgosController.ActualizarFamiliaFormulario),
        nameof(MatricesRiesgosController.DesactivarFamiliaFormulario),
        nameof(MatricesRiesgosController.EstablecerFamiliaPredeterminada),
        nameof(MatricesRiesgosController.CambiarEstadoVigenciaFormulario)
    };

    private static readonly string[] AccionesPublicacionFormulario =
    {
        nameof(MatricesRiesgosController.PublicarVersionFormulario),
        nameof(MatricesRiesgosController.RecuperarCatalogosLegadosMp01V1)
    };

    [Fact]
    public void RolesInstitucionales_UsanNombresCanonicosDeRlRoles()
    {
        Assert.Equal("ADMINISTRADOR", SystemRoles.Administrador);
        Assert.Equal("SUPERVISOR", SystemRoles.Supervisor);
        Assert.Equal("ANALISTA", SystemRoles.Analista);
    }

    [Fact]
    public async Task ModuloMatrices_NoAutenticado_Devuelve401()
    {
        ModuloAuthorizeAttribute attribute = ObtenerAtributoModuloDelController();
        AuthorizationFilterContext context = CrearContexto(new ClaimsPrincipal(new ClaimsIdentity()));

        await attribute.OnAuthorizationAsync(context);

        UnauthorizedObjectResult result = Assert.IsType<UnauthorizedObjectResult>(context.Result);
        Assert.Equal(StatusCodes.Status401Unauthorized, result.StatusCode);
    }

    [Fact]
    public async Task ModuloMatrices_SinAsignacionActual_Devuelve403()
    {
        ModuloAuthorizeAttribute attribute = ObtenerAtributoModuloDelController();
        AuthorizationFilterContext context = CrearContexto(CrearUsuarioAutenticado(SystemRoles.Administrador, "10"), true, []);

        await attribute.OnAuthorizationAsync(context);

        ObjectResult result = Assert.IsType<ObjectResult>(context.Result);
        Assert.Equal(StatusCodes.Status403Forbidden, result.StatusCode);
    }

    [Fact]
    public async Task ModuloMatrices_ClaimObsoletoNoConservaModulo10()
    {
        ModuloAuthorizeAttribute attribute = ObtenerAtributoModuloDelController();
        AuthorizationFilterContext context = CrearContexto(CrearUsuarioAutenticado(SystemRoles.Administrador, "1,10,12"), true, [1, 2, 9]);

        await attribute.OnAuthorizationAsync(context);

        ObjectResult result = Assert.IsType<ObjectResult>(context.Result);
        Assert.Equal(StatusCodes.Status403Forbidden, result.StatusCode);
    }

    [Fact]
    public async Task ModuloMatrices_AdministradorConAsignacionActual10_PasaFiltroDeModulo()
    {
        ModuloAuthorizeAttribute attribute = ObtenerAtributoModuloDelController();
        AuthorizationFilterContext context = CrearContexto(CrearUsuarioAutenticado(SystemRoles.Administrador, ""), true, [1, 10, 12]);

        await attribute.OnAuthorizationAsync(context);

        Assert.Null(context.Result);
        Assert.True(context.HttpContext.User.IsInRole(SystemRoles.Administrador));
    }

    [Theory]
    [InlineData(SystemRoles.Administrador)]
    [InlineData(SystemRoles.Supervisor)]
    [InlineData(SystemRoles.Analista)]
    public async Task ModuloMatrices_LecturaActualNoDependeDelNombreDeRol(string role)
    {
        ModuloAuthorizeAttribute attribute = ObtenerAtributoModuloDelController();
        AuthorizationFilterContext context = CrearContexto(CrearUsuarioAutenticado(role, ""), true, [10]);

        await attribute.OnAuthorizationAsync(context);

        Assert.Null(context.Result);
    }

    [Theory]
    [InlineData(SystemRoles.Administrador)]
    [InlineData(SystemRoles.Supervisor)]
    [InlineData(SystemRoles.Analista)]
    public async Task ModuloUsuarios_ConAsignacionEfectivaPermiteLecturaSinRolAdministrativo(string role)
    {
        var attribute = new ModuloAuthorizeAttribute(2);
        var context = CrearContexto(CrearUsuarioAutenticado(role, ""), true, [2]);

        await attribute.OnAuthorizationAsync(context);

        Assert.Null(context.Result);
    }

    [Theory]
    [InlineData(SystemRoles.Administrador)]
    [InlineData(SystemRoles.Supervisor)]
    [InlineData(SystemRoles.Analista)]
    public async Task ModuloUsuarios_SinAsignacionEfectivaNiegaLecturaAunqueElTokenLaDeclare(string role)
    {
        var attribute = new ModuloAuthorizeAttribute(2);
        var context = CrearContexto(CrearUsuarioAutenticado(role, "2"), true, []);

        await attribute.OnAuthorizationAsync(context);

        Assert.Equal(StatusCodes.Status403Forbidden, Assert.IsType<ObjectResult>(context.Result).StatusCode);
    }

    [Fact]
    public async Task ModuloMatrices_UsuarioDesactivadoDevuelve401AunqueTokenAnteriorSigaVigente()
    {
        ModuloAuthorizeAttribute attribute = ObtenerAtributoModuloDelController();
        AuthorizationFilterContext context = CrearContexto(CrearUsuarioAutenticado(SystemRoles.Administrador, "10"), false, [10]);

        await attribute.OnAuthorizationAsync(context);

        Assert.Equal(StatusCodes.Status401Unauthorized, Assert.IsType<UnauthorizedObjectResult>(context.Result).StatusCode);
    }

    [Fact]
    public async Task ModuloMatrices_ErrorDeConsultaFallaCerradoSinExponerExcepcion()
    {
        ModuloAuthorizeAttribute attribute = ObtenerAtributoModuloDelController();
        AuthorizationFilterContext context = CrearContexto(CrearUsuarioAutenticado(SystemRoles.Administrador, "10"), exception: new InvalidOperationException("synthetic secret"));

        await attribute.OnAuthorizationAsync(context);

        ObjectResult result = Assert.IsType<ObjectResult>(context.Result);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, result.StatusCode);
        Assert.DoesNotContain("synthetic secret", System.Text.Json.JsonSerializer.Serialize(result.Value), StringComparison.Ordinal);
    }

    [Fact]
    public void PublicacionYRecuperacionLegada_ExigenAdministradorCanonico()
    {
        foreach (string methodName in AccionesPublicacionFormulario)
        {
            MethodInfo method = typeof(MatricesRiesgosController).GetMethod(methodName)
                ?? throw new InvalidOperationException($"No existe el método {methodName}.");
            AuthorizeAttribute authorize = Assert.Single(method.GetCustomAttributes<AuthorizeAttribute>());
            Assert.Equal(SystemRoles.Administrador, authorize.Roles);
        }
    }

    [Fact]
    public void GestionOrdinariaDeFamiliasYBorradores_NoImponeRestriccionPorNombreDeRol()
    {
        foreach (string methodName in AccionesOrdinariasFormulario)
        {
            MethodInfo method = typeof(MatricesRiesgosController).GetMethod(methodName)
                ?? throw new InvalidOperationException($"No existe el método {methodName}.");
            Assert.Empty(method.GetCustomAttributes<AuthorizeAttribute>());
        }
    }

    [Fact]
    public void VigenciaFormulario_ConservaAuditoriaYRestringeSoloLaReactivacion()
    {
        MethodInfo method = typeof(MatricesRiesgosController).GetMethod(nameof(MatricesRiesgosController.CambiarEstadoVigenciaFormulario))!;
        Assert.Empty(method.GetCustomAttributes<AuthorizeAttribute>());
        Assert.NotNull(method.GetCustomAttribute<AuditRequiredAttribute>());
    }

    [Fact]
    public void ControllerMatrices_MantieneAuthorizeYModuloAuthorize()
    {
        Assert.NotNull(typeof(MatricesRiesgosController).GetCustomAttribute<AuthorizeAttribute>());
        Assert.NotNull(typeof(MatricesRiesgosController).GetCustomAttribute<ModuloAuthorizeAttribute>());
        MethodInfo catalogAction = typeof(MatricesRiesgosController).GetMethod(nameof(MatricesRiesgosController.ObtenerCatalogoEstadosEvaluacion))!;
        Assert.Equal("evaluaciones/estados", catalogAction.GetCustomAttribute<HttpGetAttribute>()?.Template);
        Assert.Null(catalogAction.GetCustomAttribute<AllowAnonymousAttribute>());
    }

    [Fact]
    public void RolesAliasesHeredados_NoFormanParteDelContratoDePlantillas()
    {
        foreach (string methodName in AccionesPublicacionFormulario)
        {
            MethodInfo method = typeof(MatricesRiesgosController).GetMethod(methodName)!;
            string roles = method.GetCustomAttribute<AuthorizeAttribute>()?.Roles ?? string.Empty;
            Assert.DoesNotContain("ADMIN, DBA, RIESGOS_ADMIN", roles, StringComparison.Ordinal);
            Assert.DoesNotContain("DBA", roles, StringComparison.Ordinal);
            Assert.DoesNotContain("RIESGOS_ADMIN", roles, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task TodasLasRutasConModuloConservanElAislamientoPorAsignacionActual()
    {
        var attributes = typeof(ModuloAuthorizeAttribute).Assembly.GetTypes()
            .SelectMany(type => type.GetCustomAttributes<ModuloAuthorizeAttribute>(inherit: true)
                .Concat(type.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                    .SelectMany(method => method.GetCustomAttributes<ModuloAuthorizeAttribute>(inherit: true))))
            .ToArray();

        Assert.NotEmpty(attributes);
        foreach (ModuloAuthorizeAttribute attribute in attributes)
        {
            int[] required = ObtenerModulos(attribute);
            Assert.NotEmpty(required);
            foreach (int moduleId in required)
            {
                var allowed = CrearContexto(CrearUsuarioAutenticado(SystemRoles.Analista, ""), true, [moduleId]);
                await attribute.OnAuthorizationAsync(allowed);
                Assert.Null(allowed.Result);

                var denied = CrearContexto(CrearUsuarioAutenticado(SystemRoles.Analista, moduleId.ToString()), true, []);
                await attribute.OnAuthorizationAsync(denied);
                Assert.Equal(StatusCodes.Status403Forbidden, Assert.IsType<ObjectResult>(denied.Result).StatusCode);
            }
        }
    }

    private static ModuloAuthorizeAttribute ObtenerAtributoModuloDelController() =>
        typeof(MatricesRiesgosController).GetCustomAttribute<ModuloAuthorizeAttribute>()
        ?? throw new InvalidOperationException("MatricesRiesgosController debe conservar ModuloAuthorize.");

    private static int[] ObtenerModulos(ModuloAuthorizeAttribute attribute)
    {
        var field = typeof(ModuloAuthorizeAttribute).GetField("_moduloIds", BindingFlags.Instance | BindingFlags.NonPublic)!;
        return Assert.IsType<HashSet<int>>(field.GetValue(attribute)).OrderBy(id => id).ToArray();
    }

    private static ClaimsPrincipal CrearUsuarioAutenticado(string role, string? modulos)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, "27"),
            new(ClaimTypes.Role, role)
        };
        if (modulos is not null)
        {
            claims.Add(new Claim("modulos", modulos));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, authenticationType: "Test"));
    }

    private static AuthorizationFilterContext CrearContexto(
        ClaimsPrincipal user,
        bool userActive = true,
        IReadOnlyCollection<int>? moduleIds = null,
        Exception? exception = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton<ICurrentUserAuthorizationStore>(new AuthorizationStoreFake(userActive, moduleIds ?? [], exception));
        var httpContext = new DefaultHttpContext { User = user, RequestServices = services.BuildServiceProvider() };
        var actionContext = new ActionContext(
            httpContext,
            new RouteData(),
            new ActionDescriptor(),
            new ModelStateDictionary());
        return new AuthorizationFilterContext(actionContext, new List<IFilterMetadata>());
    }

    private sealed class AuthorizationStoreFake(
        bool userActive,
        IReadOnlyCollection<int> moduleIds,
        Exception? exception) : ICurrentUserAuthorizationStore
    {
        public Task<CurrentUserAuthorizationSnapshot?> GetCurrentAsync(long userId, CancellationToken cancellationToken = default)
        {
            if (exception is not null)
                return Task.FromException<CurrentUserAuthorizationSnapshot?>(exception);
            return Task.FromResult<CurrentUserAuthorizationSnapshot?>(new(userActive, moduleIds));
        }
    }
}
