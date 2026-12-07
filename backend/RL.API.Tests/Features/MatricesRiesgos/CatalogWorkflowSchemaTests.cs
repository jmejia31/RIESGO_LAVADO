using RL.API.Features.MatricesRiesgos.Domain;
using Xunit;

namespace RL.API.Tests.Features.MatricesRiesgos;

public sealed class CatalogWorkflowSchemaTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void BibliotecaGlobal_FallaCerradaSiElEsquemaEstaAusenteOIncompleto(
        bool revisionsAvailable,
        bool versionedCatalogColumnsAvailable)
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() =>
            CatalogWorkflowSchema.EnsureLibraryAvailable(revisionsAvailable, versionedCatalogColumnsAvailable));

        Assert.Contains("No se pudo cargar la biblioteca institucional", error.Message);
        Assert.Contains("No se creó ni se guardó el borrador", error.Message);
    }

    [Fact]
    public void BibliotecaGlobal_AceptaSoloElEsquemaVersionadoCompleto()
    {
        CatalogWorkflowSchema.EnsureLibraryAvailable(snapshotsAvailable: true, versionedCatalogColumnsAvailable: true);
    }
}
