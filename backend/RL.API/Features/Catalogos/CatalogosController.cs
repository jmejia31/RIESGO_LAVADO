using Microsoft.AspNetCore.Authorization;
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
    [ModuloAuthorize(2)]
    public async Task<IActionResult> Matrices([FromQuery] bool incluirInactivos = false) => Ok(await _service.ListarMatricesAsync(incluirInactivos));

    [HttpGet("matrices/biblioteca")]
    [ModuloAuthorize(2)]
    public async Task<IActionResult> BibliotecaAprobada() => Ok(await _service.ListarBibliotecaAprobadaAsync());

    [HttpGet("matrices/biblioteca/administracion")]
    [ModuloAuthorize(2)]
    public async Task<IActionResult> BibliotecaAdministracion() => Ok(await _service.ListarBibliotecaAdministracionAsync());

    [HttpPost("matrices")]
    [Authorize(Roles = SystemRoles.Administrador)]
    [ModuloAuthorize(2)]
    [AuditRequired("Creación de borrador de catálogo institucional")]
    public async Task<IActionResult> CrearMatriz([FromBody] CrearCatalogoMatricesDto dto) => Ok(await _service.CrearCatalogoMatricesAsync(dto, ObtenerUsuarioId()));

    [HttpPost("matrices/{id:long}/versiones")]
    [Authorize(Roles = SystemRoles.Administrador)]
    [ModuloAuthorize(2)]
    [AuditRequired("Creación de versión candidata de catálogo institucional")]
    public async Task<IActionResult> CrearVersion(long id) => Ok(await _service.CrearVersionCatalogoAsync(id, ObtenerUsuarioId()));

    [HttpPost("matrices/{id:long}/revision")]
    [Authorize(Roles = SystemRoles.Administrador)]
    [ModuloAuthorize(2)]
    [AuditRequired("Envío de borrador de catálogo a revisión")]
    public async Task<IActionResult> EnviarARevision(long id, [FromBody] CatalogoAprobacionDto dto) => Ok(await _service.EnviarARevisionAsync(id, ObtenerUsuarioId(), dto));

    [HttpPost("matrices/{id:long}/aprobar")]
    [Authorize(Roles = SystemRoles.Administrador)]
    [ModuloAuthorize(2)]
    [AuditRequired("Aprobación y publicación de catálogo institucional")]
    public async Task<IActionResult> Aprobar(long id, [FromBody] CatalogoAprobacionDto dto) => Ok(await _service.AprobarCatalogoAsync(id, ObtenerUsuarioId(), dto));

    [HttpPut("matrices/{id:long}")]
    [Authorize(Roles = SystemRoles.Administrador)]
    [ModuloAuthorize(2)]
    [AuditRequired("Edición de borrador de catálogo institucional")]
    public async Task<IActionResult> ActualizarMatriz(long id, [FromBody] ActualizarCatalogoMatricesDto dto) => Ok(await _service.ActualizarCatalogoMatricesAsync(id, dto, ObtenerUsuarioId()));

    [HttpPost("matrices/{id:long}/elementos")]
    [Authorize(Roles = SystemRoles.Administrador)]
    [ModuloAuthorize(2)]
    [AuditRequired("Adición de elemento a catálogo institucional")]
    public async Task<IActionResult> CrearElemento(long id, [FromBody] CrearElementoCatalogoMatricesDto dto) => Ok(await _service.CrearElementoCatalogoMatricesAsync(id, dto, ObtenerUsuarioId()));

    [HttpPut("matrices/elementos/{id:long}")]
    [Authorize(Roles = SystemRoles.Administrador)]
    [ModuloAuthorize(2)]
    [AuditRequired("Edición de elemento de catálogo institucional")]
    public async Task<IActionResult> ActualizarElemento(long id, [FromBody] ActualizarElementoCatalogoMatricesDto dto) => Ok(await _service.ActualizarElementoCatalogoMatricesAsync(id, dto, ObtenerUsuarioId()));

    private long ObtenerUsuarioId() => long.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), NumberStyles.None, CultureInfo.InvariantCulture, out long id) && id > 0
        ? id
        : throw new UnauthorizedAccessException("No se pudo resolver el usuario autenticado.");
}
