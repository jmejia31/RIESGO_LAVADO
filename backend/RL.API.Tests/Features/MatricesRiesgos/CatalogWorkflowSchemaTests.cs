using System.IO;
using RL.API.Features.MatricesRiesgos.Domain;
using Xunit;

namespace RL.API.Tests.Features.MatricesRiesgos;

public sealed class CatalogWorkflowSchemaTests
{
    [Fact]
    public void CanonicalIdentity_HistoricalVariantBesideOneActiveIdentityDoesNotBlockEitherSchema()
    {
        CatalogWorkflowSchema.EnsureCanonicalIdentityConsistency(
            new[] { ("prue", false), (" PRUE ", true) }, CatalogLibrarySchemaState.BasePersisted);
        CatalogWorkflowSchema.EnsureCanonicalIdentityConsistency(
            new[] { ("prue", false), (" PRUE ", true) }, CatalogLibrarySchemaState.Governed);
        CatalogWorkflowSchema.EnsureCanonicalIdentityConsistency(
            new[] { ("PRUE", false), ("prue", false) }, CatalogLibrarySchemaState.BasePersisted);
    }

    [Fact]
    public void CanonicalIdentity_GovernedHistoryAllowsOneActivePhysicalIdentityAcrossCaseVariants()
    {
        CatalogWorkflowSchema.EnsureCanonicalIdentityConsistency(
            new[] { ("MR_X", false), ("MR_X", true) }, CatalogLibrarySchemaState.Governed);
        CatalogWorkflowSchema.EnsureCanonicalIdentityConsistency(
            new[] { ("prue", false), ("PRUE", true) }, CatalogLibrarySchemaState.Governed);
        Assert.Throws<InvalidOperationException>(() => CatalogWorkflowSchema.EnsureCanonicalIdentityConsistency(
            new[] { ("MR_X", true), ("MR_X", true) }, CatalogLibrarySchemaState.Governed));
    }

    [Theory]
    [InlineData(CatalogLibrarySchemaState.BasePersisted)]
    [InlineData(CatalogLibrarySchemaState.Governed)]
    public void CanonicalIdentity_RejectsTwoActivePhysicalVariants(CatalogLibrarySchemaState schemaState)
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() =>
            CatalogWorkflowSchema.EnsureCanonicalIdentityConsistency(
                new[] { ("prue", true), (" PRUE ", true), ("MR_OTHER", true) }, schemaState));

        Assert.Contains("PRUE", error.Message, StringComparison.Ordinal);
        Assert.Contains("más de una identidad activa", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void CatalogIdentityMutex_UsesTransactionalCatalogTableLockIndependentOfRows()
    {
        string source = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "backend", "RL.API", "Features", "MatricesRiesgos", "Domain", "CatalogWorkflowSchema.cs"));
        Assert.Contains("LOCK TABLE RL_MR_CATALOGOS IN EXCLUSIVE MODE WAIT 30", source, StringComparison.Ordinal);
        Assert.Contains("LOCK TABLE RL_MR_CATALOGOS IN ROW SHARE MODE WAIT 30", source, StringComparison.Ordinal);
        Assert.DoesNotContain("SELECT FAM_ID FROM RL_MR_FAMILIAS_FORMULARIO", source, StringComparison.Ordinal);
        Assert.DoesNotContain("MIN(CAT_ID)", source, StringComparison.Ordinal);
    }

    [Fact]
    public void CanonicalCatalogCode_TrimsAndUsesInvariantCase()
    {
        Assert.Equal("PRUE", CatalogWorkflowSchema.CanonicalCatalogCode("  prue "));
    }

    [Fact]
    public void EsquemaBaseConRevisiones_SeReconoceComoBibliotecaPersistida()
    {
        CatalogLibrarySchemaState state = CatalogWorkflowSchema.Classify(
            baseCatalogColumns: 4, revisionColumns: 6, governanceColumns: 0);

        Assert.Equal(CatalogLibrarySchemaState.BasePersisted, state);
        CatalogWorkflowSchema.EnsureLibraryAvailable(state);
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "RIESGO_LAVADO.sln")))
            directory = directory.Parent;
        Assert.NotNull(directory);
        return directory!.FullName;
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

    [Fact]
    public void EnsureGovernedWorkflowAvailable_PermiteSoloGovernedYRechazaBasePersistedYParciales()
    {
        CatalogWorkflowSchema.EnsureGovernedWorkflowAvailable(CatalogLibrarySchemaState.Governed);

        InvalidOperationException baseEx = Assert.Throws<InvalidOperationException>(
            () => CatalogWorkflowSchema.EnsureGovernedWorkflowAvailable(CatalogLibrarySchemaState.BasePersisted));
        Assert.Contains("BasePersisted", baseEx.Message, StringComparison.Ordinal);

        Assert.Throws<InvalidOperationException>(
            () => CatalogWorkflowSchema.EnsureGovernedWorkflowAvailable(CatalogLibrarySchemaState.Incomplete));
        Assert.Throws<InvalidOperationException>(
            () => CatalogWorkflowSchema.EnsureGovernedWorkflowAvailable(CatalogLibrarySchemaState.Inconsistent));
    }
}
