using RL.API.Features.Identidad.Contracts;

namespace RL.API.Features.Identidad.Application;

public interface IRolService
{
    Task<RolesPaginadosDto> ListarPaginadoAsync(ConsultaRolesPaginadaDto consulta, CancellationToken cancellationToken = default);
    Task<RolResumenDto?> ObtenerPorIdAsync(int rolId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RolUsuarioAsociadoDto>?> ListarUsuariosAsociadosAsync(int rolId, CancellationToken cancellationToken = default);
    Task<RolResumenDto> CrearAsync(CrearRolDto dto, long usuarioId, string? emailUsuario, string? ip, CancellationToken cancellationToken = default);
    Task<RolResumenDto?> ActualizarAsync(int rolId, ActualizarRolDto dto, long usuarioId, string? emailUsuario, string? ip, CancellationToken cancellationToken = default);
    Task<RolResumenDto?> ActualizarEstadoAsync(int rolId, bool activo, long usuarioId, string? emailUsuario, string? ip, CancellationToken cancellationToken = default);
    Task<bool> EliminarAsync(int rolId, long usuarioId, string? emailUsuario, string? ip, CancellationToken cancellationToken = default);
}
