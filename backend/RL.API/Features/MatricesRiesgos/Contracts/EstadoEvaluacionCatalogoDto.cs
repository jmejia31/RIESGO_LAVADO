namespace RL.API.Features.MatricesRiesgos.Contracts;

public sealed record RecuperarCatalogosAprobadosDto(string HashEsperado);
public sealed record ResultadoRecuperacionCatalogosDto(int Agregados, IReadOnlyList<string> Conflictos, string Hash);

public sealed record EstadoEvaluacionCatalogoDto(string Codigo, string Etiqueta);
