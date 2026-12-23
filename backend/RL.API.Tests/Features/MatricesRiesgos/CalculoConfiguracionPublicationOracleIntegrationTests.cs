using System.Globalization;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Oracle.ManagedDataAccess.Client;
using RL.API.Core.Security;
using RL.API.Features.Auditoria.Contracts;
using RL.API.Features.Auditoria.Persistence;
using RL.API.Features.Catalogos.Persistence;
using RL.API.Features.MatricesRiesgos;
using RL.API.Features.MatricesRiesgos.Application;
using RL.API.Features.MatricesRiesgos.Contracts;
using RL.API.Features.MatricesRiesgos.Domain;
using RL.API.Features.MatricesRiesgos.Persistence;
using RL.API.Infrastructure.Database;
using RL.API.Tests.Support;
using Xunit;
using Xunit.Abstractions;
using CatalogElement = RL.API.Features.Catalogos.Contracts.ElementoCatalogoMatricesDto;
using CatalogLibraryDto = RL.API.Features.Catalogos.Contracts.CatalogoMatricesDto;

namespace RL.API.Tests.Features.MatricesRiesgos;

/// <summary>
/// Opt-in physical Oracle XE integration test for Issue #65 (Level 5 criteria 25-32).
/// Runs inside an ephemeral isolated Oracle XE schema user and exercises real HTTP API,
/// CalculoConfiguracionController/Service/Repository, AuditoriaRepository, and real SQL scripts.
/// </summary>
public sealed class CalculoConfiguracionPublicationOracleIntegrationTests
{
    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);
    private readonly ITestOutputHelper _output;

    public CalculoConfiguracionPublicationOracleIntegrationTests(ITestOutputHelper output) => _output = output;

    [Fact]
    [Trait("Category", "Issue65OracleIntegration")]
    public async Task EndToEndLevel5GovernancePublicationRetryTransitiveAndRollbackOnDisposableXe()
    {
        if (!string.Equals(Environment.GetEnvironmentVariable("RL_ISSUE65_ORACLE_INTEGRATION_REQUIRED"), "true", StringComparison.OrdinalIgnoreCase))
        {
            _output.WriteLine("ISSUE65_ORACLE_INTEGRATION_EXECUTED=NO (Oracle disposable not configured)");
            return;
        }

        string adminConnectionString = OracleTestDatabaseProfile.RequireLocalXeConnection(
            Environment.GetEnvironmentVariable("ISSUE65_ORACLE_CONNECTION_STRING"));
        string suffix = Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture)[..8].ToUpperInvariant();
        string schemaUser = $"RL_I65_{suffix}";
        string schemaPassword = $"I65_{suffix}_Pwd";

        OracleConnection.ClearAllPools();
        await using var adminConn = CreateConnection(adminConnectionString);
        await OpenWithRetryAsync(adminConn);
        await ExecuteAsync(adminConn, $"CREATE USER {schemaUser} IDENTIFIED BY \"{schemaPassword}\"");
        await ExecuteAsync(adminConn, $"GRANT CREATE SESSION, CREATE TABLE, CREATE SEQUENCE, CREATE TRIGGER, UNLIMITED TABLESPACE TO {schemaUser}");

        string isolatedConnectionString = ReplaceCredentials(adminConnectionString, schemaUser, schemaPassword);
        WebApplication? app = null;

        try
        {
            await using var schemaConn = CreateConnection(isolatedConnectionString);
            await OpenWithRetryAsync(schemaConn);

            // 1. Minimal institutional prerequisite tables including REAL CK_RL_AUD_ACCION constraint.
            await CreatePrerequisiteObjectsAsync(schemaConn);

            // 2. Apply real calculation DDL + VALUE contract + seed 25 intact (47 resources).
            await ExecutePlSqlScriptAsync(schemaConn, "database/19_matrices_riesgos/transicion/15_ddl_configuracion_calculo_312.sql");
            await ExecutePlSqlScriptAsync(schemaConn, "database/19_matrices_riesgos/transicion/28_ddl_argumento_value_315.sql");
            await ExecutePlSqlScriptAsync(schemaConn, "database/19_matrices_riesgos/transicion/25_carga_formula_institucional_315.sql");

            Assert.Equal(10, await ScalarIntAsync(schemaConn, "SELECT COUNT(*) FROM RL_MR_FUNCIONES"));
            Assert.Equal(18, await ScalarIntAsync(schemaConn, "SELECT COUNT(*) FROM RL_MR_FUNCION_ARGUMENTOS"));
            Assert.Equal(3, await ScalarIntAsync(schemaConn, "SELECT COUNT(*) FROM RL_MR_PARAMETROS_CALCULO"));
            Assert.Equal(34, await ScalarIntAsync(schemaConn, "SELECT COUNT(*) FROM RL_MR_FORMULAS"));

            // N5.1: Verify fresh seed 25 populates all 34 official N1 formula names and re-execution preserves custom names.
            await VerifySeed25NomenclatureAndIdempotencyAsync(schemaConn);
            _output.WriteLine("ISSUE65_XE_N5_NOM_SEED_34=PASS");

            // 3. Materialize the 4 canonical calculation catalogs using REAL Script 66 in BasePersisted schema,
            // verify unauthorized actor rejection, idempotent re-execution, and non-overwrite divergence rejection.
            await VerifyAndMaterializeScript66OnBasePersistedAsync(schemaConn);
            var seededCatalogIds = await SeedAuxiliaryCatalogsBasePersistedAsync(schemaConn);

            var auditToggle = new AuditFailureToggle();
            app = await CreateApiHostAsync(isolatedConnectionString, auditToggle);
            using var http = new HttpClient { BaseAddress = new Uri(ResolveAddress(app)) };

            // 4. Verify REAL backend eligibility contracts in BasePersisted schema (excludes capture-role MR_AREA_RESPONSABLE)
            // and exact institutional hashes/revisions for all 4 Script-66 materialized calculation catalogs.
            var baseDepsResp = await SendAsync(http, HttpMethod.Get, "/api/matrices-riesgos/configuracion-calculo/recursos/dependencias-publicables", 1004, SystemRoles.Administrador);
            Assert.Equal(HttpStatusCode.OK, baseDepsResp.StatusCode);
            var baseDeps = await ReadDataAsync<List<DependenciaRecursoCalculoDto>>(baseDepsResp);
            var baseCatCodes = baseDeps.Where(d => d.Tipo == "CATALOG").Select(d => d.Codigo).OrderBy(c => c).ToArray();
            Assert.Equal<string>(
                new[] { "CAT_DRAFT_CALC", "CAT_EFECTIVIDAD_ESCALA", "CAT_EFECTIVIDAD_NIVEL", "CAT_EFECTIVIDAD_PORCENTAJE", "CAT_NIVEL_RIESGO" }.AsEnumerable(),
                baseCatCodes.AsEnumerable());
            var expectedP28Hashes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["CAT_NIVEL_RIESGO"] = "53e16a7f057fe9de26a7847dfce552c87920a3b08407f13d576634d1990d7797",
                ["CAT_EFECTIVIDAD_ESCALA"] = "f81b09a9d8cd9166233fb6e3e6aac40213800c81da94cc16f6cf6505496ede16",
                ["CAT_EFECTIVIDAD_NIVEL"] = "00e41e8ddbc92f50094ef0f289d6bf89038525dddfe3d75f579925ccbf392d95",
                ["CAT_EFECTIVIDAD_PORCENTAJE"] = "be7eea7c0db562c7e6b710222e1cdf7ec822ecb4674e7f3f72c3088a7adcc921"
            };
            foreach ((string catCode, string expectedHash) in expectedP28Hashes)
            {
                DependenciaRecursoCalculoDto dep = Assert.Single(baseDeps, d => d.Tipo == "CATALOG" && d.Codigo.Equals(catCode, StringComparison.OrdinalIgnoreCase));
                Assert.Equal(expectedHash, dep.Hash, ignoreCase: true);
                Assert.Equal(1, dep.Version);
                Assert.True(dep.RevisionCatalogoId > 0);
                Assert.False(string.IsNullOrWhiteSpace(dep.RuntimeHash));
            }
            _output.WriteLine("ISSUE65_XE_SCRIPT66_P28_IDEMPOTENT=PASS");

            // 4b. N5-CAP-ROL + N5-CHAIN on REAL BasePersisted Oracle XE: verify role preservation
            // via real MatricesRiesgosRepository.RecuperarCatalogosAprobadosAsync (FusionarBibliotecaAprobadaAsync),
            // physical VER_JSON persistence/re-read, capture exclusion, idempotency, and lost-role detection.
            await VerifyBasePersistedCatalogRoleAndCaptureExclusionAsync(app.Services, schemaConn);
            _output.WriteLine("ISSUE65_XE_N5_CAP_ROL_BASEPERSISTED=PASS");

            // 4c. N5-CAT-GESTOR BasePersisted compatibility: HTTP 409 (never ORA-00904 HTTP 500!),
            // flujoGobernadoDisponible=false, and DBA precheck 67 passes cleanly on BasePersisted.
            var baseAdminResp = await SendCatalogoAsync(http, HttpMethod.Get, "/api/catalogos/matrices/biblioteca/administracion", 1004, SystemRoles.Administrador);
            Assert.Equal(HttpStatusCode.OK, baseAdminResp.StatusCode);
            string baseAdminJson = await baseAdminResp.Content.ReadAsStringAsync();
            Assert.Contains("\"flujoGobernadoDisponible\":false", baseAdminJson, StringComparison.OrdinalIgnoreCase);

            var baseCreateBlocked = await SendCatalogoJsonAsync(http, HttpMethod.Post, "/api/catalogos/matrices",
                new RL.API.Features.Catalogos.Contracts.CrearCatalogoMatricesDto("CAT_N5_BLOCKED", "Bloqueado en BasePersisted", "CAPTURA"),
                1001, SystemRoles.Administrador);
            Assert.Equal(HttpStatusCode.Conflict, baseCreateBlocked.StatusCode);
            string baseCreateBody = await baseCreateBlocked.Content.ReadAsStringAsync();
            Assert.Contains("BasePersisted", baseCreateBody, StringComparison.Ordinal);

            await ExecutePlSqlScriptAsync(schemaConn, "database/19_matrices_riesgos/transicion/67_precheck_catalogos_gobernanza_solo_lectura.sql");
            _output.WriteLine("ISSUE65_XE_N5_CAT_BASEPERSISTED_GUARD=PASS");

            // 4d. TRUE 0->8 DBA proposal lifecycle on genuine BasePersisted (0/8 cols, including inactive legacy prue/PRUE):
            // 67 precheck -> 68 DDL (0->8) -> 69 postcheck -> 68 idempotent re-run -> 69 postcheck -> 70 allowed rollback (8->0)!
            await VerifyDbaGovernanceScripts67To70FromTrueBasePersistedOnXeAsync(schemaConn, isolatedConnectionString, seededCatalogIds["CAT_EFECTIVIDAD_NIVEL"]);
            _output.WriteLine("ISSUE65_XE_DBA_67_70_TRUE_0_TO_8=PASS");

            // 5. Verify partial/inconsistent catalog schema fails closed (HTTP 400).
            await ExecuteAsync(schemaConn, "ALTER TABLE RL_MR_CATALOGOS ADD (CAT_ESTADO VARCHAR2(20) DEFAULT 'APPROVED' NOT NULL)");
            CliResult partialPreflight = await RunGovernanceCliAsync(isolatedConnectionString, true, "--preflight-catalog-governance");
            Assert.Equal(1, partialPreflight.ExitCode);
            Assert.Contains("CATALOG_GOVERNANCE=FAIL", partialPreflight.StdErr, StringComparison.Ordinal);
            var partialDepsResp = await SendAsync(http, HttpMethod.Get, "/api/matrices-riesgos/configuracion-calculo/recursos/dependencias-publicables", 1004, SystemRoles.Administrador);
            Assert.Equal(HttpStatusCode.BadRequest, partialDepsResp.StatusCode);

            // 6. Upgrade to full Governed catalog schema (8 columns) and verify APPROVED + role filtering.
            await ExecuteAsync(schemaConn, "ALTER TABLE RL_MR_CATALOGOS DROP COLUMN CAT_ESTADO");
            Assert.Equal(CatalogLibrarySchemaState.BasePersisted, await CatalogWorkflowSchema.InspectAsync(schemaConn));
            CliResult governedApply = await RunGovernanceCliAsync(isolatedConnectionString, true, "--apply-catalog-governance");
            Assert.True(governedApply.ExitCode == 0, SafeCliDiagnostic("apply after partial-schema recovery", governedApply));
            await ExecuteAsync(schemaConn, @"UPDATE RL_MR_CATALOGOS c
                SET CAT_ESTADO='APPROVED', CAT_CREADOR_ID=1001, CAT_APROBADOR_ID=1003, CAT_FECHA_APROBACION=SYSDATE
                WHERE c.CAT_ID IN (:nivel,:escala,:nivelEfectividad,:porcentaje,:draft)",
                ("nivel", seededCatalogIds["CAT_NIVEL_RIESGO"]), ("escala", seededCatalogIds["CAT_EFECTIVIDAD_ESCALA"]),
                ("nivelEfectividad", seededCatalogIds["CAT_EFECTIVIDAD_NIVEL"]),
                ("porcentaje", seededCatalogIds["CAT_EFECTIVIDAD_PORCENTAJE"]), ("draft", seededCatalogIds["CAT_DRAFT_CALC"]));
            await ExecuteAsync(schemaConn, "UPDATE RL_MR_CATALOGOS SET CAT_ESTADO='DRAFT' WHERE CAT_ID=:id", ("id", seededCatalogIds["CAT_DRAFT_CALC"]));
            await ExecuteAsync(schemaConn, "COMMIT");
            foreach (string calculationCatalog in new[] { "CAT_NIVEL_RIESGO", "CAT_EFECTIVIDAD_ESCALA", "CAT_EFECTIVIDAD_NIVEL", "CAT_EFECTIVIDAD_PORCENTAJE" })
            {
                long catalogId = seededCatalogIds[calculationCatalog];
                Assert.Equal("APPROVED", await ScalarTextAsync(schemaConn, "SELECT CAT_ESTADO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", catalogId)));
                Assert.Equal("CALCULO", await ScalarTextAsync(schemaConn, "SELECT CAT_ROL_SEMANTICO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", catalogId)));
            }
            Assert.Equal("DRAFT", await ScalarTextAsync(schemaConn, "SELECT CAT_ESTADO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", seededCatalogIds["CAT_DRAFT_CALC"])));
            var govDepsResp = await SendAsync(http, HttpMethod.Get, "/api/matrices-riesgos/configuracion-calculo/recursos/dependencias-publicables", 1004, SystemRoles.Administrador);
            Assert.Equal(HttpStatusCode.OK, govDepsResp.StatusCode);
            var govDeps = await ReadDataAsync<List<DependenciaRecursoCalculoDto>>(govDepsResp);
            var govCatCodes = govDeps.Where(d => d.Tipo == "CATALOG").Select(d => d.Codigo).OrderBy(c => c).ToArray();
            Assert.Equal<string>(
                new[] { "CAT_EFECTIVIDAD_ESCALA", "CAT_EFECTIVIDAD_NIVEL", "CAT_EFECTIVIDAD_PORCENTAJE", "CAT_NIVEL_RIESGO" }.AsEnumerable(),
                govCatCodes.AsEnumerable());
            _output.WriteLine("ISSUE65_XE_CATALOG_MODES=PASS");

            // 7. Ordinary dependency reads follow effective module authorization, not role name.
            // The synthetic authorization store assigns module 10 to users 1001–1005.
            var analystDepsResp = await SendAsync(http, HttpMethod.Get, "/api/matrices-riesgos/configuracion-calculo/recursos/dependencias-publicables", 1005, "Analista");
            Assert.Equal(HttpStatusCode.OK, analystDepsResp.StatusCode);
            var analystDeps = await ReadDataAsync<List<DependenciaRecursoCalculoDto>>(analystDepsResp);
            var adminDependencyProjection = govDeps
                .Select(d => (d.Tipo, d.Codigo, d.VersionId, d.Version, d.Hash, d.RevisionCatalogoId, d.RuntimeHash))
                .OrderBy(d => d.Tipo, StringComparer.Ordinal)
                .ThenBy(d => d.Codigo, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            var analystDependencyProjection = analystDeps
                .Select(d => (d.Tipo, d.Codigo, d.VersionId, d.Version, d.Hash, d.RevisionCatalogoId, d.RuntimeHash))
                .OrderBy(d => d.Tipo, StringComparer.Ordinal)
                .ThenBy(d => d.Codigo, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            Assert.Equal(adminDependencyProjection, analystDependencyProjection);

            // Publication remains a privileged operation even when the actor has module 10.
            var forbiddenPublish = await SendJsonAsync(http, HttpMethod.Post, "/api/matrices-riesgos/configuracion-calculo/recursos/FUNCTION/1/publicar",
                new PublicarRecursoCalculoDto
                {
                    HashEsperado = new string('A', 64),
                    VersionRow = 1,
                    Motivo = "Intento de publicación directa por usuario no administrador",
                    Dependencias = []
                }, 1005, "Analista");
            Assert.Equal(HttpStatusCode.Forbidden, forbiddenPublish.StatusCode);

            // 8. Verify fail-closed precheck BEFORE pins schema 62 is applied (no auto-DDL).
            long ifVersionId = await ScalarLongAsync(schemaConn, "SELECT v.FUV_ID FROM RL_MR_FUNCION_VERSIONES v JOIN RL_MR_FUNCIONES f ON f.FUN_ID=v.FUV_FUNCION_ID WHERE f.FUN_CODIGO='IF' AND v.FUV_VERSION=1");
            string ifHash = await ScalarTextAsync(schemaConn, "SELECT FUV_HASH FROM RL_MR_FUNCION_VERSIONES WHERE FUV_ID=:id", ("id", ifVersionId));
            // GTIC permits an administrator to create, review, and approve their own resource.
            Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Patch, $"/api/matrices-riesgos/configuracion-calculo/funcion-versiones/{ifVersionId}/estado",
                new CambiarEstadoConfiguracionDto { Estado = "IN_REVIEW", VersionRow = 1 }, 1001, SystemRoles.Administrador)).StatusCode);
            // Approval is still an administrator capability and remains guarded by the workflow transition.
            Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Patch, $"/api/matrices-riesgos/configuracion-calculo/funcion-versiones/{ifVersionId}/estado",
                new CambiarEstadoConfiguracionDto { Estado = "APPROVED", VersionRow = 2 }, 1001, SystemRoles.Administrador)).StatusCode);
            // Direct PATCH to PUBLISHED is rejected (HTTP 400).
            Assert.Equal(HttpStatusCode.BadRequest, (await SendJsonAsync(http, HttpMethod.Patch, $"/api/matrices-riesgos/configuracion-calculo/funcion-versiones/{ifVersionId}/estado",
                new CambiarEstadoConfiguracionDto { Estado = "PUBLISHED", VersionRow = 3 }, 1004, SystemRoles.Administrador)).StatusCode);
            // Publish without pins tables MUST fail closed (HTTP 400) and NOT create tables!
            var noPinsSchemaResp = await SendJsonAsync(http, HttpMethod.Post, $"/api/matrices-riesgos/configuracion-calculo/recursos/FUNCTION/{ifVersionId}/publicar",
                new PublicarRecursoCalculoDto { HashEsperado = ifHash, VersionRow = 3, Motivo = "Intento previo a migración 62 de pins durables", Dependencias = [] }, 1004, SystemRoles.Administrador);
            Assert.Equal(HttpStatusCode.BadRequest, noPinsSchemaResp.StatusCode);
            Assert.Equal(0, await ScalarIntAsync(schemaConn, "SELECT COUNT(*) FROM USER_TABLES WHERE TABLE_NAME IN ('RL_MR_CALC_PUBLICACIONES','RL_MR_CALC_PUBLICACION_DEPS')"));
            Assert.Equal("APPROVED", await ScalarTextAsync(schemaConn, "SELECT FUV_ESTADO FROM RL_MR_FUNCION_VERSIONES WHERE FUV_ID=:id", ("id", ifVersionId)));
            _output.WriteLine("ISSUE65_XE_SCHEMA_PRECHECK=PASS");

            // 9. Execute real scripts 62_precheck, 62_apply, 63_postcheck, 64_rollback (empty), and re-apply 62+63.
            await ExecutePlSqlScriptAsync(schemaConn, "database/19_matrices_riesgos/transicion/62_precheck_resource_publication_pins.sql");
            await ExecutePlSqlScriptAsync(schemaConn, "database/19_matrices_riesgos/transicion/62_apply_resource_publication_pins.sql");
            await ExecutePlSqlScriptAsync(schemaConn, "database/19_matrices_riesgos/transicion/63_postcheck_resource_publication_pins.sql");
            await ExecutePlSqlScriptAsync(schemaConn, "database/19_matrices_riesgos/transicion/64_rollback_resource_publication_pins.sql");
            Assert.Equal(0, await ScalarIntAsync(schemaConn, "SELECT COUNT(*) FROM USER_TABLES WHERE TABLE_NAME IN ('RL_MR_CALC_PUBLICACIONES','RL_MR_CALC_PUBLICACION_DEPS')"));
            await ExecutePlSqlScriptAsync(schemaConn, "database/19_matrices_riesgos/transicion/62_apply_resource_publication_pins.sql");
            await ExecutePlSqlScriptAsync(schemaConn, "database/19_matrices_riesgos/transicion/63_postcheck_resource_publication_pins.sql");

            // 10. P29: Draft create, edit, concurrency conflict, reopen for synthetic Parameter.
            var createParamResp = await SendJsonAsync(http, HttpMethod.Post, "/api/matrices-riesgos/configuracion-calculo/parametros",
                new CrearParametroDto
                {
                    Codigo = "P_I65_DRAFT_TEST",
                    Nombre = "Parámetro sintético borrador",
                    VersionInicial = new CrearParametroVersionDto { Tipo = "DECIMAL", ValorDecimal = 0.25m }
                }, 1001, SystemRoles.Administrador);
            Assert.Equal(HttpStatusCode.OK, createParamResp.StatusCode);
            long draftParamId = await ReadDataAsync<long>(createParamResp);
            var draftParamVersions = await ReadDataAsync<List<ParametroVersionDto>>(
                await SendAsync(http, HttpMethod.Get, $"/api/matrices-riesgos/configuracion-calculo/parametros/{draftParamId}/versiones", 1001, SystemRoles.Administrador));
            long draftParamVerId = Assert.Single(draftParamVersions).Id;
            int paramRowsBeforeRetry = await ScalarIntAsync(schemaConn, "SELECT COUNT(*) FROM RL_MR_PARAMETRO_VERSIONES WHERE PAV_ID=:id", ("id", draftParamVerId));
            int paramAuditsBeforeRetry = await ScalarIntAsync(schemaConn, "SELECT COUNT(*) FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_PARAMETRO_VERSIONES' AND AUD_REGISTRO_ID=:id AND AUD_ACCION='INSERT'", ("id", draftParamVerId.ToString(CultureInfo.InvariantCulture)));
            HttpResponseMessage sameParameterRetry = await SendJsonAsync(http, HttpMethod.Post, $"/api/matrices-riesgos/configuracion-calculo/parametros/{draftParamId}/versiones",
                new CrearParametroVersionDto { Tipo = "DECIMAL", ValorDecimal = 0.25m }, 1001, SystemRoles.Administrador);
            Assert.Equal(HttpStatusCode.OK, sameParameterRetry.StatusCode);
            Assert.Equal(draftParamVerId, await ReadDataAsync<long>(sameParameterRetry));
            Assert.Equal(paramRowsBeforeRetry, await ScalarIntAsync(schemaConn, "SELECT COUNT(*) FROM RL_MR_PARAMETRO_VERSIONES WHERE PAV_ID=:id", ("id", draftParamVerId)));
            Assert.Equal(paramAuditsBeforeRetry, await ScalarIntAsync(schemaConn, "SELECT COUNT(*) FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_PARAMETRO_VERSIONES' AND AUD_REGISTRO_ID=:id AND AUD_ACCION='INSERT'", ("id", draftParamVerId.ToString(CultureInfo.InvariantCulture))));
            Assert.Equal(HttpStatusCode.Conflict, (await SendJsonAsync(http, HttpMethod.Post, $"/api/matrices-riesgos/configuracion-calculo/parametros/{draftParamId}/versiones",
                new CrearParametroVersionDto { Tipo = "DECIMAL", ValorDecimal = 0.26m }, 1001, SystemRoles.Administrador)).StatusCode);
            Assert.Equal(paramRowsBeforeRetry, await ScalarIntAsync(schemaConn, "SELECT COUNT(*) FROM RL_MR_PARAMETRO_VERSIONES WHERE PAV_ID=:id", ("id", draftParamVerId)));
            Assert.Equal(paramAuditsBeforeRetry, await ScalarIntAsync(schemaConn, "SELECT COUNT(*) FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_PARAMETRO_VERSIONES' AND AUD_REGISTRO_ID=:id AND AUD_ACCION='INSERT'", ("id", draftParamVerId.ToString(CultureInfo.InvariantCulture))));
            Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Put, $"/api/matrices-riesgos/configuracion-calculo/parametro-versiones/{draftParamVerId}",
                new ActualizarParametroBorradorDto { Tipo = "DECIMAL", ValorDecimal = 0.30m, VersionRow = 1 }, 1001, SystemRoles.Administrador)).StatusCode);
            // Stale versionRow -> 409 Conflict!
            Assert.Equal(HttpStatusCode.Conflict, (await SendJsonAsync(http, HttpMethod.Put, $"/api/matrices-riesgos/configuracion-calculo/parametro-versiones/{draftParamVerId}",
                new ActualizarParametroBorradorDto { Tipo = "DECIMAL", ValorDecimal = 0.35m, VersionRow = 1 }, 1001, SystemRoles.Administrador)).StatusCode);
            // Reopen DRAFT -> IN_REVIEW -> DRAFT -> IN_REVIEW -> APPROVED -> DRAFT!
            Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Patch, $"/api/matrices-riesgos/configuracion-calculo/parametro-versiones/{draftParamVerId}/estado",
                new CambiarEstadoConfiguracionDto { Estado = "IN_REVIEW", VersionRow = 2 }, 1002, SystemRoles.Administrador)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Patch, $"/api/matrices-riesgos/configuracion-calculo/parametro-versiones/{draftParamVerId}/estado",
                new CambiarEstadoConfiguracionDto { Estado = "DRAFT", VersionRow = 3 }, 1002, SystemRoles.Administrador)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Patch, $"/api/matrices-riesgos/configuracion-calculo/parametro-versiones/{draftParamVerId}/estado",
                new CambiarEstadoConfiguracionDto { Estado = "IN_REVIEW", VersionRow = 4 }, 1002, SystemRoles.Administrador)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Patch, $"/api/matrices-riesgos/configuracion-calculo/parametro-versiones/{draftParamVerId}/estado",
                new CambiarEstadoConfiguracionDto { Estado = "APPROVED", VersionRow = 5 }, 1003, SystemRoles.Administrador)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Patch, $"/api/matrices-riesgos/configuracion-calculo/parametro-versiones/{draftParamVerId}/estado",
                new CambiarEstadoConfiguracionDto { Estado = "DRAFT", VersionRow = 6 }, 1003, SystemRoles.Administrador)).StatusCode);

            // Equivalent concurrent retries reuse the same physical DRAFT version and
            // do not add rows or INSERT audit records. Divergent concurrent requests
            // fail closed without changing that durable draft.
            int concurrentParamRowsBefore = await ScalarIntAsync(schemaConn,
                "SELECT COUNT(*) FROM RL_MR_PARAMETRO_VERSIONES WHERE PAV_PARAMETRO_ID=:id", ("id", draftParamId));
            int concurrentParamAuditsBefore = await ScalarIntAsync(schemaConn,
                "SELECT COUNT(*) FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_PARAMETRO_VERSIONES' AND AUD_REGISTRO_ID=:id AND AUD_ACCION='INSERT'",
                ("id", draftParamVerId.ToString(CultureInfo.InvariantCulture)));
            HttpResponseMessage[] equivalentRetries = await Task.WhenAll(
                SendJsonAsync(http, HttpMethod.Post, $"/api/matrices-riesgos/configuracion-calculo/parametros/{draftParamId}/versiones",
                    new CrearParametroVersionDto { Tipo = "DECIMAL", ValorDecimal = 0.30m }, 1001, SystemRoles.Administrador),
                SendJsonAsync(http, HttpMethod.Post, $"/api/matrices-riesgos/configuracion-calculo/parametros/{draftParamId}/versiones",
                    new CrearParametroVersionDto { Tipo = "DECIMAL", ValorDecimal = 0.30m }, 1001, SystemRoles.Administrador));
            long[] equivalentIds = new long[equivalentRetries.Length];
            for (int i = 0; i < equivalentRetries.Length; i++)
            {
                Assert.Equal(HttpStatusCode.OK, equivalentRetries[i].StatusCode);
                equivalentIds[i] = await ReadDataAsync<long>(equivalentRetries[i]);
            }
            Assert.All(equivalentIds, id => Assert.Equal(draftParamVerId, id));
            Assert.Equal(concurrentParamRowsBefore, await ScalarIntAsync(schemaConn,
                "SELECT COUNT(*) FROM RL_MR_PARAMETRO_VERSIONES WHERE PAV_PARAMETRO_ID=:id", ("id", draftParamId)));
            Assert.Equal(concurrentParamAuditsBefore, await ScalarIntAsync(schemaConn,
                "SELECT COUNT(*) FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_PARAMETRO_VERSIONES' AND AUD_REGISTRO_ID=:id AND AUD_ACCION='INSERT'",
                ("id", draftParamVerId.ToString(CultureInfo.InvariantCulture))));

            HttpResponseMessage[] divergentRetries = await Task.WhenAll(
                SendJsonAsync(http, HttpMethod.Post, $"/api/matrices-riesgos/configuracion-calculo/parametros/{draftParamId}/versiones",
                    new CrearParametroVersionDto { Tipo = "DECIMAL", ValorDecimal = 0.31m }, 1001, SystemRoles.Administrador),
                SendJsonAsync(http, HttpMethod.Post, $"/api/matrices-riesgos/configuracion-calculo/parametros/{draftParamId}/versiones",
                    new CrearParametroVersionDto { Tipo = "DECIMAL", ValorDecimal = 0.32m }, 1001, SystemRoles.Administrador));
            foreach (HttpResponseMessage divergentRetry in divergentRetries)
            {
                Assert.Equal(HttpStatusCode.Conflict, divergentRetry.StatusCode);
                divergentRetry.Dispose();
            }
            Assert.Equal(concurrentParamRowsBefore, await ScalarIntAsync(schemaConn,
                "SELECT COUNT(*) FROM RL_MR_PARAMETRO_VERSIONES WHERE PAV_PARAMETRO_ID=:id", ("id", draftParamId)));
            Assert.Equal(concurrentParamAuditsBefore, await ScalarIntAsync(schemaConn,
                "SELECT COUNT(*) FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_PARAMETRO_VERSIONES' AND AUD_REGISTRO_ID=:id AND AUD_ACCION='INSERT'",
                ("id", draftParamVerId.ToString(CultureInfo.InvariantCulture))));
            _output.WriteLine("ISSUE65_XE_P29_DRAFT_LIFECYCLE=PASS");

            // 11. Phase 1 (P26 + P27 + P31): Publish ALL 10 intact seed 25 functions & ALL 3 weight parameters.
            // GTIC allows the administrator who approved IF (1003) to publish it; workflow and Publication Gate still apply.
            var ifPublication = new PublicarRecursoCalculoDto
            {
                HashEsperado = ifHash,
                VersionRow = 3,
                Motivo = "Publicación gobernada de función nativa IF",
                Dependencias = []
            };
            Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Post, $"/api/matrices-riesgos/configuracion-calculo/recursos/FUNCTION/{ifVersionId}/publicar",
                ifPublication, 1003, SystemRoles.Administrador)).StatusCode);
            // An idempotent retry is bound to its original actor and reason; another actor cannot claim it.
            Assert.Equal(HttpStatusCode.Conflict, (await SendJsonAsync(http, HttpMethod.Post, $"/api/matrices-riesgos/configuracion-calculo/recursos/FUNCTION/{ifVersionId}/publicar",
                new PublicarRecursoCalculoDto
                {
                    HashEsperado = ifHash,
                    VersionRow = 3,
                    Motivo = "Publicación repetida por otro administrador",
                    Dependencias = []
                }, 1004, SystemRoles.Administrador)).StatusCode);

            var allFunctions = await ReadDataAsync<List<FuncionDto>>(
                await SendAsync(http, HttpMethod.Get, "/api/matrices-riesgos/configuracion-calculo/funciones", 1004, SystemRoles.Administrador));
            foreach (FuncionDto fn in allFunctions.Where(f => !f.Codigo.Equals("IF", StringComparison.OrdinalIgnoreCase)))
            {
                var versions = await ReadDataAsync<List<FuncionVersionDto>>(
                    await SendAsync(http, HttpMethod.Get, $"/api/matrices-riesgos/configuracion-calculo/funciones/{fn.Id}/versiones", 1004, SystemRoles.Administrador));
                FuncionVersionDto v = Assert.Single(versions);
                Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Patch, $"/api/matrices-riesgos/configuracion-calculo/funcion-versiones/{v.Id}/estado",
                    new CambiarEstadoConfiguracionDto { Estado = "IN_REVIEW", VersionRow = v.VersionRow }, 1002, SystemRoles.Administrador)).StatusCode);
                Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Patch, $"/api/matrices-riesgos/configuracion-calculo/funcion-versiones/{v.Id}/estado",
                    new CambiarEstadoConfiguracionDto { Estado = "APPROVED", VersionRow = v.VersionRow + 1 }, 1003, SystemRoles.Administrador)).StatusCode);
                var pubResp = await SendJsonAsync(http, HttpMethod.Post, $"/api/matrices-riesgos/configuracion-calculo/recursos/FUNCTION/{v.Id}/publicar",
                    new PublicarRecursoCalculoDto { HashEsperado = v.Hash, VersionRow = v.VersionRow + 2, Motivo = $"Publicación gobernada de función nativa {fn.Codigo}", Dependencias = [] }, 1004, SystemRoles.Administrador);
                Assert.True(pubResp.StatusCode == HttpStatusCode.OK, $"Function {fn.Codigo} publish failed ({pubResp.StatusCode}): {await pubResp.Content.ReadAsStringAsync()}");
            }

            var allParams = await ReadDataAsync<List<ParametroDto>>(
                await SendAsync(http, HttpMethod.Get, "/api/matrices-riesgos/configuracion-calculo/parametros", 1004, SystemRoles.Administrador));
            foreach (ParametroDto param in allParams.Where(p => p.Codigo.StartsWith("PESO_", StringComparison.OrdinalIgnoreCase)))
            {
                var versions = await ReadDataAsync<List<ParametroVersionDto>>(
                    await SendAsync(http, HttpMethod.Get, $"/api/matrices-riesgos/configuracion-calculo/parametros/{param.Id}/versiones", 1004, SystemRoles.Administrador));
                ParametroVersionDto v = Assert.Single(versions);
                Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Patch, $"/api/matrices-riesgos/configuracion-calculo/parametro-versiones/{v.Id}/estado",
                    new CambiarEstadoConfiguracionDto { Estado = "IN_REVIEW", VersionRow = v.VersionRow }, 1002, SystemRoles.Administrador)).StatusCode);
                Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Patch, $"/api/matrices-riesgos/configuracion-calculo/parametro-versiones/{v.Id}/estado",
                    new CambiarEstadoConfiguracionDto { Estado = "APPROVED", VersionRow = v.VersionRow + 1 }, 1003, SystemRoles.Administrador)).StatusCode);
                var pubResp = await SendJsonAsync(http, HttpMethod.Post, $"/api/matrices-riesgos/configuracion-calculo/recursos/PARAMETER/{v.Id}/publicar",
                    new PublicarRecursoCalculoDto { HashEsperado = v.Hash, VersionRow = v.VersionRow + 2, Motivo = $"Publicación gobernada de parámetro peso {param.Codigo}", Dependencias = [] }, 1004, SystemRoles.Administrador);
                Assert.True(pubResp.StatusCode == HttpStatusCode.OK, $"Parameter {param.Codigo} publish failed ({pubResp.StatusCode}): {await pubResp.Content.ReadAsStringAsync()}");
            }

            // 12. Phase 2 (P32): Publish ALL 34 intact seed 25 formulas via real HTTP API with exact pins!
            var availableDeps = await ReadDataAsync<List<DependenciaRecursoCalculoDto>>(
                await SendAsync(http, HttpMethod.Get, "/api/matrices-riesgos/configuracion-calculo/recursos/dependencias-publicables", 1004, SystemRoles.Administrador));
            var depLookup = availableDeps.ToDictionary(d => $"{d.Tipo}|{d.Codigo}", StringComparer.OrdinalIgnoreCase);
            Assert.Equal(10, availableDeps.Count(d => d.Tipo == "FUNCTION"));
            Assert.Equal(3, availableDeps.Count(d => d.Tipo == "PARAMETER"));
            Assert.Equal(4, availableDeps.Count(d => d.Tipo == "CATALOG"));

            var knownFields = InstitutionalFormulaReferenceResolver
                .ExpandAllowedNames(CampoCanonicoRegistry.Todos
                    .SelectMany(f => new[] { f.ClaveCanonica, f.ClaveActual, f.ClaveBuilder })
                    .Concat(InstitutionalCalculationContextKeys.Reserved))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var engine = new FormulaEngine();
            var nativeRegistry = new InMemoryFunctionRegistry(NativeFunctionCatalog.CreateDefaultDefinitions());

            var allFormulas = await ReadDataAsync<List<FormulaDto>>(
                await SendAsync(http, HttpMethod.Get, "/api/matrices-riesgos/configuracion-calculo/formulas", 1004, SystemRoles.Administrador));
            Assert.Equal(34, allFormulas.Count);

            long f09VersionId = 0;
            string f09Hash = string.Empty;
            int f09ApprovedRow = 0;
            List<DependenciaRecursoCalculoDto> f09Deps = [];
            string f09Motivo = string.Empty;

            foreach (FormulaDto formula in allFormulas.OrderBy(f => f.Codigo, StringComparer.Ordinal))
            {
                var versions = await ReadDataAsync<List<FormulaVersionDto>>(
                    await SendAsync(http, HttpMethod.Get, $"/api/matrices-riesgos/configuracion-calculo/formulas/{formula.Id}/versiones", 1004, SystemRoles.Administrador));
                FormulaVersionDto v = Assert.Single(versions);
                FormulaExpressionAnalysis analysis = engine.AnalyzeExpression(v.Expresion, nativeRegistry);

                var deps = new List<DependenciaRecursoCalculoDto>();
                foreach (string fnName in analysis.ReferencedFunctions)
                    deps.Add(depLookup[$"FUNCTION|{fnName}"]);
                foreach (string paramName in analysis.ReferencedNames.Where(n => !knownFields.Contains(n)))
                    deps.Add(depLookup[$"PARAMETER|{paramName}"]);
                if (analysis.ReferencedCatalogs is not null)
                    foreach (string catCode in analysis.ReferencedCatalogs)
                        deps.Add(depLookup[$"CATALOG|{catCode}"]);

                Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Patch, $"/api/matrices-riesgos/configuracion-calculo/formula-versiones/{v.Id}/estado",
                    new CambiarEstadoConfiguracionDto { Estado = "IN_REVIEW", VersionRow = v.VersionRow }, 1002, SystemRoles.Administrador)).StatusCode);
                Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Patch, $"/api/matrices-riesgos/configuracion-calculo/formula-versiones/{v.Id}/estado",
                    new CambiarEstadoConfiguracionDto { Estado = "APPROVED", VersionRow = v.VersionRow + 1 }, 1003, SystemRoles.Administrador)).StatusCode);

                string motivo = $"Publicación institucional verificada de {formula.Codigo}";
                var pubResp = await SendJsonAsync(http, HttpMethod.Post, $"/api/matrices-riesgos/configuracion-calculo/recursos/FORMULA/{v.Id}/publicar",
                    new PublicarRecursoCalculoDto { HashEsperado = v.Hash, VersionRow = v.VersionRow + 2, Motivo = motivo, Dependencias = deps }, 1004, SystemRoles.Administrador);
                Assert.True(pubResp.StatusCode == HttpStatusCode.OK, $"Formula {formula.Codigo} publish failed ({pubResp.StatusCode}): {await pubResp.Content.ReadAsStringAsync()}");

                if (formula.Codigo.Equals("F09_EFECTIVIDAD_TOTAL_PONDERADA", StringComparison.OrdinalIgnoreCase))
                {
                    f09VersionId = v.Id;
                    f09Hash = v.Hash;
                    f09ApprovedRow = v.VersionRow + 2;
                    f09Deps = deps;
                    f09Motivo = motivo;
                }
            }

            // Independent DB verification of all 47 published resources & CK_RL_AUD_ACCION audit compliance!
            await using var verifyConn = CreateConnection(isolatedConnectionString);
            await OpenWithRetryAsync(verifyConn);
            Assert.Equal(47, await ScalarIntAsync(verifyConn, "SELECT COUNT(*) FROM RL_MR_CALC_PUBLICACIONES"));
            Assert.Equal(10, await ScalarIntAsync(verifyConn, "SELECT COUNT(*) FROM RL_MR_CALC_PUBLICACIONES WHERE RCP_RECURSO_TIPO='FUNCTION'"));
            Assert.Equal(3, await ScalarIntAsync(verifyConn, "SELECT COUNT(*) FROM RL_MR_CALC_PUBLICACIONES WHERE RCP_RECURSO_TIPO='PARAMETER'"));
            Assert.Equal(34, await ScalarIntAsync(verifyConn, "SELECT COUNT(*) FROM RL_MR_CALC_PUBLICACIONES WHERE RCP_RECURSO_TIPO='FORMULA'"));
            Assert.Equal(47, await ScalarIntAsync(verifyConn, "SELECT COUNT(*) FROM RL_AUDITORIA WHERE AUD_ACCION='UPDATE' AND DBMS_LOB.INSTR(AUD_DATOS_NVO, '\"accionNegocio\":\"PUBLISH\"') > 0"));
            _output.WriteLine("ISSUE65_XE_47_PUBLISHED=47/47");

            // 12b. N5-CHAIN physical end-to-end on REAL Oracle XE: bind published F03-F09 via RL_MR_FORMULA_USOS
            // to synthetic form version 9902 and execute VersionedCalculationRuntimeService against REAL XE.
            await VerifyLegacyReviewCatalogRuntimeAndEligibilityOnXeAsync(http, app.Services, verifyConn, govDeps);
            _output.WriteLine("ISSUE65_XE_N5_CHAIN_PHYSICAL=PASS");
            _output.WriteLine("ISSUE66_P14_R2_H07_LEGACY_REVIEW_AND_EXACT_PIN=PASS");

            // 13. Verify immutability triggers physically block UPDATE/DELETE on RL_MR_CALC_PUBLICACIONES and DEPS.
            OracleException pubMut = await Assert.ThrowsAsync<OracleException>(() =>
                ExecuteAsync(verifyConn, "UPDATE RL_MR_CALC_PUBLICACIONES SET RCP_MOTIVO='tamper' WHERE ROWNUM=1"));
            Assert.Equal(20657, pubMut.Number);
            OracleException depMut = await Assert.ThrowsAsync<OracleException>(() =>
                ExecuteAsync(verifyConn, "DELETE FROM RL_MR_CALC_PUBLICACION_DEPS WHERE ROWNUM=1"));
            Assert.Equal(20658, depMut.Number);
            _output.WriteLine("ISSUE65_XE_IMMUTABILITY_TRIGGERS=PASS");

            // 14. P30.A: Exact retry reconciliation (idempotent 200, ZERO writes/audits) + strict 409 on any difference.
            int pubBeforeRetry = await ScalarIntAsync(verifyConn, "SELECT COUNT(*) FROM RL_MR_CALC_PUBLICACIONES");
            int depBeforeRetry = await ScalarIntAsync(verifyConn, "SELECT COUNT(*) FROM RL_MR_CALC_PUBLICACION_DEPS");
            int audBeforeRetry = await ScalarIntAsync(verifyConn, "SELECT COUNT(*) FROM RL_AUDITORIA");

            var reorderedDeps = f09Deps.AsEnumerable().Reverse().Select(d => new DependenciaRecursoCalculoDto
            {
                Tipo = d.Tipo, Codigo = d.Codigo.ToLowerInvariant(), VersionId = d.VersionId, Version = d.Version,
                Hash = d.Hash.ToUpperInvariant(), RevisionCatalogoId = d.RevisionCatalogoId, RuntimeHash = d.RuntimeHash?.ToUpperInvariant()
            }).ToList();

            var retryOk = await SendJsonAsync(http, HttpMethod.Post, $"/api/matrices-riesgos/configuracion-calculo/recursos/FORMULA/{f09VersionId}/publicar",
                new PublicarRecursoCalculoDto { HashEsperado = f09Hash.ToUpperInvariant(), VersionRow = f09ApprovedRow, Motivo = "  " + f09Motivo + "  ", Dependencias = reorderedDeps },
                1004, SystemRoles.Administrador);
            Assert.Equal(HttpStatusCode.OK, retryOk.StatusCode);
            Assert.Equal(pubBeforeRetry, await ScalarIntAsync(verifyConn, "SELECT COUNT(*) FROM RL_MR_CALC_PUBLICACIONES"));
            Assert.Equal(depBeforeRetry, await ScalarIntAsync(verifyConn, "SELECT COUNT(*) FROM RL_MR_CALC_PUBLICACION_DEPS"));
            Assert.Equal(audBeforeRetry, await ScalarIntAsync(verifyConn, "SELECT COUNT(*) FROM RL_AUDITORIA"));

            // Different motivo -> 409
            Assert.Equal(HttpStatusCode.Conflict, (await SendJsonAsync(http, HttpMethod.Post, $"/api/matrices-riesgos/configuracion-calculo/recursos/FORMULA/{f09VersionId}/publicar",
                new PublicarRecursoCalculoDto { HashEsperado = f09Hash, VersionRow = f09ApprovedRow, Motivo = "Motivo distinto en reintento rechazado", Dependencias = f09Deps },
                1004, SystemRoles.Administrador)).StatusCode);
            // Different actor -> 409
            Assert.Equal(HttpStatusCode.Conflict, (await SendJsonAsync(http, HttpMethod.Post, $"/api/matrices-riesgos/configuracion-calculo/recursos/FORMULA/{f09VersionId}/publicar",
                new PublicarRecursoCalculoDto { HashEsperado = f09Hash, VersionRow = f09ApprovedRow, Motivo = f09Motivo, Dependencias = f09Deps },
                1002, SystemRoles.Administrador)).StatusCode);
            // Different versionRow -> 409
            Assert.Equal(HttpStatusCode.Conflict, (await SendJsonAsync(http, HttpMethod.Post, $"/api/matrices-riesgos/configuracion-calculo/recursos/FORMULA/{f09VersionId}/publicar",
                new PublicarRecursoCalculoDto { HashEsperado = f09Hash, VersionRow = f09ApprovedRow + 1, Motivo = f09Motivo, Dependencias = f09Deps },
                1004, SystemRoles.Administrador)).StatusCode);
            // Different dependencies -> 409
            Assert.Equal(HttpStatusCode.Conflict, (await SendJsonAsync(http, HttpMethod.Post, $"/api/matrices-riesgos/configuracion-calculo/recursos/FORMULA/{f09VersionId}/publicar",
                new PublicarRecursoCalculoDto { HashEsperado = f09Hash, VersionRow = f09ApprovedRow, Motivo = f09Motivo, Dependencias = f09Deps.Skip(1).ToList() },
                1004, SystemRoles.Administrador)).StatusCode);
            _output.WriteLine("ISSUE65_XE_RETRY_IDEMPOTENT=PASS");

            // 15. P30.B: Transitive composite pin preservation across historical catalog revision!
            var createCompResp = await SendJsonAsync(http, HttpMethod.Post, "/api/matrices-riesgos/configuracion-calculo/funciones",
                new CrearFuncionDto
                {
                    Codigo = "FN_I65_EFF_WRAP",
                    Nombre = "Envoltorio compuesto de efectividad",
                    Categoria = "CONTROL",
                    VersionInicial = new CrearFuncionVersionDto
                    {
                        Tipo = "COMPOSITE",
                        TipoResultado = "DECIMAL",
                        DefinicionDsl = "LOOKUP(\"CAT_EFECTIVIDAD_NIVEL\", ESCALA, \"NUMBER\")",
                        MinArity = 1,
                        MaxArity = 1,
                        Argumentos = [new FuncionArgumentoGuardarDto { Posicion = 1, Codigo = "ESCALA", Nombre = "Escala", Tipo = "TEXT", Requerido = true, Variadic = false }]
                    }
                }, 1001, SystemRoles.Administrador);
            Assert.Equal(HttpStatusCode.OK, createCompResp.StatusCode);
            long compFnId = await ReadDataAsync<long>(createCompResp);
            var compFnVer = Assert.Single(await ReadDataAsync<List<FuncionVersionDto>>(
                await SendAsync(http, HttpMethod.Get, $"/api/matrices-riesgos/configuracion-calculo/funciones/{compFnId}/versiones", 1001, SystemRoles.Administrador)));
            var sameFunctionDraft = new CrearFuncionVersionDto
            {
                Tipo = "COMPOSITE",
                TipoResultado = "DECIMAL",
                DefinicionDsl = "LOOKUP(\"CAT_EFECTIVIDAD_NIVEL\", ESCALA, \"NUMBER\")",
                MinArity = 1,
                MaxArity = 1,
                Argumentos = [new FuncionArgumentoGuardarDto { Posicion = 1, Codigo = "ESCALA", Nombre = "Escala", Tipo = "TEXT", Requerido = true, Variadic = false }]
            };
            int functionRowsBeforeRetry = await ScalarIntAsync(schemaConn, "SELECT COUNT(*) FROM RL_MR_FUNCION_VERSIONES WHERE FUV_ID=:id", ("id", compFnVer.Id));
            int functionAuditsBeforeRetry = await ScalarIntAsync(schemaConn, "SELECT COUNT(*) FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_FUNCION_VERSIONES' AND AUD_REGISTRO_ID=:id AND AUD_ACCION='INSERT'", ("id", compFnVer.Id.ToString(CultureInfo.InvariantCulture)));
            HttpResponseMessage sameFunctionRetry = await SendJsonAsync(http, HttpMethod.Post, $"/api/matrices-riesgos/configuracion-calculo/funciones/{compFnId}/versiones", sameFunctionDraft, 1001, SystemRoles.Administrador);
            Assert.Equal(HttpStatusCode.OK, sameFunctionRetry.StatusCode);
            Assert.Equal(compFnVer.Id, await ReadDataAsync<long>(sameFunctionRetry));
            Assert.Equal(functionRowsBeforeRetry, await ScalarIntAsync(schemaConn, "SELECT COUNT(*) FROM RL_MR_FUNCION_VERSIONES WHERE FUV_ID=:id", ("id", compFnVer.Id)));
            Assert.Equal(functionAuditsBeforeRetry, await ScalarIntAsync(schemaConn, "SELECT COUNT(*) FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_FUNCION_VERSIONES' AND AUD_REGISTRO_ID=:id AND AUD_ACCION='INSERT'", ("id", compFnVer.Id.ToString(CultureInfo.InvariantCulture))));
            HttpResponseMessage divergentFunctionRetry = await SendJsonAsync(http, HttpMethod.Post, $"/api/matrices-riesgos/configuracion-calculo/funciones/{compFnId}/versiones", new CrearFuncionVersionDto
            {
                Tipo = sameFunctionDraft.Tipo,
                TipoResultado = sameFunctionDraft.TipoResultado,
                DefinicionDsl = "LOOKUP(\"CAT_EFECTIVIDAD_NIVEL\", ESCALA, \"TEXT\")",
                MinArity = sameFunctionDraft.MinArity,
                MaxArity = sameFunctionDraft.MaxArity,
                Argumentos = sameFunctionDraft.Argumentos
            }, 1001, SystemRoles.Administrador);
            Assert.Equal(HttpStatusCode.Conflict, divergentFunctionRetry.StatusCode);
            Assert.Equal(functionRowsBeforeRetry, await ScalarIntAsync(schemaConn, "SELECT COUNT(*) FROM RL_MR_FUNCION_VERSIONES WHERE FUV_ID=:id", ("id", compFnVer.Id)));
            Assert.Equal(functionAuditsBeforeRetry, await ScalarIntAsync(schemaConn, "SELECT COUNT(*) FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_FUNCION_VERSIONES' AND AUD_REGISTRO_ID=:id AND AUD_ACCION='INSERT'", ("id", compFnVer.Id.ToString(CultureInfo.InvariantCulture))));
            Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Patch, $"/api/matrices-riesgos/configuracion-calculo/funcion-versiones/{compFnVer.Id}/estado",
                new CambiarEstadoConfiguracionDto { Estado = "IN_REVIEW", VersionRow = 1 }, 1002, SystemRoles.Administrador)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Patch, $"/api/matrices-riesgos/configuracion-calculo/funcion-versiones/{compFnVer.Id}/estado",
                new CambiarEstadoConfiguracionDto { Estado = "APPROVED", VersionRow = 2 }, 1003, SystemRoles.Administrador)).StatusCode);

            DependenciaRecursoCalculoDto lookupPin = depLookup["FUNCTION|LOOKUP"];
            DependenciaRecursoCalculoDto effNivelRev1Pin = depLookup["CATALOG|CAT_EFECTIVIDAD_NIVEL"];
            Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Post, $"/api/matrices-riesgos/configuracion-calculo/recursos/FUNCTION/{compFnVer.Id}/publicar",
                new PublicarRecursoCalculoDto
                {
                    HashEsperado = compFnVer.Hash, VersionRow = 3,
                    Motivo = "Publicación de función compuesta congelando CAT_EFECTIVIDAD_NIVEL rev 1",
                    Dependencias = [lookupPin, effNivelRev1Pin]
                }, 1004, SystemRoles.Administrador)).StatusCode);

            // Advance CAT_EFECTIVIDAD_NIVEL to rev 2 (rev 1 is now historical!).
            DependenciaRecursoCalculoDto effNivelRev2Pin = await AddCatalogRevision2Async(schemaConn, seededCatalogIds["CAT_EFECTIVIDAD_NIVEL"]);

            var createConsumerResp = await SendJsonAsync(http, HttpMethod.Post, "/api/matrices-riesgos/configuracion-calculo/formulas",
                new CrearFormulaDto
                {
                    Codigo = "F_I65_COMP_CONSUMER",
                    Nombre = "Consumidor compuesto con revisión congelada",
                    VersionInicial = new CrearFormulaVersionDto { Expresion = "FN_I65_EFF_WRAP(escala_preventivo)", TipoResultado = "DECIMAL" }
                }, 1001, SystemRoles.Administrador);
            Assert.Equal(HttpStatusCode.OK, createConsumerResp.StatusCode);
            long consumerId = await ReadDataAsync<long>(createConsumerResp);
            var consumerVer = Assert.Single(await ReadDataAsync<List<FormulaVersionDto>>(
                await SendAsync(http, HttpMethod.Get, $"/api/matrices-riesgos/configuracion-calculo/formulas/{consumerId}/versiones", 1001, SystemRoles.Administrador)));
            Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Patch, $"/api/matrices-riesgos/configuracion-calculo/formula-versiones/{consumerVer.Id}/estado",
                new CambiarEstadoConfiguracionDto { Estado = "IN_REVIEW", VersionRow = 1 }, 1002, SystemRoles.Administrador)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Patch, $"/api/matrices-riesgos/configuracion-calculo/formula-versiones/{consumerVer.Id}/estado",
                new CambiarEstadoConfiguracionDto { Estado = "APPROVED", VersionRow = 2 }, 1003, SystemRoles.Administrador)).StatusCode);

            var compFnPin = new DependenciaRecursoCalculoDto
            {
                Tipo = "FUNCTION", Codigo = "FN_I65_EFF_WRAP", VersionId = compFnVer.Id, Version = 1, Hash = compFnVer.Hash
            };
            // Substituting rev 2 instead of frozen rev 1 -> REJECTED (HTTP 400)!
            Assert.Equal(HttpStatusCode.BadRequest, (await SendJsonAsync(http, HttpMethod.Post, $"/api/matrices-riesgos/configuracion-calculo/recursos/FORMULA/{consumerVer.Id}/publicar",
                new PublicarRecursoCalculoDto
                {
                    HashEsperado = consumerVer.Hash, VersionRow = 3,
                    Motivo = "Intento con rev 2 en vez de rev 1 congelada",
                    Dependencias = [compFnPin, lookupPin, effNivelRev2Pin]
                }, 1004, SystemRoles.Administrador)).StatusCode);
            // Preserving transitively frozen rev 1 -> ACCEPTED (HTTP 200)!
            var consumerPubOk = await SendJsonAsync(http, HttpMethod.Post, $"/api/matrices-riesgos/configuracion-calculo/recursos/FORMULA/{consumerVer.Id}/publicar",
                new PublicarRecursoCalculoDto
                {
                    HashEsperado = consumerVer.Hash, VersionRow = 3,
                    Motivo = "Publicación conservando pin transitivo congelado rev 1",
                    Dependencias = [compFnPin, lookupPin, effNivelRev1Pin]
                }, 1004, SystemRoles.Administrador);
            Assert.True(consumerPubOk.StatusCode == HttpStatusCode.OK, $"Transitive frozen publish failed: {await consumerPubOk.Content.ReadAsStringAsync()}");
            Assert.Equal(effNivelRev1Pin.RevisionCatalogoId, await ScalarLongAsync(verifyConn,
                "SELECT d.RCD_REVISION_ID FROM RL_MR_CALC_PUBLICACION_DEPS d JOIN RL_MR_CALC_PUBLICACIONES p ON p.RCP_ID=d.RCD_PUBLICACION_ID WHERE p.RCP_CODIGO='F_I65_COMP_CONSUMER' AND d.RCD_TIPO='CATALOG' AND d.RCD_CODIGO='CAT_EFECTIVIDAD_NIVEL'"));
            _output.WriteLine("ISSUE65_XE_TRANSITIVE_HISTORICAL_PIN=PASS");

            // Keep the previously accredited catalog-manager fixture isolated. The
            // differential supersession chain runs only after that scenario completes.
            await VerifyCentralCatalogManagerAndVoluntaryReuseOnXeAsync(http, schemaConn, verifyConn, auditToggle, isolatedConnectionString, seededCatalogIds["CAT_DRAFT_CALC"]);
            _output.WriteLine("ISSUE65_XE_N5_CAT_GESTOR_AND_REUSE=PASS");

            // N5-R2 differential: a governed approval must create a durable source/successor
            // audit link before a frozen pin to the retired source can be accepted.
            long sourceCatalogId = seededCatalogIds["CAT_EFECTIVIDAD_NIVEL"];
            using var successorResp = await SendCatalogoAsync(http, HttpMethod.Post,
                $"/api/catalogos/matrices/{sourceCatalogId}/versiones", 1001, SystemRoles.Administrador, "10");
            Assert.Equal(HttpStatusCode.OK, successorResp.StatusCode);
            long successorCatalogId = JsonSerializer.Deserialize<long>(await successorResp.Content.ReadAsStringAsync(), WebJson);
            Assert.True(successorCatalogId > 0 && successorCatalogId != sourceCatalogId);
            using var reviewResp = await SendCatalogoJsonAsync(http, HttpMethod.Post,
                $"/api/catalogos/matrices/{successorCatalogId}/revision",
                new RL.API.Features.Catalogos.Contracts.CatalogoAprobacionDto("N5-R2 differential review"), 1001, SystemRoles.Administrador, "2,10");
            Assert.Equal(HttpStatusCode.OK, reviewResp.StatusCode);
            Assert.True(JsonSerializer.Deserialize<bool>(await reviewResp.Content.ReadAsStringAsync(), WebJson));
            using var approvalResp = await SendCatalogoJsonAsync(http, HttpMethod.Post,
                $"/api/catalogos/matrices/{successorCatalogId}/aprobar",
                new RL.API.Features.Catalogos.Contracts.CatalogoAprobacionDto("N5-R2 durable supersession"), 1003, SystemRoles.Administrador, "2,10");
            Assert.Equal(HttpStatusCode.OK, approvalResp.StatusCode);
            Assert.True(JsonSerializer.Deserialize<bool>(await approvalResp.Content.ReadAsStringAsync(), WebJson));
            Assert.Equal(successorCatalogId.ToString(CultureInfo.InvariantCulture), await ScalarTextAsync(verifyConn,
                "SELECT AUD_REGISTRO_ID FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_CATALOGOS' AND AUD_REGISTRO_ID=:id AND AUD_ACCION='UPDATE' AND DBMS_LOB.INSTR(AUD_DATOS_NVO,'CATALOG_APPROVED')>0",
                ("id", successorCatalogId)));
            Assert.Equal(1, await ScalarIntAsync(verifyConn,
                "SELECT COUNT(*) FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_CATALOGOS' AND AUD_REGISTRO_ID=:id AND AUD_ACCION='UPDATE' AND DBMS_LOB.INSTR(AUD_DATOS_NVO,'CATALOG_APPROVED')>0",
                ("id", successorCatalogId)));
            string supersessionAuditJson = await ReadAuditClobAsync(verifyConn, successorCatalogId);
            JsonObject supersessionAudit = (JsonNode.Parse(supersessionAuditJson) as JsonObject)
                ?? throw new InvalidOperationException("La auditoría de aprobación no es un objeto JSON.");
            Assert.Equal("CATALOG_APPROVED", supersessionAudit["evento"]?.GetValue<string>());
            JsonObject supersessionDetail = (supersessionAudit["detalle"] as JsonObject)
                ?? throw new InvalidOperationException("La auditoría de aprobación no contiene detalle estructurado.");
            Assert.Equal(sourceCatalogId, supersessionDetail["supersedesCatalogId"]?.GetValue<long>());
            Assert.Equal("CAT_EFECTIVIDAD_NIVEL", supersessionDetail["codigo"]?.GetValue<string>());
            Assert.Equal(3, supersessionDetail["version"]?.GetValue<int>());
            Assert.Equal(supersessionDetail["hash"]?.GetValue<string>(),
                await ScalarTextAsync(verifyConn, "SELECT CAT_HASH FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", successorCatalogId)));
            Assert.Equal("RETIRED", await ScalarTextAsync(verifyConn,
                "SELECT CAT_ESTADO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", sourceCatalogId)));

            // Malformed successor evidence must fail closed without producing a publication.
            long approvalAuditId = await ScalarLongAsync(verifyConn,
                "SELECT AUD_ID FROM (SELECT AUD_ID FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_CATALOGOS' AND AUD_REGISTRO_ID=:id AND AUD_ACCION='UPDATE' AND DBMS_LOB.INSTR(AUD_DATOS_NVO,'CATALOG_APPROVED')>0 ORDER BY AUD_ID DESC) WHERE ROWNUM=1",
                ("id", successorCatalogId));
            JsonObject malformedAudit = (JsonNode.Parse(supersessionAuditJson) as JsonObject)
                ?? throw new InvalidOperationException("La auditoría diferencial no es JSON estructurado.");
            (malformedAudit["detalle"] as JsonObject)?.Remove("hash");
            await UpdateAuditClobAsync(verifyConn, approvalAuditId, malformedAudit.ToJsonString());
            try
            {
                var malformedConsumerResp = await SendJsonAsync(http, HttpMethod.Post,
                    "/api/matrices-riesgos/configuracion-calculo/formulas",
                    new CrearFormulaDto
                    {
                        Codigo = "F_I65_MALFORMED_SUPERSESSION",
                        Nombre = "Consumidor de evidencia incompleta",
                        VersionInicial = new CrearFormulaVersionDto { Expresion = "FN_I65_EFF_WRAP(escala_preventivo)", TipoResultado = "DECIMAL" }
                    }, 1001, SystemRoles.Administrador);
                Assert.Equal(HttpStatusCode.OK, malformedConsumerResp.StatusCode);
                long malformedConsumerId = await ReadDataAsync<long>(malformedConsumerResp);
                var malformedConsumerVersion = Assert.Single(await ReadDataAsync<List<FormulaVersionDto>>(
                    await SendAsync(http, HttpMethod.Get, $"/api/matrices-riesgos/configuracion-calculo/formulas/{malformedConsumerId}/versiones", 1001, SystemRoles.Administrador)));
                Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Patch,
                    $"/api/matrices-riesgos/configuracion-calculo/formula-versiones/{malformedConsumerVersion.Id}/estado",
                    new CambiarEstadoConfiguracionDto { Estado = "IN_REVIEW", VersionRow = 1 }, 1002, SystemRoles.Administrador)).StatusCode);
                Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Patch,
                    $"/api/matrices-riesgos/configuracion-calculo/formula-versiones/{malformedConsumerVersion.Id}/estado",
                    new CambiarEstadoConfiguracionDto { Estado = "APPROVED", VersionRow = 2 }, 1003, SystemRoles.Administrador)).StatusCode);
                var malformedPublish = await SendJsonAsync(http, HttpMethod.Post,
                    $"/api/matrices-riesgos/configuracion-calculo/recursos/FORMULA/{malformedConsumerVersion.Id}/publicar",
                    new PublicarRecursoCalculoDto
                    {
                        HashEsperado = malformedConsumerVersion.Hash, VersionRow = 3,
                        Motivo = "Rechazo por evidencia de supersesión incompleta",
                        Dependencias = [compFnPin, lookupPin, effNivelRev1Pin]
                    }, 1004, SystemRoles.Administrador);
                Assert.False(malformedPublish.IsSuccessStatusCode);
                Assert.NotEmpty(await malformedPublish.Content.ReadAsStringAsync());
            }
            finally
            {
                await UpdateAuditClobAsync(verifyConn, approvalAuditId, supersessionAuditJson);
            }

            var supersededConsumerResp = await SendJsonAsync(http, HttpMethod.Post,
                "/api/matrices-riesgos/configuracion-calculo/formulas",
                new CrearFormulaDto
                {
                    Codigo = "F_I65_SUPERSEDED_PIN",
                    Nombre = "Consumidor de pin supersedido",
                    VersionInicial = new CrearFormulaVersionDto { Expresion = "FN_I65_EFF_WRAP(escala_preventivo)", TipoResultado = "DECIMAL" }
                }, 1001, SystemRoles.Administrador);
            Assert.Equal(HttpStatusCode.OK, supersededConsumerResp.StatusCode);
            long supersededConsumerId = await ReadDataAsync<long>(supersededConsumerResp);
            var supersededConsumerVersion = Assert.Single(await ReadDataAsync<List<FormulaVersionDto>>(
                await SendAsync(http, HttpMethod.Get, $"/api/matrices-riesgos/configuracion-calculo/formulas/{supersededConsumerId}/versiones", 1001, SystemRoles.Administrador)));
            int formulaRowsBeforeRetry = await ScalarIntAsync(schemaConn, "SELECT COUNT(*) FROM RL_MR_FORMULA_VERSIONES WHERE FOV_ID=:id", ("id", supersededConsumerVersion.Id));
            int formulaAuditsBeforeRetry = await ScalarIntAsync(schemaConn, "SELECT COUNT(*) FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_FORMULA_VERSIONES' AND AUD_REGISTRO_ID=:id AND AUD_ACCION='INSERT'", ("id", supersededConsumerVersion.Id.ToString(CultureInfo.InvariantCulture)));
            HttpResponseMessage sameFormulaRetry = await SendJsonAsync(http, HttpMethod.Post, $"/api/matrices-riesgos/configuracion-calculo/formulas/{supersededConsumerId}/versiones",
                new CrearFormulaVersionDto { Expresion = "FN_I65_EFF_WRAP(escala_preventivo)", TipoResultado = "DECIMAL" }, 1001, SystemRoles.Administrador);
            Assert.Equal(HttpStatusCode.OK, sameFormulaRetry.StatusCode);
            Assert.Equal(supersededConsumerVersion.Id, await ReadDataAsync<long>(sameFormulaRetry));
            Assert.Equal(formulaRowsBeforeRetry, await ScalarIntAsync(schemaConn, "SELECT COUNT(*) FROM RL_MR_FORMULA_VERSIONES WHERE FOV_ID=:id", ("id", supersededConsumerVersion.Id)));
            Assert.Equal(formulaAuditsBeforeRetry, await ScalarIntAsync(schemaConn, "SELECT COUNT(*) FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_FORMULA_VERSIONES' AND AUD_REGISTRO_ID=:id AND AUD_ACCION='INSERT'", ("id", supersededConsumerVersion.Id.ToString(CultureInfo.InvariantCulture))));
            Assert.Equal(HttpStatusCode.Conflict, (await SendJsonAsync(http, HttpMethod.Post, $"/api/matrices-riesgos/configuracion-calculo/formulas/{supersededConsumerId}/versiones",
                new CrearFormulaVersionDto { Expresion = "FN_I65_EFF_WRAP(escala_correctiva)", TipoResultado = "DECIMAL" }, 1001, SystemRoles.Administrador)).StatusCode);
            Assert.Equal(formulaRowsBeforeRetry, await ScalarIntAsync(schemaConn, "SELECT COUNT(*) FROM RL_MR_FORMULA_VERSIONES WHERE FOV_ID=:id", ("id", supersededConsumerVersion.Id)));
            Assert.Equal(formulaAuditsBeforeRetry, await ScalarIntAsync(schemaConn, "SELECT COUNT(*) FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_FORMULA_VERSIONES' AND AUD_REGISTRO_ID=:id AND AUD_ACCION='INSERT'", ("id", supersededConsumerVersion.Id.ToString(CultureInfo.InvariantCulture))));
            Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Patch,
                $"/api/matrices-riesgos/configuracion-calculo/formula-versiones/{supersededConsumerVersion.Id}/estado",
                new CambiarEstadoConfiguracionDto { Estado = "IN_REVIEW", VersionRow = 1 }, 1002, SystemRoles.Administrador)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Patch,
                $"/api/matrices-riesgos/configuracion-calculo/formula-versiones/{supersededConsumerVersion.Id}/estado",
                new CambiarEstadoConfiguracionDto { Estado = "APPROVED", VersionRow = 2 }, 1003, SystemRoles.Administrador)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Post,
                $"/api/matrices-riesgos/configuracion-calculo/recursos/FORMULA/{supersededConsumerVersion.Id}/publicar",
                new PublicarRecursoCalculoDto
                {
                    HashEsperado = supersededConsumerVersion.Hash,
                    VersionRow = 3,
                    Motivo = "Publicación con supersesión durable y pin histórico exacto",
                    Dependencias = [compFnPin, lookupPin, effNivelRev1Pin]
                }, 1004, SystemRoles.Administrador)).StatusCode);
            _output.WriteLine("ISSUE65_XE_SUPERSESSION_PROVENANCE=PASS");

            // 16. P30.D: Real rollback on shared-transaction audit failure -> zero ghost rows!
            var rbParamResp = await SendJsonAsync(http, HttpMethod.Post, "/api/matrices-riesgos/configuracion-calculo/parametros",
                new CrearParametroDto
                {
                    Codigo = "P_I65_AUDIT_ROLLBACK",
                    Nombre = "Parámetro prueba rollback auditoría",
                    VersionInicial = new CrearParametroVersionDto { Tipo = "DECIMAL", ValorDecimal = 0.50m }
                }, 1001, SystemRoles.Administrador);
            Assert.Equal(HttpStatusCode.OK, rbParamResp.StatusCode);
            long rbParamId = await ReadDataAsync<long>(rbParamResp);
            var rbParamVer = Assert.Single(await ReadDataAsync<List<ParametroVersionDto>>(
                await SendAsync(http, HttpMethod.Get, $"/api/matrices-riesgos/configuracion-calculo/parametros/{rbParamId}/versiones", 1001, SystemRoles.Administrador)));
            Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Patch, $"/api/matrices-riesgos/configuracion-calculo/parametro-versiones/{rbParamVer.Id}/estado",
                new CambiarEstadoConfiguracionDto { Estado = "IN_REVIEW", VersionRow = 1 }, 1002, SystemRoles.Administrador)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Patch, $"/api/matrices-riesgos/configuracion-calculo/parametro-versiones/{rbParamVer.Id}/estado",
                new CambiarEstadoConfiguracionDto { Estado = "APPROVED", VersionRow = 2 }, 1003, SystemRoles.Administrador)).StatusCode);

            int pubBeforeRb = await ScalarIntAsync(verifyConn, "SELECT COUNT(*) FROM RL_MR_CALC_PUBLICACIONES");
            int depBeforeRb = await ScalarIntAsync(verifyConn, "SELECT COUNT(*) FROM RL_MR_CALC_PUBLICACION_DEPS");
            auditToggle.FailNextSharedWrite = true;
            var rbResult = await SendJsonAsync(http, HttpMethod.Post, $"/api/matrices-riesgos/configuracion-calculo/recursos/PARAMETER/{rbParamVer.Id}/publicar",
                new PublicarRecursoCalculoDto { HashEsperado = rbParamVer.Hash, VersionRow = 3, Motivo = "Prueba de rollback real por fallo de auditoría", Dependencias = [] },
                1004, SystemRoles.Administrador);
            Assert.False(rbResult.IsSuccessStatusCode);
            Assert.Equal(pubBeforeRb, await ScalarIntAsync(verifyConn, "SELECT COUNT(*) FROM RL_MR_CALC_PUBLICACIONES"));
            Assert.Equal(depBeforeRb, await ScalarIntAsync(verifyConn, "SELECT COUNT(*) FROM RL_MR_CALC_PUBLICACION_DEPS"));
            Assert.Equal("APPROVED", await ScalarTextAsync(verifyConn, "SELECT PAV_ESTADO FROM RL_MR_PARAMETRO_VERSIONES WHERE PAV_ID=:id", ("id", rbParamVer.Id)));
            Assert.Equal(3, await ScalarIntAsync(verifyConn, "SELECT PAV_VERSION_ROW FROM RL_MR_PARAMETRO_VERSIONES WHERE PAV_ID=:id", ("id", rbParamVer.Id)));
            _output.WriteLine("ISSUE65_XE_AUDIT_ROLLBACK=PASS");

            // Final physical draft-discard certification: execute after all publication, dependency,
            // historical-pin, catalog-governance, and publication-rollback scenarios have settled.
            // All four resource families use UPDATE plus a durable DISCARD_DRAFT event.
            await VerifyDraftDeletionAndCatalogLifecycleAsync(http, verifyConn, auditToggle, _output);
            _output.WriteLine("ISSUE65_XE_A05=10/10");
            await VerifyDraftDiscardPhysicalAsync(http, verifyConn, auditToggle);
            _output.WriteLine("ISSUE65_XE_DRAFT_DISCARD=4/4");

            // Final certification marker is emitted only after every physical scenario, including discard.
            _output.WriteLine("ISSUE65_XE_CERTIFICATION=PASS");
        }
        catch (Exception ex)
        {
            if (ex is OracleException oex)
                _output.WriteLine($"ISSUE65_XE_ORACLE_EXCEPTION={FormatOracleException(oex)}");
            await LogResourceLimitDiagnosticAsync(adminConn);
            throw;
        }
        finally
        {
            if (app is not null)
            {
                await app.StopAsync();
                await app.DisposeAsync();
            }

            using (var pooledConn = new OracleConnection(BoundedPool(isolatedConnectionString)))
                OracleConnection.ClearPool(pooledConn);
            OracleConnection.ClearAllPools();
            await DropSchemaUserWithRetryAsync(adminConn, schemaUser);
        }
    }

    private static async Task CreatePrerequisiteObjectsAsync(OracleConnection conn)
    {
        await ExecuteAsync(conn, @"CREATE TABLE RL_ROLES (
            ROL_ID NUMBER(3) PRIMARY KEY,
            ROL_NOMBRE VARCHAR2(50) NOT NULL,
            ROL_ACTIVO NUMBER(1) DEFAULT 1 NOT NULL
        )");
        await ExecuteAsync(conn, "INSERT INTO RL_ROLES(ROL_ID, ROL_NOMBRE, ROL_ACTIVO) VALUES (1, 'ADMINISTRADOR', 1)");
        await ExecuteAsync(conn, "INSERT INTO RL_ROLES(ROL_ID, ROL_NOMBRE, ROL_ACTIVO) VALUES (3, 'ANALISTA', 1)");

        await ExecuteAsync(conn, @"CREATE TABLE RL_USUARIOS (
            USR_ID NUMBER(10) PRIMARY KEY,
            USR_EMAIL VARCHAR2(255) NOT NULL,
            USR_ROL_ID NUMBER(3) NOT NULL,
            USR_ACTIVO NUMBER(1) DEFAULT 1 NOT NULL,
            CONSTRAINT FK_RL_USR_ROL FOREIGN KEY (USR_ROL_ID) REFERENCES RL_ROLES(ROL_ID)
        )");
        await ExecuteAsync(conn, "INSERT INTO RL_USUARIOS(USR_ID, USR_EMAIL, USR_ROL_ID, USR_ACTIVO) VALUES (1001, 'creator@test.local', 1, 1)");
        await ExecuteAsync(conn, "INSERT INTO RL_USUARIOS(USR_ID, USR_EMAIL, USR_ROL_ID, USR_ACTIVO) VALUES (1002, 'reviewer@test.local', 1, 1)");
        await ExecuteAsync(conn, "INSERT INTO RL_USUARIOS(USR_ID, USR_EMAIL, USR_ROL_ID, USR_ACTIVO) VALUES (1003, 'approver@test.local', 1, 1)");
        await ExecuteAsync(conn, "INSERT INTO RL_USUARIOS(USR_ID, USR_EMAIL, USR_ROL_ID, USR_ACTIVO) VALUES (1004, 'publisher@test.local', 1, 1)");
        await ExecuteAsync(conn, "INSERT INTO RL_USUARIOS(USR_ID, USR_EMAIL, USR_ROL_ID, USR_ACTIVO) VALUES (1005, 'analyst@test.local', 3, 1)");

        await ExecuteAsync(conn, @"CREATE TABLE RL_MODULOS (
            MOD_ID NUMBER(5) PRIMARY KEY,
            MOD_NOMBRE VARCHAR2(100) NOT NULL,
            MOD_ACTIVO NUMBER(1) DEFAULT 1 NOT NULL
        )");
        await ExecuteAsync(conn, "INSERT INTO RL_MODULOS(MOD_ID, MOD_NOMBRE, MOD_ACTIVO) VALUES (10, 'Matrices de Riesgo', 1)");

        await ExecuteAsync(conn, @"CREATE TABLE RL_USUARIO_MODULOS (
            USM_USR_ID NUMBER(10) NOT NULL,
            USM_MOD_ID NUMBER(5) NOT NULL,
            CONSTRAINT PK_RL_USUARIO_MODULOS PRIMARY KEY (USM_USR_ID, USM_MOD_ID),
            CONSTRAINT FK_USM_USR_ID FOREIGN KEY (USM_USR_ID) REFERENCES RL_USUARIOS(USR_ID),
            CONSTRAINT FK_USM_MOD_ID FOREIGN KEY (USM_MOD_ID) REFERENCES RL_MODULOS(MOD_ID)
        )");
        foreach (int uid in new[] { 1001, 1002, 1003, 1004 })
            await ExecuteAsync(conn, "INSERT INTO RL_USUARIO_MODULOS(USM_USR_ID, USM_MOD_ID) VALUES (:u, 10)", ("u", uid));

        await ExecuteAsync(conn, @"CREATE TABLE RL_AUDITORIA (
            AUD_ID NUMBER(15) PRIMARY KEY,
            AUD_TABLA VARCHAR2(128) NOT NULL,
            AUD_REGISTRO_ID VARCHAR2(100) NOT NULL,
            AUD_ACCION VARCHAR2(10) NOT NULL,
            AUD_DATOS_ANT CLOB,
            AUD_DATOS_NVO CLOB,
            AUD_USR_ID NUMBER(10),
            AUD_USR_EMAIL VARCHAR2(255),
            AUD_IP VARCHAR2(64),
            AUD_FECHA DATE DEFAULT SYSDATE NOT NULL,
            AUD_MODULO VARCHAR2(80),
            CONSTRAINT CK_RL_AUD_ACCION CHECK (AUD_ACCION IN ('INSERT','UPDATE','DELETE','LOGIN','LOGOUT'))
        )");
        await ExecuteAsync(conn, "CREATE SEQUENCE SEQ_RL_AUDITORIA START WITH 1 INCREMENT BY 1 NOCYCLE CACHE 20");
        await ExecuteAsync(conn, @"CREATE TABLE RL_MR_FAMILIAS_FORMULARIO (
            FAM_ID NUMBER(15) PRIMARY KEY,
            FAM_CODIGO VARCHAR2(50 CHAR) NOT NULL,
            FAM_NOMBRE VARCHAR2(150 CHAR) NOT NULL,
            FAM_DESCRIPCION VARCHAR2(500 CHAR),
            FAM_ACTIVO NUMBER(1) DEFAULT 1 NOT NULL,
            FAM_ARCHIVADA NUMBER(1) DEFAULT 0 NOT NULL,
            FAM_FECHA_CREACION DATE DEFAULT SYSDATE NOT NULL,
            CONSTRAINT UQ_RL_MR_FAM_COD UNIQUE (FAM_CODIGO)
        )");
        await ExecutePlSqlScriptAsync(conn, "database/19_matrices_riesgos/transicion/29_ddl_familia_predeterminada_fp1.sql");
        await ExecuteAsync(conn, "CREATE SEQUENCE SEQ_RL_MR_FAMILIAS START WITH 100 INCREMENT BY 1 NOCYCLE CACHE 20");
        await ExecuteAsync(conn, @"CREATE TABLE RL_MR_VERSIONES_FORMULARIO (
            VER_ID NUMBER(15) PRIMARY KEY,
            VER_FAMILIA_ID NUMBER(15) DEFAULT 0 NOT NULL,
            VER_CODIGO VARCHAR2(80 CHAR) DEFAULT 'SYNTH' NOT NULL,
            VER_VERSION NUMBER(10) DEFAULT 1 NOT NULL,
            VER_JSON CLOB,
            VER_HASH VARCHAR2(64),
            VER_ESTADO VARCHAR2(20),
            VER_VIGENTE NUMBER(1) DEFAULT 0,
            VER_FECHA_INICIO DATE,
            VER_FECHA_FIN DATE,
            VER_FECHA_CREACION DATE DEFAULT SYSDATE NOT NULL,
            VER_USR_CREACION NUMBER(10) DEFAULT 1001 NOT NULL
        )");
        await ExecuteAsync(conn, "CREATE SEQUENCE SEQ_RL_MR_VERSIONES START WITH 10000 INCREMENT BY 1 NOCYCLE CACHE 20");

        // BasePersisted catalog schema (4 base cols + UQ_RL_MR_CAT_COD + elements + revisions + real constraints/sequences; 0 governance cols).
        await ExecuteAsync(conn, @"CREATE TABLE RL_MR_CATALOGOS (
            CAT_ID NUMBER(15) PRIMARY KEY,
            CAT_CODIGO VARCHAR2(80 CHAR) NOT NULL,
            CAT_NOMBRE VARCHAR2(150 CHAR) NOT NULL,
            CAT_ACTIVO NUMBER(1) DEFAULT 1 NOT NULL,
            CONSTRAINT UQ_RL_MR_CAT_COD UNIQUE (CAT_CODIGO)
        )");
        await ExecuteAsync(conn, @"CREATE TABLE RL_MR_ELEMENTOS_CATALOGO (
            ELE_ID NUMBER(15) PRIMARY KEY,
            ELE_CATALOGO_ID NUMBER(15) NOT NULL,
            ELE_CODIGO VARCHAR2(80 CHAR) NOT NULL,
            ELE_VALOR VARCHAR2(255 CHAR) NOT NULL,
            ELE_ORDEN NUMBER(5) DEFAULT 0 NOT NULL,
            ELE_ACTIVO NUMBER(1) DEFAULT 1 NOT NULL,
            CONSTRAINT FK_RL_MR_ELE_CAT FOREIGN KEY (ELE_CATALOGO_ID) REFERENCES RL_MR_CATALOGOS(CAT_ID),
            CONSTRAINT UQ_RL_MR_ELE_COD UNIQUE (ELE_CATALOGO_ID, ELE_CODIGO)
        )");
        await ExecuteAsync(conn, @"CREATE TABLE RL_MR_CATALOGOS_REVISIONES (
            CREV_ID NUMBER(15) PRIMARY KEY,
            CREV_CATALOGO_ID NUMBER(15) NOT NULL,
            CREV_VERSION NUMBER(10) NOT NULL,
            CREV_HASH VARCHAR2(64 CHAR) NOT NULL,
            CREV_SNAPSHOT_JSON CLOB NOT NULL,
            CREV_USR_ID NUMBER(10) NOT NULL,
            CONSTRAINT FK_CREV_CAT FOREIGN KEY (CREV_CATALOGO_ID) REFERENCES RL_MR_CATALOGOS(CAT_ID),
            CONSTRAINT UQ_RL_MR_CAT_REV_VER UNIQUE (CREV_CATALOGO_ID, CREV_VERSION)
        )");
        await ExecuteAsync(conn, "CREATE SEQUENCE SEQ_RL_MR_CATALOGOS START WITH 1 INCREMENT BY 1 NOCYCLE CACHE 20");
        await ExecuteAsync(conn, "CREATE SEQUENCE SEQ_RL_MR_ELEMENTOS START WITH 1 INCREMENT BY 1 NOCYCLE CACHE 20");
        await ExecuteAsync(conn, "CREATE SEQUENCE SEQ_RL_MR_CAT_REVISIONES START WITH 1 INCREMENT BY 1 NOCYCLE CACHE 20");
        await ExecuteAsync(conn, "COMMIT");
    }

    private static async Task VerifySeed25NomenclatureAndIdempotencyAsync(OracleConnection conn)
    {
        var expectedNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["F01_VALOR_RIESGO_INHERENTE"] = "Valor del riesgo inherente",
            ["F02_NIVEL_RIESGO_INHERENTE"] = "Nivel del riesgo inherente",
            ["F03_NIVEL_CONTROL_PREVENTIVO"] = "Nivel de efectividad del control preventivo",
            ["F04_PORCENTAJE_CONTROL_PREVENTIVO"] = "Porcentaje de efectividad del control preventivo",
            ["F05_NIVEL_CONTROL_DETECTIVO"] = "Nivel de efectividad del control detectivo",
            ["F06_PORCENTAJE_CONTROL_DETECTIVO"] = "Porcentaje de efectividad del control detectivo",
            ["F07_NIVEL_CONTROL_CORRECTIVO"] = "Nivel de efectividad del control correctivo",
            ["F08_PORCENTAJE_CONTROL_CORRECTIVO"] = "Porcentaje de efectividad del control correctivo",
            ["F09_EFECTIVIDAD_TOTAL_PONDERADA"] = "Efectividad total ponderada",
            ["F10_RIESGO_RESIDUAL_DESCRIPCION"] = "Descripción del riesgo residual",
            ["F11_FRECUENCIA_RESIDUAL"] = "Frecuencia residual",
            ["F12_IMPACTO_RESIDUAL"] = "Impacto residual",
            ["F13_VALOR_RIESGO_RESIDUAL"] = "Valor del riesgo residual",
            ["F14_NIVEL_RIESGO_RESIDUAL"] = "Nivel del riesgo residual",
            ["F15_FRECUENCIA_RESIDUAL_AUX"] = "Frecuencia residual auxiliar",
            ["F16_IMPACTO_RESIDUAL_AUX"] = "Impacto residual auxiliar",
            ["F17_SUMA_RESIDUAL_REDONDEADA_AUX"] = "Suma residual redondeada auxiliar",
            ["F18_F_BASE_AUX"] = "Frecuencia base auxiliar",
            ["F19_I_BASE_AUX"] = "Impacto base auxiliar",
            ["F20_TOPE_F_AUX"] = "Tope de frecuencia",
            ["F21_TOPE_I_AUX"] = "Tope de impacto",
            ["F22_CAPACIDAD_F_AUX"] = "Capacidad de frecuencia auxiliar",
            ["F23_CAPACIDAD_I_AUX"] = "Capacidad de impacto auxiliar",
            ["F24_RESTO_AUX"] = "Resto auxiliar",
            ["F25_PREFIERE_I_AUX"] = "Preferencia de impacto auxiliar",
            ["F26_INCREMENTO_I_AUX"] = "Incremento de impacto auxiliar",
            ["F27_INCREMENTO_F_AUX"] = "Incremento de frecuencia auxiliar",
            ["F28_VALOR_RIESGO_RESIDUAL_AUX"] = "Valor del riesgo residual auxiliar",
            ["F29_VERIFICACION_RIESGO_RESIDUAL"] = "Verificación del riesgo residual",
            ["F30_VRR_2"] = "Valor del riesgo residual alternativo",
            ["F31_VERIFICAR_VRR_2"] = "Verificación del valor del riesgo residual alternativo",
            ["F32_VERIFICAR_FRECUENCIA"] = "Verificación de la frecuencia residual",
            ["F33_VERIFICAR_IMPACTO"] = "Verificación del impacto residual",
            ["F34_DIFERENCIA_VRI_VRR"] = "Diferencia entre el VRI-VRR"
        };

        var actualNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        await using (var cmd = new OracleCommand("SELECT FOR_CODIGO, FOR_NOMBRE FROM RL_MR_FORMULAS ORDER BY FOR_CODIGO", conn))
        await using (var reader = await cmd.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
                actualNames[reader.GetString(0)] = reader.GetString(1);
        }

        Assert.Equal(34, actualNames.Count);
        foreach ((string code, string expectedName) in expectedNames)
        {
            Assert.True(actualNames.TryGetValue(code, out string? actualName), $"Missing seeded formula {code}.");
            Assert.Equal(expectedName, actualName);
        }

        // Re-running seed 25 on existing DRAFT masters MUST preserve customized admin names & version/hash/state.
        const string customName = "Nombre personalizado admin N5.1";
        string f34HashBefore = await ScalarTextAsync(conn,
            "SELECT v.FOV_HASH FROM RL_MR_FORMULA_VERSIONES v JOIN RL_MR_FORMULAS f ON f.FOR_ID = v.FOV_FORMULA_ID WHERE f.FOR_CODIGO = 'F34_DIFERENCIA_VRI_VRR' AND v.FOV_VERSION = 1");
        await ExecuteAsync(conn, "UPDATE RL_MR_FORMULAS SET FOR_NOMBRE = :n WHERE FOR_CODIGO = 'F34_DIFERENCIA_VRI_VRR'", ("n", customName));
        await ExecuteAsync(conn, "COMMIT");

        await ExecutePlSqlScriptAsync(conn, "database/19_matrices_riesgos/transicion/25_carga_formula_institucional_315.sql");

        Assert.Equal(customName, await ScalarTextAsync(conn, "SELECT FOR_NOMBRE FROM RL_MR_FORMULAS WHERE FOR_CODIGO = 'F34_DIFERENCIA_VRI_VRR'"));
        Assert.Equal(f34HashBefore, await ScalarTextAsync(conn,
            "SELECT v.FOV_HASH FROM RL_MR_FORMULA_VERSIONES v JOIN RL_MR_FORMULAS f ON f.FOR_ID = v.FOV_FORMULA_ID WHERE f.FOR_CODIGO = 'F34_DIFERENCIA_VRI_VRR' AND v.FOV_VERSION = 1"));
        Assert.Equal("DRAFT", await ScalarTextAsync(conn,
            "SELECT v.FOV_ESTADO FROM RL_MR_FORMULA_VERSIONES v JOIN RL_MR_FORMULAS f ON f.FOR_ID = v.FOV_FORMULA_ID WHERE f.FOR_CODIGO = 'F34_DIFERENCIA_VRI_VRR' AND v.FOV_VERSION = 1"));

        // Restore canonical N1 name for the remainder of the Level 5 integration suite.
        await ExecuteAsync(conn, "UPDATE RL_MR_FORMULAS SET FOR_NOMBRE = :n WHERE FOR_CODIGO = 'F34_DIFERENCIA_VRI_VRR'", ("n", "Diferencia entre el VRI-VRR"));
        await ExecuteAsync(conn, "COMMIT");
    }

    private static async Task VerifyAndMaterializeScript66OnBasePersistedAsync(OracleConnection conn)
    {
        const string script66 = "database/19_matrices_riesgos/transicion/66_materializar_catalogos_calculo_p28_basepersisted.sql";

        // 1. Unauthorized actor (1005 Analista, without ADMINISTRADOR role or module 10) MUST be rejected with zero writes.
        OracleException unauthEx = await Assert.ThrowsAsync<OracleException>(() =>
            ExecutePlSqlScriptAsync(conn, script66, new Dictionary<string, string> { ["&p_actor_usr_id"] = "1005" }));
        AssertOracleErrorCode(unauthEx, 20670, "Script 66 unauthorized actor rejection");
        Assert.Equal(0, await ScalarIntAsync(conn, "SELECT COUNT(*) FROM RL_MR_CATALOGOS"));
        Assert.Equal(0, await ScalarIntAsync(conn, "SELECT COUNT(*) FROM RL_AUDITORIA"));

        // 2. First execution by authorized actor (1004 ADMINISTRADOR + module 10) materializes 4 catalogs, 27 elements, 4 revisions, 4 audit rows.
        await ExecutePlSqlScriptAsync(conn, script66, new Dictionary<string, string> { ["&p_actor_usr_id"] = "1004" });
        Assert.Equal(4, await ScalarIntAsync(conn, "SELECT COUNT(*) FROM RL_MR_CATALOGOS WHERE CAT_ACTIVO = 1"));
        Assert.Equal(27, await ScalarIntAsync(conn, "SELECT COUNT(*) FROM RL_MR_ELEMENTOS_CATALOGO WHERE ELE_ACTIVO = 1"));
        Assert.Equal(4, await ScalarIntAsync(conn, "SELECT COUNT(*) FROM RL_MR_CATALOGOS_REVISIONES"));
        Assert.Equal(4, await ScalarIntAsync(conn, "SELECT COUNT(*) FROM RL_AUDITORIA WHERE AUD_TABLA = 'RL_MR_CATALOGOS' AND AUD_ACCION = 'INSERT' AND AUD_USR_ID = 1004"));

        // 3. Safe idempotent re-execution produces zero duplicate catalogs, elements, revisions, or audit rows.
        await ExecutePlSqlScriptAsync(conn, script66, new Dictionary<string, string> { ["&p_actor_usr_id"] = "1004" });
        Assert.Equal(4, await ScalarIntAsync(conn, "SELECT COUNT(*) FROM RL_MR_CATALOGOS WHERE CAT_ACTIVO = 1"));
        Assert.Equal(27, await ScalarIntAsync(conn, "SELECT COUNT(*) FROM RL_MR_ELEMENTOS_CATALOGO WHERE ELE_ACTIVO = 1"));
        Assert.Equal(4, await ScalarIntAsync(conn, "SELECT COUNT(*) FROM RL_MR_CATALOGOS_REVISIONES"));
        Assert.Equal(4, await ScalarIntAsync(conn, "SELECT COUNT(*) FROM RL_AUDITORIA WHERE AUD_TABLA = 'RL_MR_CATALOGOS' AND AUD_ACCION = 'INSERT' AND AUD_USR_ID = 1004"));

        // 4. Divergent physical name MUST be rejected without overwriting.
        await ExecuteAsync(conn, "UPDATE RL_MR_CATALOGOS SET CAT_NOMBRE = 'Nombre Divergente' WHERE CAT_CODIGO = 'CAT_NIVEL_RIESGO'");
        await ExecuteAsync(conn, "COMMIT");
        OracleException nameDivEx = await Assert.ThrowsAsync<OracleException>(() =>
            ExecutePlSqlScriptAsync(conn, script66, new Dictionary<string, string> { ["&p_actor_usr_id"] = "1004" }));
        AssertOracleErrorCode(nameDivEx, 20687, "Script 66 divergent physical name rejection");
        Assert.Equal("Nombre Divergente", await ScalarTextAsync(conn, "SELECT CAT_NOMBRE FROM RL_MR_CATALOGOS WHERE CAT_CODIGO = 'CAT_NIVEL_RIESGO'"));
        await ExecuteAsync(conn, "UPDATE RL_MR_CATALOGOS SET CAT_NOMBRE = 'Nivel de Riesgo Canonico (1-9)' WHERE CAT_CODIGO = 'CAT_NIVEL_RIESGO'");
        await ExecuteAsync(conn, "COMMIT");

        // 5. Divergent CLOB snapshot (even with intact hash) MUST be rejected via DBMS_LOB.COMPARE without overwriting.
        string originalSnapshot = await ScalarTextAsync(conn,
            "SELECT r.CREV_SNAPSHOT_JSON FROM RL_MR_CATALOGOS_REVISIONES r JOIN RL_MR_CATALOGOS c ON c.CAT_ID = r.CREV_CATALOGO_ID WHERE c.CAT_CODIGO = 'CAT_NIVEL_RIESGO'");
        await ExecuteAsync(conn,
            "UPDATE RL_MR_CATALOGOS_REVISIONES SET CREV_SNAPSHOT_JSON = TO_CLOB('{\"tampered\":true}') WHERE CREV_CATALOGO_ID = (SELECT CAT_ID FROM RL_MR_CATALOGOS WHERE CAT_CODIGO = 'CAT_NIVEL_RIESGO')");
        await ExecuteAsync(conn, "COMMIT");
        OracleException clobDivEx = await Assert.ThrowsAsync<OracleException>(() =>
            ExecutePlSqlScriptAsync(conn, script66, new Dictionary<string, string> { ["&p_actor_usr_id"] = "1004" }));
        AssertOracleErrorCode(clobDivEx, 20688, "Script 66 divergent CLOB snapshot rejection");
        await ExecuteAsync(conn,
            "UPDATE RL_MR_CATALOGOS_REVISIONES SET CREV_SNAPSHOT_JSON = :snap WHERE CREV_CATALOGO_ID = (SELECT CAT_ID FROM RL_MR_CATALOGOS WHERE CAT_CODIGO = 'CAT_NIVEL_RIESGO')",
            ("snap", originalSnapshot));
        await ExecuteAsync(conn, "COMMIT");
    }

    private static async Task VerifyBasePersistedCatalogRoleAndCaptureExclusionAsync(IServiceProvider services, OracleConnection schemaConn)
    {
        using IServiceScope scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OracleDbContext>();
        var audit = scope.ServiceProvider.GetRequiredService<IAuditoriaRepository>();
        var catalogRepo = new CatalogoRepository(db, audit);

        List<CatalogLibraryDto> library = await catalogRepo.ListarBibliotecaAprobadaAsync();
        foreach (string calcCode in new[] { "CAT_NIVEL_RIESGO", "CAT_EFECTIVIDAD_ESCALA", "CAT_EFECTIVIDAD_NIVEL", "CAT_EFECTIVIDAD_PORCENTAJE" })
        {
            CatalogLibraryDto calc = Assert.Single(library, c => c.Codigo.Equals(calcCode, StringComparison.OrdinalIgnoreCase));
            Assert.Equal("CALCULO", calc.RolSemantico);
            Assert.NotNull(calc.Snapshot);
            string persistedSnapshot = await ScalarTextAsync(schemaConn,
                "SELECT r.CREV_SNAPSHOT_JSON FROM RL_MR_CATALOGOS_REVISIONES r JOIN RL_MR_CATALOGOS c ON c.CAT_ID=r.CREV_CATALOGO_ID WHERE c.CAT_CODIGO=:code AND r.CREV_VERSION=:version",
                ("code", calc.Codigo), ("version", calc.Version));
            Assert.True(JsonNode.DeepEquals(JsonNode.Parse(persistedSnapshot), calc.Snapshot),
                $"La biblioteca aprobada debe exponer el snapshot exacto persistido de {calc.Codigo} v{calc.Version}.");
        }
        Assert.Equal("CAPTURA", Assert.Single(library, c => c.Codigo == "MR_AREA_RESPONSABLE").RolSemantico);
        Assert.Null(Assert.Single(library, c => c.Codigo == "CAT_DRAFT_CALC").RolSemantico);

        // Physical BasePersisted persistence/re-read via MatricesRiesgosRepository.RecuperarCatalogosAprobadosAsync
        // (exercises the real modified FusionarBibliotecaAprobadaAsync path against Oracle XE).
        const long draftVersionId = 9901;
        const string initialDraftJson = """{"secciones":[{"clave":"s1","titulo":"Sección 1","campos":[{"clave":"campo_captura","etiqueta":"Captura","tipo":"selector-catalogo","codigoCatalogo":"MR_AREA_RESPONSABLE"}]}],"catalogos":[]}""";
        string initialDraftHash = ComputeRawSha256(initialDraftJson);
        await ExecuteAsync(schemaConn,
            "INSERT INTO RL_MR_VERSIONES_FORMULARIO(VER_ID, VER_JSON, VER_HASH, VER_ESTADO, VER_VIGENTE) VALUES(:id, :json, :hash, 'DRAFT', 0)",
            ("id", draftVersionId), ("json", initialDraftJson), ("hash", initialDraftHash));
        await ExecuteAsync(schemaConn, "COMMIT");

        var auditRecorder = new RecordingAuditoriaRepository();
        var matricesRepo = new MatricesRiesgosRepository(db, auditRecorder);
        ResultadoRecuperacionCatalogosDto recovered = Assert.IsType<ResultadoRecuperacionCatalogosDto>(
            await matricesRepo.RecuperarCatalogosAprobadosAsync(draftVersionId, initialDraftHash, 1004));
        Assert.Equal(6, recovered.Agregados);
        Assert.Empty(recovered.Conflictos);
        Assert.Contains(auditRecorder.Actions, a => a.Action == "RECUPERAR_CATALOGOS_APROBADOS" && a.RecordId == "9901");

        // Re-read persisted VER_JSON + VER_HASH directly from Oracle XE and verify CALCULO role survived.
        string persistedJson = await ScalarTextAsync(schemaConn, "SELECT VER_JSON FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID = :id", ("id", draftVersionId));
        string persistedHash = await ScalarTextAsync(schemaConn, "SELECT VER_HASH FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID = :id", ("id", draftVersionId));
        Assert.Equal(recovered.Hash, persistedHash);
        Assert.Equal(ComputeRawSha256(persistedJson), persistedHash);
        JsonNode persistedNode = JsonNode.Parse(persistedJson)!;
        JsonArray persistedCatalogs = Assert.IsType<JsonArray>(persistedNode["catalogos"]);
        foreach (string calcCode in new[] { "CAT_NIVEL_RIESGO", "CAT_EFECTIVIDAD_ESCALA", "CAT_EFECTIVIDAD_NIVEL", "CAT_EFECTIVIDAD_PORCENTAJE" })
        {
            JsonObject calcObj = Assert.Single(persistedCatalogs.OfType<JsonObject>(), c => c["codigo"]?.GetValue<string>() == calcCode);
            Assert.Equal("CALCULO", CatalogoSnapshotBiblioteca.LeerRolSemantico(calcObj));
        }
        JsonObject captureObj = Assert.Single(persistedCatalogs.OfType<JsonObject>(), c => c["codigo"]?.GetValue<string>() == "MR_AREA_RESPONSABLE");
        Assert.Equal("CAPTURA", CatalogoSnapshotBiblioteca.LeerRolSemantico(captureObj));

        // Capture validation on physical persisted VER_JSON: valid capture passes, binding CALCULO fails closed.
        var validator = new FormularioValidador();
        FormularioDefinitionValidationResult accepted = await validator.ValidarDefinicionPublicableAsync(persistedJson);
        Assert.True(accepted.Valido, string.Join("; ", accepted.Errores.Select(e => $"{e.Campo}: {e.Mensaje}")));

        JsonNode invalidBindingNode = persistedNode.DeepClone();
        invalidBindingNode["secciones"]![0]!["campos"]![0]!["codigoCatalogo"] = "CAT_NIVEL_RIESGO";
        FormularioDefinitionValidationResult rejected = await validator.ValidarDefinicionPublicableAsync(invalidBindingNode.ToJsonString());
        Assert.False(rejected.Valido);
        Assert.Contains(rejected.Errores, e => e.Campo == "campo_captura" && e.Mensaje.Contains("rol semántico de cálculo", StringComparison.OrdinalIgnoreCase));

        // Idempotent recovery against physical XE produces 0 additions and 0 conflicts.
        ResultadoRecuperacionCatalogosDto idempotent = Assert.IsType<ResultadoRecuperacionCatalogosDto>(
            await matricesRepo.RecuperarCatalogosAprobadosAsync(draftVersionId, persistedHash, 1004));
        Assert.Equal(0, idempotent.Agregados);
        Assert.Empty(idempotent.Conflictos);
        Assert.Equal(persistedHash, idempotent.Hash);

        // Removing rolSemantico from persisted VER_JSON MUST be detected fail-closed by SnapshotMatches + FusionarBibliotecaAprobadaAsync.
        JsonNode lostRoleNode = persistedNode.DeepClone();
        JsonObject stripped = Assert.Single(Assert.IsType<JsonArray>(lostRoleNode["catalogos"]).OfType<JsonObject>(), c => c["codigo"]?.GetValue<string>() == "CAT_NIVEL_RIESGO");
        Assert.IsType<JsonObject>(stripped["metadatosOriginales"]).Remove("rolSemantico");
        string lostRoleJson = lostRoleNode.ToJsonString();
        string lostRoleHash = ComputeRawSha256(lostRoleJson);
        await ExecuteAsync(schemaConn,
            "UPDATE RL_MR_VERSIONES_FORMULARIO SET VER_JSON = :json, VER_HASH = :hash WHERE VER_ID = :id",
            ("json", lostRoleJson), ("hash", lostRoleHash), ("id", draftVersionId));
        await ExecuteAsync(schemaConn, "COMMIT");

        ResultadoRecuperacionCatalogosDto lostRoleDetected = Assert.IsType<ResultadoRecuperacionCatalogosDto>(
            await matricesRepo.RecuperarCatalogosAprobadosAsync(draftVersionId, lostRoleHash, 1004));
        Assert.Contains("CAT_NIVEL_RIESGO", lostRoleDetected.Conflictos);

        // Rebuilding a fresh draft from physical library restores CALCULO cleanly.
        CatalogMergeResult rebuilt = CatalogLibraryMerger.IncludeApproved(lostRoleNode.DeepClone(), library, replaceForNewDraft: true, refreshGovernedSnapshots: true);
        Assert.Empty(rebuilt.Conflicts);
        JsonObject rebuiltRisk = Assert.Single(Assert.IsType<JsonArray>(rebuilt.Definition["catalogos"]).OfType<JsonObject>(), c => c["codigo"]?.GetValue<string>() == "CAT_NIVEL_RIESGO");
        Assert.Equal("CALCULO", CatalogoSnapshotBiblioteca.LeerRolSemantico(rebuiltRisk));
    }

    private static async Task VerifyPhysicalFormBindingsAndRuntimeOnXeAsync(
        IServiceProvider services,
        OracleConnection verifyConn,
        IReadOnlyList<DependenciaRecursoCalculoDto> govDeps)
    {
        // Controlled synthetic published fixture (VER_ID=9902) on disposable XE schema:
        // persists complete VER_JSON (with central declarations + snapshots + runtimeCalculo pins),
        // VER_HASH and real RL_MR_FORMULA_USOS, then physically re-reads CLOB and runs the real runtime.
        const long publishedFormVersionId = 9902;

        var publishedFormulaIds = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        await using (var cmd = new OracleCommand(
            "SELECT f.FOR_CODIGO, v.FOV_ID FROM RL_MR_FORMULAS f JOIN RL_MR_FORMULA_VERSIONES v ON v.FOV_FORMULA_ID = f.FOR_ID WHERE v.FOV_VERSION = 1 AND v.FOV_ESTADO = 'PUBLISHED'",
            verifyConn))
        await using (var reader = await cmd.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
                publishedFormulaIds[reader.GetString(0)] = reader.GetInt64(1);
        }

        InstitutionalFormulaDefinition[] effectivenessSpecs = InstitutionalFormulaDataset.All
            .Where(f => f.Number is >= 3 and <= 9)
            .ToArray();
        Assert.Equal(7, effectivenessSpecs.Length);

        var campos = new List<object>
        {
            new { clave = "escala_preventivo", tipo = "selector-catalogo" },
            new { clave = "escala_detectivo", tipo = "selector-catalogo" },
            new { clave = "escala_correctivo", tipo = "selector-catalogo" }
        };
        foreach (InstitutionalFormulaDefinition spec in effectivenessSpecs)
        {
            long fovId = publishedFormulaIds[spec.Code];
            campos.Add(new
            {
                clave = spec.TargetField,
                tipo = "formula",
                formulaModo = "central",
                formulaCodigo = spec.Code,
                formulaVersionId = fovId,
                formulaVersion = 1
            });
        }

        string[] calcCatalogCodes = ["CAT_EFECTIVIDAD_ESCALA", "CAT_EFECTIVIDAD_NIVEL", "CAT_EFECTIVIDAD_PORCENTAJE"];
        var snapshotNodes = new List<JsonNode>();
        var catalogRuntimeHashes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string catCode in calcCatalogCodes)
        {
            string snapJson = await ScalarTextAsync(verifyConn,
                "SELECT r.CREV_SNAPSHOT_JSON FROM RL_MR_CATALOGOS_REVISIONES r JOIN RL_MR_CATALOGOS c ON c.CAT_ID = r.CREV_CATALOGO_ID WHERE c.CAT_CODIGO = :code AND r.CREV_VERSION = 1",
                ("code", catCode));
            snapshotNodes.Add(JsonNode.Parse(snapJson)!);
            DependenciaRecursoCalculoDto dep = Assert.Single(govDeps, d => d.Tipo == "CATALOG" && d.Codigo.Equals(catCode, StringComparison.OrdinalIgnoreCase));
            catalogRuntimeHashes[catCode] = dep.RuntimeHash!;
        }

        string expectedFormJson = JsonSerializer.Serialize(new
        {
            secciones = new[] { new { clave = "sec_efectividad", titulo = "Efectividad", campos } },
            catalogos = snapshotNodes,
            runtimeCalculo = new
            {
                funciones = NativeFunctionCatalog.FunctionCodes.ToDictionary(code => code, _ => 1),
                parametros = new Dictionary<string, int>
                {
                    ["PESO_PREVENTIVO"] = 1,
                    ["PESO_DETECTIVO"] = 1,
                    ["PESO_CORRECTIVO"] = 1
                },
                catalogos = catalogRuntimeHashes
            }
        });
        string expectedFormHash = ComputeRawSha256(expectedFormJson);

        await using (var insertVer = new OracleCommand(
            "INSERT INTO RL_MR_VERSIONES_FORMULARIO(VER_ID, VER_JSON, VER_HASH, VER_ESTADO, VER_VIGENTE) VALUES(:id, :json, :hash, 'PUBLISHED', 1)",
            verifyConn) { BindByName = true })
        {
            insertVer.Parameters.Add(new OracleParameter("id", publishedFormVersionId));
            insertVer.Parameters.Add(new OracleParameter("json", OracleDbType.Clob) { Value = expectedFormJson });
            insertVer.Parameters.Add(new OracleParameter("hash", expectedFormHash));
            await insertVer.ExecuteNonQueryAsync();
        }

        long fusId = 99000;
        foreach (InstitutionalFormulaDefinition spec in effectivenessSpecs)
        {
            long fovId = publishedFormulaIds[spec.Code];
            await ExecuteAsync(verifyConn,
                "INSERT INTO RL_MR_FORMULA_USOS(FUS_ID, FUS_VERSION_FORMULARIO_ID, FUS_CAMPO_CLAVE, FUS_FORMULA_VERSION_ID, FUS_USR_CREACION) VALUES(:fusId, :verId, :campo, :fovId, 1004)",
                ("fusId", ++fusId), ("verId", publishedFormVersionId), ("campo", spec.TargetField), ("fovId", fovId));
        }
        await ExecuteAsync(verifyConn, "COMMIT");

        // Physically re-read VER_JSON (CLOB) and VER_HASH from Oracle XE and verify exact byte/hash integrity.
        string persistedFormJson;
        string persistedFormHash;
        await using (var readVer = new OracleCommand(
            "SELECT VER_JSON, VER_HASH FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID = :id",
            verifyConn) { BindByName = true })
        {
            readVer.Parameters.Add(new OracleParameter("id", publishedFormVersionId));
            await using OracleDataReader reader = await readVer.ExecuteReaderAsync();
            Assert.True(await reader.ReadAsync());
            persistedFormJson = reader.GetString(0);
            persistedFormHash = reader.GetString(1);
        }

        Assert.Equal(expectedFormJson, persistedFormJson);
        Assert.Equal(expectedFormHash, persistedFormHash);
        Assert.Equal(expectedFormHash, ComputeRawSha256(persistedFormJson));

        using IServiceScope scope = services.CreateScope();
        var realCalcRepo = scope.ServiceProvider.GetRequiredService<ICalculoConfiguracionRepository>();
        var realFactory = scope.ServiceProvider.GetRequiredService<DbDrivenCalculationRuntimeFactory>();
        var runtimeService = new VersionedCalculationRuntimeService(realCalcRepo, realFactory);

        // Rebuild the form runtime from the durable publication pins, rather than trusting
        // the hand-authored JSON fixture above. This is exercised while one pinned catalog
        // is LEGACY_REVIEW by the H07 wrapper, so historical reuse and current eligibility
        // remain separate contracts.
        (string rebuiltDefinition, IReadOnlyList<FormulaDiagnostic> rebuildErrors) =
            await runtimeService.EnsureRuntimeCalculoForPublicationAsync(publishedFormVersionId, persistedFormJson);
        Assert.Empty(rebuildErrors);
        JsonObject rebuiltRuntime = Assert.IsType<JsonObject>(JsonNode.Parse(rebuiltDefinition)?["runtimeCalculo"]);
        JsonObject rebuiltCatalogPins = Assert.IsType<JsonObject>(rebuiltRuntime["catalogos"]);
        foreach ((string code, string expectedHash) in catalogRuntimeHashes)
            Assert.Equal(expectedHash, rebuiltCatalogPins[code]?.GetValue<string>(), ignoreCase: true);

        // Correlate the synthetic publication by its durable resource identity, never by
        // assuming the physical RCP_ID values supplied in institutional evidence.
        foreach (InstitutionalFormulaDefinition spec in effectivenessSpecs)
        {
            long fovId = publishedFormulaIds[spec.Code];
            Assert.Equal(1, await ScalarIntAsync(verifyConn,
                "SELECT COUNT(*) FROM RL_MR_CALC_PUBLICACIONES p WHERE p.RCP_RECURSO_TIPO='FORMULA' AND p.RCP_VERSION_ID=:versionId AND p.RCP_CODIGO=:code AND p.RCP_VERSION=1",
                ("versionId", fovId), ("code", spec.Code)));
            string? expectedCatalogCode = spec.Number is 3 or 5 or 7
                ? "CAT_EFECTIVIDAD_NIVEL"
                : spec.Number is 4 or 6 or 8
                    ? "CAT_EFECTIVIDAD_PORCENTAJE"
                    : null;
            if (expectedCatalogCode is not null)
            {
                Assert.True(await ScalarLongAsync(verifyConn,
                    "SELECT d.RCD_REVISION_ID FROM RL_MR_CALC_PUBLICACION_DEPS d JOIN RL_MR_CALC_PUBLICACIONES p ON p.RCP_ID=d.RCD_PUBLICACION_ID WHERE p.RCP_VERSION_ID=:versionId AND p.RCP_RECURSO_TIPO='FORMULA' AND d.RCD_TIPO='CATALOG' AND d.RCD_CODIGO=:code",
                    ("versionId", fovId), ("code", expectedCatalogCode)) > 0);
            }
        }

        IReadOnlyDictionary<string, bool> allPresent = new Dictionary<string, bool>
        {
            [InstitutionalCalculationContextKeys.PreventiveControl] = true,
            [InstitutionalCalculationContextKeys.DetectiveControl] = true,
            [InstitutionalCalculationContextKeys.CorrectiveControl] = true
        };

        // Positive: execute exclusively with physically re-read VER_JSON -> strict central/FUS parity (7/7) + 0.715!
        GovernedCalculationResult result = await runtimeService.CalculateAsync(
            publishedFormVersionId, persistedFormJson, """{"escala_preventivo":"4","escala_detectivo":"2","escala_correctivo":"3"}""", allPresent);
        Assert.True(result.IsGoverned);
        Assert.True(result.Evaluation!.Success, string.Join("; ", result.Evaluation.Errors.Select(e => e.Message)));
        Assert.Equal(0.715d, Convert.ToDouble(result.Evaluation.Values["efectividad_total_ponderada"], CultureInfo.InvariantCulture), 10);

        // Negative 1: derived in-memory copy omitting ONLY PESO_PREVENTIVO pin MUST fail closed.
        JsonNode missingParamCopy = JsonNode.Parse(persistedFormJson)!;
        Assert.True(missingParamCopy["runtimeCalculo"]!["parametros"]!.AsObject().Remove("PESO_PREVENTIVO"));
        InvalidOperationException missingPinError = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            runtimeService.CalculateAsync(publishedFormVersionId, missingParamCopy.ToJsonString(), """{"escala_preventivo":"4","escala_detectivo":"2","escala_correctivo":"3"}""", allPresent));
        Assert.Contains("PESO_PREVENTIVO", missingPinError.Message, StringComparison.OrdinalIgnoreCase);

        // Negative 2: derived in-memory copy with central declaration mismatch vs RL_MR_FORMULA_USOS MUST fail closed.
        JsonNode parityMismatchCopy = JsonNode.Parse(persistedFormJson)!;
        JsonObject f09Field = Assert.Single(
            parityMismatchCopy["secciones"]![0]!["campos"]!.AsArray().OfType<JsonObject>(),
            c => c["clave"]?.GetValue<string>() == "efectividad_total_ponderada");
        f09Field["formulaVersion"] = 2;
        InvalidOperationException parityError = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            runtimeService.CalculateAsync(publishedFormVersionId, parityMismatchCopy.ToJsonString(), """{"escala_preventivo":"4","escala_detectivo":"2","escala_correctivo":"3"}""", allPresent));
        Assert.Contains("no coincide exactamente con RL_MR_FORMULA_USOS", parityError.Message, StringComparison.Ordinal);

        // Verify persisted VER_JSON and VER_HASH in Oracle XE remained untouched.
        Assert.Equal(expectedFormHash, await ScalarTextAsync(verifyConn, "SELECT VER_HASH FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID = :id", ("id", publishedFormVersionId)));
    }

    private static async Task VerifyLegacyReviewCatalogRuntimeAndEligibilityOnXeAsync(
        HttpClient http,
        IServiceProvider services,
        OracleConnection connection,
        IReadOnlyList<DependenciaRecursoCalculoDto> publishedCatalogDependencies)
    {
        DependenciaRecursoCalculoDto legacyDependency = Assert.Single(publishedCatalogDependencies,
            dependency => dependency.Tipo == "CATALOG" && dependency.Codigo == "CAT_EFECTIVIDAD_NIVEL");
        Assert.True(legacyDependency.RevisionCatalogoId > 0);
        Assert.False(string.IsNullOrWhiteSpace(legacyDependency.RuntimeHash));

        await ExecuteAsync(connection, "UPDATE RL_MR_CATALOGOS SET CAT_ESTADO='LEGACY_REVIEW' WHERE CAT_ID=:id AND CAT_ESTADO='APPROVED'", ("id", legacyDependency.VersionId));
        await ExecuteAsync(connection, "COMMIT");
        try
        {
            using IServiceScope scope = services.CreateScope();
            OracleDbContext db = scope.ServiceProvider.GetRequiredService<OracleDbContext>();
            IAuditoriaRepository audit = scope.ServiceProvider.GetRequiredService<IAuditoriaRepository>();
            var catalogRepository = new CatalogoRepository(db, audit);
            CatalogLibraryDto catalog = Assert.Single(await catalogRepository.ListarBibliotecaAprobadaAsync(),
                item => item.Id == legacyDependency.VersionId);
            Assert.Equal("LEGACY_REVIEW", catalog.Estado);
            Assert.NotNull(catalog.Snapshot);

            ICalculoConfiguracionRepository calculationRepository = scope.ServiceProvider.GetRequiredService<ICalculoConfiguracionRepository>();
            CatalogRevisionSnapshot exactRevision = Assert.IsType<CatalogRevisionSnapshot>(
                await calculationRepository.ObtenerRevisionCatalogoPorIdAsync(legacyDependency.VersionId, legacyDependency.RevisionCatalogoId!.Value));
            Assert.Equal(legacyDependency.Codigo, exactRevision.Code);
            Assert.Equal(legacyDependency.Version, exactRevision.Version);
            Assert.Equal(legacyDependency.Hash, exactRevision.Hash, ignoreCase: true);
            Assert.Equal(legacyDependency.RuntimeHash, exactRevision.RuntimeHash, ignoreCase: true);
            Assert.DoesNotContain(await calculationRepository.ListarRevisionesCatalogoPersistidasAsync(),
                revision => revision.CatalogId == legacyDependency.VersionId);
            IReadOnlyList<RecursoCalculoUsoDto> uses = await calculationRepository.ListarRecursoUsagesAsync("CATALOG", legacyDependency.VersionId);
            int exactPinnedUseCount = await ScalarIntAsync(connection,
                "SELECT COUNT(*) FROM RL_MR_CALC_PUBLICACION_DEPS WHERE RCD_TIPO='CATALOG' AND RCD_VERSION_ID=:catalogId AND RCD_REVISION_ID=:revisionId",
                ("catalogId", legacyDependency.VersionId), ("revisionId", legacyDependency.RevisionCatalogoId!.Value));
            Assert.True(exactPinnedUseCount > 0);
            Assert.Equal(exactPinnedUseCount, uses.Count(use => use.PublicacionId.HasValue
                && use.RevisionCatalogoId == legacyDependency.RevisionCatalogoId));
            List<DependenciaRecursoCalculoDto> available;
            using (HttpResponseMessage availableResponse = await SendAsync(http, HttpMethod.Get,
                       "/api/matrices-riesgos/configuracion-calculo/recursos/dependencias-publicables", 1004, SystemRoles.Administrador))
            {
                Assert.Equal(HttpStatusCode.OK, availableResponse.StatusCode);
                available = await ReadDataAsync<List<DependenciaRecursoCalculoDto>>(availableResponse);
                Assert.DoesNotContain(available, dependency => dependency.Tipo == "CATALOG" && dependency.Codigo == legacyDependency.Codigo);
            }

            // A new dependency cannot be created from LEGACY_REVIEW, even though an
            // already-published formula can keep its immutable exact revision pin.
            var newFormula = await CreateFormulaDraftAsync(http, "F_I66_LEGACY_REVIEW_NEW_PIN",
                "LOOKUP(\"CAT_EFECTIVIDAD_NIVEL\", escala_preventivo, \"NUMBER\")");
            Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Patch,
                $"/api/matrices-riesgos/configuracion-calculo/formula-versiones/{newFormula.Id}/estado",
                new CambiarEstadoConfiguracionDto { Estado = "IN_REVIEW", VersionRow = newFormula.VersionRow }, 1002, SystemRoles.Administrador)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Patch,
                $"/api/matrices-riesgos/configuracion-calculo/formula-versiones/{newFormula.Id}/estado",
                new CambiarEstadoConfiguracionDto { Estado = "APPROVED", VersionRow = newFormula.VersionRow + 1 }, 1003, SystemRoles.Administrador)).StatusCode);
            DependenciaRecursoCalculoDto lookup = Assert.Single(available,
                dependency => dependency.Tipo == "FUNCTION" && dependency.Codigo == "LOOKUP");
            using HttpResponseMessage rejected = await SendJsonAsync(http, HttpMethod.Post,
                $"/api/matrices-riesgos/configuracion-calculo/recursos/FORMULA/{newFormula.Id}/publicar",
                new PublicarRecursoCalculoDto
                {
                    HashEsperado = newFormula.Hash,
                    VersionRow = newFormula.VersionRow + 2,
                    Motivo = "La referencia LEGACY_REVIEW no autoriza una dependencia nueva",
                    Dependencias = [lookup, legacyDependency]
                }, 1004, SystemRoles.Administrador);
            Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
            Assert.Contains("La revisión persistida del catálogo", await rejected.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
            Assert.Equal(0, await ScalarIntAsync(connection,
                "SELECT COUNT(*) FROM RL_MR_CALC_PUBLICACIONES WHERE RCP_RECURSO_TIPO='FORMULA' AND RCP_VERSION_ID=:versionId",
                ("versionId", newFormula.Id)));

            await VerifyPhysicalFormBindingsAndRuntimeOnXeAsync(services, connection, publishedCatalogDependencies);
        }
        finally
        {
            await ExecuteAsync(connection,
                "UPDATE RL_MR_CATALOGOS SET CAT_ESTADO='APPROVED' WHERE CAT_ID=:id AND CAT_ESTADO='LEGACY_REVIEW'",
                ("id", legacyDependency.VersionId));
            await ExecuteAsync(connection, "COMMIT");
        }
    }

    private static string ComputeRawSha256(string text) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();

    private static async Task VerifyDraftDeletionAndCatalogLifecycleAsync(HttpClient http, OracleConnection connection, AuditFailureToggle auditToggle, ITestOutputHelper output)
    {
        // A05-E01: a real multiversion formula keeps v1/v2 and deletes only the eligible v3.
        HttpResponseMessage formulaCreate = await SendJsonAsync(http, HttpMethod.Post, "/api/matrices-riesgos/configuracion-calculo/formulas",
            new CrearFormulaDto
            {
                Codigo = "F_I65_A05_MULTI",
                Nombre = "Fórmula A05 multiversión",
                VersionInicial = new CrearFormulaVersionDto { Expresion = "1+1", TipoResultado = "DECIMAL" }
            }, 1001, SystemRoles.Administrador);
        Assert.Equal(HttpStatusCode.OK, formulaCreate.StatusCode);
        long formulaId = await ReadDataAsync<long>(formulaCreate);
        FormulaVersionDto formulaV1 = Assert.Single(await ReadDataAsync<List<FormulaVersionDto>>(
            await SendAsync(http, HttpMethod.Get, $"/api/matrices-riesgos/configuracion-calculo/formulas/{formulaId}/versiones", 1001, SystemRoles.Administrador)));
        await PublishFormulaVersionAsync(http, formulaV1);
        long formulaV2Id = await ReadDataAsync<long>(await SendJsonAsync(http, HttpMethod.Post,
            $"/api/matrices-riesgos/configuracion-calculo/formulas/{formulaId}/versiones",
            new CrearFormulaVersionDto { Expresion = "2+2", TipoResultado = "DECIMAL" }, 1001, SystemRoles.Administrador));
        FormulaVersionDto formulaV2 = Assert.Single((await ReadDataAsync<List<FormulaVersionDto>>(
            await SendAsync(http, HttpMethod.Get, $"/api/matrices-riesgos/configuracion-calculo/formulas/{formulaId}/versiones", 1001, SystemRoles.Administrador)))
            .Where(v => v.Id == formulaV2Id));
        await PublishFormulaVersionAsync(http, formulaV2);
        string formulaV1Hash = await ScalarTextAsync(connection, "SELECT FOV_HASH FROM RL_MR_FORMULA_VERSIONES WHERE FOV_ID=:id", ("id", formulaV1.Id));
        string formulaV2Hash = await ScalarTextAsync(connection, "SELECT FOV_HASH FROM RL_MR_FORMULA_VERSIONES WHERE FOV_ID=:id", ("id", formulaV2.Id));
        int formulaPublicationCount = await ScalarIntAsync(connection,
            "SELECT COUNT(*) FROM RL_MR_CALC_PUBLICACIONES WHERE RCP_RECURSO_TIPO='FORMULA' AND RCP_CODIGO='F_I65_A05_MULTI'");
        long formulaV3Id = await ReadDataAsync<long>(await SendJsonAsync(http, HttpMethod.Post,
            $"/api/matrices-riesgos/configuracion-calculo/formulas/{formulaId}/versiones",
            new CrearFormulaVersionDto { Expresion = "3+3", TipoResultado = "DECIMAL" }, 1001, SystemRoles.Administrador));
        FormulaVersionDto formulaV3 = Assert.Single((await ReadDataAsync<List<FormulaVersionDto>>(
            await SendAsync(http, HttpMethod.Get, $"/api/matrices-riesgos/configuracion-calculo/formulas/{formulaId}/versiones", 1001, SystemRoles.Administrador)))
            .Where(v => v.Id == formulaV3Id));
        Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Post,
            $"/api/matrices-riesgos/configuracion-calculo/formula-versiones/{formulaV3.Id}/eliminar-borrador",
            new EliminarBorradorConfiguracionDto { VersionRow = formulaV3.VersionRow }, 1001, SystemRoles.Administrador)).StatusCode);
        Assert.Equal(0, await ScalarIntAsync(connection, "SELECT COUNT(*) FROM RL_MR_FORMULA_VERSIONES WHERE FOV_ID=:id", ("id", formulaV3.Id)));
        Assert.Equal(0, await ScalarIntAsync(connection, "SELECT COUNT(*) FROM RL_MR_FORMULA_VERSIONES WHERE FOV_ID=:id AND FOV_ESTADO='ARCHIVED'", ("id", formulaV3.Id)));
        Assert.Equal(formulaV1Hash, await ScalarTextAsync(connection, "SELECT FOV_HASH FROM RL_MR_FORMULA_VERSIONES WHERE FOV_ID=:id", ("id", formulaV1.Id)));
        Assert.Equal(formulaV2Hash, await ScalarTextAsync(connection, "SELECT FOV_HASH FROM RL_MR_FORMULA_VERSIONES WHERE FOV_ID=:id", ("id", formulaV2.Id)));
        Assert.Equal(formulaPublicationCount, await ScalarIntAsync(connection,
            "SELECT COUNT(*) FROM RL_MR_CALC_PUBLICACIONES WHERE RCP_RECURSO_TIPO='FORMULA' AND RCP_CODIGO='F_I65_A05_MULTI'"));
        Assert.Equal(1, await ScalarIntAsync(connection,
            "SELECT COUNT(*) FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_FORMULA_VERSIONES' AND AUD_REGISTRO_ID=:id AND AUD_ACCION='DELETE' AND DBMS_LOB.INSTR(AUD_DATOS_ANT,'DELETE_DRAFT')>0",
            ("id", formulaV3.Id.ToString(CultureInfo.InvariantCulture))));
        long formulaV3RecreatedId = await ReadDataAsync<long>(await SendJsonAsync(http, HttpMethod.Post,
            $"/api/matrices-riesgos/configuracion-calculo/formulas/{formulaId}/versiones",
            new CrearFormulaVersionDto { Expresion = "4+4", TipoResultado = "DECIMAL" }, 1001, SystemRoles.Administrador));
        Assert.NotEqual(formulaV3.Id, formulaV3RecreatedId);
        Assert.Equal(3, Assert.Single((await ReadDataAsync<List<FormulaVersionDto>>(await SendAsync(http, HttpMethod.Get,
            $"/api/matrices-riesgos/configuracion-calculo/formulas/{formulaId}/versiones", 1001, SystemRoles.Administrador)))
            .Where(v => v.Id == formulaV3RecreatedId)).Version);
        output.WriteLine("ISSUE65_XE_A05_E01=PASS");

        // A05-E02: an inactive master is still allowed to remove its own draft; RETIRED is terminal.
        HttpResponseMessage inactiveCreate = await SendJsonAsync(http, HttpMethod.Post, "/api/matrices-riesgos/configuracion-calculo/formulas",
            new CrearFormulaDto { Codigo = "F_I65_A05_INACTIVE", Nombre = "Fórmula A05 inactiva", VersionInicial = new CrearFormulaVersionDto { Expresion = "5+5", TipoResultado = "DECIMAL" } },
            1001, SystemRoles.Administrador);
        long inactiveId = await ReadDataAsync<long>(inactiveCreate);
        FormulaDto inactiveMaster = await ReadDataAsync<FormulaDto>(await SendAsync(http, HttpMethod.Get,
            $"/api/matrices-riesgos/configuracion-calculo/formulas/{inactiveId}", 1001, SystemRoles.Administrador));
        Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Patch, $"/api/matrices-riesgos/configuracion-calculo/formulas/{inactiveId}/estado",
            new CambiarEstadoConfiguracionDto { Estado = "INACTIVE", VersionRow = inactiveMaster.VersionRow }, 1001, SystemRoles.Administrador)).StatusCode);
        FormulaVersionDto inactiveVersion = Assert.Single(await ReadDataAsync<List<FormulaVersionDto>>(
            await SendAsync(http, HttpMethod.Get, $"/api/matrices-riesgos/configuracion-calculo/formulas/{inactiveId}/versiones", 1001, SystemRoles.Administrador)));
        Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Post,
            $"/api/matrices-riesgos/configuracion-calculo/formula-versiones/{inactiveVersion.Id}/eliminar-borrador",
            new EliminarBorradorConfiguracionDto { VersionRow = inactiveVersion.VersionRow }, 1001, SystemRoles.Administrador)).StatusCode);
        Assert.Equal("INACTIVE", await ScalarTextAsync(connection, "SELECT FOR_ESTADO FROM RL_MR_FORMULAS WHERE FOR_ID=:id", ("id", inactiveId)));

        FuncionVersionDto inactiveFunctionVersion = await CreateFunctionDraftAsync(http, "FN_I65_A05_INACTIVE");
        FuncionDto inactiveFunction = await ReadDataAsync<FuncionDto>(await SendAsync(http, HttpMethod.Get,
            $"/api/matrices-riesgos/configuracion-calculo/funciones/{inactiveFunctionVersion.FuncionId}", 1001, SystemRoles.Administrador));
        Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Patch, $"/api/matrices-riesgos/configuracion-calculo/funciones/{inactiveFunction.Id}/estado",
            new CambiarEstadoConfiguracionDto { Estado = "INACTIVE", VersionRow = inactiveFunction.VersionRow }, 1001, SystemRoles.Administrador)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Post,
            $"/api/matrices-riesgos/configuracion-calculo/funcion-versiones/{inactiveFunctionVersion.Id}/eliminar-borrador",
            new EliminarBorradorConfiguracionDto { VersionRow = inactiveFunctionVersion.VersionRow }, 1001, SystemRoles.Administrador)).StatusCode);
        Assert.Equal("INACTIVE", await ScalarTextAsync(connection, "SELECT FUN_ESTADO FROM RL_MR_FUNCIONES WHERE FUN_ID=:id", ("id", inactiveFunction.Id)));

        ParametroVersionDto inactiveParameterVersion = await CreateParameterDraftAsync(http, "P_I65_A05_INACTIVE", 0.8m);
        ParametroDto inactiveParameter = await ReadDataAsync<ParametroDto>(await SendAsync(http, HttpMethod.Get,
            $"/api/matrices-riesgos/configuracion-calculo/parametros/{inactiveParameterVersion.ParametroId}", 1001, SystemRoles.Administrador));
        Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Patch, $"/api/matrices-riesgos/configuracion-calculo/parametros/{inactiveParameter.Id}/estado",
            new CambiarEstadoConfiguracionDto { Estado = "INACTIVE", VersionRow = inactiveParameter.VersionRow }, 1001, SystemRoles.Administrador)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Post,
            $"/api/matrices-riesgos/configuracion-calculo/parametro-versiones/{inactiveParameterVersion.Id}/eliminar-borrador",
            new EliminarBorradorConfiguracionDto { VersionRow = inactiveParameterVersion.VersionRow }, 1001, SystemRoles.Administrador)).StatusCode);
        Assert.Equal("INACTIVE", await ScalarTextAsync(connection, "SELECT PAC_ESTADO FROM RL_MR_PARAMETROS_CALCULO WHERE PAC_ID=:id", ("id", inactiveParameter.Id)));

        HttpResponseMessage retiredCreate = await SendJsonAsync(http, HttpMethod.Post, "/api/matrices-riesgos/configuracion-calculo/formulas",
            new CrearFormulaDto { Codigo = "F_I65_A05_RETIRED", Nombre = "Fórmula A05 retirada", VersionInicial = new CrearFormulaVersionDto { Expresion = "821*821+19", TipoResultado = "DECIMAL" } },
            1001, SystemRoles.Administrador);
        long retiredId = await ReadDataAsync<long>(retiredCreate);
        FormulaDto retiredMaster = await ReadDataAsync<FormulaDto>(await SendAsync(http, HttpMethod.Get,
            $"/api/matrices-riesgos/configuracion-calculo/formulas/{retiredId}", 1001, SystemRoles.Administrador));
        Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Patch, $"/api/matrices-riesgos/configuracion-calculo/formulas/{retiredId}/estado",
            new CambiarEstadoConfiguracionDto { Estado = "RETIRED", VersionRow = retiredMaster.VersionRow }, 1001, SystemRoles.Administrador)).StatusCode);
        FormulaVersionDto retiredVersion = Assert.Single(await ReadDataAsync<List<FormulaVersionDto>>(
            await SendAsync(http, HttpMethod.Get, $"/api/matrices-riesgos/configuracion-calculo/formulas/{retiredId}/versiones", 1001, SystemRoles.Administrador)));
        Assert.Equal(HttpStatusCode.Conflict, (await SendJsonAsync(http, HttpMethod.Post,
            $"/api/matrices-riesgos/configuracion-calculo/formula-versiones/{retiredVersion.Id}/eliminar-borrador",
            new EliminarBorradorConfiguracionDto { VersionRow = retiredVersion.VersionRow }, 1001, SystemRoles.Administrador)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await SendJsonAsync(http, HttpMethod.Put,
            $"/api/matrices-riesgos/configuracion-calculo/formula-versiones/{retiredVersion.Id}",
            new ActualizarFormulaBorradorDto { Expresion = "99+99", TipoResultado = "DECIMAL", VersionRow = retiredVersion.VersionRow }, 1001, SystemRoles.Administrador)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await SendJsonAsync(http, HttpMethod.Patch,
            $"/api/matrices-riesgos/configuracion-calculo/formula-versiones/{retiredVersion.Id}/estado",
            new CambiarEstadoConfiguracionDto { Estado = "IN_REVIEW", VersionRow = retiredVersion.VersionRow }, 1001, SystemRoles.Administrador)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await SendJsonAsync(http, HttpMethod.Put,
            $"/api/matrices-riesgos/configuracion-calculo/formulas/{retiredId}/metadatos",
            new ActualizarFormulaMetadataDto { Nombre = "Alteración no permitida", VersionRow = retiredMaster.VersionRow }, 1001, SystemRoles.Administrador)).StatusCode);
        Assert.Equal(1, await ScalarIntAsync(connection, "SELECT COUNT(*) FROM RL_MR_FORMULA_VERSIONES WHERE FOV_ID=:id AND FOV_ESTADO='DRAFT'", ("id", retiredVersion.Id)));
        Assert.Equal("821*821+19", await ScalarTextAsync(connection, "SELECT FOV_EXPRESION FROM RL_MR_FORMULA_VERSIONES WHERE FOV_ID=:id", ("id", retiredVersion.Id)));
        Assert.Equal(1, await ScalarIntAsync(connection, "SELECT COUNT(*) FROM RL_MR_FORMULAS WHERE FOR_ID=:id AND FOR_NOMBRE='Fórmula A05 retirada' AND FOR_ESTADO='RETIRED'", ("id", retiredId)));
        output.WriteLine("P11_R10_XE_RETIRED_FORMULA_MUTATIONS=PASS");

        // A formula retired after the original page load must serialize with an in-flight draft write.
        HttpResponseMessage raceCreate = await SendJsonAsync(http, HttpMethod.Post, "/api/matrices-riesgos/configuracion-calculo/formulas",
            new CrearFormulaDto { Codigo = "F_P11_R10_RETIRE_RACE", Nombre = "Fórmula carrera retiro", VersionInicial = new CrearFormulaVersionDto { Expresion = "7+7", TipoResultado = "DECIMAL" } },
            1001, SystemRoles.Administrador);
        Assert.Equal(HttpStatusCode.OK, raceCreate.StatusCode);
        long raceFormulaId = await ReadDataAsync<long>(raceCreate);
        FormulaDto raceMaster = await ReadDataAsync<FormulaDto>(await SendAsync(http, HttpMethod.Get,
            $"/api/matrices-riesgos/configuracion-calculo/formulas/{raceFormulaId}", 1001, SystemRoles.Administrador));
        FormulaVersionDto raceVersion = Assert.Single(await ReadDataAsync<List<FormulaVersionDto>>(
            await SendAsync(http, HttpMethod.Get, $"/api/matrices-riesgos/configuracion-calculo/formulas/{raceFormulaId}/versiones", 1001, SystemRoles.Administrador)));
        HttpResponseMessage[] raceResults = await Task.WhenAll(
            SendJsonAsync(http, HttpMethod.Patch, $"/api/matrices-riesgos/configuracion-calculo/formulas/{raceFormulaId}/estado",
                new CambiarEstadoConfiguracionDto { Estado = "RETIRED", VersionRow = raceMaster.VersionRow }, 1001, SystemRoles.Administrador),
            SendJsonAsync(http, HttpMethod.Put, $"/api/matrices-riesgos/configuracion-calculo/formula-versiones/{raceVersion.Id}",
                new ActualizarFormulaBorradorDto { Expresion = "8+8", TipoResultado = "DECIMAL", VersionRow = raceVersion.VersionRow }, 1001, SystemRoles.Administrador));
        Assert.Equal(HttpStatusCode.OK, raceResults[0].StatusCode);
        Assert.Contains(raceResults[1].StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict });
        bool writeWon = raceResults[1].StatusCode == HttpStatusCode.OK;
        Assert.Equal("RETIRED", await ScalarTextAsync(connection, "SELECT FOR_ESTADO FROM RL_MR_FORMULAS WHERE FOR_ID=:id", ("id", raceFormulaId)));
        Assert.Equal(writeWon ? "8+8" : "7+7", await ScalarTextAsync(connection, "SELECT FOV_EXPRESION FROM RL_MR_FORMULA_VERSIONES WHERE FOV_ID=:id", ("id", raceVersion.Id)));
        Assert.Equal(raceVersion.VersionRow + (writeWon ? 1 : 0), await ScalarIntAsync(connection,
            "SELECT FOV_VERSION_ROW FROM RL_MR_FORMULA_VERSIONES WHERE FOV_ID=:id", ("id", raceVersion.Id)));
        Assert.Equal(writeWon ? 1 : 0, await ScalarIntAsync(connection,
            "SELECT COUNT(*) FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_FORMULA_VERSIONES' AND AUD_REGISTRO_ID=:id AND AUD_ACCION='UPDATE'",
            ("id", raceVersion.Id.ToString(CultureInfo.InvariantCulture))));
        foreach (HttpResponseMessage response in raceResults) response.Dispose();

        // The equivalent-expression manual-registration route cannot surface a retired master as reusable.
        using (HttpResponseMessage retiredManualReuse = await SendJsonAsync(http, HttpMethod.Post,
            "/api/matrices-riesgos/configuracion-calculo/formulas/manuales/borrador",
            new RegistrarFormulasManualesDto
            {
                DefinicionFormularioJson = """{"secciones":[{"clave":"S","campos":[{"clave":"RESULT","tipo":"formula"}]}]}""",
                Formulas = [new RegistrarFormulaManualDto { CampoClave = "RESULT", Expresion = "821*821+19", Nombre = "Reuso fórmula retirada", TipoResultado = "DECIMAL" }]
            }, 1001, SystemRoles.Administrador))
            Assert.Equal(HttpStatusCode.Conflict, retiredManualReuse.StatusCode);

        // A manual registration racing retirement either commits before retirement
        // and reuses the exact active identity, or conflicts after retirement.
        const string retireReuseRaceExpression = "859*859+29";
        HttpResponseMessage retireReuseRaceCreate = await SendJsonAsync(http, HttpMethod.Post,
            "/api/matrices-riesgos/configuracion-calculo/formulas",
            new CrearFormulaDto { Codigo = "F_P11_R10_REUSE_RACE", Nombre = "Fórmula carrera de reuso", VersionInicial = new CrearFormulaVersionDto { Expresion = retireReuseRaceExpression, TipoResultado = "DECIMAL" } },
            1001, SystemRoles.Administrador);
        Assert.Equal(HttpStatusCode.OK, retireReuseRaceCreate.StatusCode);
        long retireReuseRaceId = await ReadDataAsync<long>(retireReuseRaceCreate);
        FormulaDto retireReuseRaceMaster = await ReadDataAsync<FormulaDto>(await SendAsync(http, HttpMethod.Get,
            $"/api/matrices-riesgos/configuracion-calculo/formulas/{retireReuseRaceId}", 1001, SystemRoles.Administrador));
        Task<HttpResponseMessage> retireReuseRaceRetire = SendJsonAsync(http, HttpMethod.Patch,
            $"/api/matrices-riesgos/configuracion-calculo/formulas/{retireReuseRaceId}/estado",
            new CambiarEstadoConfiguracionDto { Estado = "RETIRED", VersionRow = retireReuseRaceMaster.VersionRow }, 1001, SystemRoles.Administrador);
        Task<HttpResponseMessage> retireReuseRaceRegister = SendJsonAsync(http, HttpMethod.Post,
            "/api/matrices-riesgos/configuracion-calculo/formulas/manuales/borrador",
            new RegistrarFormulasManualesDto
            {
                DefinicionFormularioJson = """{"secciones":[{"clave":"S","campos":[{"clave":"RESULT","tipo":"formula"}]}]}""",
                Formulas = [new RegistrarFormulaManualDto { CampoClave = "RESULT", Expresion = retireReuseRaceExpression, Nombre = "Reuso concurrente", TipoResultado = "DECIMAL" }]
            }, 1001, SystemRoles.Administrador);
        HttpResponseMessage[] retireReuseRaceResults = await Task.WhenAll(retireReuseRaceRetire, retireReuseRaceRegister);
        using (retireReuseRaceResults[0])
        using (retireReuseRaceResults[1])
        {
            Assert.Equal(HttpStatusCode.OK, retireReuseRaceResults[0].StatusCode);
            Assert.Contains(retireReuseRaceResults[1].StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict });
            if (retireReuseRaceResults[1].StatusCode == HttpStatusCode.OK)
            {
                FormulaManualRegistroDto reused = Assert.Single(await ReadDataAsync<List<FormulaManualRegistroDto>>(retireReuseRaceResults[1]));
                Assert.Equal(retireReuseRaceId, reused.FormulaId);
                Assert.True(reused.Reutilizada);
                Assert.False(reused.Creada);
            }
        }
        Assert.Equal("RETIRED", await ScalarTextAsync(connection,
            "SELECT FOR_ESTADO FROM RL_MR_FORMULAS WHERE FOR_ID=:id", ("id", retireReuseRaceId)));
        Assert.Equal(1, await ScalarIntAsync(connection,
            "SELECT COUNT(*) FROM RL_MR_FORMULA_VERSIONES WHERE DBMS_LOB.COMPARE(FOV_EXPRESION, TO_CLOB(:expression))=0", ("expression", retireReuseRaceExpression)));

        // When both equivalent identities exist, a retired candidate must not hide the active reusable master.
        HttpResponseMessage retiredEquivalentCreate = await SendJsonAsync(http, HttpMethod.Post, "/api/matrices-riesgos/configuracion-calculo/formulas",
            new CrearFormulaDto { Codigo = "F_P11_R10_RETIRED_EQUIV", Nombre = "Equivalente retirada", VersionInicial = new CrearFormulaVersionDto { Expresion = "823*823+23", TipoResultado = "DECIMAL" } },
            1001, SystemRoles.Administrador);
        long retiredEquivalentId = await ReadDataAsync<long>(retiredEquivalentCreate);
        FormulaDto retiredEquivalentMaster = await ReadDataAsync<FormulaDto>(await SendAsync(http, HttpMethod.Get,
            $"/api/matrices-riesgos/configuracion-calculo/formulas/{retiredEquivalentId}", 1001, SystemRoles.Administrador));
        Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Patch,
            $"/api/matrices-riesgos/configuracion-calculo/formulas/{retiredEquivalentId}/estado",
            new CambiarEstadoConfiguracionDto { Estado = "RETIRED", VersionRow = retiredEquivalentMaster.VersionRow }, 1001, SystemRoles.Administrador)).StatusCode);
        HttpResponseMessage activeEquivalentCreate = await SendJsonAsync(http, HttpMethod.Post, "/api/matrices-riesgos/configuracion-calculo/formulas",
            new CrearFormulaDto { Codigo = "F_P11_R10_ACTIVE_EQUIV", Nombre = "Equivalente activa", VersionInicial = new CrearFormulaVersionDto { Expresion = "823*823+23", TipoResultado = "DECIMAL" } },
            1001, SystemRoles.Administrador);
        long activeEquivalentId = await ReadDataAsync<long>(activeEquivalentCreate);
        using (HttpResponseMessage activeManualReuse = await SendJsonAsync(http, HttpMethod.Post,
            "/api/matrices-riesgos/configuracion-calculo/formulas/manuales/borrador",
            new RegistrarFormulasManualesDto
            {
                DefinicionFormularioJson = """{"secciones":[{"clave":"S","campos":[{"clave":"RESULT","tipo":"formula"}]}]}""",
                Formulas = [new RegistrarFormulaManualDto { CampoClave = "RESULT", Expresion = "823*823+23", Nombre = "Reuso fórmula activa", TipoResultado = "DECIMAL" }]
            }, 1001, SystemRoles.Administrador))
        {
            Assert.Equal(HttpStatusCode.OK, activeManualReuse.StatusCode);
            FormulaManualRegistroDto reused = Assert.Single(await ReadDataAsync<List<FormulaManualRegistroDto>>(activeManualReuse));
            Assert.Equal(activeEquivalentId, reused.FormulaId);
            Assert.True(reused.Reutilizada);
            Assert.False(reused.Creada);
        }

        // Function and parameter mutation routes apply the same terminal master rule.
        HttpResponseMessage retiredFunctionCreate = await SendJsonAsync(http, HttpMethod.Post, "/api/matrices-riesgos/configuracion-calculo/funciones",
            new CrearFuncionDto { Codigo = "FN_P11_R10_RETIRED", Nombre = "Función retirada", Categoria = "CONTROL", VersionInicial = functionV1ToCreateDto() },
            1001, SystemRoles.Administrador);
        Assert.Equal(HttpStatusCode.OK, retiredFunctionCreate.StatusCode);
        long retiredFunctionId = await ReadDataAsync<long>(retiredFunctionCreate);
        FuncionDto retiredFunction = await ReadDataAsync<FuncionDto>(await SendAsync(http, HttpMethod.Get,
            $"/api/matrices-riesgos/configuracion-calculo/funciones/{retiredFunctionId}", 1001, SystemRoles.Administrador));
        FuncionVersionDto retiredFunctionVersion = Assert.Single(await ReadDataAsync<List<FuncionVersionDto>>(
            await SendAsync(http, HttpMethod.Get, $"/api/matrices-riesgos/configuracion-calculo/funciones/{retiredFunctionId}/versiones", 1001, SystemRoles.Administrador)));
        List<FuncionArgumentoDto> retiredFunctionArguments = await ReadDataAsync<List<FuncionArgumentoDto>>(
            await SendAsync(http, HttpMethod.Get, $"/api/matrices-riesgos/configuracion-calculo/funcion-versiones/{retiredFunctionVersion.Id}/argumentos", 1001, SystemRoles.Administrador));
        Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Patch, $"/api/matrices-riesgos/configuracion-calculo/funciones/{retiredFunctionId}/estado",
            new CambiarEstadoConfiguracionDto { Estado = "RETIRED", VersionRow = retiredFunction.VersionRow }, 1001, SystemRoles.Administrador)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await SendJsonAsync(http, HttpMethod.Put, $"/api/matrices-riesgos/configuracion-calculo/funcion-versiones/{retiredFunctionVersion.Id}",
            new ActualizarFuncionBorradorDto { Tipo = retiredFunctionVersion.Tipo, TipoResultado = retiredFunctionVersion.TipoResultado, SignatureJson = retiredFunctionVersion.SignatureJson,
                DefinicionDsl = retiredFunctionVersion.DefinicionDsl, HandlerKey = retiredFunctionVersion.HandlerKey, MinArity = retiredFunctionVersion.MinArity,
                MaxArity = retiredFunctionVersion.MaxArity, VersionRow = retiredFunctionVersion.VersionRow,
                Argumentos = retiredFunctionArguments.Select(argumento => new FuncionArgumentoGuardarDto { Posicion = argumento.Posicion, Codigo = argumento.Codigo,
                    Nombre = argumento.Nombre, Tipo = argumento.Tipo, Requerido = argumento.Requerido, Variadic = argumento.Variadic,
                    ValorDefaultJson = argumento.ValorDefaultJson, Descripcion = argumento.Descripcion }).ToList() }, 1001, SystemRoles.Administrador)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await SendJsonAsync(http, HttpMethod.Put, $"/api/matrices-riesgos/configuracion-calculo/funciones/{retiredFunctionId}/metadatos",
            new ActualizarFuncionMetadataDto { Nombre = "Alteración no permitida", VersionRow = retiredFunction.VersionRow }, 1001, SystemRoles.Administrador)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendJsonAsync(http, HttpMethod.Post, $"/api/matrices-riesgos/configuracion-calculo/funciones/{retiredFunctionId}/versiones",
            functionV1ToCreateDto(), 1001, SystemRoles.Administrador)).StatusCode);
        Assert.Equal("DRAFT", await ScalarTextAsync(connection, "SELECT FUV_ESTADO FROM RL_MR_FUNCION_VERSIONES WHERE FUV_ID=:id", ("id", retiredFunctionVersion.Id)));

        HttpResponseMessage retiredParameterCreate = await SendJsonAsync(http, HttpMethod.Post, "/api/matrices-riesgos/configuracion-calculo/parametros",
            new CrearParametroDto { Codigo = "P_P11_R10_RETIRED", Nombre = "Parámetro retirado", VersionInicial = new CrearParametroVersionDto { Tipo = "DECIMAL", ValorDecimal = 0.75m } },
            1001, SystemRoles.Administrador);
        Assert.Equal(HttpStatusCode.OK, retiredParameterCreate.StatusCode);
        long retiredParameterId = await ReadDataAsync<long>(retiredParameterCreate);
        ParametroDto retiredParameter = await ReadDataAsync<ParametroDto>(await SendAsync(http, HttpMethod.Get,
            $"/api/matrices-riesgos/configuracion-calculo/parametros/{retiredParameterId}", 1001, SystemRoles.Administrador));
        ParametroVersionDto retiredParameterVersion = Assert.Single(await ReadDataAsync<List<ParametroVersionDto>>(
            await SendAsync(http, HttpMethod.Get, $"/api/matrices-riesgos/configuracion-calculo/parametros/{retiredParameterId}/versiones", 1001, SystemRoles.Administrador)));
        Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Patch, $"/api/matrices-riesgos/configuracion-calculo/parametros/{retiredParameterId}/estado",
            new CambiarEstadoConfiguracionDto { Estado = "RETIRED", VersionRow = retiredParameter.VersionRow }, 1001, SystemRoles.Administrador)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await SendJsonAsync(http, HttpMethod.Put, $"/api/matrices-riesgos/configuracion-calculo/parametro-versiones/{retiredParameterVersion.Id}",
            new ActualizarParametroBorradorDto { Tipo = "DECIMAL", ValorDecimal = 0.99m, VersionRow = retiredParameterVersion.VersionRow }, 1001, SystemRoles.Administrador)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await SendJsonAsync(http, HttpMethod.Put, $"/api/matrices-riesgos/configuracion-calculo/parametros/{retiredParameterId}/metadatos",
            new ActualizarParametroMetadataDto { Nombre = "Alteración no permitida", VersionRow = retiredParameter.VersionRow }, 1001, SystemRoles.Administrador)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendJsonAsync(http, HttpMethod.Post, $"/api/matrices-riesgos/configuracion-calculo/parametros/{retiredParameterId}/versiones",
            new CrearParametroVersionDto { Tipo = "DECIMAL", ValorDecimal = 1.10m }, 1001, SystemRoles.Administrador)).StatusCode);
        Assert.Equal("0.75", await ScalarTextAsync(connection, "SELECT TO_CHAR(PAV_VALOR_DECIMAL,'FM9999999990D00','NLS_NUMERIC_CHARACTERS=''.,''') FROM RL_MR_PARAMETRO_VERSIONES WHERE PAV_ID=:id", ("id", retiredParameterVersion.Id)));
        output.WriteLine("P11_R10_XE_FUNCTION_PARAMETER_RETIRED_GUARDS=PASS");

        // A05-E03: function arguments and parameter values of published v1/v2 survive v3 deletion.
        HttpResponseMessage functionCreate = await SendJsonAsync(http, HttpMethod.Post, "/api/matrices-riesgos/configuracion-calculo/funciones",
            new CrearFuncionDto
            {
                Codigo = "FN_I65_A05_MULTI", Nombre = "Función A05 multiversión", Categoria = "CONTROL",
                VersionInicial = new CrearFuncionVersionDto
                {
                    Tipo = "COMPOSITE", TipoResultado = "DECIMAL", DefinicionDsl = "LOOKUP(\"CAT_EFECTIVIDAD_NIVEL\", ESCALA, \"NUMBER\")", MinArity = 1, MaxArity = 1,
                    Argumentos = [new FuncionArgumentoGuardarDto { Posicion = 1, Codigo = "ESCALA", Nombre = "Escala", Tipo = "TEXT", Requerido = true }]
                }
            }, 1001, SystemRoles.Administrador);
        long functionId = await ReadDataAsync<long>(functionCreate);
        FuncionVersionDto functionV1 = Assert.Single(await ReadDataAsync<List<FuncionVersionDto>>(
            await SendAsync(http, HttpMethod.Get, $"/api/matrices-riesgos/configuracion-calculo/funciones/{functionId}/versiones", 1001, SystemRoles.Administrador)));
        await PublishFunctionVersionAsync(http, functionV1);
        long functionV2Id = await ReadDataAsync<long>(await SendJsonAsync(http, HttpMethod.Post,
            $"/api/matrices-riesgos/configuracion-calculo/funciones/{functionId}/versiones", functionV1ToCreateDto(), 1001, SystemRoles.Administrador));
        FuncionVersionDto functionV2 = Assert.Single((await ReadDataAsync<List<FuncionVersionDto>>(
            await SendAsync(http, HttpMethod.Get, $"/api/matrices-riesgos/configuracion-calculo/funciones/{functionId}/versiones", 1001, SystemRoles.Administrador)))
            .Where(v => v.Id == functionV2Id));
        await PublishFunctionVersionAsync(http, functionV2);
        string functionV1Hash = await ScalarTextAsync(connection, "SELECT FUV_HASH FROM RL_MR_FUNCION_VERSIONES WHERE FUV_ID=:id", ("id", functionV1.Id));
        string functionV2Hash = await ScalarTextAsync(connection, "SELECT FUV_HASH FROM RL_MR_FUNCION_VERSIONES WHERE FUV_ID=:id", ("id", functionV2.Id));
        long functionV3Id = await ReadDataAsync<long>(await SendJsonAsync(http, HttpMethod.Post,
            $"/api/matrices-riesgos/configuracion-calculo/funciones/{functionId}/versiones", functionV1ToCreateDto(), 1001, SystemRoles.Administrador));
        FuncionVersionDto functionV3 = Assert.Single((await ReadDataAsync<List<FuncionVersionDto>>(
            await SendAsync(http, HttpMethod.Get, $"/api/matrices-riesgos/configuracion-calculo/funciones/{functionId}/versiones", 1001, SystemRoles.Administrador)))
            .Where(v => v.Id == functionV3Id));
        int functionV3Arguments = await ScalarIntAsync(connection, "SELECT COUNT(*) FROM RL_MR_FUNCION_ARGUMENTOS WHERE FUA_FUNCION_VERSION_ID=:id", ("id", functionV3.Id));
        Assert.Equal(1, functionV3Arguments);
        Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Post,
            $"/api/matrices-riesgos/configuracion-calculo/funcion-versiones/{functionV3.Id}/eliminar-borrador",
            new EliminarBorradorConfiguracionDto { VersionRow = functionV3.VersionRow }, 1001, SystemRoles.Administrador)).StatusCode);
        Assert.Equal(0, await ScalarIntAsync(connection, "SELECT COUNT(*) FROM RL_MR_FUNCION_ARGUMENTOS WHERE FUA_FUNCION_VERSION_ID=:id", ("id", functionV3.Id)));
        Assert.Equal(functionV1Hash, await ScalarTextAsync(connection, "SELECT FUV_HASH FROM RL_MR_FUNCION_VERSIONES WHERE FUV_ID=:id", ("id", functionV1.Id)));
        Assert.Equal(functionV2Hash, await ScalarTextAsync(connection, "SELECT FUV_HASH FROM RL_MR_FUNCION_VERSIONES WHERE FUV_ID=:id", ("id", functionV2.Id)));
        long functionV3RecreatedId = await ReadDataAsync<long>(await SendJsonAsync(http, HttpMethod.Post,
            $"/api/matrices-riesgos/configuracion-calculo/funciones/{functionId}/versiones", functionV1ToCreateDto(), 1001, SystemRoles.Administrador));
        Assert.NotEqual(functionV3.Id, functionV3RecreatedId);
        Assert.Equal(3, Assert.Single((await ReadDataAsync<List<FuncionVersionDto>>(await SendAsync(http, HttpMethod.Get,
            $"/api/matrices-riesgos/configuracion-calculo/funciones/{functionId}/versiones", 1001, SystemRoles.Administrador)))
            .Where(v => v.Id == functionV3RecreatedId)).Version);

        HttpResponseMessage parameterCreate = await SendJsonAsync(http, HttpMethod.Post, "/api/matrices-riesgos/configuracion-calculo/parametros",
            new CrearParametroDto { Codigo = "P_I65_A05_MULTI", Nombre = "Parámetro A05 multiversión", VersionInicial = new CrearParametroVersionDto { Tipo = "DECIMAL", ValorDecimal = 0.5m } },
            1001, SystemRoles.Administrador);
        long parameterId = await ReadDataAsync<long>(parameterCreate);
        ParametroVersionDto parameterV1 = Assert.Single(await ReadDataAsync<List<ParametroVersionDto>>(
            await SendAsync(http, HttpMethod.Get, $"/api/matrices-riesgos/configuracion-calculo/parametros/{parameterId}/versiones", 1001, SystemRoles.Administrador)));
        await PublishParameterVersionAsync(http, parameterV1);
        long parameterV2Id = await ReadDataAsync<long>(await SendJsonAsync(http, HttpMethod.Post,
            $"/api/matrices-riesgos/configuracion-calculo/parametros/{parameterId}/versiones",
            new CrearParametroVersionDto { Tipo = "DECIMAL", ValorDecimal = 0.6m }, 1001, SystemRoles.Administrador));
        ParametroVersionDto parameterV2 = Assert.Single((await ReadDataAsync<List<ParametroVersionDto>>(
            await SendAsync(http, HttpMethod.Get, $"/api/matrices-riesgos/configuracion-calculo/parametros/{parameterId}/versiones", 1001, SystemRoles.Administrador)))
            .Where(v => v.Id == parameterV2Id));
        await PublishParameterVersionAsync(http, parameterV2);
        long parameterV3Id = await ReadDataAsync<long>(await SendJsonAsync(http, HttpMethod.Post,
            $"/api/matrices-riesgos/configuracion-calculo/parametros/{parameterId}/versiones",
            new CrearParametroVersionDto { Tipo = "DECIMAL", ValorDecimal = 0.7m }, 1001, SystemRoles.Administrador));
        ParametroVersionDto parameterV3 = Assert.Single((await ReadDataAsync<List<ParametroVersionDto>>(
            await SendAsync(http, HttpMethod.Get, $"/api/matrices-riesgos/configuracion-calculo/parametros/{parameterId}/versiones", 1001, SystemRoles.Administrador)))
            .Where(v => v.Id == parameterV3Id));
        Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Post,
            $"/api/matrices-riesgos/configuracion-calculo/parametro-versiones/{parameterV3.Id}/eliminar-borrador",
            new EliminarBorradorConfiguracionDto { VersionRow = parameterV3.VersionRow }, 1001, SystemRoles.Administrador)).StatusCode);
        Assert.Equal("0.50", await ScalarTextAsync(connection, "SELECT TO_CHAR(PAV_VALOR_DECIMAL,'FM9999999990D00','NLS_NUMERIC_CHARACTERS=''.,''') FROM RL_MR_PARAMETRO_VERSIONES WHERE PAV_ID=:id", ("id", parameterV1.Id)));
        Assert.Equal("0.60", await ScalarTextAsync(connection, "SELECT TO_CHAR(PAV_VALOR_DECIMAL,'FM9999999990D00','NLS_NUMERIC_CHARACTERS=''.,''') FROM RL_MR_PARAMETRO_VERSIONES WHERE PAV_ID=:id", ("id", parameterV2.Id)));
        Assert.Equal(0, await ScalarIntAsync(connection, "SELECT COUNT(*) FROM RL_MR_PARAMETRO_VERSIONES WHERE PAV_ID=:id", ("id", parameterV3.Id)));
        long parameterV3RecreatedId = await ReadDataAsync<long>(await SendJsonAsync(http, HttpMethod.Post,
            $"/api/matrices-riesgos/configuracion-calculo/parametros/{parameterId}/versiones",
            new CrearParametroVersionDto { Tipo = "DECIMAL", ValorDecimal = 0.8m }, 1001, SystemRoles.Administrador));
        Assert.NotEqual(parameterV3.Id, parameterV3RecreatedId);
        Assert.Equal(3, Assert.Single((await ReadDataAsync<List<ParametroVersionDto>>(await SendAsync(http, HttpMethod.Get,
            $"/api/matrices-riesgos/configuracion-calculo/parametros/{parameterId}/versiones", 1001, SystemRoles.Administrador)))
            .Where(v => v.Id == parameterV3RecreatedId)).Version);
        output.WriteLine("ISSUE65_XE_A05_E03=PASS");

        // A05-E04: all four resources release the visible number of a physically
        // deleted DRAFT, while retaining its immutable identity in the audit.
        FormulaVersionDto firstFormula = await CreateFormulaDraftAsync(http, "F_I65_A05_FIRST", "7+7");
        long firstFormulaId = firstFormula.FormulaId;
        Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Post,
            $"/api/matrices-riesgos/configuracion-calculo/formula-versiones/{firstFormula.Id}/eliminar-borrador",
            new EliminarBorradorConfiguracionDto { VersionRow = firstFormula.VersionRow }, 1001, SystemRoles.Administrador)).StatusCode);
        Assert.Equal(0, await ScalarIntAsync(connection, "SELECT COUNT(*) FROM RL_MR_FORMULA_VERSIONES WHERE FOV_ID=:id", ("id", firstFormula.Id)));
        using (HttpResponseMessage next = await SendJsonAsync(http, HttpMethod.Post,
            $"/api/matrices-riesgos/configuracion-calculo/formulas/{firstFormulaId}/versiones",
            new CrearFormulaVersionDto { Expresion = "7+7", TipoResultado = "DECIMAL" }, 1001, SystemRoles.Administrador))
            Assert.Equal(HttpStatusCode.OK, next.StatusCode);
        FormulaVersionDto firstFormulaNext = Assert.Single(await ReadDataAsync<List<FormulaVersionDto>>(
            await SendAsync(http, HttpMethod.Get, $"/api/matrices-riesgos/configuracion-calculo/formulas/{firstFormulaId}/versiones", 1001, SystemRoles.Administrador)));
        Assert.Equal(1, firstFormulaNext.Version);
        Assert.NotEqual(firstFormula.Id, firstFormulaNext.Id);
        FuncionVersionDto firstFunction = await CreateFunctionDraftAsync(http, "FN_I65_A05_FIRST");
        long firstFunctionId = firstFunction.FuncionId;
        Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Post,
            $"/api/matrices-riesgos/configuracion-calculo/funcion-versiones/{firstFunction.Id}/eliminar-borrador",
            new EliminarBorradorConfiguracionDto { VersionRow = firstFunction.VersionRow }, 1001, SystemRoles.Administrador)).StatusCode);
        Assert.Equal(0, await ScalarIntAsync(connection, "SELECT COUNT(*) FROM RL_MR_FUNCION_VERSIONES WHERE FUV_ID=:id", ("id", firstFunction.Id)));
        using (HttpResponseMessage next = await SendJsonAsync(http, HttpMethod.Post,
            $"/api/matrices-riesgos/configuracion-calculo/funciones/{firstFunctionId}/versiones",
            functionV1ToCreateDto(), 1001, SystemRoles.Administrador))
            Assert.Equal(HttpStatusCode.OK, next.StatusCode);
        FuncionVersionDto firstFunctionNext = Assert.Single(await ReadDataAsync<List<FuncionVersionDto>>(
            await SendAsync(http, HttpMethod.Get, $"/api/matrices-riesgos/configuracion-calculo/funciones/{firstFunctionId}/versiones", 1001, SystemRoles.Administrador)));
        Assert.Equal(1, firstFunctionNext.Version);
        Assert.NotEqual(firstFunction.Id, firstFunctionNext.Id);
        ParametroVersionDto firstParameter = await CreateParameterDraftAsync(http, "P_I65_A05_FIRST", 0.1m);
        long firstParameterId = firstParameter.ParametroId;
        Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Post,
            $"/api/matrices-riesgos/configuracion-calculo/parametro-versiones/{firstParameter.Id}/eliminar-borrador",
            new EliminarBorradorConfiguracionDto { VersionRow = firstParameter.VersionRow }, 1001, SystemRoles.Administrador)).StatusCode);
        Assert.Equal(0, await ScalarIntAsync(connection, "SELECT COUNT(*) FROM RL_MR_PARAMETRO_VERSIONES WHERE PAV_ID=:id", ("id", firstParameter.Id)));
        using (HttpResponseMessage next = await SendJsonAsync(http, HttpMethod.Post,
            $"/api/matrices-riesgos/configuracion-calculo/parametros/{firstParameterId}/versiones",
            new CrearParametroVersionDto { Tipo = "DECIMAL", ValorDecimal = 0.1m }, 1001, SystemRoles.Administrador))
            Assert.Equal(HttpStatusCode.OK, next.StatusCode);
        ParametroVersionDto firstParameterNext = Assert.Single(await ReadDataAsync<List<ParametroVersionDto>>(
            await SendAsync(http, HttpMethod.Get, $"/api/matrices-riesgos/configuracion-calculo/parametros/{firstParameterId}/versiones", 1001, SystemRoles.Administrador)));
        Assert.Equal(1, firstParameterNext.Version);
        Assert.NotEqual(firstParameter.Id, firstParameterNext.Id);

        // An initial catalog DRAFT deleted physically releases v1, retaining audit.
        long firstCatalog = JsonSerializer.Deserialize<long>(await (await SendCatalogoJsonAsync(http, HttpMethod.Post,
            "/api/catalogos/matrices", new RL.API.Features.Catalogos.Contracts.CrearCatalogoMatricesDto("CAT_I65_A05_FIRST", "Catálogo inicial A05", "CAPTURA"),
            1001, SystemRoles.Administrador)).Content.ReadAsStringAsync(), WebJson);
        CatalogLibraryDto firstCatalogDraft = Assert.Single((await ReadCatalogInventoryAsync(http, true, 1001)).Where(item => item.Id == firstCatalog));
        Assert.Equal(1, firstCatalogDraft.Version);
        Assert.Equal(HttpStatusCode.OK, (await SendCatalogoJsonAsync(http, HttpMethod.Post, $"/api/catalogos/matrices/{firstCatalog}/eliminar-borrador",
            new RL.API.Features.Catalogos.Contracts.CatalogoAprobacionDto("Eliminar inicial", null, firstCatalogDraft.Version, firstCatalogDraft.RevisionToken),
            1001, SystemRoles.Administrador)).StatusCode);
        long firstCatalogNextId = JsonSerializer.Deserialize<long>(await (await SendCatalogoJsonAsync(http, HttpMethod.Post,
            "/api/catalogos/matrices", new RL.API.Features.Catalogos.Contracts.CrearCatalogoMatricesDto("CAT_I65_A05_FIRST", "Catálogo inicial A05", "CAPTURA"),
            1001, SystemRoles.Administrador)).Content.ReadAsStringAsync(), WebJson);
        Assert.NotEqual(firstCatalog, firstCatalogNextId);
        Assert.Equal(1, await ScalarIntAsync(connection, "SELECT CAT_VERSION FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", firstCatalogNextId)));
        Assert.Equal(1, await ScalarIntAsync(connection, "SELECT COUNT(*) FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_CATALOGOS' AND AUD_REGISTRO_ID=:id AND AUD_ACCION='DELETE'", ("id", firstCatalog.ToString(CultureInfo.InvariantCulture))));
        output.WriteLine("ISSUE65_XE_A05_E04=PASS");

        // A05-E05/E06: catalog v2 and its own elements are physically removed; v1 is reversible and terminal retirement stays distinct.
        HttpResponseMessage catalogCreate = await SendCatalogoJsonAsync(http, HttpMethod.Post, "/api/catalogos/matrices",
            new RL.API.Features.Catalogos.Contracts.CrearCatalogoMatricesDto("CAT_I65_A05_MULTI", "Catálogo A05 multiversión", "CALCULO"),
            1001, SystemRoles.Administrador);
        Assert.Equal(HttpStatusCode.OK, catalogCreate.StatusCode);
        long catalogV1Id = JsonSerializer.Deserialize<long>(await catalogCreate.Content.ReadAsStringAsync(), WebJson);
        long catalogElement1 = JsonSerializer.Deserialize<long>(await (await SendCatalogoJsonAsync(http, HttpMethod.Post,
            $"/api/catalogos/matrices/{catalogV1Id}/elementos", new RL.API.Features.Catalogos.Contracts.CrearElementoCatalogoMatricesDto("E1", "Uno", 1), 1001, SystemRoles.Administrador)).Content.ReadAsStringAsync(), WebJson);
        long catalogElement2 = JsonSerializer.Deserialize<long>(await (await SendCatalogoJsonAsync(http, HttpMethod.Post,
            $"/api/catalogos/matrices/{catalogV1Id}/elementos", new RL.API.Features.Catalogos.Contracts.CrearElementoCatalogoMatricesDto("E2", "Dos", 2), 1001, SystemRoles.Administrador)).Content.ReadAsStringAsync(), WebJson);
        Assert.True(catalogElement1 > 0 && catalogElement2 > 0);
        Assert.Equal(HttpStatusCode.OK, (await SendCatalogoJsonAsync(http, HttpMethod.Post, $"/api/catalogos/matrices/{catalogV1Id}/revision", new RL.API.Features.Catalogos.Contracts.CatalogoAprobacionDto("Revisión A05 v1"), 1001, SystemRoles.Administrador)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendCatalogoJsonAsync(http, HttpMethod.Post, $"/api/catalogos/matrices/{catalogV1Id}/aprobar", new RL.API.Features.Catalogos.Contracts.CatalogoAprobacionDto("Aprobación A05 v1"), 1003, SystemRoles.Administrador)).StatusCode);
        int catalogRevisionCount = await ScalarIntAsync(connection, "SELECT COUNT(*) FROM RL_MR_CATALOGOS_REVISIONES WHERE CREV_CATALOGO_ID=:id", ("id", catalogV1Id));
        long catalogV2Id = JsonSerializer.Deserialize<long>(await (await SendCatalogoAsync(http, HttpMethod.Post, $"/api/catalogos/matrices/{catalogV1Id}/versiones", 1001, SystemRoles.Administrador)).Content.ReadAsStringAsync(), WebJson);
        CatalogLibraryDto catalogV2 = Assert.Single((await ReadCatalogInventoryAsync(http, true, 1001)).Where(item => item.Id == catalogV2Id));
        Assert.Equal(2, catalogV2.Version);
        Assert.Equal("DRAFT", catalogV2.Estado);
        Assert.False(catalogV2.Activo);
        string? confirmedBeforeEdit = catalogV2.RevisionToken;
        Assert.False(string.IsNullOrWhiteSpace(confirmedBeforeEdit));
        Assert.Equal(2, await ScalarIntAsync(connection, @"SELECT COUNT(*) FROM RL_MR_ELEMENTOS_CATALOGO c
            JOIN RL_MR_ELEMENTOS_CATALOGO p ON c.ELE_CODIGO=p.ELE_CODIGO AND c.ELE_VALOR=p.ELE_VALOR
            AND c.ELE_ORDEN=p.ELE_ORDEN AND c.ELE_ACTIVO=p.ELE_ACTIVO AND c.ELE_ID<>p.ELE_ID
            WHERE c.ELE_CATALOGO_ID=:draftId AND p.ELE_CATALOGO_ID=:publishedId", ("draftId", catalogV2Id), ("publishedId", catalogV1Id)));
        string originalCatalogHash = await ScalarTextAsync(connection, "SELECT CAT_HASH FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", catalogV1Id));
        // Return to DRAFT without replacing the candidate; deny stale tokens and roll back audit failure.
        Assert.Equal(HttpStatusCode.OK, (await SendCatalogoJsonAsync(http, HttpMethod.Post, $"/api/catalogos/matrices/{catalogV2Id}/revision",
            new RL.API.Features.Catalogos.Contracts.CatalogoAprobacionDto("Revisión antes de correcciones"), 1001, SystemRoles.Administrador)).StatusCode);
        CatalogLibraryDto reviewV2 = Assert.Single((await ReadCatalogInventoryAsync(http, true, 1001)).Where(item => item.Id == catalogV2Id));
        Assert.Equal("IN_REVIEW", reviewV2.Estado);
        Assert.NotEqual(catalogV2.RevisionToken, reviewV2.RevisionToken);
        string returnPath = $"/api/catalogos/matrices/{catalogV2Id}/devolver-borrador";
        var returnDto = new RL.API.Features.Catalogos.Contracts.CatalogoAprobacionDto("Corregir catálogo antes de aprobar", null, reviewV2.Version, reviewV2.RevisionToken);
        Assert.Equal(HttpStatusCode.Conflict, (await SendCatalogoJsonAsync(http, HttpMethod.Post, returnPath,
            new RL.API.Features.Catalogos.Contracts.CatalogoAprobacionDto("Token anterior", null, catalogV2.Version, catalogV2.RevisionToken), 1003, SystemRoles.Administrador)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendCatalogoJsonAsync(http, HttpMethod.Post, returnPath,
            new RL.API.Features.Catalogos.Contracts.CatalogoAprobacionDto(null, null, reviewV2.Version, reviewV2.RevisionToken), 1003, SystemRoles.Administrador)).StatusCode);
        auditToggle.FailNextSharedWrite = true;
        Assert.False((await SendCatalogoJsonAsync(http, HttpMethod.Post, returnPath, returnDto, 1003, SystemRoles.Administrador)).IsSuccessStatusCode);
        Assert.Equal("IN_REVIEW", await ScalarTextAsync(connection, "SELECT CAT_ESTADO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", catalogV2Id)));
        Assert.Equal(HttpStatusCode.OK, (await SendCatalogoJsonAsync(http, HttpMethod.Post, returnPath, returnDto, 1003, SystemRoles.Administrador)).StatusCode);
        catalogV2 = Assert.Single((await ReadCatalogInventoryAsync(http, true, 1001)).Where(item => item.Id == catalogV2Id));
        Assert.Equal("DRAFT", catalogV2.Estado);
        Assert.Equal(2, catalogV2.Version);
        Assert.False(catalogV2.Activo);
        Assert.Equal(2, await ScalarIntAsync(connection, "SELECT COUNT(*) FROM RL_MR_ELEMENTOS_CATALOGO WHERE ELE_CATALOGO_ID=:id", ("id", catalogV2Id)));
        Assert.Equal(0, await ScalarIntAsync(connection, "SELECT COUNT(*) FROM RL_MR_CATALOGOS_REVISIONES WHERE CREV_CATALOGO_ID=:id", ("id", catalogV2Id)));
        Assert.Equal(1, await ScalarIntAsync(connection, "SELECT COUNT(*) FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_CATALOGOS' AND AUD_REGISTRO_ID=:id AND AUD_ACCION='UPDATE' AND DBMS_LOB.INSTR(AUD_DATOS_NVO,'CATALOG_RETURNED_TO_DRAFT')>0", ("id", catalogV2Id.ToString(CultureInfo.InvariantCulture))));
        Assert.Equal(originalCatalogHash, await ScalarTextAsync(connection, "SELECT CAT_HASH FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", catalogV1Id)));
        Assert.Equal(HttpStatusCode.Conflict, (await SendCatalogoJsonAsync(http, HttpMethod.Post, returnPath, returnDto, 1003, SystemRoles.Administrador)).StatusCode);
        foreach (string name in new[] { "Catálogo A05 editado", "Catálogo A05 segunda edición" })
        {
            using HttpResponseMessage edit = await SendCatalogoJsonAsync(http, HttpMethod.Put, $"/api/catalogos/matrices/{catalogV2Id}",
                new RL.API.Features.Catalogos.Contracts.ActualizarCatalogoMatricesDto(name, false, "MONITOREO"), 1001, SystemRoles.Administrador);
            Assert.Equal(HttpStatusCode.OK, edit.StatusCode);
            catalogV2 = Assert.Single((await ReadCatalogInventoryAsync(http, true, 1001)).Where(item => item.Codigo == "CAT_I65_A05_MULTI" && item.Estado == "DRAFT"));
            Assert.Equal(catalogV2Id, catalogV2.Id);
            Assert.Equal(name, catalogV2.Nombre);
            Assert.Equal("MONITOREO", catalogV2.RolSemantico);
        }
        Assert.Equal("Catálogo A05 multiversión", await ScalarTextAsync(connection, "SELECT CAT_NOMBRE FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", catalogV1Id)));
        Assert.Equal("CALCULO", await ScalarTextAsync(connection, "SELECT CAT_ROL_SEMANTICO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", catalogV1Id)));
        Assert.Equal(originalCatalogHash, await ScalarTextAsync(connection, "SELECT CAT_HASH FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", catalogV1Id)));
        Assert.NotEqual(confirmedBeforeEdit, catalogV2.RevisionToken);
        Assert.Equal(HttpStatusCode.Conflict, (await SendCatalogoJsonAsync(http, HttpMethod.Post, $"/api/catalogos/matrices/{catalogV2Id}/eliminar-borrador", new RL.API.Features.Catalogos.Contracts.CatalogoAprobacionDto("Token obsoleto", null, catalogV2.Version, confirmedBeforeEdit), 1001, SystemRoles.Administrador)).StatusCode);
        Assert.Equal(1, await ScalarIntAsync(connection, "SELECT COUNT(*) FROM RL_MR_CATALOGOS WHERE CAT_ID=:id AND CAT_ESTADO='DRAFT'", ("id", catalogV2Id)));
        Assert.Equal(HttpStatusCode.OK, (await SendCatalogoJsonAsync(http, HttpMethod.Post, $"/api/catalogos/matrices/{catalogV2Id}/eliminar-borrador", new RL.API.Features.Catalogos.Contracts.CatalogoAprobacionDto("Eliminar borrador A05", null, catalogV2.Version, catalogV2.RevisionToken), 1005, "Analista")).StatusCode);
        Assert.Equal("APPROVED", await ScalarTextAsync(connection, "SELECT CAT_ESTADO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", catalogV1Id)));
        Assert.Equal(2, await ScalarIntAsync(connection, "SELECT COUNT(*) FROM RL_MR_ELEMENTOS_CATALOGO WHERE ELE_CATALOGO_ID=:id", ("id", catalogV1Id)));
        Assert.Equal(0, await ScalarIntAsync(connection, "SELECT COUNT(*) FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", catalogV2Id)));
        Assert.Equal(0, await ScalarIntAsync(connection, "SELECT COUNT(*) FROM RL_MR_ELEMENTOS_CATALOGO WHERE ELE_CATALOGO_ID=:id", ("id", catalogV2Id)));
        Assert.Equal(catalogRevisionCount, await ScalarIntAsync(connection, "SELECT COUNT(*) FROM RL_MR_CATALOGOS_REVISIONES WHERE CREV_CATALOGO_ID=:id", ("id", catalogV1Id)));
        // Delete v2 -> create v2 again, retaining the old deletion audit
        // and a distinct physical CAT_ID. Repeat twice to test stable numbering.
        long catalogV2RecreatedId = JsonSerializer.Deserialize<long>(await (await SendCatalogoAsync(http, HttpMethod.Post, $"/api/catalogos/matrices/{catalogV1Id}/versiones", 1001, SystemRoles.Administrador)).Content.ReadAsStringAsync(), WebJson);
        Assert.NotEqual(catalogV2Id, catalogV2RecreatedId);
        Assert.Equal(2, await ScalarIntAsync(connection, "SELECT CAT_VERSION FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", catalogV2RecreatedId)));
        Assert.Equal(2, await ScalarIntAsync(connection, "SELECT COUNT(*) FROM RL_MR_ELEMENTOS_CATALOGO WHERE ELE_CATALOGO_ID=:id", ("id", catalogV2RecreatedId)));
        Assert.Equal(1, await ScalarIntAsync(connection, "SELECT COUNT(*) FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_CATALOGOS' AND AUD_REGISTRO_ID=:id AND AUD_ACCION='DELETE'", ("id", catalogV2Id.ToString(CultureInfo.InvariantCulture))));
        CatalogLibraryDto catalogV2RecreatedDraft = Assert.Single((await ReadCatalogInventoryAsync(http, true, 1001)).Where(item => item.Id == catalogV2RecreatedId));
        Assert.Equal(HttpStatusCode.OK, (await SendCatalogoJsonAsync(http, HttpMethod.Post, $"/api/catalogos/matrices/{catalogV2RecreatedId}/eliminar-borrador",
            new RL.API.Features.Catalogos.Contracts.CatalogoAprobacionDto("Eliminar borrador reutilizado A05", null, catalogV2RecreatedDraft.Version, catalogV2RecreatedDraft.RevisionToken),
            1001, SystemRoles.Administrador)).StatusCode);
        Assert.Equal(0, await ScalarIntAsync(connection, "SELECT COUNT(*) FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", catalogV2RecreatedId)));
        long catalogV2ForRollbackId = JsonSerializer.Deserialize<long>(await (await SendCatalogoAsync(http, HttpMethod.Post, $"/api/catalogos/matrices/{catalogV1Id}/versiones", 1001, SystemRoles.Administrador)).Content.ReadAsStringAsync(), WebJson);
        Assert.NotEqual(catalogV2RecreatedId, catalogV2ForRollbackId);
        Assert.Equal(2, await ScalarIntAsync(connection, "SELECT CAT_VERSION FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", catalogV2ForRollbackId)));
        Assert.Equal(1, await ScalarIntAsync(connection, "SELECT COUNT(*) FROM RL_MR_CATALOGOS WHERE CAT_ID=:id AND CAT_ESTADO='APPROVED' AND CAT_VERSION=1", ("id", catalogV1Id)));
        string catalogHash = await ScalarTextAsync(connection, "SELECT CAT_HASH FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", catalogV1Id));
        CatalogLibraryDto catalogV1Active = Assert.Single((await ReadCatalogInventoryAsync(http, true, 1001)).Where(item => item.Id == catalogV1Id));
        Assert.Equal(HttpStatusCode.Conflict, (await SendCatalogoJsonAsync(http, HttpMethod.Post, $"/api/catalogos/matrices/{catalogV1Id}/desactivar", new RL.API.Features.Catalogos.Contracts.CatalogoAprobacionDto("Token obsoleto", null, catalogV1Active.Version, new string('0', 64)), 1001, SystemRoles.Administrador)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendCatalogoJsonAsync(http, HttpMethod.Post, $"/api/catalogos/matrices/{catalogV1Id}/desactivar", new RL.API.Features.Catalogos.Contracts.CatalogoAprobacionDto("Desactivar A05", null, catalogV1Active.Version, catalogV1Active.RevisionToken), 1001, SystemRoles.Administrador)).StatusCode);
        Assert.Equal(0, await ScalarIntAsync(connection, "SELECT CAT_ACTIVO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", catalogV1Id)));
        Assert.DoesNotContain("CAT_I65_A05_MULTI", await (await SendCatalogoAsync(http, HttpMethod.Get, "/api/catalogos/matrices", 1001, SystemRoles.Administrador)).Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Contains("CAT_I65_A05_MULTI", await (await SendCatalogoAsync(http, HttpMethod.Get, "/api/catalogos/matrices?incluirInactivos=true", 1001, SystemRoles.Administrador)).Content.ReadAsStringAsync(), StringComparison.Ordinal);
        CatalogLibraryDto catalogV1Inactive = Assert.Single((await ReadCatalogInventoryAsync(http, true, 1001)).Where(item => item.Id == catalogV1Id));
        Assert.Equal(HttpStatusCode.OK, (await SendCatalogoJsonAsync(http, HttpMethod.Post, $"/api/catalogos/matrices/{catalogV1Id}/activar", new RL.API.Features.Catalogos.Contracts.CatalogoAprobacionDto("Activar A05", null, catalogV1Inactive.Version, catalogV1Inactive.RevisionToken), 1001, SystemRoles.Administrador)).StatusCode);
        Assert.Equal(1, await ScalarIntAsync(connection, "SELECT CAT_ACTIVO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", catalogV1Id)));
        Assert.Equal(catalogHash, await ScalarTextAsync(connection, "SELECT CAT_HASH FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", catalogV1Id)));
        Assert.Equal(HttpStatusCode.OK, (await SendCatalogoJsonAsync(http, HttpMethod.Post, $"/api/catalogos/matrices/{catalogV1Id}/retirar", new RL.API.Features.Catalogos.Contracts.CatalogoAprobacionDto("Retiro terminal A05"), 1001, SystemRoles.Administrador)).StatusCode);
        Assert.Equal("RETIRED", await ScalarTextAsync(connection, "SELECT CAT_ESTADO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", catalogV1Id)));
        Assert.Equal(HttpStatusCode.Conflict, (await SendCatalogoJsonAsync(http, HttpMethod.Post,
            $"/api/catalogos/matrices/{catalogV1Id}/retirar", new RL.API.Features.Catalogos.Contracts.CatalogoAprobacionDto("Retiro repetido A05"), 1001, SystemRoles.Administrador)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await SendCatalogoJsonAsync(http, HttpMethod.Post,
            $"/api/catalogos/matrices/{catalogV1Id}/activar", new RL.API.Features.Catalogos.Contracts.CatalogoAprobacionDto("Reactivación no permitida A05"), 1001, SystemRoles.Administrador)).StatusCode);
        Assert.Equal(1, await ScalarIntAsync(connection,
            "SELECT COUNT(*) FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_CATALOGOS' AND AUD_REGISTRO_ID=:id AND AUD_ACCION='UPDATE' AND DBMS_LOB.INSTR(AUD_DATOS_NVO,'CATALOG_RETIRED')>0",
            ("id", catalogV1Id.ToString(CultureInfo.InvariantCulture))));
        // E09 still requires a real v2 DRAFT to exercise audit-failure rollback.
        // Retiring v1 must leave that DRAFT and the earlier deletion audit intact.
        Assert.Equal(1, await ScalarIntAsync(connection,
            "SELECT COUNT(*) FROM RL_MR_CATALOGOS WHERE CAT_ID=:id AND CAT_VERSION=1 AND CAT_ESTADO='RETIRED'",
            ("id", catalogV1Id)));
        Assert.Equal(1, await ScalarIntAsync(connection,
            "SELECT COUNT(*) FROM RL_MR_CATALOGOS WHERE CAT_ID=:id AND CAT_VERSION=2 AND CAT_ESTADO='DRAFT'",
            ("id", catalogV2ForRollbackId)));
        Assert.Equal(1, await ScalarIntAsync(connection,
            "SELECT COUNT(*) FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_CATALOGOS' AND AUD_REGISTRO_ID=:id AND AUD_ACCION='DELETE'",
            ("id", catalogV2RecreatedId.ToString(CultureInfo.InvariantCulture))));
        output.WriteLine("ISSUE65_XE_A05_E05=PASS");
        output.WriteLine("ISSUE65_XE_A05_E06=PASS");

        // A05-E07: published/retired resources and incompatible states cannot be physically deleted.
        Assert.Equal(HttpStatusCode.Conflict, (await SendJsonAsync(http, HttpMethod.Post,
            $"/api/matrices-riesgos/configuracion-calculo/formula-versiones/{formulaV1.Id}/eliminar-borrador",
            new EliminarBorradorConfiguracionDto { VersionRow = formulaV1.VersionRow }, 1005, "Analista")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await SendJsonAsync(http, HttpMethod.Post,
            $"/api/matrices-riesgos/configuracion-calculo/formula-versiones/{formulaV1.Id}/eliminar-borrador",
            new EliminarBorradorConfiguracionDto { VersionRow = formulaV1.VersionRow }, 1001, SystemRoles.Administrador)).StatusCode);
        Assert.Equal("PUBLISHED", await ScalarTextAsync(connection, "SELECT FOV_ESTADO FROM RL_MR_FORMULA_VERSIONES WHERE FOV_ID=:id", ("id", formulaV1.Id)));
        output.WriteLine("ISSUE65_XE_A05_E07=PASS");

        // A05-E08: stale row version and concurrent requests are fail-closed and idempotent.
        FormulaVersionDto staleDraft = await CreateFormulaDraftAsync(http, "F_I65_A05_STALE", "8+8");
        Assert.Equal(HttpStatusCode.Conflict, (await SendJsonAsync(http, HttpMethod.Post,
            $"/api/matrices-riesgos/configuracion-calculo/formula-versiones/{staleDraft.Id}/eliminar-borrador",
            new EliminarBorradorConfiguracionDto { VersionRow = staleDraft.VersionRow + 1 }, 1001, SystemRoles.Administrador)).StatusCode);
        Assert.Equal(1, await ScalarIntAsync(connection, "SELECT COUNT(*) FROM RL_MR_FORMULA_VERSIONES WHERE FOV_ID=:id", ("id", staleDraft.Id)));
        FormulaVersionDto concurrentDraft = await CreateFormulaDraftAsync(http, "F_I65_A05_CONC", "9+9");
        HttpResponseMessage[] concurrentDeletes = await Task.WhenAll(
            SendJsonAsync(http, HttpMethod.Post, $"/api/matrices-riesgos/configuracion-calculo/formula-versiones/{concurrentDraft.Id}/eliminar-borrador", new EliminarBorradorConfiguracionDto { VersionRow = concurrentDraft.VersionRow }, 1001, SystemRoles.Administrador),
            SendJsonAsync(http, HttpMethod.Post, $"/api/matrices-riesgos/configuracion-calculo/formula-versiones/{concurrentDraft.Id}/eliminar-borrador", new EliminarBorradorConfiguracionDto { VersionRow = concurrentDraft.VersionRow }, 1001, SystemRoles.Administrador));
        Assert.Equal(1, concurrentDeletes.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.Equal(1, concurrentDeletes.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal(1, await ScalarIntAsync(connection, "SELECT COUNT(*) FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_FORMULA_VERSIONES' AND AUD_REGISTRO_ID=:id AND AUD_ACCION='DELETE'", ("id", concurrentDraft.Id.ToString(CultureInfo.InvariantCulture))));
        foreach (HttpResponseMessage response in concurrentDeletes) response.Dispose();
        output.WriteLine("ISSUE65_XE_A05_E08=PASS");

        // A05-E09: audit failure rolls back both the catalog row and its child elements.
        long rollbackElementId = JsonSerializer.Deserialize<long>(await (await SendCatalogoJsonAsync(http, HttpMethod.Post,
            $"/api/catalogos/matrices/{catalogV2ForRollbackId}/elementos", new RL.API.Features.Catalogos.Contracts.CrearElementoCatalogoMatricesDto("RB", "Rollback", 9), 1001, SystemRoles.Administrador)).Content.ReadAsStringAsync(), WebJson);
        CatalogLibraryDto catalogV4 = Assert.Single((await ReadCatalogInventoryAsync(http, true, 1001)).Where(item => item.Id == catalogV2ForRollbackId));
        auditToggle.FailNextSharedWrite = true;
        HttpResponseMessage rollbackDelete = await SendCatalogoJsonAsync(http, HttpMethod.Post, $"/api/catalogos/matrices/{catalogV2ForRollbackId}/eliminar-borrador", new RL.API.Features.Catalogos.Contracts.CatalogoAprobacionDto("Rollback A05", null, catalogV4.Version, catalogV4.RevisionToken), 1001, SystemRoles.Administrador);
        Assert.False(rollbackDelete.IsSuccessStatusCode);
        Assert.Equal(1, await ScalarIntAsync(connection, "SELECT COUNT(*) FROM RL_MR_CATALOGOS WHERE CAT_ID=:id AND CAT_ESTADO='DRAFT'", ("id", catalogV2ForRollbackId)));
        Assert.Equal(1, await ScalarIntAsync(connection, "SELECT COUNT(*) FROM RL_MR_ELEMENTOS_CATALOGO WHERE ELE_ID=:id", ("id", rollbackElementId)));
        Assert.Equal(0, await ScalarIntAsync(connection, "SELECT COUNT(*) FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_CATALOGOS' AND AUD_REGISTRO_ID=:id AND AUD_ACCION='DELETE'", ("id", catalogV2ForRollbackId.ToString(CultureInfo.InvariantCulture))));
        Assert.Equal(HttpStatusCode.OK, (await SendCatalogoJsonAsync(http, HttpMethod.Post, $"/api/catalogos/matrices/{catalogV2ForRollbackId}/eliminar-borrador", new RL.API.Features.Catalogos.Contracts.CatalogoAprobacionDto("Eliminar A05", null, catalogV4.Version, catalogV4.RevisionToken), 1001, SystemRoles.Administrador)).StatusCode);
        // Only after the successful E09 deletion should no v2 DRAFT exist.
        // The retired v1, its elements/history and all deleted-DRAFT audits remain.
        Assert.Equal(0, await ScalarIntAsync(connection,
            "SELECT COUNT(*) FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", catalogV2ForRollbackId)));
        Assert.Equal(0, await ScalarIntAsync(connection,
            "SELECT COUNT(*) FROM RL_MR_ELEMENTOS_CATALOGO WHERE ELE_CATALOGO_ID=:id", ("id", catalogV2ForRollbackId)));
        Assert.Equal(0, await ScalarIntAsync(connection,
            "SELECT COUNT(*) FROM RL_MR_CATALOGOS WHERE CAT_CODIGO='CAT_I65_A05_MULTI' AND CAT_ESTADO='DRAFT'"));
        Assert.Equal(1, await ScalarIntAsync(connection,
            "SELECT COUNT(*) FROM RL_MR_CATALOGOS WHERE CAT_ID=:id AND CAT_VERSION=1 AND CAT_ESTADO='RETIRED'", ("id", catalogV1Id)));
        Assert.Equal(2, await ScalarIntAsync(connection,
            "SELECT COUNT(*) FROM RL_MR_ELEMENTOS_CATALOGO WHERE ELE_CATALOGO_ID=:id", ("id", catalogV1Id)));
        Assert.Equal(catalogRevisionCount, await ScalarIntAsync(connection,
            "SELECT COUNT(*) FROM RL_MR_CATALOGOS_REVISIONES WHERE CREV_CATALOGO_ID=:id", ("id", catalogV1Id)));
        Assert.Equal(1, await ScalarIntAsync(connection,
            "SELECT COUNT(*) FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_CATALOGOS' AND AUD_REGISTRO_ID=:id AND AUD_ACCION='DELETE'",
            ("id", catalogV2ForRollbackId.ToString(CultureInfo.InvariantCulture))));
        Assert.Equal(1, await ScalarIntAsync(connection,
            "SELECT COUNT(*) FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_CATALOGOS' AND AUD_REGISTRO_ID=:id AND AUD_ACCION='DELETE'",
            ("id", catalogV2Id.ToString(CultureInfo.InvariantCulture))));
        output.WriteLine("ISSUE65_XE_A05_E09=PASS");

        // A05-E10: authoritative reads exclude the deleted draft and preserve the approved catalog/history.
        List<FormulaVersionDto> finalFormulaVersions = await ReadDataAsync<List<FormulaVersionDto>>(
            await SendAsync(http, HttpMethod.Get, $"/api/matrices-riesgos/configuracion-calculo/formulas/{formulaId}/versiones", 1001, SystemRoles.Administrador));
        Assert.DoesNotContain(finalFormulaVersions, v => v.Id == formulaV3.Id);
        FormulaVersionDto recycledDraft = Assert.Single(finalFormulaVersions, v => v.Estado == "DRAFT");
        Assert.Equal(formulaV3RecreatedId, recycledDraft.Id);
        Assert.Equal(3, recycledDraft.Version);
        Assert.Equal(new[] { 1, 2 }, finalFormulaVersions.Where(v => v.Id == formulaV1.Id || v.Id == formulaV2.Id).Select(v => v.Version).OrderBy(v => v).ToArray());
        Assert.Equal("RETIRED", await ScalarTextAsync(connection, "SELECT CAT_ESTADO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", catalogV1Id)));
        Assert.Equal(1, await ScalarIntAsync(connection, "SELECT COUNT(*) FROM RL_MR_CATALOGOS_REVISIONES WHERE CREV_CATALOGO_ID=:id", ("id", catalogV1Id)));
        output.WriteLine("ISSUE65_XE_A05_E10=PASS");
        await VerifyLargeCatalogDeleteAuditAsync(http, connection);
        await VerifyMalformedCatalogReservationFailsClosedAsync(http, connection);
        await VerifyPinnedCatalogDraftCanBeDeletedWithoutChangingPinAsync(http, connection);
        output.WriteLine("ISSUE65_XE_A05_T03_T04_T05=PASS");
        await VerifyA05R5DirectEditBatchConcurrencyRollbackAndPinsAsync(http, connection, auditToggle);
        output.WriteLine("ISSUE65_XE_A05_R5=PASS");
    }

    private static async Task VerifyA05R5DirectEditBatchConcurrencyRollbackAndPinsAsync(
        HttpClient http,
        OracleConnection connection,
        AuditFailureToggle auditToggle)
    {
        const string code = "CAT_I65_A05_R5";
        long catId = JsonSerializer.Deserialize<long>(await (await SendCatalogoJsonAsync(http, HttpMethod.Post,
            "/api/catalogos/matrices", new RL.API.Features.Catalogos.Contracts.CrearCatalogoMatricesDto(code, "Catálogo A05-R5", "CAPTURA"),
            1001, SystemRoles.Administrador)).Content.ReadAsStringAsync(), WebJson);
        long e1Id = JsonSerializer.Deserialize<long>(await (await SendCatalogoJsonAsync(http, HttpMethod.Post,
            $"/api/catalogos/matrices/{catId}/elementos", new RL.API.Features.Catalogos.Contracts.CrearElementoCatalogoMatricesDto("E1", "Uno", 1),
            1001, SystemRoles.Administrador)).Content.ReadAsStringAsync(), WebJson);
        long e2Id = JsonSerializer.Deserialize<long>(await (await SendCatalogoJsonAsync(http, HttpMethod.Post,
            $"/api/catalogos/matrices/{catId}/elementos", new RL.API.Features.Catalogos.Contracts.CrearElementoCatalogoMatricesDto("E2", "Dos", 2),
            1001, SystemRoles.Administrador)).Content.ReadAsStringAsync(), WebJson);
        Assert.Equal(HttpStatusCode.OK, (await SendCatalogoJsonAsync(http, HttpMethod.Post, $"/api/catalogos/matrices/{catId}/revision",
            new RL.API.Features.Catalogos.Contracts.CatalogoAprobacionDto("Revisión A05-R5"), 1001, SystemRoles.Administrador)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendCatalogoJsonAsync(http, HttpMethod.Post, $"/api/catalogos/matrices/{catId}/aprobar",
            new RL.API.Features.Catalogos.Contracts.CatalogoAprobacionDto("Aprobación A05-R5"), 1003, SystemRoles.Administrador)).StatusCode);

        CatalogLibraryDto beforeDirect = Assert.Single((await ReadCatalogInventoryAsync(http, true, 1001)).Where(item => item.Id == catId));
        string rev1Hash = await ScalarTextAsync(connection, "SELECT CREV_HASH FROM RL_MR_CATALOGOS_REVISIONES WHERE CREV_CATALOGO_ID=:id AND CREV_VERSION=1", ("id", catId));

        // 1. Edición directa de catálogo vigente sin crear nueva fila/versión: conserva CAT_ID y CAT_VERSION=1, crea CREV_VERSION=2 inmutable
        var directPayload = new RL.API.Features.Catalogos.Contracts.GuardarCambiosCatalogoMatricesDto(
            "Catálogo A05-R5 Editado",
            "CAPTURA",
            beforeDirect.Version,
            beforeDirect.RevisionToken,
            [
                new RL.API.Features.Catalogos.Contracts.ElementoCatalogoCambioDto(e2Id, "E2", "Dos primero", 1, true),
                new RL.API.Features.Catalogos.Contracts.ElementoCatalogoCambioDto(e1Id, "E1", "Uno inactivo", 2, false),
                new RL.API.Features.Catalogos.Contracts.ElementoCatalogoCambioDto(null, "E3", "Tres nuevo", 3, true)
            ]);
        HttpResponseMessage directResp = await SendCatalogoJsonAsync(http, HttpMethod.Put, $"/api/catalogos/matrices/{catId}/guardar-cambios", directPayload, 1001, SystemRoles.Administrador);
        Assert.Equal(HttpStatusCode.OK, directResp.StatusCode);
        CatalogLibraryDto afterDirect = JsonSerializer.Deserialize<CatalogLibraryDto>(await directResp.Content.ReadAsStringAsync(), WebJson)!;
        Assert.Equal(catId, afterDirect.Id);
        Assert.Equal(1, afterDirect.Version);
        Assert.Equal("Catálogo A05-R5 Editado", afterDirect.Nombre);
        Assert.Equal(1, await ScalarIntAsync(connection, "SELECT COUNT(*) FROM RL_MR_CATALOGOS WHERE CAT_CODIGO=:code", ("code", code)));
        Assert.Equal(2, await ScalarIntAsync(connection, "SELECT COUNT(*) FROM RL_MR_CATALOGOS_REVISIONES WHERE CREV_CATALOGO_ID=:id", ("id", catId)));
        Assert.Equal(rev1Hash, await ScalarTextAsync(connection, "SELECT CREV_HASH FROM RL_MR_CATALOGOS_REVISIONES WHERE CREV_CATALOGO_ID=:id AND CREV_VERSION=1", ("id", catId)));
        await CatalogGovernancePostcheckValidator.VerifyAsync(connection);

        // 2. Concurrencia optimista: token obsoleto debe rechazarse con 409 Conflict
        HttpResponseMessage staleResp = await SendCatalogoJsonAsync(http, HttpMethod.Put, $"/api/catalogos/matrices/{catId}/guardar-cambios", directPayload, 1002, SystemRoles.Administrador);
        Assert.Equal(HttpStatusCode.Conflict, staleResp.StatusCode);

        // 3. Bloqueo de eliminación física en catálogo vigente (409 Conflict)
        var physicalDeletePayload = new RL.API.Features.Catalogos.Contracts.GuardarCambiosCatalogoMatricesDto(
            afterDirect.Nombre,
            afterDirect.RolSemantico,
            afterDirect.Version,
            afterDirect.RevisionToken,
            [
                new RL.API.Features.Catalogos.Contracts.ElementoCatalogoCambioDto(e2Id, "E2", "Dos primero", 1, true),
                new RL.API.Features.Catalogos.Contracts.ElementoCatalogoCambioDto(e1Id, "E1", "Uno inactivo", 2, false, Eliminar: true)
            ]);
        HttpResponseMessage physicalDeleteResp = await SendCatalogoJsonAsync(http, HttpMethod.Put, $"/api/catalogos/matrices/{catId}/guardar-cambios", physicalDeletePayload, 1001, SystemRoles.Administrador);
        Assert.Equal(HttpStatusCode.Conflict, physicalDeleteResp.StatusCode);

        // 4. Rollback transaccional completo ante fallo de auditoría
        var rollbackPayload = new RL.API.Features.Catalogos.Contracts.GuardarCambiosCatalogoMatricesDto(
            "Nombre que debe revertirse",
            afterDirect.RolSemantico,
            afterDirect.Version,
            afterDirect.RevisionToken,
            [
                new RL.API.Features.Catalogos.Contracts.ElementoCatalogoCambioDto(e2Id, "E2", "Dos primero", 1, true),
                new RL.API.Features.Catalogos.Contracts.ElementoCatalogoCambioDto(null, "E4", "No debe persistir", 2, true)
            ]);
        auditToggle.FailNextSharedWrite = true;
        HttpResponseMessage rbResp = await SendCatalogoJsonAsync(http, HttpMethod.Put, $"/api/catalogos/matrices/{catId}/guardar-cambios", rollbackPayload, 1001, SystemRoles.Administrador);
        Assert.False(rbResp.IsSuccessStatusCode);
        Assert.Equal("Catálogo A05-R5 Editado", await ScalarTextAsync(connection, "SELECT CAT_NOMBRE FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", catId)));
        Assert.Equal(2, await ScalarIntAsync(connection, "SELECT COUNT(*) FROM RL_MR_CATALOGOS_REVISIONES WHERE CREV_CATALOGO_ID=:id", ("id", catId)));
        Assert.Equal(0, await ScalarIntAsync(connection, "SELECT COUNT(*) FROM RL_MR_ELEMENTOS_CATALOGO WHERE ELE_CATALOGO_ID=:id AND ELE_CODIGO='E4'", ("id", catId)));

        // 5. Protección de pines históricos de cálculo: CAT_EFECTIVIDAD_NIVEL fijado en RL_MR_CALC_PUBLICACION_DEPS debe bloquear edición directa (409)
        long pinnedCalcId = await ScalarLongAsync(connection, "SELECT CAT_ID FROM RL_MR_CATALOGOS WHERE CAT_CODIGO='CAT_EFECTIVIDAD_NIVEL' AND CAT_ACTIVO=1");
        CatalogLibraryDto pinnedCalc = Assert.Single((await ReadCatalogInventoryAsync(http, true, 1001)).Where(item => item.Id == pinnedCalcId));
        var pinnedEditPayload = new RL.API.Features.Catalogos.Contracts.GuardarCambiosCatalogoMatricesDto(
            "Intento editar catálogo fijado",
            pinnedCalc.RolSemantico,
            pinnedCalc.Version,
            pinnedCalc.RevisionToken,
            pinnedCalc.Elementos.Select(e => new RL.API.Features.Catalogos.Contracts.ElementoCatalogoCambioDto(e.Id, e.Codigo, e.Valor, e.Orden, e.Activo)).ToArray());
        HttpResponseMessage pinnedEditResp = await SendCatalogoJsonAsync(http, HttpMethod.Put, $"/api/catalogos/matrices/{pinnedCalcId}/guardar-cambios", pinnedEditPayload, 1001, SystemRoles.Administrador);
        Assert.Equal(HttpStatusCode.Conflict, pinnedEditResp.StatusCode);

        // 6. Creación explícita de nueva versión sigue funcionando cuando el administrador la solicita explícitamente
        HttpResponseMessage explicitVersionResp = await SendCatalogoJsonAsync(http, HttpMethod.Post, $"/api/catalogos/matrices/{catId}/versiones", new { }, 1001, SystemRoles.Administrador);
        Assert.Equal(HttpStatusCode.OK, explicitVersionResp.StatusCode);
        long v2DraftId = JsonSerializer.Deserialize<long>(await explicitVersionResp.Content.ReadAsStringAsync(), WebJson);
        Assert.True(v2DraftId > 0 && v2DraftId != catId);
        Assert.Equal(2, await ScalarIntAsync(connection, "SELECT CAT_VERSION FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", v2DraftId)));
    }

    private static async Task VerifyPinnedCatalogDraftCanBeDeletedWithoutChangingPinAsync(HttpClient http, OracleConnection connection)
    {
        const string catalogCode = "CAT_I65_A05_PIN";
        long catalogId = JsonSerializer.Deserialize<long>(await (await SendCatalogoJsonAsync(http, HttpMethod.Post,
            "/api/catalogos/matrices", new RL.API.Features.Catalogos.Contracts.CrearCatalogoMatricesDto(catalogCode, "Catálogo fijado A05", "CALCULO"),
            1001, SystemRoles.Administrador)).Content.ReadAsStringAsync(), WebJson);
        _ = await SendCatalogoJsonAsync(http, HttpMethod.Post, $"/api/catalogos/matrices/{catalogId}/elementos",
            new RL.API.Features.Catalogos.Contracts.CrearElementoCatalogoMatricesDto("E1", "1", 1), 1001, SystemRoles.Administrador);
        Assert.Equal(HttpStatusCode.OK, (await SendCatalogoJsonAsync(http, HttpMethod.Post, $"/api/catalogos/matrices/{catalogId}/revision",
            new RL.API.Features.Catalogos.Contracts.CatalogoAprobacionDto("Revisión pin A05"), 1001, SystemRoles.Administrador)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendCatalogoJsonAsync(http, HttpMethod.Post, $"/api/catalogos/matrices/{catalogId}/aprobar",
            new RL.API.Features.Catalogos.Contracts.CatalogoAprobacionDto("Aprobación pin A05"), 1003, SystemRoles.Administrador)).StatusCode);
        CatalogLibraryDto publishedCatalog = Assert.Single((await ReadCatalogInventoryAsync(http, true, 1001)).Where(item => item.Id == catalogId));

        HttpResponseMessage functionResponse = await SendJsonAsync(http, HttpMethod.Post, "/api/matrices-riesgos/configuracion-calculo/funciones",
            new CrearFuncionDto
            {
                Codigo = "FN_I65_A05_PIN", Nombre = "Consumidor catálogo A05", Categoria = "CONTROL",
                VersionInicial = new CrearFuncionVersionDto
                {
                    Tipo = "COMPOSITE", TipoResultado = "DECIMAL", DefinicionDsl = $"LOOKUP(\"{catalogCode}\", ESCALA, \"NUMBER\")",
                    MinArity = 1, MaxArity = 1,
                    Argumentos = [new FuncionArgumentoGuardarDto { Posicion = 1, Codigo = "ESCALA", Nombre = "Escala", Tipo = "TEXT", Requerido = true }]
                }
            }, 1001, SystemRoles.Administrador);
        long functionId = await ReadDataAsync<long>(functionResponse);
        FuncionVersionDto version = Assert.Single(await ReadDataAsync<List<FuncionVersionDto>>(await SendAsync(http, HttpMethod.Get,
            $"/api/matrices-riesgos/configuracion-calculo/funciones/{functionId}/versiones", 1001, SystemRoles.Administrador)));
        Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Patch,
            $"/api/matrices-riesgos/configuracion-calculo/funcion-versiones/{version.Id}/estado",
            new CambiarEstadoConfiguracionDto { Estado = "IN_REVIEW", VersionRow = version.VersionRow }, 1002, SystemRoles.Administrador)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Patch,
            $"/api/matrices-riesgos/configuracion-calculo/funcion-versiones/{version.Id}/estado",
            new CambiarEstadoConfiguracionDto { Estado = "APPROVED", VersionRow = version.VersionRow + 1 }, 1003, SystemRoles.Administrador)).StatusCode);
        var dependencies = await ReadDataAsync<List<DependenciaRecursoCalculoDto>>(await SendAsync(http, HttpMethod.Get,
            "/api/matrices-riesgos/configuracion-calculo/recursos/dependencias-publicables", 1004, SystemRoles.Administrador));
        DependenciaRecursoCalculoDto catalogPin = Assert.Single(dependencies, item => item.Tipo == "CATALOG" && item.Codigo == catalogCode);
        Assert.Equal(publishedCatalog.Id, catalogPin.VersionId);
        Assert.Equal(publishedCatalog.Version, catalogPin.Version);
        DependenciaRecursoCalculoDto lookupPin = Assert.Single(dependencies, item => item.Tipo == "FUNCTION" && item.Codigo == "LOOKUP");
        Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Post,
            $"/api/matrices-riesgos/configuracion-calculo/recursos/FUNCTION/{version.Id}/publicar",
            new PublicarRecursoCalculoDto { HashEsperado = version.Hash, VersionRow = version.VersionRow + 2, Motivo = "Pin de versión A05", Dependencias = [lookupPin, catalogPin] },
            1004, SystemRoles.Administrador)).StatusCode);
        Assert.Equal(1, await ScalarIntAsync(connection, "SELECT COUNT(*) FROM RL_MR_CALC_PUBLICACIONES WHERE RCP_RECURSO_TIPO='FUNCTION' AND RCP_VERSION_ID=:id", ("id", version.Id)));
        Assert.Equal(HttpStatusCode.Conflict, (await SendCatalogoJsonAsync(http, HttpMethod.Post, $"/api/catalogos/matrices/{catalogId}/desactivar",
            new RL.API.Features.Catalogos.Contracts.CatalogoAprobacionDto("No desactivar catálogo fijado", null, publishedCatalog.Version, publishedCatalog.RevisionToken),
            1001, SystemRoles.Administrador)).StatusCode);
        Assert.Equal(1, await ScalarIntAsync(connection, "SELECT CAT_ACTIVO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", catalogId)));

        long draftId = JsonSerializer.Deserialize<long>(await (await SendCatalogoAsync(http, HttpMethod.Post,
            $"/api/catalogos/matrices/{catalogId}/versiones", 1001, SystemRoles.Administrador)).Content.ReadAsStringAsync(), WebJson);
        CatalogLibraryDto draft = Assert.Single((await ReadCatalogInventoryAsync(http, true, 1001)).Where(item => item.Id == draftId));
        Assert.Equal(HttpStatusCode.OK, (await SendCatalogoJsonAsync(http, HttpMethod.Post, $"/api/catalogos/matrices/{draftId}/eliminar-borrador",
            new RL.API.Features.Catalogos.Contracts.CatalogoAprobacionDto("Eliminar borrador con v1 fijada", null, draft.Version, draft.RevisionToken),
            1001, SystemRoles.Administrador)).StatusCode);
        Assert.Equal(publishedCatalog.Hash, await ScalarTextAsync(connection, "SELECT CAT_HASH FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", catalogId)));
        Assert.Equal(1, await ScalarIntAsync(connection, "SELECT COUNT(*) FROM RL_MR_CALC_PUBLICACION_DEPS WHERE RCD_TIPO='CATALOG' AND RCD_VERSION_ID=:id", ("id", catalogId)));
        Assert.Equal(0, await ScalarIntAsync(connection, "SELECT COUNT(*) FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", draftId)));
    }

    private static async Task VerifyLargeCatalogDeleteAuditAsync(HttpClient http, OracleConnection connection)
    {
        const string code = "CAT_I65_A05_CLOB";
        long catalogId = JsonSerializer.Deserialize<long>(await (await SendCatalogoJsonAsync(http, HttpMethod.Post,
            "/api/catalogos/matrices", new RL.API.Features.Catalogos.Contracts.CrearCatalogoMatricesDto(code, "Auditoría CLOB A05", "CAPTURA"),
            1001, SystemRoles.Administrador)).Content.ReadAsStringAsync(), WebJson);
        await ExecuteAsync(connection, @"INSERT INTO RL_MR_ELEMENTOS_CATALOGO
                (ELE_ID,ELE_CATALOGO_ID,ELE_CODIGO,ELE_VALOR,ELE_ORDEN,ELE_ACTIVO)
            SELECT SEQ_RL_MR_ELEMENTOS.NEXTVAL,:catalogId,'BULK'||TO_CHAR(LEVEL),RPAD('X',240,'X'),LEVEL,1
              FROM DUAL CONNECT BY LEVEL <= :elementCount",
            ("catalogId", catalogId), ("elementCount", 180));
        CatalogLibraryDto draft = Assert.Single((await ReadCatalogInventoryAsync(http, true, 1001)).Where(item => item.Id == catalogId));
        Assert.Equal(HttpStatusCode.OK, (await SendCatalogoJsonAsync(http, HttpMethod.Post,
            $"/api/catalogos/matrices/{catalogId}/eliminar-borrador",
            new RL.API.Features.Catalogos.Contracts.CatalogoAprobacionDto("Eliminar CLOB A05", null, draft.Version, draft.RevisionToken),
            1001, SystemRoles.Administrador)).StatusCode);
        string auditJson = await ReadDeletedCatalogAuditClobAsync(connection, catalogId);
        Assert.True(auditJson.Length > 32767, $"Se esperaba un CLOB completo >32 KiB y se leyó {auditJson.Length} caracteres.");
        using JsonDocument audit = JsonDocument.Parse(auditJson);
        Assert.Equal("DELETE_DRAFT", audit.RootElement.GetProperty("evento").GetString());
        Assert.Equal(catalogId, audit.RootElement.GetProperty("id").GetInt64());
        JsonElement elements = audit.RootElement.GetProperty("elementos");
        Assert.Equal(180, elements.GetArrayLength());
        Assert.Equal("BULK180", elements[179].GetProperty("Codigo").GetString());
        byte[] firstHash = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(auditJson));
        string auditJsonSecondRead = await ReadDeletedCatalogAuditClobAsync(connection, catalogId);
        byte[] secondHash = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(auditJsonSecondRead));
        Assert.Equal(firstHash, secondHash);
        Assert.Equal(0, await ScalarIntAsync(connection, "SELECT COUNT(*) FROM RL_MR_ELEMENTOS_CATALOGO WHERE ELE_CATALOGO_ID=:id", ("id", catalogId)));
    }

    private static async Task<string> ReadDeletedCatalogAuditClobAsync(OracleConnection connection, long catalogId)
    {
        await using var command = connection.CreateCommand();
        command.BindByName = true;
        command.CommandText = @"SELECT AUD_DATOS_ANT FROM (
                SELECT AUD_DATOS_ANT FROM RL_AUDITORIA
                 WHERE AUD_TABLA='RL_MR_CATALOGOS' AND AUD_REGISTRO_ID=:id AND AUD_ACCION='DELETE'
                 ORDER BY AUD_ID DESC
            ) WHERE ROWNUM=1";
        command.Parameters.Add(new OracleParameter("id", catalogId.ToString(CultureInfo.InvariantCulture)));
        await using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        using var clob = reader.GetOracleClob(0);
        return clob.Value;
    }

    private static async Task VerifyMalformedCatalogReservationFailsClosedAsync(HttpClient http, OracleConnection connection)
    {
        const string code = "CAT_I65_A05_BAD_AUDIT";
        string[][] fixtures =
        [
            [new string('x', 33000), "{}"],
            ["{\"evento\":\"DELETE_DRAFT\",\"evento\":\"DELETE_DRAFT\"}", "{\"evento\":\"CATALOG_DRAFT_DELETED\",\"detalle\":{\"evento\":\"DELETE_DRAFT\"}}"],
            ["{\"evento\":\"DELETE_DRAFT\",\"id\":0,\"codigo\":\"CAT_I65_A05_BAD_AUDIT\",\"version\":1,\"estado\":\"DRAFT\",\"activo\":false}", "{\"evento\":\"CATALOG_DRAFT_DELETED\",\"detalle\":{\"evento\":\"DELETE_DRAFT\",\"id\":1,\"codigo\":\"CAT_I65_A05_BAD_AUDIT\",\"version\":1}}"],
            ["{\"codigo\":\"CAT_I65_A05_BAD_AUDIT\",\"activo\":false}", "{\"evento\":\"CATALOG_DRAFT_DELETED\",\"detalle\":{\"evento\":\"DELETE_DRAFT\"}}"]
        ];

        foreach (string[] fixture in fixtures)
        {
            long auditId = await ScalarLongAsync(connection, "SELECT SEQ_RL_AUDITORIA.NEXTVAL FROM DUAL");
            await using (var insert = connection.CreateCommand())
            {
                insert.BindByName = true;
                insert.CommandText = @"INSERT INTO RL_AUDITORIA
                    (AUD_ID,AUD_TABLA,AUD_REGISTRO_ID,AUD_ACCION,AUD_DATOS_ANT,AUD_DATOS_NVO,AUD_USR_ID,AUD_MODULO)
                    VALUES(:id,'RL_MR_CATALOGOS',:recordId,'DELETE',:before,:after,1001,'MatricesRiesgos')";
                insert.Parameters.Add(new OracleParameter("id", auditId));
                insert.Parameters.Add(new OracleParameter("recordId", "1"));
                insert.Parameters.Add(new OracleParameter("before", Oracle.ManagedDataAccess.Client.OracleDbType.Clob) { Value = fixture[0] });
                insert.Parameters.Add(new OracleParameter("after", Oracle.ManagedDataAccess.Client.OracleDbType.Clob) { Value = fixture[1] });
                await insert.ExecuteNonQueryAsync();
            }
            try
            {
                using HttpResponseMessage rejected = await SendCatalogoJsonAsync(http, HttpMethod.Post, "/api/catalogos/matrices",
                    new RL.API.Features.Catalogos.Contracts.CrearCatalogoMatricesDto(code, "No debe persistir", "CAPTURA"),
                    1001, SystemRoles.Administrador);
                Assert.False(rejected.IsSuccessStatusCode);
                Assert.Equal(0, await ScalarIntAsync(connection, "SELECT COUNT(*) FROM RL_MR_CATALOGOS WHERE CAT_CODIGO=:code", ("code", code)));
            }
            finally
            {
                await ExecuteAsync(connection, "DELETE FROM RL_AUDITORIA WHERE AUD_ID=:id", ("id", auditId));
            }
        }

        long foreignAuditId = await ScalarLongAsync(connection, "SELECT SEQ_RL_AUDITORIA.NEXTVAL FROM DUAL");
        await using (var insertForeign = connection.CreateCommand())
        {
            insertForeign.BindByName = true;
            insertForeign.CommandText = @"INSERT INTO RL_AUDITORIA
                (AUD_ID,AUD_TABLA,AUD_REGISTRO_ID,AUD_ACCION,AUD_DATOS_ANT,AUD_DATOS_NVO,AUD_USR_ID,AUD_MODULO)
                VALUES(:id,'RL_MR_CATALOGOS','919191','DELETE',:before,:after,1001,'MatricesRiesgos')";
            insertForeign.Parameters.Add(new OracleParameter("id", foreignAuditId));
            insertForeign.Parameters.Add(new OracleParameter("before", Oracle.ManagedDataAccess.Client.OracleDbType.Clob)
                { Value = "{\"evento\":\"DELETE_DRAFT\",\"id\":919191,\"codigo\":\"CAT_I65_A05_FOREIGN\",\"version\":9,\"estado\":\"DRAFT\",\"activo\":false}" });
            insertForeign.Parameters.Add(new OracleParameter("after", Oracle.ManagedDataAccess.Client.OracleDbType.Clob)
                { Value = "{\"evento\":\"CATALOG_DRAFT_DELETED\",\"detalle\":{\"evento\":\"DELETE_DRAFT\",\"id\":919191,\"codigo\":\"CAT_I65_A05_FOREIGN\",\"version\":9}}" });
            await insertForeign.ExecuteNonQueryAsync();
        }
        try
        {
            long unrelatedId = JsonSerializer.Deserialize<long>(await (await SendCatalogoJsonAsync(http, HttpMethod.Post,
                "/api/catalogos/matrices", new RL.API.Features.Catalogos.Contracts.CrearCatalogoMatricesDto("CAT_I65_A05_CROSS", "Reserva ajena", "CAPTURA"),
                1001, SystemRoles.Administrador)).Content.ReadAsStringAsync(), WebJson);
            Assert.Equal(1, await ScalarIntAsync(connection, "SELECT CAT_VERSION FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", unrelatedId)));
        }
        finally
        {
            await ExecuteAsync(connection, "DELETE FROM RL_AUDITORIA WHERE AUD_ID=:id", ("id", foreignAuditId));
        }

        using HttpResponseMessage recovered = await SendCatalogoJsonAsync(http, HttpMethod.Post, "/api/catalogos/matrices",
            new RL.API.Features.Catalogos.Contracts.CrearCatalogoMatricesDto(code, "Recuperación tras fixture", "CAPTURA"),
            1001, SystemRoles.Administrador);
        Assert.Equal(HttpStatusCode.OK, recovered.StatusCode);
        long recoveredId = JsonSerializer.Deserialize<long>(await recovered.Content.ReadAsStringAsync(), WebJson);
        CatalogLibraryDto recoveredDraft = Assert.Single((await ReadCatalogInventoryAsync(http, true, 1001)).Where(item => item.Id == recoveredId));
        Assert.Equal(HttpStatusCode.OK, (await SendCatalogoJsonAsync(http, HttpMethod.Post,
            $"/api/catalogos/matrices/{recoveredId}/eliminar-borrador",
            new RL.API.Features.Catalogos.Contracts.CatalogoAprobacionDto("Limpiar fixture de recuperación", null, recoveredDraft.Version, recoveredDraft.RevisionToken),
            1001, SystemRoles.Administrador)).StatusCode);
    }

    private static async Task PublishFormulaVersionAsync(HttpClient http, FormulaVersionDto version)
    {
        Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Patch, $"/api/matrices-riesgos/configuracion-calculo/formula-versiones/{version.Id}/estado", new CambiarEstadoConfiguracionDto { Estado = "IN_REVIEW", VersionRow = version.VersionRow }, 1002, SystemRoles.Administrador)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Patch, $"/api/matrices-riesgos/configuracion-calculo/formula-versiones/{version.Id}/estado", new CambiarEstadoConfiguracionDto { Estado = "APPROVED", VersionRow = version.VersionRow + 1 }, 1003, SystemRoles.Administrador)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Post, $"/api/matrices-riesgos/configuracion-calculo/recursos/FORMULA/{version.Id}/publicar", new PublicarRecursoCalculoDto { HashEsperado = version.Hash, VersionRow = version.VersionRow + 2, Motivo = "A05 publicación sintética", Dependencias = [] }, 1004, SystemRoles.Administrador)).StatusCode);
    }

    private static async Task PublishFunctionVersionAsync(HttpClient http, FuncionVersionDto version)
    {
        Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Patch, $"/api/matrices-riesgos/configuracion-calculo/funcion-versiones/{version.Id}/estado", new CambiarEstadoConfiguracionDto { Estado = "IN_REVIEW", VersionRow = version.VersionRow }, 1002, SystemRoles.Administrador)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Patch, $"/api/matrices-riesgos/configuracion-calculo/funcion-versiones/{version.Id}/estado", new CambiarEstadoConfiguracionDto { Estado = "APPROVED", VersionRow = version.VersionRow + 1 }, 1003, SystemRoles.Administrador)).StatusCode);
        var dependencies = await ReadDataAsync<List<DependenciaRecursoCalculoDto>>(await SendAsync(http, HttpMethod.Get,
            "/api/matrices-riesgos/configuracion-calculo/recursos/dependencias-publicables", 1004, SystemRoles.Administrador));
        DependenciaRecursoCalculoDto lookup = Assert.Single(dependencies, d => d.Tipo == "FUNCTION" && d.Codigo == "LOOKUP");
        DependenciaRecursoCalculoDto catalog = Assert.Single(dependencies, d => d.Tipo == "CATALOG" && d.Codigo == "CAT_EFECTIVIDAD_NIVEL");
        Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Post, $"/api/matrices-riesgos/configuracion-calculo/recursos/FUNCTION/{version.Id}/publicar", new PublicarRecursoCalculoDto { HashEsperado = version.Hash, VersionRow = version.VersionRow + 2, Motivo = "A05 publicación sintética", Dependencias = [lookup, catalog] }, 1004, SystemRoles.Administrador)).StatusCode);
    }

    private static async Task PublishParameterVersionAsync(HttpClient http, ParametroVersionDto version)
    {
        Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Patch, $"/api/matrices-riesgos/configuracion-calculo/parametro-versiones/{version.Id}/estado", new CambiarEstadoConfiguracionDto { Estado = "IN_REVIEW", VersionRow = version.VersionRow }, 1002, SystemRoles.Administrador)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Patch, $"/api/matrices-riesgos/configuracion-calculo/parametro-versiones/{version.Id}/estado", new CambiarEstadoConfiguracionDto { Estado = "APPROVED", VersionRow = version.VersionRow + 1 }, 1003, SystemRoles.Administrador)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Post, $"/api/matrices-riesgos/configuracion-calculo/recursos/PARAMETER/{version.Id}/publicar", new PublicarRecursoCalculoDto { HashEsperado = version.Hash, VersionRow = version.VersionRow + 2, Motivo = "A05 publicación sintética", Dependencias = [] }, 1004, SystemRoles.Administrador)).StatusCode);
    }

    private static CrearFuncionVersionDto functionV1ToCreateDto() => new()
    {
        Tipo = "COMPOSITE", TipoResultado = "DECIMAL", DefinicionDsl = "LOOKUP(\"CAT_EFECTIVIDAD_NIVEL\", ESCALA, \"NUMBER\")", MinArity = 1, MaxArity = 1,
        Argumentos = [new FuncionArgumentoGuardarDto { Posicion = 1, Codigo = "ESCALA", Nombre = "Escala", Tipo = "TEXT", Requerido = true }]
    };

    private static async Task<FormulaVersionDto> CreateFormulaDraftAsync(HttpClient http, string code, string expression)
    {
        HttpResponseMessage response = await SendJsonAsync(http, HttpMethod.Post, "/api/matrices-riesgos/configuracion-calculo/formulas", new CrearFormulaDto { Codigo = code, Nombre = code, VersionInicial = new CrearFormulaVersionDto { Expresion = expression, TipoResultado = "DECIMAL" } }, 1001, SystemRoles.Administrador);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        long id = await ReadDataAsync<long>(response);
        return Assert.Single(await ReadDataAsync<List<FormulaVersionDto>>(await SendAsync(http, HttpMethod.Get, $"/api/matrices-riesgos/configuracion-calculo/formulas/{id}/versiones", 1001, SystemRoles.Administrador)));
    }

    private static async Task<FuncionVersionDto> CreateFunctionDraftAsync(HttpClient http, string code)
    {
        HttpResponseMessage response = await SendJsonAsync(http, HttpMethod.Post, "/api/matrices-riesgos/configuracion-calculo/funciones", new CrearFuncionDto { Codigo = code, Nombre = code, Categoria = "CONTROL", VersionInicial = functionV1ToCreateDto() }, 1001, SystemRoles.Administrador);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        long id = await ReadDataAsync<long>(response);
        FuncionVersionDto result = Assert.Single(await ReadDataAsync<List<FuncionVersionDto>>(await SendAsync(http, HttpMethod.Get, $"/api/matrices-riesgos/configuracion-calculo/funciones/{id}/versiones", 1001, SystemRoles.Administrador)));
        return result;
    }

    private static async Task<ParametroVersionDto> CreateParameterDraftAsync(HttpClient http, string code, decimal value)
    {
        HttpResponseMessage response = await SendJsonAsync(http, HttpMethod.Post, "/api/matrices-riesgos/configuracion-calculo/parametros", new CrearParametroDto { Codigo = code, Nombre = code, VersionInicial = new CrearParametroVersionDto { Tipo = "DECIMAL", ValorDecimal = value } }, 1001, SystemRoles.Administrador);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        long id = await ReadDataAsync<long>(response);
        return Assert.Single(await ReadDataAsync<List<ParametroVersionDto>>(await SendAsync(http, HttpMethod.Get, $"/api/matrices-riesgos/configuracion-calculo/parametros/{id}/versiones", 1001, SystemRoles.Administrador)));
    }

    private static async Task VerifyDraftDiscardPhysicalAsync(HttpClient http, OracleConnection connection, AuditFailureToggle auditToggle)
    {
        // Module authorization permits ordinary draft lifecycle; state, dependencies,
        // immutable hash and institutional audit remain enforced.
        HttpResponseMessage formulaCreate = await SendJsonAsync(http, HttpMethod.Post, "/api/matrices-riesgos/configuracion-calculo/formulas",
            new CrearFormulaDto
            {
                Codigo = "F_I65_DISCARD",
                Nombre = "Fórmula descarte físico",
                VersionInicial = new CrearFormulaVersionDto { Expresion = "1+1", TipoResultado = "DECIMAL" }
            }, 1001, SystemRoles.Administrador);
        Assert.Equal(HttpStatusCode.OK, formulaCreate.StatusCode);
        long formulaId = await ReadDataAsync<long>(formulaCreate);
        FormulaVersionDto formulaVersion = Assert.Single(await ReadDataAsync<List<FormulaVersionDto>>(
            await SendAsync(http, HttpMethod.Get, $"/api/matrices-riesgos/configuracion-calculo/formulas/{formulaId}/versiones", 1001, SystemRoles.Administrador)));
        string formulaHash = await ScalarTextAsync(connection, "SELECT FOV_HASH FROM RL_MR_FORMULA_VERSIONES WHERE FOV_ID=:id", ("id", formulaVersion.Id));
        Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Post,
            $"/api/matrices-riesgos/configuracion-calculo/formula-versiones/{formulaVersion.Id}/descartar",
            new CambiarEstadoConfiguracionDto { Estado = "ARCHIVED", VersionRow = formulaVersion.VersionRow }, 1005, "Analista")).StatusCode);
        Assert.Equal("ARCHIVED", await ScalarTextAsync(connection, "SELECT FOV_ESTADO FROM RL_MR_FORMULA_VERSIONES WHERE FOV_ID=:id", ("id", formulaVersion.Id)));
        Assert.Equal(formulaVersion.VersionRow + 1, await ScalarIntAsync(connection, "SELECT FOV_VERSION_ROW FROM RL_MR_FORMULA_VERSIONES WHERE FOV_ID=:id", ("id", formulaVersion.Id)));
        Assert.Equal(formulaHash, await ScalarTextAsync(connection, "SELECT FOV_HASH FROM RL_MR_FORMULA_VERSIONES WHERE FOV_ID=:id", ("id", formulaVersion.Id)));
        await AssertDiscardAuditAsync(connection, "RL_MR_FORMULA_VERSIONES", formulaVersion.Id);

        // Function: distinct resource contract and durable audit event.
        HttpResponseMessage functionCreate = await SendJsonAsync(http, HttpMethod.Post, "/api/matrices-riesgos/configuracion-calculo/funciones",
            new CrearFuncionDto
            {
                Codigo = "FN_I65_DISCARD",
                Nombre = "Función descarte físico",
                Categoria = "CONTROL",
                VersionInicial = new CrearFuncionVersionDto
                {
                    Tipo = "COMPOSITE",
                    TipoResultado = "DECIMAL",
                    DefinicionDsl = "LOOKUP(\"CAT_EFECTIVIDAD_NIVEL\", ESCALA, \"NUMBER\")",
                    MinArity = 1,
                    MaxArity = 1,
                    Argumentos = [new FuncionArgumentoGuardarDto { Posicion = 1, Codigo = "ESCALA", Nombre = "Escala", Tipo = "TEXT", Requerido = true }]
                }
            }, 1001, SystemRoles.Administrador);
        Assert.Equal(HttpStatusCode.OK, functionCreate.StatusCode);
        long functionId = await ReadDataAsync<long>(functionCreate);
        FuncionVersionDto functionVersion = Assert.Single(await ReadDataAsync<List<FuncionVersionDto>>(
            await SendAsync(http, HttpMethod.Get, $"/api/matrices-riesgos/configuracion-calculo/funciones/{functionId}/versiones", 1001, SystemRoles.Administrador)));
        string functionHash = await ScalarTextAsync(connection, "SELECT FUV_HASH FROM RL_MR_FUNCION_VERSIONES WHERE FUV_ID=:id", ("id", functionVersion.Id));
        Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Post,
            $"/api/matrices-riesgos/configuracion-calculo/funcion-versiones/{functionVersion.Id}/descartar",
            new CambiarEstadoConfiguracionDto { Estado = "ARCHIVED", VersionRow = functionVersion.VersionRow }, 1005, "Analista")).StatusCode);
        Assert.Equal("ARCHIVED", await ScalarTextAsync(connection, "SELECT FUV_ESTADO FROM RL_MR_FUNCION_VERSIONES WHERE FUV_ID=:id", ("id", functionVersion.Id)));
        Assert.Equal(functionHash, await ScalarTextAsync(connection, "SELECT FUV_HASH FROM RL_MR_FUNCION_VERSIONES WHERE FUV_ID=:id", ("id", functionVersion.Id)));
        await AssertDiscardAuditAsync(connection, "RL_MR_FUNCION_VERSIONES", functionVersion.Id);

        // Parameter: preserve the value/hash while archiving the draft atomically.
        HttpResponseMessage parameterCreate = await SendJsonAsync(http, HttpMethod.Post, "/api/matrices-riesgos/configuracion-calculo/parametros",
            new CrearParametroDto
            {
                Codigo = "P_I65_DISCARD",
                Nombre = "Parámetro descarte físico",
                VersionInicial = new CrearParametroVersionDto { Tipo = "DECIMAL", ValorDecimal = 0.75m }
            }, 1001, SystemRoles.Administrador);
        Assert.Equal(HttpStatusCode.OK, parameterCreate.StatusCode);
        long parameterId = await ReadDataAsync<long>(parameterCreate);
        ParametroVersionDto parameterVersion = Assert.Single(await ReadDataAsync<List<ParametroVersionDto>>(
            await SendAsync(http, HttpMethod.Get, $"/api/matrices-riesgos/configuracion-calculo/parametros/{parameterId}/versiones", 1001, SystemRoles.Administrador)));
        string parameterHash = await ScalarTextAsync(connection, "SELECT PAV_HASH FROM RL_MR_PARAMETRO_VERSIONES WHERE PAV_ID=:id", ("id", parameterVersion.Id));
        Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(http, HttpMethod.Post,
            $"/api/matrices-riesgos/configuracion-calculo/parametro-versiones/{parameterVersion.Id}/descartar",
            new CambiarEstadoConfiguracionDto { Estado = "ARCHIVED", VersionRow = parameterVersion.VersionRow }, 1005, "Analista")).StatusCode);
        Assert.Equal("ARCHIVED", await ScalarTextAsync(connection, "SELECT PAV_ESTADO FROM RL_MR_PARAMETRO_VERSIONES WHERE PAV_ID=:id", ("id", parameterVersion.Id)));
        Assert.Equal(parameterHash, await ScalarTextAsync(connection, "SELECT PAV_HASH FROM RL_MR_PARAMETRO_VERSIONES WHERE PAV_ID=:id", ("id", parameterVersion.Id)));
        Assert.Equal("0.75", await ScalarTextAsync(connection, "SELECT TO_CHAR(PAV_VALOR_DECIMAL,'FM9999999990D00','NLS_NUMERIC_CHARACTERS=''.,''') FROM RL_MR_PARAMETRO_VERSIONES WHERE PAV_ID=:id", ("id", parameterVersion.Id)));
        await AssertDiscardAuditAsync(connection, "RL_MR_PARAMETRO_VERSIONES", parameterVersion.Id);

        // Catalog: the shared retirement endpoint still records UPDATE + DISCARD_DRAFT,
        // keeps the draft identity and preserves its element without creating a revision.
        HttpResponseMessage catalogCreate = await SendCatalogoJsonAsync(http, HttpMethod.Post, "/api/catalogos/matrices",
            new RL.API.Features.Catalogos.Contracts.CrearCatalogoMatricesDto("CAT_I65_DISCARD", "Catálogo descarte físico", "CAPTURA"),
            1001, SystemRoles.Administrador);
        Assert.Equal(HttpStatusCode.OK, catalogCreate.StatusCode);
        long catalogId = JsonSerializer.Deserialize<long>(await catalogCreate.Content.ReadAsStringAsync(), WebJson);
        HttpResponseMessage elementCreate = await SendCatalogoJsonAsync(http, HttpMethod.Post, $"/api/catalogos/matrices/{catalogId}/elementos",
            new RL.API.Features.Catalogos.Contracts.CrearElementoCatalogoMatricesDto("KEEP", "Conservar", 1),
            1001, SystemRoles.Administrador);
        Assert.Equal(HttpStatusCode.OK, elementCreate.StatusCode);
        long elementId = JsonSerializer.Deserialize<long>(await elementCreate.Content.ReadAsStringAsync(), WebJson);
        Assert.Equal(HttpStatusCode.OK, (await SendCatalogoJsonAsync(http, HttpMethod.Post, $"/api/catalogos/matrices/{catalogId}/retirar",
            new RL.API.Features.Catalogos.Contracts.CatalogoAprobacionDto("Descartar borrador con módulo asignado", "DISCARD_DRAFT"), 1005, "Analista")).StatusCode);
        Assert.Equal("RETIRED", await ScalarTextAsync(connection, "SELECT CAT_ESTADO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", catalogId)));
        Assert.Equal(0, await ScalarIntAsync(connection, "SELECT CAT_ACTIVO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", catalogId)));
        Assert.Equal(1, await ScalarIntAsync(connection, "SELECT COUNT(*) FROM RL_MR_ELEMENTOS_CATALOGO WHERE ELE_ID=:id", ("id", elementId)));
        Assert.Equal(0, await ScalarIntAsync(connection, "SELECT COUNT(*) FROM RL_MR_CATALOGOS_REVISIONES WHERE CREV_CATALOGO_ID=:id", ("id", catalogId)));
        await AssertDiscardAuditAsync(connection, "RL_MR_CATALOGOS", catalogId);

        // Rollback: an audit failure must leave the DRAFT and its row version untouched.
        HttpResponseMessage rollbackCreate = await SendJsonAsync(http, HttpMethod.Post, "/api/matrices-riesgos/configuracion-calculo/parametros",
            new CrearParametroDto
            {
                Codigo = "P_I65_DISCARD_RB",
                Nombre = "Parámetro descarte rollback",
                VersionInicial = new CrearParametroVersionDto { Tipo = "DECIMAL", ValorDecimal = 0.90m }
            }, 1001, SystemRoles.Administrador);
        Assert.Equal(HttpStatusCode.OK, rollbackCreate.StatusCode);
        long rollbackParameterId = await ReadDataAsync<long>(rollbackCreate);
        ParametroVersionDto rollbackVersion = Assert.Single(await ReadDataAsync<List<ParametroVersionDto>>(
            await SendAsync(http, HttpMethod.Get, $"/api/matrices-riesgos/configuracion-calculo/parametros/{rollbackParameterId}/versiones", 1001, SystemRoles.Administrador)));
        auditToggle.FailNextSharedWrite = true;
        HttpResponseMessage rollbackDiscard = await SendJsonAsync(http, HttpMethod.Post,
            $"/api/matrices-riesgos/configuracion-calculo/parametro-versiones/{rollbackVersion.Id}/descartar",
            new CambiarEstadoConfiguracionDto { Estado = "ARCHIVED", VersionRow = rollbackVersion.VersionRow }, 1001, SystemRoles.Administrador);
        Assert.False(rollbackDiscard.IsSuccessStatusCode);
        Assert.Equal("DRAFT", await ScalarTextAsync(connection, "SELECT PAV_ESTADO FROM RL_MR_PARAMETRO_VERSIONES WHERE PAV_ID=:id", ("id", rollbackVersion.Id)));
        Assert.Equal(rollbackVersion.VersionRow, await ScalarIntAsync(connection, "SELECT PAV_VERSION_ROW FROM RL_MR_PARAMETRO_VERSIONES WHERE PAV_ID=:id", ("id", rollbackVersion.Id)));
        Assert.Equal(0, await ScalarIntAsync(connection, "SELECT COUNT(*) FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_PARAMETRO_VERSIONES' AND AUD_REGISTRO_ID=:id AND AUD_ACCION='UPDATE' AND DBMS_LOB.INSTR(AUD_DATOS_NVO,:evento)>0", ("id", rollbackVersion.Id.ToString(CultureInfo.InvariantCulture)), ("evento", "DISCARD_DRAFT")));

        // Concurrency: the row lock permits exactly one logical discard and one audit.
        HttpResponseMessage concurrentCreate = await SendJsonAsync(http, HttpMethod.Post, "/api/matrices-riesgos/configuracion-calculo/formulas",
            new CrearFormulaDto
            {
                Codigo = "F_I65_DISCARD_CONC",
                Nombre = "Fórmula descarte concurrente",
                VersionInicial = new CrearFormulaVersionDto { Expresion = "2+2", TipoResultado = "DECIMAL" }
            }, 1001, SystemRoles.Administrador);
        Assert.Equal(HttpStatusCode.OK, concurrentCreate.StatusCode);
        long concurrentFormulaId = await ReadDataAsync<long>(concurrentCreate);
        FormulaVersionDto concurrentVersion = Assert.Single(await ReadDataAsync<List<FormulaVersionDto>>(
            await SendAsync(http, HttpMethod.Get, $"/api/matrices-riesgos/configuracion-calculo/formulas/{concurrentFormulaId}/versiones", 1001, SystemRoles.Administrador)));
        HttpResponseMessage[] concurrentDiscard = await Task.WhenAll(
            SendJsonAsync(http, HttpMethod.Post, $"/api/matrices-riesgos/configuracion-calculo/formula-versiones/{concurrentVersion.Id}/descartar",
                new CambiarEstadoConfiguracionDto { Estado = "ARCHIVED", VersionRow = concurrentVersion.VersionRow }, 1001, SystemRoles.Administrador),
            SendJsonAsync(http, HttpMethod.Post, $"/api/matrices-riesgos/configuracion-calculo/formula-versiones/{concurrentVersion.Id}/descartar",
                new CambiarEstadoConfiguracionDto { Estado = "ARCHIVED", VersionRow = concurrentVersion.VersionRow }, 1001, SystemRoles.Administrador));
        Assert.Equal(1, concurrentDiscard.Count(response => response.StatusCode == HttpStatusCode.OK));
        Assert.Equal(1, concurrentDiscard.Count(response => response.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal("ARCHIVED", await ScalarTextAsync(connection, "SELECT FOV_ESTADO FROM RL_MR_FORMULA_VERSIONES WHERE FOV_ID=:id", ("id", concurrentVersion.Id)));
        Assert.Equal(1, await ScalarIntAsync(connection, "SELECT COUNT(*) FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_FORMULA_VERSIONES' AND AUD_REGISTRO_ID=:id AND AUD_ACCION='UPDATE' AND DBMS_LOB.INSTR(AUD_DATOS_NVO,:evento)>0", ("id", concurrentVersion.Id.ToString(CultureInfo.InvariantCulture)), ("evento", "DISCARD_DRAFT")));
        foreach (HttpResponseMessage response in concurrentDiscard) response.Dispose();
    }

    private static async Task AssertDiscardAuditAsync(OracleConnection connection, string table, long id)
    {
        string recordId = id.ToString(CultureInfo.InvariantCulture);
        Assert.Equal(1, await ScalarIntAsync(connection,
            "SELECT COUNT(*) FROM RL_AUDITORIA WHERE AUD_TABLA=:tableName AND AUD_REGISTRO_ID=:recordId AND AUD_ACCION='UPDATE' AND DBMS_LOB.INSTR(AUD_DATOS_NVO,:evento)>0",
            ("tableName", table), ("recordId", recordId), ("evento", "DISCARD_DRAFT")));
        string payload = await ScalarTextAsync(connection,
            "SELECT AUD_DATOS_NVO FROM (SELECT AUD_DATOS_NVO FROM RL_AUDITORIA WHERE AUD_TABLA=:tableName AND AUD_REGISTRO_ID=:recordId AND AUD_ACCION='UPDATE' ORDER BY AUD_ID DESC) WHERE ROWNUM=1",
            ("tableName", table), ("recordId", recordId));
        using JsonDocument document = JsonDocument.Parse(payload);
        Assert.Equal("DISCARD_DRAFT", document.RootElement.GetProperty("evento").GetString());
    }

    private static void AssertOracleErrorCode(OracleException ex, int expectedNumber, string context)
    {
        Assert.True(
            ex.Number == expectedNumber,
            $"{context}: expected ORA-{expectedNumber:D5} but got {FormatOracleException(ex)}");
    }

    private static string FormatOracleException(OracleException ex)
    {
        var sb = new StringBuilder();
        sb.Append(CultureInfo.InvariantCulture, $"ORA-{ex.Number:D5}: {ex.Message}");
        if (ex.Errors is { Count: > 0 })
        {
            sb.Append(" | Errors=[");
            for (int i = 0; i < ex.Errors.Count; i++)
            {
                OracleError err = ex.Errors[i];
                if (i > 0) sb.Append("; ");
                sb.Append(CultureInfo.InvariantCulture, $"#{i}: ORA-{err.Number:D5} ({err.Procedure}) {err.Message}");
            }
            sb.Append(']');
        }
        return sb.ToString();
    }

    private static async Task<Dictionary<string, long>> SeedAuxiliaryCatalogsBasePersistedAsync(OracleConnection conn)
    {
        var ids = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        await using (var cmd = new OracleCommand("SELECT CAT_CODIGO, CAT_ID FROM RL_MR_CATALOGOS WHERE CAT_ACTIVO = 1", conn))
        await using (var reader = await cmd.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
                ids[reader.GetString(0)] = reader.GetInt64(1);
        }

        async Task SeedOne(string code, string name, (string Code, string Value, int Order)[] elements, string? rolSemantico = null)
        {
            long catId = await ScalarLongAsync(conn, "SELECT SEQ_RL_MR_CATALOGOS.NEXTVAL FROM DUAL");
            long revId = await ScalarLongAsync(conn, "SELECT SEQ_RL_MR_CAT_REVISIONES.NEXTVAL FROM DUAL");
            ids[code] = catId;
            var obj = new JsonObject
            {
                ["codigo"] = code,
                ["nombre"] = name,
                ["activo"] = true,
                ["elementos"] = new JsonArray(elements.Select(e => (JsonNode)new JsonObject
                {
                    ["codigo"] = e.Code,
                    ["valor"] = e.Value,
                    ["orden"] = e.Order,
                    ["activo"] = true
                }).ToArray())
            };
            if (!string.IsNullOrWhiteSpace(rolSemantico))
                obj["metadatosOriginales"] = new JsonObject { ["rolSemantico"] = rolSemantico };

            string json = obj.ToJsonString();
            string hash = ComputeNodeSha256(json);

            await ExecuteAsync(conn, "INSERT INTO RL_MR_CATALOGOS(CAT_ID,CAT_CODIGO,CAT_NOMBRE,CAT_ACTIVO) VALUES(:id,:code,:name,1)",
                ("id", catId), ("code", code), ("name", name));
            foreach (var e in elements)
            {
                long eleId = await ScalarLongAsync(conn, "SELECT SEQ_RL_MR_ELEMENTOS.NEXTVAL FROM DUAL");
                await ExecuteAsync(conn,
                    "INSERT INTO RL_MR_ELEMENTOS_CATALOGO(ELE_ID,ELE_CATALOGO_ID,ELE_CODIGO,ELE_VALOR,ELE_ORDEN,ELE_ACTIVO) VALUES(:eleId,:catId,:code,:val,:ord,1)",
                    ("eleId", eleId), ("catId", catId), ("code", e.Code), ("val", e.Value), ("ord", e.Order));
            }
            await ExecuteAsync(conn, "INSERT INTO RL_MR_CATALOGOS_REVISIONES(CREV_ID,CREV_CATALOGO_ID,CREV_VERSION,CREV_HASH,CREV_SNAPSHOT_JSON,CREV_USR_ID) VALUES(:revId,:catId,1,:hash,:json,1001)",
                ("revId", revId), ("catId", catId), ("hash", hash), ("json", json));
        }

        // Capture catalog: must be excluded from calculation candidates by role!
        await SeedOne("MR_AREA_RESPONSABLE", "Área Responsable", [("G1", "Gerencia Riesgos", 1)], rolSemantico: "CAPTURA");
        // Draft calculation catalog: will be excluded once Governed mode is enabled.
        await SeedOne("CAT_DRAFT_CALC", "Catálogo Borrador Cálculo", [("A", "1", 1)]);

        await ExecuteAsync(conn, "COMMIT");
        return ids;
    }

    private static async Task UpgradeCatalogsToGovernedAsync(OracleConnection conn, Dictionary<string, long> ids)
    {
        await ExecuteAsync(conn, @"ALTER TABLE RL_MR_CATALOGOS ADD (
            CAT_VERSION NUMBER(10) DEFAULT 1 NOT NULL,
            CAT_HASH VARCHAR2(64),
            CAT_ROL_SEMANTICO VARCHAR2(80),
            CAT_CREADOR_ID NUMBER(10),
            CAT_APROBADOR_ID NUMBER(10),
            CAT_FECHA_APROBACION DATE,
            CAT_COMENTARIO_APROBACION VARCHAR2(500)
        )");
        await ExecuteAsync(conn, @"UPDATE RL_MR_CATALOGOS c
            SET CAT_HASH=(SELECT r.CREV_HASH FROM RL_MR_CATALOGOS_REVISIONES r WHERE r.CREV_CATALOGO_ID=c.CAT_ID AND r.CREV_VERSION=1),
                CAT_ROL_SEMANTICO='CALCULO',
                CAT_ESTADO='APPROVED',
                CAT_CREADOR_ID=1001,
                CAT_APROBADOR_ID=1003,
                CAT_FECHA_APROBACION=SYSDATE");
        await ExecuteAsync(conn, "UPDATE RL_MR_CATALOGOS SET CAT_ROL_SEMANTICO='CAPTURA' WHERE CAT_ID=:id", ("id", ids["MR_AREA_RESPONSABLE"]));
        await ExecuteAsync(conn, "UPDATE RL_MR_CATALOGOS SET CAT_ESTADO='DRAFT' WHERE CAT_ID=:id", ("id", ids["CAT_DRAFT_CALC"]));
        await ExecuteAsync(conn, "COMMIT");
    }

    private static async Task<DependenciaRecursoCalculoDto> AddCatalogRevision2Async(OracleConnection conn, long catalogId)
    {
        string physicalName = await ScalarTextAsync(conn, "SELECT CAT_NOMBRE FROM RL_MR_CATALOGOS WHERE CAT_ID=:catId", ("catId", catalogId));
        string[] scales = ["Inexistente", "Inefectivo", "Razonable", "Parcialmente Efectivo", "Moderado", "Alta Efectividad"];
        string[] levelsV2 = ["0", "1", "2", "3", "4", "6"];
        var obj = new JsonObject
        {
            ["codigo"] = "CAT_EFECTIVIDAD_NIVEL",
            ["nombre"] = physicalName,
            ["activo"] = true,
            ["elementos"] = new JsonArray(scales.Select((s, i) => (JsonNode)new JsonObject
            {
                ["codigo"] = s,
                ["valor"] = levelsV2[i],
                ["orden"] = i + 1,
                ["activo"] = true
            }).ToArray()),
            ["metadatosOriginales"] = new JsonObject
            {
                ["rolSemantico"] = "CALCULO"
            }
        };
        string json = obj.ToJsonString();
        string hash = ComputeNodeSha256(json);
        const long rev2Id = 2002;
        await ExecuteAsync(conn, "INSERT INTO RL_MR_CATALOGOS_REVISIONES(CREV_ID,CREV_CATALOGO_ID,CREV_VERSION,CREV_HASH,CREV_SNAPSHOT_JSON,CREV_USR_ID) VALUES(:revId,:catId,2,:hash,:json,1001)",
            ("revId", rev2Id), ("catId", catalogId), ("hash", hash), ("json", json));
        await ExecuteAsync(conn, "UPDATE RL_MR_ELEMENTOS_CATALOGO SET ELE_VALOR='6' WHERE ELE_CATALOGO_ID=:catId AND ELE_CODIGO='Alta Efectividad' AND ELE_ACTIVO=1",
            ("catId", catalogId));
        await ExecuteAsync(conn, "UPDATE RL_MR_CATALOGOS SET CAT_VERSION=2, CAT_HASH=:hash WHERE CAT_ID=:catId",
            ("hash", hash), ("catId", catalogId));
        await ExecuteAsync(conn, "COMMIT");

        var runtime = new CatalogSnapshot("CAT_EFECTIVIDAD_NIVEL", true,
            scales.Select((s, i) => new CatalogElement(i + 1, s, levelsV2[i], i + 1, true)).ToArray());
        return new DependenciaRecursoCalculoDto
        {
            Tipo = "CATALOG", Codigo = "CAT_EFECTIVIDAD_NIVEL", VersionId = catalogId, Version = 2,
            Hash = hash, RevisionCatalogoId = rev2Id, RuntimeHash = CatalogSnapshotHasher.Compute(runtime)
        };
    }

    private static async Task<WebApplication> CreateApiHostAsync(string connectionString, AuditFailureToggle auditToggle)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseKestrel().UseUrls("http://127.0.0.1:0");
        builder.Services.AddAuthentication("Issue65TestAuth")
            .AddScheme<AuthenticationSchemeOptions, HeaderTestAuthHandler>("Issue65TestAuth", _ => { });
        builder.Services.AddAuthorization();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddSingleton<ICurrentUserAuthorizationStore, Issue65CurrentAuthorizationStore>();
        builder.Services.AddControllers().AddNewtonsoftJson().AddApplicationPart(typeof(CalculoConfiguracionController).Assembly);
        builder.Services.AddSingleton(new OracleDbContext(BoundedPool(connectionString)));
        builder.Services.AddSingleton(auditToggle);
        builder.Services.AddScoped<AuditoriaRepository>();
        builder.Services.AddScoped<IAuditoriaRepository>(sp =>
            new ToggleableAuditoriaRepository(sp.GetRequiredService<AuditoriaRepository>(), sp.GetRequiredService<AuditFailureToggle>()));
        builder.Services.AddScoped<ICalculoConfiguracionRepository, CalculoConfiguracionRepository>();
        builder.Services.AddScoped<ICalculoConfiguracionService, CalculoConfiguracionService>();
        builder.Services.AddScoped<RL.API.Features.Catalogos.Persistence.ICatalogoRepository, RL.API.Features.Catalogos.Persistence.CatalogoRepository>();
        builder.Services.AddScoped<RL.API.Features.Catalogos.Application.ICatalogoService, RL.API.Features.Catalogos.Application.CatalogoService>();
        builder.Services.AddScoped<DbDrivenCalculationRuntimeFactory>();
        builder.Services.AddScoped<IMatricesRiesgosRepository, MatricesRiesgosRepository>();
        builder.Services.AddScoped<IMatricesRiesgosMitigacionRepository, MatricesRiesgosMitigacionRepository>();
        builder.Services.AddScoped<IMatricesRiesgoService, MatricesRiesgoService>();
        builder.Services.AddScoped<IFormularioValidador, FormularioValidador>();
        builder.Services.AddScoped<VersionedCalculationRuntimeService>();
        builder.Services.AddScoped<IMatricesRiesgosAppService, MatricesRiesgosAppService>();

        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();
        return app;
    }

    private static string ResolveAddress(WebApplication app)
    {
        var feature = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()
            ?? throw new InvalidOperationException("No server addresses feature available.");
        return feature.Addresses.First();
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient http, HttpMethod method, string path, long userId, string role)
    {
        using var req = new HttpRequestMessage(method, path);
        req.Headers.Add("X-Test-UserId", userId.ToString(CultureInfo.InvariantCulture));
        req.Headers.Add("X-Test-Role", role);
        req.Headers.Add("X-Test-Modulos", "10");
        return await http.SendAsync(req);
    }

    private static async Task<HttpResponseMessage> SendJsonAsync<T>(HttpClient http, HttpMethod method, string path, T payload, long userId, string role)
    {
        using var req = new HttpRequestMessage(method, path) { Content = JsonContent.Create(payload) };
        req.Headers.Add("X-Test-UserId", userId.ToString(CultureInfo.InvariantCulture));
        req.Headers.Add("X-Test-Role", role);
        req.Headers.Add("X-Test-Modulos", "10");
        return await http.SendAsync(req);
    }

    private static async Task<HttpResponseMessage> SendCatalogoAsync(HttpClient http, HttpMethod method, string path, long userId, string role, string modulos = "2,10")
    {
        using var req = new HttpRequestMessage(method, path);
        req.Headers.Add("X-Test-UserId", userId.ToString(CultureInfo.InvariantCulture));
        req.Headers.Add("X-Test-Role", role);
        req.Headers.Add("X-Test-Modulos", modulos);
        return await http.SendAsync(req);
    }

    private static async Task<HttpResponseMessage> SendCatalogoJsonAsync<T>(HttpClient http, HttpMethod method, string path, T payload, long userId, string role, string modulos = "2,10")
    {
        using var req = new HttpRequestMessage(method, path) { Content = JsonContent.Create(payload) };
        req.Headers.Add("X-Test-UserId", userId.ToString(CultureInfo.InvariantCulture));
        req.Headers.Add("X-Test-Role", role);
        req.Headers.Add("X-Test-Modulos", modulos);
        return await http.SendAsync(req);
    }

    private async Task VerifyDbaGovernanceScripts67To70FromTrueBasePersistedOnXeAsync(OracleConnection schemaConn, string connectionString, long governedNivelId)
    {
        // Confirm genuine BasePersisted (0/8 governance columns) before DBA transition.
        Assert.Equal(CatalogLibrarySchemaState.BasePersisted, await CatalogWorkflowSchema.InspectAsync(schemaConn));

        // Seed two case-variant inactive legacy rows (prue / PRUE) matching institutional Oracle data.
        long inactive1 = await ScalarLongAsync(schemaConn, "SELECT SEQ_RL_MR_CATALOGOS.NEXTVAL FROM DUAL");
        long inactive2 = await ScalarLongAsync(schemaConn, "SELECT SEQ_RL_MR_CATALOGOS.NEXTVAL FROM DUAL");
        await ExecuteAsync(schemaConn, "INSERT INTO RL_MR_CATALOGOS(CAT_ID,CAT_CODIGO,CAT_NOMBRE,CAT_ACTIVO) VALUES(:id,'prue','Prueba inactiva 1',0)", ("id", inactive1));
        await ExecuteAsync(schemaConn, "INSERT INTO RL_MR_CATALOGOS(CAT_ID,CAT_CODIGO,CAT_NOMBRE,CAT_ACTIVO) VALUES(:id,'PRUE','Prueba inactiva 2',0)", ("id", inactive2));
        long longSnapshotId = await ScalarLongAsync(schemaConn, "SELECT SEQ_RL_MR_CATALOGOS.NEXTVAL FROM DUAL");
        long longSnapshotRevisionId = await ScalarLongAsync(schemaConn, "SELECT SEQ_RL_MR_CAT_REVISIONES.NEXTVAL FROM DUAL");
        var longSnapshot = new JsonObject
        {
            ["codigo"] = "CAT_CLOB_ROLE_AFTER_32K",
            ["nombre"] = "CLOB de rol tardío",
            ["padding"] = new string('Ü', 40000),
            ["metadatosOriginales"] = new JsonObject { ["rolSemantico"] = "CALCULO" },
            ["elementos"] = new JsonArray()
        };
        string longSnapshotJson = longSnapshot.ToJsonString();
        string longSnapshotHash = ComputeNodeSha256(longSnapshotJson);
        await ExecuteAsync(schemaConn, "INSERT INTO RL_MR_CATALOGOS(CAT_ID,CAT_CODIGO,CAT_NOMBRE,CAT_ACTIVO) VALUES(:id,'CAT_CLOB_ROLE_AFTER_32K','CLOB de rol tardío',0)", ("id", longSnapshotId));
        await InsertClobSnapshotAsync(schemaConn, longSnapshotRevisionId, longSnapshotId, 1, longSnapshotHash, longSnapshotJson);
        long activeLongSnapshotId = await ScalarLongAsync(schemaConn, "SELECT SEQ_RL_MR_CATALOGOS.NEXTVAL FROM DUAL");
        long activeLongRevisionId = await ScalarLongAsync(schemaConn, "SELECT SEQ_RL_MR_CAT_REVISIONES.NEXTVAL FROM DUAL");
        var activeLongSnapshot = (JsonObject)longSnapshot.DeepClone();
        activeLongSnapshot["codigo"] = "CAT_CLOB_ROLE_ACTIVE";
        activeLongSnapshot["nombre"] = "CLOB activo de rol tardío";
        activeLongSnapshot["metadatosOriginales"] = new JsonObject { ["rolSemantico"] = "CAPTURA" };
        activeLongSnapshot["elementos"] = new JsonArray(new JsonObject { ["codigo"] = "A", ["valor"] = "Activo", ["orden"] = 1, ["activo"] = true });
        string activeLongJson = activeLongSnapshot.ToJsonString();
        string activeLongHash = ComputeNodeSha256(activeLongJson);
        long activeLongElementId = await ScalarLongAsync(schemaConn, "SELECT SEQ_RL_MR_ELEMENTOS.NEXTVAL FROM DUAL");
        await ExecuteAsync(schemaConn, "INSERT INTO RL_MR_CATALOGOS(CAT_ID,CAT_CODIGO,CAT_NOMBRE,CAT_ACTIVO) VALUES(:id,'CAT_CLOB_ROLE_ACTIVE','CLOB activo de rol tardío',1)", ("id", activeLongSnapshotId));
        await ExecuteAsync(schemaConn, "INSERT INTO RL_MR_ELEMENTOS_CATALOGO(ELE_ID,ELE_CATALOGO_ID,ELE_CODIGO,ELE_VALOR,ELE_ORDEN,ELE_ACTIVO) VALUES(:eleId,:catId,'A','Activo',1,1)", ("eleId", activeLongElementId), ("catId", activeLongSnapshotId));
        await InsertClobSnapshotAsync(schemaConn, activeLongRevisionId, activeLongSnapshotId, 1, activeLongHash, activeLongJson);
        await ExecuteAsync(schemaConn, "COMMIT");

        string extracted68 = await CatalogGovernanceScriptExtractor.ExtractAsync(Path.Combine(FindRepositoryRoot(), "database/19_matrices_riesgos/transicion/68_ddl_catalogos_gobernanza_propuesta.sql"));
        Assert.DoesNotContain("SET CAT_VERSION", extracted68, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("SET SERVEROUTPUT ON", extracted68, StringComparison.OrdinalIgnoreCase);

        const string expectedSyntheticBody = "BEGIN\n  EXECUTE IMMEDIATE 'UPDATE RL_MR_CATALOGOS\n    SET CAT_VERSION = NVL(:ver, CAT_VERSION)\n    WHERE CAT_ID = :id' USING 1, 1;\n  EXECUTE IMMEDIATE 'UPDATE RL_MR_CATALOGOS\n    SET CAT_ESTADO = :estado\n    WHERE CAT_ID = :id' USING 'RETIRED', 1;\nEND;";
        string syntheticBlock = $"set serveroutput on\r\nWHENEVER SQLERROR EXIT SQL.SQLCODE ROLLBACK\r\n{expectedSyntheticBody.Replace("\n", "\r\n", StringComparison.Ordinal)}\r\n/\r\n";
        string extractedSynthetic = CatalogGovernanceScriptExtractor.Extract(syntheticBlock, "synthetic governance fixture");
        Assert.Equal(expectedSyntheticBody, extractedSynthetic);
        Assert.Contains("SET CAT_VERSION = NVL(:ver, CAT_VERSION)", extractedSynthetic, StringComparison.Ordinal);
        Assert.Contains("SET CAT_ESTADO = :estado", extractedSynthetic, StringComparison.Ordinal);
        Assert.Throws<InvalidOperationException>(() => CatalogGovernanceScriptExtractor.Extract("DECLARE\nBEGIN\nNULL;\n/\nSET DEFINE OFF\n", "unauthorized directive"));
        Assert.Throws<InvalidOperationException>(() => CatalogGovernanceScriptExtractor.Extract("BEGIN\nNULL;\n", "incomplete block"));
        const string expectedDeclareBody = "DECLARE\n  v_marker NUMBER := 1;\nBEGIN\n  EXECUTE IMMEDIATE 'UPDATE RL_MR_CATALOGOS\n    SET CAT_ESTADO = :estado\n    WHERE CAT_ID = :id' USING 'RETIRED', v_marker;\nEND;";
        string declareBlock = $"SET SERVEROUTPUT ON\r\n{expectedDeclareBody.Replace("\n", "\r", StringComparison.Ordinal)}\r\n/\r\n";
        Assert.Equal(expectedDeclareBody, CatalogGovernanceScriptExtractor.Extract(declareBlock, "synthetic DECLARE fixture"));

        // 1. El camino real del migrador ejecuta preflight completo, 67, 68, transferencia parametrizada, 69 y validador.
        CliResult preflight = await RunGovernanceCliAsync(connectionString, true, "--preflight-catalog-governance");
        Assert.True(preflight.ExitCode == 0, SafeCliDiagnostic("preflight", preflight));
        Assert.Contains("CATALOG_GOVERNANCE_PREFLIGHT=PASS", preflight.StdOut, StringComparison.Ordinal);

        // BasePersisted negatives: no DDL is allowed while identity, CLOB JSON or elements diverge.
        long governedNivelRevisionId = await ScalarLongAsync(schemaConn, "SELECT r.CREV_ID FROM RL_MR_CATALOGOS_REVISIONES r WHERE r.CREV_CATALOGO_ID=:id AND r.CREV_VERSION=1", ("id", governedNivelId));
        string governedNivelJson = await ReadClobSnapshotAsync(schemaConn, governedNivelRevisionId);
        string governedNivelName = await ScalarTextAsync(schemaConn, "SELECT CAT_NOMBRE FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", governedNivelId));
        string governedNivelElementValue = await ScalarTextAsync(schemaConn, "SELECT ELE_VALOR FROM RL_MR_ELEMENTOS_CATALOGO WHERE ELE_CATALOGO_ID=:id AND ELE_CODIGO='Inexistente'", ("id", governedNivelId));
        async Task AssertBasePersistedPreflightFailsAsync(string stage)
        {
            CliResult negative = await RunGovernanceCliAsync(connectionString, true, "--preflight-catalog-governance");
            Assert.True(negative.ExitCode == 1, SafeCliDiagnostic(stage, negative));
            Assert.Contains("CATALOG_GOVERNANCE=FAIL", negative.StdErr, StringComparison.Ordinal);
            Assert.Equal(CatalogLibrarySchemaState.BasePersisted, await CatalogWorkflowSchema.InspectAsync(schemaConn));
        }

        await UpdateClobSnapshotAsync(schemaConn, governedNivelRevisionId, "{invalid-json");
        await ExecuteAsync(schemaConn, "COMMIT");
        try { await AssertBasePersistedPreflightFailsAsync("preflight JSON divergente"); }
        finally { await UpdateClobSnapshotAsync(schemaConn, governedNivelRevisionId, governedNivelJson); await ExecuteAsync(schemaConn, "COMMIT"); }

        await ExecuteAsync(schemaConn, "UPDATE RL_MR_CATALOGOS SET CAT_NOMBRE='Nombre divergente temporal' WHERE CAT_ID=:id", ("id", governedNivelId));
        await ExecuteAsync(schemaConn, "COMMIT");
        try { await AssertBasePersistedPreflightFailsAsync("preflight identidad divergente"); }
        finally { await ExecuteAsync(schemaConn, "UPDATE RL_MR_CATALOGOS SET CAT_NOMBRE=:name WHERE CAT_ID=:id", ("name", governedNivelName), ("id", governedNivelId)); await ExecuteAsync(schemaConn, "COMMIT"); }

        await ExecuteAsync(schemaConn, "UPDATE RL_MR_ELEMENTOS_CATALOGO SET ELE_VALOR='Valor divergente temporal' WHERE ELE_CATALOGO_ID=:id AND ELE_CODIGO='Inexistente'", ("id", governedNivelId));
        await ExecuteAsync(schemaConn, "COMMIT");
        try { await AssertBasePersistedPreflightFailsAsync("preflight elemento divergente"); }
        finally { await ExecuteAsync(schemaConn, "UPDATE RL_MR_ELEMENTOS_CATALOGO SET ELE_VALOR=:value WHERE ELE_CATALOGO_ID=:id AND ELE_CODIGO='Inexistente'", ("value", governedNivelElementValue), ("id", governedNivelId)); await ExecuteAsync(schemaConn, "COMMIT"); }

        Assert.Equal(governedNivelJson, await ReadClobSnapshotAsync(schemaConn, governedNivelRevisionId));
        Assert.Equal(governedNivelName, await ScalarTextAsync(schemaConn, "SELECT CAT_NOMBRE FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", governedNivelId)));
        Assert.Equal(governedNivelElementValue, await ScalarTextAsync(schemaConn, "SELECT ELE_VALOR FROM RL_MR_ELEMENTOS_CATALOGO WHERE ELE_CATALOGO_ID=:id AND ELE_CODIGO='Inexistente'", ("id", governedNivelId)));
        CliResult restoredPreflight = await RunGovernanceCliAsync(connectionString, true, "--preflight-catalog-governance");
        Assert.True(restoredPreflight.ExitCode == 0, SafeCliDiagnostic("preflight restaurado", restoredPreflight));

        CliResult apply = await RunGovernanceCliAsync(connectionString, true, "--apply-catalog-governance");
        Assert.True(apply.ExitCode == 0, SafeCliDiagnostic("apply", apply));
        Assert.Contains("CATALOG_GOVERNANCE_APPLY=PASS", apply.StdOut, StringComparison.Ordinal);
        Assert.Equal(CatalogLibrarySchemaState.Governed, await CatalogWorkflowSchema.InspectAsync(schemaConn));
        var report1 = await CatalogGovernancePostcheckValidator.VerifyAsync(schemaConn);
        Assert.True(report1.ActiveCatalogsVerified > 0 && report1.ActiveElementsVerified > 0);
        Assert.Equal("CALCULO", await ScalarTextAsync(schemaConn, "SELECT CAT_ROL_SEMANTICO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", longSnapshotId)));
        Assert.Equal("CAPTURA", await ScalarTextAsync(schemaConn, "SELECT CAT_ROL_SEMANTICO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", activeLongSnapshotId)));
        string longSnapshotRoundTrip = await ReadClobSnapshotAsync(schemaConn, longSnapshotRevisionId);
        Assert.Equal(longSnapshotJson, longSnapshotRoundTrip);
        Assert.Equal(longSnapshotHash, ComputeNodeSha256(longSnapshotRoundTrip));
        Assert.True(longSnapshotRoundTrip.Length > 32000);
        string activeLongRoundTrip = await ReadClobSnapshotAsync(schemaConn, activeLongRevisionId);
        Assert.Equal(activeLongJson, activeLongRoundTrip);
        Assert.Equal(activeLongHash, ComputeNodeSha256(activeLongRoundTrip));
        Assert.True(activeLongRoundTrip.Length > 32000);
        _output.WriteLine("ISSUE65_XE_DBA_ROLE_CLOB=PASS");

        CliResult cliValid = await RunGovernanceCliAsync(connectionString, true, "--verify-catalog-governance-postcheck");
        Assert.True(cliValid.ExitCode == 0, SafeCliDiagnostic("CLI postcheck válido", cliValid));
        Assert.Contains("POSTCHECK_AUTORITATIVO_CATALOGOS=PASS", cliValid.StdOut, StringComparison.Ordinal);
        _output.WriteLine("ISSUE65_XE_DBA_CLI_EXIT_0=PASS");

        CliResult cliMissingConnection = await RunGovernanceCliAsync(null, false, "--verify-catalog-governance-postcheck");
        Assert.True(cliMissingConnection.ExitCode == 2, SafeCliDiagnostic("CLI sin conexión", cliMissingConnection));
        Assert.Contains("POSTCHECK_AUTORITATIVO_CATALOGOS=FAIL", cliMissingConnection.StdErr, StringComparison.Ordinal);
        _output.WriteLine("ISSUE65_XE_DBA_CLI_EXIT_2=PASS");

        CliResult cliOracleFailure = await RunGovernanceCliAsync("User Id=missing_issue65_user;Password=invalid;Data Source=127.0.0.1:1521/XE;Pooling=false", true, "--verify-catalog-governance-postcheck");
        Assert.True(cliOracleFailure.ExitCode == 1, SafeCliDiagnostic("CLI Oracle failure", cliOracleFailure));
        Assert.Contains("POSTCHECK_AUTORITATIVO_CATALOGOS=FAIL", cliOracleFailure.StdErr, StringComparison.Ordinal);
        _output.WriteLine("ISSUE65_XE_DBA_CLI_EXIT_1=PASS");

        long invalidRevisionId = await ScalarLongAsync(schemaConn, "SELECT r.CREV_ID FROM RL_MR_CATALOGOS_REVISIONES r JOIN RL_MR_CATALOGOS c ON c.CAT_ID=r.CREV_CATALOGO_ID WHERE c.CAT_CODIGO='CAT_EFECTIVIDAD_NIVEL' AND r.CREV_VERSION=1");
        string invalidJsonOriginal = await ReadClobSnapshotAsync(schemaConn, invalidRevisionId);
        await UpdateClobSnapshotAsync(schemaConn, invalidRevisionId, "{invalid-json");
        await ExecuteAsync(schemaConn, "COMMIT");
        try
        {
            CliResult cliInvalidJson = await RunGovernanceCliAsync(connectionString, true, "--verify-catalog-governance-postcheck");
            Assert.True(cliInvalidJson.ExitCode == 1, SafeCliDiagnostic("postcheck JSON inválido", cliInvalidJson));
            Assert.Contains("POSTCHECK_AUTORITATIVO_CATALOGOS=FAIL", cliInvalidJson.StdErr, StringComparison.Ordinal);
        }
        finally
        {
            await UpdateClobSnapshotAsync(schemaConn, invalidRevisionId, invalidJsonOriginal);
            await ExecuteAsync(schemaConn, "COMMIT");
        }
        // 2. Idempotent re-execution of 68 -> 69 preserves all rows and metadata without error.
        CliResult applyAgain = await RunGovernanceCliAsync(connectionString, true, "--apply-catalog-governance");
        Assert.True(applyAgain.ExitCode == 0, SafeCliDiagnostic("idempotent apply", applyAgain));
        var report2 = await CatalogGovernancePostcheckValidator.VerifyAsync(schemaConn);
        Assert.Equal(report1, report2);

        // 3. Allowed rollback 70 BEFORE governed mutations cleanly restores BasePersisted (0/8 + UQ_RL_MR_CAT_COD).
        await ExecutePlSqlScriptAsync(schemaConn, "database/19_matrices_riesgos/transicion/70_rollback_catalogos_gobernanza_propuesta.sql");
        Assert.Equal(CatalogLibrarySchemaState.BasePersisted, await CatalogWorkflowSchema.InspectAsync(schemaConn));
        Assert.Equal(1, await ScalarIntAsync(schemaConn,
            "SELECT COUNT(*) FROM USER_CONSTRAINTS WHERE TABLE_NAME='RL_MR_CATALOGOS' AND CONSTRAINT_NAME='UQ_RL_MR_CAT_COD' AND STATUS='ENABLED'"));

        // Clean up temporary inactive legacy rows so subsequent steps remain deterministic.
        await ExecuteAsync(schemaConn, "DELETE FROM RL_MR_CATALOGOS_REVISIONES WHERE CREV_ID IN (:id1,:id2)", ("id1", longSnapshotRevisionId), ("id2", activeLongRevisionId));
        await ExecuteAsync(schemaConn, "DELETE FROM RL_MR_ELEMENTOS_CATALOGO WHERE ELE_ID=:id", ("id", activeLongElementId));
        await ExecuteAsync(schemaConn, "DELETE FROM RL_MR_CATALOGOS WHERE CAT_ID IN (:id1, :id2, :id3, :id4)", ("id1", inactive1), ("id2", inactive2), ("id3", longSnapshotId), ("id4", activeLongSnapshotId));
        Assert.Equal(0, await ScalarIntAsync(schemaConn, "SELECT COUNT(*) FROM RL_MR_CATALOGOS_REVISIONES WHERE CREV_ID=:id", ("id", longSnapshotRevisionId)));
        Assert.Equal(0, await ScalarIntAsync(schemaConn, "SELECT COUNT(*) FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", longSnapshotId)));
        Assert.Equal(0, await ScalarIntAsync(schemaConn, "SELECT COUNT(*) FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", activeLongSnapshotId)));
        await ExecuteAsync(schemaConn, "COMMIT");

        // Oracle XE: reproduce the institutional hybrid state (8 governance
        // columns + original UQ_RL_MR_CAT_COD) after a valid BaseUpgrade.
        CliResult hybridSetup = await RunGovernanceCliAsync(connectionString, true, "--apply-catalog-governance");
        Assert.True(hybridSetup.ExitCode == 0, SafeCliDiagnostic("hybrid setup", hybridSetup));
        int hybridVersion = await ScalarIntAsync(schemaConn,
            "SELECT CAT_VERSION FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", governedNivelId));
        string hybridHash = await ScalarTextAsync(schemaConn,
            "SELECT CAT_HASH FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", governedNivelId));
        long hybridRevision = await ScalarLongAsync(schemaConn,
            "SELECT MAX(CREV_VERSION) FROM RL_MR_CATALOGOS_REVISIONES WHERE CREV_CATALOGO_ID=:id", ("id", governedNivelId));
        await ExecuteAsync(schemaConn, "DROP INDEX UX_RL_MR_CAT_COD_ACTIVO");
        await ExecuteAsync(schemaConn, "ALTER TABLE RL_MR_CATALOGOS DROP CONSTRAINT UQ_RL_MR_CAT_COD_VER");
        await ExecuteAsync(schemaConn, "ALTER TABLE RL_MR_CATALOGOS ADD CONSTRAINT UQ_RL_MR_CAT_COD UNIQUE (CAT_CODIGO)");
        Assert.Equal(CatalogGovernanceMigrationStage.HybridConstraintUpgrade,
            await CatalogWorkflowSchema.InspectMigrationStageAsync(schemaConn, CatalogLibrarySchemaState.Governed));

        // An inactive master entry is intentionally absent from the published
        // active-only snapshot, and must not block the safe hybrid migration.
        long hybridInactiveId = await ScalarLongAsync(schemaConn, "SELECT SEQ_RL_MR_ELEMENTOS.NEXTVAL FROM DUAL");
        await ExecuteAsync(schemaConn, @"INSERT INTO RL_MR_ELEMENTOS_CATALOGO
            (ELE_ID,ELE_CATALOGO_ID,ELE_CODIGO,ELE_VALOR,ELE_ORDEN,ELE_ACTIVO)
            VALUES (:id,:catId,'I65_HYBRID_INACTIVE','Inactivo deliberado',999,0)",
            ("id", hybridInactiveId), ("catId", governedNivelId));
        await ExecuteAsync(schemaConn, "COMMIT");
        await CatalogGovernancePostcheckValidator.VerifyAsync(schemaConn);
        CliResult hybridPreflight = await RunGovernanceCliAsync(connectionString, true, "--preflight-catalog-governance");
        Assert.True(hybridPreflight.ExitCode == 0, SafeCliDiagnostic("hybrid preflight", hybridPreflight));
        Assert.Contains("CATALOG_GOVERNANCE_PREFLIGHT=PASS_NEEDS_DDL_68", hybridPreflight.StdOut, StringComparison.Ordinal);
        Assert.Contains("CATALOG_GOVERNANCE_MIGRATION_STAGE=HybridConstraintUpgrade", hybridPreflight.StdOut, StringComparison.Ordinal);
        Assert.Equal(1, await ScalarIntAsync(schemaConn,
            "SELECT COUNT(*) FROM USER_CONSTRAINTS WHERE CONSTRAINT_NAME='UQ_RL_MR_CAT_COD'"));

        CliResult hybridApply = await RunGovernanceCliAsync(connectionString, true, "--apply-catalog-governance");
        Assert.True(hybridApply.ExitCode == 0, SafeCliDiagnostic("hybrid apply", hybridApply));
        Assert.Contains("CATALOG_GOVERNANCE_MIGRATION_STAGE=HybridConstraintUpgrade", hybridApply.StdOut, StringComparison.Ordinal);
        Assert.Equal(CatalogGovernanceMigrationStage.AlreadyApplied,
            await CatalogWorkflowSchema.InspectMigrationStageAsync(schemaConn, CatalogLibrarySchemaState.Governed));
        Assert.Equal(hybridVersion, await ScalarIntAsync(schemaConn,
            "SELECT CAT_VERSION FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", governedNivelId)));
        Assert.Equal(hybridHash, await ScalarTextAsync(schemaConn,
            "SELECT CAT_HASH FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", governedNivelId)));
        Assert.Equal(hybridRevision, await ScalarLongAsync(schemaConn,
            "SELECT MAX(CREV_VERSION) FROM RL_MR_CATALOGOS_REVISIONES WHERE CREV_CATALOGO_ID=:id", ("id", governedNivelId)));
        Assert.Equal(1, await ScalarIntAsync(schemaConn,
            "SELECT COUNT(*) FROM RL_MR_ELEMENTOS_CATALOGO WHERE ELE_ID=:id AND ELE_ACTIVO=0", ("id", hybridInactiveId)));

        // The new composite UQ now accepts a physical v2 DRAFT under the
        // same code while leaving approved v1 and its hash untouched.
        long hybridDraftId = await ScalarLongAsync(schemaConn, "SELECT SEQ_RL_MR_CATALOGOS.NEXTVAL FROM DUAL");
        await ExecuteAsync(schemaConn, @"INSERT INTO RL_MR_CATALOGOS
            (CAT_ID,CAT_CODIGO,CAT_NOMBRE,CAT_ACTIVO,CAT_VERSION,CAT_ESTADO,CAT_ROL_SEMANTICO,CAT_CREADOR_ID)
            SELECT :newId,CAT_CODIGO,CAT_NOMBRE,0,:version,'DRAFT',CAT_ROL_SEMANTICO,1001
              FROM RL_MR_CATALOGOS WHERE CAT_ID=:sourceId",
            ("newId", hybridDraftId), ("version", hybridVersion + 1), ("sourceId", governedNivelId));
        Assert.Equal(hybridVersion + 1, await ScalarIntAsync(schemaConn,
            "SELECT CAT_VERSION FROM RL_MR_CATALOGOS WHERE CAT_ID=:id AND CAT_ESTADO='DRAFT' AND CAT_ACTIVO=0",
            ("id", hybridDraftId)));
        await ExecuteAsync(schemaConn, "DELETE FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", hybridDraftId));
        await ExecuteAsync(schemaConn, "DELETE FROM RL_MR_ELEMENTOS_CATALOGO WHERE ELE_ID=:id", ("id", hybridInactiveId));
        await ExecuteAsync(schemaConn, "COMMIT");
        CliResult hybridReapply = await RunGovernanceCliAsync(connectionString, true, "--apply-catalog-governance");
        Assert.True(hybridReapply.ExitCode == 0, SafeCliDiagnostic("hybrid reapply", hybridReapply));
        Assert.Contains("CATALOG_GOVERNANCE_APPLY=PASS_IDEMPOTENT", hybridReapply.StdOut, StringComparison.Ordinal);
        await ExecutePlSqlScriptAsync(schemaConn, "database/19_matrices_riesgos/transicion/70_rollback_catalogos_gobernanza_propuesta.sql");
        Assert.Equal(CatalogLibrarySchemaState.BasePersisted, await CatalogWorkflowSchema.InspectAsync(schemaConn));
        _output.WriteLine("ISSUE65_XE_DBA_HYBRID_8COLS_UQ=PASS");
    }

    private static async Task<CliResult> RunGovernanceCliAsync(string? connectionString, bool includeConnectionString, params string[] arguments)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = "dotnet",
            Arguments = $"run --project tools/MatricesRiesgosMigrator/MatricesRiesgosMigrator.csproj --configuration Release --no-build -- {string.Join(' ', arguments)}",
            WorkingDirectory = FindRepositoryRoot(),
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        startInfo.Environment.Remove("RL_ORACLE_CONNECTION_STRING");
        if (includeConnectionString && connectionString is not null)
            startInfo.Environment["RL_ORACLE_CONNECTION_STRING"] = connectionString;

        using var process = new Process { StartInfo = startInfo };
        if (!process.Start()) throw new InvalidOperationException("No se pudo iniciar el CLI de postcheck.");
        Task<string> stdout = process.StandardOutput.ReadToEndAsync();
        Task<string> stderr = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
            await process.WaitForExitAsync();
            throw new TimeoutException("El CLI de gobernanza excedió el tiempo máximo y fue terminado con su árbol de procesos.");
        }
        return new CliResult(process.ExitCode, await stdout, await stderr);
    }

    private sealed record CliResult(int ExitCode, string StdOut, string StdErr);

    private static string SafeCliDiagnostic(string stage, CliResult result)
    {
        static string Sanitize(string value) => Regex.Replace(
            value,
            @"(?i)(Password|User Id)\s*=\s*[^;\r\n]*",
            "$1=[REDACTED]");
        return $"{stage} exit={result.ExitCode}; stdout={Sanitize(result.StdOut)}; stderr={Sanitize(result.StdErr)}";
    }

    private async Task VerifyCentralCatalogManagerAndVoluntaryReuseOnXeAsync(
        HttpClient http,
        OracleConnection schemaConn,
        OracleConnection verifyConn,
        AuditFailureToggle auditToggle,
        string connectionString,
        long draftCatalogId)
    {
        // Complete DBA governance through the same preflight/apply CLI path used by the operator.
        CliResult apply = await RunGovernanceCliAsync(connectionString, true, "--apply-catalog-governance");
        Assert.Equal(0, apply.ExitCode);
        Assert.Contains("CATALOG_GOVERNANCE_APPLY=PASS", apply.StdOut, StringComparison.Ordinal);
        var govReport = await CatalogGovernancePostcheckValidator.VerifyAsync(verifyConn);
        Assert.True(govReport.ActiveCatalogsVerified > 0 && govReport.ActiveElementsVerified > 0);

        // Physical literal/condition adversaries: 69 must reject altered literals and permissive OR.
        string draftOriginalState = await ScalarTextAsync(schemaConn, "SELECT CAT_ESTADO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", draftCatalogId));
        await ExecuteAsync(schemaConn, "ALTER TABLE RL_MR_CATALOGOS DROP CONSTRAINT CK_RL_MR_CAT_ESTADO");
        await ExecuteAsync(schemaConn, "UPDATE RL_MR_CATALOGOS SET CAT_ESTADO='draft' WHERE CAT_ID=:id", ("id", draftCatalogId));
        await ExecuteAsync(schemaConn, "ALTER TABLE RL_MR_CATALOGOS ADD CONSTRAINT CK_RL_MR_CAT_ESTADO CHECK (CAT_ESTADO IN ('draft','IN_REVIEW','APPROVED','REJECTED','RETIRED','LEGACY_REVIEW')) ENABLE VALIDATE");
        try
        {
            var lowerLiteral = await Assert.ThrowsAsync<OracleException>(() => ExecutePlSqlScriptAsync(schemaConn, "database/19_matrices_riesgos/transicion/69_postcheck_catalogos_gobernanza_solo_lectura.sql"));
            AssertOracleErrorCode(lowerLiteral, 20721, "69 rechaza literal de estado alterado");
        }
        finally
        {
            await ExecuteAsync(schemaConn, "ALTER TABLE RL_MR_CATALOGOS DROP CONSTRAINT CK_RL_MR_CAT_ESTADO");
            await ExecuteAsync(schemaConn, "UPDATE RL_MR_CATALOGOS SET CAT_ESTADO=:state WHERE CAT_ID=:id", ("state", draftOriginalState), ("id", draftCatalogId));
            await ExecuteAsync(schemaConn, "ALTER TABLE RL_MR_CATALOGOS ADD CONSTRAINT CK_RL_MR_CAT_ESTADO CHECK (CAT_ESTADO IN ('DRAFT','IN_REVIEW','APPROVED','REJECTED','RETIRED','LEGACY_REVIEW')) ENABLE VALIDATE");
            Assert.Equal(1, await ScalarIntAsync(schemaConn, "SELECT COUNT(*) FROM USER_CONSTRAINTS WHERE TABLE_NAME='RL_MR_CATALOGOS' AND CONSTRAINT_NAME='CK_RL_MR_CAT_ESTADO' AND STATUS='ENABLED' AND VALIDATED='VALIDATED'"));
        }
        foreach (string alteredConstraint in new[]
        {
            "CHECK (CAT_ESTADO IN (' DRAFT','IN_REVIEW','APPROVED','REJECTED','RETIRED','LEGACY_REVIEW'))",
            "CHECK (CAT_ESTADO IN ('DRAFT','IN_REVIEW','APPROVED','REJECTED','LEGACY_REVIEW'))",
            "CHECK (CAT_ESTADO IN ('DRAFT','IN_REVIEW','APPROVED','REJECTED','RETIRED','LEGACY_REVIEW','EXTRA'))",
            "CHECK (CAT_ESTADO IN ('DRAFT','DRAFT','IN_REVIEW','APPROVED','REJECTED','RETIRED','LEGACY_REVIEW'))"
        })
        {
            if (!alteredConstraint.Contains("'RETIRED'", StringComparison.Ordinal))
                Assert.Equal(0, await ScalarIntAsync(schemaConn, "SELECT COUNT(*) FROM RL_MR_CATALOGOS WHERE CAT_ESTADO='RETIRED'"));
            bool requiresSpaceFixture = alteredConstraint.Contains("' DRAFT'", StringComparison.Ordinal);
            await ExecuteAsync(schemaConn, "ALTER TABLE RL_MR_CATALOGOS DROP CONSTRAINT CK_RL_MR_CAT_ESTADO");
            try
            {
                if (requiresSpaceFixture)
                    await ExecuteAsync(schemaConn, "UPDATE RL_MR_CATALOGOS SET CAT_ESTADO=' DRAFT' WHERE CAT_ID=:id", ("id", draftCatalogId));
                await ExecuteAsync(schemaConn, $"ALTER TABLE RL_MR_CATALOGOS ADD CONSTRAINT CK_RL_MR_CAT_ESTADO {alteredConstraint} ENABLE VALIDATE");
                Assert.Equal(1, await ScalarIntAsync(schemaConn, "SELECT COUNT(*) FROM USER_CONSTRAINTS WHERE TABLE_NAME='RL_MR_CATALOGOS' AND CONSTRAINT_NAME='CK_RL_MR_CAT_ESTADO' AND STATUS='ENABLED' AND VALIDATED='VALIDATED'"));
                var altered = await Assert.ThrowsAsync<OracleException>(() => ExecutePlSqlScriptAsync(schemaConn, "database/19_matrices_riesgos/transicion/69_postcheck_catalogos_gobernanza_solo_lectura.sql"));
                AssertOracleErrorCode(altered, 20721, "69 rechaza dominio de estados alterado");
            }
            finally
            {
                int adversarialConstraintCount = await ScalarIntAsync(schemaConn, "SELECT COUNT(*) FROM USER_CONSTRAINTS WHERE TABLE_NAME='RL_MR_CATALOGOS' AND CONSTRAINT_NAME='CK_RL_MR_CAT_ESTADO'");
                if (adversarialConstraintCount > 0)
                    await ExecuteAsync(schemaConn, "ALTER TABLE RL_MR_CATALOGOS DROP CONSTRAINT CK_RL_MR_CAT_ESTADO");
                if (requiresSpaceFixture)
                    await ExecuteAsync(schemaConn, "UPDATE RL_MR_CATALOGOS SET CAT_ESTADO=:state WHERE CAT_ID=:id", ("state", draftOriginalState), ("id", draftCatalogId));
                await ExecuteAsync(schemaConn, "ALTER TABLE RL_MR_CATALOGOS ADD CONSTRAINT CK_RL_MR_CAT_ESTADO CHECK (CAT_ESTADO IN ('DRAFT','IN_REVIEW','APPROVED','REJECTED','RETIRED','LEGACY_REVIEW')) ENABLE VALIDATE");
            }
            await ExecutePlSqlScriptAsync(schemaConn, "database/19_matrices_riesgos/transicion/69_postcheck_catalogos_gobernanza_solo_lectura.sql");
        }
        await ExecuteAsync(schemaConn, "ALTER TABLE RL_MR_CATALOGOS DROP CONSTRAINT CK_RL_MR_CAT_ESTADO");
        await ExecuteAsync(schemaConn, "ALTER TABLE RL_MR_CATALOGOS ADD CONSTRAINT CK_RL_MR_CAT_ESTADO CHECK (CAT_ESTADO IN ('DRAFT','IN_REVIEW','APPROVED','REJECTED','RETIRED','LEGACY_REVIEW') OR 1=1) ENABLE VALIDATE");
        try
        {
            var permissive = await Assert.ThrowsAsync<OracleException>(() => ExecutePlSqlScriptAsync(schemaConn, "database/19_matrices_riesgos/transicion/69_postcheck_catalogos_gobernanza_solo_lectura.sql"));
            AssertOracleErrorCode(permissive, 20721, "69 rechaza condición OR permisiva");
        }
        finally
        {
            await ExecuteAsync(schemaConn, "ALTER TABLE RL_MR_CATALOGOS DROP CONSTRAINT CK_RL_MR_CAT_ESTADO");
            await ExecuteAsync(schemaConn, "ALTER TABLE RL_MR_CATALOGOS ADD CONSTRAINT CK_RL_MR_CAT_ESTADO CHECK (CAT_ESTADO IN ('DRAFT','IN_REVIEW','APPROVED','REJECTED','RETIRED','LEGACY_REVIEW')) ENABLE VALIDATE");
        }

        // Physical SQL 69 rejection: missing exact state constraint and missing functional index.
        await ExecuteAsync(schemaConn, "ALTER TABLE RL_MR_CATALOGOS DROP CONSTRAINT CK_RL_MR_CAT_ESTADO");
        try
        {
            var stateConstraintError = await Assert.ThrowsAsync<OracleException>(() =>
                ExecutePlSqlScriptAsync(schemaConn, "database/19_matrices_riesgos/transicion/69_postcheck_catalogos_gobernanza_solo_lectura.sql"));
            AssertOracleErrorCode(stateConstraintError, 20721, "69 rechaza restricción de estados ausente");
        }
        finally
        {
            await ExecuteAsync(schemaConn, "ALTER TABLE RL_MR_CATALOGOS ADD CONSTRAINT CK_RL_MR_CAT_ESTADO CHECK (CAT_ESTADO IN ('DRAFT','IN_REVIEW','APPROVED','REJECTED','RETIRED','LEGACY_REVIEW')) ENABLE VALIDATE");
        }
        await ExecuteAsync(schemaConn, "DROP INDEX UX_RL_MR_CAT_COD_ACTIVO");
        try
        {
            var indexError = await Assert.ThrowsAsync<OracleException>(() =>
                ExecutePlSqlScriptAsync(schemaConn, "database/19_matrices_riesgos/transicion/69_postcheck_catalogos_gobernanza_solo_lectura.sql"));
            AssertOracleErrorCode(indexError, 20722, "69 rechaza índice funcional ausente");
        }
        finally
        {
            await ExecuteAsync(schemaConn, "CREATE UNIQUE INDEX UX_RL_MR_CAT_COD_ACTIVO ON RL_MR_CATALOGOS (CASE WHEN CAT_ACTIVO = 1 THEN UPPER(TRIM(CAT_CODIGO)) ELSE NULL END)");
        }
        await ExecuteAsync(schemaConn, "DROP INDEX UX_RL_MR_CAT_COD_ACTIVO");
        await ExecuteAsync(schemaConn, "CREATE UNIQUE INDEX UX_RL_MR_CAT_COD_ACTIVO ON RL_MR_CATALOGOS (UPPER(TRIM(CAT_CODIGO)))");
        try
        {
            var expressionError = await Assert.ThrowsAsync<OracleException>(() =>
                ExecutePlSqlScriptAsync(schemaConn, "database/19_matrices_riesgos/transicion/69_postcheck_catalogos_gobernanza_solo_lectura.sql"));
            AssertOracleErrorCode(expressionError, 20722, "69 rechaza índice funcional con expresión incorrecta");
        }
        finally
        {
            await ExecuteAsync(schemaConn, "DROP INDEX UX_RL_MR_CAT_COD_ACTIVO");
            await ExecuteAsync(schemaConn, "CREATE UNIQUE INDEX UX_RL_MR_CAT_COD_ACTIVO ON RL_MR_CATALOGOS (CASE WHEN CAT_ACTIVO = 1 THEN UPPER(TRIM(CAT_CODIGO)) ELSE NULL END)");
        }
        await ExecutePlSqlScriptAsync(schemaConn, "database/19_matrices_riesgos/transicion/69_postcheck_catalogos_gobernanza_solo_lectura.sql");
        _output.WriteLine("ISSUE65_XE_DBA_SQL_LITERALS=PASS");

        // Rollback 70 AFTER governed mutations MUST fail closed with ORA-20741.
        var rollbackBlockedEx = await Assert.ThrowsAsync<OracleException>(() =>
            ExecutePlSqlScriptAsync(schemaConn, "database/19_matrices_riesgos/transicion/70_rollback_catalogos_gobernanza_propuesta.sql"));
        AssertOracleErrorCode(rollbackBlockedEx, 20741, "70_rollback bloqueado tras mutaciones gobernadas");
        _output.WriteLine("ISSUE65_XE_DBA_ROLLBACK_SAFETY=PASS");

        // Explicit regression (P0 Section 2): divergent master CAT_NOMBRE (including accented Unicode text)
        // AND divergent element value (same count, different ELE_VALOR) MUST fail closed.
        string originalNivelName = await ScalarTextAsync(verifyConn, "SELECT CAT_NOMBRE FROM RL_MR_CATALOGOS WHERE CAT_CODIGO='CAT_EFECTIVIDAD_NIVEL'");
        await ExecuteAsync(schemaConn, "UPDATE RL_MR_CATALOGOS SET CAT_NOMBRE='Área Divergente Temporal' WHERE CAT_CODIGO='CAT_EFECTIVIDAD_NIVEL'");
        await ExecuteAsync(schemaConn, "COMMIT");
        try
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => CatalogGovernancePostcheckValidator.VerifyAsync(verifyConn));
            CliResult cliDivergent = await RunGovernanceCliAsync(connectionString, true, "--verify-catalog-governance-postcheck");
            Assert.True(cliDivergent.ExitCode == 1, SafeCliDiagnostic("postcheck nombre divergente", cliDivergent));
            Assert.Contains("POSTCHECK_AUTORITATIVO_CATALOGOS=FAIL", cliDivergent.StdErr, StringComparison.Ordinal);
            var divergentLibResp = await SendCatalogoAsync(http, HttpMethod.Get, "/api/catalogos/matrices/biblioteca", 1001, SystemRoles.Administrador);
            Assert.Equal(HttpStatusCode.Conflict, divergentLibResp.StatusCode);
            string divergentBody = await divergentLibResp.Content.ReadAsStringAsync();
            Assert.Contains("no coincide con su identidad", divergentBody, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            await ExecuteAsync(schemaConn, "UPDATE RL_MR_CATALOGOS SET CAT_NOMBRE=:orig WHERE CAT_CODIGO='CAT_EFECTIVIDAD_NIVEL'", ("orig", originalNivelName));
            await ExecuteAsync(schemaConn, "COMMIT");
        }
        // Element value divergence (same count, different ELE_VALOR) must also fail closed!
        long nivelCatId = await ScalarLongAsync(verifyConn, "SELECT CAT_ID FROM RL_MR_CATALOGOS WHERE CAT_CODIGO='CAT_EFECTIVIDAD_NIVEL'");
        await ExecuteAsync(schemaConn, "UPDATE RL_MR_ELEMENTOS_CATALOGO SET ELE_VALOR='999' WHERE ELE_CATALOGO_ID=:id AND ELE_CODIGO='Inexistente' AND ELE_ACTIVO=1", ("id", nivelCatId));
        await ExecuteAsync(schemaConn, "COMMIT");
        try
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => CatalogGovernancePostcheckValidator.VerifyAsync(verifyConn));
            CliResult cliElementDivergent = await RunGovernanceCliAsync(connectionString, true, "--verify-catalog-governance-postcheck");
            Assert.True(cliElementDivergent.ExitCode == 1, SafeCliDiagnostic("postcheck elemento divergente", cliElementDivergent));
            Assert.Contains("POSTCHECK_AUTORITATIVO_CATALOGOS=FAIL", cliElementDivergent.StdErr, StringComparison.Ordinal);
        }
        finally
        {
            await ExecuteAsync(schemaConn, "UPDATE RL_MR_ELEMENTOS_CATALOGO SET ELE_VALOR='0' WHERE ELE_CATALOGO_ID=:id AND ELE_CODIGO='Inexistente' AND ELE_ACTIVO=1", ("id", nivelCatId));
            await ExecuteAsync(schemaConn, "COMMIT");
        }
        await CatalogGovernancePostcheckValidator.VerifyAsync(verifyConn);
        var coherentLibResp = await SendCatalogoAsync(http, HttpMethod.Get, "/api/catalogos/matrices/biblioteca", 1001, SystemRoles.Administrador);
        Assert.Equal(HttpStatusCode.OK, coherentLibResp.StatusCode);
        var coherentCatalogs = JsonSerializer.Deserialize<List<CatalogLibraryDto>>(await coherentLibResp.Content.ReadAsStringAsync(), WebJson)!;
        CatalogLibraryDto coherentNivel = Assert.Single(coherentCatalogs, c => c.Codigo == "CAT_EFECTIVIDAD_NIVEL");
        Assert.Equal(2, coherentNivel.Version);
        Assert.Equal(originalNivelName, coherentNivel.Nombre);
        JsonObject verifiedSnapshot = Assert.IsType<JsonObject>(coherentNivel.Snapshot);
        Assert.Equal("CAT_EFECTIVIDAD_NIVEL", verifiedSnapshot["codigo"]?.GetValue<string>());
        Assert.True(verifiedSnapshot["elementos"] is JsonArray snapshotElements && snapshotElements.Count > 0);
        Assert.DoesNotContain(coherentCatalogs, c => c.Codigo == "CAT_DRAFT_CALC");

        // Ordinary catalog creation and inspection follow the effective module assignment.
        var analystCreate = await SendCatalogoJsonAsync(http, HttpMethod.Post, "/api/catalogos/matrices",
            new RL.API.Features.Catalogos.Contracts.CrearCatalogoMatricesDto("CAT_N5_ANALYST_MODULE10", "Borrador de Analista", "CAPTURA"),
            1005, "Analista");
        Assert.Equal(HttpStatusCode.OK, analystCreate.StatusCode);
        long analystCatalogId = JsonSerializer.Deserialize<long>(await analystCreate.Content.ReadAsStringAsync(), WebJson);
        Assert.Equal("DRAFT", await ScalarTextAsync(schemaConn, "SELECT CAT_ESTADO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", analystCatalogId)));

        var only10AnalystRead = await SendCatalogoAsync(http, HttpMethod.Get, "/api/catalogos/matrices/biblioteca", 1005, "Analista", "10");
        Assert.Equal(HttpStatusCode.OK, only10AnalystRead.StatusCode);
        var only10AnalystAdminRead = await SendCatalogoAsync(http, HttpMethod.Get, "/api/catalogos/matrices/biblioteca/administracion", 1005, "Analista", "10");
        Assert.Equal(HttpStatusCode.OK, only10AnalystAdminRead.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendCatalogoJsonAsync(http, HttpMethod.Post, $"/api/catalogos/matrices/{analystCatalogId}/aprobar",
            new RL.API.Features.Catalogos.Contracts.CatalogoAprobacionDto("Aprobación directa de Analista"), 1005, "Analista")).StatusCode);
        Assert.Equal("DRAFT", await ScalarTextAsync(schemaConn, "SELECT CAT_ESTADO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", analystCatalogId)));
        Assert.Equal(HttpStatusCode.OK, (await SendCatalogoJsonAsync(http, HttpMethod.Post, $"/api/catalogos/matrices/{analystCatalogId}/retirar",
            new RL.API.Features.Catalogos.Contracts.CatalogoAprobacionDto("Eliminar borrador autorizado por módulo", "DISCARD_DRAFT"), 1005, "Analista")).StatusCode);
        Assert.Equal("RETIRED", await ScalarTextAsync(schemaConn, "SELECT CAT_ESTADO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", analystCatalogId)));
        Assert.Equal(0, await ScalarIntAsync(schemaConn, "SELECT CAT_ACTIVO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", analystCatalogId)));
        var only10AdminRead = await SendCatalogoAsync(http, HttpMethod.Get, "/api/catalogos/matrices/biblioteca/administracion", 1001, SystemRoles.Administrador, "10");
        Assert.Equal(HttpStatusCode.OK, only10AdminRead.StatusCode);
        var only10AdminCreate = await SendCatalogoJsonAsync(http, HttpMethod.Post, "/api/catalogos/matrices",
            new RL.API.Features.Catalogos.Contracts.CrearCatalogoMatricesDto("CAT_N5_RBAC_10", "Catálogo módulo 10", "CAPTURA"),
            1001, SystemRoles.Administrador, "10");
        Assert.Equal(HttpStatusCode.OK, only10AdminCreate.StatusCode);
        _output.WriteLine("ISSUE65_XE_RBAC_MODULE10_ONLY=PASS");

        // Governed mode active on admin endpoint.
        var govAdminResp = await SendCatalogoAsync(http, HttpMethod.Get, "/api/catalogos/matrices/biblioteca/administracion", 1001, SystemRoles.Administrador);
        Assert.Equal(HttpStatusCode.OK, govAdminResp.StatusCode);
        Assert.Contains("\"flujoGobernadoDisponible\":true", await govAdminResp.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);

        // 1. Create catalog A WITHOUT opening any form -> DRAFT, CAT_ACTIVO=0.
        var createAResp = await SendCatalogoJsonAsync(http, HttpMethod.Post, "/api/catalogos/matrices",
            new RL.API.Features.Catalogos.Contracts.CrearCatalogoMatricesDto("CAT_N5_CENTRAL_A", "Canales institucionales A", "CAPTURA"),
            1001, SystemRoles.Administrador);
        Assert.Equal(HttpStatusCode.OK, createAResp.StatusCode);
        long catAId = JsonSerializer.Deserialize<long>(await createAResp.Content.ReadAsStringAsync(), WebJson);
        Assert.True(catAId > 0);
        Assert.Equal("DRAFT", await ScalarTextAsync(verifyConn, "SELECT CAT_ESTADO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", catAId)));
        Assert.Equal(0, await ScalarIntAsync(verifyConn, "SELECT CAT_ACTIVO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", catAId)));

        // Edit draft name, add/edit/reorder/toggle elements.
        var editAResp = await SendCatalogoJsonAsync(http, HttpMethod.Put, $"/api/catalogos/matrices/{catAId}",
            new RL.API.Features.Catalogos.Contracts.ActualizarCatalogoMatricesDto("Canales institucionales A v1", false, "CAPTURA"),
            1001, SystemRoles.Administrador);
        Assert.Equal(HttpStatusCode.OK, editAResp.StatusCode);
        Assert.True(JsonSerializer.Deserialize<bool>(await editAResp.Content.ReadAsStringAsync(), WebJson));

        var elem1Resp = await SendCatalogoJsonAsync(http, HttpMethod.Post, $"/api/catalogos/matrices/{catAId}/elementos",
            new RL.API.Features.Catalogos.Contracts.CrearElementoCatalogoMatricesDto("E1", "Agencia", 1),
            1001, SystemRoles.Administrador);
        Assert.Equal(HttpStatusCode.OK, elem1Resp.StatusCode);
        long elem1Id = JsonSerializer.Deserialize<long>(await elem1Resp.Content.ReadAsStringAsync(), WebJson);
        var elem2Resp = await SendCatalogoJsonAsync(http, HttpMethod.Post, $"/api/catalogos/matrices/{catAId}/elementos",
            new RL.API.Features.Catalogos.Contracts.CrearElementoCatalogoMatricesDto("E2", "Banca digital", 2),
            1001, SystemRoles.Administrador);
        Assert.Equal(HttpStatusCode.OK, elem2Resp.StatusCode);
        long elem2Id = JsonSerializer.Deserialize<long>(await elem2Resp.Content.ReadAsStringAsync(), WebJson);
        Assert.True(elem1Id > 0 && elem2Id > 0);

        // Toggle element inactive then active and update order.
        var updElem = await SendCatalogoJsonAsync(http, HttpMethod.Put, $"/api/catalogos/matrices/elementos/{elem2Id}",
            new RL.API.Features.Catalogos.Contracts.ActualizarElementoCatalogoMatricesDto("Banca en línea", 2, true),
            1001, SystemRoles.Administrador);
        Assert.Equal(HttpStatusCode.OK, updElem.StatusCode);
        Assert.True(JsonSerializer.Deserialize<bool>(await updElem.Content.ReadAsStringAsync(), WebJson));

        // Reordering is exercised through the real HTTP endpoint and verified from
        // the physical rows. Stale and foreign identities are no-ops; an injected
        // audit failure rolls the swap back without a partial order update.
        int reorderAuditsBefore = await ScalarIntAsync(verifyConn,
            "SELECT COUNT(*) FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_CATALOGOS' AND AUD_REGISTRO_ID=:id AND AUD_ACCION='UPDATE' AND DBMS_LOB.INSTR(AUD_DATOS_NVO,'CATALOG_ELEMENTS_REORDERED')>0",
            ("id", catAId));
        using (var reorder = await SendCatalogoJsonAsync(http, HttpMethod.Post, $"/api/catalogos/matrices/{catAId}/elementos/reordenar",
            new RL.API.Features.Catalogos.Contracts.ReordenarElementosCatalogoMatricesDto(elem1Id, elem2Id, 1, 2),
            1001, SystemRoles.Administrador))
        {
            Assert.Equal(HttpStatusCode.OK, reorder.StatusCode);
            Assert.True(JsonSerializer.Deserialize<bool>(await reorder.Content.ReadAsStringAsync(), WebJson));
        }
        Assert.Equal(2, await ScalarIntAsync(verifyConn, "SELECT ELE_ORDEN FROM RL_MR_ELEMENTOS_CATALOGO WHERE ELE_ID=:id", ("id", elem1Id)));
        Assert.Equal(1, await ScalarIntAsync(verifyConn, "SELECT ELE_ORDEN FROM RL_MR_ELEMENTOS_CATALOGO WHERE ELE_ID=:id", ("id", elem2Id)));
        Assert.Equal(reorderAuditsBefore + 1, await ScalarIntAsync(verifyConn,
            "SELECT COUNT(*) FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_CATALOGOS' AND AUD_REGISTRO_ID=:id AND AUD_ACCION='UPDATE' AND DBMS_LOB.INSTR(AUD_DATOS_NVO,'CATALOG_ELEMENTS_REORDERED')>0",
            ("id", catAId)));

        using (var staleReorder = await SendCatalogoJsonAsync(http, HttpMethod.Post, $"/api/catalogos/matrices/{catAId}/elementos/reordenar",
            new RL.API.Features.Catalogos.Contracts.ReordenarElementosCatalogoMatricesDto(elem1Id, elem2Id, 1, 2),
            1001, SystemRoles.Administrador))
        {
            Assert.Equal(HttpStatusCode.OK, staleReorder.StatusCode);
            Assert.False(JsonSerializer.Deserialize<bool>(await staleReorder.Content.ReadAsStringAsync(), WebJson));
        }
        using (var foreignReorder = await SendCatalogoJsonAsync(http, HttpMethod.Post, $"/api/catalogos/matrices/{catAId}/elementos/reordenar",
            new RL.API.Features.Catalogos.Contracts.ReordenarElementosCatalogoMatricesDto(elem1Id, 999999999L, 2, 1),
            1001, SystemRoles.Administrador))
        {
            Assert.Equal(HttpStatusCode.OK, foreignReorder.StatusCode);
            Assert.False(JsonSerializer.Deserialize<bool>(await foreignReorder.Content.ReadAsStringAsync(), WebJson));
        }
        auditToggle.FailNextSharedWrite = true;
        using (var rollbackReorder = await SendCatalogoJsonAsync(http, HttpMethod.Post, $"/api/catalogos/matrices/{catAId}/elementos/reordenar",
            new RL.API.Features.Catalogos.Contracts.ReordenarElementosCatalogoMatricesDto(elem1Id, elem2Id, 2, 1),
            1001, SystemRoles.Administrador))
        {
            Assert.False(rollbackReorder.IsSuccessStatusCode);
        }
        Assert.Equal(2, await ScalarIntAsync(verifyConn, "SELECT ELE_ORDEN FROM RL_MR_ELEMENTOS_CATALOGO WHERE ELE_ID=:id", ("id", elem1Id)));
        Assert.Equal(1, await ScalarIntAsync(verifyConn, "SELECT ELE_ORDEN FROM RL_MR_ELEMENTOS_CATALOGO WHERE ELE_ID=:id", ("id", elem2Id)));

        // Duplicate code with divergent metadata rejected (HTTP 409).
        var dupAResp = await SendCatalogoJsonAsync(http, HttpMethod.Post, "/api/catalogos/matrices",
            new RL.API.Features.Catalogos.Contracts.CrearCatalogoMatricesDto("cat_n5_central_a", "Nombre distinto", "CAPTURA"),
            1001, SystemRoles.Administrador);
        Assert.Equal(HttpStatusCode.Conflict, dupAResp.StatusCode);

        // The administrator who created the catalog may also approve it after its review transition.
        var revAResp = await SendCatalogoJsonAsync(http, HttpMethod.Post, $"/api/catalogos/matrices/{catAId}/revision",
            new RL.API.Features.Catalogos.Contracts.CatalogoAprobacionDto("Revisión A v1"), 1001, SystemRoles.Administrador);
        Assert.Equal(HttpStatusCode.OK, revAResp.StatusCode);
        Assert.True(JsonSerializer.Deserialize<bool>(await revAResp.Content.ReadAsStringAsync(), WebJson));

        var selfApprove = await SendCatalogoJsonAsync(http, HttpMethod.Post, $"/api/catalogos/matrices/{catAId}/aprobar",
            new RL.API.Features.Catalogos.Contracts.CatalogoAprobacionDto("Autoaprobación"), 1001, SystemRoles.Administrador);
        Assert.Equal(HttpStatusCode.OK, selfApprove.StatusCode);
        Assert.True(JsonSerializer.Deserialize<bool>(await selfApprove.Content.ReadAsStringAsync(), WebJson));
        Assert.Equal("APPROVED", await ScalarTextAsync(verifyConn, "SELECT CAT_ESTADO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", catAId)));
        Assert.Equal(1001, await ScalarLongAsync(verifyConn, "SELECT CAT_APROBADOR_ID FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", catAId)));
        Assert.Equal(1, await ScalarIntAsync(verifyConn, "SELECT COUNT(*) FROM RL_MR_CATALOGOS_REVISIONES WHERE CREV_CATALOGO_ID=:id AND CREV_VERSION=1", ("id", catAId)));

        // Create v2 draft from v1 -> v1 stays immutable & active; approve v2 -> v1 retired with historical snapshot intact.
        var ver2Resp = await SendCatalogoAsync(http, HttpMethod.Post, $"/api/catalogos/matrices/{catAId}/versiones", 1001, SystemRoles.Administrador);
        Assert.Equal(HttpStatusCode.OK, ver2Resp.StatusCode);
        long catAV2Id = JsonSerializer.Deserialize<long>(await ver2Resp.Content.ReadAsStringAsync(), WebJson);
        Assert.True(catAV2Id > 0 && catAV2Id != catAId);
        Assert.Equal("APPROVED", await ScalarTextAsync(verifyConn, "SELECT CAT_ESTADO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", catAId)));

        Assert.Equal(HttpStatusCode.OK, (await SendCatalogoJsonAsync(http, HttpMethod.Post, $"/api/catalogos/matrices/{catAV2Id}/elementos",
            new RL.API.Features.Catalogos.Contracts.CrearElementoCatalogoMatricesDto("E3", "Corresponsal", 3),
            1001, SystemRoles.Administrador)).StatusCode);
        Assert.Equal(1001, await ScalarLongAsync(verifyConn, "SELECT CAT_CREADOR_ID FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", catAV2Id)));
        Assert.Equal(HttpStatusCode.OK, (await SendCatalogoJsonAsync(http, HttpMethod.Post, $"/api/catalogos/matrices/{catAV2Id}/revision",
            new RL.API.Features.Catalogos.Contracts.CatalogoAprobacionDto("Envío por ANALISTA con módulo efectivo"), 1005, "Analista")).StatusCode);
        Assert.Equal("IN_REVIEW", await ScalarTextAsync(verifyConn, "SELECT CAT_ESTADO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", catAV2Id)));
        Assert.Equal(1001, await ScalarLongAsync(verifyConn, "SELECT CAT_CREADOR_ID FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", catAV2Id)));
        Assert.Equal(HttpStatusCode.OK, (await SendCatalogoJsonAsync(http, HttpMethod.Post, $"/api/catalogos/matrices/{catAV2Id}/aprobar",
            new RL.API.Features.Catalogos.Contracts.CatalogoAprobacionDto("Aprobado A v2"), 1003, SystemRoles.Administrador)).StatusCode);
        Assert.Equal("RETIRED", await ScalarTextAsync(verifyConn, "SELECT CAT_ESTADO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", catAId)));
        Assert.Equal("APPROVED", await ScalarTextAsync(verifyConn, "SELECT CAT_ESTADO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", catAV2Id)));
        Assert.Equal(1, await ScalarIntAsync(verifyConn, "SELECT COUNT(*) FROM RL_MR_CATALOGOS_REVISIONES WHERE CREV_CATALOGO_ID=:id", ("id", catAId)));
        Assert.Equal(1, await ScalarIntAsync(verifyConn, "SELECT COUNT(*) FROM RL_MR_CATALOGOS_REVISIONES WHERE CREV_CATALOGO_ID=:id", ("id", catAV2Id)));

        // Audit failure rollback on catalog creation -> zero ghost rows!
        int catCountBeforeRb = await ScalarIntAsync(verifyConn, "SELECT COUNT(*) FROM RL_MR_CATALOGOS");
        auditToggle.FailNextSharedWrite = true;
        var rbCat = await SendCatalogoJsonAsync(http, HttpMethod.Post, "/api/catalogos/matrices",
            new RL.API.Features.Catalogos.Contracts.CrearCatalogoMatricesDto("CAT_N5_AUDIT_RB", "Rollback Auditoría", "CAPTURA"),
            1001, SystemRoles.Administrador);
        Assert.False(rbCat.IsSuccessStatusCode);
        Assert.Equal(catCountBeforeRb, await ScalarIntAsync(verifyConn, "SELECT COUNT(*) FROM RL_MR_CATALOGOS"));

        // 2. Two independent synthetic families created through REAL HTTP API endpoints:
        // Verify opt-in creation leaves generic drafts with catalogos=[], zero automatic catalog materialization!
        var fam1Resp = await SendJsonAsync(http, HttpMethod.Post, "/api/matrices-riesgos/familias",
            new CrearFamiliaFormularioDto { FamCodigo = "FAM_N5_OPT_1", FamNombre = "Familia Optativa 1", FamDescripcion = "Familia sintética 1" },
            1001, SystemRoles.Administrador);
        Assert.Equal(HttpStatusCode.OK, fam1Resp.StatusCode);
        long fam1Id = await ReadDataAsync<long>(fam1Resp);
        var fam2Resp = await SendJsonAsync(http, HttpMethod.Post, "/api/matrices-riesgos/familias",
            new CrearFamiliaFormularioDto { FamCodigo = "FAM_N5_OPT_2", FamNombre = "Familia Optativa 2", FamDescripcion = "Familia sintética 2" },
            1001, SystemRoles.Administrador);
        Assert.Equal(HttpStatusCode.OK, fam2Resp.StatusCode);
        long fam2Id = await ReadDataAsync<long>(fam2Resp);
        Assert.True(fam1Id > 0 && fam2Id > 0 && fam1Id != fam2Id);

        static string BuildZeroResourcesJson(string codigoFormulario) => JsonSerializer.Serialize(new
        {
            codigoFormulario,
            nombreFormulario = "Formulario genérico manual",
            secciones = new[]
            {
                new
                {
                    clave = "sec_datos",
                    titulo = "Datos generales",
                    orden = 1,
                    campos = new object[]
                    {
                        new { clave = "nombre_cliente", etiqueta = "Nombre", tipo = "texto", obligatorio = true, soloLectura = false },
                        new { clave = "monto_operacion", etiqueta = "Monto", tipo = "numero", obligatorio = false, soloLectura = false },
                        new { clave = "fecha_registro", etiqueta = "Fecha", tipo = "fecha", obligatorio = false, soloLectura = false }
                    }
                }
            },
            catalogos = Array.Empty<object>()
        });

        // Negative contract test: mismatched codigoFormulario between query string and JSON body MUST return 400 BadRequest.
        using var mismatchedDraftReq = new HttpRequestMessage(HttpMethod.Post, $"/api/matrices-riesgos/formularios/borrador?familiaId={fam1Id}&codigoFormulario=GEN_OPT_1")
        {
            Content = new StringContent(BuildZeroResourcesJson("GEN_SIN_RECURSOS"), Encoding.UTF8, "application/json")
        };
        mismatchedDraftReq.Headers.Add("X-Test-UserId", "1001");
        mismatchedDraftReq.Headers.Add("X-Test-Role", SystemRoles.Administrador);
        mismatchedDraftReq.Headers.Add("X-Test-Modulos", "10");
        var mismatchedDraftResp = await http.SendAsync(mismatchedDraftReq);
        Assert.Equal(HttpStatusCode.BadRequest, mismatchedDraftResp.StatusCode);

        using var draft1Req = new HttpRequestMessage(HttpMethod.Post, $"/api/matrices-riesgos/formularios/borrador?familiaId={fam1Id}&codigoFormulario=GEN_OPT_1")
        {
            Content = new StringContent(BuildZeroResourcesJson("GEN_OPT_1"), Encoding.UTF8, "application/json")
        };
        draft1Req.Headers.Add("X-Test-UserId", "1001");
        draft1Req.Headers.Add("X-Test-Role", SystemRoles.Administrador);
        draft1Req.Headers.Add("X-Test-Modulos", "10");
        var draft1Resp = await http.SendAsync(draft1Req);
        Assert.Equal(HttpStatusCode.OK, draft1Resp.StatusCode);
        long form1Id = await ReadDataAsync<long>(draft1Resp);

        using var draft2Req = new HttpRequestMessage(HttpMethod.Post, $"/api/matrices-riesgos/formularios/borrador?familiaId={fam2Id}&codigoFormulario=GEN_OPT_2")
        {
            Content = new StringContent(BuildZeroResourcesJson("GEN_OPT_2"), Encoding.UTF8, "application/json")
        };
        draft2Req.Headers.Add("X-Test-UserId", "1001");
        draft2Req.Headers.Add("X-Test-Role", SystemRoles.Administrador);
        draft2Req.Headers.Add("X-Test-Modulos", "10");
        var draft2Resp = await http.SendAsync(draft2Req);
        Assert.Equal(HttpStatusCode.OK, draft2Resp.StatusCode);
        long form2Id = await ReadDataAsync<long>(draft2Resp);

        // Re-read BOTH drafts through REAL GET /api/matrices-riesgos/formularios/{id}: both MUST have 0 catalogs (opt-in)!
        var getForm1Before = await SendAsync(http, HttpMethod.Get, $"/api/matrices-riesgos/formularios/{form1Id}", 1001, SystemRoles.Administrador);
        Assert.Equal(HttpStatusCode.OK, getForm1Before.StatusCode);
        VersionFormularioDto form1DtoBefore = await ReadDataAsync<VersionFormularioDto>(getForm1Before);
        Assert.Empty(JsonNode.Parse(form1DtoBefore.VerJson)!["catalogos"]!.AsArray());

        var getForm2Before = await SendAsync(http, HttpMethod.Get, $"/api/matrices-riesgos/formularios/{form2Id}", 1001, SystemRoles.Administrador);
        Assert.Equal(HttpStatusCode.OK, getForm2Before.StatusCode);
        VersionFormularioDto form2DtoBefore = await ReadDataAsync<VersionFormularioDto>(getForm2Before);
        Assert.Empty(JsonNode.Parse(form2DtoBefore.VerJson)!["catalogos"]!.AsArray());

        // Central library read sees CAT_N5_CENTRAL_A v2; neither draft 1 nor draft 2 changed its VER_HASH.
        var libResp = await SendCatalogoAsync(http, HttpMethod.Get, "/api/catalogos/matrices/biblioteca", 1001, SystemRoles.Administrador);
        Assert.Equal(HttpStatusCode.OK, libResp.StatusCode);
        var libCatalogs = JsonSerializer.Deserialize<List<CatalogLibraryDto>>(await libResp.Content.ReadAsStringAsync(), WebJson)!;
        CatalogLibraryDto catALib = Assert.Single(libCatalogs, c => c.Codigo == "CAT_N5_CENTRAL_A");
        Assert.NotNull(catALib.Snapshot);
        Assert.Equal(2, catALib.Version);
        Assert.Equal(3, catALib.Elementos.Count);
        string centralSnapshotJsonBefore = await ScalarTextAsync(verifyConn,
            "SELECT r.CREV_SNAPSHOT_JSON FROM RL_MR_CATALOGOS_REVISIONES r WHERE r.CREV_CATALOGO_ID=:catalogId AND r.CREV_VERSION=:version",
            ("catalogId", catALib.Id), ("version", catALib.Version));
        int centralRevisionCountBefore = await ScalarIntAsync(verifyConn,
            "SELECT COUNT(*) FROM RL_MR_CATALOGOS_REVISIONES WHERE CREV_CATALOGO_ID=:catalogId", ("catalogId", catALib.Id));
        Assert.Equal(form1DtoBefore.VerHash, await ScalarTextAsync(verifyConn, "SELECT VER_HASH FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=:id", ("id", form1Id)));
        Assert.Equal(form2DtoBefore.VerHash, await ScalarTextAsync(verifyConn, "SELECT VER_HASH FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=:id", ("id", form2Id)));

        // Associate CAT_N5_CENTRAL_A ONLY in Family 1 draft via REAL PUT /api/matrices-riesgos/formularios/{id}/definicion-v2,
        // matching the exact canonical snapshot serialized by FormBuilderComponent + serializarCatalogo.
        JsonObject sourceSnapshotForForm = Assert.IsType<JsonObject>(catALib.Snapshot!.DeepClone());
        JsonObject sourceMetadata = sourceSnapshotForForm["metadatosOriginales"] as JsonObject ?? new JsonObject();
        sourceMetadata["catalogoId"] = catALib.Id;
        sourceMetadata["catalogoVersion"] = catALib.Version;
        sourceMetadata["catalogoHash"] = catALib.Hash;
        sourceMetadata["estadoAprobacion"] = catALib.Estado;
        if (!string.IsNullOrWhiteSpace(catALib.RolSemantico)) sourceMetadata["rolSemantico"] = catALib.RolSemantico;
        sourceSnapshotForForm["metadatosOriginales"] = sourceMetadata;
        JsonObject centralReferenceForForm = new()
        {
            ["codigo"] = catALib.Codigo,
            ["nombre"] = catALib.Nombre,
            ["elementosFuente"] = "elementos",
            ["elementos"] = sourceSnapshotForForm["elementos"]?.DeepClone(),
            ["metadatosOriginales"] = sourceSnapshotForForm
        };
        string form1WithA = JsonSerializer.Serialize(new
        {
            codigoFormulario = "GEN_OPT_1",
            nombreFormulario = "Formulario con catálogo A",
            secciones = new[]
            {
                new
                {
                    clave = "sec_datos",
                    titulo = "Datos generales",
                    orden = 1,
                    campos = new object[]
                    {
                        new { clave = "canal", etiqueta = "Canal", tipo = "selector-catalogo", codigoCatalogo = "CAT_N5_CENTRAL_A", obligatorio = true, soloLectura = false }
                    }
                }
            },
            catalogos = new[] { centralReferenceForForm }
        });
        var saveForm1Resp = await SendJsonAsync(http, HttpMethod.Put, $"/api/matrices-riesgos/formularios/{form1Id}/definicion-v2",
            new ActualizarBorradorFormularioDto { JsonConfig = form1WithA, HashEsperado = form1DtoBefore.VerHash, CatalogosRetirar = [] },
            1001, SystemRoles.Administrador);
        Assert.Equal(HttpStatusCode.OK, saveForm1Resp.StatusCode);

        // Re-read Family 1 draft via REAL GET endpoint: verifies ONLY CAT_N5_CENTRAL_A was persisted.
        var getForm1After = await SendAsync(http, HttpMethod.Get, $"/api/matrices-riesgos/formularios/{form1Id}", 1001, SystemRoles.Administrador);
        Assert.Equal(HttpStatusCode.OK, getForm1After.StatusCode);
        VersionFormularioDto form1DtoAfter = await ReadDataAsync<VersionFormularioDto>(getForm1After);
        JsonArray form1CatsAfter = JsonNode.Parse(form1DtoAfter.VerJson)!["catalogos"]!.AsArray();
        Assert.Single(form1CatsAfter);
        Assert.Equal("CAT_N5_CENTRAL_A", form1CatsAfter[0]!["codigo"]!.GetValue<string>());
        Assert.True(JsonNode.DeepEquals(sourceSnapshotForForm["elementos"], form1CatsAfter[0]!["elementos"]),
            "La referencia guardada debe conservar el snapshot completo de elementos recibido desde la biblioteca central.");
        Assert.Equal(catALib.Version, await ScalarIntAsync(verifyConn,
            "SELECT CAT_VERSION FROM RL_MR_CATALOGOS WHERE CAT_ID=:catalogId", ("catalogId", catALib.Id)));
        Assert.Equal(catALib.Hash, await ScalarTextAsync(verifyConn,
            "SELECT CAT_HASH FROM RL_MR_CATALOGOS WHERE CAT_ID=:catalogId", ("catalogId", catALib.Id)));
        Assert.Equal(centralRevisionCountBefore, await ScalarIntAsync(verifyConn,
            "SELECT COUNT(*) FROM RL_MR_CATALOGOS_REVISIONES WHERE CREV_CATALOGO_ID=:catalogId", ("catalogId", catALib.Id)));
        Assert.Equal(centralSnapshotJsonBefore, await ScalarTextAsync(verifyConn,
            "SELECT r.CREV_SNAPSHOT_JSON FROM RL_MR_CATALOGOS_REVISIONES r WHERE r.CREV_CATALOGO_ID=:catalogId AND r.CREV_VERSION=:version",
            ("catalogId", catALib.Id), ("version", catALib.Version)));

        // Publish the opted-in draft and query the durable catalog usage endpoint.
        // The assertion is against the persisted form identity, revision and field;
        // it does not accept an empty or synthetic usage response.
        var publishForm1Resp = await SendAsync(http, HttpMethod.Post, $"/api/matrices-riesgos/formularios/{form1Id}/publicar", 1001, SystemRoles.Administrador);
        Assert.Equal(HttpStatusCode.OK, publishForm1Resp.StatusCode);
        Assert.Equal("PUBLISHED", await ScalarTextAsync(verifyConn, "SELECT VER_ESTADO FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=:id", ("id", form1Id)));
        var catalogUsages = await ReadDataAsync<List<RecursoCalculoUsoDto>>(
            await SendAsync(http, HttpMethod.Get, $"/api/matrices-riesgos/configuracion-calculo/recursos/CATALOG/{catALib.Id}/usos", 1004, SystemRoles.Administrador));
        RecursoCalculoUsoDto formCatalogUsage = Assert.Single(catalogUsages.Where(u =>
            u.ConsumidorTipo == "FORMULARIO" && u.VersionFormularioId == form1Id && u.ConsumidorCodigo == "GEN_OPT_1"));
        Assert.Equal("CAMPO_CATALOGO", formCatalogUsage.TipoRelacion);
        Assert.Equal("canal", formCatalogUsage.CampoClave);
        Assert.Null(formCatalogUsage.PublicacionId);

        // Family 2 draft remains untouched: 0 catalogs, identical VER_HASH, 0 FUS, and real API publication succeeds with 0 resources!
        var validator = new FormularioValidador();
        Assert.True((await validator.ValidarDefinicionPublicableAsync(form1DtoAfter.VerJson)).Valido);
        Assert.True((await validator.ValidarDefinicionPublicableAsync(form2DtoBefore.VerJson)).Valido);
        Assert.Equal(form2DtoBefore.VerHash, await ScalarTextAsync(verifyConn, "SELECT VER_HASH FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=:id", ("id", form2Id)));
        Assert.Equal(0, await ScalarIntAsync(verifyConn, "SELECT COUNT(*) FROM RL_MR_FORMULA_USOS WHERE FUS_VERSION_FORMULARIO_ID=:id", ("id", form2Id)));

        var publishForm2Resp = await SendAsync(http, HttpMethod.Post, $"/api/matrices-riesgos/formularios/{form2Id}/publicar", 1001, SystemRoles.Administrador);
        Assert.Equal(HttpStatusCode.OK, publishForm2Resp.StatusCode);
        Assert.Equal("PUBLISHED", await ScalarTextAsync(verifyConn, "SELECT VER_ESTADO FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=:id", ("id", form2Id)));
        Assert.Equal(1, await ScalarIntAsync(verifyConn, "SELECT VER_VIGENTE FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=:id", ("id", form2Id)));
        Assert.Equal(0, await ScalarIntAsync(verifyConn, "SELECT COUNT(*) FROM RL_MR_FORMULA_USOS WHERE FUS_VERSION_FORMULARIO_ID=:id", ("id", form2Id)));

        // Create catalog B centrally (DRAFT) -> visible in admin list (pending), EXCLUDED from executable /biblioteca, without creating new form versions!
        var createBResp = await SendCatalogoJsonAsync(http, HttpMethod.Post, "/api/catalogos/matrices",
            new RL.API.Features.Catalogos.Contracts.CrearCatalogoMatricesDto("CAT_N5_CENTRAL_B", "Segmento B", "CAPTURA"),
            1001, SystemRoles.Administrador);
        Assert.Equal(HttpStatusCode.OK, createBResp.StatusCode);
        long catBId = JsonSerializer.Deserialize<long>(await createBResp.Content.ReadAsStringAsync(), WebJson);
        var adminAfterB = await SendCatalogoAsync(http, HttpMethod.Get, "/api/catalogos/matrices/biblioteca/administracion", 1001, SystemRoles.Administrador);
        Assert.Contains("CAT_N5_CENTRAL_B", await adminAfterB.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        var libAfterB = await SendCatalogoAsync(http, HttpMethod.Get, "/api/catalogos/matrices/biblioteca", 1001, SystemRoles.Administrador);
        Assert.Equal(HttpStatusCode.OK, libAfterB.StatusCode);
        Assert.DoesNotContain("CAT_N5_CENTRAL_B", await libAfterB.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        // Retiring referenced CAT_N5_CENTRAL_A (used by real API draft form1Id) MUST be blocked (HTTP 409); retiring unreferenced B succeeds!
        var retireBlocked = await SendCatalogoJsonAsync(http, HttpMethod.Post, $"/api/catalogos/matrices/{catAV2Id}/retirar",
            new RL.API.Features.Catalogos.Contracts.CatalogoAprobacionDto("Intento retiro en uso"), 1004, SystemRoles.Administrador);
        Assert.Equal(HttpStatusCode.Conflict, retireBlocked.StatusCode);

        var retireBOk = await SendCatalogoJsonAsync(http, HttpMethod.Post, $"/api/catalogos/matrices/{catBId}/retirar",
            new RL.API.Features.Catalogos.Contracts.CatalogoAprobacionDto("Retiro seguro B"), 1004, SystemRoles.Administrador);
        Assert.Equal(HttpStatusCode.OK, retireBOk.StatusCode);
        Assert.Equal("RETIRED", await ScalarTextAsync(verifyConn, "SELECT CAT_ESTADO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", catBId)));

        // DBA rollback script 70 MUST fail closed (ORA-20741) when governed drafts/approved rows exist!
        OracleException rbBlocked = await Assert.ThrowsAsync<OracleException>(() =>
            ExecutePlSqlScriptAsync(schemaConn, "database/19_matrices_riesgos/transicion/70_rollback_catalogos_gobernanza_propuesta.sql"));
        AssertOracleErrorCode(rbBlocked, 20741, "DBA Rollback 70 fail-closed protection");
        _output.WriteLine("ISSUE65_XE_DBA_CLI_EXIT_0_1_2=PASS");
    }

    private static async Task<T> ReadDataAsync<T>(HttpResponseMessage response)
    {
        using (response)
        {
            string raw = await response.Content.ReadAsStringAsync();
            using JsonDocument doc = JsonDocument.Parse(raw);
            return JsonSerializer.Deserialize<T>(doc.RootElement.GetProperty("datos").GetRawText(), WebJson)
                ?? throw new InvalidOperationException($"Empty 'datos' payload: {raw}");
        }
    }

    private static async Task<List<CatalogLibraryDto>> ReadCatalogInventoryAsync(HttpClient http, bool incluirInactivos, long userId)
    {
        using HttpResponseMessage response = await SendCatalogoAsync(http, HttpMethod.Get,
            $"/api/catalogos/matrices?incluirInactivos={incluirInactivos.ToString().ToLowerInvariant()}", userId, SystemRoles.Administrador);
        string raw = await response.Content.ReadAsStringAsync();
        return JsonSerializer.Deserialize<List<CatalogLibraryDto>>(raw, WebJson)
            ?? throw new InvalidOperationException($"Empty catalog inventory payload: {raw}");
    }

    private static async Task ExecutePlSqlScriptAsync(OracleConnection conn, string relativePath, IReadOnlyDictionary<string, string>? substitutions = null)
    {
        string fullPath = Path.Combine(FindRepositoryRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
        string raw = (await File.ReadAllTextAsync(fullPath)).Replace("\r\n", "\n").Replace("\r", "\n");
        string[] lines = raw.Split('\n');
        int start = Array.FindIndex(lines, l => l.TrimStart().StartsWith("DECLARE", StringComparison.OrdinalIgnoreCase));
        int end = Array.FindIndex(lines, start + 1, l => l.Trim() == "/");
        if (start < 0 || end <= start)
            throw new InvalidOperationException($"Could not locate PL/SQL block in {relativePath}.");
        string block = string.Join("\n", lines[start..end]);
        if (substitutions is not null)
        {
            foreach ((string token, string value) in substitutions)
                block = block.Replace(token, value, StringComparison.Ordinal);
        }
        await ExecuteAsync(conn, block);
    }

    private static string ComputeNodeSha256(string json)
    {
        JsonNode node = JsonNode.Parse(json) ?? throw new InvalidOperationException("Invalid JSON");
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(node.ToJsonString()))).ToLowerInvariant();
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AGENTS.md"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }

    private static string ReplaceCredentials(string connectionString, string userId, string password)
    {
        var csb = new OracleConnectionStringBuilder(connectionString)
        {
            UserID = userId,
            Password = password,
            Pooling = false
        };
        return csb.ConnectionString;
    }

    private static string WithoutPooling(string connectionString)
    {
        var csb = new OracleConnectionStringBuilder(connectionString) { Pooling = false };
        return csb.ConnectionString;
    }

    private static string BoundedPool(string connectionString)
    {
        var csb = new OracleConnectionStringBuilder(connectionString)
        {
            Pooling = true,
            MinPoolSize = 0,
            MaxPoolSize = 5,
            IncrPoolSize = 1
        };
        return csb.ConnectionString;
    }

    private async Task LogResourceLimitDiagnosticAsync(OracleConnection adminConn)
    {
        try
        {
            if (adminConn.State != System.Data.ConnectionState.Open) return;
            await using var cmd = new OracleCommand(
                "SELECT RESOURCE_NAME, CURRENT_UTILIZATION, MAX_UTILIZATION, LIMIT_VALUE FROM V$RESOURCE_LIMIT WHERE RESOURCE_NAME IN ('processes', 'sessions') ORDER BY RESOURCE_NAME",
                adminConn);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                _output.WriteLine($"ISSUE65_XE_DIAG_RESOURCE_LIMIT={reader.GetString(0)} current={reader.GetValue(1)} max={reader.GetValue(2)} limit={reader.GetValue(3)}");
            }
        }
        catch (Exception ex)
        {
            _output.WriteLine($"ISSUE65_XE_DIAG_RESOURCE_LIMIT_UNAVAILABLE={ex.GetType().Name}");
        }
    }

    private static OracleConnection CreateConnection(string connectionString) =>
        new(WithoutPooling(connectionString)) { UseHourOffsetForUnsupportedTimezone = true };

    private static async Task OpenWithRetryAsync(OracleConnection connection)
    {
        for (int attempt = 1; attempt <= 5; attempt++)
        {
            try { await connection.OpenAsync(); return; }
            catch (OracleException) when (attempt < 5) { await Task.Delay(attempt * 500); }
        }
    }

    private static async Task ExecuteAsync(OracleConnection connection, string sql, params (string Name, object Value)[] parameters)
    {
        await using var cmd = new OracleCommand(sql, connection) { BindByName = true };
        foreach ((string name, object value) in parameters) cmd.Parameters.Add(new OracleParameter(name, value));
        await cmd.ExecuteNonQueryAsync();
    }

    private static async Task InsertClobSnapshotAsync(OracleConnection connection, long revisionId, long catalogId, int version, string hash, string json)
    {
        await using var command = connection.CreateCommand();
        command.BindByName = true;
        command.CommandText = "INSERT INTO RL_MR_CATALOGOS_REVISIONES(CREV_ID,CREV_CATALOGO_ID,CREV_VERSION,CREV_HASH,CREV_SNAPSHOT_JSON,CREV_USR_ID) VALUES(:revId,:catId,:version,:hash,:json,1001)";
        command.Parameters.Add("revId", revisionId);
        command.Parameters.Add("catId", catalogId);
        command.Parameters.Add("version", version);
        command.Parameters.Add("hash", hash);
        var clob = command.Parameters.Add("json", Oracle.ManagedDataAccess.Client.OracleDbType.Clob);
        clob.Value = json;
        await command.ExecuteNonQueryAsync();
    }

    private static async Task UpdateClobSnapshotAsync(OracleConnection connection, long revisionId, string json)
    {
        await using var command = connection.CreateCommand();
        command.BindByName = true;
        command.CommandText = "UPDATE RL_MR_CATALOGOS_REVISIONES SET CREV_SNAPSHOT_JSON=:json WHERE CREV_ID=:revId";
        var clob = command.Parameters.Add("json", Oracle.ManagedDataAccess.Client.OracleDbType.Clob);
        clob.Value = json;
        command.Parameters.Add("revId", revisionId);
        Assert.Equal(1, await command.ExecuteNonQueryAsync());
    }

    private static async Task<string> ReadClobSnapshotAsync(OracleConnection connection, long revisionId)
    {
        await using var command = connection.CreateCommand();
        command.BindByName = true;
        command.CommandText = "SELECT CREV_SNAPSHOT_JSON FROM RL_MR_CATALOGOS_REVISIONES WHERE CREV_ID=:revId";
        command.Parameters.Add("revId", revisionId);
        await using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        using var clob = reader.GetOracleClob(0);
        return clob.Value;
    }

    private static async Task<string> ReadAuditClobAsync(OracleConnection connection, long catalogId)
    {
        await using var command = connection.CreateCommand();
        command.BindByName = true;
        command.CommandText = @"SELECT AUD_DATOS_NVO FROM (
                SELECT AUD_DATOS_NVO FROM RL_AUDITORIA
                WHERE AUD_TABLA='RL_MR_CATALOGOS' AND AUD_REGISTRO_ID=:id AND AUD_ACCION='UPDATE'
                  AND DBMS_LOB.INSTR(AUD_DATOS_NVO,'CATALOG_APPROVED')>0 ORDER BY AUD_ID DESC
            ) WHERE ROWNUM=1";
        command.Parameters.Add(new OracleParameter("id", catalogId.ToString(CultureInfo.InvariantCulture)));
        await using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        using var clob = reader.GetOracleClob(0);
        return clob.Value;
    }

    private static async Task UpdateAuditClobAsync(OracleConnection connection, long auditId, string json)
    {
        await using var command = connection.CreateCommand();
        command.BindByName = true;
        command.CommandText = "UPDATE RL_AUDITORIA SET AUD_DATOS_NVO=:json WHERE AUD_ID=:id";
        command.Parameters.Add(new OracleParameter("json", Oracle.ManagedDataAccess.Client.OracleDbType.Clob) { Value = json });
        command.Parameters.Add(new OracleParameter("id", auditId));
        Assert.Equal(1, await command.ExecuteNonQueryAsync());
    }


    private static async Task<int> ScalarIntAsync(OracleConnection connection, string sql, params (string Name, object Value)[] parameters) =>
        checked((int)await ScalarLongAsync(connection, sql, parameters));

    private static async Task<long> ScalarLongAsync(OracleConnection connection, string sql, params (string Name, object Value)[] parameters)
    {
        await using var cmd = new OracleCommand(sql, connection) { BindByName = true };
        foreach ((string name, object value) in parameters) cmd.Parameters.Add(new OracleParameter(name, value));
        return Convert.ToInt64(await cmd.ExecuteScalarAsync(), CultureInfo.InvariantCulture);
    }

    private static async Task<string> ScalarTextAsync(OracleConnection connection, string sql, params (string Name, object Value)[] parameters)
    {
        await using var cmd = new OracleCommand(sql, connection) { BindByName = true };
        foreach ((string name, object value) in parameters) cmd.Parameters.Add(new OracleParameter(name, value));
        return Convert.ToString(await cmd.ExecuteScalarAsync(), CultureInfo.InvariantCulture) ?? string.Empty;
    }

    private static async Task DropSchemaUserWithRetryAsync(OracleConnection adminConn, string schemaUser)
    {
        for (int attempt = 1; attempt <= 5; attempt++)
        {
            try
            {
                await ExecuteAsync(adminConn, $"DROP USER {schemaUser} CASCADE");
                return;
            }
            catch (OracleException ex) when (ex.Number == 1940 && attempt < 5)
            {
                await Task.Delay(attempt * 400);
            }
            catch (OracleException ex) when (ex.Number == 1918)
            {
                return;
            }
        }
    }

    private sealed class AuditFailureToggle
    {
        public bool FailNextSharedWrite { get; set; }
    }

    private sealed class RecordingAuditoriaRepository : IAuditoriaRepository
    {
        public List<(string Table, string RecordId, string Action)> Actions { get; } = new();

        public Task RegistrarAsync(string tabla, string registroId, string accion, string? datosAnt, string? datosNvo, long? usrId, string? email, string? ip, string? modulo)
        {
            Actions.Add((tabla, registroId, accion));
            return Task.CompletedTask;
        }

        public Task RegistrarAsync(OracleConnection connection, OracleTransaction? transaction, string tabla, string registroId, string accion, string? datosAnt, string? datosNvo, long? usrId, string? email, string? ip, string? modulo)
        {
            Actions.Add((tabla, registroId, accion));
            return Task.CompletedTask;
        }

        public Task<(List<AuditoriaDto> Datos, int Total)> ObtenerBitacoraPaginadaAsync(int pagina, int limite, string? buscar, string? accion, string? modulo, string? tabla, DateTime? fechaInicio, DateTime? fechaFin) =>
            Task.FromResult((new List<AuditoriaDto>(), 0));
    }

    private sealed class ToggleableAuditoriaRepository : IAuditoriaRepository
    {
        private readonly IAuditoriaRepository _inner;
        private readonly AuditFailureToggle _toggle;

        public ToggleableAuditoriaRepository(IAuditoriaRepository inner, AuditFailureToggle toggle)
        {
            _inner = inner;
            _toggle = toggle;
        }

        public Task RegistrarAsync(string tabla, string registroId, string accion, string? datosAnt, string? datosNvo, long? usrId, string? email, string? ip, string? modulo) =>
            _inner.RegistrarAsync(tabla, registroId, accion, datosAnt, datosNvo, usrId, email, ip, modulo);

        public Task RegistrarAsync(OracleConnection connection, OracleTransaction? transaction, string tabla, string registroId, string accion, string? datosAnt, string? datosNvo, long? usrId, string? email, string? ip, string? modulo)
        {
            if (_toggle.FailNextSharedWrite)
            {
                _toggle.FailNextSharedWrite = false;
                throw new InvalidOperationException("Fallo sintético controlado de auditoría para verificar rollback físico.");
            }
            return _inner.RegistrarAsync(connection, transaction, tabla, registroId, accion, datosAnt, datosNvo, usrId, email, ip, modulo);
        }

        public Task<(List<AuditoriaDto> Datos, int Total)> ObtenerBitacoraPaginadaAsync(int pagina, int limite, string? buscar, string? accion, string? modulo, string? tabla, DateTime? fechaInicio, DateTime? fechaFin) =>
            _inner.ObtenerBitacoraPaginadaAsync(pagina, limite, buscar, accion, modulo, tabla, fechaInicio, fechaFin);
    }

    private sealed class HeaderTestAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public HeaderTestAuthHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
            : base(options, logger, encoder) { }

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            string userId = Request.Headers["X-Test-UserId"].FirstOrDefault() ?? "1001";
            string role = Request.Headers["X-Test-Role"].FirstOrDefault() ?? SystemRoles.Administrador;
            string modulos = Request.Headers["X-Test-Modulos"].FirstOrDefault() ?? "10";
            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, userId),
                new Claim(ClaimTypes.Role, role),
                new Claim("modulos", modulos)
            };
            var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name));
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name)));
        }
    }

    private sealed class Issue65CurrentAuthorizationStore : ICurrentUserAuthorizationStore
    {
        private static readonly CurrentUserAuthorizationSnapshot SyntheticUserWithModule10 = new(true, [10]);

        public Issue65CurrentAuthorizationStore() { }

        public Task<CurrentUserAuthorizationSnapshot?> GetCurrentAsync(long userId, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            // This host uses synthetic identities 1001–1005 and exercises the
            // calculation APIs with module 10 assigned. Role-specific mutation
            // checks remain covered by the real controller authorization gates.
            CurrentUserAuthorizationSnapshot? snapshot = userId is >= 1001 and <= 1005
                ? SyntheticUserWithModule10
                : null;
            return Task.FromResult(snapshot);
        }
    }
}
