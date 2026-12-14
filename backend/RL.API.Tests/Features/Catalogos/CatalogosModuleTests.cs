using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using RL.API.Features.Catalogos;
using RL.API.Features.Catalogos.Application;
using RL.API.Features.Catalogos.Contracts;
using RL.API.Features.Catalogos.Persistence;
using Xunit;

namespace RL.API.Tests.Features.Catalogos;

public sealed class CatalogosModuleTests
{
    [Fact]
    public async Task CatalogoService_DelegaConsultasAlRepositorio()
    {
        var repository = new CatalogoRepositoryFake();
        var service = new CatalogoService(repository);

        var roles = await service.ObtenerRolesAsync();
        var dominios = await service.ObtenerDominiosAsync();
        var modulos = await service.ObtenerModulosAsync();

        Assert.Single(roles);
        Assert.Single(dominios);
        Assert.Single(modulos);
        Assert.Equal(1, repository.RolesCalls);
        Assert.Equal(1, repository.DominiosCalls);
        Assert.Equal(1, repository.ModulosCalls);
    }

    [Fact]
    public async Task CatalogosController_Roles_ConservaContratoPublico()
    {
        var controller = new CatalogosController(new CatalogoServiceFake());

        var result = Assert.IsType<OkObjectResult>(await controller.Roles());
        var json = JsonSerializer.Serialize(result.Value);

        Assert.Contains("\"success\":true", json, StringComparison.Ordinal);
        Assert.Contains("\"rolId\":7", json, StringComparison.Ordinal);
        Assert.Contains("\"rolNombre\":\"ADMINISTRADOR\"", json, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CatalogosController_Modulos_ConservaRutaYCamposPublicos()
    {
        var controller = new CatalogosController(new CatalogoServiceFake());

        var result = Assert.IsType<OkObjectResult>(await controller.Modulos());
        var json = JsonSerializer.Serialize(result.Value);

        Assert.Contains("\"modId\":2", json, StringComparison.Ordinal);
        Assert.Contains("\"modRuta\":\"/usuarios\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("modActivo", json, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CatalogoServiceAdministraCatalogosMatricesSinCrearModeloParalelo()
    {
        var repository = new CatalogoRepositoryFake();
        var service = new CatalogoService(repository);
        var id = await service.CrearCatalogoMatricesAsync(new CrearCatalogoMatricesDto("CAT_TEST", "Prueba"), 7);
        var elemento = await service.CrearElementoCatalogoMatricesAsync(id, new CrearElementoCatalogoMatricesDto("A", "Activo", 1), 7);
        var enviado = await service.EnviarARevisionAsync(id, 7, new CatalogoAprobacionDto("revisión"));

        Assert.Equal(10, id);
        Assert.Equal(20, elemento);
        Assert.True(enviado);
        Assert.Single(await service.ListarMatricesAsync(false));
    }

    [Fact]
    public async Task CatalogosController_MapeaConflictosDeEsquemaYDominioA409YRetiroA200()
    {
        var controller = new CatalogosController(new CatalogoServiceFake());
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext
            {
                User = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(new[]
                {
                    new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.NameIdentifier, "7")
                }, "Test"))
            }
        };

        var retired = Assert.IsType<OkObjectResult>(await controller.Retirar(10, new CatalogoAprobacionDto("Retiro")));
        Assert.Equal(true, retired.Value);

        var conflictController = new CatalogosController(new CatalogoServiceBasePersistedStub());
        conflictController.ControllerContext = controller.ControllerContext;
        var conflict = Assert.IsType<ConflictObjectResult>(await conflictController.CrearMatriz(new CrearCatalogoMatricesDto("CAT_NEW", "Nuevo")));
        Assert.Equal(409, conflict.StatusCode);
        Assert.Contains("BasePersisted", JsonSerializer.Serialize(conflict.Value), StringComparison.Ordinal);

        var badReq = Assert.IsType<BadRequestObjectResult>(await conflictController.ActualizarMatriz(10, new ActualizarCatalogoMatricesDto("", false)));
        Assert.Equal(400, badReq.StatusCode);
    }

    private sealed class CatalogoRepositoryFake : ICatalogoRepository
    {
        public int RolesCalls { get; private set; }
        public int DominiosCalls { get; private set; }
        public int ModulosCalls { get; private set; }

        public Task<List<KeyValuePair<int, string>>> ObtenerRolesAsync()
        {
            RolesCalls++;
            return Task.FromResult(new List<KeyValuePair<int, string>> { new(7, "ADMINISTRADOR") });
        }

        public Task<List<KeyValuePair<int, string>>> ObtenerDominiosAsync()
        {
            DominiosCalls++;
            return Task.FromResult(new List<KeyValuePair<int, string>> { new(1, "IHSS") });
        }

        public Task<List<Modulo>> ObtenerModulosAsync()
        {
            ModulosCalls++;
            return Task.FromResult(new List<Modulo> { CrearModulo() });
        }

        public Task<List<CatalogoMatricesDto>> ListarMatricesAsync(bool incluirInactivos) => Task.FromResult(new List<CatalogoMatricesDto> { new(10, "CAT_TEST", "Prueba", true, Array.Empty<ElementoCatalogoMatricesDto>()) });
        public Task<List<CatalogoMatricesDto>> ListarBibliotecaAprobadaAsync() => Task.FromResult(new List<CatalogoMatricesDto>());
        public Task<CatalogoBibliotecaAdministracionDto> ListarBibliotecaAdministracionAsync() =>
            Task.FromResult(new CatalogoBibliotecaAdministracionDto(false, Array.Empty<CatalogoMatricesDto>()));
        public Task<long> CrearCatalogoMatricesAsync(string codigo, string nombre, string? rolSemantico, long usuarioId) => Task.FromResult(10L);
        public Task<long> CrearVersionCatalogoAsync(long catalogoId, long usuarioId) => Task.FromResult(11L);
        public Task<bool> EnviarARevisionAsync(long catalogoId, long usuarioId, string? comentario) => Task.FromResult(true);
        public Task<bool> AprobarCatalogoAsync(long catalogoId, long usuarioId, string? comentario) => Task.FromResult(true);
        public Task<bool> RetirarCatalogoAsync(long catalogoId, long usuarioId, string? comentario) => Task.FromResult(true);
        public Task<bool> EliminarBorradorCatalogoAsync(long catalogoId, long usuarioId, string? comentario) => Task.FromResult(true);
        public Task<bool> EliminarBorradorCatalogoConPrecondicionAsync(long catalogoId, long usuarioId, string? comentario, int? version, string? revisionToken) => Task.FromResult(true);
        public Task<bool> CambiarActivacionCatalogoAsync(long catalogoId, long usuarioId, bool activar, string? comentario) => Task.FromResult(true);
        public Task<bool> CambiarActivacionCatalogoConPrecondicionAsync(long catalogoId, long usuarioId, bool activar, string? comentario, int? version, string? revisionToken) => Task.FromResult(true);
        public Task<bool> ActualizarCatalogoMatricesAsync(long id, string nombre, bool activo, string? rolSemantico, long usuarioId) => Task.FromResult(true);
        public Task<long> CrearElementoCatalogoMatricesAsync(long catalogoId, string codigo, string valor, int orden, long usuarioId) => Task.FromResult(20L);
        public Task<bool> ActualizarElementoCatalogoMatricesAsync(long id, string valor, int orden, bool activo, long usuarioId) => Task.FromResult(true);
    }

    private sealed class CatalogoServiceFake : ICatalogoService
    {
        public Task<List<KeyValuePair<int, string>>> ObtenerRolesAsync() =>
            Task.FromResult(new List<KeyValuePair<int, string>> { new(7, "ADMINISTRADOR") });

        public Task<List<KeyValuePair<int, string>>> ObtenerDominiosAsync() =>
            Task.FromResult(new List<KeyValuePair<int, string>> { new(1, "IHSS") });

        public Task<List<Modulo>> ObtenerModulosAsync() =>
            Task.FromResult(new List<Modulo> { CrearModulo() });

        public Task<List<CatalogoMatricesDto>> ListarMatricesAsync(bool incluirInactivos) => Task.FromResult(new List<CatalogoMatricesDto>());
        public Task<List<CatalogoMatricesDto>> ListarBibliotecaAprobadaAsync() => Task.FromResult(new List<CatalogoMatricesDto>());
        public Task<CatalogoBibliotecaAdministracionDto> ListarBibliotecaAdministracionAsync() =>
            Task.FromResult(new CatalogoBibliotecaAdministracionDto(false, Array.Empty<CatalogoMatricesDto>()));
        public Task<long> CrearCatalogoMatricesAsync(CrearCatalogoMatricesDto dto, long usuarioId) => Task.FromResult(1L);
        public Task<long> CrearVersionCatalogoAsync(long catalogoId, long usuarioId) => Task.FromResult(2L);
        public Task<bool> EnviarARevisionAsync(long catalogoId, long usuarioId, CatalogoAprobacionDto dto) => Task.FromResult(true);
        public Task<bool> AprobarCatalogoAsync(long catalogoId, long usuarioId, CatalogoAprobacionDto dto) => Task.FromResult(true);
        public Task<bool> RetirarCatalogoAsync(long catalogoId, long usuarioId, CatalogoAprobacionDto dto) => Task.FromResult(true);
        public Task<bool> EliminarBorradorCatalogoAsync(long catalogoId, long usuarioId, CatalogoAprobacionDto dto) => Task.FromResult(true);
        public Task<bool> EliminarBorradorCatalogoConPrecondicionAsync(long catalogoId, long usuarioId, string? comentario, int? version, string? revisionToken) => Task.FromResult(true);
        public Task<bool> CambiarActivacionCatalogoAsync(long catalogoId, long usuarioId, bool activar, CatalogoAprobacionDto dto) => Task.FromResult(true);
        public Task<bool> CambiarActivacionCatalogoConPrecondicionAsync(long catalogoId, long usuarioId, bool activar, string? comentario, int? version, string? revisionToken) => Task.FromResult(true);
        public Task<bool> ActualizarCatalogoMatricesAsync(long id, ActualizarCatalogoMatricesDto dto, long usuarioId) => Task.FromResult(true);
        public Task<long> CrearElementoCatalogoMatricesAsync(long catalogoId, CrearElementoCatalogoMatricesDto dto, long usuarioId) => Task.FromResult(1L);
        public Task<bool> ActualizarElementoCatalogoMatricesAsync(long id, ActualizarElementoCatalogoMatricesDto dto, long usuarioId) => Task.FromResult(true);
    }

    private sealed class CatalogoServiceBasePersistedStub : ICatalogoService
    {
        public Task<List<KeyValuePair<int, string>>> ObtenerRolesAsync() => Task.FromResult(new List<KeyValuePair<int, string>>());
        public Task<List<KeyValuePair<int, string>>> ObtenerDominiosAsync() => Task.FromResult(new List<KeyValuePair<int, string>>());
        public Task<List<Modulo>> ObtenerModulosAsync() => Task.FromResult(new List<Modulo>());
        public Task<List<CatalogoMatricesDto>> ListarMatricesAsync(bool incluirInactivos) => Task.FromResult(new List<CatalogoMatricesDto>());
        public Task<List<CatalogoMatricesDto>> ListarBibliotecaAprobadaAsync() => Task.FromResult(new List<CatalogoMatricesDto>());
        public Task<CatalogoBibliotecaAdministracionDto> ListarBibliotecaAdministracionAsync() =>
            Task.FromResult(new CatalogoBibliotecaAdministracionDto(false, Array.Empty<CatalogoMatricesDto>()));
        public Task<long> CrearCatalogoMatricesAsync(CrearCatalogoMatricesDto dto, long usuarioId) =>
            throw new InvalidOperationException("El esquema actual opera en modo BasePersisted (solo consulta).");
        public Task<long> CrearVersionCatalogoAsync(long catalogoId, long usuarioId) =>
            throw new InvalidOperationException("BasePersisted");
        public Task<bool> EnviarARevisionAsync(long catalogoId, long usuarioId, CatalogoAprobacionDto dto) =>
            throw new InvalidOperationException("BasePersisted");
        public Task<bool> AprobarCatalogoAsync(long catalogoId, long usuarioId, CatalogoAprobacionDto dto) =>
            throw new InvalidOperationException("BasePersisted");
        public Task<bool> RetirarCatalogoAsync(long catalogoId, long usuarioId, CatalogoAprobacionDto dto) =>
            throw new InvalidOperationException("BasePersisted");
        public Task<bool> EliminarBorradorCatalogoAsync(long catalogoId, long usuarioId, CatalogoAprobacionDto dto) =>
            throw new InvalidOperationException("BasePersisted");
        public Task<bool> EliminarBorradorCatalogoConPrecondicionAsync(long catalogoId, long usuarioId, string? comentario, int? version, string? revisionToken) =>
            throw new InvalidOperationException("BasePersisted");
        public Task<bool> CambiarActivacionCatalogoAsync(long catalogoId, long usuarioId, bool activar, CatalogoAprobacionDto dto) =>
            throw new InvalidOperationException("BasePersisted");
        public Task<bool> CambiarActivacionCatalogoConPrecondicionAsync(long catalogoId, long usuarioId, bool activar, string? comentario, int? version, string? revisionToken) =>
            throw new InvalidOperationException("BasePersisted");
        public Task<bool> ActualizarCatalogoMatricesAsync(long id, ActualizarCatalogoMatricesDto dto, long usuarioId) =>
            throw new ArgumentException("El nombre del catálogo es obligatorio.");
        public Task<long> CrearElementoCatalogoMatricesAsync(long catalogoId, CrearElementoCatalogoMatricesDto dto, long usuarioId) =>
            throw new InvalidOperationException("BasePersisted");
        public Task<bool> ActualizarElementoCatalogoMatricesAsync(long id, ActualizarElementoCatalogoMatricesDto dto, long usuarioId) =>
            throw new InvalidOperationException("BasePersisted");
    }

    [Fact]
    public async Task GuardarCambiosCatalogoMatrices_ValidaDuplicadosOrdenesYRolAntesDePersistir()
    {
        var repo = new RecordingCatalogoRepositoryStub();
        var service = new CatalogoService(repo);

        await Assert.ThrowsAsync<ArgumentException>(() => service.GuardarCambiosCatalogoMatricesAsync(
            10,
            new GuardarCambiosCatalogoMatricesDto("Catálogo", "CAPTURA", 1, "tok", [
                new ElementoCatalogoCambioDto(1, "A", "Uno", 1, true),
                new ElementoCatalogoCambioDto(null, " a ", "Duplicado", 2, true)
            ]),
            1));

        await Assert.ThrowsAsync<ArgumentException>(() => service.GuardarCambiosCatalogoMatricesAsync(
            10,
            new GuardarCambiosCatalogoMatricesDto("Catálogo", "CAPTURA", 1, "tok", [
                new ElementoCatalogoCambioDto(1, "A", "Uno", 1, true),
                new ElementoCatalogoCambioDto(2, "B", "Dos", 1, true)
            ]),
            1));

        await Assert.ThrowsAsync<ArgumentException>(() => service.GuardarCambiosCatalogoMatricesAsync(
            10,
            new GuardarCambiosCatalogoMatricesDto("Catálogo", "CAPTURA", 1, "tok", [
                new ElementoCatalogoCambioDto(null, "A", "Uno", 1, true, Eliminar: true)
            ]),
            1));

        CatalogoMatricesDto saved = await service.GuardarCambiosCatalogoMatricesAsync(
            10,
            new GuardarCambiosCatalogoMatricesDto("  Catálogo editado  ", " captura ", 1, "tok", [
                new ElementoCatalogoCambioDto(1, " a ", " Valor A ", 1, true),
                new ElementoCatalogoCambioDto(null, " b ", " Valor B ", 2, true)
            ]),
            7);
        Assert.Equal(10, saved.Id);
        Assert.Equal("Catálogo editado", repo.UltimoGuardado?.Nombre);
        Assert.Equal("CAPTURA", repo.UltimoGuardado?.RolSemantico);
        Assert.Equal(new[] { "A", "B" }, repo.UltimoGuardado!.Elementos.Select(e => e.Codigo).ToArray());
    }

    [Fact]
    public void CatalogosController_GuardarCambios_ExigeRolAdministradorModulosYAuditoria()
    {
        var method = typeof(CatalogosController).GetMethod(nameof(CatalogosController.GuardarCambios));
        Assert.NotNull(method);
        var authorize = Assert.Single(method!.GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute), true));
        Assert.Equal(RL.API.Core.Security.SystemRoles.Administrador, ((Microsoft.AspNetCore.Authorization.AuthorizeAttribute)authorize).Roles);
        var modulo = Assert.Single(method.GetCustomAttributes(typeof(RL.API.Core.Security.ModuloAuthorizeAttribute), true));
        Assert.NotNull(modulo);
        var audit = Assert.Single(method.GetCustomAttributes(typeof(RL.API.Core.Security.AuditRequiredAttribute), true));
        Assert.NotNull(audit);
    }

    private sealed class RecordingCatalogoRepositoryStub : ICatalogoRepository
    {
        public GuardarCambiosCatalogoMatricesDto? UltimoGuardado { get; private set; }
        public Task<List<KeyValuePair<int, string>>> ObtenerRolesAsync() => Task.FromResult(new List<KeyValuePair<int, string>>());
        public Task<List<KeyValuePair<int, string>>> ObtenerDominiosAsync() => Task.FromResult(new List<KeyValuePair<int, string>>());
        public Task<List<Modulo>> ObtenerModulosAsync() => Task.FromResult(new List<Modulo>());
        public Task<List<CatalogoMatricesDto>> ListarMatricesAsync(bool incluirInactivos) => Task.FromResult(new List<CatalogoMatricesDto>());
        public Task<List<CatalogoMatricesDto>> ListarBibliotecaAprobadaAsync() => Task.FromResult(new List<CatalogoMatricesDto>());
        public Task<CatalogoBibliotecaAdministracionDto> ListarBibliotecaAdministracionAsync() => Task.FromResult(new CatalogoBibliotecaAdministracionDto(true, []));
        public Task<long> CrearCatalogoMatricesAsync(string codigo, string nombre, string? rolSemantico, long usuarioId) => Task.FromResult(1L);
        public Task<long> CrearVersionCatalogoAsync(long catalogoId, long usuarioId) => Task.FromResult(2L);
        public Task<bool> EnviarARevisionAsync(long catalogoId, long usuarioId, string? comentario) => Task.FromResult(true);
        public Task<bool> AprobarCatalogoAsync(long catalogoId, long usuarioId, string? comentario) => Task.FromResult(true);
        public Task<bool> RetirarCatalogoAsync(long catalogoId, long usuarioId, string? comentario) => Task.FromResult(true);
        public Task<bool> EliminarBorradorCatalogoAsync(long catalogoId, long usuarioId, string? comentario) => Task.FromResult(true);
        public Task<bool> EliminarBorradorCatalogoConPrecondicionAsync(long catalogoId, long usuarioId, string? comentario, int? version, string? revisionToken) => Task.FromResult(true);
        public Task<bool> CambiarActivacionCatalogoAsync(long catalogoId, long usuarioId, bool activar, string? comentario) => Task.FromResult(true);
        public Task<bool> CambiarActivacionCatalogoConPrecondicionAsync(long catalogoId, long usuarioId, bool activar, string? comentario, int? version, string? revisionToken) => Task.FromResult(true);
        public Task<bool> ActualizarCatalogoMatricesAsync(long id, string nombre, bool activo, string? rolSemantico, long usuarioId) => Task.FromResult(true);
        public Task<long> CrearElementoCatalogoMatricesAsync(long catalogoId, string codigo, string valor, int orden, long usuarioId) => Task.FromResult(1L);
        public Task<bool> ActualizarElementoCatalogoMatricesAsync(long id, string valor, int orden, bool activo, long usuarioId) => Task.FromResult(true);
        public Task<CatalogoMatricesDto> GuardarCambiosCatalogoMatricesAsync(long catalogoId, GuardarCambiosCatalogoMatricesDto dto, long usuarioId)
        {
            UltimoGuardado = dto;
            return Task.FromResult(new CatalogoMatricesDto(catalogoId, "MR_TEST", dto.Nombre, true, [], dto.VersionEsperada ?? 1, "APPROVED", "h", dto.RolSemantico));
        }
    }

    private static Modulo CrearModulo() => new()
    {
        ModId = 2,
        ModNombre = "Usuarios",
        ModDescripcion = "Administración de usuarios",
        ModRuta = "/usuarios",
        ModIcono = "users",
        ModSeccion = "Administración",
        ModActivo = 1
    };
}
