using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace RL.API.Features.Catalogos.Contracts;

public sealed record ElementoCatalogoMatricesDto(long Id, string Codigo, string Valor, int Orden, bool Activo);

public sealed record CatalogoMatricesDto(
    long Id,
    string Codigo,
    string Nombre,
    bool Activo,
    IReadOnlyList<ElementoCatalogoMatricesDto> Elementos,
    int Version = 1,
    string Estado = "LEGACY_REVIEW",
    string? Hash = null,
    string? RolSemantico = null,
    bool EsSnapshotLegado = false,
    long? FuenteVersionId = null,
    string? FuenteVersionHash = null,
    string? RevisionToken = null)
{
    // Present only on the approved-library read so form drafts can retain the
    // complete verified source snapshot of a referenced central revision.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [Newtonsoft.Json.JsonProperty(NullValueHandling = Newtonsoft.Json.NullValueHandling.Ignore)]
    [Newtonsoft.Json.JsonConverter(typeof(SystemTextJsonObjectNewtonsoftConverter))]
    public JsonObject? Snapshot { get; init; }
}

/// <summary>
/// Writes a System.Text.Json node as its JSON value when the API's Newtonsoft
/// formatter serializes catalog-library responses. The node's Parent reference
/// is not part of the contract and must not be traversed as an object graph.
/// </summary>
public sealed class SystemTextJsonObjectNewtonsoftConverter : Newtonsoft.Json.JsonConverter<JsonObject>
{
    public override bool CanRead => false;

    public override JsonObject? ReadJson(
        Newtonsoft.Json.JsonReader reader,
        Type objectType,
        JsonObject? existingValue,
        bool hasExistingValue,
        Newtonsoft.Json.JsonSerializer serializer) =>
        throw new NotSupportedException("Catalog JSON snapshots are emitted as API response values.");

    public override void WriteJson(
        Newtonsoft.Json.JsonWriter writer,
        JsonObject? value,
        Newtonsoft.Json.JsonSerializer serializer)
    {
        if (value is null)
        {
            writer.WriteNull();
            return;
        }

        writer.WriteRawValue(value.ToJsonString());
    }
}

public sealed record CrearCatalogoMatricesDto(string Codigo, string Nombre, string? RolSemantico = null);
public sealed record ActualizarCatalogoMatricesDto(string Nombre, bool Activo, string? RolSemantico = null);
public sealed record CrearElementoCatalogoMatricesDto(string Codigo, string Valor, int Orden);
public sealed record ActualizarElementoCatalogoMatricesDto(string Valor, int Orden, bool Activo);
public sealed record ReordenarElementosCatalogoMatricesDto(long ElementoId, long VecinoId, int ElementoOrdenEsperado, int VecinoOrdenEsperado);
public sealed record ElementoCatalogoCambioDto(
    long? Id,
    string Codigo,
    string Valor,
    int Orden,
    bool Activo,
    bool Eliminar = false);
public sealed record GuardarCambiosCatalogoMatricesDto(
    string Nombre,
    string? RolSemantico,
    int? VersionEsperada,
    string? RevisionTokenEsperado,
    IReadOnlyList<ElementoCatalogoCambioDto> Elementos);
public sealed record CatalogoAprobacionDto(
    string? Comentario = null,
    string? Accion = null,
    int? Version = null,
    string? RevisionToken = null);
public sealed record CatalogoBibliotecaAdministracionDto(bool FlujoGobernadoDisponible, IReadOnlyList<CatalogoMatricesDto> Catalogos);
