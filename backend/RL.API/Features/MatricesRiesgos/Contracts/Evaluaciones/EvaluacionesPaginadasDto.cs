using System;
using System.Collections.Generic;

namespace RL.API.Features.MatricesRiesgos.Contracts;

public sealed class EvaluacionesPaginadasDto
{
    public List<EvaluacionRiesgoResumenDto> Items { get; set; } = new();
    public int Pagina { get; set; }
    public int RegistrosPorPagina { get; set; }
    public int TotalRegistros { get; set; }
    public int TotalPaginas => RegistrosPorPagina > 0
        ? (int)Math.Ceiling((double)TotalRegistros / RegistrosPorPagina)
        : 0;
    public string? ModoAplicado { get; set; }
    public long? FamiliaResueltaId { get; set; }
    public string? FamiliaResueltaCodigo { get; set; }
    public string? FamiliaResueltaNombre { get; set; }
    public bool SinFamiliaPredeterminada { get; set; }
    public long? VersionResueltaId { get; set; }
    public EvaluacionesConsolidadasOpcionesDto? Opciones { get; set; }
    public int? TotalBorrador { get; set; }
    public int? TotalEnRevision { get; set; }
    public int? TotalAprobadas { get; set; }
}
