namespace RL.API.Features.MatricesRiesgos.Contracts;

public sealed record RecuperarCatalogosAprobadosDto(string HashEsperado);
public sealed record ResultadoRecuperacionCatalogosDto(int Agregados, IReadOnlyList<string> Conflictos, string Hash);

public sealed record RecuperacionFuenteCatalogosDto(long VersionFuenteId, string HashFuente, int CatalogosVerificados, int ElementosVerificados);

public sealed record EstadoEvaluacionCatalogoDto(string Codigo, string Etiqueta);
