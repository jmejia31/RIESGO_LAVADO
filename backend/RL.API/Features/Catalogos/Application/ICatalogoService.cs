using RL.API.Features.Catalogos.Contracts;

namespace RL.API.Features.Catalogos.Application;

public interface ICatalogoService
{
    Task<List<KeyValuePair<int, string>>> ObtenerRolesAsync();
    Task<List<KeyValuePair<int, string>>> ObtenerDominiosAsync();
    Task<List<Modulo>> ObtenerModulosAsync();
    Task<List<CatalogoMatricesDto>> ListarMatricesAsync(bool incluirInactivos);
    Task<List<CatalogoMatricesDto>> ListarBibliotecaAprobadaAsync();
    Task<CatalogoBibliotecaAdministracionDto> ListarBibliotecaAdministracionAsync();
    Task<long> CrearCatalogoMatricesAsync(CrearCatalogoMatricesDto dto, long usuarioId);
    Task<long> CrearVersionCatalogoAsync(long catalogoId, long usuarioId);
    Task<bool> EnviarARevisionAsync(long catalogoId, long usuarioId, CatalogoAprobacionDto dto);
    Task<bool> DevolverABorradorAsync(long catalogoId, long usuarioId, CatalogoAprobacionDto dto) => Task.FromResult(false);
    Task<bool> AprobarCatalogoAsync(long catalogoId, long usuarioId, CatalogoAprobacionDto dto);
    Task<bool> RetirarCatalogoAsync(long catalogoId, long usuarioId, CatalogoAprobacionDto dto) => Task.FromResult(false);
    Task<bool> DescartarBorradorCatalogoAsync(long catalogoId, long usuarioId, CatalogoAprobacionDto dto) => RetirarCatalogoAsync(catalogoId, usuarioId, dto);
    Task<bool> EliminarBorradorCatalogoAsync(long catalogoId, long usuarioId, CatalogoAprobacionDto dto);
    Task<bool> CambiarActivacionCatalogoAsync(long catalogoId, long usuarioId, bool activar, CatalogoAprobacionDto dto);
    Task<bool> ActualizarCatalogoMatricesAsync(long id, ActualizarCatalogoMatricesDto dto, long usuarioId);
    Task<long> CrearElementoCatalogoMatricesAsync(long catalogoId, CrearElementoCatalogoMatricesDto dto, long usuarioId);
    Task<bool> ActualizarElementoCatalogoMatricesAsync(long id, ActualizarElementoCatalogoMatricesDto dto, long usuarioId);
    Task<bool> ReordenarElementosCatalogoMatricesAsync(long catalogoId, ReordenarElementosCatalogoMatricesDto dto, long usuarioId) => Task.FromResult(false);
    Task<CatalogoMatricesDto> GuardarCambiosCatalogoMatricesAsync(long catalogoId, GuardarCambiosCatalogoMatricesDto dto, long usuarioId) =>
        throw new NotSupportedException("El servicio no implementa el guardado transaccional conjunto de catálogos.");
}
