using RL.API.Features.Catalogos.Contracts;
using RL.API.Features.Catalogos.Persistence;

namespace RL.API.Features.Catalogos.Application;

public class CatalogoService : ICatalogoService
{
    private readonly ICatalogoRepository _repo;

    public CatalogoService(ICatalogoRepository repo)
    {
        _repo = repo;
    }

    public Task<List<KeyValuePair<int, string>>> ObtenerRolesAsync() => _repo.ObtenerRolesAsync();

    public Task<List<KeyValuePair<int, string>>> ObtenerDominiosAsync() => _repo.ObtenerDominiosAsync();

    public Task<List<Modulo>> ObtenerModulosAsync() => _repo.ObtenerModulosAsync();

    public Task<List<CatalogoMatricesDto>> ListarMatricesAsync(bool incluirInactivos) => _repo.ListarMatricesAsync(incluirInactivos);
    public Task<List<CatalogoMatricesDto>> ListarBibliotecaAprobadaAsync() => _repo.ListarBibliotecaAprobadaAsync();
    public Task<CatalogoBibliotecaAdministracionDto> ListarBibliotecaAdministracionAsync() => _repo.ListarBibliotecaAdministracionAsync();
    public Task<long> CrearCatalogoMatricesAsync(CrearCatalogoMatricesDto dto, long usuarioId)
    {
        ArgumentNullException.ThrowIfNull(dto);
        if (string.IsNullOrWhiteSpace(dto.Codigo) || dto.Codigo.Trim().Length > 50)
            throw new ArgumentException("El código del catálogo es obligatorio y no puede exceder 50 caracteres.", nameof(dto));
        if (string.IsNullOrWhiteSpace(dto.Nombre) || dto.Nombre.Trim().Length > 150)
            throw new ArgumentException("El nombre del catálogo es obligatorio y no puede exceder 150 caracteres.", nameof(dto));
        string? rol = ValidarRolSemantico(dto.RolSemantico);
        return _repo.CrearCatalogoMatricesAsync(dto.Codigo, dto.Nombre, rol, usuarioId);
    }

    public Task<long> CrearVersionCatalogoAsync(long catalogoId, long usuarioId) => _repo.CrearVersionCatalogoAsync(catalogoId, usuarioId);
    public Task<bool> EnviarARevisionAsync(long catalogoId, long usuarioId, CatalogoAprobacionDto dto) => _repo.EnviarARevisionAsync(catalogoId, usuarioId, dto?.Comentario);
    public Task<bool> AprobarCatalogoAsync(long catalogoId, long usuarioId, CatalogoAprobacionDto dto) => _repo.AprobarCatalogoAsync(catalogoId, usuarioId, dto?.Comentario);
    public Task<bool> RetirarCatalogoAsync(long catalogoId, long usuarioId, CatalogoAprobacionDto dto) => _repo.RetirarCatalogoAsync(catalogoId, usuarioId, dto?.Comentario);
    public Task<bool> DescartarBorradorCatalogoAsync(long catalogoId, long usuarioId, CatalogoAprobacionDto dto) => _repo.DescartarBorradorCatalogoAsync(catalogoId, usuarioId, dto?.Comentario);
    public Task<bool> EliminarBorradorCatalogoAsync(long catalogoId, long usuarioId, CatalogoAprobacionDto dto) => _repo.EliminarBorradorCatalogoConPrecondicionAsync(catalogoId, usuarioId, dto?.Comentario, dto?.Version, dto?.RevisionToken);
    public Task<bool> CambiarActivacionCatalogoAsync(long catalogoId, long usuarioId, bool activar, CatalogoAprobacionDto dto) => _repo.CambiarActivacionCatalogoConPrecondicionAsync(catalogoId, usuarioId, activar, dto?.Comentario, dto?.Version, dto?.RevisionToken);

    public Task<bool> ActualizarCatalogoMatricesAsync(long id, ActualizarCatalogoMatricesDto dto, long usuarioId)
    {
        ArgumentNullException.ThrowIfNull(dto);
        if (string.IsNullOrWhiteSpace(dto.Nombre) || dto.Nombre.Trim().Length > 150)
            throw new ArgumentException("El nombre del catálogo es obligatorio y no puede exceder 150 caracteres.", nameof(dto));
        string? rol = ValidarRolSemantico(dto.RolSemantico);
        return _repo.ActualizarCatalogoMatricesAsync(id, dto.Nombre, dto.Activo, rol, usuarioId);
    }

    public Task<long> CrearElementoCatalogoMatricesAsync(long catalogoId, CrearElementoCatalogoMatricesDto dto, long usuarioId)
    {
        ArgumentNullException.ThrowIfNull(dto);
        if (string.IsNullOrWhiteSpace(dto.Codigo) || dto.Codigo.Trim().Length > 50)
            throw new ArgumentException("El código del elemento es obligatorio y no puede exceder 50 caracteres.", nameof(dto));
        if (string.IsNullOrWhiteSpace(dto.Valor) || dto.Valor.Trim().Length > 255)
            throw new ArgumentException("El valor del elemento es obligatorio y no puede exceder 255 caracteres.", nameof(dto));
        if (dto.Orden < 1)
            throw new ArgumentException("El orden del elemento debe ser mayor o igual a 1.", nameof(dto));
        return _repo.CrearElementoCatalogoMatricesAsync(catalogoId, dto.Codigo, dto.Valor, dto.Orden, usuarioId);
    }

    public Task<bool> ActualizarElementoCatalogoMatricesAsync(long id, ActualizarElementoCatalogoMatricesDto dto, long usuarioId)
    {
        ArgumentNullException.ThrowIfNull(dto);
        if (string.IsNullOrWhiteSpace(dto.Valor) || dto.Valor.Trim().Length > 255)
            throw new ArgumentException("El valor del elemento es obligatorio y no puede exceder 255 caracteres.", nameof(dto));
        if (dto.Orden < 1)
            throw new ArgumentException("El orden del elemento debe ser mayor o igual a 1.", nameof(dto));
        return _repo.ActualizarElementoCatalogoMatricesAsync(id, dto.Valor, dto.Orden, dto.Activo, usuarioId);
    }

    public Task<bool> ReordenarElementosCatalogoMatricesAsync(long catalogoId, ReordenarElementosCatalogoMatricesDto dto, long usuarioId)
    {
        ArgumentNullException.ThrowIfNull(dto);
        if (catalogoId <= 0 || dto.ElementoId <= 0 || dto.VecinoId <= 0 || dto.ElementoId == dto.VecinoId
            || dto.ElementoOrdenEsperado < 1 || dto.VecinoOrdenEsperado < 1)
            throw new ArgumentException("La identidad y el orden esperados de ambos elementos son obligatorios.", nameof(dto));
        return _repo.ReordenarElementosCatalogoMatricesAsync(catalogoId, dto, usuarioId);
    }

    private static string? ValidarRolSemantico(string? rolSemantico)
    {
        if (string.IsNullOrWhiteSpace(rolSemantico)) return null;
        string normalizado = rolSemantico.Trim().ToUpperInvariant();
        if (normalizado is not ("CAPTURA" or "CALCULO" or "MONITOREO"))
            throw new ArgumentException("La finalidad del catálogo solo admite CAPTURA, MONITOREO o CALCULO.", nameof(rolSemantico));
        return normalizado;
    }
}
