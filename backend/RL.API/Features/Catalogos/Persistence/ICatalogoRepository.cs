using RL.API.Features.Catalogos.Contracts;

namespace RL.API.Features.Catalogos.Persistence;

public interface ICatalogoRepository
{
    Task<List<KeyValuePair<int, string>>> ObtenerRolesAsync();
    Task<List<KeyValuePair<int, string>>> ObtenerDominiosAsync();
    Task<List<Modulo>> ObtenerModulosAsync();
    Task<List<CatalogoMatricesDto>> ListarMatricesAsync(bool incluirInactivos);
    Task<List<CatalogoMatricesDto>> ListarBibliotecaAprobadaAsync();
    Task<CatalogoBibliotecaAdministracionDto> ListarBibliotecaAdministracionAsync();
    Task<long> CrearCatalogoMatricesAsync(string codigo, string nombre, string? rolSemantico, long usuarioId);
    Task<long> CrearVersionCatalogoAsync(long catalogoId, long usuarioId);
    Task<bool> EnviarARevisionAsync(long catalogoId, long usuarioId, string? comentario);
    Task<bool> DevolverABorradorAsync(long catalogoId, long usuarioId, string? comentario, int? version, string? revisionToken) => Task.FromResult(false);
    Task<bool> AprobarCatalogoAsync(long catalogoId, long usuarioId, string? comentario);
    Task<bool> RetirarCatalogoAsync(long catalogoId, long usuarioId, string? comentario);
    Task<bool> DescartarBorradorCatalogoAsync(long catalogoId, long usuarioId, string? comentario) => RetirarCatalogoAsync(catalogoId, usuarioId, comentario);
    Task<bool> EliminarBorradorCatalogoAsync(long catalogoId, long usuarioId, string? comentario);
    Task<bool> EliminarBorradorCatalogoConPrecondicionAsync(long catalogoId, long usuarioId, string? comentario, int? version, string? revisionToken);
    Task<bool> CambiarActivacionCatalogoAsync(long catalogoId, long usuarioId, bool activar, string? comentario);
    Task<bool> CambiarActivacionCatalogoConPrecondicionAsync(long catalogoId, long usuarioId, bool activar, string? comentario, int? version, string? revisionToken);
    Task<bool> ActualizarCatalogoMatricesAsync(long id, string nombre, bool activo, string? rolSemantico, long usuarioId);
    Task<long> CrearElementoCatalogoMatricesAsync(long catalogoId, string codigo, string valor, int orden, long usuarioId);
    Task<bool> ActualizarElementoCatalogoMatricesAsync(long id, string valor, int orden, bool activo, long usuarioId);
    Task<bool> ReordenarElementosCatalogoMatricesAsync(long catalogoId, ReordenarElementosCatalogoMatricesDto dto, long usuarioId) => Task.FromResult(false);
    Task<CatalogoMatricesDto> GuardarCambiosCatalogoMatricesAsync(long catalogoId, GuardarCambiosCatalogoMatricesDto dto, long usuarioId) =>
        throw new NotSupportedException("El repositorio no implementa el guardado transaccional conjunto de catálogos.");
}
