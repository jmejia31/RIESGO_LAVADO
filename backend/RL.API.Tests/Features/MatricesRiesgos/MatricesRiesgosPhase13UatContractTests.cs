using System.Reflection;
using Newtonsoft.Json.Linq;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RL.API.Core.Security;
using RL.API.Features.MatricesRiesgos;
using Xunit;

namespace RL.API.Tests.Features.MatricesRiesgos;

public sealed class MatricesRiesgosPhase13UatContractTests
{
    private static readonly Type[] Controllers =
    {
        typeof(MatricesRiesgosController),
        typeof(MatricesRiesgosGestionController),
        typeof(MatricesRiesgosMitigacionController),
        typeof(MatricesRiesgosMonitoreoController),
        typeof(MatricesRiesgosReportesController)
    };

    [Fact]
    public void TodosLosControllers_ConservanAutenticacionYModulo10()
    {
        foreach (Type controller in Controllers)
        {
            Assert.NotNull(controller.GetCustomAttribute<AuthorizeAttribute>());
            Assert.NotNull(controller.GetCustomAttribute<ModuloAuthorizeAttribute>());
            Assert.Null(controller.GetCustomAttribute<AllowAnonymousAttribute>());
        }
    }

    [Fact]
    public void TodasLasMutaciones_ExigenAuditoria()
    {
        foreach (Type controller in Controllers)
        {
            MethodInfo[] actions = controller.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly);
            foreach (MethodInfo action in actions.Where(action => EsMutacionHttp(action)
                && action.Name != nameof(MatricesRiesgosController.PrevisualizarCalculoEvaluacion)))
            {
                Assert.Contains(action.GetCustomAttributes(), a => a.GetType().Name == "AuditRequiredAttribute");
            }
        }
    }

    [Fact]
    public void DescargasDeReportes_ExigenAuditoriaExplicita()
    {
        foreach (string methodName in new[] { nameof(MatricesRiesgosReportesController.DescargarExcel), nameof(MatricesRiesgosReportesController.DescargarPdf) })
        {
            MethodInfo method = typeof(MatricesRiesgosReportesController).GetMethod(methodName)
                ?? throw new InvalidOperationException($"No existe {methodName}.");
            Assert.Contains(method.GetCustomAttributes(), a => a.GetType().Name == "AuditRequiredAttribute");
        }
    }

    [Fact]
    public void SuperficieUat_ConservaOperacionesCriticas()
    {
        AssertMetodos(typeof(MatricesRiesgosController),
            nameof(MatricesRiesgosController.ObtenerVersionVigenteFormulario),
            nameof(MatricesRiesgosController.ListarHistorialVersionesFormulario),
            nameof(MatricesRiesgosController.CrearBorradorFormulario),
            nameof(MatricesRiesgosController.ClonarVersionFormulario),
            nameof(MatricesRiesgosController.ActualizarBorradorFormulario),
            nameof(MatricesRiesgosController.PublicarVersionFormulario),
            nameof(MatricesRiesgosController.CambiarEstadoVigenciaFormulario),
            nameof(MatricesRiesgosController.ListarEvaluacionesPaginadas),
            nameof(MatricesRiesgosController.ObtenerEvaluacion),
            nameof(MatricesRiesgosController.CrearEvaluacion),
            nameof(MatricesRiesgosController.ActualizarEvaluacion),
            nameof(MatricesRiesgosController.ObtenerCatalogoEstadosEvaluacion),
            nameof(MatricesRiesgosController.TransicionarEstadoEvaluacion),
            nameof(MatricesRiesgosController.ObtenerFlujosEvaluacion),
            nameof(MatricesRiesgosController.CargarEvidencia),
            nameof(MatricesRiesgosController.VincularEvidencia),
            nameof(MatricesRiesgosController.EliminarEvidencia),
            nameof(MatricesRiesgosController.ObtenerMetodologiaVigente));

        AssertMetodos(typeof(MatricesRiesgosGestionController), "ListarPaginado", "Obtener", "Crear", "Actualizar");
        AssertMetodos(typeof(MatricesRiesgosMitigacionController),
            "ListarControles", "CrearControl", "ActualizarControl", "ListarEvaluacionesControl", "EvaluarControl",
            "ListarPlanes", "CrearPlan", "ActualizarPlan", "ListarActividades", "CrearActividad", "ActualizarActividad");
        AssertMetodos(typeof(MatricesRiesgosMonitoreoController),
            "ListarAlertas", "CrearAlerta", "CambiarEstadoAlerta", "ListarAutomonitoreo", "RegistrarAutomonitoreo", "ObtenerResumen");
        AssertMetodos(typeof(MatricesRiesgosReportesController), "DescargarExcel", "DescargarPdf");
    }

    [Fact]
    public void Plantillas_OperacionesOrdinariasUsanAutorizacionDelModulo()
    {
        foreach (string methodName in new[]
        {
            nameof(MatricesRiesgosController.CrearBorradorFormulario),
            nameof(MatricesRiesgosController.ClonarVersionFormulario),
            nameof(MatricesRiesgosController.ActualizarBorradorFormulario)
        })
        {
            MethodInfo method = typeof(MatricesRiesgosController).GetMethod(methodName)!;
            Assert.Empty(method.GetCustomAttributes<AuthorizeAttribute>());
            Assert.NotNull(method.GetCustomAttribute<AuditRequiredAttribute>());
            Assert.NotNull(typeof(MatricesRiesgosController).GetCustomAttribute<AuthorizeAttribute>());
            Assert.NotNull(typeof(MatricesRiesgosController).GetCustomAttribute<ModuloAuthorizeAttribute>());
        }
    }

    [Fact]
    public void Plantillas_PublicacionSigueRestringidaAlAdministradorInstitucional()
    {
        foreach (string methodName in new[]
        {
            nameof(MatricesRiesgosController.PublicarVersionFormulario)
        })
        {
            MethodInfo method = typeof(MatricesRiesgosController).GetMethod(methodName)!;
            AuthorizeAttribute authorize = Assert.Single(method.GetCustomAttributes<AuthorizeAttribute>());
            Assert.Equal(SystemRoles.Administrador, authorize.Roles);
        }
    }

    [Fact]
    public void Plantillas_AceptanDocumentoJsonEnLugarDeTextoPlano()
    {
        Type controller = typeof(MatricesRiesgosController);
        MethodInfo create = controller.GetMethod(nameof(MatricesRiesgosController.CrearBorradorFormulario))!;
        ParameterInfo createBody = Assert.Single(create.GetParameters(), p => p.GetCustomAttribute<FromBodyAttribute>() is not null);
        Assert.Equal(typeof(JToken), createBody.ParameterType);

        MethodInfo save = controller.GetMethod(nameof(MatricesRiesgosController.ActualizarBorradorFormulario))!;
        ParameterInfo saveBody = Assert.Single(save.GetParameters(), p => p.GetCustomAttribute<FromBodyAttribute>() is not null);
        Assert.Equal("ActualizarBorradorFormularioDto", saveBody.ParameterType.Name);
        Assert.Equal("formularios/{id:long}/definicion-v2", save.GetCustomAttribute<HttpPutAttribute>()?.Template);
    }

    private static bool EsMutacionHttp(MethodInfo method) =>
        method.GetCustomAttribute<HttpPostAttribute>() is not null ||
        method.GetCustomAttribute<HttpPutAttribute>() is not null ||
        method.GetCustomAttribute<HttpDeleteAttribute>() is not null ||
        method.GetCustomAttribute<HttpPatchAttribute>() is not null;

    private static void AssertMetodos(Type controller, params string[] methodNames)
    {
        foreach (string methodName in methodNames)
        {
            Assert.NotNull(controller.GetMethod(methodName));
        }
    }
}
