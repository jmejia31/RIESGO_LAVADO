using System.Globalization;
using Newtonsoft.Json;
using RL.API.Features.Auditoria.Persistence;
using RL.API.Features.Identidad.Contracts;
using RL.API.Features.Identidad.Persistence;

namespace RL.API.Features.Identidad.Application;

public sealed class RolService : IRolService
{
    private const string AuditTable = "RL_ROLES";
    private const string AuditModule = "AdminRoles";

    private readonly IRolRepository _rolRepo;
    private readonly IAuditoriaRepository _auditoriaRepo;

    public RolService(IRolRepository rolRepo, IAuditoriaRepository auditoriaRepo)
    {
        _rolRepo = rolRepo;
        _auditoriaRepo = auditoriaRepo;
    }

    public Task<RolesPaginadosDto> ListarPaginadoAsync(ConsultaRolesPaginadaDto consulta, CancellationToken cancellationToken = default)
        => _rolRepo.ListarPaginadoAsync(consulta ?? new ConsultaRolesPaginadaDto(), cancellationToken);

    public Task<RolResumenDto?> ObtenerPorIdAsync(int rolId, CancellationToken cancellationToken = default)
        => rolId <= 0 ? Task.FromResult<RolResumenDto?>(null) : _rolRepo.ObtenerPorIdAsync(rolId, cancellationToken);

    public async Task<IReadOnlyList<RolUsuarioAsociadoDto>?> ListarUsuariosAsociadosAsync(int rolId, CancellationToken cancellationToken = default)
    {
        if (rolId <= 0) return null;
        var rol = await _rolRepo.ObtenerPorIdAsync(rolId, cancellationToken);
        if (rol is null) return null;
        return await _rolRepo.ListarUsuariosAsociadosAsync(rolId, cancellationToken);
    }

    public async Task<RolResumenDto> CrearAsync(
        CrearRolDto dto,
        long usuarioId,
        string? emailUsuario,
        string? ip,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dto);
        string nombre = NormalizarNombre(dto.RolNombre);
        string? descripcion = NormalizarDescripcion(dto.RolDescripcion);

        if (await _rolRepo.ExisteNombreDuplicadoAsync(nombre, null, cancellationToken))
        {
            throw new RolConflictException("Ya existe un rol institucional con ese nombre.");
        }

        int newId = await _rolRepo.CrearAsync(nombre, descripcion, cancellationToken);
        var creado = await _rolRepo.ObtenerPorIdAsync(newId, cancellationToken)
            ?? new RolResumenDto
            {
                RolId = newId,
                RolNombre = nombre,
                RolDescripcion = descripcion,
                RolActivo = true,
                RolFechaCreacion = DateTime.Now,
                EsReservado = newId == RolRepository.ReservedAdministratorRoleId
            };

        await _auditoriaRepo.RegistrarAsync(
            AuditTable,
            newId.ToString(CultureInfo.InvariantCulture),
            "INSERT",
            null,
            JsonConvert.SerializeObject(AuditSnapshot(creado)),
            usuarioId,
            emailUsuario,
            ip,
            AuditModule);

        return creado;
    }

    public async Task<RolResumenDto?> ActualizarAsync(
        int rolId,
        ActualizarRolDto dto,
        long usuarioId,
        string? emailUsuario,
        string? ip,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dto);
        if (rolId <= 0) return null;

        var existente = await _rolRepo.ObtenerPorIdAsync(rolId, cancellationToken);
        if (existente is null) return null;

        string nombre = NormalizarNombre(dto.RolNombre);
        string? descripcion = NormalizarDescripcion(dto.RolDescripcion);

        if (rolId == RolRepository.ReservedAdministratorRoleId
            && !string.Equals(existente.RolNombre.Trim(), nombre, StringComparison.Ordinal))
        {
            throw new RolConflictException("No está permitido modificar el nombre del rol institucional ADMINISTRADOR.");
        }

        if (await _rolRepo.ExisteNombreDuplicadoAsync(nombre, rolId, cancellationToken))
        {
            throw new RolConflictException("Ya existe otro rol institucional con ese nombre.");
        }

        string nombreFinal = rolId == RolRepository.ReservedAdministratorRoleId ? existente.RolNombre : nombre;
        bool actualizado = await _rolRepo.ActualizarAsync(rolId, nombreFinal, descripcion, cancellationToken);
        if (!actualizado) return null;

        var posterior = await _rolRepo.ObtenerPorIdAsync(rolId, cancellationToken)
            ?? new RolResumenDto
            {
                RolId = rolId,
                RolNombre = nombreFinal,
                RolDescripcion = descripcion,
                RolActivo = existente.RolActivo,
                RolFechaCreacion = existente.RolFechaCreacion,
                EsReservado = existente.EsReservado,
                TotalUsuarios = existente.TotalUsuarios,
                UsuariosActivos = existente.UsuariosActivos,
                UsuariosInactivos = existente.UsuariosInactivos
            };

        await _auditoriaRepo.RegistrarAsync(
            AuditTable,
            rolId.ToString(CultureInfo.InvariantCulture),
            "UPDATE",
            JsonConvert.SerializeObject(AuditSnapshot(existente)),
            JsonConvert.SerializeObject(AuditSnapshot(posterior)),
            usuarioId,
            emailUsuario,
            ip,
            AuditModule);

        return posterior;
    }

    public async Task<RolResumenDto?> ActualizarEstadoAsync(
        int rolId,
        bool activo,
        long usuarioId,
        string? emailUsuario,
        string? ip,
        CancellationToken cancellationToken = default)
    {
        if (rolId <= 0) return null;

        var existente = await _rolRepo.ObtenerPorIdAsync(rolId, cancellationToken);
        if (existente is null) return null;

        if (rolId == RolRepository.ReservedAdministratorRoleId && !activo)
        {
            throw new RolConflictException("No está permitido desactivar el rol institucional ADMINISTRADOR.");
        }

        if (!activo && existente.UsuariosActivos > 0)
        {
            throw new RolConflictException(
                $"No se puede desactivar el rol porque tiene {existente.UsuariosActivos} usuario(s) activo(s) asociado(s).");
        }

        bool actualizado = await _rolRepo.ActualizarEstadoAsync(rolId, activo, cancellationToken);
        if (!actualizado) return null;

        var posterior = await _rolRepo.ObtenerPorIdAsync(rolId, cancellationToken)
            ?? new RolResumenDto
            {
                RolId = rolId,
                RolNombre = existente.RolNombre,
                RolDescripcion = existente.RolDescripcion,
                RolActivo = activo,
                RolFechaCreacion = existente.RolFechaCreacion,
                EsReservado = existente.EsReservado,
                TotalUsuarios = existente.TotalUsuarios,
                UsuariosActivos = existente.UsuariosActivos,
                UsuariosInactivos = existente.UsuariosInactivos
            };

        await _auditoriaRepo.RegistrarAsync(
            AuditTable,
            rolId.ToString(CultureInfo.InvariantCulture),
            "UPDATE",
            JsonConvert.SerializeObject(AuditSnapshot(existente)),
            JsonConvert.SerializeObject(AuditSnapshot(posterior)),
            usuarioId,
            emailUsuario,
            ip,
            AuditModule);

        return posterior;
    }

    public async Task<bool> EliminarAsync(
        int rolId,
        long usuarioId,
        string? emailUsuario,
        string? ip,
        CancellationToken cancellationToken = default)
    {
        if (rolId <= 0) return false;

        var existente = await _rolRepo.ObtenerPorIdAsync(rolId, cancellationToken);
        if (existente is null) return false;

        if (rolId == RolRepository.ReservedAdministratorRoleId)
        {
            throw new RolConflictException("No está permitido eliminar el rol institucional ADMINISTRADOR.");
        }

        if (existente.TotalUsuarios > 0)
        {
            throw new RolConflictException(
                $"No se puede eliminar el rol porque tiene {existente.TotalUsuarios} usuario(s) asociado(s).");
        }

        bool eliminado = await _rolRepo.EliminarAsync(rolId, cancellationToken);
        if (!eliminado) return false;

        await _auditoriaRepo.RegistrarAsync(
            AuditTable,
            rolId.ToString(CultureInfo.InvariantCulture),
            "DELETE",
            JsonConvert.SerializeObject(AuditSnapshot(existente)),
            null,
            usuarioId,
            emailUsuario,
            ip,
            AuditModule);

        return true;
    }

    private static string NormalizarNombre(string? nombre)
    {
        string trimmed = (nombre ?? string.Empty).Trim();
        if (trimmed.Length < 2 || trimmed.Length > 50)
        {
            throw new ArgumentException("El nombre del rol es obligatorio y debe tener entre 2 y 50 caracteres.");
        }

        return trimmed;
    }

    private static string? NormalizarDescripcion(string? descripcion)
    {
        if (string.IsNullOrWhiteSpace(descripcion))
        {
            return null;
        }

        string trimmed = descripcion.Trim();
        if (trimmed.Length > 200)
        {
            throw new ArgumentException("La descripción del rol no puede exceder 200 caracteres.");
        }

        return trimmed;
    }

    private static object AuditSnapshot(RolResumenDto rol) => new
    {
        rol.RolId,
        rol.RolNombre,
        rol.RolDescripcion,
        rol.RolActivo,
        rol.EsReservado,
        rol.TotalUsuarios,
        rol.UsuariosActivos
    };
}
