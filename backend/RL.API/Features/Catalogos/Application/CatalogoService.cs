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
    public Task<bool> DevolverABorradorAsync(long catalogoId, long usuarioId, CatalogoAprobacionDto dto) =>
        _repo.DevolverABorradorAsync(catalogoId, usuarioId, dto?.Comentario, dto?.Version, dto?.RevisionToken);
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

    public Task<CatalogoMatricesDto> GuardarCambiosCatalogoMatricesAsync(long catalogoId, GuardarCambiosCatalogoMatricesDto dto, long usuarioId)
    {
        ArgumentNullException.ThrowIfNull(dto);
        if (catalogoId <= 0)
            throw new ArgumentException("El identificador del catálogo es obligatorio.", nameof(catalogoId));
        if (string.IsNullOrWhiteSpace(dto.Nombre) || dto.Nombre.Trim().Length > 150)
            throw new ArgumentException("El nombre del catálogo es obligatorio y no puede exceder 150 caracteres.", nameof(dto));
        if (dto.Elementos is null)
            throw new ArgumentException("La colección de elementos es obligatoria.", nameof(dto));

        string? rol = ValidarRolSemantico(dto.RolSemantico);
        var codigosVistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var ordenesVistos = new HashSet<int>();
        var normalizados = new List<ElementoCatalogoCambioDto>(dto.Elementos.Count);

        foreach (ElementoCatalogoCambioDto item in dto.Elementos)
        {
            if (item is null)
                throw new ArgumentException("No se admiten elementos nulos en el guardado de cambios.", nameof(dto));

            if (item.Eliminar)
            {
                if (!item.Id.HasValue || item.Id.Value <= 0)
                    throw new ArgumentException("Solo se pueden eliminar elementos persistidos con identificador válido.", nameof(dto));
                normalizados.Add(item);
                continue;
            }

            if (string.IsNullOrWhiteSpace(item.Codigo) || item.Codigo.Trim().Length > 50)
                throw new ArgumentException("El código de cada elemento es obligatorio y no puede exceder 50 caracteres.", nameof(dto));
            if (string.IsNullOrWhiteSpace(item.Valor) || item.Valor.Trim().Length > 255)
                throw new ArgumentException("El valor de cada elemento es obligatorio y no puede exceder 255 caracteres.", nameof(dto));
            if (item.Orden < 1)
                throw new ArgumentException("El orden de cada elemento debe ser mayor o igual a 1.", nameof(dto));

            string codigoNorm = item.Codigo.Trim().ToUpperInvariant();
            if (!codigosVistos.Add(codigoNorm))
                throw new ArgumentException($"El código de elemento '{codigoNorm}' está duplicado en la solicitud.", nameof(dto));
            if (!ordenesVistos.Add(item.Orden))
                throw new ArgumentException($"El orden {item.Orden} está duplicado en la solicitud.", nameof(dto));

            normalizados.Add(new ElementoCatalogoCambioDto(
                item.Id,
                codigoNorm,
                item.Valor.Trim(),
                item.Orden,
                item.Activo,
                false));
        }

        var limpio = new GuardarCambiosCatalogoMatricesDto(
            dto.Nombre.Trim(),
            rol,
            dto.VersionEsperada,
            dto.RevisionTokenEsperado,
            normalizados);
        return _repo.GuardarCambiosCatalogoMatricesAsync(catalogoId, limpio, usuarioId);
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
