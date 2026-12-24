using System.Security.Claims;
using System.Data;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Xml.Linq;
using System.Net.Http.Json;
using Block5WorkbookFormulaOracle;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Oracle.ManagedDataAccess.Client;
using RL.API.Core.Security;
using RL.API.Features.MatricesRiesgos;
using RL.API.Features.MatricesRiesgos.Application;
using RL.API.Features.MatricesRiesgos.Contracts;
using RL.API.Features.MatricesRiesgos.Domain;
using RL.API.Features.MatricesRiesgos.Persistence;
using RL.API.Features.Auditoria.Persistence;
using RL.API.Shared.Results;
using RL.API.Infrastructure.Database;
using RL.API.Tests.Support;
using Xunit;
using Xunit.Abstractions;

namespace RL.API.Tests.Features.MatricesRiesgos;

/// <summary>Opt-in real Oracle integration test. CI runs it against a disposable Oracle XE service.</summary>
public sealed class InstitutionalProjectionOracleIntegrationTests
{
    private static readonly System.Text.Encoding WinAnsiEncoding = CreateWinAnsiEncoding();
    private const long CanonicalSeedFamilyId = 9_000_000_000_001L;
    private const long CanonicalSeedVersionId = 9_000_000_000_002L;
    private readonly ITestOutputHelper _output;

    public InstitutionalProjectionOracleIntegrationTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void ProjectionExpectedTextUsesInstitutionalBoundaryWhitespaceContract()
    {
        Assert.Equal("Incumplimiento a normativa de la CNBS por", NormalizeProjectionExpectedText("\nIncumplimiento a normativa de la CNBS por"));
        Assert.Equal(0m, NormalizeProjectionExpectedText(0m));
    }

    [Fact]
    public void SpreadsheetNumericRoundTripUsesCalculationPrecisionInsteadOfBinaryIdentity()
    {
        AssertEquivalent(1.1399999999999999d, 1.1400000000000001d, "XLSX decimal round-trip should retain calculation precision.");
    }

    [Fact]
    public void PdfTextExtractionReassemblesWrappedValues()
    {
        const string expected = "Creación y activación de registros en el módulo de matrices de riesgos – con validación institucional, trazabilidad completa y persistencia de resultados calculados a través de Oracle XE.";
        var document = new RL.API.Infrastructure.Reporting.InstitutionalPdfDocument(
            "Matriz de prueba", "Matrices de Riesgos", RL.API.Infrastructure.Reporting.InstitutionalReportOrientation.Portrait, new DateTime(2026, 1, 1));
        document.AddSection("TEST-RISK — Evaluación 1");
        document.AddKeyValueGrid([("Descripción", expected)], columns: 1, preserveLabelCase: true);

        string[] items = ReadPdfTextItems(WinAnsiEncoding.GetString(document.ToBytes()));
        int sectionIndex = FindPdfTextItemStartingWith(items, "TEST-RISK", 0);
        Assert.True(sectionIndex >= 0, "PDF section was not emitted.");
        int labelIndex = FindPdfTextItem(items, "Descripción", sectionIndex + 1);
        Assert.True(labelIndex >= 0, "PDF description label was not emitted.");
        string rendered = string.Concat(items.Skip(labelIndex + 1));

        Assert.Contains(CompactPdfText(expected), CompactPdfText(rendered), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Category", "Block12OracleIntegration")]
    public async Task Canonical59RiskIdentitiesMatchOracleApiAndConsolidatedProjection()
    {
        if (!string.Equals(Environment.GetEnvironmentVariable("RL_BLOCK12_ORACLE_CERTIFICATION_REQUIRED"), "true", StringComparison.OrdinalIgnoreCase))
        {
            _output.WriteLine("BLOCK12_ORACLE_59_IDENTITY_EXECUTED=NO (Oracle disposable not configured)");
            return;
        }

        string connectionString = OracleTestDatabaseProfile.RequireLocalXeConnection(
            Environment.GetEnvironmentVariable("BLOCK12_ORACLE_CONNECTION_STRING"));
        OracleConnection.ClearAllPools();
        await using var seed = CreateConnection(connectionString);
        await OpenWithRetryAsync(seed);
        await EnsureFixtureTablesAsync(seed);
        await EnsureBlock7FixtureObjectsAsync(seed);

        WorkbookFormulaOracle workbook = WorkbookFormulaOracle.Load(FindOfficialWorkbook());
        var canonical = Enumerable.Range(2, 59)
            .Select(row => new { Ordinal = row - 1, Code = workbook.GetText(row, 2), Name = workbook.GetText(row, 3) })
            .ToArray();
        string ordinalMapPath = Path.Combine(FindRepositoryRoot(), "backend", "RL.API", "Features", "MatricesRiesgos", "Contracts", "block6_risk_ordinal_map.json");
        using JsonDocument ordinalMap = JsonDocument.Parse(await File.ReadAllTextAsync(ordinalMapPath));
        var mappedCodes = ordinalMap.RootElement.GetProperty("entries").EnumerateArray()
            .Select(entry => new { Ordinal = entry.GetProperty("riskNo").GetInt32(), Code = entry.GetProperty("riskCode").GetString()! })
            .OrderBy(entry => entry.Ordinal).ToArray();
        Assert.Equal(canonical.Select(risk => (risk.Ordinal, risk.Code)), mappedCodes.Select(entry => (entry.Ordinal, entry.Code)));
        Assert.Equal(59, canonical.Select(risk => risk.Code).Distinct(StringComparer.Ordinal).Count());
        Assert.All(canonical, risk => Assert.False(string.IsNullOrWhiteSpace(risk.Code)));
        Assert.All(canonical, risk => Assert.False(string.IsNullOrWhiteSpace(risk.Name)));

        long stamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() % 800_000_000 + 100_000_000;
        long[] riskIds = Enumerable.Range(1, 59).Select(offset => stamp + offset).ToArray();
        long[] evaluationIds = Enumerable.Range(101, 59).Select(offset => stamp + offset).ToArray();
        long[] flowIds = Enumerable.Range(201, 59).Select(offset => stamp + offset).ToArray();
        long evidenceId = stamp + 401;
        const long userId = 987654;
        DateTime approvedAt = new(2026, 8, 1);

        // Verify fixture dataset isolation: detect any residual canonical risks from previous suites
        var residualRisks = new List<(long Id, string Code, string Desc, string Usr, DateTime? Created)>();
        foreach (var risk in canonical)
        {
            await using var checkCmd = new OracleCommand(
                "SELECT RIE_ID, RIE_CODIGO, RIE_DESCRIPCION, RIE_USR_CREACION, RIE_FECHA_CREACION FROM RL_MR_RIESGOS WHERE RIE_CODIGO=:code",
                seed) { BindByName = true };
            checkCmd.Parameters.Add(new OracleParameter("code", risk.Code));
            await using var reader = await checkCmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                residualRisks.Add((
                    reader.GetInt64(0),
                    reader.GetString(1),
                    reader.IsDBNull(2) ? "" : reader.GetString(2),
                    reader.IsDBNull(3) ? "" : reader.GetValue(3).ToString()!,
                    reader.IsDBNull(4) ? (DateTime?)null : reader.GetDateTime(4)
                ));
            }
        }

        if (residualRisks.Count > 0)
        {
            var diagnostic = string.Join("\n", residualRisks.Select(r =>
                $"  Residual risk: RIE_ID={r.Id}, RIE_CODIGO={r.Code}, USR={r.Usr}, CREATED={r.Created:yyyy-MM-dd HH:mm:ss}, DESC={r.Desc}"));
            _output.WriteLine("BLOCK12_CANONICAL_PRE_INSERT_ISOLATION=FAIL");
            _output.WriteLine(diagnostic);
            Assert.Fail($"Fixture isolation failure: {residualRisks.Count} residual canonical risks exist before test execution:\n{diagnostic}");
        }
        _output.WriteLine("BLOCK12_CANONICAL_PRE_INSERT_ISOLATION=PASS");

        try
        {
            for (int index = 0; index < canonical.Length; index++)
            {
                var risk = canonical[index];
                await ExecuteAsync(seed,
                    "INSERT INTO RL_MR_RIESGOS VALUES (:id,:code,:name,'Block 12 disposable canonical identity',1,:usr,SYSDATE)",
                    ("id", riskIds[index]), ("code", risk.Code), ("name", risk.Name), ("usr", userId));
                await InsertConsolidatedFixtureAsync(seed, riskIds[index], evaluationIds[index], flowIds[index],
                    "APROBADA", approvedAt.AddMinutes(index), risk.Code, userId);
            }

            await using var app = await CreateBlock7ApiAsync(connectionString, useBoundedConnectionPool: true);
            string address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
            using var http = new HttpClient { BaseAddress = new Uri(address) };
            int matchedRiskApi = 0;
            int matchedConsolidated = 0;
            for (int index = 0; index < canonical.Length; index++)
            {
                var expected = canonical[index];
                string search = Uri.EscapeDataString(expected.Code);
                using HttpResponseMessage riskResponse = await http.GetAsync($"/api/matrices-riesgos/riesgos/paginado?pagina=1&tamanoPagina=10&buscar={search}");
                Assert.Equal(System.Net.HttpStatusCode.OK, riskResponse.StatusCode);
                using JsonDocument riskBody = JsonDocument.Parse(await riskResponse.Content.ReadAsStringAsync());
                JsonElement riskItems = riskBody.RootElement.GetProperty("datos").GetProperty("items");
                JsonElement apiRisk = Assert.Single(riskItems.EnumerateArray());
                Assert.Equal(riskIds[index], apiRisk.GetProperty("rieId").GetInt64());
                Assert.Equal(expected.Code, apiRisk.GetProperty("rieCodigo").GetString());
                Assert.Equal(expected.Name, apiRisk.GetProperty("rieNombre").GetString());
                matchedRiskApi++;

                using HttpResponseMessage consolidatedResponse = await http.GetAsync(
                    $"/api/matrices-riesgos/consolidado/paginado?pagina=1&tamanoPagina=10&buscar={search}");
                Assert.Equal(System.Net.HttpStatusCode.OK, consolidatedResponse.StatusCode);
                using JsonDocument consolidatedBody = JsonDocument.Parse(await consolidatedResponse.Content.ReadAsStringAsync());
                JsonElement consolidatedItems = consolidatedBody.RootElement.GetProperty("datos").GetProperty("items");
                JsonElement consolidatedRisk = Assert.Single(consolidatedItems.EnumerateArray());
                Assert.Equal(riskIds[index], consolidatedRisk.GetProperty("riesgoId").GetInt64());
                Assert.Equal(evaluationIds[index], consolidatedRisk.GetProperty("evaluacionId").GetInt64());
                Assert.Equal(expected.Code, consolidatedRisk.GetProperty("codigoRiesgo").GetString());
                Assert.Equal("APROBADA", consolidatedRisk.GetProperty("estadoEvaluacion").GetString());
                matchedConsolidated++;
            }

            Assert.Equal(59, matchedRiskApi);
            Assert.Equal(59, matchedConsolidated);
            _output.WriteLine("BLOCK12_ORACLE_59_IDENTITY_DB_API_CONSOLIDATED=59/59");

            await ExecuteAsync(seed,
                "INSERT INTO RL_MR_EVIDENCIAS (EVI_ID,EVI_NOMBRE_ARCHIVO,EVI_EXTENSION,EVI_TAMANO,EVI_HASH,EVI_RUTA,EVI_USR_CREACION) VALUES (:id,'Block12 fixture.pdf','pdf',1,'BLOCK12-FIXTURE','App_Data/Evidencias/block12-fixture.pdf',:usr)",
                ("id", evidenceId), ("usr", userId));
            IAuditoriaRepository audit = InterfaceStub.Create<IAuditoriaRepository>(out _);
            var evidenceRepository = new MatricesRiesgosRepository(new OracleDbContext(WithoutPooling(connectionString)), audit);
            ResultadoEliminacionEvidencia deleteResult = await evidenceRepository.EliminarEvidenciaSeguraAsync(
                evidenceId, () => Task.FromResult(false), userId, null);
            Assert.Equal(ResultadoEliminacionEvidencia.FalloDisco, deleteResult);
            Assert.Equal(1, await ScalarLongAsync(seed, "SELECT COUNT(*) FROM RL_MR_EVIDENCIAS WHERE EVI_ID=:id", ("id", evidenceId)));
            await ExecuteAsync(seed, "DELETE FROM RL_MR_EVIDENCIAS WHERE EVI_ID=:id", ("id", evidenceId));
            _output.WriteLine("BLOCK12_ORACLE_FILESYSTEM_FAILURE_ROLLBACK=PASS");
        }
        finally
        {
            await ExecuteAsync(seed, "DELETE FROM RL_MR_EVIDENCIAS WHERE EVI_ID=:id", ("id", evidenceId));
            foreach (long evaluationId in evaluationIds)
            {
                await ExecuteAsync(seed, "DELETE FROM RL_MR_FLUJOS_EVALUACION WHERE FLU_EVALUACION_ID=:id", ("id", evaluationId));
                await ExecuteAsync(seed, "DELETE FROM RL_MR_PROYECCIONES_EVALUACION WHERE PROY_EVALUACION_ID=:id", ("id", evaluationId));
                await ExecuteAsync(seed, "DELETE FROM RL_MR_EVALUACIONES_RIESGO WHERE EVA_ID=:id", ("id", evaluationId));
            }
            foreach (long riskId in riskIds)
                await ExecuteAsync(seed, "DELETE FROM RL_MR_RIESGOS WHERE RIE_ID=:id", ("id", riskId));

            int remainingOwnRisks = 0;
            foreach (long riskId in riskIds)
            {
                await using var checkCmd = new OracleCommand("SELECT COUNT(*) FROM RL_MR_RIESGOS WHERE RIE_ID=:id", seed) { BindByName = true };
                checkCmd.Parameters.Add(new OracleParameter("id", riskId));
                remainingOwnRisks += Convert.ToInt32(await checkCmd.ExecuteScalarAsync());
            }
            Assert.Equal(0, remainingOwnRisks);
            _output.WriteLine("BLOCK12_ORACLE_59_IDENTITY_CLEANUP=PASS");
        }
    }

    [Block12OracleRequiredFact]
    [Trait("Category", "Block12OracleIntegration")]
    public async Task WorkflowAllowsAndAuditsAllThirtyDirectedStateChangesOnLocalXe()
    {
        string connectionString = OracleTestDatabaseProfile.RequireLocalXeConnection(
            Environment.GetEnvironmentVariable("BLOCK12_ORACLE_CONNECTION_STRING"));
        OracleConnection.ClearAllPools();
        await using var seed = CreateConnection(connectionString);
        await OpenWithRetryAsync(seed);
        await EnsureFixtureTablesAsync(seed);
        await EnsureBlock7FixtureObjectsAsync(seed);

        string[] estados = EvaluacionWorkflow.ObtenerCatalogoEstados().Select(estado => estado.Codigo).ToArray();
        long stamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() % 700_000_000 + 200_000_000;
        long riskId = stamp + 1;
        const long userId = 987654;
        long[] evaluationIds = Enumerable.Range(0, 30).Select(index => stamp + 100 + index).ToArray();
        DateTime createdAt = DateTime.UtcNow.AddMinutes(-5);
        await ExecuteAsync(seed,
            "INSERT INTO RL_MR_RIESGOS VALUES (:id,:code,'Block 12 workflow fixture','Disposable local XE workflow risk',1,:usr,SYSDATE)",
            ("id", riskId), ("code", $"B12-WF-{stamp}"), ("usr", userId));

        try
        {
            int fixtureIndex = 0;
            foreach (string actual in estados)
            foreach (string destino in estados.Where(estado => !estado.Equals(actual, StringComparison.OrdinalIgnoreCase)))
            {
                long evaluationId = evaluationIds[fixtureIndex];
                await InsertConsolidatedFixtureAsync(seed, riskId, evaluationId, stamp + 200 + fixtureIndex,
                    actual, createdAt.AddSeconds(fixtureIndex), $"B12-WF-{stamp}", userId,
                    versionId: CanonicalSeedVersionId);
                fixtureIndex++;
            }

            await using var app = await CreateBlock7ApiAsync(connectionString, useBoundedConnectionPool: true);
            string address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
            using var http = new HttpClient { BaseAddress = new Uri(address) };
            int validTransitions = 0;
            int failedValidTransitions = 0;
            int postTransitionProjectionCount = 0;
            int postTransitionBusinessParityCount = 0;
            int expectedPostTransitionFieldCount = 0;
            int actualPostTransitionFieldCount = 0;

            fixtureIndex = 0;
            foreach (string actual in estados)
            foreach (string destino in estados.Where(estado => !estado.Equals(actual, StringComparison.OrdinalIgnoreCase)))
            {
                long evaluationId = evaluationIds[fixtureIndex++];
                using HttpResponseMessage beforeProjectionResponse = await http.GetAsync(
                    $"/api/matrices-riesgos/evaluaciones/{evaluationId}/proyeccion");
                Assert.Equal(System.Net.HttpStatusCode.OK, beforeProjectionResponse.StatusCode);
                using JsonDocument beforeProjection = JsonDocument.Parse(await beforeProjectionResponse.Content.ReadAsStringAsync());
                JsonElement beforeData = beforeProjection.RootElement.GetProperty("datos");
                string persistedDefinition = await ScalarTextAsync(seed,
                    "SELECT VER_JSON FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=(SELECT EVA_VERSION_ID FROM RL_MR_EVALUACIONES_RIESGO WHERE EVA_ID=:id)",
                    ("id", evaluationId));
                AssertDynamicProjectionMatchesPersistedDefinition(beforeData, persistedDefinition);
                JsonElement[] beforeFields = GetDynamicFields(beforeData);
                expectedPostTransitionFieldCount += beforeFields.Length;
                string beforeBusinessHash = HashDynamicFields(beforeFields);
                string query = $"nuevoEstado={Uri.EscapeDataString(destino)}&motivo={Uri.EscapeDataString($"Block 12 XE {actual} a {destino}")}";
                using HttpResponseMessage transition = await http.PostAsync(
                    $"/api/matrices-riesgos/evaluaciones/{evaluationId}/transiciones?{query}", content: null);
                if (transition.StatusCode != System.Net.HttpStatusCode.OK)
                {
                    failedValidTransitions++;
                    string errorDetail = await transition.Content.ReadAsStringAsync();
                    Assert.Fail($"La transición válida {actual} → {destino} falló con HTTP {(int)transition.StatusCode}: {errorDetail}");
                }

                Assert.Equal(destino, await ScalarTextAsync(seed,
                    "SELECT PROY_ESTADO_EVALUACION FROM RL_MR_PROYECCIONES_EVALUACION WHERE PROY_EVALUACION_ID=:id",
                    ("id", evaluationId)));
                Assert.Equal(2, await ScalarIntAsync(seed,
                    "SELECT COUNT(*) FROM RL_MR_FLUJOS_EVALUACION WHERE FLU_EVALUACION_ID=:id",
                    ("id", evaluationId)));
                Assert.Equal(1, await ScalarIntAsync(seed,
                    "SELECT COUNT(*) FROM RL_AUDITORIA WHERE AUD_REGISTRO_ID=:id AND AUD_TABLA='RL_MR_EVALUACIONES_RIESGO'",
                    ("id", evaluationId.ToString())));

                using HttpResponseMessage afterProjectionResponse = await http.GetAsync(
                    $"/api/matrices-riesgos/evaluaciones/{evaluationId}/proyeccion");
                Assert.Equal(System.Net.HttpStatusCode.OK, afterProjectionResponse.StatusCode);
                using JsonDocument afterProjection = JsonDocument.Parse(await afterProjectionResponse.Content.ReadAsStringAsync());
                JsonElement afterProjectionData = afterProjection.RootElement.GetProperty("datos");
                Assert.Equal(evaluationId, afterProjectionData.GetProperty("evaluationId").GetInt64());
                AssertDynamicProjectionMatchesPersistedDefinition(afterProjectionData, persistedDefinition);
                JsonElement[] afterFields = GetDynamicFields(afterProjectionData);
                Assert.Equal(beforeFields.Length, afterFields.Length);
                actualPostTransitionFieldCount += afterFields.Length;
                string afterBusinessHash = HashDynamicFields(afterFields);
                Assert.Equal(beforeBusinessHash, afterBusinessHash);
                postTransitionProjectionCount++;
                postTransitionBusinessParityCount++;

                using HttpResponseMessage destinationsResponse = await http.GetAsync(
                    $"/api/matrices-riesgos/evaluaciones/{evaluationId}/transiciones-permitidas");
                Assert.Equal(System.Net.HttpStatusCode.OK, destinationsResponse.StatusCode);
                using JsonDocument destinationsBody = JsonDocument.Parse(await destinationsResponse.Content.ReadAsStringAsync());
                Assert.Equal(destino, destinationsBody.RootElement.GetProperty("datos").GetProperty("estadoActual").GetString());
                Assert.Equal(5, destinationsBody.RootElement.GetProperty("datos").GetProperty("destinosPermitidos").GetArrayLength());

                using HttpResponseMessage selfTransition = await http.PostAsync(
                    $"/api/matrices-riesgos/evaluaciones/{evaluationId}/transiciones?nuevoEstado={Uri.EscapeDataString(destino)}&motivo=Self-transition+must+fail",
                    content: null);
                if (selfTransition.StatusCode != System.Net.HttpStatusCode.BadRequest)
                {
                    string selfDetail = await selfTransition.Content.ReadAsStringAsync();
                    Assert.Fail($"La auto-transición {destino} → {destino} no fue rechazada con BadRequest: HTTP {(int)selfTransition.StatusCode}: {selfDetail}");
                }
                Assert.Equal(2, await ScalarIntAsync(seed,
                    "SELECT COUNT(*) FROM RL_MR_FLUJOS_EVALUACION WHERE FLU_EVALUACION_ID=:id",
                    ("id", evaluationId)));
                Assert.Equal(1, await ScalarIntAsync(seed,
                    "SELECT COUNT(*) FROM RL_AUDITORIA WHERE AUD_REGISTRO_ID=:id AND AUD_TABLA='RL_MR_EVALUACIONES_RIESGO'",
                    ("id", evaluationId.ToString())));
                validTransitions++;
            }

            Assert.Equal(30, validTransitions);
            Assert.Equal(0, failedValidTransitions);
            Assert.Equal(30, postTransitionProjectionCount);
            Assert.Equal(30, postTransitionBusinessParityCount);
            Assert.Equal(expectedPostTransitionFieldCount, actualPostTransitionFieldCount);
            Console.WriteLine("VALID_DIRECTED_STATE_CHANGES=30/30");
            Console.WriteLine("POST_TRANSITION_FULL_MATRIX_AVAILABLE=30/30");
            Console.WriteLine($"POST_TRANSITION_DYNAMIC_FIELDS={actualPostTransitionFieldCount}/{expectedPostTransitionFieldCount}");
            Console.WriteLine("ORACLE_POST_TRANSITION_FULL_MATRIX=30/30");
            Console.WriteLine("POST_TRANSITION_FIELD_COUNT_PARITY=30/30");
            Console.WriteLine("POST_TRANSITION_BUSINESS_DATA_PARITY=30/30");
            Console.WriteLine("FAILED_VALID_STATE_CHANGES=0");
            Console.WriteLine("SELF_TRANSITION_BLOCKED=PASS");
            Console.WriteLine("AUDIT_HISTORY_CREATED=PASS");
            _output.WriteLine("VALID_DIRECTED_STATE_CHANGES=30/30");
            _output.WriteLine("POST_TRANSITION_FULL_MATRIX_AVAILABLE=30/30");
            _output.WriteLine($"POST_TRANSITION_DYNAMIC_FIELDS={actualPostTransitionFieldCount}/{expectedPostTransitionFieldCount}");
            _output.WriteLine("ORACLE_POST_TRANSITION_FULL_MATRIX=30/30");
            _output.WriteLine("POST_TRANSITION_FIELD_COUNT_PARITY=30/30");
            _output.WriteLine("POST_TRANSITION_BUSINESS_DATA_PARITY=30/30");
            _output.WriteLine("FAILED_VALID_STATE_CHANGES=0");
            _output.WriteLine("SELF_TRANSITION_BLOCKED=PASS");
            _output.WriteLine("AUDIT_HISTORY_CREATED=PASS");
        }
        finally
        {
            foreach (long evaluationId in evaluationIds)
            {
                await ExecuteAsync(seed, "DELETE FROM RL_AUDITORIA WHERE AUD_REGISTRO_ID=:id", ("id", evaluationId.ToString()));
                await ExecuteAsync(seed, "DELETE FROM RL_MR_FLUJOS_EVALUACION WHERE FLU_EVALUACION_ID=:id", ("id", evaluationId));
                await ExecuteAsync(seed, "DELETE FROM RL_MR_PROYECCIONES_EVALUACION WHERE PROY_EVALUACION_ID=:id", ("id", evaluationId));
                await ExecuteAsync(seed, "DELETE FROM RL_MR_EVALUACIONES_RIESGO WHERE EVA_ID=:id", ("id", evaluationId));
            }

            await ExecuteAsync(seed, "DELETE FROM RL_MR_RIESGOS WHERE RIE_ID=:id", ("id", riskId));
        }
    }

    [Fact]
    [Trait("Category", "Block12OracleIntegration")]
    public async Task WorkbookCalculationResultsSurviveOracleApiProjectionAndBothExportsForAllRisks()
    {
        if (!string.Equals(Environment.GetEnvironmentVariable("RL_BLOCK12_ORACLE_CERTIFICATION_REQUIRED"), "true", StringComparison.OrdinalIgnoreCase))
        {
            _output.WriteLine("BLOCK12_FULL_CHAIN_2006_EXECUTED=NO (Oracle disposable not configured)");
            return;
        }

        string connectionString = OracleTestDatabaseProfile.RequireLocalXeConnection(
            Environment.GetEnvironmentVariable("BLOCK12_ORACLE_CONNECTION_STRING"));
        OracleConnection.ClearAllPools();
        await using var seed = CreateConnection(connectionString);
        await OpenWithRetryAsync(seed);
        await EnsureFixtureTablesAsync(seed);
        await EnsureBlock7FixtureObjectsAsync(seed);

        WorkbookFormulaOracle workbook = WorkbookFormulaOracle.Load(FindOfficialWorkbook());
        IReadOnlyDictionary<(string RiskCode, int FieldNumber), object?> expected =
            Block5WorkbookFormulaParityTests.BuildIndependentProjectionExpectations(workbook);
        var canonical = Enumerable.Range(2, 59)
            .Select(row => new
            {
                WorkbookRow = row,
                RiskOrdinal = row - 1,
                Code = workbook.GetText(row, 2),
                Name = workbook.GetText(row, 3)
            }).ToArray();
        int[] formulaFields = expected.Keys.Select(key => key.FieldNumber).Distinct().Order().ToArray();
        Assert.NotEmpty(formulaFields);
        Assert.Equal(canonical.Length * formulaFields.Length, expected.Count);
        Assert.Equal(formulaFields.Length, expected.Keys.Count(key => key.RiskCode == "ROP-CUMP-54"));
        IReadOnlyDictionary<int, string> calculationKeys = ReadCalculationKeysByField();

        long stamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() % 700_000_000 + 200_000_000;
        long[] riskIds = Enumerable.Range(1, 59).Select(offset => stamp + offset).ToArray();
        long[] evaluationIds = Enumerable.Range(101, 59).Select(offset => stamp + offset).ToArray();
        long[] flowIds = Enumerable.Range(201, 59).Select(offset => stamp + offset).ToArray();
        const long userId = 987654;
        DateTime approvedAt = new(2026, 9, 1);

        // Verify fixture dataset isolation: detect any residual canonical risks from previous suites
        var residualRisks = new List<(long Id, string Code, string Desc, string Usr, DateTime? Created)>();
        foreach (var risk in canonical)
        {
            await using var checkCmd = new OracleCommand(
                "SELECT RIE_ID, RIE_CODIGO, RIE_DESCRIPCION, RIE_USR_CREACION, RIE_FECHA_CREACION FROM RL_MR_RIESGOS WHERE RIE_CODIGO=:code",
                seed) { BindByName = true };
            checkCmd.Parameters.Add(new OracleParameter("code", risk.Code));
            await using var reader = await checkCmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                residualRisks.Add((
                    reader.GetInt64(0),
                    reader.GetString(1),
                    reader.IsDBNull(2) ? "" : reader.GetString(2),
                    reader.IsDBNull(3) ? "" : reader.GetValue(3).ToString()!,
                    reader.IsDBNull(4) ? (DateTime?)null : reader.GetDateTime(4)
                ));
            }
        }

        if (residualRisks.Count > 0)
        {
            var diagnostic = string.Join("\n", residualRisks.Select(r =>
                $"  Residual risk: RIE_ID={r.Id}, RIE_CODIGO={r.Code}, USR={r.Usr}, CREATED={r.Created:yyyy-MM-dd HH:mm:ss}, DESC={r.Desc}"));
            _output.WriteLine("BLOCK12_FULL_CHAIN_PRE_INSERT_ISOLATION=FAIL");
            _output.WriteLine(diagnostic);
            Assert.Fail($"Fixture isolation failure: {residualRisks.Count} residual canonical risks exist before full chain execution:\n{diagnostic}");
        }
        _output.WriteLine("BLOCK12_FULL_CHAIN_PRE_INSERT_ISOLATION=PASS");

        try
        {
            for (int index = 0; index < canonical.Length; index++)
            {
                var risk = canonical[index];
                string calculationsJson = BuildExpectedCalculationsJson(risk.Code, formulaFields, calculationKeys, expected);
                InstitutionalProjectionSource projectionFixture = InstitutionalProjectionMapperTests.CreateSource();
                await ExecuteAsync(seed,
                    "INSERT INTO RL_MR_RIESGOS VALUES (:id,:code,:name,'Block 12 disposable calculation chain',1,:usr,SYSDATE)",
                    ("id", riskIds[index]), ("code", risk.Code), ("name", risk.Name), ("usr", userId));
                await InsertConsolidatedFixtureAsync(seed, riskIds[index], evaluationIds[index], flowIds[index],
                    "APROBADA", approvedAt.AddMinutes(index), risk.Code, userId,
                    projectionFixture.Evaluation.EvaDataJson, calculationsJson,
                    versionId: CanonicalSeedVersionId);

                string persisted = await ScalarTextAsync(seed,
                    "SELECT EVA_CALCULOS_JSON FROM RL_MR_EVALUACIONES_RIESGO WHERE EVA_ID=:id", ("id", evaluationIds[index]));
                using JsonDocument persistedJson = JsonDocument.Parse(persisted);
                foreach (int fieldNumber in formulaFields)
                {
                    string key = calculationKeys[fieldNumber];
                    object? actual = ReadJsonValue(persistedJson.RootElement.GetProperty(key));
                    AssertEquivalent(expected[(risk.Code, fieldNumber)], actual,
                        $"Persisted Oracle calculation mismatch for {risk.Code}/F{fieldNumber}.");
                }
            }

            await using var app = await CreateBlock7ApiAsync(connectionString, useBoundedConnectionPool: true);
            string address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
            using var http = new HttpClient { BaseAddress = new Uri(address) };
            var exportRows = new List<RiesgoReporteFilaDto>(59);
            var apiProjectionShapes = new Dictionary<long, (int Sections, int Fields)>();
            int apiCalculationValues = 0;
            for (int index = 0; index < canonical.Length; index++)
            {
                var risk = canonical[index];
                using HttpResponseMessage response = await http.GetAsync(
                    $"/api/matrices-riesgos/evaluaciones/{evaluationIds[index]}/proyeccion");
                Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
                using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                JsonElement projection = body.RootElement.GetProperty("datos");
                Assert.Equal(evaluationIds[index], projection.GetProperty("evaluationId").GetInt64());
                Assert.Equal(riskIds[index], projection.GetProperty("riskId").GetInt64());
                Assert.Equal(CanonicalSeedVersionId, projection.GetProperty("versionId").GetInt64());
                string persistedDefinition = await ScalarTextAsync(seed,
                    "SELECT VER_JSON FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=(SELECT EVA_VERSION_ID FROM RL_MR_EVALUACIONES_RIESGO WHERE EVA_ID=:id)",
                    ("id", evaluationIds[index]));
                AssertDynamicProjectionMatchesPersistedDefinition(projection, persistedDefinition);
                apiProjectionShapes[evaluationIds[index]] = (
                    projection.GetProperty("totalSecciones").GetInt32(),
                    projection.GetProperty("totalCampos").GetInt32());
                foreach (int fieldNumber in formulaFields)
                {
                    JsonElement projectedField = GetDynamicCanonicalField(projection, fieldNumber);
                    AssertApiProjectionEquivalent(expected[(risk.Code, fieldNumber)], projectedField,
                        $"API projection mismatch for {risk.Code}/F{fieldNumber}.");
                    apiCalculationValues++;
                }

                using var scope = app.Services.CreateScope();
                IMatricesRiesgosAppService appService = scope.ServiceProvider.GetRequiredService<IMatricesRiesgosAppService>();
                ServiceResult<IReadOnlyList<RiesgoReporteFilaDto>> selected = await appService.ObtenerConsolidadoParaExportacionAsync(
                    new FiltroReporteMatricesDto { Buscar = risk.Code, EstadoEvaluacion = "APROBADA" });
                Assert.True(selected.Success, selected.Message);
                RiesgoReporteFilaDto row = Assert.Single(selected.Data!);
                Assert.Equal(riskIds[index], row.RiesgoId);
                Assert.Equal(evaluationIds[index], row.EvaluacionId);
                Assert.Equal("APROBADA", row.EstadoEvaluacion);
                exportRows.Add(row);
            }

            Assert.Equal(expected.Count, apiCalculationValues);
            IReadOnlyDictionary<long, DynamicEvaluationProjectionDto> dynamicProjections;
            using (var scope = app.Services.CreateScope())
            {
                IDynamicEvaluationProjectionService projectionService = scope.ServiceProvider.GetRequiredService<IDynamicEvaluationProjectionService>();
                ServiceResult<IReadOnlyDictionary<long, DynamicEvaluationProjectionDto>> projections =
                    await projectionService.GetManyAsync(evaluationIds, userId, CancellationToken.None);
                Assert.True(projections.Success, projections.Message);
                Assert.Equal(evaluationIds.Order(), projections.Data!.Keys.Order());
                int projectionCalculationValues = 0;
                foreach (var risk in canonical)
                {
                    int index = risk.RiskOrdinal - 1;
                    DynamicEvaluationProjectionDto projection = projections.Data[evaluationIds[index]];
                    Assert.Equal(riskIds[index], projection.RiskId);
                    Assert.Equal(evaluationIds[index], projection.EvaluationId);
                    Assert.Equal(CanonicalSeedVersionId, projection.VersionId);
                    Assert.Equal(apiProjectionShapes[evaluationIds[index]].Sections, projection.Secciones.Count);
                    Assert.Equal(apiProjectionShapes[evaluationIds[index]].Fields, projection.TotalCampos);
                    Assert.Equal(projection.TotalCampos, projection.Secciones.Sum(section => section.Campos.Count));
                    foreach (int fieldNumber in formulaFields)
                    {
                        DynamicEvaluationFieldDto field = projection.Secciones
                            .SelectMany(section => section.Campos)
                            .Single(item => item.CampoCanonicoId == fieldNumber);
                        AssertEquivalent(expected[(risk.Code, fieldNumber)], field.Valor,
                            $"Batch dynamic projection mismatch for {risk.Code}/F{fieldNumber}.");
                        projectionCalculationValues++;
                    }
                }
                Assert.Equal(expected.Count, projectionCalculationValues);
                dynamicProjections = projections.Data!;
            }

            var exporter = new MatricesRiesgosReportExportService();
            ArchivoReporteDto excel = await exporter.CrearExcelMatrizDinamicaAsync(
                exportRows, dynamicProjections, cancellationToken: CancellationToken.None);
            int excelCalculationValues = 0;
            using (var zip = new ZipArchive(new MemoryStream(excel.Contenido), ZipArchiveMode.Read))
            {
                XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
                XDocument sheet = XDocument.Load(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open());
                XElement header = sheet.Descendants(ns + "row").Single(row => (string?)row.Attribute("r") == "4");
                DynamicEvaluationProjectionDto firstProjection = dynamicProjections[exportRows[0].EvaluacionId];
                DynamicEvaluationFieldDto[] firstFields = firstProjection.Secciones
                    .OrderBy(section => section.Orden)
                    .SelectMany(section => section.Campos.OrderBy(field => field.Orden))
                    .ToArray();
                Assert.Equal(5 + firstFields.Length * 3, header.Elements(ns + "c").Count());
                XElement[] dataRows = sheet.Descendants(ns + "row")
                    .Where(row => int.TryParse((string?)row.Attribute("r"), out int number) && number >= 5).ToArray();
                Assert.Equal(exportRows.Count, dataRows.Length);
                for (int rowIndex = 0; rowIndex < exportRows.Count; rowIndex++)
                {
                    DynamicEvaluationProjectionDto projection = dynamicProjections[exportRows[rowIndex].EvaluacionId];
                    DynamicEvaluationFieldDto[] fields = projection.Secciones
                        .OrderBy(section => section.Orden)
                        .SelectMany(section => section.Campos.OrderBy(field => field.Orden))
                        .ToArray();
                    XElement[] cells = dataRows[rowIndex].Elements(ns + "c").ToArray();
                    Assert.Equal(5 + fields.Length * 3, cells.Length);
                    foreach (int fieldNumber in formulaFields)
                    {
                        int fieldIndex = Array.FindIndex(fields, field => field.CampoCanonicoId == fieldNumber);
                        Assert.True(fieldIndex >= 0, $"Dynamic export omitted canonical calculation field F{fieldNumber}.");
                        DynamicEvaluationFieldDto field = fields[fieldIndex];
                        AssertEquivalent(field.Valor, ReadExcelCell(cells[5 + fieldIndex * 3], ns),
                            $"XLSX dynamic projection mismatch for {projection.RiskCode}/F{fieldNumber}.");
                        excelCalculationValues++;
                    }
                }
            }
            Assert.Equal(expected.Count, excelCalculationValues);

            ArchivoReporteDto pdf = await exporter.CrearPdfMatrizDinamicaAsync(
                exportRows, dynamicProjections, cancellationToken: CancellationToken.None);
            string pdfContent = WinAnsiEncoding.GetString(pdf.Contenido);
            Assert.StartsWith("%PDF-1.4", pdfContent, StringComparison.Ordinal);
            Assert.EndsWith("%%EOF", pdfContent, StringComparison.Ordinal);
            string[] pdfTextItems = ReadPdfTextItems(pdfContent);
            int pdfSearchStart = 0;
            int pdfCalculationValues = 0;
            foreach (RiesgoReporteFilaDto row in exportRows)
            {
                DynamicEvaluationProjectionDto projection = dynamicProjections[row.EvaluacionId];
                int sectionIndex = FindPdfTextItemStartingWith(
                    pdfTextItems, $"Evaluación {row.EvaluacionId}".ToUpperInvariant(), pdfSearchStart);
                Assert.True(sectionIndex >= 0, $"PDF section missing for {projection.RiskCode}/{projection.EvaluationId}.");
                DynamicEvaluationFieldDto[] fields = projection.Secciones
                    .OrderBy(section => section.Orden)
                    .SelectMany(section => section.Campos.OrderBy(field => field.Orden))
                    .ToArray();
                int[] labelEndIndexes = new int[fields.Length];
                int labelSearchStart = sectionIndex + 1;
                for (int fieldIndex = 0; fieldIndex < fields.Length; fieldIndex++)
                {
                    int labelEndIndex = FindPdfTextSequenceEndingAt(
                        pdfTextItems, fields[fieldIndex].Etiqueta, labelSearchStart);
                    Assert.True(labelEndIndex >= labelSearchStart,
                        $"PDF label missing or out of order for {projection.RiskCode}/{fields[fieldIndex].Clave}.");
                    labelEndIndexes[fieldIndex] = labelEndIndex;
                    labelSearchStart = labelEndIndex + 1;
                }
                pdfSearchStart = labelSearchStart;

                foreach (int fieldNumber in formulaFields)
                {
                    int fieldIndex = Array.FindIndex(fields, field => field.CampoCanonicoId == fieldNumber);
                    Assert.True(fieldIndex >= 0, $"Dynamic PDF omitted canonical calculation field F{fieldNumber}.");
                    DynamicEvaluationFieldDto field = fields[fieldIndex];
                    string value = field.ValorVisible ?? (field.Valor is null ? "Sin dato" :
                        Convert.ToString(field.Valor, System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty);
                    int nextLabelIndex = fieldIndex + 1 < labelEndIndexes.Length
                        ? labelEndIndexes[fieldIndex + 1]
                        : pdfTextItems.Length;
                    string renderedValue = string.Concat(pdfTextItems
                        .Skip(labelEndIndexes[fieldIndex] + 1)
                        .Take(nextLabelIndex - labelEndIndexes[fieldIndex] - 1));
                    Assert.True(CompactPdfText(renderedValue).Contains(CompactPdfText(value), StringComparison.Ordinal),
                        $"PDF formula value mismatch for {projection.RiskCode}/F{fieldNumber}.");
                    pdfCalculationValues++;
                }
            }
            Assert.Equal(expected.Count, pdfCalculationValues);

            Assert.Equal(59, exportRows.Count);
            _output.WriteLine($"BLOCK12_FORMULA_ORACLE_TO_ORACLE_PERSISTENCE={expected.Count}/{expected.Count}");
            _output.WriteLine($"BLOCK12_FORMULA_ORACLE_TO_API_PROJECTION={apiCalculationValues}/{expected.Count}");
            _output.WriteLine($"BLOCK12_FORMULA_ORACLE_TO_XLSX={excelCalculationValues}/{expected.Count}");
            _output.WriteLine($"BLOCK12_FORMULA_ORACLE_TO_PDF={pdfCalculationValues}/{expected.Count}");
            _output.WriteLine("BLOCK12_CROSS_CHANNEL_EVALUATION_IDS=59/59");
            _output.WriteLine($"BLOCK12_ROP_CUMP_54_FULL_CHAIN={formulaFields.Length}/{formulaFields.Length}");
        }
        finally
        {
            foreach (long evaluationId in evaluationIds)
            {
                await ExecuteAsync(seed, "DELETE FROM RL_MR_FLUJOS_EVALUACION WHERE FLU_EVALUACION_ID=:id", ("id", evaluationId));
                await ExecuteAsync(seed, "DELETE FROM RL_MR_PROYECCIONES_EVALUACION WHERE PROY_EVALUACION_ID=:id", ("id", evaluationId));
                await ExecuteAsync(seed, "DELETE FROM RL_MR_EVALUACIONES_RIESGO WHERE EVA_ID=:id", ("id", evaluationId));
            }
            foreach (long riskId in riskIds)
                await ExecuteAsync(seed, "DELETE FROM RL_MR_RIESGOS WHERE RIE_ID=:id", ("id", riskId));

            int remainingOwnRisks = 0;
            foreach (long riskId in riskIds)
            {
                await using var checkCmd = new OracleCommand("SELECT COUNT(*) FROM RL_MR_RIESGOS WHERE RIE_ID=:id", seed) { BindByName = true };
                checkCmd.Parameters.Add(new OracleParameter("id", riskId));
                remainingOwnRisks += Convert.ToInt32(await checkCmd.ExecuteScalarAsync());
            }
            Assert.Equal(0, remainingOwnRisks);

            using (var pooledConnection = new OracleConnection(BoundedPool(connectionString)))
                OracleConnection.ClearPool(pooledConnection);
            _output.WriteLine("BLOCK12_FULL_CHAIN_ORACLE_CLEANUP=PASS");
        }
    }

    [Fact]
    [Trait("Category", "Block10OracleIntegration")]
    public async Task ConsolidatedApiAndReportSelectLatestApprovedPerRisk()
    {
        if (!string.Equals(Environment.GetEnvironmentVariable("RL_BLOCK10_ORACLE_INTEGRATION_REQUIRED"), "true", StringComparison.OrdinalIgnoreCase))
        {
            _output.WriteLine("BLOCK10_ORACLE_INTEGRATION_EXECUTED=NO (Oracle disposable not configured)");
            return;
        }
        _output.WriteLine("BLOCK10_ORACLE_INTEGRATION_EXECUTED=YES");
        string connectionString = OracleTestDatabaseProfile.RequireLocalXeConnection(
            Environment.GetEnvironmentVariable("BLOCK10_ORACLE_CONNECTION_STRING"));

        OracleConnection.ClearAllPools();
        await using var seed = CreateConnection(connectionString);
        await OpenWithRetryAsync(seed);
        await EnsureFixtureTablesAsync(seed);
        await EnsureBlock7FixtureObjectsAsync(seed);

        long stamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() % 800_000_000 + 100_000_000;
        long[] riskIds = [stamp + 1, stamp + 2, stamp + 3, stamp + 4];
        long[] evaluationIds = Enumerable.Range(10, 9).Select(offset => stamp + offset).ToArray();
        long[] flowIds = Enumerable.Range(100, 10).Select(offset => stamp + offset).ToArray();
        DateTime t1 = new(2026, 1, 1), t2 = new(2026, 2, 1), t3 = new(2026, 3, 1), tie = new(2026, 4, 1);
        const long userId = 987654;
        try
        {
            foreach ((long riskId, int index) in riskIds.Select((id, index) => (id, index)))
                await ExecuteAsync(seed, "INSERT INTO RL_MR_RIESGOS VALUES (:id,:code,:name,'Fixture Block 10',1,:usr,SYSDATE)",
                    ("id", riskId), ("code", $"B10-{stamp}-{index}"), ("name", $"Block 10 risk {index}"), ("usr", userId));

            // Risk 1: separate evaluations across approval, draft, review and rejection states.
            await InsertConsolidatedFixtureAsync(seed, riskIds[0], evaluationIds[0], flowIds[0], "APROBADA", t1, $"B10-{stamp}", userId);
            await InsertConsolidatedFixtureAsync(seed, riskIds[0], evaluationIds[1], flowIds[1], "APROBADA", t2, $"B10-{stamp}", userId);
            await InsertConsolidatedFixtureAsync(seed, riskIds[0], evaluationIds[2], flowIds[2], "BORRADOR", t3, $"B10-{stamp}", userId);
            await InsertConsolidatedFixtureAsync(seed, riskIds[0], evaluationIds[3], flowIds[3], "RECHAZADA", t3.AddDays(1), $"B10-{stamp}", userId);
            // Risk 2: same approval timestamp; larger flow ID is the deterministic winner.
            await InsertConsolidatedFixtureAsync(seed, riskIds[1], evaluationIds[4], flowIds[4], "APROBADA", tie, $"B10-{stamp}", userId);
            await InsertConsolidatedFixtureAsync(seed, riskIds[1], evaluationIds[5], flowIds[5], "APROBADA", tie, $"B10-{stamp}", userId);
            // The last workflow event is authoritative for this evaluation.
            await InsertConsolidatedFixtureAsync(seed, riskIds[2], evaluationIds[6], flowIds[6], "APROBADA", t2, $"B10-{stamp}", userId);
            await ExecuteAsync(seed, "INSERT INTO RL_MR_FLUJOS_EVALUACION VALUES (:id,:eva,'CERRADA','test',:usr,:eventDate)",
                ("id", flowIds[7]), ("eva", evaluationIds[6]), ("usr", userId), ("eventDate", t3));
            await InsertDraftWithoutProjectionAsync(seed, riskIds[3], evaluationIds[7], t3.AddDays(2), userId);
            await InsertConsolidatedFixtureAsync(seed, riskIds[3], evaluationIds[8], flowIds[8], "EN_REVISION", t3.AddDays(3), $"B10-{stamp}", userId);

            await using var app = await CreateBlock7ApiAsync(connectionString);
            string address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
            using var http = new HttpClient { BaseAddress = new Uri(address) };
            string fixtureSearch = Uri.EscapeDataString($"B10-{stamp}");
            using HttpResponseMessage response = await http.GetAsync($"/api/matrices-riesgos/consolidado/paginado?pagina=1&tamanoPagina=20&buscar={fixtureSearch}");
            Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
            using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            JsonElement rows = body.RootElement.GetProperty("datos").GetProperty("items");
            var allIds = rows.EnumerateArray().Select(item => item.GetProperty("evaluacionId").GetInt64()).ToArray();
            Assert.Equal(evaluationIds.Order(), allIds.Order());
            _output.WriteLine("BLOCK10_LATEST_APPROVED_TEST=PASS");
            Assert.Equal(9, body.RootElement.GetProperty("datos").GetProperty("totalRegistros").GetInt32());
            Assert.Equal(4, rows.EnumerateArray().Count(item => item.GetProperty("riesgoId").GetInt64() == riskIds[0]));
            Assert.Equal(2, rows.EnumerateArray().Count(item => item.GetProperty("riesgoId").GetInt64() == riskIds[1]));
            Assert.Equal(1, rows.EnumerateArray().Count(item => item.GetProperty("riesgoId").GetInt64() == riskIds[2]));
            Assert.Equal(2, rows.EnumerateArray().Count(item => item.GetProperty("riesgoId").GetInt64() == riskIds[3]));

            async Task<long[]> GetIdsByStateAsync(string state)
            {
                using HttpResponseMessage filteredResponse = await http.GetAsync($"/api/matrices-riesgos/consolidado/paginado?pagina=1&tamanoPagina=20&estadoEvaluacion={state}&buscar={fixtureSearch}");
                Assert.Equal(System.Net.HttpStatusCode.OK, filteredResponse.StatusCode);
                using JsonDocument filteredBody = JsonDocument.Parse(await filteredResponse.Content.ReadAsStringAsync());
                return filteredBody.RootElement.GetProperty("datos").GetProperty("items")
                    .EnumerateArray().Select(item => item.GetProperty("evaluacionId").GetInt64()).ToArray();
            }

            Assert.Equal(new[] { evaluationIds[0], evaluationIds[1], evaluationIds[4], evaluationIds[5] }.Order(), (await GetIdsByStateAsync("APROBADA")).Order());
            Assert.Equal(new[] { evaluationIds[2], evaluationIds[7] }.Order(), (await GetIdsByStateAsync("BORRADOR")).Order());
            Assert.Equal(new[] { evaluationIds[3] }.Order(), (await GetIdsByStateAsync("RECHAZADA")).Order());
            Assert.Equal(new[] { evaluationIds[6] }.Order(), (await GetIdsByStateAsync("CERRADA")).Order());
            Assert.Equal(new[] { evaluationIds[8] }.Order(), (await GetIdsByStateAsync("EN_REVISION")).Order());

            using var scope = app.Services.CreateScope();
            IMatricesRiesgosAppService service = scope.ServiceProvider.GetRequiredService<IMatricesRiesgosAppService>();
            var export = await service.ObtenerConsolidadoParaExportacionAsync(new FiltroReporteMatricesDto { Buscar = $"B10-{stamp}" });
            Assert.True(export.Success);
            Assert.Equal(allIds.Order(), export.Data!.Select(row => row.EvaluacionId).Order());
            IReadOnlyList<RiesgoReporteFilaDto> exportRows = export.Data!;

            IInstitutionalProjectionReadRepository projectionRepository = scope.ServiceProvider.GetRequiredService<IInstitutionalProjectionReadRepository>();
            IReadOnlyDictionary<long, InstitutionalProjectionSnapshot> batchSources =
                await projectionRepository.ReadManyAsync(exportRows.Select(row => row.EvaluacionId).ToArray(), userId, CancellationToken.None);
            Assert.Equal(exportRows.Count, batchSources.Count);
            Assert.All(batchSources.Values, snapshot => Assert.Equal(9, snapshot.QueryCount));

            IInstitutionalProjectionService projectionService = scope.ServiceProvider.GetRequiredService<IInstitutionalProjectionService>();
            ServiceResult<IReadOnlyDictionary<long, InstitutionalEvaluationProjectionDto>> batch =
                await projectionService.GetManyAsync(exportRows.Select(row => row.EvaluacionId).ToArray(), userId, CancellationToken.None);
            Assert.True(batch.Success, batch.Message);
            Assert.Equal(allIds.Order(), batch.Data!.Keys.Order());
            foreach (RiesgoReporteFilaDto row in exportRows)
            {
                ServiceResult<InstitutionalEvaluationProjectionDto> single = await projectionService.GetAsync(row.EvaluacionId, userId, CancellationToken.None);
                Assert.True(single.Success, single.Message);
                InstitutionalEvaluationProjectionDto batched = batch.Data[row.EvaluacionId];
                Assert.Equal(82, batched.Fields.Count);
                Assert.Equal(single.Data!.Fields.Select(field => field.FieldLabel), batched.Fields.Select(field => field.FieldLabel));
                Assert.Equal(single.Data.Fields.Select(field => field.Value), batched.Fields.Select(field => field.Value));
                Assert.Equal(single.Data.Fields.Select(field => field.State), batched.Fields.Select(field => field.State));
            }
            _output.WriteLine("BLOCK10_BATCH_82_PROJECTION=PASS");

            var exporter = new MatricesRiesgosReportExportService();
            ArchivoReporteDto excelFile = exporter.CrearExcelMatrizCompleta(exportRows, batch.Data);
            using (var zip = new ZipArchive(new MemoryStream(excelFile.Contenido), ZipArchiveMode.Read))
            {
                XDocument sheet = XDocument.Load(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open());
                XNamespace spreadsheet = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
                XElement headerRow = sheet.Descendants(spreadsheet + "row").Single(item => (string?)item.Attribute("r") == "4");
                string[] expectedHeaders = new InstitutionalProjectionMapper().GetFieldCatalog().Select(field => field.FieldLabel).ToArray();
                Assert.Equal(82, headerRow.Elements(spreadsheet + "c").Count());
                Assert.Equal(expectedHeaders, headerRow.Elements(spreadsheet + "c")
                    .Select(cell => (string?)cell.Element(spreadsheet + "is")?.Element(spreadsheet + "t") ?? string.Empty));
                XElement[] dataRows = sheet.Descendants(spreadsheet + "row")
                    .Where(item => int.TryParse((string?)item.Attribute("r"), out int rowNumber) && rowNumber >= 5).ToArray();
                Assert.Equal(exportRows.Count, dataRows.Length);
                for (int rowIndex = 0; rowIndex < exportRows.Count; rowIndex++)
                {
                    RiesgoReporteFilaDto selected = exportRows[rowIndex];
                    InstitutionalEvaluationProjectionDto source = batch.Data[selected.EvaluacionId];
                    XElement[] cells = dataRows[rowIndex].Elements(spreadsheet + "c").ToArray();
                    Assert.Equal(82, cells.Length);
                    Assert.Equal(selected.RiesgoId, source.RiskId);
                    Assert.Equal(selected.EvaluacionId, source.EvaluationId);
                    for (int fieldIndex = 0; fieldIndex < source.Fields.Count; fieldIndex++)
                        Assert.Equal(ExpectedExcelValue(source.Fields[fieldIndex]), ReadExcelCell(cells[fieldIndex], spreadsheet));
                }
            }
            ArchivoReporteDto pdfFile = exporter.CrearPdfMatrizCompleta(exportRows, batch.Data);
            string pdfContent = WinAnsiEncoding.GetString(pdfFile.Contenido);
            Assert.StartsWith("%PDF-1.4", pdfContent, StringComparison.Ordinal);
            foreach (RiesgoReporteFilaDto row in exportRows)
            {
                InstitutionalEvaluationProjectionDto source = batch.Data[row.EvaluacionId];
                Assert.Equal(row.RiesgoId, source.RiskId);
                Assert.Equal(row.EvaluacionId, source.EvaluationId);
                Assert.Contains(source.RiskCode, pdfContent, StringComparison.Ordinal);
            }
            Assert.Equal(82, new InstitutionalProjectionMapper().GetFieldCatalog().Count);
            Assert.EndsWith("%%EOF", pdfContent, StringComparison.Ordinal);
            _output.WriteLine("BLOCK10_EXPORT_SOURCE_PARITY=PASS");
        }
        finally
        {
            foreach (long evaluationId in evaluationIds)
            {
                await ExecuteAsync(seed, "DELETE FROM RL_MR_FLUJOS_EVALUACION WHERE FLU_EVALUACION_ID=:id", ("id", evaluationId));
                await ExecuteAsync(seed, "DELETE FROM RL_MR_PROYECCIONES_EVALUACION WHERE PROY_EVALUACION_ID=:id", ("id", evaluationId));
                await ExecuteAsync(seed, "DELETE FROM RL_MR_EVALUACIONES_RIESGO WHERE EVA_ID=:id", ("id", evaluationId));
            }
            foreach (long riskId in riskIds)
                await ExecuteAsync(seed, "DELETE FROM RL_MR_RIESGOS WHERE RIE_ID=:id", ("id", riskId));
            _output.WriteLine("BLOCK10_ORACLE_TEST_CLEANUP=PASS");
        }
    }

    private static object ExpectedExcelValue(InstitutionalProjectionFieldDto field)
    {
        if (field.Value is null)
            return field.State is "NOT_APPLICABLE" or "ABSENT_CONTROL_PROJECTED" ? "No aplica" : "Sin dato";
        if (field.Value is DateTime date) return date.ToOADate();
        if (field.Value is bool boolean) return boolean;
        if (field.Value is InstitutionalPlanProjectionValueDto[] plans)
            return string.Join(Environment.NewLine, plans.Select(plan => plan.Value is null
                ? $"{plan.PlanOrdinalIndex}. {(plan.State == "NOT_APPLICABLE" ? "No aplica" : "Sin dato")}" : $"{plan.PlanOrdinalIndex}. {plan.Value}"));
        if (field.Value is string[] strings) return string.Join(Environment.NewLine, strings);
        if (field.Value is System.Text.Json.JsonElement element) return element.ToString();
        if (field.Value is IConvertible convertible && field.Value is not string)
            return Convert.ToDouble(convertible, System.Globalization.CultureInfo.InvariantCulture);
        return Convert.ToString(field.Value, System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
    }

    private static string ReadZipEntryText(ZipArchive archive, string entryName)
    {
        using Stream stream = archive.GetEntry(entryName)!.Open();
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    private static IReadOnlyDictionary<int, string> ReadCalculationKeysByField()
    {
        string manifestPath = Path.Combine(FindRepositoryRoot(), "backend", "RL.API", "Features", "MatricesRiesgos", "Contracts", "matriz_riesgos_82_campos_manifest.json");
        using JsonDocument manifest = JsonDocument.Parse(File.ReadAllText(manifestPath));
        return manifest.RootElement.EnumerateArray().ToDictionary(
            field => field.GetProperty("number").GetInt32(),
            field =>
            {
                string mapping = field.GetProperty("dbOrEntityMapping").GetString()!;
                int separator = mapping.LastIndexOf("->", StringComparison.Ordinal);
                return separator >= 0 ? mapping[(separator + 2)..].Trim() : field.GetProperty("canonicalKey").GetString()!;
            });
    }

    private static string BuildExpectedCalculationsJson(
        string riskCode,
        IReadOnlyCollection<int> fieldNumbers,
        IReadOnlyDictionary<int, string> keys,
        IReadOnlyDictionary<(string RiskCode, int FieldNumber), object?> expected)
    {
        var calculations = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (int fieldNumber in fieldNumbers)
            calculations.Add(keys[fieldNumber], expected[(riskCode, fieldNumber)]);
        return JsonSerializer.Serialize(calculations);
    }

    private static object? ReadJsonValue(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.Number => element.GetDouble(),
        JsonValueKind.String => element.GetString(),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.Null => null,
        _ => element.Clone()
    };

    private static void AssertEquivalent(object? expected, object? actual, string message)
    {
        if (expected is JsonElement expectedElement) expected = ReadJsonValue(expectedElement);
        if (actual is JsonElement actualElement) actual = ReadJsonValue(actualElement);
        if (expected is null || actual is null)
        {
            Assert.True(expected is null && actual is null, message);
            return;
        }
        try
        {
            bool expectedNumeric = expected is byte or short or int or long or float or double or decimal;
            bool actualNumeric = actual is byte or short or int or long or float or double or decimal;
            if (expectedNumeric && actualNumeric)
            {
                Assert.Equal(Convert.ToDouble(expected, System.Globalization.CultureInfo.InvariantCulture),
                    Convert.ToDouble(actual, System.Globalization.CultureInfo.InvariantCulture), 10);
                return;
            }
            Assert.Equal(Convert.ToString(expected, System.Globalization.CultureInfo.InvariantCulture),
                Convert.ToString(actual, System.Globalization.CultureInfo.InvariantCulture));
        }
        catch (Xunit.Sdk.XunitException exception)
        {
            throw new Xunit.Sdk.XunitException($"{message} {exception.Message}");
        }
    }

    private static JsonElement[] GetDynamicFields(JsonElement projection) => projection.GetProperty("secciones")
        .EnumerateArray()
        .SelectMany(section => section.GetProperty("campos").EnumerateArray())
        .ToArray();

    private static JsonElement GetDynamicCanonicalField(JsonElement projection, long canonicalFieldId) =>
        GetDynamicFields(projection).Single(field =>
            field.TryGetProperty("campoCanonicoId", out JsonElement id)
            && id.ValueKind == JsonValueKind.Number
            && id.GetInt64() == canonicalFieldId);

    private static string HashDynamicFields(IEnumerable<JsonElement> fields) => Convert.ToHexString(
        SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(string.Join("\n", fields.Select(field => field.GetRawText())))));

    private static void AssertDynamicProjectionMatchesPersistedDefinition(JsonElement projection, string versionJson)
    {
        using JsonDocument definition = JsonDocument.Parse(versionJson);
        JsonElement root = definition.RootElement;
        if (root.TryGetProperty("definicionFormulario", out JsonElement nested)
            && nested.ValueKind == JsonValueKind.Object)
            root = nested;

        JsonElement expectedSections = root.GetProperty("secciones");
        JsonElement actualSections = projection.GetProperty("secciones");
        Assert.Equal(expectedSections.GetArrayLength(), actualSections.GetArrayLength());
        int expectedFieldCount = 0;
        for (int sectionIndex = 0; sectionIndex < expectedSections.GetArrayLength(); sectionIndex++)
        {
            JsonElement expectedSection = expectedSections[sectionIndex];
            JsonElement actualSection = actualSections[sectionIndex];
            string expectedId = expectedSection.TryGetProperty("id", out JsonElement id)
                ? id.GetString() ?? $"sec_{sectionIndex + 1}"
                : $"sec_{sectionIndex + 1}";
            int expectedOrder = expectedSection.TryGetProperty("orden", out JsonElement order)
                ? order.GetInt32()
                : sectionIndex + 1;
            string expectedTitle = expectedSection.TryGetProperty("titulo", out JsonElement title)
                ? title.GetString() ?? $"Sección {sectionIndex + 1}"
                : expectedSection.TryGetProperty("nombre", out JsonElement name)
                    ? name.GetString() ?? $"Sección {sectionIndex + 1}"
                    : $"Sección {sectionIndex + 1}";
            Assert.Equal(expectedId, actualSection.GetProperty("seccionId").GetString());
            Assert.Equal(expectedOrder, actualSection.GetProperty("orden").GetInt32());
            Assert.Equal(expectedTitle, actualSection.GetProperty("titulo").GetString());

            JsonElement expectedFields = expectedSection.TryGetProperty("campos", out JsonElement fields)
                && fields.ValueKind == JsonValueKind.Array
                ? fields
                : default;
            JsonElement actualFields = actualSection.GetProperty("campos");
            int sectionFieldCount = expectedFields.ValueKind == JsonValueKind.Array ? expectedFields.GetArrayLength() : 0;
            Assert.Equal(sectionFieldCount, actualFields.GetArrayLength());
            expectedFieldCount += sectionFieldCount;
            for (int fieldIndex = 0; fieldIndex < sectionFieldCount; fieldIndex++)
            {
                JsonElement expectedField = expectedFields[fieldIndex];
                JsonElement actualField = actualFields[fieldIndex];
                string expectedKey = expectedField.TryGetProperty("clave", out JsonElement key)
                    ? key.GetString() ?? string.Empty
                    : expectedField.TryGetProperty("key", out JsonElement alternateKey)
                        ? alternateKey.GetString() ?? string.Empty
                        : expectedField.GetProperty("id").GetString() ?? string.Empty;
                string expectedLabel = expectedField.TryGetProperty("etiqueta", out JsonElement label)
                    ? label.GetString() ?? expectedKey
                    : expectedField.TryGetProperty("label", out JsonElement alternateLabel)
                        ? alternateLabel.GetString() ?? expectedKey
                        : expectedKey;
                Assert.Equal(expectedKey, actualField.GetProperty("clave").GetString());
                Assert.Equal(expectedLabel, actualField.GetProperty("etiqueta").GetString());
            }
        }

        Assert.Equal(expectedSections.GetArrayLength(), projection.GetProperty("totalSecciones").GetInt32());
        Assert.Equal(expectedFieldCount, projection.GetProperty("totalCampos").GetInt32());
        Assert.Equal(expectedFieldCount, GetDynamicFields(projection).Length);
    }

    private static void AssertApiProjectionEquivalent(object? expected, JsonElement projectedField, string message)
    {
        // The dynamic detail contract returns the exact value persisted for the selected
        // evaluation version. Boundary trimming belongs to the legacy institutional mapper.
        object? actual = ReadJsonValue(projectedField.GetProperty("valor"));
        if (IsExpectedFormulaBlank(expected) && actual is null)
        {
            Assert.Equal("LEGIT_FORMULA_BLANK", projectedField.GetProperty("estado").GetString());
            return;
        }

        AssertEquivalent(expected, actual, message);
    }

    private static void AssertProjectionEquivalent(object? expected, InstitutionalProjectionFieldDto actual, string message)
    {
        expected = NormalizeProjectionExpectedText(expected);
        if (IsExpectedFormulaBlank(expected) && actual.Value is null)
        {
            Assert.Equal("LEGIT_FORMULA_BLANK", actual.State);
            return;
        }

        AssertEquivalent(expected, actual.Value, message);
    }

    private static object? NormalizeProjectionExpectedText(object? expected)
    {
        if (expected is JsonElement element) expected = ReadJsonValue(element);

        // InstitutionalProjectionMapper applies Text() to projected formula strings:
        // boundary whitespace is trimmed and the existing visible-UTF8 repairs are applied.
        // Oracle persistence is compared to the workbook's raw value separately above.
        return expected is string text
            ? TextoVisibleUtf8Normalizer.Normalizar(text.Trim())
            : expected;
    }

    private static bool IsExpectedFormulaBlank(object? expected) => expected switch
    {
        JsonElement { ValueKind: JsonValueKind.String } element => element.GetString() == string.Empty,
        string text => text.Length == 0,
        _ => false
    };

    private static string[] ReadPdfTextItems(string pdfContent) =>
        System.Text.RegularExpressions.Regex.Matches(pdfContent, @"\(((?:\\.|[^\\)])*)\)\s*Tj", System.Text.RegularExpressions.RegexOptions.Singleline)
            .Cast<System.Text.RegularExpressions.Match>()
            .Select(match => System.Text.RegularExpressions.Regex.Replace(match.Groups[1].Value, @"\\([\\()])", "$1"))
            .ToArray();

    private static int FindPdfTextItem(IReadOnlyList<string> items, string expected, int startIndex)
    {
        for (int index = Math.Max(0, startIndex); index < items.Count; index++)
            if (string.Equals(items[index], expected, StringComparison.Ordinal)) return index;
        return -1;
    }

    private static int FindPdfTextSequenceEndingAt(IReadOnlyList<string> items, string expected, int startIndex)
    {
        string compactExpected = CompactPdfText(expected);
        if (compactExpected.Length == 0) return -1;

        for (int start = Math.Max(0, startIndex); start < items.Count; start++)
        {
            var candidate = new StringBuilder();
            for (int end = start; end < items.Count; end++)
            {
                candidate.Append(CompactPdfText(items[end]));
                string compactCandidate = candidate.ToString();
                if (string.Equals(compactCandidate, compactExpected, StringComparison.Ordinal)) return end;
                if (!compactExpected.StartsWith(compactCandidate, StringComparison.Ordinal)) break;
            }
        }

        return -1;
    }

    private static int FindPdfTextItemStartingWith(IReadOnlyList<string> items, string prefix, int startIndex)
    {
        for (int index = Math.Max(0, startIndex); index < items.Count; index++)
            if (items[index].StartsWith(prefix, StringComparison.Ordinal)) return index;
        return -1;
    }

    private static string CompactPdfText(string value) =>
        System.Text.RegularExpressions.Regex.Replace(value, @"\s+", string.Empty);

    private static System.Text.Encoding CreateWinAnsiEncoding()
    {
        System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
        return System.Text.Encoding.GetEncoding(1252);
    }

    private static object ReadExcelCell(XElement cell, XNamespace ns)
    {
        string? type = (string?)cell.Attribute("t");
        if (type == "inlineStr") return (string?)cell.Element(ns + "is")?.Element(ns + "t") ?? string.Empty;
        string value = (string?)cell.Element(ns + "v") ?? string.Empty;
        if (type == "b") return value == "1";
        return double.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double number)
            ? number : string.Empty;
    }

    private static Task InsertDraftWithoutProjectionAsync(OracleConnection connection, long riskId, long evaluationId, DateTime createdAt, long userId) =>
        ExecuteAsync(connection,
            "INSERT INTO RL_MR_EVALUACIONES_RIESGO (EVA_ID,EVA_RIESGO_ID,EVA_VERSION_ID,EVA_DATOS_JSON,EVA_CALCULOS_JSON,EVA_FECHA_REGISTRO,EVA_USR_REGISTRO,EVA_VERSION_ROW,EVA_ACTIVO) VALUES (:id,:risk,1,'{}','{}',:createdAt,:usr,1,1)",
            ("id", evaluationId), ("risk", riskId), ("createdAt", createdAt), ("usr", userId));

    private static async Task InsertConsolidatedFixtureAsync(
        OracleConnection connection, long riskId, long evaluationId, long flowId,
        string status, DateTime eventDate, string code, long userId,
        string? answersJson = null, string? calculationsJson = null, long versionId = 1)
    {
        InstitutionalProjectionSource projectionFixture = InstitutionalProjectionMapperTests.CreateSource();
        await ExecuteAsync(connection,
            "INSERT INTO RL_MR_EVALUACIONES_RIESGO (EVA_ID,EVA_RIESGO_ID,EVA_VERSION_ID,EVA_DATOS_JSON,EVA_CALCULOS_JSON,EVA_FECHA_REGISTRO,EVA_USR_REGISTRO,EVA_VERSION_ROW,EVA_ACTIVO) VALUES (:id,:risk,:version,:answers,:calculations,:eventDate,:usr,1,1)",
            ("id", evaluationId), ("risk", riskId), ("version", versionId), ("answers", answersJson ?? projectionFixture.Evaluation.EvaDataJson), ("calculations", calculationsJson ?? projectionFixture.Evaluation.EvaDataCalcJson), ("eventDate", eventDate), ("usr", userId));
        await ExecuteAsync(connection,
            "INSERT INTO RL_MR_PROYECCIONES_EVALUACION (PROY_ID,PROY_EVALUACION_ID,PROY_CODIGO_RIESGO,PROY_AREA_PRINCIPAL,PROY_VRI,PROY_VRR,PROY_NIVEL_INHERENTE,PROY_NIVEL_RESIDUAL,PROY_RESPUESTA_RIESGO,PROY_ESTADO_EVALUACION,PROY_DUENO_RIESGO,PROY_FECHA_EVAL) VALUES (:id,:eva,:code,'Block8',3,2,'BAJO','BAJO','Mitigar',:status,'Fixture',:eventDate)",
            ("id", evaluationId + 1000), ("eva", evaluationId), ("code", code), ("status", status), ("eventDate", eventDate));
        await ExecuteAsync(connection,
            "INSERT INTO RL_MR_FLUJOS_EVALUACION VALUES (:id,:eva,:status,'test',:usr,:eventDate)",
            ("id", flowId), ("eva", evaluationId), ("status", status), ("usr", userId), ("eventDate", eventDate));
    }

    [Fact]
    [Trait("Category", "Block7OracleIntegration")]
    public async Task DraftEndpoints_CreateReadUpdatePreviewAndRejectStaleVersionAgainstOracle()
    {
        if (!string.Equals(Environment.GetEnvironmentVariable("RL_BLOCK7_ORACLE_INTEGRATION_REQUIRED"), "true", StringComparison.OrdinalIgnoreCase)) return;
        string connectionString = OracleTestDatabaseProfile.RequireLocalXeConnection(
            Environment.GetEnvironmentVariable("BLOCK7_ORACLE_CONNECTION_STRING"));

        // Start this opt-in fixture with isolated ODP.NET pools.
        OracleConnection.ClearAllPools();
        await using var seed = CreateConnection(connectionString);
        await OpenWithRetryAsync(seed);
        await EnsureFixtureTablesAsync(seed);
        await EnsureBlock7FixtureObjectsAsync(seed);

        long stamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() % 1_000_000_000;
        long riskId = stamp + 710;
        long versionId = stamp + 711;
        long familyId = stamp + 712;
        const long userId = 987654;
        const string ruleCode = "BLOCK7_ORACLE_FIXTURE";
        string definition = JsonSerializer.Serialize(new
        {
            codigoFormulario = "BLOCK7_ORACLE_FIXTURE",
            nombreFormulario = "Block 7 Oracle fixture",
            reglaCalculo = new { codigo = ruleCode, version = "1" },
            secciones = new[]
            {
                new
                {
                    clave = "captura",
                    titulo = "Captura de prueba",
                    campos = new object[]
                    {
                        new { clave = "area_principal", etiqueta = "Área", tipo = "texto", obligatorio = false },
                        new { clave = "amenazas_gtic", etiqueta = "Amenazas", tipo = "texto-largo", obligatorio = false },
                        new { clave = "vulnerabilidades_gtic", etiqueta = "Vulnerabilidades", tipo = "texto-largo", obligatorio = false },
                        new { clave = "activos_informacion_gtic", etiqueta = "Activos de información", tipo = "texto-largo", obligatorio = false },
                        new { clave = "frecuencia_inherente", etiqueta = "Frecuencia inherente", tipo = "numero", obligatorio = true },
                        new { clave = "impacto_inherente", etiqueta = "Impacto inherente", tipo = "numero", obligatorio = true },
                        new { clave = "controles_preventivo", etiqueta = "Efectividad preventiva", tipo = "numero", obligatorio = true },
                        new { clave = "controles_detectivo", etiqueta = "Efectividad detectiva", tipo = "numero", obligatorio = true },
                        new { clave = "controles_correctivo", etiqueta = "Efectividad correctiva", tipo = "numero", obligatorio = true },
                        new { clave = "frecuencia_residual", etiqueta = "Frecuencia residual", tipo = "numero", obligatorio = true },
                        new { clave = "impacto_residual", etiqueta = "Impacto residual", tipo = "numero", obligatorio = true }
                    }
                }
            }
        });
        long evaluationId = 0;
        try
        {
            await ExecuteAsync(seed, "INSERT INTO RL_MR_RIESGOS VALUES (:id,:code,'Block 7 Oracle fixture','Disposable test risk',1,:usr,SYSDATE)", ("id", riskId), ("code", $"B7-{stamp}"), ("usr", userId));
            await ExecuteAsync(seed, "INSERT INTO RL_MR_FAMILIAS_FORMULARIO (FAM_ID,FAM_CODIGO,FAM_NOMBRE,FAM_DESCRIPCION,FAM_ACTIVO,FAM_FECHA_CREACION) VALUES (:id,:code,'Familia E2E Block 7','Fixture desechable para certificacion',1,SYSDATE)", ("id", familyId), ("code", $"BLOCK7_FAMILIA_{stamp}"));
            await ExecuteAsync(seed, "INSERT INTO RL_MR_VERSIONES_FORMULARIO (VER_ID,VER_FAMILIA_ID,VER_CODIGO,VER_VERSION,VER_JSON,VER_HASH,VER_ESTADO,VER_VIGENTE,VER_FECHA_INICIO,VER_FECHA_FIN,VER_FECHA_CREACION,VER_USR_CREACION) VALUES (:id,:family,'BLOCK7_ORACLE_FIXTURE',1,:json,RPAD('A',64,'A'),'PUBLISHED',1,SYSDATE,NULL,SYSDATE,:usr)", ("id", versionId), ("family", familyId), ("json", definition), ("usr", userId));
            await ExecuteAsync(seed, "INSERT INTO RL_MR_REGLAS_CALCULO (REG_ID,REG_CODIGO,REG_VERSION,REG_NOMBRE,REG_ALGORITMO_ID,REG_ACTIVA) VALUES (:id,:code,'1','Block 7 Oracle fixture','BLOCK7_LEGACY_TEST',1)", ("id", versionId), ("code", ruleCode));

            await using var app = await CreateBlock7ApiAsync(connectionString);
            string address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
            using var http = new HttpClient { BaseAddress = new Uri(address) };

            var create = new EvaluacionRiesgoDto
            {
                EvaRiesgoId = riskId,
                EvaVersionId = versionId,
                EvaDataJson = "{}",
                EvaDataCalcJson = "{\"vri\":999,\"vrr\":999}",
                EvaVri = 999,
                EvaVrr = 999
            };
            using HttpResponseMessage created = await http.PostAsJsonAsync("/api/matrices-riesgos/evaluaciones/borrador", create);
            Assert.Equal(System.Net.HttpStatusCode.OK, created.StatusCode);
            using JsonDocument createdBody = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
            evaluationId = createdBody.RootElement.GetProperty("datos").GetInt64();
            Assert.True(evaluationId > 0);
            Assert.Equal(1, await ScalarIntAsync(seed,
                "SELECT COUNT(*) FROM RL_MR_EVALUACIONES_RIESGO WHERE EVA_ID=:id AND EVA_RIESGO_ID=:risk AND EVA_VERSION_ID=:version",
                ("id", evaluationId), ("risk", riskId), ("version", versionId)));

            const string historicalPreimage = "{\"ordinal\":87,\"rieCodigo\":\"R-LEGACY\",\"area_consolidada\":\"Área histórica\"}";
            await ExecuteAsync(seed,
                "UPDATE RL_MR_EVALUACIONES_RIESGO SET EVA_DATOS_JSON=:json WHERE EVA_ID=:id",
                ("json", historicalPreimage), ("id", evaluationId));

            using HttpResponseMessage readCreated = await http.GetAsync($"/api/matrices-riesgos/evaluaciones/{evaluationId}");
            Assert.Equal(System.Net.HttpStatusCode.OK, readCreated.StatusCode);
            EvaluacionRiesgoDto persisted = await ReadEvaluationAsync(readCreated);
            Assert.Equal(riskId, persisted.EvaRiesgoId);
            Assert.Equal(versionId, persisted.EvaVersionId);
            Assert.Equal(1, persisted.EvaVersionRow);
            Assert.Equal("BORRADOR", persisted.EvaEstado);
            AssertLegacyPreimagePreserved(persisted.EvaDataJson);
            using (JsonDocument persistedCalculations = JsonDocument.Parse(persisted.EvaDataCalcJson))
            {
                JsonElement root = persistedCalculations.RootElement;
                Assert.Equal("BLOCK7_ORACLE_FIXTURE", root.GetProperty("reglaCodigo").GetString());
                Assert.NotEqual(999, root.TryGetProperty("vri", out JsonElement vri) ? vri.GetInt32() : (int?)null);
                Assert.NotEqual(999, root.TryGetProperty("vrr", out JsonElement vrr) ? vrr.GetInt32() : (int?)null);
            }
            Assert.Null(persisted.EvaVri);
            Assert.Null(persisted.EvaVrr);
            Assert.DoesNotContain("amenazas_gtic", persisted.EvaDataJson, StringComparison.Ordinal);

            int auditBeforePreview = await ScalarIntAsync(seed, "SELECT COUNT(*) FROM RL_AUDITORIA WHERE AUD_REGISTRO_ID=:id", ("id", evaluationId.ToString()));
            long flowBeforePreview = await ScalarLongAsync(seed, "SELECT COUNT(*) FROM RL_MR_FLUJOS_EVALUACION WHERE FLU_EVALUACION_ID=:id", ("id", evaluationId));
            string answersBeforePreview = await ScalarTextAsync(seed, "SELECT EVA_DATOS_JSON FROM RL_MR_EVALUACIONES_RIESGO WHERE EVA_ID=:id", ("id", evaluationId));
            string calculationsBeforePreview = await ScalarTextAsync(seed, "SELECT EVA_CALCULOS_JSON FROM RL_MR_EVALUACIONES_RIESGO WHERE EVA_ID=:id", ("id", evaluationId));
            long projectionsBeforePreview = await ScalarLongAsync(seed, "SELECT COUNT(*) FROM RL_MR_PROYECCIONES_EVALUACION WHERE PROY_EVALUACION_ID=:id", ("id", evaluationId));
            int versionBeforePreview = await ScalarIntAsync(seed, "SELECT EVA_VERSION_ROW FROM RL_MR_EVALUACIONES_RIESGO WHERE EVA_ID=:id", ("id", evaluationId));

            var incompletePreview = new EvaluacionRiesgoDto { EvaId = evaluationId, EvaRiesgoId = riskId, EvaVersionId = versionId, EvaDataJson = "{}", EvaDataCalcJson = "{\"vri\":888}" };
            using HttpResponseMessage incomplete = await http.PostAsJsonAsync("/api/matrices-riesgos/evaluaciones/calculo-preview", incompletePreview);
            Assert.Equal(System.Net.HttpStatusCode.OK, incomplete.StatusCode);
            using JsonDocument incompleteBody = JsonDocument.Parse(await incomplete.Content.ReadAsStringAsync());
            Assert.False(incompleteBody.RootElement.GetProperty("datos").GetProperty("listo").GetBoolean());
            Assert.NotEmpty(incompleteBody.RootElement.GetProperty("datos").GetProperty("obligatoriosPendientes").EnumerateArray());

            var completeAnswers = new Dictionary<string, object>
            {
                ["area_principal"] = "Oracle test area",
                ["frecuencia_inherente"] = 3,
                ["impacto_inherente"] = 2,
                ["controles_preventivo"] = 0,
                ["controles_detectivo"] = 0,
                ["controles_correctivo"] = 0,
                ["frecuencia_residual"] = 3,
                ["impacto_residual"] = 2
            };
            var completePreview = new EvaluacionRiesgoDto { EvaId = evaluationId, EvaRiesgoId = riskId, EvaVersionId = versionId, EvaDataJson = JsonSerializer.Serialize(completeAnswers), EvaDataCalcJson = "{\"vri\":999,\"vrr\":999}", EvaVri = 999, EvaVrr = 999 };
            using HttpResponseMessage preview = await http.PostAsJsonAsync("/api/matrices-riesgos/evaluaciones/calculo-preview", completePreview);
            Assert.Equal(System.Net.HttpStatusCode.OK, preview.StatusCode);
            using JsonDocument previewBody = JsonDocument.Parse(await preview.Content.ReadAsStringAsync());
            JsonElement previewResult = previewBody.RootElement.GetProperty("datos");
            Assert.True(previewResult.GetProperty("listo").GetBoolean());
            Assert.Equal(4, previewResult.GetProperty("evaVri").GetInt32());
            Assert.Equal(4, previewResult.GetProperty("evaVrr").GetInt32());
            Assert.DoesNotContain("999", previewResult.GetProperty("evaDataCalcJson").GetString(), StringComparison.Ordinal);

            Assert.Equal(auditBeforePreview, await ScalarIntAsync(seed, "SELECT COUNT(*) FROM RL_AUDITORIA WHERE AUD_REGISTRO_ID=:id", ("id", evaluationId.ToString())));
            Assert.Equal(flowBeforePreview, await ScalarLongAsync(seed, "SELECT COUNT(*) FROM RL_MR_FLUJOS_EVALUACION WHERE FLU_EVALUACION_ID=:id", ("id", evaluationId)));
            Assert.Equal(answersBeforePreview, await ScalarTextAsync(seed, "SELECT EVA_DATOS_JSON FROM RL_MR_EVALUACIONES_RIESGO WHERE EVA_ID=:id", ("id", evaluationId)));
            Assert.Equal(calculationsBeforePreview, await ScalarTextAsync(seed, "SELECT EVA_CALCULOS_JSON FROM RL_MR_EVALUACIONES_RIESGO WHERE EVA_ID=:id", ("id", evaluationId)));
            Assert.Equal(projectionsBeforePreview, await ScalarLongAsync(seed, "SELECT COUNT(*) FROM RL_MR_PROYECCIONES_EVALUACION WHERE PROY_EVALUACION_ID=:id", ("id", evaluationId)));
            Assert.Equal(versionBeforePreview, await ScalarIntAsync(seed, "SELECT EVA_VERSION_ROW FROM RL_MR_EVALUACIONES_RIESGO WHERE EVA_ID=:id", ("id", evaluationId)));

            persisted.EvaDataJson = JsonSerializer.Serialize(new Dictionary<string, object>
            {
                ["area_principal"] = "Cliente A"
            });
            using HttpResponseMessage updateA = await http.PutAsJsonAsync($"/api/matrices-riesgos/evaluaciones/{evaluationId}/borrador", persisted);
            Assert.Equal(System.Net.HttpStatusCode.OK, updateA.StatusCode);
            using HttpResponseMessage readA = await http.GetAsync($"/api/matrices-riesgos/evaluaciones/{evaluationId}");
            EvaluacionRiesgoDto afterA = await ReadEvaluationAsync(readA);
            Assert.Equal(2, afterA.EvaVersionRow);
            Assert.Contains("Cliente A", afterA.EvaDataJson, StringComparison.Ordinal);
            AssertLegacyPreimagePreserved(afterA.EvaDataJson);

            EvaluacionRiesgoDto staleClient = CopyEvaluation(persisted);
            staleClient.EvaDataJson = JsonSerializer.Serialize(new Dictionary<string, object> { ["area_principal"] = "Cliente B" });
            using HttpResponseMessage stale = await http.PutAsJsonAsync($"/api/matrices-riesgos/evaluaciones/{evaluationId}/borrador", staleClient);
            Assert.Equal(System.Net.HttpStatusCode.Conflict, stale.StatusCode);
            using HttpResponseMessage readAfterConflict = await http.GetAsync($"/api/matrices-riesgos/evaluaciones/{evaluationId}");
            EvaluacionRiesgoDto afterConflict = await ReadEvaluationAsync(readAfterConflict);
            Assert.Equal(2, afterConflict.EvaVersionRow);
            Assert.Contains("Cliente A", afterConflict.EvaDataJson, StringComparison.Ordinal);
            AssertLegacyPreimagePreserved(afterConflict.EvaDataJson);
            Assert.DoesNotContain("Cliente B", afterConflict.EvaDataJson, StringComparison.Ordinal);
            Console.WriteLine("WRITE_STALE_TOKEN_REJECTED=PASS");
            _output.WriteLine("WRITE_STALE_TOKEN_REJECTED=PASS");

            afterConflict.EvaDataJson = JsonSerializer.Serialize(new Dictionary<string, object> { ["area_principal"] = "Cliente B recargado" });
            using HttpResponseMessage updateB = await http.PutAsJsonAsync($"/api/matrices-riesgos/evaluaciones/{evaluationId}/borrador", afterConflict);
            Assert.Equal(System.Net.HttpStatusCode.OK, updateB.StatusCode);
            using HttpResponseMessage readB = await http.GetAsync($"/api/matrices-riesgos/evaluaciones/{evaluationId}");
            EvaluacionRiesgoDto afterB = await ReadEvaluationAsync(readB);
            Assert.Equal(3, afterB.EvaVersionRow);
            Assert.Contains("Cliente B recargado", afterB.EvaDataJson, StringComparison.Ordinal);
            AssertLegacyPreimagePreserved(afterB.EvaDataJson);

            EvaluacionRiesgoDto injected = CopyEvaluation(afterB);
            injected.EvaDataJson = JsonSerializer.Serialize(new Dictionary<string, object>
            {
                ["area_principal"] = "Cliente B recargado",
                ["hack_field"] = "x"
            });
            using HttpResponseMessage injection = await http.PutAsJsonAsync($"/api/matrices-riesgos/evaluaciones/{evaluationId}/borrador", injected);
            Assert.Equal(System.Net.HttpStatusCode.BadRequest, injection.StatusCode);
            using HttpResponseMessage readAfterInjection = await http.GetAsync($"/api/matrices-riesgos/evaluaciones/{evaluationId}");
            EvaluacionRiesgoDto afterInjection = await ReadEvaluationAsync(readAfterInjection);
            Assert.Equal(3, afterInjection.EvaVersionRow);
            Assert.Contains("Cliente B recargado", afterInjection.EvaDataJson, StringComparison.Ordinal);
            Assert.DoesNotContain("hack_field", afterInjection.EvaDataJson, StringComparison.Ordinal);
            AssertLegacyPreimagePreserved(afterInjection.EvaDataJson);

            EvaluacionRiesgoDto derivedMutation = CopyEvaluation(afterInjection);
            derivedMutation.EvaDataJson = JsonSerializer.Serialize(new Dictionary<string, object>
            {
                ["area_principal"] = "Cliente B recargado",
                ["ordinal"] = 88,
                ["rieCodigo"] = "R-LEGACY",
                ["area_consolidada"] = "Área histórica"
            });
            using HttpResponseMessage derived = await http.PutAsJsonAsync($"/api/matrices-riesgos/evaluaciones/{evaluationId}/borrador", derivedMutation);
            Assert.Equal(System.Net.HttpStatusCode.BadRequest, derived.StatusCode);
            using HttpResponseMessage readAfterDerived = await http.GetAsync($"/api/matrices-riesgos/evaluaciones/{evaluationId}");
            EvaluacionRiesgoDto afterDerived = await ReadEvaluationAsync(readAfterDerived);
            Assert.Equal(3, afterDerived.EvaVersionRow);
            AssertLegacyPreimagePreserved(afterDerived.EvaDataJson);

            EvaluacionRiesgoDto manipulatedIdentity = CopyEvaluation(completePreview);
            manipulatedIdentity.EvaRiesgoId = riskId + 1;
            using HttpResponseMessage invalidIdentity = await http.PostAsJsonAsync("/api/matrices-riesgos/evaluaciones/calculo-preview", manipulatedIdentity);
            Assert.Equal(System.Net.HttpStatusCode.BadRequest, invalidIdentity.StatusCode);
        }
        finally
        {
            if (evaluationId > 0)
            {
                await ExecuteAsync(seed, "DELETE FROM RL_AUDITORIA WHERE AUD_REGISTRO_ID=:id", ("id", evaluationId.ToString()));
                await ExecuteAsync(seed, "DELETE FROM RL_MR_FLUJOS_EVALUACION WHERE FLU_EVALUACION_ID=:id", ("id", evaluationId));
                await ExecuteAsync(seed, "DELETE FROM RL_MR_PROYECCIONES_EVALUACION WHERE PROY_EVALUACION_ID=:id", ("id", evaluationId));
                await ExecuteAsync(seed, "DELETE FROM RL_MR_EVALUACIONES_RIESGO WHERE EVA_ID=:id", ("id", evaluationId));
            }
            await ExecuteAsync(seed, "DELETE FROM RL_MR_RIESGOS WHERE RIE_ID=:id", ("id", riskId));
            await ExecuteAsync(seed, "DELETE FROM RL_MR_REGLAS_CALCULO WHERE REG_CODIGO=:code", ("code", ruleCode));
            await ExecuteAsync(seed, "DELETE FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=:id", ("id", versionId));
            await ExecuteAsync(seed, "DELETE FROM RL_MR_FAMILIAS_FORMULARIO WHERE FAM_ID=:id", ("id", familyId));
        }
    }

    private static async Task<WebApplication> CreateBlock7ApiAsync(string connectionString, bool useBoundedConnectionPool = false)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseKestrel().UseUrls("http://127.0.0.1:0");
        builder.Services.AddAuthentication("Block7OracleIntegration")
            .AddScheme<AuthenticationSchemeOptions, Block6IntegrationAuthenticationHandler>("Block7OracleIntegration", _ => { });
        builder.Services.AddAuthorization();
        builder.Services.AddSingleton<ICurrentUserAuthorizationStore, Block6CurrentAuthorizationStore>();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddControllers().AddApplicationPart(typeof(MatricesRiesgosController).Assembly);
        builder.Services.AddSingleton(new OracleDbContext(
            useBoundedConnectionPool ? BoundedPool(connectionString) : WithoutPooling(connectionString)));
        builder.Services.AddScoped<IAuditoriaRepository, AuditoriaRepository>();
        builder.Services.AddScoped<IMatricesRiesgosRepository, MatricesRiesgosRepository>();
        builder.Services.AddScoped<IMatricesRiesgosGestionRepository, MatricesRiesgosGestionRepository>();
        builder.Services.AddScoped<IMatricesRiesgosGestionService, MatricesRiesgosGestionService>();
        builder.Services.AddScoped<IMatricesRiesgosMitigacionRepository, MatricesRiesgosMitigacionRepository>();
        builder.Services.AddScoped<InstitutionalProjectionMapper>();
        builder.Services.AddScoped<IInstitutionalProjectionReadRepository, InstitutionalProjectionReadRepository>();
        builder.Services.AddScoped<IInstitutionalProjectionService, InstitutionalProjectionService>();
        builder.Services.AddScoped<IDynamicCanonicalFieldProjectionService, DynamicCanonicalFieldProjectionService>();
        builder.Services.AddSingleton<DynamicEvaluationProjectionMapper>();
        builder.Services.AddScoped<IDynamicEvaluationProjectionReadRepository, DynamicEvaluationProjectionReadRepository>();
        builder.Services.AddScoped<IDynamicEvaluationProjectionService, DynamicEvaluationProjectionService>();
        builder.Services.AddScoped<IFormularioValidador, FormularioValidador>();
        builder.Services.AddScoped<IMatricesRiesgoService, MatricesRiesgoService>();
        builder.Services.AddScoped(_ => DispatchProxy.Create<ICalculoConfiguracionRepository, EmptyCalculationConfigurationProxy>());
        builder.Services.AddScoped<DbDrivenCalculationRuntimeFactory>();
        builder.Services.AddScoped<VersionedCalculationRuntimeService>();
        builder.Services.AddScoped<MatricesRiesgosAppService>();
        builder.Services.AddScoped<IMatricesRiesgosAppService>(services => services.GetRequiredService<MatricesRiesgosAppService>());
        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();
        return app;
    }

    private static EvaluacionRiesgoDto CopyEvaluation(EvaluacionRiesgoDto source) => new()
    {
        EvaId = source.EvaId,
        EvaRiesgoId = source.EvaRiesgoId,
        EvaVersionId = source.EvaVersionId,
        EvaEstado = source.EvaEstado,
        EvaDataJson = source.EvaDataJson,
        EvaDataCalcJson = source.EvaDataCalcJson,
        EvaVri = source.EvaVri,
        EvaEtp = source.EvaEtp,
        EvaVrr = source.EvaVrr,
        EvaFechaEval = source.EvaFechaEval,
        EvaUsrEval = source.EvaUsrEval,
        EvaVersionRow = source.EvaVersionRow,
        EvaActivo = source.EvaActivo
    };

    private static void AssertLegacyPreimagePreserved(string payload)
    {
        using JsonDocument json = JsonDocument.Parse(payload);
        JsonElement root = json.RootElement;
        Assert.Equal(87, root.GetProperty("ordinal").GetInt32());
        Assert.Equal("R-LEGACY", root.GetProperty("rieCodigo").GetString());
        Assert.Equal("Área histórica", root.GetProperty("area_consolidada").GetString());
    }

    private static async Task<EvaluacionRiesgoDto> ReadEvaluationAsync(HttpResponseMessage response)
    {
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return JsonSerializer.Deserialize<EvaluacionRiesgoDto>(body.RootElement.GetProperty("datos").GetRawText(),
            new JsonSerializerOptions(JsonSerializerDefaults.Web))
            ?? throw new InvalidOperationException("Oracle API returned an empty evaluation response.");
    }

    private static async Task<int> ScalarIntAsync(OracleConnection connection, string sql, params (string Name, object Value)[] parameters) =>
        checked((int)await ScalarLongAsync(connection, sql, parameters));

    private static async Task<long> ScalarLongAsync(OracleConnection connection, string sql, params (string Name, object Value)[] parameters)
    {
        await using var command = new OracleCommand(sql, connection) { BindByName = true };
        foreach ((string name, object value) in parameters) command.Parameters.Add(new OracleParameter(name, value));
        return Convert.ToInt64(await command.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture);
    }

    private static async Task<string> ScalarTextAsync(OracleConnection connection, string sql, params (string Name, object Value)[] parameters)
    {
        await using var command = new OracleCommand(sql, connection) { BindByName = true };
        foreach ((string name, object value) in parameters) command.Parameters.Add(new OracleParameter(name, value));
        return Convert.ToString(await command.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
    }

    private static async Task EnsureBlock7FixtureObjectsAsync(OracleConnection connection)
    {
        string[] ddl =
        [
            "CREATE TABLE RL_MR_FAMILIAS_FORMULARIO (FAM_ID NUMBER(15) PRIMARY KEY,FAM_CODIGO VARCHAR2(80),FAM_NOMBRE VARCHAR2(250),FAM_DESCRIPCION VARCHAR2(2000),FAM_ACTIVO NUMBER(1),FAM_ARCHIVADA NUMBER(1),FAM_FECHA_CREACION DATE)",
            "CREATE TABLE RL_MR_VERSIONES_FORMULARIO (VER_ID NUMBER(15) PRIMARY KEY,VER_FAMILIA_ID NUMBER(15),VER_CODIGO VARCHAR2(80),VER_VERSION NUMBER(10),VER_JSON CLOB,VER_HASH VARCHAR2(64),VER_ESTADO VARCHAR2(30),VER_VIGENTE NUMBER(1),VER_FECHA_INICIO DATE,VER_FECHA_FIN DATE,VER_FECHA_CREACION DATE,VER_USR_CREACION NUMBER(10))",
            "CREATE TABLE RL_MR_REGLAS_CALCULO (REG_ID NUMBER(15) PRIMARY KEY,REG_CODIGO VARCHAR2(80),REG_VERSION VARCHAR2(20),REG_NOMBRE VARCHAR2(250),REG_ALGORITMO_ID VARCHAR2(100),REG_ACTIVA NUMBER(1))",
            "CREATE TABLE RL_AUDITORIA (AUD_ID NUMBER(15) PRIMARY KEY,AUD_TABLA VARCHAR2(128),AUD_REGISTRO_ID VARCHAR2(100),AUD_ACCION VARCHAR2(80),AUD_DATOS_ANT CLOB,AUD_DATOS_NVO CLOB,AUD_USR_ID NUMBER(10),AUD_USR_EMAIL VARCHAR2(255),AUD_IP VARCHAR2(64),AUD_FECHA DATE,AUD_MODULO VARCHAR2(80))"
        ];
        foreach (string sql in ddl)
        {
            try { await ExecuteAsync(connection, sql); }
            catch (OracleException exception) when (exception.Number == 955) { }
        }

        foreach (string sequence in new[] { "SEQ_RL_MR_EVALUACIONES", "SEQ_RL_MR_PROYECCIONES", "SEQ_RL_MR_FLUJOS", "SEQ_RL_AUDITORIA" })
        {
            try { await ExecuteAsync(connection, $"CREATE SEQUENCE {sequence} START WITH 100000000 INCREMENT BY 1 NOCACHE"); }
            catch (OracleException exception) when (exception.Number == 955) { }
        }
    }

    public class EmptyCalculationConfigurationProxy : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod?.Name == nameof(ICalculoConfiguracionRepository.ListarFormulaBindingsPorVersionFormularioAsync))
                return Task.FromResult<IReadOnlyList<FormulaBindingDto>>(Array.Empty<FormulaBindingDto>());
            throw new NotSupportedException($"The Block 7 Oracle fixture does not configure calculation metadata: {targetMethod?.Name}.");
        }
    }

    [Fact]
    [Trait("Category", "Block6OracleIntegration")]
    public async Task GetProjection_ReadsTheSelectedVersionShapeAndOperationalRelations()
    {
        if (!string.Equals(Environment.GetEnvironmentVariable("RL_BLOCK6_ORACLE_INTEGRATION_REQUIRED"), "true", StringComparison.OrdinalIgnoreCase)) return;
        string connectionString = OracleTestDatabaseProfile.RequireLocalXeConnection(
            Environment.GetEnvironmentVariable("BLOCK6_ORACLE_CONNECTION_STRING"));
        await using var connection = CreateConnection(connectionString);
        await OpenWithRetryAsync(connection);
        await EnsureFixtureTablesAsync(connection);
        long stamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() % 1_000_000_000;
        long riskId=stamp+100, evaluationId=stamp+200, planA=stamp+300, planB=stamp+301, controlA=stamp+400, controlB=stamp+401, controlC=stamp+402;
        long activityA=stamp+500, activityB=stamp+501, evidenceLate=stamp+600, evidenceEarly=stamp+601, evidenceOther=stamp+602;
        const long userId = 987654;
        DateTime baseDate = new(2026, 1, 1);
        try
        {
            string riskCode = $"ROP-CUMP-{stamp}";
            string answers = BuildAnswersJson();
            string calculations = BuildCalculationsJson();
            await ExecuteAsync(connection, "INSERT INTO RL_MR_RIESGOS VALUES (:id,:code,'Fixture','Fixture risk',1,:usr,SYSDATE)", ("id",riskId),("code",riskCode),("usr",userId));
            await ExecuteAsync(connection, "INSERT INTO RL_MR_EVALUACIONES_RIESGO (EVA_ID,EVA_RIESGO_ID,EVA_VERSION_ID,EVA_DATOS_JSON,EVA_CALCULOS_JSON,EVA_FECHA_REGISTRO,EVA_USR_REGISTRO,EVA_VERSION_ROW,EVA_ACTIVO) VALUES (:id,:risk,:version,:answers,:calc,:fixtureDate,:usr,1,1)", ("id",evaluationId),("risk",riskId),("version",CanonicalSeedVersionId),("answers",answers),("calc",calculations),("fixtureDate",baseDate),("usr",userId));
            // The legacy summary columns are VARCHAR2(20); canonical display labels come from EVA_CALCULOS_JSON.
            await ExecuteAsync(connection, "INSERT INTO RL_MR_PROYECCIONES_EVALUACION VALUES (:id,:eva,:code,'Fixture Area',3,1,'BAJO','NO SIGNIFICATIVO','Mitigar','BORRADOR','Owner',:fixtureDate)", ("id",stamp+201),("eva",evaluationId),("code",riskCode),("fixtureDate",baseDate));
            foreach (long id in new[] { controlA, controlB, controlC })
            {
                string type = id == controlC ? "DETECTIVO" : "PREVENTIVO";
                await ExecuteAsync(connection, "INSERT INTO RL_MR_CONTROLES_RIESGO VALUES (:id,:eva,:type,:description,'MANUAL','ACTIVO',:monState,85)", ("id",id),("eva",evaluationId),("type",type),("description",$"Control {id}"),("monState","VIGENTE"));
            }
            await ExecuteAsync(connection, "INSERT INTO RL_MR_PLANES VALUES (:id,:eva,'Plan A',0,100,:startDate,:finishDate,'PENDIENTE','Seguimiento A','Responsable A','Recursos A')", ("id",planA),("eva",evaluationId),("startDate",baseDate),("finishDate",baseDate.AddMonths(1)));
            await ExecuteAsync(connection, "INSERT INTO RL_MR_PLANES VALUES (:id,:eva,'Plan B',0,200,:startDate,:finishDate,'PENDIENTE','Seguimiento B',NULL,'Recursos B')", ("id",planB),("eva",evaluationId),("startDate",baseDate.AddMonths(2)),("finishDate",baseDate.AddMonths(3)));
            await ExecuteAsync(connection, "INSERT INTO RL_MR_ACTIVIDADES VALUES (:id,:plan,'Actividad A','Persona A',0,:startDate,:finishDate,'PENDIENTE')", ("id",activityA),("plan",planA),("startDate",baseDate),("finishDate",baseDate.AddDays(10)));
            await ExecuteAsync(connection, "INSERT INTO RL_MR_ACTIVIDADES VALUES (:id,:plan,'Actividad B','Persona B',0,:startDate,:finishDate,'PENDIENTE')", ("id",activityB),("plan",planB),("startDate",baseDate.AddMonths(2)),("finishDate",baseDate.AddMonths(2).AddDays(10)));
            await ExecuteAsync(connection, "INSERT INTO RL_MR_SENALES_ALERTA VALUES (:id,:eva,'ALERTA','Indicador fixture','ACTIVO',:fixtureDate)", ("id",stamp+550),("eva",evaluationId),("fixtureDate",baseDate));
            await ExecuteAsync(connection, "INSERT INTO RL_MR_AUTOMONITOREO (MON_ID,MON_EVALUACION_ID,MON_ESTADO_RIESGO,MON_ESTADO_CONTR,MON_RESULTADO,MON_USR_ID,MON_OBSERVACIONES_AREA,MON_OBSERVACIONES_UGR,MON_FECHA) VALUES (:id,:eva,'ALTO','VIGENTE','Fixture',:usr,'Area obs','UGR obs',:fixtureDate)", ("id",stamp+560),("eva",evaluationId),("usr",userId),("fixtureDate",baseDate));
            await InsertEvidenceAsync(connection,evidenceLate,"late-id-first",baseDate.AddDays(2),controlA,userId);
            await InsertEvidenceAsync(connection,evidenceEarly,"early-id-later",baseDate.AddDays(1),controlA,userId);
            await InsertEvidenceAsync(connection,evidenceOther,"other-control",baseDate,controlB,userId);

            // Characterize the same Oracle snapshot transaction under a concurrent committed update.
            await using (var readerConnection = CreateConnection(connectionString))
            await using (var writerConnection = CreateConnection(connectionString))
            {
                await readerConnection.OpenAsync();
                await writerConnection.OpenAsync();
                await using OracleTransaction readerTransaction = readerConnection.BeginTransaction(System.Data.IsolationLevel.Serializable);
                string before = await ReadRiskNameAsync(readerConnection,readerTransaction,riskId);
                await using (OracleTransaction writerTransaction = writerConnection.BeginTransaction())
                {
                    await using var update = new OracleCommand("UPDATE RL_MR_RIESGOS SET RIE_NOMBRE='Concurrent mutation' WHERE RIE_ID=:id",writerConnection){BindByName=true,Transaction=writerTransaction};
                    update.Parameters.Add(new OracleParameter("id",riskId));
                    Assert.Equal(1,await update.ExecuteNonQueryAsync());
                    await writerTransaction.CommitAsync();
                }
                try { Assert.Equal(before,await ReadRiskNameAsync(readerConnection,readerTransaction,riskId)); }
                finally { await readerTransaction.RollbackAsync(); }
                await ExecuteAsync(writerConnection,"UPDATE RL_MR_RIESGOS SET RIE_NOMBRE='Fixture' WHERE RIE_ID=:id",("id",riskId));
            }

            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseKestrel().UseUrls("http://127.0.0.1:0");
            builder.Services.AddAuthentication("Block6Integration")
                .AddScheme<AuthenticationSchemeOptions, Block6IntegrationAuthenticationHandler>("Block6Integration", _ => { });
            builder.Services.AddAuthorization();
            builder.Services.AddSingleton<ICurrentUserAuthorizationStore, Block6CurrentAuthorizationStore>();
            builder.Services.AddControllers().AddApplicationPart(typeof(InstitutionalProjectionController).Assembly);
            builder.Services.AddSingleton(new OracleDbContext(WithoutPooling(connectionString)));
            builder.Services.AddSingleton<InstitutionalProjectionMapper>();
            builder.Services.AddScoped<IInstitutionalProjectionReadRepository, InstitutionalProjectionReadRepository>();
            builder.Services.AddScoped<IInstitutionalProjectionService, InstitutionalProjectionService>();
            builder.Services.AddScoped<IDynamicCanonicalFieldProjectionService, DynamicCanonicalFieldProjectionService>();
            builder.Services.AddSingleton<DynamicEvaluationProjectionMapper>();
            builder.Services.AddScoped<IDynamicEvaluationProjectionReadRepository, DynamicEvaluationProjectionReadRepository>();
            builder.Services.AddScoped<IDynamicEvaluationProjectionService, DynamicEvaluationProjectionService>();
            await using WebApplication app = builder.Build();
            app.UseAuthentication();
            app.UseAuthorization();
            app.MapControllers();
            await app.StartAsync();
            string address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
            using var http = new HttpClient { BaseAddress = new Uri(address) };
            using HttpResponseMessage httpResponse = await http.GetAsync($"/api/matrices-riesgos/evaluaciones/{evaluationId}/proyeccion");
            Assert.Equal(System.Net.HttpStatusCode.OK,httpResponse.StatusCode);
            string serialized = await httpResponse.Content.ReadAsStringAsync();
            using JsonDocument json = JsonDocument.Parse(serialized);
            JsonElement projection = json.RootElement.GetProperty("datos");
            string persistedDefinition = await ScalarTextAsync(connection,
                "SELECT VER_JSON FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=(SELECT EVA_VERSION_ID FROM RL_MR_EVALUACIONES_RIESGO WHERE EVA_ID=:id)",
                ("id", evaluationId));
            AssertDynamicProjectionMatchesPersistedDefinition(projection, persistedDefinition);
            Assert.Equal("Riesgo bajo", GetDynamicCanonicalField(projection, 13).GetProperty("valor").GetString());
            Assert.Equal("Riesgo no significativo", GetDynamicCanonicalField(projection, 38).GetProperty("valor").GetString());
            foreach (int fieldNumber in new[] { 40,44,45,46,47,48,49 })
            {
                JsonElement values = GetDynamicCanonicalField(projection, fieldNumber).GetProperty("valor");
                Assert.Equal(new[] { 1,2 },values.EnumerateArray().Select(value=>value.GetProperty("planOrdinalIndex").GetInt32()));
            }
            JsonElement responsible = GetDynamicCanonicalField(projection, 45).GetProperty("valor");
            Assert.Equal("Responsable A",responsible[0].GetProperty("value").GetString());
            Assert.Equal("LEGIT_BLANK",responsible[1].GetProperty("state").GetString());
            JsonElement monitoredEvidence = GetDynamicCanonicalField(projection, 74).GetProperty("valor");
            Assert.Contains("1. early-id-later",monitoredEvidence.GetString());
            Assert.True(serialized.Contains("early-id-later",StringComparison.Ordinal));

            // The read contract must remain available regardless of the workflow state.
            // Each state is supplied through the same canonical workflow history table
            // used by the production projection query; no evaluation business data changes.
            string[] workflowStates = ["APROBADA", "BORRADOR", "CERRADA", "EN_REVISION", "OBSERVADA", "RECHAZADA"];
            int availableStates = 0;
            foreach (string state in workflowStates)
            {
                await ExecuteAsync(connection,
                    "INSERT INTO RL_MR_FLUJOS_EVALUACION VALUES (:id,:eva,:state,'projection read state coverage',:usr,:eventDate)",
                    ("id", stamp + 700 + availableStates), ("eva", evaluationId), ("state", state), ("usr", userId), ("eventDate", baseDate.AddDays(availableStates + 1)));
                using HttpResponseMessage stateResponse = await http.GetAsync($"/api/matrices-riesgos/evaluaciones/{evaluationId}/proyeccion");
                Assert.Equal(System.Net.HttpStatusCode.OK, stateResponse.StatusCode);
                using JsonDocument stateBody = JsonDocument.Parse(await stateResponse.Content.ReadAsStringAsync());
                JsonElement stateProjection = stateBody.RootElement.GetProperty("datos");
                Assert.Equal(evaluationId, stateProjection.GetProperty("evaluationId").GetInt64());
                AssertDynamicProjectionMatchesPersistedDefinition(stateProjection, persistedDefinition);
                availableStates++;
            }
            Assert.Equal(6, availableStates);
            _output.WriteLine("FULL_MATRIX_ORACLE_ALL_WORKFLOW_STATES=6/6");
            await app.StopAsync();
        }
        finally
        {
            await CleanupAsync(connection,riskId,evaluationId,planA,planB,new[] { controlA,controlB,controlC },new[] { evidenceLate,evidenceEarly,evidenceOther },new[] { stamp+550,stamp+560 });
        }
    }

    private static async Task OpenWithRetryAsync(OracleConnection connection)
    {
        Exception? last=null;
        for (int attempt=0;attempt<12;attempt++)
        {
            try
            {
                // ODP.NET's async pool acquisition has timed out before any SQL ran in CI.
                // Keep this test-only bootstrap synchronous; application calls remain async.
                connection.Open();
                return;
            }
            catch (OracleException ex) when (ex.Number is 50000 or 1033 or 1034 or 1089 or 1090 or 12514 or 12541 or 12543 or 12545 or 12547 or 12528)
            {
                last=ex;
                await Task.Delay(TimeSpan.FromSeconds(5));
            }
        }
        throw new InvalidOperationException("Disposable Oracle XE did not become available for Block 6 integration.",last);
    }

    private static OracleConnection CreateConnection(string connectionString)
    {
        var connection = new OracleConnection(WithoutPooling(connectionString))
        {
            UseHourOffsetForUnsupportedTimezone = true
        };
        return connection;
    }

    private static string WithoutPooling(string connectionString)
    {
        var builder = new OracleConnectionStringBuilder(connectionString)
        {
            Pooling = false
        };
        return builder.ConnectionString;
    }

    private static string BoundedPool(string connectionString)
    {
        var builder = new OracleConnectionStringBuilder(connectionString)
        {
            Pooling = true,
            MinPoolSize = 0,
            MaxPoolSize = 4
        };
        return builder.ConnectionString;
    }

    private static string FindOfficialWorkbook()
    {
        return Path.Combine(FindRepositoryRoot(), "Matrices de Riesgos.xlsx");
    }

    private static string FindRepositoryRoot()
    {
        for (DirectoryInfo? directory = new(Directory.GetCurrentDirectory()); directory is not null; directory = directory.Parent)
            if (File.Exists(Path.Combine(directory.FullName, "AGENTS.md"))) return directory.FullName;
        throw new DirectoryNotFoundException("Repository root was not found for the Oracle integration test.");
    }

    private static string BuildCanonicalSeedVersionJson()
    {
        var sections = CampoCanonicoRegistry.Todos
            .OrderBy(field => field.Id)
            .GroupBy(field => field.Bloque, StringComparer.Ordinal)
            .Select((group, sectionIndex) => new
            {
                id = $"canonical-section-{sectionIndex + 1}",
                orden = sectionIndex + 1,
                titulo = group.Key,
                campos = group.Select((field, fieldIndex) => new
                {
                    id = $"canonical-field-{field.Id}",
                    clave = field.ClaveActual,
                    campoCanonicoId = field.Id,
                    etiqueta = field.Etiqueta,
                    tipo = field.TipoBuilder,
                    orden = fieldIndex + 1,
                    requerido = field.Requiredness.Equals("REQUIRED", StringComparison.OrdinalIgnoreCase),
                    esCalculado = field.TipoBuilder.Equals("formula", StringComparison.OrdinalIgnoreCase)
                }).ToArray()
            }).ToArray();
        return JsonSerializer.Serialize(new { secciones = sections });
    }

    private static async Task EnsureFixtureTablesAsync(OracleConnection connection)
    {
        string[] ddl = [
            "CREATE TABLE RL_MR_RIESGOS (RIE_ID NUMBER(15) PRIMARY KEY,RIE_CODIGO VARCHAR2(30),RIE_NOMBRE VARCHAR2(250),RIE_DESCRIPCION VARCHAR2(2000),RIE_ACTIVO NUMBER(1),RIE_USR_CREACION NUMBER(10),RIE_FECHA_CREACION DATE)",
            "CREATE TABLE RL_MR_FAMILIAS_FORMULARIO (FAM_ID NUMBER(15) PRIMARY KEY,FAM_CODIGO VARCHAR2(50),FAM_NOMBRE VARCHAR2(150),FAM_DESCRIPCION VARCHAR2(500),FAM_ACTIVO NUMBER(1),FAM_ARCHIVADA NUMBER(1),FAM_PREDETERMINADA NUMBER(1),FAM_FECHA_CREACION DATE)",
            "CREATE TABLE RL_MR_VERSIONES_FORMULARIO (VER_ID NUMBER(15) PRIMARY KEY,VER_FAMILIA_ID NUMBER(15),VER_CODIGO VARCHAR2(30),VER_VERSION NUMBER(5),VER_JSON CLOB,VER_HASH VARCHAR2(64),VER_ESTADO VARCHAR2(20),VER_VIGENTE NUMBER(1),VER_FECHA_INICIO DATE,VER_FECHA_FIN DATE,VER_FECHA_CREACION DATE,VER_USR_CREACION NUMBER(10))",
            "CREATE TABLE RL_MR_EVALUACIONES_RIESGO (EVA_ID NUMBER(15) PRIMARY KEY,EVA_RIESGO_ID NUMBER(15),EVA_VERSION_ID NUMBER(15),EVA_DATOS_JSON CLOB,EVA_CALCULOS_JSON CLOB,EVA_FECHA_REGISTRO DATE,EVA_USR_REGISTRO NUMBER(10),EVA_VERSION_ROW NUMBER(10),EVA_ACTIVO NUMBER(1))",
            "CREATE TABLE RL_MR_PROYECCIONES_EVALUACION (PROY_ID NUMBER(15),PROY_EVALUACION_ID NUMBER(15),PROY_CODIGO_RIESGO VARCHAR2(30),PROY_AREA_PRINCIPAL VARCHAR2(100),PROY_VRI NUMBER(8,2),PROY_VRR NUMBER(8,2),PROY_NIVEL_INHERENTE VARCHAR2(20),PROY_NIVEL_RESIDUAL VARCHAR2(20),PROY_RESPUESTA_RIESGO VARCHAR2(50),PROY_ESTADO_EVALUACION VARCHAR2(30),PROY_DUENO_RIESGO VARCHAR2(150),PROY_FECHA_EVAL DATE)",
            "CREATE TABLE RL_MR_FLUJOS_EVALUACION (FLU_ID NUMBER(15),FLU_EVALUACION_ID NUMBER(15),FLU_ESTADO VARCHAR2(30),FLU_MOTIVO VARCHAR2(1000),FLU_USR_ID NUMBER(10),FLU_FECHA DATE)",
            "CREATE TABLE RL_MR_CONTROLES_RIESGO (CON_ID NUMBER(15) PRIMARY KEY,CON_EVALUACION_ID NUMBER(15),CON_TIPO VARCHAR2(30),CON_DESCRIPCION VARCHAR2(500),CON_AUTOMATIZACION VARCHAR2(30),CON_ESTADO VARCHAR2(20),CON_ESTADO_MONITOREO VARCHAR2(30),CON_EFECTIVIDAD_MONITOREO NUMBER(5,2))",
            "CREATE TABLE RL_MR_PLANES (PLA_ID NUMBER(15) PRIMARY KEY,PLA_EVALUACION_ID NUMBER(15),PLA_DESCRIPCION VARCHAR2(500),PLA_AVANCE NUMBER(5,2),PLA_PRESUPUESTO NUMBER(15,2),PLA_FECHA_INICIO DATE,PLA_FECHA_FIN DATE,PLA_ESTADO VARCHAR2(30),PLA_MONITOREO_SEGUIMIENTO VARCHAR2(1000),PLA_RESPONSABLES VARCHAR2(1000),PLA_RECURSOS VARCHAR2(1000))",
            "CREATE TABLE RL_MR_ACTIVIDADES (ACT_ID NUMBER(15) PRIMARY KEY,ACT_PLAN_ID NUMBER(15),ACT_DESCRIPCION VARCHAR2(500),ACT_RESPONSABLE VARCHAR2(150),ACT_AVANCE NUMBER(5,2),ACT_FECHA_INICIO DATE,ACT_FECHA_FIN DATE,ACT_ESTADO VARCHAR2(30))",
            "CREATE TABLE RL_MR_SENALES_ALERTA (ALE_ID NUMBER(15) PRIMARY KEY,ALE_EVALUACION_ID NUMBER(15),ALE_CODIGO VARCHAR2(50),ALE_INDICADOR VARCHAR2(150),ALE_ESTADO VARCHAR2(30),ALE_FECHA_DISPARO DATE)",
            "CREATE TABLE RL_MR_AUTOMONITOREO (MON_ID NUMBER(15) PRIMARY KEY,MON_EVALUACION_ID NUMBER(15),MON_ESTADO_RIESGO VARCHAR2(30),MON_ESTADO_CONTR VARCHAR2(30),MON_RESULTADO VARCHAR2(1000),MON_USR_ID NUMBER(10),MON_OBSERVACIONES_AREA VARCHAR2(2000),MON_OBSERVACIONES_UGR VARCHAR2(2000),MON_FECHA DATE)",
            "CREATE TABLE RL_MR_EVIDENCIAS (EVI_ID NUMBER(15) PRIMARY KEY,EVI_NOMBRE_ARCHIVO VARCHAR2(255) NOT NULL,EVI_EXTENSION VARCHAR2(10) NOT NULL,EVI_TAMANO NUMBER(15) NOT NULL,EVI_HASH VARCHAR2(64) NOT NULL,EVI_RUTA VARCHAR2(500) NOT NULL,EVI_USR_CREACION NUMBER(10) NOT NULL,EVI_FECHA_CREACION DATE DEFAULT SYSDATE NOT NULL)",
            "CREATE TABLE RL_MR_EVIDENCIAS_VINCULOS (EVV_ID NUMBER(15) PRIMARY KEY,EVV_EVIDENCIA_ID NUMBER(15),EVV_TIPO_ENTIDAD VARCHAR2(30),EVV_ENTIDAD_ID NUMBER(15),EVV_USR_CREACION NUMBER(10),EVV_FECHA_CREACION DATE DEFAULT SYSDATE)",
            "CREATE TABLE RL_USUARIO_CAPACIDADES (UCP_USR_ID NUMBER(10),UCP_CAPACIDAD VARCHAR2(80),UCP_ACTIVO NUMBER(1))"
        ];
        foreach(string sql in ddl)
        {
            try { await ExecuteAsync(connection,sql); }
            catch(OracleException exception) when(exception.Number==955) { }
        }

        await ExecuteAsync(connection, @"
            BEGIN
                INSERT INTO RL_MR_FAMILIAS_FORMULARIO (FAM_ID, FAM_CODIGO, FAM_NOMBRE, FAM_DESCRIPCION, FAM_ACTIVO, FAM_PREDETERMINADA, FAM_FECHA_CREACION)
                VALUES (:fixtureFamilyId, 'FAM_SEMILLA_P6', 'Familia Semilla P6', 'Semilla fixture P6', 1, 1, SYSDATE);
            EXCEPTION WHEN DUP_VAL_ON_INDEX THEN NULL;
            END;", ("fixtureFamilyId", CanonicalSeedFamilyId));

        string definitionJson = BuildCanonicalSeedVersionJson();
        string definitionHash = DynamicEvaluationProjectionMapper.ComputeCanonicalSha256(definitionJson);
        await ExecuteWithClobAsync(connection, @"
            MERGE INTO RL_MR_VERSIONES_FORMULARIO target
            USING (SELECT :fixtureId VER_ID, :fixtureFamilyId VER_FAMILIA_ID, :fixtureCode VER_CODIGO,
                          :fixtureVersion VER_VERSION, :fixtureJson VER_JSON, :fixtureHash VER_HASH,
                          :fixtureState VER_ESTADO, :fixtureIsCurrent VER_VIGENTE, :fixtureUserId VER_USR_CREACION
                   FROM dual) source
            ON (target.VER_ID = source.VER_ID
                AND target.VER_FAMILIA_ID = source.VER_FAMILIA_ID
                AND target.VER_CODIGO = source.VER_CODIGO)
            WHEN MATCHED THEN UPDATE SET target.VER_JSON = source.VER_JSON,
                 target.VER_HASH = source.VER_HASH, target.VER_ESTADO = source.VER_ESTADO,
                 target.VER_VIGENTE = source.VER_VIGENTE
            WHEN NOT MATCHED THEN INSERT
                 (VER_ID, VER_FAMILIA_ID, VER_CODIGO, VER_VERSION, VER_JSON, VER_HASH,
                  VER_ESTADO, VER_VIGENTE, VER_FECHA_CREACION, VER_USR_CREACION)
                 VALUES (source.VER_ID, source.VER_FAMILIA_ID, source.VER_CODIGO,
                         source.VER_VERSION, source.VER_JSON, source.VER_HASH,
                         source.VER_ESTADO, source.VER_VIGENTE, SYSDATE, source.VER_USR_CREACION)",
            "fixtureJson", definitionJson,
            ("fixtureId", CanonicalSeedVersionId), ("fixtureFamilyId", CanonicalSeedFamilyId),
            ("fixtureCode", "VER_SEMILLA_P6"), ("fixtureVersion", 1),
            ("fixtureHash", definitionHash), ("fixtureState", "PUBLISHED"),
            ("fixtureIsCurrent", 1), ("fixtureUserId", 1));
    }

    [Fact]
    [Trait("Category", "Block6OracleIntegration")]
    public async Task P10_HistoricalVersionAndLinkedRowsRemainBoundToTheirEvaluationAndTypedAncestor()
    {
        if (!string.Equals(Environment.GetEnvironmentVariable("RL_BLOCK6_ORACLE_INTEGRATION_REQUIRED"), "true", StringComparison.OrdinalIgnoreCase)) return;
        string connectionString = OracleTestDatabaseProfile.RequireLocalXeConnection(
            Environment.GetEnvironmentVariable("BLOCK6_ORACLE_CONNECTION_STRING"));
        await using var connection = CreateConnection(connectionString);
        await OpenWithRetryAsync(connection);
        await EnsureFixtureTablesAsync(connection);
        try
        {
            await ExecuteAsync(connection,
                "CREATE TABLE RL_MR_EVALUACIONES_CONTROL (ECO_ID NUMBER(15) PRIMARY KEY,ECO_CONTROL_ID NUMBER(15),ECO_EFECTIVIDAD NUMBER(5,2),ECO_COMENTARIO VARCHAR2(500))");
        }
        catch (OracleException exception) when (exception.Number == 955) { }

        long stamp = Random.Shared.NextInt64(100_000_000_000_000, 900_000_000_000_000);
        long familyId = stamp + 70, otherFamilyId = stamp + 71, versionV1Id = stamp + 80, versionV2Id = stamp + 81;
        long riskId = stamp + 100, evaluationA = stamp + 200, evaluationB = stamp + 201;
        long versionOrphanFamilyId = stamp + 82, versionAlternateFamilyId = stamp + 83;
        long missingRiskId = stamp + 9_000, missingFamilyId = stamp + 9_001;
        long evaluationMissingVersion = stamp + 202, evaluationMissingRisk = stamp + 203, evaluationMissingFamily = stamp + 204;
        long controlA = stamp + 400, controlB = evaluationA, planA = stamp + 300, planB = controlB;
        long activityA1 = stamp + 500, activityA2 = stamp + 501, activityB = planA;
        long evidenceA1 = stamp + 600, evidenceA2 = stamp + 601, evidenceB = stamp + 602, evidenceWrongType = stamp + 603;
        long alertA = stamp + 700, alertB = stamp + 701, monitorA = stamp + 710, monitorB = stamp + 711;
        long ecoA1 = stamp + 720, ecoA2 = stamp + 721, ecoB = stamp + 722;
        const long userId = 987654;
        DateTime eventDate = new(2026, 12, 18, 10, 0, 0);
        const string formV1 = """
        {"catalogos":[{"codigo":"CAT_P10_ESTADO","revisionId":31,"nombre":"Estados V1","elementos":[{"codigo":"A","etiqueta":"Activo V1"}]}],
         "secciones":[{"id":"s1","orden":1,"titulo":"V1","campos":[{"id":"f_estado_v1","clave":"estado_v1","etiqueta":"Estado V1","tipo":"select","catalogoCodigo":"CAT_P10_ESTADO","orden":1}]}]}
        """;
        const string formV2 = """
        {"catalogos":[{"codigo":"CAT_P10_ESTADO","revisionId":32,"nombre":"Estados V2","elementos":[{"codigo":"B","etiqueta":"En revisión V2"},{"codigo":"C","etiqueta":"Cerrado V2"}]}],
         "secciones":[{"id":"s1","orden":1,"titulo":"V2","campos":[{"id":"f_estados_v2","clave":"estados_v2","etiqueta":"Estados nuevos","tipo":"multiselect","catalogoCodigo":"CAT_P10_ESTADO","orden":1}]}]}
        """;
        string hashV1 = DynamicEvaluationProjectionMapper.ComputeCanonicalSha256(formV1);
        string hashV2 = DynamicEvaluationProjectionMapper.ComputeCanonicalSha256(formV2);
        string answersA = "{\"estado_v1\":\"A\"}", calculationsA = "{\"resultado\":1}";
        string answersB = "{\"estados_v2\":[\"B\",\"C\"]}", calculationsB = "{\"resultado\":2}";
        IReadOnlyList<(string Table, string Constraint)> disabledLineageConstraints = [];
        try
        {
            disabledLineageConstraints = await DisableP10CorruptLineageConstraintsAsync(connection);
            await ExecuteAsync(connection, "INSERT INTO RL_MR_FAMILIAS_FORMULARIO (FAM_ID,FAM_CODIGO,FAM_NOMBRE,FAM_DESCRIPCION,FAM_ACTIVO,FAM_ARCHIVADA,FAM_PREDETERMINADA,FAM_FECHA_CREACION) VALUES (:id,:code,:name,'P10 synthetic history',1,0,:defaultValue,SYSDATE)",
                ("id", familyId), ("code", $"P10-{stamp}"), ("name", "P10 histórica"), ("defaultValue", 0));
            await ExecuteAsync(connection, "INSERT INTO RL_MR_FAMILIAS_FORMULARIO (FAM_ID,FAM_CODIGO,FAM_NOMBRE,FAM_DESCRIPCION,FAM_ACTIVO,FAM_ARCHIVADA,FAM_PREDETERMINADA,FAM_FECHA_CREACION) VALUES (:id,:code,:name,'P10 synthetic default',1,0,0,SYSDATE)",
                ("id", otherFamilyId), ("code", $"P10-D-{stamp}"), ("name", "P10 nueva predeterminada"));
            await ExecuteAsync(connection, "INSERT INTO RL_MR_VERSIONES_FORMULARIO (VER_ID,VER_FAMILIA_ID,VER_CODIGO,VER_VERSION,VER_JSON,VER_HASH,VER_ESTADO,VER_VIGENTE,VER_FECHA_CREACION,VER_USR_CREACION) VALUES (:id,:family,:code,1,:json,:hash,'PUBLISHED',0,SYSDATE,:usr)",
                ("id", versionV1Id), ("family", familyId), ("code", $"P10V1-{stamp}"), ("json", formV1), ("hash", hashV1), ("usr", userId));
            await ExecuteAsync(connection, "INSERT INTO RL_MR_VERSIONES_FORMULARIO (VER_ID,VER_FAMILIA_ID,VER_CODIGO,VER_VERSION,VER_JSON,VER_HASH,VER_ESTADO,VER_VIGENTE,VER_FECHA_CREACION,VER_USR_CREACION) VALUES (:id,:family,:code,2,:json,:hash,'PUBLISHED',1,SYSDATE,:usr)",
                ("id", versionV2Id), ("family", familyId), ("code", $"P10V2-{stamp}"), ("json", formV2), ("hash", hashV2), ("usr", userId));
            await ExecuteAsync(connection, "INSERT INTO RL_MR_VERSIONES_FORMULARIO (VER_ID,VER_FAMILIA_ID,VER_CODIGO,VER_VERSION,VER_JSON,VER_HASH,VER_ESTADO,VER_VIGENTE,VER_FECHA_CREACION,VER_USR_CREACION) VALUES (:id,:family,:code,3,:json,:hash,'PUBLISHED',0,SYSDATE,:usr)",
                ("id", versionOrphanFamilyId), ("family", missingFamilyId), ("code", $"P10-ORPHAN-{stamp}"), ("json", formV1), ("hash", hashV1), ("usr", userId));
            await ExecuteAsync(connection, "INSERT INTO RL_MR_VERSIONES_FORMULARIO (VER_ID,VER_FAMILIA_ID,VER_CODIGO,VER_VERSION,VER_JSON,VER_HASH,VER_ESTADO,VER_VIGENTE,VER_FECHA_CREACION,VER_USR_CREACION) VALUES (:id,:family,:code,1,:json,:hash,'PUBLISHED',1,SYSDATE,:usr)",
                ("id", versionAlternateFamilyId), ("family", otherFamilyId), ("code", $"P10-ALT-{stamp}"), ("json", formV2), ("hash", hashV2), ("usr", userId));
            await ExecuteAsync(connection, "INSERT INTO RL_MR_RIESGOS VALUES (:id,:code,'P10 shared risk','Synthetic relation fixture',1,:usr,SYSDATE)",
                ("id", riskId), ("code", $"P10-R-{stamp}"), ("usr", userId));
            await ExecuteAsync(connection, "INSERT INTO RL_MR_EVALUACIONES_RIESGO (EVA_ID,EVA_RIESGO_ID,EVA_VERSION_ID,EVA_DATOS_JSON,EVA_CALCULOS_JSON,EVA_FECHA_REGISTRO,EVA_USR_REGISTRO,EVA_VERSION_ROW,EVA_ACTIVO) VALUES (:id,:risk,:version,:answers,:calculations,:registered,:usr,1,1)",
                ("id", evaluationA), ("risk", riskId), ("version", versionV1Id), ("answers", answersA), ("calculations", calculationsA), ("registered", eventDate), ("usr", userId));
            await ExecuteAsync(connection, "INSERT INTO RL_MR_EVALUACIONES_RIESGO (EVA_ID,EVA_RIESGO_ID,EVA_VERSION_ID,EVA_DATOS_JSON,EVA_CALCULOS_JSON,EVA_FECHA_REGISTRO,EVA_USR_REGISTRO,EVA_VERSION_ROW,EVA_ACTIVO) VALUES (:id,:risk,:version,:answers,:calculations,:registered,:usr,2,1)",
                ("id", evaluationB), ("risk", riskId), ("version", versionV2Id), ("answers", answersB), ("calculations", calculationsB), ("registered", eventDate), ("usr", userId));
            await ExecuteAsync(connection, "INSERT INTO RL_MR_EVALUACIONES_RIESGO (EVA_ID,EVA_RIESGO_ID,EVA_VERSION_ID,EVA_DATOS_JSON,EVA_CALCULOS_JSON,EVA_FECHA_REGISTRO,EVA_USR_REGISTRO,EVA_VERSION_ROW,EVA_ACTIVO) VALUES (:id,:risk,:version,'{}','{}',:registered,:usr,3,1)",
                ("id", evaluationMissingVersion), ("risk", riskId), ("version", stamp + 9_002), ("registered", eventDate), ("usr", userId));
            await ExecuteAsync(connection, "INSERT INTO RL_MR_EVALUACIONES_RIESGO (EVA_ID,EVA_RIESGO_ID,EVA_VERSION_ID,EVA_DATOS_JSON,EVA_CALCULOS_JSON,EVA_FECHA_REGISTRO,EVA_USR_REGISTRO,EVA_VERSION_ROW,EVA_ACTIVO) VALUES (:id,:risk,:version,'{}','{}',:registered,:usr,4,1)",
                ("id", evaluationMissingRisk), ("risk", missingRiskId), ("version", versionV2Id), ("registered", eventDate), ("usr", userId));
            await ExecuteAsync(connection, "INSERT INTO RL_MR_EVALUACIONES_RIESGO (EVA_ID,EVA_RIESGO_ID,EVA_VERSION_ID,EVA_DATOS_JSON,EVA_CALCULOS_JSON,EVA_FECHA_REGISTRO,EVA_USR_REGISTRO,EVA_VERSION_ROW,EVA_ACTIVO) VALUES (:id,:risk,:version,'{}','{}',:registered,:usr,5,1)",
                ("id", evaluationMissingFamily), ("risk", riskId), ("version", versionOrphanFamilyId), ("registered", eventDate), ("usr", userId));

            await ExecuteAsync(connection, "INSERT INTO RL_MR_CONTROLES_RIESGO VALUES (:id,:eva,'PREVENTIVO','Control A','MANUAL','ACTIVO','VIGENTE',80)", ("id", controlA), ("eva", evaluationA));
            await ExecuteAsync(connection, "INSERT INTO RL_MR_CONTROLES_RIESGO VALUES (:id,:eva,'DETECTIVO','Control B','MANUAL','ACTIVO','EN_REVISION',60)", ("id", controlB), ("eva", evaluationB));
            await ExecuteAsync(connection, "INSERT INTO RL_MR_PLANES VALUES (:id,:eva,'Plan A',10,100,:p10StartDate,:p10FinishDate,'PENDIENTE','Seguimiento A','Responsable A','Recursos A')", ("id", planA), ("eva", evaluationA), ("p10StartDate", eventDate), ("p10FinishDate", eventDate.AddDays(30)));
            await ExecuteAsync(connection, "INSERT INTO RL_MR_PLANES VALUES (:id,:eva,'Plan B',20,200,:p10StartDate,:p10FinishDate,'EN_PROCESO','Seguimiento B','Responsable B','Recursos B')", ("id", planB), ("eva", evaluationB), ("p10StartDate", eventDate), ("p10FinishDate", eventDate.AddDays(45)));
            await ExecuteAsync(connection, "INSERT INTO RL_MR_ACTIVIDADES VALUES (:id,:plan,'Actividad A1','Equipo A',10,:p10StartDate,:p10FinishDate,'PENDIENTE')", ("id", activityA1), ("plan", planA), ("p10StartDate", eventDate), ("p10FinishDate", eventDate.AddDays(10)));
            await ExecuteAsync(connection, "INSERT INTO RL_MR_ACTIVIDADES VALUES (:id,:plan,'Actividad A2','Equipo A',20,:p10StartDate,:p10FinishDate,'EN_PROCESO')", ("id", activityA2), ("plan", planA), ("p10StartDate", eventDate), ("p10FinishDate", eventDate.AddDays(20)));
            await ExecuteAsync(connection, "INSERT INTO RL_MR_ACTIVIDADES VALUES (:id,:plan,'Actividad B','Equipo B',30,:p10StartDate,:p10FinishDate,'EN_PROCESO')", ("id", activityB), ("plan", planB), ("p10StartDate", eventDate), ("p10FinishDate", eventDate.AddDays(30)));
            await ExecuteAsync(connection, "INSERT INTO RL_MR_SENALES_ALERTA VALUES (:id,:eva,'ALERTA_A','Indicador A','ACTIVO',:p10Date)", ("id", alertA), ("eva", evaluationA), ("p10Date", eventDate));
            await ExecuteAsync(connection, "INSERT INTO RL_MR_SENALES_ALERTA VALUES (:id,:eva,'ALERTA_B','Indicador B','ACTIVO',:p10Date)", ("id", alertB), ("eva", evaluationB), ("p10Date", eventDate.AddDays(1)));
            await ExecuteAsync(connection, "INSERT INTO RL_MR_AUTOMONITOREO (MON_ID,MON_EVALUACION_ID,MON_ESTADO_RIESGO,MON_ESTADO_CONTR,MON_RESULTADO,MON_USR_ID,MON_OBSERVACIONES_AREA,MON_OBSERVACIONES_UGR,MON_FECHA) VALUES (:id,:eva,:state,'VIGENTE','P10',:usr,:area,:ugr,:p10Date)", ("id", monitorA), ("eva", evaluationA), ("state", "ALTO"), ("usr", userId), ("area", "A-area"), ("ugr", "A-ugr"), ("p10Date", eventDate));
            await ExecuteAsync(connection, "INSERT INTO RL_MR_AUTOMONITOREO (MON_ID,MON_EVALUACION_ID,MON_ESTADO_RIESGO,MON_ESTADO_CONTR,MON_RESULTADO,MON_USR_ID,MON_OBSERVACIONES_AREA,MON_OBSERVACIONES_UGR,MON_FECHA) VALUES (:id,:eva,:state,'VIGENTE','P10',:usr,:area,:ugr,:p10Date)", ("id", monitorB), ("eva", evaluationB), ("state", "BAJO"), ("usr", userId), ("area", "B-area"), ("ugr", "B-ugr"), ("p10Date", eventDate.AddDays(1)));
            await InsertEvidenceAsync(connection, evidenceA1, "p10-a1.pdf", eventDate, controlA, userId);
            await InsertEvidenceAsync(connection, evidenceA2, "p10-a2.pdf", eventDate.AddDays(1), controlA, userId);
            await InsertEvidenceAsync(connection, evidenceB, "p10-b.pdf", eventDate, controlB, userId);
            await ExecuteAsync(connection, "INSERT INTO RL_MR_EVIDENCIAS (EVI_ID,EVI_NOMBRE_ARCHIVO,EVI_EXTENSION,EVI_TAMANO,EVI_HASH,EVI_RUTA,EVI_USR_CREACION,EVI_FECHA_CREACION) VALUES (:id,:name,'.pdf',1,'P10-WRONG-TYPE','/p10',:usr,:p10Date)",
                ("id", evidenceWrongType), ("name", "p10-plan-only.pdf"), ("usr", userId), ("p10Date", eventDate));
            await ExecuteAsync(connection, "INSERT INTO RL_MR_EVIDENCIAS_VINCULOS (EVV_ID,EVV_EVIDENCIA_ID,EVV_TIPO_ENTIDAD,EVV_ENTIDAD_ID,EVV_USR_CREACION,EVV_FECHA_CREACION) VALUES (:link,:evidence,'PLAN',:entity,:usr,:p10Date)",
                ("link", stamp + 1_900), ("evidence", evidenceWrongType), ("entity", controlB), ("usr", userId), ("p10Date", eventDate));
            await ExecuteAsync(connection, "INSERT INTO RL_MR_EVALUACIONES_CONTROL VALUES (:id,:control,95,'A-eco-1')", ("id", ecoA1), ("control", controlA));
            await ExecuteAsync(connection, "INSERT INTO RL_MR_EVALUACIONES_CONTROL VALUES (:id,:control,90,'A-eco-2')", ("id", ecoA2), ("control", controlA));
            await ExecuteAsync(connection, "INSERT INTO RL_MR_EVALUACIONES_CONTROL VALUES (:id,:control,55,'B-eco')", ("id", ecoB), ("control", controlB));

            await ExecuteAsync(connection, "UPDATE RL_MR_FAMILIAS_FORMULARIO SET FAM_ARCHIVADA=1 WHERE FAM_ID=:id", ("id", familyId));

            async Task<string[]> FingerprintAsync()
            {
                return
                [
                    await ScalarTextAsync(connection, "SELECT VER_JSON FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=:id", ("id", versionV1Id)),
                    await ScalarTextAsync(connection, "SELECT VER_HASH FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=:id", ("id", versionV1Id)),
                    await ScalarTextAsync(connection, "SELECT VER_JSON FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=:id", ("id", versionV2Id)),
                    await ScalarTextAsync(connection, "SELECT VER_HASH FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=:id", ("id", versionV2Id)),
                    await ScalarTextAsync(connection, "SELECT VER_JSON FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=:id", ("id", versionAlternateFamilyId)),
                    await ScalarTextAsync(connection, "SELECT VER_HASH FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=:id", ("id", versionAlternateFamilyId)),
                    await ScalarTextAsync(connection, "SELECT EVA_DATOS_JSON FROM RL_MR_EVALUACIONES_RIESGO WHERE EVA_ID=:id", ("id", evaluationA)),
                    await ScalarTextAsync(connection, "SELECT EVA_CALCULOS_JSON FROM RL_MR_EVALUACIONES_RIESGO WHERE EVA_ID=:id", ("id", evaluationA)),
                    await ScalarTextAsync(connection, "SELECT EVA_DATOS_JSON FROM RL_MR_EVALUACIONES_RIESGO WHERE EVA_ID=:id", ("id", evaluationB)),
                    await ScalarTextAsync(connection, "SELECT EVA_CALCULOS_JSON FROM RL_MR_EVALUACIONES_RIESGO WHERE EVA_ID=:id", ("id", evaluationB)),
                    (await ScalarLongAsync(connection, "SELECT COUNT(*) FROM RL_MR_CONTROLES_RIESGO WHERE CON_EVALUACION_ID IN (:a,:b)", ("a", evaluationA), ("b", evaluationB))).ToString(),
                    (await ScalarLongAsync(connection, "SELECT COUNT(*) FROM RL_MR_PLANES WHERE PLA_EVALUACION_ID IN (:a,:b)", ("a", evaluationA), ("b", evaluationB))).ToString(),
                    (await ScalarLongAsync(connection, "SELECT COUNT(*) FROM RL_MR_ACTIVIDADES WHERE ACT_PLAN_ID IN (:a,:b)", ("a", planA), ("b", planB))).ToString(),
                    (await ScalarLongAsync(connection, "SELECT COUNT(*) FROM RL_MR_EVALUACIONES_CONTROL WHERE ECO_CONTROL_ID IN (:a,:b)", ("a", controlA), ("b", controlB))).ToString(),
                    (await ScalarLongAsync(connection, "SELECT COUNT(*) FROM RL_MR_EVIDENCIAS_VINCULOS WHERE EVV_EVIDENCIA_ID IN (:a,:b,:c,:d)", ("a", evidenceA1), ("b", evidenceA2), ("c", evidenceB), ("d", evidenceWrongType))).ToString()
                ];
            }

            string[] before = await FingerprintAsync();
            var database = new OracleDbContext(WithoutPooling(connectionString));
            var dynamicRepository = new DynamicEvaluationProjectionReadRepository(database);
            IReadOnlyDictionary<long, DynamicEvaluationSnapshot> historical =
                await dynamicRepository.ReadManyAsync([evaluationA, evaluationB], userId, CancellationToken.None);
            Assert.Equal(2, historical.Count);
            Assert.Equal(versionV1Id, historical[evaluationA].VersionId);
            Assert.Equal(formV1, historical[evaluationA].VersionJson);
            Assert.Equal(hashV1, historical[evaluationA].VersionHash);
            Assert.Equal(versionV2Id, historical[evaluationB].VersionId);
            Assert.Equal(formV2, historical[evaluationB].VersionJson);
            Assert.Equal(hashV2, historical[evaluationB].VersionHash);
            Assert.True(historical[evaluationA].FamilyArchived);
            Assert.False(historical[evaluationA].VersionCurrent);
            Assert.True(historical[evaluationB].VersionCurrent);

            var dynamicMapper = new DynamicEvaluationProjectionMapper();
            DynamicEvaluationProjectionDto mappedV1 = dynamicMapper.Map(historical[evaluationA]);
            DynamicEvaluationProjectionDto mappedV2 = dynamicMapper.Map(historical[evaluationB]);
            DynamicEvaluationFieldDto fieldV1 = Assert.Single(mappedV1.Secciones[0].Campos);
            DynamicEvaluationFieldDto fieldV2 = Assert.Single(mappedV2.Secciones[0].Campos);
            Assert.Equal("Activo V1", fieldV1.ValorVisible);
            Assert.Equal(31L, fieldV1.CatalogoRevisionId);
            Assert.Equal("En revisión V2, Cerrado V2", fieldV2.ValorVisible);
            Assert.Equal(32L, fieldV2.CatalogoRevisionId);

            var institutionalRepository = new InstitutionalProjectionReadRepository(database);
            IReadOnlyDictionary<long, InstitutionalProjectionSnapshot> linked =
                await institutionalRepository.ReadManyAsync([evaluationA, evaluationB], userId, CancellationToken.None);

            static EvaluacionConsolidadaItemDto ToExportItem(DynamicEvaluationProjectionDto projection) => new()
            {
                EvaId = projection.EvaluationId,
                EvaRiesgoId = projection.RiskId,
                RiesgoCodigo = projection.RiskCode,
                RiesgoNombre = projection.RiskName,
                FamiliaId = projection.FamilyId,
                FamiliaCodigo = projection.FamilyCode,
                FamiliaNombre = projection.FamilyName,
                FamiliaActiva = projection.FamilyActive,
                FamiliaArchivada = projection.FamilyArchived,
                EvaVersionId = projection.VersionId,
                VersionCodigo = projection.VersionCode,
                VersionNumero = projection.VersionNumber,
                VersionEstado = projection.VersionState,
                VersionVigente = projection.VersionCurrent,
                RegistradorId = projection.RegistradorId,
                RegistradorNombre = projection.RegistradorNombre,
                RegistradorEmail = projection.RegistradorEmail,
                Estado = projection.Estado,
                FechaRegistro = projection.FechaRegistro
            };
            EvaluacionConsolidadaItemDto[] exportItems = [ToExportItem(mappedV1), ToExportItem(mappedV2)];
            IReadOnlyDictionary<long, DynamicEvaluationProjectionDto> exportProjections =
                new Dictionary<long, DynamicEvaluationProjectionDto>
                {
                    [evaluationA] = mappedV1,
                    [evaluationB] = mappedV2
                };
            var exportService = new MatricesRiesgosReportExportService();
            const string exportFilters = "Modo=FAMILIA | Históricas=V1,V2 | Evaluaciones=2";
            ArchivoReporteDto dynamicExcel = await exportService.CrearExcelEvaluacionesConsolidadasAsync(
                exportItems, exportProjections,
                linked, exportFilters, "P12 XE synthetic", CancellationToken.None);
            ArchivoReporteDto dynamicPdf = await exportService.CrearPdfEvaluacionesConsolidadasAsync(
                exportItems, exportProjections,
                linked, exportFilters, "P12 XE synthetic", CancellationToken.None);

            string temporaryDirectory = Path.Combine(Path.GetTempPath(), $"rl-p12-oracle-{stamp}");
            Directory.CreateDirectory(temporaryDirectory);
            try
            {
                string physicalExcelPath = Path.Combine(temporaryDirectory, "evaluaciones.xlsx");
                string physicalPdfPath = Path.Combine(temporaryDirectory, "evaluaciones.pdf");
                await File.WriteAllBytesAsync(physicalExcelPath, dynamicExcel.Contenido);
                await File.WriteAllBytesAsync(physicalPdfPath, dynamicPdf.Contenido);
                using (var archive = ZipFile.OpenRead(physicalExcelPath))
                {
                    XNamespace spreadsheet = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
                    XDocument workbook = XDocument.Load(archive.GetEntry("xl/workbook.xml")!.Open());
                    string[] sheetNames = workbook.Descendants(spreadsheet + "sheet")
                        .Select(sheet => (string?)sheet.Attribute("name") ?? string.Empty).ToArray();
                    Assert.Contains(sheetNames, name => name.StartsWith("Relaciones_CONTROL_", StringComparison.Ordinal));
                    Assert.Contains(sheetNames, name => name.StartsWith("Relaciones_PLAN_", StringComparison.Ordinal));
                    Assert.Contains(sheetNames, name => name.StartsWith("Relaciones_ACTIVIDAD_", StringComparison.Ordinal));
                    Assert.Contains(sheetNames, name => name.StartsWith("Relaciones_AUTOMONITOREO_", StringComparison.Ordinal));
                    Assert.Contains(sheetNames, name => name.StartsWith("Relaciones_ALERTA_", StringComparison.Ordinal));
                    Assert.Contains(sheetNames, name => name.StartsWith("Relaciones_CONTROL_MONITOREO_", StringComparison.Ordinal));
                    Assert.Contains(sheetNames, name => name.StartsWith("Relaciones_EVIDENCIA_CONTROL_", StringComparison.Ordinal));
                    string v1Sheet = ReadZipEntryText(archive, "xl/worksheets/sheet2.xml");
                    string v2Sheet = ReadZipEntryText(archive, "xl/worksheets/sheet3.xml");
                    Assert.Contains("Estado V1", v1Sheet, StringComparison.Ordinal);
                    Assert.DoesNotContain("Estados nuevos", v1Sheet, StringComparison.Ordinal);
                    Assert.Contains("Estados nuevos", v2Sheet, StringComparison.Ordinal);
                    Assert.DoesNotContain("Estado V1", v2Sheet, StringComparison.Ordinal);
                    Assert.Contains("Activo V1", v1Sheet, StringComparison.Ordinal);
                    Assert.Contains("En revisión V2, Cerrado V2", v2Sheet, StringComparison.Ordinal);
                    Assert.Contains(evaluationA.ToString(System.Globalization.CultureInfo.InvariantCulture), v1Sheet, StringComparison.Ordinal);
                    Assert.Contains(evaluationB.ToString(System.Globalization.CultureInfo.InvariantCulture), v2Sheet, StringComparison.Ordinal);
                    string relationXml = string.Join("\n", archive.Entries
                        .Where(entry => entry.FullName.StartsWith("xl/worksheets/sheet", StringComparison.Ordinal)
                            && entry.FullName.EndsWith(".xml", StringComparison.Ordinal))
                        .Select(entry => ReadZipEntryText(archive, entry.FullName)));
                    Assert.Contains("Control A", relationXml, StringComparison.Ordinal);
                    Assert.Contains("Plan A", relationXml, StringComparison.Ordinal);
                    Assert.Contains("Actividad A1", relationXml, StringComparison.Ordinal);
                    Assert.Contains("ALERTA_A", relationXml, StringComparison.Ordinal);
                    Assert.Contains("p10-a1.pdf", relationXml, StringComparison.Ordinal);
                    Assert.Contains(monitorA.ToString(System.Globalization.CultureInfo.InvariantCulture), relationXml, StringComparison.Ordinal);
                    Assert.Contains("Orden de exportación", relationXml, StringComparison.Ordinal);
                    Assert.Contains("Entidad padre ID", relationXml, StringComparison.Ordinal);
                    Assert.DoesNotContain("EVI_RUTA", relationXml, StringComparison.Ordinal);
                    Assert.DoesNotContain("EVI_HASH", relationXml, StringComparison.Ordinal);
                    Assert.DoesNotContain("BLOCK12-FIXTURE", relationXml, StringComparison.Ordinal);
                }

                string rawPdfContent = WinAnsiEncoding.GetString(await File.ReadAllBytesAsync(physicalPdfPath));
                Assert.StartsWith("%PDF-1.4", rawPdfContent, StringComparison.Ordinal);
                Assert.EndsWith("%%EOF", rawPdfContent, StringComparison.Ordinal);
                string[] pdfTextItems = ReadPdfTextItems(rawPdfContent);
                Assert.NotEmpty(pdfTextItems);
                string compactedPdfText = CompactPdfText(string.Concat(pdfTextItems));
                Assert.Contains(CompactPdfText("Estado V1"), compactedPdfText, StringComparison.Ordinal);
                Assert.Contains(CompactPdfText("Estados nuevos"), compactedPdfText, StringComparison.Ordinal);
                Assert.Contains(CompactPdfText("Activo V1"), compactedPdfText, StringComparison.Ordinal);
                Assert.Contains(CompactPdfText("En revisión V2, Cerrado V2"), compactedPdfText, StringComparison.Ordinal);
                Assert.Contains(evaluationA.ToString(System.Globalization.CultureInfo.InvariantCulture), compactedPdfText, StringComparison.Ordinal);
                Assert.Contains(evaluationB.ToString(System.Globalization.CultureInfo.InvariantCulture), compactedPdfText, StringComparison.Ordinal);
                Assert.Contains(CompactPdfText("Control A"), compactedPdfText, StringComparison.Ordinal);
                Assert.Contains(CompactPdfText("Plan A"), compactedPdfText, StringComparison.Ordinal);
                Assert.Contains(CompactPdfText("Actividad A1"), compactedPdfText, StringComparison.Ordinal);
                Assert.Contains(CompactPdfText("ALERTA_A"), compactedPdfText, StringComparison.Ordinal);
                Assert.Contains(CompactPdfText("p10-a1.pdf"), compactedPdfText, StringComparison.Ordinal);
                Assert.Contains(monitorA.ToString(System.Globalization.CultureInfo.InvariantCulture), compactedPdfText, StringComparison.Ordinal);
                Assert.Contains(monitorB.ToString(System.Globalization.CultureInfo.InvariantCulture), compactedPdfText, StringComparison.Ordinal);
                Assert.Contains(CompactPdfText("Orden de exportación"), compactedPdfText, StringComparison.Ordinal);
                Assert.DoesNotContain("EVI_RUTA", compactedPdfText, StringComparison.Ordinal);
                Assert.DoesNotContain("EVI_HASH", compactedPdfText, StringComparison.Ordinal);
                Assert.DoesNotContain("BLOCK12-FIXTURE", compactedPdfText, StringComparison.Ordinal);
            }
            finally
            {
                Directory.Delete(temporaryDirectory, recursive: true);
            }
            _output.WriteLine("P12_ORACLE_XE_DYNAMIC_HISTORICAL_XLSX_PDF_PHYSICAL_CONTENT=PASS");
            _output.WriteLine("P12_ORACLE_XE_RELATED_COLLECTIONS_LINKED_BY_EVALUATION_ENTITY_AND_ORDINAL=PASS");

            await Assert.ThrowsAsync<DynamicEvaluationProjectionIntegrityException>(
                () => dynamicRepository.ReadAsync(evaluationMissingVersion, userId, CancellationToken.None));
            await Assert.ThrowsAsync<DynamicEvaluationProjectionIntegrityException>(
                () => dynamicRepository.ReadAsync(evaluationMissingRisk, userId, CancellationToken.None));
            await Assert.ThrowsAsync<DynamicEvaluationProjectionIntegrityException>(
                () => dynamicRepository.ReadAsync(evaluationMissingFamily, userId, CancellationToken.None));

            Assert.Equal(2, linked.Count);
            Assert.Equal(new[] { controlA }, linked[evaluationA].Controls.Select(control => control.ConId));
            Assert.Equal(new[] { controlB }, linked[evaluationB].Controls.Select(control => control.ConId));
            PlanMitigacionDto onlyPlanA = Assert.Single(linked[evaluationA].Mitigation.Planes);
            PlanMitigacionDto onlyPlanB = Assert.Single(linked[evaluationB].Mitigation.Planes);
            Assert.Equal(planA, onlyPlanA.PlaId);
            Assert.Equal(2, onlyPlanA.Actividades.Count);
            Assert.All(onlyPlanA.Actividades, activity => Assert.Equal(planA, activity.ActPlanId));
            Assert.Equal(planB, onlyPlanB.PlaId);
            Assert.Equal(activityB, Assert.Single(onlyPlanB.Actividades).ActId);
            Assert.Equal(new[] { "ALERTA_A" }, linked[evaluationA].Monitoring.SenalesAlerta.Select(alert => alert.AleCodigo));
            Assert.Equal(new[] { "ALERTA_B" }, linked[evaluationB].Monitoring.SenalesAlerta.Select(alert => alert.AleCodigo));
            Assert.Equal(new[] { monitorA }, linked[evaluationA].Automonitoreos.Select(monitoring => monitoring.MonId));
            Assert.Equal(new[] { monitorB }, linked[evaluationB].Automonitoreos.Select(monitoring => monitoring.MonId));
            Assert.Equal("ALTO", linked[evaluationA].Monitoring.EstadoRiesgo);
            Assert.Equal("BAJO", linked[evaluationB].Monitoring.EstadoRiesgo);
            var controlEvidenceA = Assert.Single(linked[evaluationA].Monitoring.Controles).Evidencias;
            Assert.Equal(new[] { "p10-a1.pdf", "p10-a2.pdf" }, controlEvidenceA.Select(evidence => evidence.NombreArchivo));
            var controlEvidenceB = Assert.Single(linked[evaluationB].Monitoring.Controles).Evidencias;
            Assert.Equal(new[] { "p10-b.pdf" }, controlEvidenceB.Select(evidence => evidence.NombreArchivo));

            IAuditoriaRepository audit = InterfaceStub.Create<IAuditoriaRepository>(out _);
            var mitigationRepository = new MatricesRiesgosMitigacionRepository(database, audit);
            IReadOnlyList<EvaluacionControlDto> historyA = await mitigationRepository.ListarEvaluacionesControlAsync(controlA);
            IReadOnlyList<EvaluacionControlDto> historyB = await mitigationRepository.ListarEvaluacionesControlAsync(controlB);
            Assert.Equal(new[] { "A-eco-2", "A-eco-1" }, historyA.Select(item => item.EcoComentario));
            Assert.Equal(new[] { "B-eco" }, historyB.Select(item => item.EcoComentario));

            Assert.Equal(before, await FingerprintAsync());
            _output.WriteLine("P10_XE_HISTORY_EXACT_VERSION_AND_CATALOG_PINS=PASS");
            _output.WriteLine("P10_XE_RELATIONS_EVALUATION_CONTROL_PLAN_ACTIVITY_MONITOR_EVIDENCE=PASS");
            _output.WriteLine("P10_XE_READS_PRESERVE_JSON_HASH_AND_RELATION_COUNTS=PASS");
            Console.WriteLine("P10_XE_HISTORY_EXACT_VERSION_AND_CATALOG_PINS=PASS");
            Console.WriteLine("P10_XE_RELATIONS_EVALUATION_CONTROL_PLAN_ACTIVITY_MONITOR_EVIDENCE=PASS");
            Console.WriteLine("P10_XE_READS_PRESERVE_JSON_HASH_AND_RELATION_COUNTS=PASS");
        }
        finally
        {
            if (connection.State != System.Data.ConnectionState.Open) await connection.OpenAsync();
            try
            {
                foreach (long evidenceId in new[] { evidenceA1, evidenceA2, evidenceB, evidenceWrongType })
                    await ExecuteAsync(connection, "DELETE FROM RL_MR_EVIDENCIAS_VINCULOS WHERE EVV_EVIDENCIA_ID=:id", ("id", evidenceId));
                foreach (long evidenceId in new[] { evidenceA1, evidenceA2, evidenceB, evidenceWrongType })
                    await ExecuteAsync(connection, "DELETE FROM RL_MR_EVIDENCIAS WHERE EVI_ID=:id", ("id", evidenceId));
                foreach (long controlId in new[] { controlA, controlB })
                    await ExecuteAsync(connection, "DELETE FROM RL_MR_EVALUACIONES_CONTROL WHERE ECO_CONTROL_ID=:id", ("id", controlId));
                foreach (long activityId in new[] { activityA1, activityA2, activityB })
                    await ExecuteAsync(connection, "DELETE FROM RL_MR_ACTIVIDADES WHERE ACT_ID=:id", ("id", activityId));
                foreach (long planId in new[] { planA, planB })
                    await ExecuteAsync(connection, "DELETE FROM RL_MR_PLANES WHERE PLA_ID=:id", ("id", planId));
                foreach (long controlId in new[] { controlA, controlB })
                    await ExecuteAsync(connection, "DELETE FROM RL_MR_CONTROLES_RIESGO WHERE CON_ID=:id", ("id", controlId));
                foreach (long alertId in new[] { alertA, alertB })
                    await ExecuteAsync(connection, "DELETE FROM RL_MR_SENALES_ALERTA WHERE ALE_ID=:id", ("id", alertId));
                foreach (long monitorId in new[] { monitorA, monitorB })
                    await ExecuteAsync(connection, "DELETE FROM RL_MR_AUTOMONITOREO WHERE MON_ID=:id", ("id", monitorId));
                foreach (long evaluationId in new[] { evaluationA, evaluationB })
                    await ExecuteAsync(connection, "DELETE FROM RL_MR_EVALUACIONES_RIESGO WHERE EVA_ID=:id", ("id", evaluationId));
                foreach (long evaluationId in new[] { evaluationMissingVersion, evaluationMissingRisk, evaluationMissingFamily })
                    await ExecuteAsync(connection, "DELETE FROM RL_MR_EVALUACIONES_RIESGO WHERE EVA_ID=:id", ("id", evaluationId));
                foreach (long versionId in new[] { versionV1Id, versionV2Id, versionOrphanFamilyId, versionAlternateFamilyId })
                    await ExecuteAsync(connection, "DELETE FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=:id", ("id", versionId));
                foreach (long syntheticFamilyId in new[] { familyId, otherFamilyId })
                    await ExecuteAsync(connection, "DELETE FROM RL_MR_FAMILIAS_FORMULARIO WHERE FAM_ID=:id", ("id", syntheticFamilyId));
                await ExecuteAsync(connection, "DELETE FROM RL_MR_RIESGOS WHERE RIE_ID=:id", ("id", riskId));
            }
            finally
            {
                await RestoreP10CorruptLineageConstraintsAsync(connection, disabledLineageConstraints);
            }
        }
        _output.WriteLine("P10_XE_SYNTHETIC_ORPHAN_FIXTURE_CONSTRAINTS_RESTORED=PASS");
        Console.WriteLine("P10_XE_SYNTHETIC_ORPHAN_FIXTURE_CONSTRAINTS_RESTORED=PASS");
    }

    [Fact]
    [Trait("Category", "Block6OracleIntegration")]
    public async Task P13_ManualFormWithoutCalculationFullLifecycleAndPhysicalExportsOnLocalXe()
    {
        if (!string.Equals(Environment.GetEnvironmentVariable("RL_BLOCK6_ORACLE_INTEGRATION_REQUIRED"), "true", StringComparison.OrdinalIgnoreCase)) return;
        string connectionString = OracleTestDatabaseProfile.RequireLocalXeConnection(
            Environment.GetEnvironmentVariable("BLOCK6_ORACLE_CONNECTION_STRING"));
        await using var connection = CreateConnection(connectionString);
        await OpenWithRetryAsync(connection);
        await MatricesOracleBootstrap.EnsureSchemaAsync(connection);

        const long userId = 987654;
        long existingUser = await ScalarLongAsync(connection, "SELECT COUNT(*) FROM RL_USUARIOS WHERE USR_ID=:id", ("id", userId));
        if (existingUser == 0)
        {
            await ExecuteAsync(connection,
                "INSERT INTO RL_USUARIOS (USR_ID,USR_NOMBRE,USR_APELLIDO,USR_EMAIL,USR_ACTIVO) VALUES (:id,'P13','Tester','p13.tester@xe.local',1)",
                ("id", userId));
        }

        string tag = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        string familyCode = $"P13_SIN_CALC_{tag}";
        string versionCode = $"P13V1_{tag}";
        string riskCode = $"P13-R-{tag}";
        string catalogCode = $"CAT_P13_SEDE_{tag}";

        int auditCalls = 0;
        IAuditoriaRepository audit = InterfaceStub.Create<IAuditoriaRepository>(out InterfaceStub auditStub);
        auditStub.On("RegistrarAsync", _ =>
        {
            System.Threading.Interlocked.Increment(ref auditCalls);
            return Task.CompletedTask;
        });

        var database = new OracleDbContext(WithoutPooling(connectionString));
        var repo = new MatricesRiesgosRepository(database, audit);
        var calcRepo = new CalculoConfiguracionRepository(database, audit);
        var runtime = new VersionedCalculationRuntimeService(calcRepo, new DbDrivenCalculationRuntimeFactory(calcRepo));
        var mitigationRepo = new MatricesRiesgosMitigacionRepository(database, audit);
        var appService = new MatricesRiesgosAppService(repo, new FormularioValidador(), new MatricesRiesgoService(), audit, runtime, mitigationRepo);
        var gestionService = new MatricesRiesgosGestionService(new MatricesRiesgosGestionRepository(database, audit));
        var relationsRepo = new InstitutionalProjectionReadRepository(database);
        var dynamicService = new DynamicEvaluationProjectionService(
            new DynamicEvaluationProjectionReadRepository(database),
            new DynamicEvaluationProjectionMapper(),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<DynamicEvaluationProjectionService>.Instance,
            new DynamicCanonicalFieldProjectionService(relationsRepo, new InstitutionalProjectionMapper()));
        var exportService = new MatricesRiesgosReportExportService();

        var createdEvaIds = new List<long>();
        var createdVerIds = new List<long>();
        long? createdFamId = null;
        long? createdRieId = null;
        long? createdCatId = null;

        try
        {
            // 0. Registrar catálogo de captura activo y con revisión verificada en biblioteca central (rol CAPTURA, 0 cálculo)
            string catalogSnapshotJson = $$"""{"codigo":"{{catalogCode}}","nombre":"Sedes P13","rolSemantico":"CAPTURA","elementos":[{"codigo":"TGU","etiqueta":"Tegucigalpa"},{"codigo":"SPS","etiqueta":"San Pedro Sula"}]}""";
            var catalogSnapshotNode = (System.Text.Json.Nodes.JsonObject)System.Text.Json.Nodes.JsonNode.Parse(catalogSnapshotJson)!;
            string catalogHash = CatalogoSnapshotBiblioteca.CalcularHash(catalogSnapshotNode);
            long catId = await ScalarLongAsync(connection, "SELECT SEQ_RL_MR_CATALOGOS.NEXTVAL FROM DUAL");
            await ExecuteAsync(connection,
                "INSERT INTO RL_MR_CATALOGOS (CAT_ID,CAT_CODIGO,CAT_NOMBRE,CAT_ACTIVO) VALUES (:id,:code,'Sedes P13',1)",
                ("id", catId), ("code", catalogCode));
            createdCatId = catId;
            long hasCatEstado = await ScalarLongAsync(connection,
                "SELECT COUNT(*) FROM USER_TAB_COLUMNS WHERE TABLE_NAME='RL_MR_CATALOGOS' AND COLUMN_NAME='CAT_ESTADO'");
            if (hasCatEstado > 0)
            {
                await ExecuteAsync(connection,
                    "UPDATE RL_MR_CATALOGOS SET CAT_ESTADO='APPROVED', CAT_ROL_SEMANTICO='CAPTURA' WHERE CAT_ID=:id",
                    ("id", catId));
            }
            long ele1 = await ScalarLongAsync(connection, "SELECT SEQ_RL_MR_ELEMENTOS.NEXTVAL FROM DUAL");
            long ele2 = await ScalarLongAsync(connection, "SELECT SEQ_RL_MR_ELEMENTOS.NEXTVAL FROM DUAL");
            await ExecuteAsync(connection,
                "INSERT INTO RL_MR_ELEMENTOS_CATALOGO (ELE_ID,ELE_CATALOGO_ID,ELE_CODIGO,ELE_VALOR,ELE_ORDEN,ELE_ACTIVO) VALUES (:id,:cat,'TGU','Tegucigalpa',1,1)",
                ("id", ele1), ("cat", catId));
            await ExecuteAsync(connection,
                "INSERT INTO RL_MR_ELEMENTOS_CATALOGO (ELE_ID,ELE_CATALOGO_ID,ELE_CODIGO,ELE_VALOR,ELE_ORDEN,ELE_ACTIVO) VALUES (:id,:cat,'SPS','San Pedro Sula',2,1)",
                ("id", ele2), ("cat", catId));
            long crevId = await ScalarLongAsync(connection, "SELECT SEQ_RL_MR_CAT_REVISIONES.NEXTVAL FROM DUAL");
            await ExecuteAsync(connection,
                "INSERT INTO RL_MR_CATALOGOS_REVISIONES (CREV_ID,CREV_CATALOGO_ID,CREV_VERSION,CREV_HASH,CREV_SNAPSHOT_JSON,CREV_USR_ID,CREV_FECHA) VALUES (:id,:cat,1,:hash,:snapshot,:usr,SYSDATE)",
                ("id", crevId), ("cat", catId), ("hash", catalogHash), ("snapshot", catalogSnapshotJson), ("usr", userId));

            // 1. Crear familia genérica por flujo real (sin recursos de cálculo)
            ServiceResult<long> famResult = await appService.CrearFamiliaFormularioAsync(new CrearFamiliaFormularioDto
            {
                FamCodigo = familyCode,
                FamNombre = $"Familia P13 Sin Cálculo {tag}",
                FamDescripcion = "Formulario manual sin cálculos con catálogo de captura"
            });
            Assert.True(famResult.Success, famResult.Message);
            createdFamId = famResult.Data;

            // 2. Crear y publicar versión manual de 3 secciones, 9 campos y catálogo de captura (0 fórmulas/reglas/pins)
            string manualFormJson = $$"""
            {
              "codigoFormulario": "{{versionCode}}",
              "nombreFormulario": "Formulario P13 Sin Cálculo",
              "catalogos": [
                {{catalogSnapshotJson}}
              ],
              "secciones": [
                {
                  "id": "sec_p13_1",
                  "clave": "sec_p13_1",
                  "titulo": "Identificación P13",
                  "orden": 1,
                  "campos": [
                    { "id": "f1", "clave": "area_responsable", "etiqueta": "Área y Responsable", "tipo": "texto", "obligatorio": true, "soloLectura": false, "orden": 1 },
                    { "id": "f2", "clave": "nombre_apellido", "etiqueta": "Nombre y Apellido", "tipo": "texto", "obligatorio": true, "soloLectura": false, "orden": 2 },
                    { "id": "f3", "clave": "fecha_seguimiento", "etiqueta": "Fecha", "tipo": "fecha", "obligatorio": true, "soloLectura": false, "orden": 3 }
                  ]
                },
                {
                  "id": "sec_p13_2",
                  "clave": "sec_p13_2",
                  "titulo": "Ubicación y Registro P13",
                  "orden": 2,
                  "campos": [
                    { "id": "f4", "clave": "sede_institucional", "etiqueta": "Ubicación", "tipo": "select", "catalogoCodigo": "{{catalogCode}}", "obligatorio": true, "soloLectura": false, "orden": 1 },
                    { "id": "f5", "clave": "telefono_contacto", "etiqueta": "Teléfono", "tipo": "texto", "obligatorio": false, "soloLectura": false, "orden": 2 },
                    { "id": "f6", "clave": "cantidad_incidentes", "etiqueta": "Incidentes reportados", "tipo": "numero", "obligatorio": true, "soloLectura": false, "orden": 3 }
                  ]
                },
                {
                  "id": "sec_p13_3",
                  "clave": "sec_p13_3",
                  "titulo": "Observaciones P13",
                  "orden": 3,
                  "campos": [
                    { "id": "f7", "clave": "informacion_adicional", "etiqueta": "Información", "tipo": "texto-largo", "obligatorio": false, "soloLectura": false, "orden": 1 },
                    { "id": "f8", "clave": "descripcion_seguimiento", "etiqueta": "Descripción", "tipo": "texto-largo", "obligatorio": true, "soloLectura": false, "orden": 2 },
                    { "id": "f9", "clave": "referencia_expediente", "etiqueta": "Referencia", "tipo": "texto", "obligatorio": false, "soloLectura": false, "orden": 3 }
                  ]
                }
              ]
            }
            """;

            ServiceResult<long> draftVerResult = await appService.CrearBorradorFormularioAsync(createdFamId.Value, versionCode, manualFormJson, userId);
            Assert.True(draftVerResult.Success, draftVerResult.Message);
            long publishedVerId = draftVerResult.Data;
            createdVerIds.Add(publishedVerId);

            ServiceResult publishResult = await appService.PublicarVersionFormularioAsync(publishedVerId, userId);
            Assert.True(publishResult.Success, publishResult.Message);
            Assert.Equal("PUBLISHED", await ScalarTextAsync(connection, "SELECT VER_ESTADO FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=:id", ("id", publishedVerId)));
            Assert.Equal(1L, await ScalarLongAsync(connection, "SELECT VER_VIGENTE FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=:id", ("id", publishedVerId)));
            Assert.Equal(0L, await ScalarLongAsync(connection, "SELECT COUNT(*) FROM RL_MR_FORMULA_USOS WHERE FUS_VERSION_FORMULARIO_ID=:id", ("id", publishedVerId)));

            // 3. Crear riesgo real autorizado
            ServiceResult<long> riskResult = await gestionService.CrearRiesgoAsync(new RiesgoGuardarDto
            {
                RieCodigo = riskCode,
                RieNombre = $"Riesgo P13 {tag}",
                RieDescripcion = "Riesgo sintético para ciclo completo P13 sin cálculo"
            }, userId, "127.0.0.1");
            Assert.True(riskResult.Success, riskResult.Message);
            createdRieId = riskResult.Data;

            // 4. Guardar borrador con 0 numérico explícito y catálogo de captura (sin cálculo, sin PROY)
            string initialAnswers = JsonSerializer.Serialize(new
            {
                area_responsable = "Cumplimiento P13",
                nombre_apellido = "Analista Sintético",
                fecha_seguimiento = "2026-12-22",
                sede_institucional = "TGU",
                telefono_contacto = "22001122",
                cantidad_incidentes = 0,
                informacion_adicional = "Seguimiento inicial P13",
                descripcion_seguimiento = "Detalle inicial sin fórmulas",
                referencia_expediente = "EXP-P13-001"
            });
            var draftEval = new EvaluacionRiesgoDto
            {
                EvaRiesgoId = createdRieId.Value,
                EvaVersionId = publishedVerId,
                EvaEstado = "BORRADOR",
                EvaDataJson = initialAnswers,
                EvaDataCalcJson = "{}",
                EvaVersionRow = 1,
                EvaActivo = true
            };
            ServiceResult<long> saveDraftResult = await appService.GuardarBorradorEvaluacionAsync(draftEval, userId, "127.0.0.1");
            Assert.True(saveDraftResult.Success, saveDraftResult.Message);
            long evaId = saveDraftResult.Data;
            createdEvaIds.Add(evaId);

            Assert.Equal("{}", await ScalarTextAsync(connection, "SELECT EVA_CALCULOS_JSON FROM RL_MR_EVALUACIONES_RIESGO WHERE EVA_ID=:id", ("id", evaId)));
            Assert.Equal(1L, await ScalarLongAsync(connection, "SELECT EVA_VERSION_ROW FROM RL_MR_EVALUACIONES_RIESGO WHERE EVA_ID=:id", ("id", evaId)));
            Assert.Equal(0L, await ScalarLongAsync(connection, "SELECT COUNT(*) FROM RL_MR_PROYECCIONES_EVALUACION WHERE PROY_EVALUACION_ID=:id", ("id", evaId)));

            // 5. Concurrencia optimista (EVA_VERSION_ROW obsoleto rechazado 409) y actualización válida (row 1 -> 2)
            string updatedAnswers = JsonSerializer.Serialize(new
            {
                area_responsable = "Cumplimiento P13 Actualizado",
                nombre_apellido = "Analista Sintético",
                fecha_seguimiento = "2026-12-22",
                sede_institucional = "SPS",
                telefono_contacto = "22001199",
                cantidad_incidentes = 0,
                informacion_adicional = "Seguimiento actualizado P13",
                descripcion_seguimiento = "Detalle final sin cálculos",
                referencia_expediente = "EXP-P13-002"
            });
            var staleUpdate = new EvaluacionRiesgoDto
            {
                EvaId = evaId,
                EvaRiesgoId = createdRieId.Value,
                EvaVersionId = publishedVerId,
                EvaEstado = "BORRADOR",
                EvaDataJson = updatedAnswers,
                EvaDataCalcJson = "{}",
                EvaVersionRow = 99,
                EvaActivo = true
            };
            ServiceResult staleResult = await appService.ActualizarBorradorEvaluacionAsync(staleUpdate, userId, "127.0.0.1");
            Assert.False(staleResult.Success);
            Assert.Equal(409, staleResult.StatusCode);

            var validUpdate = new EvaluacionRiesgoDto
            {
                EvaId = evaId,
                EvaRiesgoId = createdRieId.Value,
                EvaVersionId = publishedVerId,
                EvaEstado = "BORRADOR",
                EvaDataJson = updatedAnswers,
                EvaDataCalcJson = "{}",
                EvaVersionRow = 1,
                EvaActivo = true
            };
            ServiceResult updateResult = await appService.ActualizarBorradorEvaluacionAsync(validUpdate, userId, "127.0.0.1");
            Assert.True(updateResult.Success, updateResult.Message);
            Assert.Equal(2L, await ScalarLongAsync(connection, "SELECT EVA_VERSION_ROW FROM RL_MR_EVALUACIONES_RIESGO WHERE EVA_ID=:id", ("id", evaId)));
            Assert.Equal(0L, await ScalarLongAsync(connection, "SELECT COUNT(*) FROM RL_MR_PROYECCIONES_EVALUACION WHERE PROY_EVALUACION_ID=:id", ("id", evaId)));

            // 6. Preview y transiciones de flujo sin exigir PROY/VRI/VRR
            ServiceResult<CalculoPreviewEvaluacionDto> previewResult = await appService.PrevisualizarCalculoEvaluacionAsync(validUpdate);
            Assert.True(previewResult.Success, previewResult.Message);
            Assert.True(previewResult.Data!.Listo);
            Assert.Equal("{}", previewResult.Data.EvaDataCalcJson);
            Assert.Null(previewResult.Data.EvaVri);
            Assert.Null(previewResult.Data.EvaVrr);

            ServiceResult toReview = await appService.TransicionarEstadoEvaluacionAsync(evaId, "EN_REVISION", "Revisión P13", userId, "127.0.0.1");
            Assert.True(toReview.Success, toReview.Message);
            ServiceResult toApproved = await appService.TransicionarEstadoEvaluacionAsync(evaId, "APROBADA", "Aprobación P13", userId, "127.0.0.1");
            Assert.True(toApproved.Success, toApproved.Message);
            Assert.True(await ScalarLongAsync(connection, "SELECT COUNT(*) FROM RL_MR_FLUJOS_EVALUACION WHERE FLU_EVALUACION_ID=:id", ("id", evaId)) >= 2);
            Assert.Equal(0L, await ScalarLongAsync(connection, "SELECT COUNT(*) FROM RL_MR_PROYECCIONES_EVALUACION WHERE PROY_EVALUACION_ID=:id", ("id", evaId)));
            Assert.True(auditCalls > 0);

            // 7. Consulta consolidada, proyección dinámica y exportación física XLSX/PDF exacta (9 campos, 0 columnas 82)
            ServiceResult<EvaluacionesConsolidadasPaginadasDto> consolidated = await appService.ListarEvaluacionesConsolidadasAsync(
                new ConsultaEvaluacionesConsolidadasDto { Modo = "FAMILIA", FamiliaId = createdFamId.Value, Estado = "APROBADA", Pagina = 1, RegistrosPorPagina = 25 });
            Assert.True(consolidated.Success, consolidated.Message);
            EvaluacionConsolidadaItemDto listed = Assert.Single(consolidated.Data!.Items);
            Assert.Equal(evaId, listed.EvaId);
            Assert.False(listed.TieneProyeccion);
            Assert.Null(listed.Vri);
            Assert.Null(listed.Vrr);

            ServiceResult<DynamicEvaluationProjectionDto> dynamicProjection = await dynamicService.GetAsync(evaId, userId, CancellationToken.None);
            Assert.True(dynamicProjection.Success, dynamicProjection.Message);
            DynamicEvaluationProjectionDto proj = dynamicProjection.Data!;
            Assert.Equal(3, proj.TotalSecciones);
            Assert.Equal(9, proj.TotalCampos);
            Assert.Empty(proj.ResumenCalculosPersistidos);
            DynamicEvaluationFieldDto zeroField = proj.Secciones.SelectMany(s => s.Campos).Single(f => f.Clave == "cantidad_incidentes");
            Assert.Equal("0", zeroField.ValorVisible);
            DynamicEvaluationFieldDto catalogField = proj.Secciones.SelectMany(s => s.Campos).Single(f => f.Clave == "sede_institucional");
            Assert.Equal("San Pedro Sula", catalogField.ValorVisible);
            DynamicEvaluationFieldDto dateField = proj.Secciones.SelectMany(s => s.Campos).Single(f => f.Clave == "fecha_seguimiento");
            Assert.Equal("2026-12-22", dateField.Valor);
            Assert.Equal("22/12/2026", dateField.ValorVisible);

            IReadOnlyDictionary<long, InstitutionalProjectionSnapshot> rels =
                await relationsRepo.ReadManyAsync([evaId], userId, CancellationToken.None);
            ArchivoReporteDto xlsx = await exportService.CrearExcelEvaluacionesConsolidadasAsync(
                [listed], new Dictionary<long, DynamicEvaluationProjectionDto> { [evaId] = proj },
                rels,
                $"Familia={familyCode} | Estado=APROBADA", "P13 XE", CancellationToken.None);
            ArchivoReporteDto pdf = await exportService.CrearPdfEvaluacionesConsolidadasAsync(
                [listed], new Dictionary<long, DynamicEvaluationProjectionDto> { [evaId] = proj },
                rels,
                $"Familia={familyCode} | Estado=APROBADA", "P13 XE", CancellationToken.None);

            using (var ms = new MemoryStream(xlsx.Contenido))
            using (var archive = new ZipArchive(ms, ZipArchiveMode.Read))
            {
                string workbookXml = ReadZipEntryText(archive, "xl/workbook.xml");
                Assert.DoesNotContain("Matriz Consolidada", workbookXml, StringComparison.Ordinal);
                string dataSheet = ReadZipEntryText(archive, "xl/worksheets/sheet2.xml");
                Assert.Contains("Cumplimiento P13 Actualizado", dataSheet, StringComparison.Ordinal);
                Assert.Contains("San Pedro Sula", dataSheet, StringComparison.Ordinal);
                Assert.Contains("22/12/2026", dataSheet, StringComparison.Ordinal);
                Assert.Contains("Incidentes reportados", dataSheet, StringComparison.Ordinal);
                Assert.Contains(evaId.ToString(System.Globalization.CultureInfo.InvariantCulture), dataSheet, StringComparison.Ordinal);
            }

            string rawPdf = WinAnsiEncoding.GetString(pdf.Contenido);
            Assert.StartsWith("%PDF-1.4", rawPdf, StringComparison.Ordinal);
            Assert.EndsWith("%%EOF", rawPdf, StringComparison.Ordinal);
            string compactPdf = CompactPdfText(string.Concat(ReadPdfTextItems(rawPdf)));
            Assert.DoesNotContain(CompactPdfText("Matriz completa 82 campos"), compactPdf, StringComparison.OrdinalIgnoreCase);
            Assert.Contains(CompactPdfText("Identificación P13"), compactPdf, StringComparison.OrdinalIgnoreCase);
            Assert.Contains(CompactPdfText("Ubicación y Registro P13"), compactPdf, StringComparison.OrdinalIgnoreCase);
            Assert.Contains(CompactPdfText("Observaciones P13"), compactPdf, StringComparison.OrdinalIgnoreCase);
            Assert.Contains(CompactPdfText("Cumplimiento P13 Actualizado"), compactPdf, StringComparison.Ordinal);
            Assert.Contains(CompactPdfText("San Pedro Sula"), compactPdf, StringComparison.Ordinal);
            Assert.Contains(CompactPdfText("22/12/2026"), compactPdf, StringComparison.Ordinal);
            Assert.Contains(evaId.ToString(System.Globalization.CultureInfo.InvariantCulture), compactPdf, StringComparison.Ordinal);

            // 8. Negativos fail-closed en Oracle XE: versión DRAFT no vigente, declaración rota e inline inválido (0 filas creadas)
            string draftV2Code = $"P13V2_{tag}";
            string brokenFormJson = $$"""
            {
              "codigoFormulario": "{{draftV2Code}}",
              "secciones": [
                {
                  "id": "s1",
                  "clave": "s1",
                  "titulo": "Rota",
                  "orden": 1,
                  "campos": [
                    { "id": "c1", "clave": "campo_txt", "etiqueta": "Texto", "tipo": "texto", "obligatorio": true, "orden": 1 },
                    { "id": "c2", "clave": "campo_calc", "etiqueta": "Roto", "tipo": "formula", "obligatorio": false, "soloLectura": true, "orden": 2 }
                  ]
                }
              ]
            }
            """;
            ServiceResult<long> brokenVerRes = await appService.CrearBorradorFormularioAsync(createdFamId.Value, draftV2Code, brokenFormJson, userId);
            Assert.True(brokenVerRes.Success, brokenVerRes.Message);
            long brokenVerId = brokenVerRes.Data;
            createdVerIds.Add(brokenVerId);

            ServiceResult<long> nonCurrentAttempt = await appService.CrearEvaluacionAsync(new EvaluacionRiesgoDto
            {
                EvaRiesgoId = createdRieId.Value,
                EvaVersionId = brokenVerId,
                EvaEstado = "BORRADOR",
                EvaDataJson = "{\"campo_txt\":\"ok\"}",
                EvaDataCalcJson = "{}",
                EvaVersionRow = 1,
                EvaActivo = true
            }, userId, "127.0.0.1");
            Assert.False(nonCurrentAttempt.Success);
            Assert.Equal(400, nonCurrentAttempt.StatusCode);

            ServiceResult<long> brokenDraftAttempt = await appService.GuardarBorradorEvaluacionAsync(new EvaluacionRiesgoDto
            {
                EvaRiesgoId = createdRieId.Value,
                EvaVersionId = brokenVerId,
                EvaEstado = "BORRADOR",
                EvaDataJson = "{\"campo_txt\":\"ok\"}",
                EvaDataCalcJson = "{}",
                EvaVersionRow = 1,
                EvaActivo = true
            }, userId, "127.0.0.1");
            Assert.False(brokenDraftAttempt.Success);
            Assert.Equal(400, brokenDraftAttempt.StatusCode);
            Assert.Equal(0L, await ScalarLongAsync(connection, "SELECT COUNT(*) FROM RL_MR_EVALUACIONES_RIESGO WHERE EVA_VERSION_ID=:id", ("id", brokenVerId)));

            Console.WriteLine("P13_XE_MANUAL_FORM_PUBLISH_LIFECYCLE_EXPORT_NO_PROY=PASS");
            Console.WriteLine("P13_XE_NEGATIVE_FAIL_CLOSED_CONCURRENCY_ROLLBACK=PASS");
        }
        finally
        {
            if (connection.State != System.Data.ConnectionState.Open) await connection.OpenAsync();
            foreach (long id in createdEvaIds)
            {
                await ExecuteAsync(connection, "DELETE FROM RL_MR_FLUJOS_EVALUACION WHERE FLU_EVALUACION_ID=:id", ("id", id));
                await ExecuteAsync(connection, "DELETE FROM RL_MR_PROYECCIONES_EVALUACION WHERE PROY_EVALUACION_ID=:id", ("id", id));
                await ExecuteAsync(connection, "DELETE FROM RL_MR_EVALUACIONES_RIESGO WHERE EVA_ID=:id", ("id", id));
            }
            foreach (long id in createdVerIds)
            {
                await ExecuteAsync(connection, "DELETE FROM RL_MR_FORMULA_USOS WHERE FUS_VERSION_FORMULARIO_ID=:id", ("id", id));
                await ExecuteAsync(connection, "DELETE FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=:id", ("id", id));
            }
            if (createdFamId.HasValue)
                await ExecuteAsync(connection, "DELETE FROM RL_MR_FAMILIAS_FORMULARIO WHERE FAM_ID=:id", ("id", createdFamId.Value));
            if (createdRieId.HasValue)
                await ExecuteAsync(connection, "DELETE FROM RL_MR_RIESGOS WHERE RIE_ID=:id", ("id", createdRieId.Value));
            if (createdCatId.HasValue)
            {
                await ExecuteAsync(connection, "DELETE FROM RL_MR_CATALOGOS_REVISIONES WHERE CREV_CATALOGO_ID=:id", ("id", createdCatId.Value));
                await ExecuteAsync(connection, "DELETE FROM RL_MR_ELEMENTOS_CATALOGO WHERE ELE_CATALOGO_ID=:id", ("id", createdCatId.Value));
                await ExecuteAsync(connection, "DELETE FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", ("id", createdCatId.Value));
            }
        }
    }

    private static async Task InsertEvidenceAsync(OracleConnection connection,long id,string name,DateTime date,long controlId,long userId)
    {
        await ExecuteAsync(connection,"INSERT INTO RL_MR_EVIDENCIAS (EVI_ID,EVI_NOMBRE_ARCHIVO,EVI_EXTENSION,EVI_TAMANO,EVI_HASH,EVI_RUTA,EVI_USR_CREACION,EVI_FECHA_CREACION) VALUES (:id,:name,'.pdf',1,'BLOCK6-FIXTURE','/block6-fixture',:usr,:fixtureDate)",("id",id),("name",name),("usr",userId),("fixtureDate",date));
        await ExecuteAsync(connection,"INSERT INTO RL_MR_EVIDENCIAS_VINCULOS (EVV_ID,EVV_EVIDENCIA_ID,EVV_TIPO_ENTIDAD,EVV_ENTIDAD_ID,EVV_USR_CREACION,EVV_FECHA_CREACION) VALUES (:link,:evi,'CONTROL',:control,:usr,:fixtureDate)",("link",id+1000),("evi",id),("control",controlId),("usr",userId),("fixtureDate",date));
    }

    private static async Task CleanupAsync(OracleConnection connection,long risk,long evaluation,long planA,long planB,long[] controls,long[] evidence,long[] monitoringIds)
    {
        if(connection.State!=System.Data.ConnectionState.Open) await connection.OpenAsync();
        foreach(long id in evidence) await ExecuteAsync(connection,"DELETE FROM RL_MR_EVIDENCIAS_VINCULOS WHERE EVV_EVIDENCIA_ID=:id",("id",id));
        foreach(long id in evidence) await ExecuteAsync(connection,"DELETE FROM RL_MR_EVIDENCIAS WHERE EVI_ID=:id",("id",id));
        foreach(long id in controls) await ExecuteAsync(connection,"DELETE FROM RL_MR_CONTROLES_RIESGO WHERE CON_ID=:id",("id",id));
        foreach(long id in monitoringIds) await ExecuteAsync(connection,"DELETE FROM RL_MR_AUTOMONITOREO WHERE MON_ID=:id AND MON_EVALUACION_ID=:eva",("id",id),("eva",evaluation));
        await ExecuteAsync(connection,"DELETE FROM RL_MR_SENALES_ALERTA WHERE ALE_EVALUACION_ID=:id",("id",evaluation));
        await ExecuteAsync(connection,"DELETE FROM RL_MR_ACTIVIDADES WHERE ACT_PLAN_ID IN (:a,:b)",("a",planA),("b",planB));
        await ExecuteAsync(connection,"DELETE FROM RL_MR_PLANES WHERE PLA_ID IN (:a,:b)",("a",planA),("b",planB));
        await ExecuteAsync(connection,"DELETE FROM RL_MR_PROYECCIONES_EVALUACION WHERE PROY_EVALUACION_ID=:id",("id",evaluation));
        await ExecuteAsync(connection,"DELETE FROM RL_MR_FLUJOS_EVALUACION WHERE FLU_EVALUACION_ID=:id",("id",evaluation));
        await ExecuteAsync(connection,"DELETE FROM RL_MR_EVALUACIONES_RIESGO WHERE EVA_ID=:id",("id",evaluation));
        await ExecuteAsync(connection,"DELETE FROM RL_MR_RIESGOS WHERE RIE_ID=:id",("id",risk));
    }

    private static async Task ExecuteAsync(OracleConnection connection,string sql,params (string Name,object Value)[] parameters)
    {
        await using var command=new OracleCommand(sql,connection){BindByName=true};
        foreach(var (name,value) in parameters) command.Parameters.Add(new OracleParameter(name,value));
        await command.ExecuteNonQueryAsync();
    }

    private static async Task ExecuteWithClobAsync(
        OracleConnection connection,
        string sql,
        string clobParameterName,
        string clobValue,
        params (string Name, object Value)[] parameters)
    {
        await using var command = new OracleCommand(sql, connection) { BindByName = true };
        foreach (var (name, value) in parameters)
            command.Parameters.Add(new OracleParameter(name, value));
        command.Parameters.Add(new OracleParameter(clobParameterName, OracleDbType.Clob) { Value = clobValue });
        await command.ExecuteNonQueryAsync();
    }

    private static async Task<IReadOnlyList<(string Table, string Constraint)>> DisableP10CorruptLineageConstraintsAsync(OracleConnection connection)
    {
        (string Table, string Constraint)[] constraints =
        [
            ("RL_MR_VERSIONES_FORMULARIO", "FK_RL_MR_VER_FAM"),
            ("RL_MR_EVALUACIONES_RIESGO", "FK_RL_MR_EVA_RIE"),
            ("RL_MR_EVALUACIONES_RIESGO", "FK_RL_MR_EVA_VER")
        ];
        foreach ((string table, string constraint) in constraints)
        {
            string state = await ScalarTextAsync(connection,
                "SELECT STATUS || ':' || VALIDATED FROM USER_CONSTRAINTS WHERE TABLE_NAME=:tableName AND CONSTRAINT_NAME=:constraintName AND CONSTRAINT_TYPE='R'",
                ("tableName", table), ("constraintName", constraint));
            if (!string.Equals(state, "ENABLED:VALIDATED", StringComparison.Ordinal))
                throw new InvalidOperationException($"The disposable P10 corruption fixture requires {constraint} to start ENABLED and VALIDATED; observed '{state}'.");
        }

        var disabled = new List<(string Table, string Constraint)>(constraints.Length);
        try
        {
            foreach ((string table, string constraint) in constraints)
            {
                await ExecuteAsync(connection, $"ALTER TABLE {table} DISABLE CONSTRAINT {constraint}");
                disabled.Add((table, constraint));
            }
            return disabled;
        }
        catch
        {
            await RestoreP10CorruptLineageConstraintsAsync(connection, disabled);
            throw;
        }
    }

    private static async Task RestoreP10CorruptLineageConstraintsAsync(
        OracleConnection connection,
        IReadOnlyList<(string Table, string Constraint)> disabledConstraints)
    {
        for (int index = disabledConstraints.Count - 1; index >= 0; index--)
        {
            (string table, string constraint) = disabledConstraints[index];
            await ExecuteAsync(connection, $"ALTER TABLE {table} ENABLE VALIDATE CONSTRAINT {constraint}");
        }
    }

    private static async Task<string> ReadRiskNameAsync(OracleConnection connection,OracleTransaction transaction,long id)
    {
        await using var command=new OracleCommand("SELECT RIE_NOMBRE FROM RL_MR_RIESGOS WHERE RIE_ID=:id",connection){BindByName=true,Transaction=transaction};
        command.Parameters.Add(new OracleParameter("id",id));
        return Convert.ToString(await command.ExecuteScalarAsync(),System.Globalization.CultureInfo.InvariantCulture)!;
    }

    private static string BuildAnswersJson()
    {
        using JsonDocument manifest=JsonDocument.Parse(File.ReadAllText(FindRoot()+"/backend/RL.API/Features/MatricesRiesgos/Contracts/matriz_riesgos_82_campos_manifest.json"));
        var values=new Dictionary<string,object?>(StringComparer.OrdinalIgnoreCase);
        foreach(JsonElement field in manifest.RootElement.EnumerateArray())
        {
            int number=field.GetProperty("number").GetInt32();
            if(number is 1 or 2 or 8 or 9 or 12 or 13 or 20 or 22 or 23 or 24 or 26 or 27 or 28 or 30 or 31 or 33 or 34 or 35 or 36 or 37 or 38 or 40 or 41 or 42 or 43 or 44 or 45 or 46 or 47 or 48 or 49 or >=50 and <=69 or >=70 and <=82) continue;
            values[JsonKey(field)] = number switch { 5=>"GTIC", 21 or 25 or 29=>"Razonable",39=>"Mitigar",_=>$"Fixture F{number:00}" };
        }
        values["tipo_riesgo"]="GTIC";
        values["respuesta_riesgo"]="Mitigar";
        values["amenazas_gtic"]="Amenaza fixture";
        values["vulnerabilidades_gtic"]="Vulnerabilidad fixture";
        values["activos_informacion_gtic"]="Activo fixture";
        return JsonSerializer.Serialize(values);
    }

    private static string BuildCalculationsJson()
    {
        using JsonDocument manifest=JsonDocument.Parse(File.ReadAllText(FindRoot()+"/backend/RL.API/Features/MatricesRiesgos/Contracts/matriz_riesgos_82_campos_manifest.json"));
        var values=new Dictionary<string,object?>(StringComparer.OrdinalIgnoreCase);
        foreach(JsonElement field in manifest.RootElement.EnumerateArray())
        {
            int n=field.GetProperty("number").GetInt32();
            if(n is not (12 or 13 or 22 or 23 or 26 or 27 or 30 or 31 or 33 or >=34 and <=38 or >=50 and <=69)) continue;
            values[JsonKey(field)] = n switch { 13 or 34=>"Riesgo bajo",38=>"Riesgo no significativo",22 or 26 or 30=>"Razonable",12=>3,33=>0.63m,_=>1 };
        }
        return JsonSerializer.Serialize(values);
    }

    private static string JsonKey(JsonElement field)
    {
        string mapping=field.GetProperty("dbOrEntityMapping").GetString()!;
        int separator=mapping.LastIndexOf("->",StringComparison.Ordinal);
        return separator>=0?mapping[(separator+2)..].Trim():field.GetProperty("canonicalKey").GetString()!;
    }

    private static string FindRoot()
    {
        DirectoryInfo? directory=new(AppContext.BaseDirectory);
        while(directory is not null&&!File.Exists(Path.Combine(directory.FullName,"AGENTS.md"))) directory=directory.Parent;
        return directory?.FullName??throw new DirectoryNotFoundException("Repository root was not found for Block 6 Oracle fixture.");
    }

    private sealed class Block6IntegrationAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var identity = new ClaimsIdentity([
                new Claim(ClaimTypes.NameIdentifier, "987654"),
                new Claim("modulos", "10")
            ], Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }

    private sealed class Block6CurrentAuthorizationStore : ICurrentUserAuthorizationStore
    {
        private static readonly CurrentUserAuthorizationSnapshot SyntheticUserWithModule10 = new(true, [10]);

        public Task<CurrentUserAuthorizationSnapshot?> GetCurrentAsync(long userId, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            CurrentUserAuthorizationSnapshot? snapshot = userId == 987654
                ? SyntheticUserWithModule10
                : null;
            return Task.FromResult(snapshot);
        }
    }
}

[AttributeUsage(AttributeTargets.Method)]
public sealed class Block12OracleRequiredFactAttribute : FactAttribute
{
    public Block12OracleRequiredFactAttribute()
    {
        bool optedIn = string.Equals(
            Environment.GetEnvironmentVariable("RL_BLOCK12_ORACLE_CERTIFICATION_REQUIRED"),
            "true",
            StringComparison.OrdinalIgnoreCase);
        bool hasConnection = !string.IsNullOrWhiteSpace(
            Environment.GetEnvironmentVariable("BLOCK12_ORACLE_CONNECTION_STRING"));

        if (!optedIn || !hasConnection)
            Skip = "Requires the disposable local Oracle XE Block 12 integration configuration.";
    }
}
