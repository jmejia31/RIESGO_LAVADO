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
