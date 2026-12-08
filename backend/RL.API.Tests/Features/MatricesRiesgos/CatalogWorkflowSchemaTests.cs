using RL.API.Features.MatricesRiesgos.Domain;
using Xunit;

namespace RL.API.Tests.Features.MatricesRiesgos;

public sealed class CatalogWorkflowSchemaTests
{
    [Fact]
    public void EsquemaBaseConRevisiones_SeReconoceComoBibliotecaPersistida()
    {
        CatalogLibrarySchemaState state = CatalogWorkflowSchema.Classify(
            baseCatalogColumns: 4, revisionColumns: 6, governanceColumns: 0);

        Assert.Equal(CatalogLibrarySchemaState.BasePersisted, state);
        CatalogWorkflowSchema.EnsureLibraryAvailable(state);
    }

    [Fact]
    public void EsquemaConGobernanzaCompleta_ConservaElFlujoGobernado()
    {
        CatalogLibrarySchemaState state = CatalogWorkflowSchema.Classify(
            baseCatalogColumns: 4, revisionColumns: 6, governanceColumns: 8);

        Assert.Equal(CatalogLibrarySchemaState.Governed, state);
        CatalogWorkflowSchema.EnsureLibraryAvailable(state);
    }

    [Fact]
    public void BibliotecaPersistida_RechazaCatalogosActivosSinRevision()
    {
        CatalogWorkflowSchema.EnsureNoMissingCatalogRevisions(0);

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(
            () => CatalogWorkflowSchema.EnsureNoMissingCatalogRevisions(1));
        Assert.Contains("sin revisión persistida", error.Message);
    }

    [Theory]
    [InlineData(0, 6, 0)]
    [InlineData(3, 6, 0)]
    [InlineData(4, 5, 0)]
    [InlineData(4, 6, 1)]
    [InlineData(4, 6, 7)]
    public void EsquemaIncompletoOParcialmenteGobernado_FallaCerrado(
        int baseCatalogColumns, int revisionColumns, int governanceColumns)
    {
        CatalogLibrarySchemaState state = CatalogWorkflowSchema.Classify(
            baseCatalogColumns, revisionColumns, governanceColumns);

        Assert.NotEqual(CatalogLibrarySchemaState.BasePersisted, state);
        Assert.NotEqual(CatalogLibrarySchemaState.Governed, state);
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(
            () => CatalogWorkflowSchema.EnsureLibraryAvailable(state));
        Assert.Contains("No se creó ni se guardó el borrador", error.Message);
    }
}
