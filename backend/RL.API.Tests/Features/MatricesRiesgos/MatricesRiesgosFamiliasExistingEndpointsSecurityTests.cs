using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using RL.API.Core.Security;
using RL.API.Features.MatricesRiesgos;
using Xunit;

namespace RL.API.Tests.Features.MatricesRiesgos;

public sealed class MatricesRiesgosFamiliasExistingEndpointsSecurityTests
{
    [Theory]
    [InlineData(nameof(MatricesRiesgosController.CrearFamiliaFormulario))]
    [InlineData(nameof(MatricesRiesgosController.ActualizarFamiliaFormulario))]
    [InlineData(nameof(MatricesRiesgosController.DesactivarFamiliaFormulario))]
    public void EndpointsFamiliaOrdinarios_UsanModuloYConservanAuditSinRolFijo(string methodName)
    {
        MethodInfo method = typeof(MatricesRiesgosController).GetMethod(methodName)
            ?? throw new InvalidOperationException($"No existe {methodName}.");

        Assert.Empty(method.GetCustomAttributes<AuthorizeAttribute>());
        Assert.NotNull(method.GetCustomAttribute<AuditRequiredAttribute>());
        Assert.NotNull(typeof(MatricesRiesgosController).GetCustomAttribute<AuthorizeAttribute>());
        Assert.NotNull(typeof(MatricesRiesgosController).GetCustomAttribute<ModuloAuthorizeAttribute>());
    }
}
