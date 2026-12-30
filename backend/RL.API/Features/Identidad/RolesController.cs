using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RL.API.Core.Security;
using RL.API.Features.Identidad.Application;
using RL.API.Features.Identidad.Contracts;
using RL.API.Features.Identidad.Persistence;
using RL.API.Infrastructure.Http;

namespace RL.API.Features.Identidad;

[ApiController]
[Route("api/roles")]
[Authorize(Roles = SystemRoles.Administrador)]
[ModuloAuthorize(2)]
[Produces("application/json")]
public sealed class RolesController : ControllerBase
{
    private readonly IRolService _rolService;
    private readonly ILogger<RolesController> _logger;

    public RolesController(IRolService rolService, ILogger<RolesController> logger)
    {
        _rolService = rolService;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> Listar([FromQuery] ConsultaRolesPaginadaDto consulta, CancellationToken cancellationToken)
    {
        var datos = await _rolService.ListarPaginadoAsync(consulta, cancellationToken);
        return Ok(new { success = true, datos });
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> ObtenerPorId(int id, CancellationToken cancellationToken)
    {
        var rol = await _rolService.ObtenerPorIdAsync(id, cancellationToken);
        return rol is null
            ? NotFound(new { success = false, mensaje = "El rol institucional solicitado no existe." })
            : Ok(new { success = true, datos = rol });
    }

    [HttpGet("{id:int}/usuarios")]
    public async Task<IActionResult> ListarUsuariosAsociados(int id, CancellationToken cancellationToken)
    {
        var usuarios = await _rolService.ListarUsuariosAsociadosAsync(id, cancellationToken);
        return usuarios is null
            ? NotFound(new { success = false, mensaje = "El rol institucional solicitado no existe." })
            : Ok(new { success = true, datos = usuarios });
    }

    [HttpPost]
    [AuditRequired("Creación de rol institucional")]
    public async Task<IActionResult> Crear([FromBody] CrearRolDto dto, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(new
            {
                success = false,
                errores = ModelState.Values.SelectMany(v => v.Errors.Select(e => e.ErrorMessage))
            });
        }

        try
        {
            var creado = await _rolService.CrearAsync(
                dto,
                ObtenerUsuarioId(),
                User.FindFirstValue(ClaimTypes.Email),
                HttpContext.GetClientIp(),
                cancellationToken);
            return CreatedAtAction(nameof(ObtenerPorId), new { id = creado.RolId }, new
            {
                success = true,
                datos = creado,
                mensaje = "Rol institucional creado exitosamente."
            });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { success = false, mensaje = ex.Message });
        }
        catch (RolConflictException ex)
        {
            return Conflict(new { success = false, mensaje = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al crear rol institucional.");
            return StatusCode(500, new { success = false, mensaje = "Error interno al crear el rol institucional." });
        }
    }

    [HttpPut("{id:int}")]
    [AuditRequired("Edición de rol institucional")]
    public async Task<IActionResult> Actualizar(int id, [FromBody] ActualizarRolDto dto, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(new
            {
                success = false,
                errores = ModelState.Values.SelectMany(v => v.Errors.Select(e => e.ErrorMessage))
            });
        }

        try
        {
            var actualizado = await _rolService.ActualizarAsync(
                id,
                dto,
                ObtenerUsuarioId(),
                User.FindFirstValue(ClaimTypes.Email),
                HttpContext.GetClientIp(),
                cancellationToken);
            return actualizado is null
                ? NotFound(new { success = false, mensaje = "El rol institucional solicitado no existe." })
                : Ok(new { success = true, datos = actualizado, mensaje = "Rol institucional actualizado exitosamente." });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { success = false, mensaje = ex.Message });
        }
        catch (RolConflictException ex)
        {
            return Conflict(new { success = false, mensaje = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al actualizar rol institucional {RolId}.", id);
            return StatusCode(500, new { success = false, mensaje = "Error interno al actualizar el rol institucional." });
        }
    }

    [HttpPut("{id:int}/estado")]
    [AuditRequired("Cambio de estado de rol institucional")]
    public async Task<IActionResult> ActualizarEstado(int id, [FromBody] EstadoRolDto dto, CancellationToken cancellationToken)
    {
        try
        {
            var actualizado = await _rolService.ActualizarEstadoAsync(
                id,
                dto.Activo,
                ObtenerUsuarioId(),
                User.FindFirstValue(ClaimTypes.Email),
                HttpContext.GetClientIp(),
                cancellationToken);
            return actualizado is null
                ? NotFound(new { success = false, mensaje = "El rol institucional solicitado no existe." })
                : Ok(new
                {
                    success = true,
                    datos = actualizado,
                    mensaje = dto.Activo ? "Rol institucional activado exitosamente." : "Rol institucional desactivado exitosamente."
                });
        }
        catch (RolConflictException ex)
        {
            return Conflict(new { success = false, mensaje = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al cambiar estado del rol institucional {RolId}.", id);
            return StatusCode(500, new { success = false, mensaje = "Error interno al actualizar el estado del rol." });
        }
    }

    [HttpDelete("{id:int}")]
    [AuditRequired("Eliminación de rol institucional")]
    public async Task<IActionResult> Eliminar(int id, CancellationToken cancellationToken)
    {
        try
        {
            bool eliminado = await _rolService.EliminarAsync(
                id,
                ObtenerUsuarioId(),
                User.FindFirstValue(ClaimTypes.Email),
                HttpContext.GetClientIp(),
                cancellationToken);
            return eliminado
                ? Ok(new { success = true, mensaje = "Rol institucional eliminado exitosamente." })
                : NotFound(new { success = false, mensaje = "El rol institucional solicitado no existe." });
        }
        catch (RolConflictException ex)
        {
            return Conflict(new { success = false, mensaje = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al eliminar rol institucional {RolId}.", id);
            return StatusCode(500, new { success = false, mensaje = "Error interno al eliminar el rol institucional." });
        }
    }

    private long ObtenerUsuarioId() => long.TryParse(
        User.FindFirstValue(ClaimTypes.NameIdentifier),
        NumberStyles.None,
        CultureInfo.InvariantCulture,
        out long id) && id > 0
        ? id
        : throw new UnauthorizedAccessException("No se pudo resolver el usuario autenticado.");
}
