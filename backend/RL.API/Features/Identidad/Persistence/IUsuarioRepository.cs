using RL.API.Features.Identidad.Contracts;
using RL.API.Features.Identidad.Domain;

namespace RL.API.Features.Identidad.Persistence;

public interface IUsuarioRepository
{
    Task<Usuario?> ObtenerPorEmailAsync(string email);
    Task<Usuario?> ObtenerPorLoginAsync(string identifier);
    Task<Usuario?> ObtenerPorIdAsync(long id);
    Task<long> CrearAsync(CrearUsuarioDto dto, string hash, string salt);
    Task<bool> ActualizarPasswordAsync(long usrId, string hash, string salt);
    Task<bool> ForzarCambioPasswordAsync(long usrId, string hash, string salt);
    Task<long?> BuscarUsuarioIdPorRefreshTokenAsync(string token);
    Task<string?> ObtenerRefreshTokenAsync(long usrId, string token);
    Task GuardarRefreshTokenAsync(long usrId, string token, double expirationDays, string? ip);
    Task<bool> RotarRefreshTokenAsync(long usrId, string tokenActual, string tokenNuevo, double expirationDays, string? ip);
    Task<bool> RevocarRefreshTokenAsync(string token);
    Task RevocarTodosTokensAsync(long usrId);
    Task<UsuariosPaginadosDto> ListarPaginadoAsync(ConsultaUsuariosPaginadaDto consulta);
    Task<bool> ActualizarAsync(long id, ActualizarUsuarioDto dto, string? hash, string? salt);
    Task<bool> ActualizarEstadoAsync(long id, bool activo);
    Task<List<int>> ObtenerModulosIdsPorUsuarioAsync(long usrId);
    Task<List<int>> ObtenerModulosActivosIdsPorUsuarioAsync(long usrId);
    Task RegistrarIntentoFallidoAsync(long usrId, int nuevosIntentos, DateTime? fechaBloqueo);
    Task RestablecerIntentosAsync(long usrId);
}
