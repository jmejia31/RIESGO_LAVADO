namespace RL.API.Features.MatricesRiesgos.Contracts;

/// <summary>Optimistic edit request. ExpectedHash comes from the version the editor actually loaded.</summary>
public sealed class ActualizarBorradorFormularioDto
{
    public string JsonConfig { get; set; } = string.Empty;
    public string HashEsperado { get; set; } = string.Empty;
    public List<BajaCatalogoBorradorDto> CatalogosRetirar { get; set; } = [];
}

public sealed class BajaCatalogoBorradorDto
{
    public long CatalogoId { get; set; }
    public string Codigo { get; set; } = string.Empty;
    public int Revision { get; set; }
    public string Hash { get; set; } = string.Empty;
}
