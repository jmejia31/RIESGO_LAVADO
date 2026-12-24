using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using RL.API.Features.MatricesRiesgos;
using RL.API.Features.MatricesRiesgos.Application;
using RL.API.Features.MatricesRiesgos.Contracts;
using RL.API.Shared.Results;
using RL.API.Tests.Support;
using Xunit;

namespace RL.API.Tests.Features.MatricesRiesgos;

public sealed class InstitutionalProjectionControllerTests
{
    [Fact]
    public async Task BothProjectionRoutes_ReturnTheExactDynamicVersionShape()
    {
        IDynamicEvaluationProjectionService service = InterfaceStub.Create<IDynamicEvaluationProjectionService>(out InterfaceStub stub);
        DynamicEvaluationProjectionDto projection = CreateProjection();
        stub.On(nameof(IDynamicEvaluationProjectionService.GetAsync), _ =>
            Task.FromResult(ServiceResult<DynamicEvaluationProjectionDto>.Ok(projection)));
        var controller = new InstitutionalProjectionController(service);
        ConfigureUser(controller);

        foreach (string actionName in new[] { nameof(InstitutionalProjectionController.Get), nameof(InstitutionalProjectionController.GetDynamic) })
        {
            IActionResult result = actionName == nameof(InstitutionalProjectionController.Get)
                ? await controller.Get(50, CancellationToken.None)
                : await controller.GetDynamic(50, CancellationToken.None);

            OkObjectResult ok = Assert.IsType<OkObjectResult>(result);
            Assert.Same(projection, ok.Value!.GetType().GetProperty("datos")!.GetValue(ok.Value));
        }

        string legacyRoute = typeof(InstitutionalProjectionController).GetMethod(nameof(InstitutionalProjectionController.Get))!
            .GetCustomAttribute<HttpGetAttribute>()!.Template!;
        string currentRoute = typeof(InstitutionalProjectionController).GetMethod(nameof(InstitutionalProjectionController.GetDynamic))!
            .GetCustomAttribute<HttpGetAttribute>()!.Template!;
        Assert.Equal("{evaluationId:long}/proyeccion-institucional", legacyRoute);
        Assert.Equal("{evaluationId:long}/proyeccion", currentRoute);
        Assert.Equal(2, projection.Secciones.Count);
        Assert.Equal(3, projection.TotalCampos);
    }

    [Fact]
    public async Task DynamicProjectionRoutes_PropagateNotFoundStatus()
    {
        IDynamicEvaluationProjectionService service = InterfaceStub.Create<IDynamicEvaluationProjectionService>(out InterfaceStub stub);
        stub.On(nameof(IDynamicEvaluationProjectionService.GetAsync), _ =>
            Task.FromResult(ServiceResult<DynamicEvaluationProjectionDto>.NotFound("Not found")));
        var controller = new InstitutionalProjectionController(service);
        ConfigureUser(controller);

        ObjectResult result = Assert.IsType<ObjectResult>(await controller.Get(999, CancellationToken.None));

        Assert.Equal(StatusCodes.Status404NotFound, result.StatusCode);
    }

    private static DynamicEvaluationProjectionDto CreateProjection()
    {
        DynamicEvaluationFieldDto fieldA = new(
            "field-a", "custom_a", "Custom A", null, "text", 1, true, false, false,
            true, "SINGLE", "FORM", "value A", "value A", "VALUE", null, null, null);
        DynamicEvaluationFieldDto fieldB = new(
            "field-b", "custom_b", "Custom B", 101, "text", 2, false, false, false,
            true, "SINGLE", "FORM", "value B", "value B", "VALUE", null, null, null);
        DynamicEvaluationFieldDto fieldC = new(
            "field-c", "custom_c", "Custom C", null, "number", 1, false, true, true,
            true, "SINGLE", "CALCULATION", 0, "0", "VALUE", null, null, null);
        return new DynamicEvaluationProjectionDto(
            50, 8, "R-008", "Risk 8", null, 7, "FAM_7", "Family 7", true, false,
            901, "FORM_7_V3", 3, "PUBLISHED", "hash", false, 99, "Registrar", null,
            "BORRADOR", DateTime.UtcNow, 1, 2, 3, 3,
            [new("section-a", 1, "Section A", null, [fieldA, fieldB]), new("section-b", 2, "Section B", null, [fieldC])],
            new Dictionary<string, object?>(), new(0, 0, false));
    }

    private static void ConfigureUser(ControllerBase controller)
    {
        var context = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "99")], "test"))
        };
        controller.ControllerContext = new ControllerContext { HttpContext = context };
    }
}
