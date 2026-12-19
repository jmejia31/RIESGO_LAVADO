using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using RL.API.Core.Security;
using RL.API.Features.MatricesRiesgos.Contracts;
using RL.API.Features.MatricesRiesgos.Domain;
using Xunit;

namespace RL.API.Tests.Features.MatricesRiesgos;

public sealed class P11AuthenticatedRegistrarScopeTests
{
    private static readonly string[] ExpectedRegistrarSelectorProperties = ["Nombre", "RegistradorId"];

    [Fact]
    public void RegistrarScopeFilterIsAppliedToMatrixQueriesAndTheirExports()
    {
        Assert.NotNull(typeof(RL.API.Features.MatricesRiesgos.MatricesRiesgosController)
            .GetCustomAttribute<AuthenticatedRegistrarScopeAttribute>());
        Assert.NotNull(typeof(RL.API.Features.MatricesRiesgos.MatricesRiesgosReportesController)
            .GetCustomAttribute<AuthenticatedRegistrarScopeAttribute>());
    }

    [Theory]
    [InlineData("TODOS_EN_ALCANCE", null, true)]
    [InlineData("TODOS_EN_ALCANCE", 42L, false)]
    [InlineData("PROPIOS", 42L, true)]
    [InlineData("PROPIOS", null, false)]
    [InlineData("ESPECIFICO", 77L, true)]
    [InlineData("ESPECIFICO", null, false)]
    [InlineData("OTRO", null, false)]
    public void NormalizerRequiresConsistentRegistrarMode(
        string modoRegistrador,
        long? registradorId,
        bool esperado)
    {
        bool valid = ConsultaEvaluacionesConsolidadasNormalizer.TryNormalizar(
            new ConsultaEvaluacionesConsolidadasDto
            {
                Modo = "TODAS_AUTORIZADAS",
                ModoRegistrador = modoRegistrador,
                RegistradorId = registradorId
            },
            out ConsultaEvaluacionesConsolidadasNormalizada? normalizada,
            out _);

        Assert.Equal(esperado, valid);
        if (esperado)
        {
            Assert.Equal(modoRegistrador, normalizada!.ModoRegistrador);
            Assert.Equal(registradorId, normalizada.RegistradorId);
        }
    }

    [Fact]
    public async Task OwnModeOverwritesClientRegistrarWithAuthenticatedSubjectForConsolidatedAndPagedQueries()
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, "42")], "test-jwt"));
        var consolidated = new ConsultaEvaluacionesConsolidadasDto
        {
            ModoRegistrador = "PROPIOS",
            RegistradorId = 999
        };
        var paged = new ConsultaEvaluacionPaginadaDto
        {
            ModoRegistrador = "PROPIOS",
            RegistradorId = 888
        };

        ActionExecutingContext consolidatedContext = CrearContexto(principal, consolidated);
        ActionExecutingContext pagedContext = CrearContexto(principal, paged);
        var filter = new AuthenticatedRegistrarScopeAttribute();

        await Ejecutar(filter, consolidatedContext);
        await Ejecutar(filter, pagedContext);

        Assert.Equal(42, consolidated.RegistradorId);
        Assert.Equal(42, paged.RegistradorId);
        Assert.Null(consolidatedContext.Result);
        Assert.Null(pagedContext.Result);
    }

    [Fact]
    public async Task OwnModeWithoutValidJwtSubjectFailsClosedBeforeAction()
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity());
        var query = new ConsultaEvaluacionesConsolidadasDto { ModoRegistrador = "PROPIOS" };
        ActionExecutingContext context = CrearContexto(principal, query);
        bool actionInvoked = false;

        await new AuthenticatedRegistrarScopeAttribute().OnActionExecutionAsync(
            context,
            () =>
            {
                actionInvoked = true;
                return Task.FromResult(new ActionExecutedContext(context, [], null!));
            });

        Assert.False(actionInvoked);
        Assert.IsType<UnauthorizedObjectResult>(context.Result);
        Assert.Null(query.RegistradorId);
    }

    [Theory]
    [InlineData(true, "DESCONOCIDO", null)]
    [InlineData(true, "TODOS_EN_ALCANCE", 42L)]
    [InlineData(true, "ESPECIFICO", null)]
    [InlineData(true, "ESPECIFICO", 0L)]
    [InlineData(false, "DESCONOCIDO", null)]
    [InlineData(false, "TODOS_EN_ALCANCE", 42L)]
    [InlineData(false, "ESPECIFICO", null)]
    [InlineData(false, "ESPECIFICO", -1L)]
    public async Task InvalidRegistrarScopeFailsClosedForBothQueryContracts(
        bool consolidada,
        string modo,
        long? registradorId)
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, "42")], "test-jwt"));
        object filtro = consolidada
            ? new ConsultaEvaluacionesConsolidadasDto { ModoRegistrador = modo, RegistradorId = registradorId }
            : new ConsultaEvaluacionPaginadaDto { ModoRegistrador = modo, RegistradorId = registradorId };
        ActionExecutingContext context = CrearContexto(principal, filtro);
        bool actionInvoked = false;

        await new AuthenticatedRegistrarScopeAttribute().OnActionExecutionAsync(
            context,
            () =>
            {
                actionInvoked = true;
                return Task.FromResult(new ActionExecutedContext(context, [], null!));
            });

        Assert.False(actionInvoked);
        Assert.IsType<BadRequestObjectResult>(context.Result);
    }

    [Theory]
    [InlineData(true, null, null, "TODOS_EN_ALCANCE")]
    [InlineData(true, null, 77L, "ESPECIFICO")]
    [InlineData(false, null, null, "TODOS_EN_ALCANCE")]
    [InlineData(false, null, 77L, "ESPECIFICO")]
    public async Task LegacyRegistrarFilterIsCanonicalizedWithoutExpandingInvalidIds(
        bool consolidada,
        string? modo,
        long? registradorId,
        string modoEsperado)
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, "42")], "test-jwt"));
        object filtro = consolidada
            ? new ConsultaEvaluacionesConsolidadasDto { ModoRegistrador = modo, RegistradorId = registradorId }
            : new ConsultaEvaluacionPaginadaDto { ModoRegistrador = modo, RegistradorId = registradorId };
        ActionExecutingContext context = CrearContexto(principal, filtro);

        await Ejecutar(new AuthenticatedRegistrarScopeAttribute(), context);

        Assert.Null(context.Result);
        if (consolidada)
        {
            var query = (ConsultaEvaluacionesConsolidadasDto)filtro;
            Assert.Equal(modoEsperado, query.ModoRegistrador);
            Assert.Equal(registradorId, query.RegistradorId);
        }
        else
        {
            var query = (ConsultaEvaluacionPaginadaDto)filtro;
            Assert.Equal(modoEsperado, query.ModoRegistrador);
            Assert.Equal(registradorId, query.RegistradorId);
        }
    }

    [Fact]
    public void RegistrarSelectorContractContainsOnlyIdentifierAndDisplayName()
    {
        string[] properties = typeof(RegistradorOpcionConsolidadaDto)
            .GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Select(property => property.Name)
            .OrderBy(name => name, System.StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(ExpectedRegistrarSelectorProperties, properties);
    }

    [Fact]
    public void EvidenceDtoDoesNotExposePhysicalPathInMvcJsonContract()
    {
        const string rutaInterna = "evidencias/privado/200000004.pdf";
        var dto = new EvidenciaDto { EviRuta = rutaInterna };

        string json = Newtonsoft.Json.JsonConvert.SerializeObject(dto);

        Assert.DoesNotContain("eviRuta", json, System.StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(rutaInterna, json, System.StringComparison.Ordinal);
    }

    private static ActionExecutingContext CrearContexto(ClaimsPrincipal principal, object filtro)
    {
        var http = new DefaultHttpContext { User = principal };
        var actionContext = new ActionContext(http, new RouteData(), new ActionDescriptor());
        IList<IFilterMetadata> filters = new List<IFilterMetadata>();
        IDictionary<string, object?> arguments = new Dictionary<string, object?> { ["filtro"] = filtro };
        return new ActionExecutingContext(actionContext, filters, arguments, null!);
    }

    private static Task Ejecutar(
        AuthenticatedRegistrarScopeAttribute filter,
        ActionExecutingContext context) => filter.OnActionExecutionAsync(
            context,
            () => Task.FromResult(new ActionExecutedContext(context, [], null!)));
}
