using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using RL.API.Features.Catalogos.Application;
using RL.API.Features.Catalogos.Contracts;
using RL.API.Core.Security;
using System.Security.Claims;
using System.Globalization;

namespace RL.API.Features.Catalogos;

[ApiController]
[Route("api/[controller]")]
[Authorize]
[Produces("application/json")]
public class CatalogosController : ControllerBase
{
    private readonly ICatalogoService _service;

    public CatalogosController(ICatalogoService service)
    {
        _service = service;
    }

    [HttpGet("roles")]
    [ModuloAuthorize(2)]
    public async Task<IActionResult> Roles()
    {
        var roles = await _service.ObtenerRolesAsync();
        return Ok(new { success = true, datos = roles.Select(r => new { rolId = r.Key, rolNombre = r.Value }) });
    }

    [HttpGet("dominios")]
    [ModuloAuthorize(2)]
    public async Task<IActionResult> Dominios()
    {
        var doms = await _service.ObtenerDominiosAsync();
        return Ok(new { success = true, datos = doms.Select(d => new { domId = d.Key, domNombre = d.Value }) });
    }

    [HttpGet("modulos")]
    public async Task<IActionResult> Modulos()
    {
        var mods = await _service.ObtenerModulosAsync();
        return Ok(new { 
            success = true, 
            datos = mods.Select(m => new { 
                modId = m.ModId, 
                modNombre = m.ModNombre, 
                modDescripcion = m.ModDescripcion, 
                modRuta = m.ModRuta, 
                modIcono = m.ModIcono, 
                modSeccion = m.ModSeccion 
            }) 
        });
    }

    [HttpGet("matrices")]
    [ModuloAuthorize(2, 10)]
    public async Task<IActionResult> Matrices([FromQuery] bool incluirInactivos = false)
    {
        if (incluirInactivos && !User.IsInRole(SystemRoles.Administrador))
            return StatusCode(StatusCodes.Status403Forbidden, new
            {
                success = false,
                mensaje = "El inventario inactivo requiere rol ADMINISTRADOR."
            });

        return Ok(await _service.ListarMatricesAsync(incluirInactivos));
    }

    [HttpGet("matrices/biblioteca")]
    [ModuloAuthorize(2, 10)]
    public Task<IActionResult> BibliotecaAprobada() =>
        EjecutarMutacionAsync(() => _service.ListarBibliotecaAprobadaAsync());

    [HttpGet("matrices/biblioteca/administracion")]
    [Authorize(Roles = SystemRoles.Administrador)]
    [ModuloAuthorize(2, 10)]
    public async Task<IActionResult> BibliotecaAdministracion() => Ok(await _service.ListarBibliotecaAdministracionAsync());

    [HttpPost("matrices")]
    [Authorize(Roles = SystemRoles.Administrador)]
    [ModuloAuthorize(2, 10)]
    [AuditRequired("Creación de borrador de catálogo institucional")]
    public Task<IActionResult> CrearMatriz([FromBody] CrearCatalogoMatricesDto dto) =>
        EjecutarMutacionAsync(() => _service.CrearCatalogoMatricesAsync(dto, ObtenerUsuarioId()));

    [HttpPost("matrices/{id:long}/versiones")]
    [Authorize(Roles = SystemRoles.Administrador)]
    [ModuloAuthorize(2, 10)]
    [AuditRequired("Creación de versión candidata de catálogo institucional")]
    public Task<IActionResult> CrearVersion(long id) =>
        EjecutarMutacionAsync(() => _service.CrearVersionCatalogoAsync(id, ObtenerUsuarioId()));

    [HttpPost("matrices/{id:long}/revision")]
    [Authorize(Roles = SystemRoles.Administrador)]
    [ModuloAuthorize(2, 10)]
    [AuditRequired("Envío de borrador de catálogo a revisión")]
    public Task<IActionResult> EnviarARevision(long id, [FromBody] CatalogoAprobacionDto dto) =>
        EjecutarMutacionAsync(() => _service.EnviarARevisionAsync(id, ObtenerUsuarioId(), dto));

    [HttpPost("matrices/{id:long}/devolver-borrador")]
    [Authorize(Roles = SystemRoles.Administrador)]
    [ModuloAuthorize(2, 10)]
    [AuditRequired("Devolución de catálogo en revisión a borrador")]
    public Task<IActionResult> DevolverABorrador(long id, [FromBody] CatalogoAprobacionDto dto) =>
        EjecutarMutacionAsync(() => _service.DevolverABorradorAsync(id, ObtenerUsuarioId(), dto));

    [HttpPost("matrices/{id:long}/aprobar")]
    [Authorize(Roles = SystemRoles.Administrador)]
    [ModuloAuthorize(2, 10)]
    [AuditRequired("Aprobación y publicación de catálogo institucional")]
    public Task<IActionResult> Aprobar(long id, [FromBody] CatalogoAprobacionDto dto) =>
        EjecutarMutacionAsync(() => _service.AprobarCatalogoAsync(id, ObtenerUsuarioId(), dto));

    [HttpPost("matrices/{id:long}/retirar")]
    [Authorize(Roles = SystemRoles.Administrador)]
    [ModuloAuthorize(2, 10)]
    [AuditRequired("Retiro lógico de catálogo institucional")]
    public Task<IActionResult> Retirar(long id, [FromBody] CatalogoAprobacionDto? dto = null) =>
        EjecutarMutacionAsync(() => string.Equals(dto?.Accion?.Trim(), "DISCARD_DRAFT", StringComparison.OrdinalIgnoreCase)
            ? _service.DescartarBorradorCatalogoAsync(id, ObtenerUsuarioId(), dto ?? new CatalogoAprobacionDto())
            : _service.RetirarCatalogoAsync(id, ObtenerUsuarioId(), dto ?? new CatalogoAprobacionDto()));

    [HttpPost("matrices/{id:long}/eliminar-borrador")]
    [Authorize(Roles = SystemRoles.Administrador)]
    [ModuloAuthorize(2, 10)]
    [AuditRequired("Eliminación física de borrador de catálogo institucional")]
    public Task<IActionResult> EliminarBorrador(long id, [FromBody] CatalogoAprobacionDto? dto = null) =>
        EjecutarMutacionAsync(() => _service.EliminarBorradorCatalogoAsync(id, ObtenerUsuarioId(), dto ?? new CatalogoAprobacionDto()));

    [HttpPost("matrices/{id:long}/activar")]
    [Authorize(Roles = SystemRoles.Administrador)]
    [ModuloAuthorize(2, 10)]
    [AuditRequired("Activación de catálogo institucional")]
    public Task<IActionResult> Activar(long id, [FromBody] CatalogoAprobacionDto? dto = null) =>
        EjecutarMutacionAsync(() => _service.CambiarActivacionCatalogoAsync(id, ObtenerUsuarioId(), true, dto ?? new CatalogoAprobacionDto()));

    [HttpPost("matrices/{id:long}/desactivar")]
    [Authorize(Roles = SystemRoles.Administrador)]
    [ModuloAuthorize(2, 10)]
    [AuditRequired("Desactivación de catálogo institucional")]
    public Task<IActionResult> Desactivar(long id, [FromBody] CatalogoAprobacionDto? dto = null) =>
        EjecutarMutacionAsync(() => _service.CambiarActivacionCatalogoAsync(id, ObtenerUsuarioId(), false, dto ?? new CatalogoAprobacionDto()));

    [HttpPut("matrices/{id:long}")]
    [Authorize(Roles = SystemRoles.Administrador)]
    [ModuloAuthorize(2, 10)]
    [AuditRequired("Edición de borrador de catálogo institucional")]
    public Task<IActionResult> ActualizarMatriz(long id, [FromBody] ActualizarCatalogoMatricesDto dto) =>
        EjecutarMutacionAsync(() => _service.ActualizarCatalogoMatricesAsync(id, dto, ObtenerUsuarioId()));

    [HttpPost("matrices/{id:long}/elementos")]
    [Authorize(Roles = SystemRoles.Administrador)]
    [ModuloAuthorize(2, 10)]
    [AuditRequired("Adición de elemento a catálogo institucional")]
    public Task<IActionResult> CrearElemento(long id, [FromBody] CrearElementoCatalogoMatricesDto dto) =>
        EjecutarMutacionAsync(() => _service.CrearElementoCatalogoMatricesAsync(id, dto, ObtenerUsuarioId()));

    [HttpPut("matrices/elementos/{id:long}")]
    [Authorize(Roles = SystemRoles.Administrador)]
    [ModuloAuthorize(2, 10)]
    [AuditRequired("Edición de elemento de catálogo institucional")]
    public Task<IActionResult> ActualizarElemento(long id, [FromBody] ActualizarElementoCatalogoMatricesDto dto) =>
        EjecutarMutacionAsync(() => _service.ActualizarElementoCatalogoMatricesAsync(id, dto, ObtenerUsuarioId()));

    [HttpPost("matrices/{catalogoId:long}/elementos/reordenar")]
    [Authorize(Roles = SystemRoles.Administrador)]
    [ModuloAuthorize(2, 10)]
    [AuditRequired("Reordenamiento transaccional de elementos de catálogo institucional")]
    public Task<IActionResult> ReordenarElementos(long catalogoId, [FromBody] ReordenarElementosCatalogoMatricesDto dto) =>
        EjecutarMutacionAsync(() => _service.ReordenarElementosCatalogoMatricesAsync(catalogoId, dto, ObtenerUsuarioId()));

    [HttpPut("matrices/{id:long}/guardar-cambios")]
    [Authorize(Roles = SystemRoles.Administrador)]
    [ModuloAuthorize(2, 10)]
    [AuditRequired("Guardado transaccional de cambios de catálogo institucional")]
    public Task<IActionResult> GuardarCambios(long id, [FromBody] GuardarCambiosCatalogoMatricesDto dto) =>
        EjecutarMutacionAsync(() => _service.GuardarCambiosCatalogoMatricesAsync(id, dto, ObtenerUsuarioId()));

    private async Task<IActionResult> EjecutarMutacionAsync<T>(Func<Task<T>> operacion)
    {
        try
        {
            return Ok(await operacion());
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { success = false, mensaje = ex.Message });
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { success = false, mensaje = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { success = false, mensaje = ex.Message });
        }
    }

    private long ObtenerUsuarioId() => long.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), NumberStyles.None, CultureInfo.InvariantCulture, out long id) && id > 0
        ? id
        : throw new UnauthorizedAccessException("No se pudo resolver el usuario autenticado.");
}
