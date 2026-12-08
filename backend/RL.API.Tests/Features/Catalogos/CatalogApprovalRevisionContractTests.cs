using System.IO;
using Xunit;

namespace RL.API.Tests.Features.Catalogos;

public sealed class CatalogApprovalRevisionContractTests
{
    [Fact]
    public void Approval_TransitionsReviewCatalogAndPersistsTheExactReadableSnapshotAtomically()
    {
        string source = ReadCatalogRepository();
        int approval = source.IndexOf("public async Task<bool> AprobarCatalogoAsync", System.StringComparison.Ordinal);
        int end = source.IndexOf("public async Task<bool> ActualizarCatalogoMatricesAsync", approval, System.StringComparison.Ordinal);
        Assert.True(approval >= 0 && end > approval);
        string method = source[approval..end];

        Assert.Contains("estado != \"IN_REVIEW\"", method, System.StringComparison.Ordinal);
        Assert.Contains("WHERE CAT_ID=:id AND CAT_ESTADO='IN_REVIEW' AND CAT_ACTIVO=0", method, System.StringComparison.Ordinal);
        Assert.Contains("CatalogoSnapshotBiblioteca.CalcularHash(publishedSnapshot)", method, System.StringComparison.Ordinal);
        Assert.Contains("INSERT INTO RL_MR_CATALOGOS_REVISIONES", method, System.StringComparison.Ordinal);
        Assert.Contains("SEQ_RL_MR_CAT_REVISIONES.NEXTVAL", method, System.StringComparison.Ordinal);
        Assert.True(method.IndexOf("INSERT INTO RL_MR_CATALOGOS_REVISIONES", System.StringComparison.Ordinal)
            < method.IndexOf("await trans.CommitAsync()", System.StringComparison.Ordinal),
            "El catálogo y su snapshot versionado deben confirmarse en una sola transacción.");
    }

    [Fact]
    public void ConcurrentIdenticalDraftCreation_RecoversTheWinnerOnlyAfterUniqueConflictAndRollback()
    {
        string source = ReadCatalogRepository();
        int create = source.IndexOf("public async Task<long> CrearCatalogoMatricesAsync", System.StringComparison.Ordinal);
        int end = source.IndexOf("public async Task<long> CrearVersionCatalogoAsync", create, System.StringComparison.Ordinal);
        Assert.True(create >= 0 && end > create);
        string method = source[create..end];
        int duplicateCatch = method.IndexOf("catch (OracleException ex) when (ex.Number == 1)", System.StringComparison.Ordinal);
        int lookup = method.IndexOf("WHERE CAT_CODIGO=:codigo AND CAT_ESTADO IN ('DRAFT','IN_REVIEW') AND CAT_ACTIVO=0", duplicateCatch, System.StringComparison.Ordinal);
        int rollback = method.IndexOf("await trans.RollbackAsync()", duplicateCatch, System.StringComparison.Ordinal);
        int exactMatch = method.IndexOf("string.Equals(concurrentName, nombre.Trim(), StringComparison.Ordinal)", duplicateCatch, System.StringComparison.Ordinal);
        int identityReturn = method.IndexOf("return concurrentId", exactMatch, System.StringComparison.Ordinal);

        Assert.True(duplicateCatch >= 0, "ORA-00001 must be handled narrowly in draft creation.");
        Assert.True(rollback > duplicateCatch && lookup > rollback, "The losing transaction must roll back before rereading the winner.");
        Assert.True(exactMatch > lookup && identityReturn > exactMatch, "Only an identical pending proposal may reuse the concurrent identity.");
        Assert.Contains("string.Equals(concurrentRole, rolSemantico?.Trim(), StringComparison.Ordinal)", method, System.StringComparison.Ordinal);
    }

    private static string ReadCatalogRepository()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "RIESGO_LAVADO.sln")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        string path = Path.Combine(directory!.FullName, "backend", "RL.API", "Features", "Catalogos", "Persistence", "CatalogoRepository.cs");
        return File.ReadAllText(path);
    }
}
