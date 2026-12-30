using System.ComponentModel.DataAnnotations;
using RL.API.Shared.Results;

namespace RL.API.Features.Identidad.Contracts;

public sealed class RolResumenDto
{
    public int RolId { get; set; }
    public string RolNombre { get; set; } = string.Empty;
    public string? RolDescripcion { get; set; }
    public bool RolActivo { get; set; }
    public DateTime RolFechaCreacion { get; set; }
    public bool EsReservado { get; set; }
    public int TotalUsuarios { get; set; }
    public int UsuariosActivos { get; set; }
    public int UsuariosInactivos { get; set; }
}

public sealed class RolUsuarioAsociadoDto
{
    public string Uid { get; set; } = string.Empty;
    public string Nombre { get; set; } = string.Empty;
    public string Apellido { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public bool Activo { get; set; }
    public int EsUsuarioDominio { get; set; }
    public string? UsuarioDominio { get; set; }
    public string? Dominio { get; set; }
}

public sealed class ConsultaRolesPaginadaDto
{
    public int Pagina { get; set; } = 1;
    public int TamanoPagina { get; set; } = 25;
    public string? Buscar { get; set; }
    public string Estado { get; set; } = "todos";
    public string Orden { get; set; } = "nombre";
    public string Direccion { get; set; } = "asc";
}

public sealed class RolesPaginadosDto : PaginadoDto<RolResumenDto>
{
}

public sealed class CrearRolDto
{
    [Required(ErrorMessage = "El nombre del rol es obligatorio.")]
    [StringLength(50, MinimumLength = 2, ErrorMessage = "El nombre del rol debe tener entre 2 y 50 caracteres.")]
    public string RolNombre { get; set; } = string.Empty;

    [StringLength(200, ErrorMessage = "La descripción del rol no puede exceder 200 caracteres.")]
    public string? RolDescripcion { get; set; }
}

public sealed class ActualizarRolDto
{
    [Required(ErrorMessage = "El nombre del rol es obligatorio.")]
    [StringLength(50, MinimumLength = 2, ErrorMessage = "El nombre del rol debe tener entre 2 y 50 caracteres.")]
    public string RolNombre { get; set; } = string.Empty;

    [StringLength(200, ErrorMessage = "La descripción del rol no puede exceder 200 caracteres.")]
    public string? RolDescripcion { get; set; }
}

public sealed class EstadoRolDto
{
    public bool Activo { get; set; }
}
