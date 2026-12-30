using RL.API.Features.Identidad.Contracts;

namespace RL.API.Features.Identidad.Persistence;

public sealed class RolConflictException : InvalidOperationException
{
    public RolConflictException(string message) : base(message) { }
    public RolConflictException(string message, Exception innerException) : base(message, innerException) { }
}

public interface IRolRepository
{
    Task<RolesPaginadosDto> ListarPaginadoAsync(ConsultaRolesPaginadaDto consulta, CancellationToken cancellationToken = default);
    Task<RolResumenDto?> ObtenerPorIdAsync(int rolId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RolUsuarioAsociadoDto>> ListarUsuariosAsociadosAsync(int rolId, CancellationToken cancellationToken = default);
    Task<bool> ExisteNombreDuplicadoAsync(string nombreNormalizado, int? excluirRolId = null, CancellationToken cancellationToken = default);
    Task<bool> ExisteRolActivoAsync(int rolId, CancellationToken cancellationToken = default);
    Task<int> CrearAsync(string nombre, string? descripcion, CancellationToken cancellationToken = default);
    Task<bool> ActualizarAsync(int rolId, string nombre, string? descripcion, CancellationToken cancellationToken = default);
    Task<bool> ActualizarEstadoAsync(int rolId, bool activo, CancellationToken cancellationToken = default);
    Task<bool> EliminarAsync(int rolId, CancellationToken cancellationToken = default);
}
