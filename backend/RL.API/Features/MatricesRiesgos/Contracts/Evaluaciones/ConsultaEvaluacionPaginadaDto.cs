namespace RL.API.Features.MatricesRiesgos.Contracts;

public sealed class ConsultaEvaluacionPaginadaDto
{
    public int Pagina { get; set; } = 1;
    public int RegistrosPorPagina { get; set; } = 10;
    public string? Modo { get; set; }
    public string? ModoRegistrador { get; set; }
    public long? FamiliaId { get; set; }
    public long? VersionId { get; set; }
    public long? RiesgoId { get; set; }
    public long? RegistradorId { get; set; }
    public string? FechaRegistroDesde { get; set; }
    public string? FechaRegistroHasta { get; set; }
    public string? Estado { get; set; }
    public string? Area { get; set; }
    public string? NivelResidual { get; set; }
    public string? Buscar { get; set; }
    public string? OrdenarPor { get; set; } = "id";
    public string? Orden { get; set; } = "asc";
    public bool? IncluirOpciones { get; set; }
}
