using System;
using System.Collections.Generic;

namespace RL.API.Features.MatricesRiesgos.Contracts;

public sealed class EvaluacionesConsolidadasPaginadasDto
{
    public List<EvaluacionConsolidadaItemDto> Items { get; set; } = new();
    public int Pagina { get; set; }
    public int RegistrosPorPagina { get; set; }
    public int TotalEvaluaciones { get; set; }
    public int TotalRiesgos { get; set; }
    public int TotalBorrador { get; set; }
    public int TotalEnRevision { get; set; }
    public int TotalAprobadas { get; set; }
    public int TotalRegistros => TotalEvaluaciones;
    public int TotalPaginas => RegistrosPorPagina > 0
        ? (int)Math.Ceiling((double)TotalEvaluaciones / RegistrosPorPagina)
        : 0;
    public string ModoAplicado { get; set; } = "PREDETERMINADA";
    public long? FamiliaResueltaId { get; set; }
    public string? FamiliaResueltaCodigo { get; set; }
    public string? FamiliaResueltaNombre { get; set; }
    public bool SinFamiliaPredeterminada { get; set; }
    public long? VersionResueltaId { get; set; }
    public EvaluacionesConsolidadasOpcionesDto? Opciones { get; set; }
}

public sealed class EvaluacionesConsolidadasOpcionesDto
{
    public List<FamiliaOpcionConsolidadaDto> Familias { get; set; } = new();
    public List<VersionOpcionConsolidadaDto> Versiones { get; set; } = new();
    public List<RegistradorOpcionConsolidadaDto> Registradores { get; set; } = new();
}

public sealed class FamiliaOpcionConsolidadaDto
{
    public long FamiliaId { get; set; }
    public string Codigo { get; set; } = string.Empty;
    public string Nombre { get; set; } = string.Empty;
    public bool Activa { get; set; }
    public bool Archivada { get; set; }
    public bool Predeterminada { get; set; }
    public int TotalEvaluaciones { get; set; }
}

public sealed class VersionOpcionConsolidadaDto
{
    public long VerId { get; set; }
    public long FamiliaId { get; set; }
    public string Codigo { get; set; } = string.Empty;
    public int VersionNumero { get; set; }
    public string VersionEtiqueta => $"v{VersionNumero}";
    public string Estado { get; set; } = string.Empty;
    public bool Vigente { get; set; }
    public int TotalEvaluaciones { get; set; }
    public bool IncluyeIndicadoresCalculoInstitucional { get; set; }
}

public sealed class RegistradorOpcionConsolidadaDto
{
    public long RegistradorId { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string? Email { get; set; }
    public int TotalEvaluaciones { get; set; }
}
