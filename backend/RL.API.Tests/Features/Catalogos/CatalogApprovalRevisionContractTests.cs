using System.IO;
using Xunit;

namespace RL.API.Tests.Features.Catalogos;

public sealed class CatalogApprovalRevisionContractTests
{
    [Fact]
    public void ReviewSubmission_UsesLockedStateAndModuleAuthorizationWithoutCreatorOnlyGate()
    {
        string source = ReadCatalogRepository();
        int start = source.IndexOf("public async Task<bool> EnviarARevisionAsync", System.StringComparison.Ordinal);
        int end = source.IndexOf("public async Task<bool> DevolverABorradorAsync", start, System.StringComparison.Ordinal);
        Assert.True(start >= 0 && end > start);
        string method = source[start..end];

        Assert.Contains("SELECT CAT_ESTADO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id FOR UPDATE", method, System.StringComparison.Ordinal);
        Assert.DoesNotContain("CAT_CREADOR_ID", method, System.StringComparison.Ordinal);
        Assert.DoesNotContain("creador != usuarioId", method, System.StringComparison.Ordinal);
        Assert.Contains("if (estado != \"DRAFT\")", method, System.StringComparison.Ordinal);
        Assert.Contains("CATALOG_SUBMITTED_FOR_REVIEW", method, System.StringComparison.Ordinal);
        Assert.Contains("usuarioId", method, System.StringComparison.Ordinal);
    }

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
        int lookup = method.IndexOf("WHERE UPPER(TRIM(CAT_CODIGO))=UPPER(TRIM(:codigo)) AND CAT_ESTADO IN ('DRAFT','IN_REVIEW') AND CAT_ACTIVO=0", duplicateCatch, System.StringComparison.Ordinal);
        int rollback = method.IndexOf("await trans.RollbackAsync()", duplicateCatch, System.StringComparison.Ordinal);
        int reread = method.IndexOf("while (await reader.ReadAsync())", lookup, System.StringComparison.Ordinal);
        int uniqueWinner = method.IndexOf("candidates.Count == 1", reread, System.StringComparison.Ordinal);
        int codeMatch = method.IndexOf("string.Equals(candidates[0].Code, canonicalCode, StringComparison.Ordinal)", uniqueWinner, System.StringComparison.Ordinal);
        int exactMatch = method.IndexOf("string.Equals(candidates[0].Name, nombre.Trim(), StringComparison.Ordinal)", codeMatch, System.StringComparison.Ordinal);
        int identityReturn = method.IndexOf("return candidates[0].Id", exactMatch, System.StringComparison.Ordinal);

        Assert.True(duplicateCatch >= 0, "ORA-00001 must be handled narrowly in draft creation.");
        Assert.True(rollback > duplicateCatch && lookup > rollback, "The losing transaction must roll back before rereading the winner.");
        Assert.True(reread > lookup && uniqueWinner > reread, "The retry must enumerate candidates and reject ambiguous identities.");
        Assert.True(codeMatch > uniqueWinner && exactMatch > codeMatch && identityReturn > exactMatch,
            "Only one exact physical code and proposal may reuse the concurrent identity.");
        Assert.Contains("string.Equals(candidates[0].Role, rolSemantico?.Trim(), StringComparison.Ordinal)", method, System.StringComparison.Ordinal);
        Assert.Contains("candidates.Count > 1", method, System.StringComparison.Ordinal);
    }

    [Fact]
    public void Approval_RejectsCanonicalCollisionWithoutRewritingHistoricalIdentity()
    {
        string source = ReadCatalogRepository();
        int start = source.IndexOf("public async Task<bool> AprobarCatalogoAsync", System.StringComparison.Ordinal);
        int end = source.IndexOf("public async Task<bool> ActualizarCatalogoMatricesAsync", start, System.StringComparison.Ordinal);
        string method = source[start..end];
        Assert.Contains("UPPER(TRIM(CAT_CODIGO))=UPPER(TRIM(:codigo)) ORDER BY CAT_ID FOR UPDATE", method, System.StringComparison.Ordinal);
        Assert.Contains("var priorRows = canonicalRows.Where(row => row.Id != catalogoId).ToArray()", method, System.StringComparison.Ordinal);
        Assert.Contains("activeCanonicalRows.Length > 1", method, System.StringComparison.Ordinal);
        Assert.Contains("eligiblePriorRows.Length > 1", method, System.StringComparison.Ordinal);
        Assert.Contains("priorRows.Any(row => !string.Equals(row.Code, codigo, StringComparison.Ordinal))", method, System.StringComparison.Ordinal);
        Assert.Contains("la aprobación se canceló sin reactivar ni renombrar identidades", method, System.StringComparison.Ordinal);
    }

    [Fact]
    public void Approval_PersistsDurableSuccessorEvidenceInsteadOfInferringRetirementFromAbsence()
    {
        string source = ReadCatalogRepository();
        int start = source.IndexOf("public async Task<bool> AprobarCatalogoAsync", System.StringComparison.Ordinal);
        int end = source.IndexOf("public async Task<bool> ActualizarCatalogoMatricesAsync", start, System.StringComparison.Ordinal);
        string approval = source[start..end];
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "RIESGO_LAVADO.sln")))
            directory = directory.Parent;
        Assert.NotNull(directory);
        string calculation = File.ReadAllText(Path.Combine(directory!.FullName, "backend", "RL.API", "Features", "MatricesRiesgos", "Persistence", "CalculoConfiguracionRepository.cs"));
        int supersession = calculation.IndexOf("private static async Task<bool> IsSupersededCatalogAsync", System.StringComparison.Ordinal);
        int supersessionEnd = calculation.IndexOf("private static CatalogRevisionSnapshot ParseAndValidateCatalogRevision", supersession, System.StringComparison.Ordinal);
        string guard = calculation[supersession..supersessionEnd];

        Assert.Contains("supersedesCatalogId", approval, System.StringComparison.Ordinal);
        Assert.Contains("CATALOG_APPROVED", approval, System.StringComparison.Ordinal);
        Assert.Contains("AUD_ACCION='UPDATE'", guard, System.StringComparison.Ordinal);
        Assert.Contains("AUD_DATOS_NVO", guard, System.StringComparison.Ordinal);
        Assert.Contains("supersedesCatalogId", guard, System.StringComparison.Ordinal);
        Assert.Contains("ReadCatalogAuditEvidenceAsync", guard, System.StringComparison.Ordinal);
        Assert.Contains("while (await reader.ReadAsync())", guard, System.StringComparison.Ordinal);
        Assert.Contains("CATALOG_RETIRED", guard, System.StringComparison.Ordinal);
        Assert.Contains("IsValid", guard, System.StringComparison.Ordinal);
        Assert.DoesNotContain("DBMS_LOB.INSTR", guard, System.StringComparison.Ordinal);
        Assert.DoesNotContain("AUD_ACCION='CATALOG_RETIRED'", guard, System.StringComparison.Ordinal);
        Assert.Contains("c.CAT_HASH", guard, System.StringComparison.Ordinal);
        Assert.Contains("r.CREV_HASH", guard, System.StringComparison.Ordinal);

        string catalog = ReadCatalogRepository();
        Assert.Contains("descartarBorrador ? \"DISCARD_DRAFT\" : \"CATALOG_RETIRED\"", catalog, System.StringComparison.Ordinal);
        Assert.Contains("string audAccion = action is", catalog, System.StringComparison.Ordinal);
        Assert.Contains("? \"INSERT\"", catalog, System.StringComparison.Ordinal);
        Assert.Contains(": \"UPDATE\"", catalog, System.StringComparison.Ordinal);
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
