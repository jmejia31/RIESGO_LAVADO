using System;

namespace RL.API.Features.MatricesRiesgos.Contracts;

public sealed class EvaluacionConsolidadaItemDto
{
    public long EvaId { get; set; }
    public long EvaRiesgoId { get; set; }
    public string RiesgoCodigo { get; set; } = string.Empty;
    public string RiesgoNombre { get; set; } = string.Empty;
    public long FamiliaId { get; set; }
    public string FamiliaCodigo { get; set; } = string.Empty;
    public string FamiliaNombre { get; set; } = string.Empty;
    public bool FamiliaActiva { get; set; }
    public bool FamiliaArchivada { get; set; }
    public long EvaVersionId { get; set; }
    public string VersionCodigo { get; set; } = string.Empty;
    public int VersionNumero { get; set; }
    public string VersionEtiqueta => $"v{VersionNumero}";
    public string VersionEstado { get; set; } = string.Empty;
    public bool VersionVigente { get; set; }
    public long RegistradorId { get; set; }
    public string RegistradorNombre { get; set; } = string.Empty;
    public string? RegistradorEmail { get; set; }
    public string Estado { get; set; } = string.Empty;
    public DateTime FechaRegistro { get; set; }
    public bool TieneProyeccion { get; set; }
    public int? Vri { get; set; }
    public int? Vrr { get; set; }
    public string? NivelResidual { get; set; }
}
