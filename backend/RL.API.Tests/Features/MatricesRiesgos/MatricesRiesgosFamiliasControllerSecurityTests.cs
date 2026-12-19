using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RL.API.Core.Security;
using RL.API.Features.MatricesRiesgos;
using Xunit;

namespace RL.API.Tests.Features.MatricesRiesgos;

public sealed class MatricesRiesgosFamiliasControllerSecurityTests
{
    [Fact]
    public void LifecycleController_UsaRutaCanonicaFamilias()
    {
        RouteAttribute route = typeof(FamiliasFormularioLifecycleController)
            .GetCustomAttribute<RouteAttribute>()
            ?? throw new InvalidOperationException("Falta RouteAttribute.");

        Assert.Equal("api/matrices-riesgos/familias", route.Template);
    }

    [Fact]
    public void LifecycleController_ExigeAutenticacion()
    {
        Assert.NotNull(typeof(FamiliasFormularioLifecycleController).GetCustomAttribute<AuthorizeAttribute>());
    }

    [Theory]
    [InlineData(nameof(FamiliasFormularioLifecycleController.ActivarFamiliaFormulario), "{id:long}/activar")]
    public void PutLifecycle_TieneRutaEsperada(string methodName, string template)
    {
        MethodInfo method = typeof(FamiliasFormularioLifecycleController).GetMethod(methodName)!;
        HttpPutAttribute attribute = Assert.Single(method.GetCustomAttributes<HttpPutAttribute>());
        Assert.Equal(template, attribute.Template);
    }

    [Fact]
    public void ActivarFamilia_UsaComprobacionTransaccionalParaEvitarPublicacionIndirecta()
    {
        MethodInfo method = typeof(FamiliasFormularioLifecycleController).GetMethod(nameof(FamiliasFormularioLifecycleController.ActivarFamiliaFormulario))!;
        Assert.Null(method.GetCustomAttribute<AuthorizeAttribute>()?.Roles);
        Assert.NotNull(method.GetCustomAttribute<AuditRequiredAttribute>());
        Assert.Contains("User.IsInRole(SystemRoles.Administrador)", ObtenerFuente("FamiliasFormularioLifecycleController.cs"), StringComparison.Ordinal);

        string repository = ObtenerFuente("FamiliasFormularioLifecycleRepository.cs");
        Assert.Contains("if (!esAdministrador)", repository, StringComparison.Ordinal);
        Assert.Contains("VER_ESTADO = 'PUBLISHED'", repository, StringComparison.Ordinal);
        Assert.Contains("VER_VIGENTE = 1", repository, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(nameof(FamiliasFormularioLifecycleController.EliminarFamiliaFormulario))]
    [InlineData(nameof(FamiliasFormularioLifecycleController.ArchivarFamiliaFormulario))]
    [InlineData(nameof(FamiliasFormularioLifecycleController.RestaurarFamiliaFormulario))]
    [InlineData(nameof(FamiliasFormularioLifecycleController.ObtenerPurgaPrecheck))]
    public void Lifecycle_OperacionesSinPublicacionIndirecta_NoDependendeNombreDeRol(string methodName)
    {
        MethodInfo method = typeof(FamiliasFormularioLifecycleController).GetMethod(methodName)!;
        Assert.Null(method.GetCustomAttribute<AuthorizeAttribute>()?.Roles);
    }

    private static string ObtenerFuente(string archivo)
    {
        DirectoryInfo? directorio = new(AppContext.BaseDirectory);
        while (directorio is not null && !File.Exists(Path.Combine(directorio.FullName, "RIESGO_LAVADO.sln")))
        {
            directorio = directorio.Parent;
        }

        Assert.NotNull(directorio);
        string directorioModulo = Path.Combine(
            directorio!.FullName,
            "backend", "RL.API", "Features", "MatricesRiesgos");
        string[] coincidencias = Directory.GetFiles(
            directorioModulo,
            archivo,
            SearchOption.AllDirectories);

        return File.ReadAllText(Assert.Single(coincidencias));
    }
}
