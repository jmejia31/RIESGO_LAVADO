using Xunit;
using System.Text.RegularExpressions;
using RL.API.Features.MatricesRiesgos.Domain;
using RL.API.Features.MatricesRiesgos.Persistence;

namespace RL.API.Tests.Features.MatricesRiesgos;

public sealed class CalculoConfiguracionContractTests
{
    private static string RepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "AGENTS.md"))) directory = directory.Parent;
        return directory?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }

    private static string Read(string relativePath) => File.ReadAllText(Path.Combine(RepositoryRoot(), relativePath));

    [Fact]
    public void Repository_UsesBoundParametersAndSingleRuntimeEngineBoundary()
    {
        string source = Read("backend/RL.API/Features/MatricesRiesgos/Persistence/CalculoConfiguracionRepository.cs");

        Assert.Contains("BindByName=true", source);
        Assert.Contains("OracleParameter", source);
        Assert.DoesNotContain("FormulaEngineV2", source);
        Assert.DoesNotContain("ExecuteImmediate", source);
        Assert.DoesNotContain("RL_MR_AUDITORIA_CALCULO", source);
    }

    [Fact]
    public void OraclePackage_ContainsOnlyApprovedConfigurationObjectsAndSafeExecutionModes()
    {
        string root = Path.Combine(RepositoryRoot(), "database", "19_matrices_riesgos", "transicion");
        string ddl = File.ReadAllText(Path.Combine(root, "15_ddl_configuracion_calculo_312.sql"));
        string seed = File.ReadAllText(Path.Combine(root, "16_seed_funciones_nativas_312.sql"));

        Assert.DoesNotContain("IDENTITY", ddl, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("RL_MR_DEPENDENCIAS_CALCULO", ddl, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("RL_MR_REGLAS_CALCULO_V2", ddl, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("WHENEVER SQLERROR EXIT SQL.SQLCODE", ddl);
        Assert.Equal(7, seed.Split("  seed_native('", StringSplitOptions.None).Length - 1);
        Assert.Contains("COMMIT", seed);
    }

    [Fact]
    public void OracleReadOnlyScripts_UseFailClosedDirectives()
    {
        string root = Path.Combine(RepositoryRoot(), "database", "19_matrices_riesgos", "transicion");
        foreach (string name in new[] { "14_precheck_configuracion_calculo_312_solo_lectura.sql", "17_postcheck_configuracion_calculo_312_solo_lectura.sql" })
        {
            string sql = File.ReadAllText(Path.Combine(root, name));
            Assert.Contains("WHENEVER SQLERROR EXIT SQL.SQLCODE", sql);
            Assert.Contains("WHENEVER OSERROR EXIT FAILURE", sql);
            Assert.DoesNotContain("INSERT INTO", sql, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("UPDATE ", sql, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("DELETE ", sql, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void SequenceResolver_ResolvesEveryApprovedCalculationSequence()
    {
        string[] sequences =
        [
            "SEQ_RL_MR_FORMULAS",
            "SEQ_RL_MR_FORMULA_VERSIONES",
            "SEQ_RL_MR_FORMULA_USOS",
            "SEQ_RL_MR_FUNCIONES",
            "SEQ_RL_MR_FUNCION_VERSIONES",
            "SEQ_RL_MR_FUNCION_ARGUMENTOS",
            "SEQ_RL_MR_PARAMETROS",
            "SEQ_RL_MR_PARAMETRO_VERSIONES"
        ];

        Assert.Equal(8, sequences.Length);
        Assert.All(sequences, sequence =>
        {
            string sql = CalculoConfiguracionRepository.ResolveSequenceSql(sequence);
            Assert.Equal($"SELECT {sequence}.NEXTVAL FROM DUAL", sql);
        });
        Assert.Equal(
            "SELECT SEQ_RL_MR_FORMULA_USOS.NEXTVAL FROM DUAL",
            CalculoConfiguracionRepository.ResolveSequenceSql("SEQ_RL_MR_FORMULA_USOS"));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            CalculoConfiguracionRepository.ResolveSequenceSql("SEQ_USER_SUPPLIED"));
    }

    [Fact]
    public void Repository_ListQueries_UseOracleSafeBindForInactiveFilter()
    {
        string source = Read("backend/RL.API/Features/MatricesRiesgos/Persistence/CalculoConfiguracionRepository.cs");

        Assert.DoesNotContain(":all", source, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("OracleParameter(\"all\"", source, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(3, Regex.Matches(source, ":p_incluir_inactivas", RegexOptions.IgnoreCase).Count);
        Assert.Equal(3, Regex.Matches(source, "OracleParameter\\(\\\"p_incluir_inactivas\\\"", RegexOptions.IgnoreCase).Count);
    }

    [Fact]
    public void Repository_UsesFormulaUsageSequenceAndLocksMastersForVersionCreation()
    {
        string source = Read("backend/RL.API/Features/MatricesRiesgos/Persistence/CalculoConfiguracionRepository.cs");

        Assert.Contains("SEQ_RL_MR_FORMULA_USOS", source);
        Assert.Contains("SELECT FOR_ID FROM RL_MR_FORMULAS WHERE FOR_ID=:id AND FOR_ESTADO='ACTIVE' FOR UPDATE", source);
        Assert.Contains("SELECT FUN_ID FROM RL_MR_FUNCIONES WHERE FUN_ID=:id AND FUN_ESTADO='ACTIVE' FOR UPDATE", source);
        Assert.Contains("SELECT PAC_ID FROM RL_MR_PARAMETROS_CALCULO WHERE PAC_ID=:id AND PAC_ESTADO='ACTIVE' FOR UPDATE", source);
        Assert.Contains("WHERE {idColumn}=:id FOR UPDATE", source);
        Assert.Contains("currentState", source);
        Assert.DoesNotContain("AND {stateColumn} IN ('DRAFT','APPROVED','PUBLISHED')", source);
        Assert.Contains("La publicación requiere validación del Publication Gate único.", source);
    }

    [Fact]
    public void FormulaUsage_LocksPublishedFormulaMasterAgainstConcurrentRetirement()
    {
        string source = Read("backend/RL.API/Features/MatricesRiesgos/Persistence/CalculoConfiguracionRepository.cs");

        Assert.Contains("AND v.FOV_ESTADO='PUBLISHED' AND f.FOR_ESTADO='ACTIVE' FOR UPDATE OF f.FOR_ID", source, StringComparison.Ordinal);
        Assert.Contains("await EnsurePublishedFormulaVersion(c, tx, dto.FormulaVersionId);", source, StringComparison.Ordinal);
        Assert.Contains("await EnsurePublishedFormulaVersion(c, tx, uso.FormulaVersionId);", source, StringComparison.Ordinal);
        Assert.Contains("VersionResource.Formula => (\"RL_MR_FORMULA_VERSIONES\", \"FOV_ID\", \"FOV_FORMULA_ID\", \"RL_MR_FORMULAS\", \"FOR_ID\", \"FOR_ESTADO\", \"FOR_CODIGO\")", source, StringComparison.Ordinal);
    }

    [Fact]
    public void ExactPublicationDetail_RemainsBehindExistingModuleAuthorization()
    {
        string controller = Read("backend/RL.API/Features/MatricesRiesgos/CalculoConfiguracionController.cs");
        string service = Read("backend/RL.API/Features/MatricesRiesgos/Application/CalculoConfiguracionService.cs");

        Assert.Contains("[Authorize]", controller, StringComparison.Ordinal);
        Assert.Contains("[ModuloAuthorize(10)]", controller, StringComparison.Ordinal);
        Assert.Contains("[HttpGet(\"recursos/{tipo}/{versionId:long}/detalle-publicacion\")]", controller, StringComparison.Ordinal);
        Assert.Contains("ObtenerDetallePublicacionAsync(string tipo, long versionId)", controller, StringComparison.Ordinal);
        Assert.Contains("ListarDependenciasPublicacionAsync(publication.PublicationId)", service, StringComparison.Ordinal);
    }

    [Fact]
    public void EncodingPostcheck_UsesOnlyReadOnlyOracle11gCompatibleChecks()
    {
        string sql = Read("database/19_matrices_riesgos/transicion/23_postcheck_codificacion_comentarios_312_solo_lectura.sql");

        Assert.Contains("UNISTR('\\FFFD')", sql);
        Assert.Contains("UNISTR('\\00C3')", sql);
        Assert.Contains("UNISTR('\\00C2')", sql);
        Assert.Contains("UNISTR('\\00BF')", sql);
        Assert.Contains("SPANISH_DIACRITICS=", sql);
        Assert.Contains("TABLE_FORMAT_STANDARD=", sql);
        Assert.Contains("U+FFFD=", sql);
        Assert.Contains("U+00C3=", sql);
        Assert.Contains("U+00C2=", sql);
        Assert.Contains("U+00BF=", sql);
        Assert.Contains("POSTCHECK_ASSERTION=PASS", sql);
        Assert.Contains("ELSE TO_CHAR(1/0)", sql);
        Assert.DoesNotContain("EXIT SUCCESS", sql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("COUNT(EVA_CALCULOS_JSON)", sql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("INSERT INTO", sql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("UPDATE ", sql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("DELETE ", sql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("MERGE ", sql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("ALTER ", sql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("DROP ", sql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("TRUNCATE ", sql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("CREATE ", sql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("GRANT ", sql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("REVOKE ", sql, StringComparison.OrdinalIgnoreCase);
        foreach (string historicalGate in new[]
        {
            "HISTORICAL_DATA_CHANGED",
            "PUBLISHED_VER_JSON_CHANGED",
            "PUBLISHED_VER_HASH_CHANGED",
            "HISTORICAL_EVA_VERSION_ID_CHANGED",
            "HISTORICAL_EVA_CALCULOS_JSON_CHANGED",
            "VER_ID_24_MUTATION",
            "VER_ID_53_MUTATION",
            "VER_ID_27_MUTATION",
            "VER_ID_28_MUTATION"
        })
        {
            Assert.DoesNotContain(historicalGate, sql, StringComparison.OrdinalIgnoreCase);
        }

        int tableCorruptionStart = sql.IndexOf("SELECT 'CORRUPTED_TABLE_COMMENTS='", StringComparison.Ordinal);
        int columnCorruptionStart = sql.IndexOf("SELECT 'CORRUPTED_COLUMN_COMMENTS='", StringComparison.Ordinal);
        Assert.True(tableCorruptionStart >= 0 && columnCorruptionStart > tableCorruptionStart);
        string tableCorruptionQuery = sql[tableCorruptionStart..columnCorruptionStart];
        Assert.Contains("FROM user_tab_comments", tableCorruptionQuery, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("FROM user_col_comments", tableCorruptionQuery, StringComparison.OrdinalIgnoreCase);
        int columnCorruptionEnd = sql.IndexOf("WITH comment_text", columnCorruptionStart, StringComparison.Ordinal);
        Assert.True(columnCorruptionEnd > columnCorruptionStart);
        string columnCorruptionQuery = sql[columnCorruptionStart..columnCorruptionEnd];
        Assert.Contains("FROM user_col_comments", columnCorruptionQuery, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("FROM user_tab_comments", columnCorruptionQuery, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void CalculationRuntime_UsesExplicitRegistryAndNoDynamicCodeExecution()
    {
        string domain = Read("backend/RL.API/Features/MatricesRiesgos/Domain/FormulaEngine.cs");
        string runtime = Read("backend/RL.API/Features/MatricesRiesgos/Domain/CalculationRuntime.cs");
        string governance = Read("backend/RL.API/Features/MatricesRiesgos/Domain/CalculationRuntimeGovernance.cs");

        Assert.Contains("DbDrivenFunctionRegistry", runtime);
        Assert.Contains("NativeFunctionCatalog", runtime);
        Assert.Contains("PublicationGate", governance);
        string[] runtimeSources = [domain, runtime, governance];
        foreach (string forbidden in new[] { "Activator.CreateInstance", "Type.GetType", "Assembly.Load", "Microsoft.CodeAnalysis", "DynamicMethod", "ExecuteImmediate" })
        {
            foreach (string source in runtimeSources)
            {
                Assert.DoesNotContain(forbidden, source, StringComparison.OrdinalIgnoreCase);
            }
        }

        RegexOptions options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        Assert.All(runtimeSources, source =>
        {
            Assert.False(Regex.IsMatch(source, @"\bnew\s+Function\s*\(", options));
            Assert.False(Regex.IsMatch(source, @"\beval\s*\(", options));
        });

        string program = Read("backend/RL.API/Program.cs");
        string service = Read("backend/RL.API/Features/MatricesRiesgos/Application/CalculoConfiguracionService.cs");
        Assert.Contains("DbDrivenCalculationRuntimeFactory", program);
        Assert.Contains("La publicación requiere validación del Publication Gate único.", service);
        string controller = Read("backend/RL.API/Features/MatricesRiesgos/CalculoConfiguracionController.cs");
        Assert.Contains("[HttpPatch(\"formula-versiones/{id:long}/estado\")]", controller, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("[HttpPost(\"formula-versiones/{id:long}/descartar\")]", controller, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("CambiarEstadoFormulaVersionAsync", controller, StringComparison.Ordinal);
        Assert.Contains("DescartarFormulaVersionAsync", controller, StringComparison.Ordinal);
        Assert.Contains("[Authorize(Roles = SystemRoles.Administrador)]", controller, StringComparison.Ordinal);
        string repository = Read("backend/RL.API/Features/MatricesRiesgos/Persistence/CalculoConfiguracionRepository.cs");
        Assert.Contains("VersionResource.Formula => (\"RL_MR_FORMULA_VERSIONES\", \"FOV_ID\", \"FOV_ESTADO\", \"FOV_VERSION_ROW\")", repository, StringComparison.Ordinal);
        Assert.DoesNotContain("EnsureDifferentGovernanceActorAsync", repository, StringComparison.Ordinal);
        Assert.Contains("CalculoConfiguracionValidation.ValidateVersionTransition(currentState,requestedState)", repository, StringComparison.Ordinal);
        Assert.Contains("SEQ_RL_MR_CALC_PUBLICACIONES.NEXTVAL", repository);
        Assert.Contains("SEQ_RL_MR_CALC_PUB_DEPS.NEXTVAL", Read("backend/RL.API/Features/MatricesRiesgos/Persistence/CalculoConfiguracionRepository.cs"));
    }

    [Fact]
    public void CatalogPublication_UsesCatalogWorkflowSchemaContractForBaseAndGovernedModes()
    {
        string repository = Read("backend/RL.API/Features/MatricesRiesgos/Persistence/CalculoConfiguracionRepository.cs");
        int listingStart = repository.IndexOf("ListarRevisionesCatalogoPersistidasAsync", StringComparison.Ordinal);
        int listingEnd = repository.IndexOf("private static async Task ValidatePublicationDependencyAsync", listingStart, StringComparison.Ordinal);
        Assert.True(listingStart >= 0 && listingEnd > listingStart);
        string listing = repository[listingStart..listingEnd];
        Assert.Contains("CatalogWorkflowSchema.InspectAsync(connection)", listing, StringComparison.Ordinal);
        Assert.Contains("CatalogWorkflowSchema.EnsureLibraryAvailable(schemaState)", listing, StringComparison.Ordinal);
        Assert.Contains("CatalogWorkflowSchema.EnsureCatalogRevisionsCompleteAsync(connection)", listing, StringComparison.Ordinal);
        Assert.Contains("c.CAT_ESTADO='APPROVED'", listing, StringComparison.Ordinal);
        int listingBaseStart = listing.IndexOf(": @\"SELECT", StringComparison.Ordinal);
        Assert.True(listingBaseStart > 0);
        string listingBaseBranch = listing[listingBaseStart..];
        Assert.DoesNotContain("c.CAT_ESTADO", listingBaseBranch, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("c.CAT_ACTIVO=1", listingBaseBranch, StringComparison.Ordinal);
        Assert.Contains("MAX(r2.CREV_VERSION)", listingBaseBranch, StringComparison.Ordinal);
        Assert.Contains("UPPER(TRIM(identity_row.CAT_CODIGO))=UPPER(TRIM(c.CAT_CODIGO)))=1", listing, StringComparison.Ordinal);

        int dependencyStart = repository.IndexOf("private static async Task ValidatePublicationDependencyAsync", StringComparison.Ordinal);
        int dependencyEnd = repository.IndexOf("private static CatalogRevisionSnapshot ParseAndValidateCatalogRevision", dependencyStart, StringComparison.Ordinal);
        Assert.True(dependencyStart >= 0 && dependencyEnd > dependencyStart);
        string validation = repository[dependencyStart..dependencyEnd];
        Assert.Contains("CatalogWorkflowSchema.InspectAsync(connection, transaction)", validation, StringComparison.Ordinal);
        Assert.Contains("CatalogWorkflowSchema.EnsureLibraryAvailable(schemaState)", validation, StringComparison.Ordinal);
        Assert.Contains("CatalogWorkflowSchema.EnsureCatalogIdentityConsistencyAsync(connection, transaction, dependency.Codigo, schemaState)", validation, StringComparison.Ordinal);
        Assert.Contains("allowFrozenHistoricalRevision", validation, StringComparison.Ordinal);
        int validationBaseStart = validation.IndexOf(": $@\"SELECT", StringComparison.Ordinal);
        int validationBaseEnd = validation.IndexOf("await using var catalog =", validationBaseStart, StringComparison.Ordinal);
        Assert.True(validationBaseStart > 0 && validationBaseEnd > validationBaseStart);
        string validationBaseSql = validation[validationBaseStart..validationBaseEnd];
        Assert.DoesNotContain("c.CAT_ESTADO", validationBaseSql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("c.CAT_ACTIVO=1", validationBaseSql, StringComparison.Ordinal);
        Assert.Contains("MAX(r2.CREV_VERSION)", validation, StringComparison.Ordinal);

        Assert.Contains("EnsurePublicationPinsSchemaReadyAsync", repository, StringComparison.Ordinal);
        Assert.Contains("VerifyDurableExactRetryAsync", repository, StringComparison.Ordinal);
        Assert.Contains("accionNegocio = \"PUBLISH\"", repository, StringComparison.Ordinal);
        Assert.Contains("versionId.ToString(CultureInfo.InvariantCulture),\n                \"UPDATE\",", repository, StringComparison.Ordinal);
    }

    [Fact]
    public void FormulaUsageReplacement_IsDraftOnlyAndAtomicAtTheUsageBoundary()
    {
        string controller = Read("backend/RL.API/Features/MatricesRiesgos/CalculoConfiguracionController.cs");
        string repository = Read("backend/RL.API/Features/MatricesRiesgos/Persistence/CalculoConfiguracionRepository.cs");

        Assert.Contains("formula-usos/versiones-formulario/{versionFormularioId:long}", controller, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("ReemplazarFormulaUsosAsync", controller, StringComparison.Ordinal);
        Assert.Contains("SELECT VER_ESTADO,VER_JSON FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=:id FOR UPDATE", repository, StringComparison.Ordinal);
        Assert.Contains("DELETE FROM RL_MR_FORMULA_USOS WHERE FUS_VERSION_FORMULARIO_ID=:id", repository, StringComparison.Ordinal);
        Assert.Contains("await tx.CommitAsync()", repository, StringComparison.Ordinal);
        Assert.Contains("await tx.RollbackAsync()", repository, StringComparison.Ordinal);

        int methodStart = repository.IndexOf("public async Task<bool> ReemplazarFormulaUsosAsync", StringComparison.Ordinal);
        int methodEnd = repository.IndexOf("\n    public ", methodStart + 1, StringComparison.Ordinal);
        Assert.True(methodStart >= 0 && methodEnd > methodStart, "No se encontró el método de reemplazo de usos.");
        string method = repository[methodStart..methodEnd];
        int dependencyLock = method.IndexOf("LockCatalogDependencyWritesAsync(c, tx)", StringComparison.Ordinal);
        int versionLock = method.IndexOf("const string lockSql = \"SELECT VER_ESTADO,VER_JSON FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=:id FOR UPDATE\"", StringComparison.Ordinal);
        int draftValidation = method.IndexOf("lockReader.GetString(0).Equals(\"DRAFT\", StringComparison.OrdinalIgnoreCase)", StringComparison.Ordinal);
        int fieldValidation = method.IndexOf("EnsureFormulaUsageFieldExists(formVersionJson, uso.CampoClave.Trim())", StringComparison.Ordinal);
        int formulaValidation = method.IndexOf("EnsurePublishedFormulaVersion(c, tx, uso.FormulaVersionId)", StringComparison.Ordinal);
        int delete = method.IndexOf("DELETE FROM RL_MR_FORMULA_USOS WHERE FUS_VERSION_FORMULARIO_ID=:id", StringComparison.Ordinal);
        Assert.True(dependencyLock >= 0 && versionLock > dependencyLock, "El lock de dependencias debe preceder al lock de la versión.");
        Assert.True(draftValidation > versionLock && fieldValidation > draftValidation && formulaValidation > fieldValidation && delete > formulaValidation,
            "Debe comprobar borrador, campo y fórmula publicada antes de borrar los usos existentes.");
        Assert.Contains("Command(lockSql, c, tx)", method, StringComparison.Ordinal);
        Assert.Contains("Execute(c, tx, \"DELETE FROM RL_MR_FORMULA_USOS", method, StringComparison.Ordinal);
        Assert.Contains("Execute(c, tx, \"INSERT INTO RL_MR_FORMULA_USOS", method, StringComparison.Ordinal);
        Assert.Contains("_auditoria.RegistrarAsync(c, tx", method, StringComparison.Ordinal);
        Assert.Contains("await tx.CommitAsync()", method, StringComparison.Ordinal);
        Assert.Contains("await tx.RollbackAsync()", method, StringComparison.Ordinal);
    }

    [Fact]
    public void ManualFormulaRegistration_IsDraftOnlyIdempotentAndDoesNotCreateExecutableUsage()
    {
        string controller = Read("backend/RL.API/Features/MatricesRiesgos/CalculoConfiguracionController.cs");
        string service = Read("backend/RL.API/Features/MatricesRiesgos/Application/CalculoConfiguracionService.cs");
        string repository = Read("backend/RL.API/Features/MatricesRiesgos/Persistence/CalculoConfiguracionRepository.cs");

        Assert.Contains("formulas/manuales/borrador", controller, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("ValidateManualDefinition", service, StringComparison.Ordinal);
        Assert.Contains("TieneMetadataCentralManual", service, StringComparison.Ordinal);
        Assert.Contains("formulaCodigo", service, StringComparison.Ordinal);
        Assert.Contains("IsolationLevel.Serializable", repository, StringComparison.Ordinal);
        Assert.Contains("MANUAL_", repository, StringComparison.Ordinal);
        Assert.Contains("Solo se pueden vincular versiones de fórmula PUBLICADAS", repository, StringComparison.Ordinal);
        Assert.Contains("RL_MR_FORMULA_USOS", repository, StringComparison.Ordinal);
        int registrationStart = repository.IndexOf("public async Task<IReadOnlyList<FormulaManualRegistroDto>> RegistrarFormulasManualesAsync", StringComparison.Ordinal);
        int registrationEnd = repository.IndexOf("    public async Task<IReadOnlyList<FormulaVersionDto>>", registrationStart, StringComparison.Ordinal);
        Assert.True(registrationStart >= 0 && registrationEnd > registrationStart);
        string registrationBody = repository[registrationStart..registrationEnd];
        Assert.DoesNotContain("INSERT INTO RL_MR_FORMULA_USOS", registrationBody, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ManualFormulaRegistration_DoesNotReuseARetiredMaster()
    {
        string repository = Read("backend/RL.API/Features/MatricesRiesgos/Persistence/CalculoConfiguracionRepository.cs");
        int start = repository.IndexOf("public async Task<IReadOnlyList<FormulaManualRegistroDto>> RegistrarFormulasManualesAsync", StringComparison.Ordinal);
        int end = repository.IndexOf("    public async Task<IReadOnlyList<FormulaVersionDto>>", start, StringComparison.Ordinal);
        Assert.True(start >= 0 && end > start);
        string body = repository[start..end];

        Assert.Contains("existingReader.GetString(3).Trim().ToUpperInvariant()", body, StringComparison.Ordinal);
        Assert.Contains("if (candidate.MasterState.Equals(\"RETIRED\"", body, StringComparison.Ordinal);
        Assert.Contains("await LockFormulaMasterStateAsync(c, tx, candidate.FormulaId)", body, StringComparison.Ordinal);
        Assert.Contains("retiredEquivalentFound = true", body, StringComparison.Ordinal);
        Assert.Contains("if (retiredEquivalentFound)", body, StringComparison.Ordinal);
        Assert.Contains("catch (OracleException ex) when (ex.Number == 8177)", body, StringComparison.Ordinal);
        Assert.Contains("CalculoConfiguracionConflictException", body, StringComparison.Ordinal);
    }

    [Fact]
    public void RetiredMasterGuard_CoversSharedVersionMutationAndPublicationPaths()
    {
        string repository = Read("backend/RL.API/Features/MatricesRiesgos/Persistence/CalculoConfiguracionRepository.cs");
        foreach (string method in new[] { "ActualizarFormulaBorradorAsync", "ActualizarFuncionBorradorAsync", "ActualizarParametroBorradorAsync" })
        {
            int start = repository.IndexOf($"public async Task<bool> {method}", StringComparison.Ordinal);
            int end = repository.IndexOf("\n    public ", start + 1, StringComparison.Ordinal);
            Assert.True(start >= 0 && end > start, $"Method body not found: {method}");
            string body = repository[start..end];
            Assert.Contains("LockVersionMasterAsync", body, StringComparison.Ordinal);
            Assert.Contains("master.State == \"RETIRED\"", body, StringComparison.Ordinal);
        }

        foreach (string method in new[] { "DeleteDraftVersionState", "DiscardVersionState", "ChangeVersionState" })
        {
            int start = repository.IndexOf($"private async Task<bool> {method}", StringComparison.Ordinal);
            int end = repository.IndexOf("\n    private ", start + 1, StringComparison.Ordinal);
            Assert.True(start >= 0 && end > start, $"Method body not found: {method}");
            string body = repository[start..end];
            Assert.Contains("LockVersionMasterAsync", body, StringComparison.Ordinal);
            if (method == "DiscardVersionState")
                Assert.Contains("lockedMaster.State != \"ACTIVE\"", body, StringComparison.Ordinal);
            else
                Assert.Contains("master.State == \"RETIRED\"", body, StringComparison.Ordinal);
        }

        int publishStart = repository.IndexOf("public async Task<bool> PublicarRecursoCalculoAsync", StringComparison.Ordinal);
        int publishEnd = repository.IndexOf("public async Task<IReadOnlyList<CatalogRevisionSnapshot>>", publishStart, StringComparison.Ordinal);
        Assert.True(publishStart >= 0 && publishEnd > publishStart);
        string publicationBody = repository[publishStart..publishEnd];
        Assert.Contains("LockVersionMasterAsync", publicationBody, StringComparison.Ordinal);
        Assert.Contains("master.State == \"RETIRED\"", publicationBody, StringComparison.Ordinal);
    }

    [Fact]
    public void FunctionAndParameterAdministration_ExposesTypedMetadataAndMasterStateContracts()
    {
        string controller = Read("backend/RL.API/Features/MatricesRiesgos/CalculoConfiguracionController.cs");
        string service = Read("backend/RL.API/Features/MatricesRiesgos/Application/CalculoConfiguracionService.cs");
        string repository = Read("backend/RL.API/Features/MatricesRiesgos/Persistence/CalculoConfiguracionRepository.cs");

        Assert.Contains("funciones/{id:long}/metadatos", controller, StringComparison.Ordinal);
        Assert.Contains("funciones/{id:long}/estado", controller, StringComparison.Ordinal);
        Assert.Contains("parametros/{id:long}/metadatos", controller, StringComparison.Ordinal);
        Assert.Contains("parametros/{id:long}/estado", controller, StringComparison.Ordinal);
        Assert.Contains("ActualizarFuncionMetadataAsync", service, StringComparison.Ordinal);
        Assert.Contains("ActualizarParametroMetadataAsync", service, StringComparison.Ordinal);
        Assert.Contains("CambiarEstadoMaestroAsync", repository, StringComparison.Ordinal);
        Assert.Contains("RL_MR_CALC_PUBLICACION_DEPS", repository, StringComparison.Ordinal);
        Assert.Contains("_auditoria.RegistrarAsync", repository, StringComparison.Ordinal);
        Assert.Contains("VersionRow", repository, StringComparison.Ordinal);
        Assert.Contains("DISCARD_DRAFT", repository, StringComparison.Ordinal);
        int discardStart = repository.IndexOf("private async Task<bool> DiscardVersionState", StringComparison.Ordinal);
        int discardEnd = repository.IndexOf("private async Task<bool> ChangeVersionState", discardStart, StringComparison.Ordinal);
        Assert.True(discardStart >= 0 && discardEnd > discardStart);
        string discardBody = repository[discardStart..discardEnd];
        Assert.Contains("evento = \"DISCARD_DRAFT\"", discardBody, StringComparison.Ordinal);
        Assert.Contains("id.ToString(), \"UPDATE\"", discardBody, StringComparison.Ordinal);
        Assert.DoesNotContain("id.ToString(), \"DISCARD_DRAFT\"", discardBody, StringComparison.Ordinal);
    }

    [Fact]
    public void FrozenCatalogPins_UseExactRevisionWithoutRequiringCurrentActiveIdentity()
    {
        string repository = Read("backend/RL.API/Features/MatricesRiesgos/Persistence/CalculoConfiguracionRepository.cs");
        int start = repository.IndexOf("private static async Task ValidatePublicationDependencyAsync", StringComparison.Ordinal);
        int end = repository.IndexOf("private static CatalogRevisionSnapshot ParseAndValidateCatalogRevision", start, StringComparison.Ordinal);
        Assert.True(start >= 0 && end > start);
        string body = repository[start..end];
        Assert.Contains("allowFrozenHistoricalRevision ? string.Empty : \" AND c.CAT_ACTIVO=1\"", body, StringComparison.Ordinal);
        Assert.Contains("allowFrozenHistoricalRevision && catalogState.Equals(\"REJECTED\"", body, StringComparison.Ordinal);
        Assert.DoesNotContain("allowFrozenHistoricalRevision && catalogState is \"RETIRED\"", body, StringComparison.Ordinal);
        Assert.Contains("r.CREV_ID=:revisionId AND c.CAT_ID=:catalogId", body, StringComparison.Ordinal);
    }
}
