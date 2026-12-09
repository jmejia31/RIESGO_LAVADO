#pragma warning disable CA1416
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Oracle.ManagedDataAccess.Client;
using RL.API.Features.Auditoria.Contracts;
using RL.API.Features.Auditoria.Persistence;
using RL.API.Features.Catalogos.Persistence;
using RL.API.Features.MatricesRiesgos.Contracts;
using RL.API.Features.MatricesRiesgos.Domain;
using RL.API.Features.MatricesRiesgos.Persistence;
using RL.API.Infrastructure.Database;
using RL.API.Tests.Support;
using Xunit;
using Xunit.Abstractions;

namespace RL.API.Tests.Features.MatricesRiesgos;

/// <summary>
/// Suite de certificación Oracle del modelo de Matrices y biblioteca versionada de catálogos.
///
/// La ejecución ordinaria NO abre conexiones Oracle. Solo se habilita cuando un
/// operador autorizado configura simultáneamente:
///   RL_ORACLE_INTEGRATION_REQUIRED=true
///   Database__Profile=LOCAL_XE y ConnectionStrings__OracleDB_LocalXE mediante variable de entorno o User Secrets.
///
/// La suite no ejecuta DDL, no ejecuta los scripts 05 o 06 y no modifica el
/// esquema. Únicamente certifica objetos existentes y utiliza registros aislados
/// que se eliminan al terminar cada escenario confirmado.
/// </summary>
[Collection("MatricesRiesgosOracle")]
public sealed class MatricesRiesgosRepositoryIntegrationTests
{
    private const string PrefijoPrueba = "TMR17_";

    internal static readonly string[] TablasModelo17 =
    {
        "RL_MR_FAMILIAS_FORMULARIO",
        "RL_MR_VERSIONES_FORMULARIO",
        "RL_MR_CATALOGOS",
        "RL_MR_CATALOGOS_REVISIONES",
        "RL_MR_ELEMENTOS_CATALOGO",
        "RL_MR_REGLAS_CALCULO",
        "RL_MR_RIESGOS",
        "RL_MR_EVALUACIONES_RIESGO",
        "RL_MR_PROYECCIONES_EVALUACION",
        "RL_MR_FLUJOS_EVALUACION",
        "RL_MR_CONTROLES_RIESGO",
        "RL_MR_EVALUACIONES_CONTROL",
        "RL_MR_PLANES",
        "RL_MR_ACTIVIDADES",
        "RL_MR_EVIDENCIAS",
        "RL_MR_EVIDENCIAS_VINCULOS",
        "RL_MR_SENALES_ALERTA",
        "RL_MR_AUTOMONITOREO"
    };

    internal static readonly string[] SecuenciasModelo17 =
    {
        "SEQ_RL_MR_FAMILIAS",
        "SEQ_RL_MR_VERSIONES",
        "SEQ_RL_MR_CATALOGOS",
        "SEQ_RL_MR_CAT_REVISIONES",
        "SEQ_RL_MR_ELEMENTOS",
        "SEQ_RL_MR_REGLAS",
        "SEQ_RL_MR_RIESGOS",
        "SEQ_RL_MR_EVALUACIONES",
        "SEQ_RL_MR_PROYECCIONES",
        "SEQ_RL_MR_FLUJOS",
        "SEQ_RL_MR_CONTROLES",
        "SEQ_RL_MR_EVAL_CONTROLES",
        "SEQ_RL_MR_PLANES",
        "SEQ_RL_MR_ACTIVIDADES",
        "SEQ_RL_MR_EVIDENCIAS",
        "SEQ_RL_MR_EVI_VINCULOS",
        "SEQ_RL_MR_SENALES",
        "SEQ_RL_MR_AUTOMONITOREO"
    };

    // El motor de cálculo persistido es parte del módulo, pero no forma parte
    // del modelo operativo reducido de 17 tablas. Estas tablas se validan como
    // un segundo conjunto explícito para no confundir configuración activa con
    // objetos históricos de importación que deben permanecer retirados.
    internal static readonly string[] TablasConfiguracionCalculo =
    {
        "RL_MR_FORMULAS",
        "RL_MR_FORMULA_USOS",
        "RL_MR_FORMULA_VERSIONES",
        "RL_MR_FUNCION_ARGUMENTOS",
        "RL_MR_FUNCIONES",
        "RL_MR_FUNCION_VERSIONES",
        "RL_MR_PARAMETROS_CALCULO",
        "RL_MR_PARAMETRO_VERSIONES"
    };

    internal static readonly string[] SecuenciasConfiguracionCalculo =
    {
        "SEQ_RL_MR_FORMULAS",
        "SEQ_RL_MR_FORMULA_USOS",
        "SEQ_RL_MR_FORMULA_VERSIONES",
        "SEQ_RL_MR_FUNCION_ARGUMENTOS",
        "SEQ_RL_MR_FUNCIONES",
        "SEQ_RL_MR_FUNCION_VERSIONES",
        "SEQ_RL_MR_PARAMETROS",
        "SEQ_RL_MR_PARAMETRO_VERSIONES"
    };

    internal static readonly string[] TablasRetiradas =
    {
        "RL_MR_EVI_APROBACION",
        "RL_MR_EVI_REVISION",
        "RL_MR_EVI_AUTOMONITOREO",
        "RL_MR_EVI_ALERTA",
        "RL_MR_EVI_ACTIVIDAD",
        "RL_MR_EVI_PLAN",
        "RL_MR_EVI_CONTROL",
        "RL_MR_EVI_EVALUACION",
        "RL_MR_EVI_RIESGO",
        "RL_MR_DETALLES_IMPORTACION",
        "RL_MR_LOTES_IMPORTACION",
        "RL_MR_TRAZAS_CALCULO",
        "RL_MR_AUDITORIA",
        "RL_MR_PERMISOS_FORMULARIO",
        "RL_MR_APROBACIONES_FORMULARIO",
        "RL_MR_CAMPOS_FORMULARIO",
        "RL_MR_RELACIONES_RIESGO",
        "RL_MR_REVISIONES_EVALUACION"
    };

    internal static readonly string[] SecuenciasRetiradas =
    {
        "SEQ_RL_MR_AUDITORIA",
        "SEQ_RL_MR_TRAZAS",
        "SEQ_RL_MR_REVISIONES"
    };

    internal static readonly string[] IndicesPrincipales =
    {
        "IDX_RL_MR_VER_VIG",
        "IDX_RL_MR_ELE_CAT",
        "IDX_RL_MR_CAT_REV_LATEST",
        "IDX_RL_MR_EVA_RIE",
        "IDX_RL_MR_EVA_VER",
        "IDX_RL_MR_FLU_EVA_FEC",
        "IDX_RL_MR_PROY_BUSQ",
        "IDX_RL_MR_PROY_AREA",
        "IDX_RL_MR_PROY_DUENO",
        "IDX_RL_MR_CON_EVA",
        "IDX_RL_MR_ECO_CON",
        "IDX_RL_MR_PLA_EVA",
        "IDX_RL_MR_ACT_PLAN",
        "IDX_RL_MR_EVV_ENTIDAD",
        "IDX_RL_MR_EVV_EVIDENCIA",
        "IDX_RL_MR_ALE_EVAL",
        "IDX_RL_MR_MON_EVAL_FEC"
    };

    internal static readonly string[] RestriccionesPrincipales =
    {
        "PK_RL_MR_FAMILIAS",
        "PK_RL_MR_VERSIONES",
        "PK_RL_MR_CATALOGOS",
        "PK_RL_MR_CAT_REV",
        "PK_RL_MR_ELEMENTOS",
        "PK_RL_MR_REGLAS",
        "PK_RL_MR_RIESGOS",
        "PK_RL_MR_EVALUACIONES",
        "PK_RL_MR_PROYECCIONES",
        "PK_RL_MR_FLUJOS",
        "PK_RL_MR_CONTROLES",
        "PK_RL_MR_EVAL_CONTROLES",
        "PK_RL_MR_PLANES",
        "PK_RL_MR_ACTIVIDADES",
        "PK_RL_MR_EVIDENCIAS",
        "PK_RL_MR_EVI_VINCULOS",
        "PK_RL_MR_SENALES",
        "PK_RL_MR_AUTOMONITOREO",
        "FK_RL_MR_EVA_RIE",
        "FK_RL_MR_EVA_VER",
        "FK_RL_MR_CAT_REV_CAT",
        "FK_RL_MR_PROY_EVA",
        "FK_RL_MR_FLU_EVA",
        "FK_RL_MR_EVV_EVI",
        "UQ_RL_MR_PROY_EVA",
        "UQ_RL_MR_CAT_REV_VER",
        "UQ_RL_MR_EVV_UNICO",
        "CK_RL_MR_FLU_EST",
        "CK_RL_MR_EVV_TIPO"
    };

    private readonly ITestOutputHelper _output;
    private readonly string? _connectionString;
    private readonly bool _integrationRequired;

    public MatricesRiesgosRepositoryIntegrationTests(ITestOutputHelper output)
    {
        _output = output;

        IConfiguration configuration = new ConfigurationBuilder()
            .AddUserSecrets<MatricesRiesgosRepositoryIntegrationTests>(optional: true)
            .AddUserSecrets<OracleDbContext>(optional: true)
            .AddEnvironmentVariables()
            .Build();

        _integrationRequired = string.Equals(
            Environment.GetEnvironmentVariable("RL_ORACLE_INTEGRATION_REQUIRED"),
            "true",
            StringComparison.OrdinalIgnoreCase);

        _connectionString = _integrationRequired && OracleTestDatabaseProfile.TryResolveConfiguredLocalXe(configuration, out string? localXe)
            ? localXe
            : null;
    }

    [MatricesOracleRequiredFact]
    [Trait("Category", "OracleIntegration")]
    public async Task AltaConcurrenteDeVariantesYCreaVersionConGuardado_RespetaUnOrdenDeBloqueo()
    {
        await ValidarEntornoEjecucionAsync();
        string suffix = Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
        string code = "TMR_RACE_" + suffix;
        string emptyDraft = "{\"secciones\":[{\"campos\":[{\"campoCanonicoId\":3,\"clave\":\"area\",\"etiqueta\":\"Área\",\"tipo\":\"texto\"},{\"campoCanonicoId\":14,\"clave\":\"dueno\",\"etiqueta\":\"Dueño\",\"tipo\":\"texto\"}]}],\"catalogos\":[]}";
        var families = new List<long>();
        var versions = new List<long>();
        long catalogId = 0;
        try
        {
            long familyA = await CrearFamiliaSinteticaAsync("TMR_RACE_A_" + suffix);
            long familyB = await CrearFamiliaSinteticaAsync("TMR_RACE_B_" + suffix);
            families.AddRange([familyA, familyB]);
            var db = new OracleDbContext(_connectionString!);
            var repository = new MatricesRiesgosRepository(db, new AuditoriaRepository(db, new HttpContextAccessor()));
            long versionA = await repository.CrearBorradorFormularioAsync(familyA, "TMR_RACE_FORM_A_" + suffix, emptyDraft, 1);
            long versionB = await repository.CrearBorradorFormularioAsync(familyB, "TMR_RACE_FORM_B_" + suffix, emptyDraft, 1);
            versions.AddRange([versionA, versionB]);
            VersionFormularioDto draftA = (await repository.ObtenerVersionFormularioAsync(versionA))!;
            VersionFormularioDto draftB = (await repository.ObtenerVersionFormularioAsync(versionB))!;
            string variantA = AgregarCatalogo(draftA.VerJson, code);
            string variantB = AgregarCatalogo(draftB.VerJson, "  " + code.ToLowerInvariant() + "  ");

            bool[] saved = await Task.WhenAll(
                repository.ActualizarBorradorFormularioAsync(versionA, variantA, HashSha256(variantA), draftA.VerHash,
                    Array.Empty<BajaCatalogoBorradorDto>(), 1),
                repository.ActualizarBorradorFormularioAsync(versionB, variantB, HashSha256(variantB), draftB.VerHash,
                    Array.Empty<BajaCatalogoBorradorDto>(), 1));
            Assert.All(saved, Assert.True);

            await using OracleConnection independent = CrearConexion();
            await independent.OpenAsync();
            Assert.Equal(1, Convert.ToInt32(await ObtenerEscalarAsync(independent,
                "SELECT COUNT(*) FROM RL_MR_CATALOGOS WHERE UPPER(TRIM(CAT_CODIGO))=UPPER(TRIM(:code))",
                new OracleParameter("code", code))));
            catalogId = Convert.ToInt64(await ObtenerEscalarAsync(independent,
                "SELECT CAT_ID FROM RL_MR_CATALOGOS WHERE UPPER(TRIM(CAT_CODIGO))=UPPER(TRIM(:code))",
                new OracleParameter("code", code)));
            Assert.Equal(1, Convert.ToInt32(await ObtenerEscalarAsync(independent,
                "SELECT COUNT(*) FROM RL_MR_CATALOGOS c JOIN RL_MR_CATALOGOS_REVISIONES r ON r.CREV_CATALOGO_ID=c.CAT_ID WHERE UPPER(TRIM(c.CAT_CODIGO))=UPPER(TRIM(:code))",
                new OracleParameter("code", code))));
            Assert.Equal(2, Convert.ToInt32(await ObtenerEscalarAsync(independent,
                "SELECT COUNT(*) FROM RL_MR_ELEMENTOS_CATALOGO e JOIN RL_MR_CATALOGOS c ON c.CAT_ID=e.ELE_CATALOGO_ID WHERE UPPER(TRIM(c.CAT_CODIGO))=UPPER(TRIM(:code)) AND e.ELE_ACTIVO=1",
                new OracleParameter("code", code))));
            foreach (long versionId in versions)
            {
                VersionFormularioDto savedDraft = (await repository.ObtenerVersionFormularioAsync(versionId))!;
                Assert.Equal(HashSha256(savedDraft.VerJson), savedDraft.VerHash);
                JsonObject persisted = JsonNode.Parse(savedDraft.VerJson)!["catalogos"]!.AsArray().OfType<JsonObject>().Single(item =>
                    string.Equals(item["codigo"]?.GetValue<string>()?.Trim(), code, StringComparison.OrdinalIgnoreCase));
                Assert.Equal(catalogId, persisted["metadatosOriginales"]!["catalogoId"]!.GetValue<long>());
            }

            // A new version and a draft update in the same family use distinct
            // Oracle connections. Their common catalog -> family -> version
            // order prevents the former family/catalog cycle.
            VersionFormularioDto beforeConcurrentSave = (await repository.ObtenerVersionFormularioAsync(versionA))!;
            JsonObject concurrentDefinition = JsonNode.Parse(beforeConcurrentSave.VerJson)!.AsObject();
            concurrentDefinition["lockOrderRegression"] = suffix;
            string concurrentJson = concurrentDefinition.ToJsonString();
            Task<bool> saveExisting = repository.ActualizarBorradorFormularioAsync(versionA, concurrentJson,
                HashSha256(concurrentJson), beforeConcurrentSave.VerHash, Array.Empty<BajaCatalogoBorradorDto>(), 1);
            Task<long> createSameFamily = repository.CrearBorradorFormularioAsync(
                familyA, "TMR_RACE_FORM_NEXT_" + suffix, emptyDraft, 1);
            await Task.WhenAll(saveExisting, createSameFamily).WaitAsync(TimeSpan.FromSeconds(45));
            Assert.True(await saveExisting);
            versions.Add(await createSameFamily);
            VersionFormularioDto concurrentSaved = (await repository.ObtenerVersionFormularioAsync(versionA))!;
            Assert.Equal(HashSha256(concurrentJson), concurrentSaved.VerHash);
            await using (OracleConnection independentSameFamily = CrearConexion())
            {
                await independentSameFamily.OpenAsync();
                Assert.Equal(2, Convert.ToInt32(await ObtenerEscalarAsync(independentSameFamily,
                    "SELECT COUNT(*) FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_FAMILIA_ID=:familyId",
                    new OracleParameter("familyId", familyA))));
            }
        }
        finally
        {
            await using OracleConnection cleanup = CrearConexion();
            await cleanup.OpenAsync();
            foreach (long version in versions)
            {
                await EjecutarAsync(cleanup, "DELETE FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_VERSIONES_FORMULARIO' AND AUD_REGISTRO_ID=:id", new OracleParameter("id", version.ToString(System.Globalization.CultureInfo.InvariantCulture)));
                await EjecutarAsync(cleanup, "DELETE FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=:id", new OracleParameter("id", version));
            }
            foreach (long family in families)
                await EjecutarAsync(cleanup, "DELETE FROM RL_MR_FAMILIAS_FORMULARIO WHERE FAM_ID=:id", new OracleParameter("id", family));
            if (catalogId > 0)
            {
                await EjecutarAsync(cleanup, "DELETE FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_CATALOGOS' AND AUD_REGISTRO_ID=:id", new OracleParameter("id", catalogId.ToString(System.Globalization.CultureInfo.InvariantCulture)));
                await EjecutarAsync(cleanup, "DELETE FROM RL_MR_CATALOGOS_REVISIONES WHERE CREV_CATALOGO_ID=:id", new OracleParameter("id", catalogId));
                await EjecutarAsync(cleanup, "DELETE FROM RL_MR_ELEMENTOS_CATALOGO WHERE ELE_CATALOGO_ID=:id", new OracleParameter("id", catalogId));
                await EjecutarAsync(cleanup, "DELETE FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", new OracleParameter("id", catalogId));
            }
        }
    }

    [MatricesOracleRequiredFact]
    [Trait("Category", "OracleIntegration")]
    public async Task BibliotecaGlobal_ConservaUnHistoricoRetiradoYUnaIdentidadActivaConVariantes()
    {
        await ValidarEntornoEjecucionAsync();
        string suffix = Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
        string retiredCode = "TMR_HIST_" + suffix.ToLowerInvariant();
        string activeCode = retiredCode.ToUpperInvariant();
        string name = "Catálogo histórico sintético " + suffix;
        long retiredId = 0, activeId = 0, retiredElementId = 0, activeElementId = 0;
        long independentId = 0, independentElementId = 0;
        var revisionIds = new List<long>();
        var families = new List<long>();
        var versions = new List<long>();

        try
        {
            await using (OracleConnection seed = CrearConexion())
            {
                await seed.OpenAsync();
                await using OracleTransaction transaction = seed.BeginTransaction();
                long userId = await ObtenerUsuarioValidoAsync(seed, transaction);
                retiredId = await SiguienteSecuenciaAsync(seed, transaction, "SEQ_RL_MR_CATALOGOS");
                activeId = await SiguienteSecuenciaAsync(seed, transaction, "SEQ_RL_MR_CATALOGOS");
                retiredElementId = await SiguienteSecuenciaAsync(seed, transaction, "SEQ_RL_MR_ELEMENTOS");
                activeElementId = await SiguienteSecuenciaAsync(seed, transaction, "SEQ_RL_MR_ELEMENTOS");
                long retiredRevisionId = await SiguienteSecuenciaAsync(seed, transaction, "SEQ_RL_MR_CAT_REVISIONES");
                long activeRevisionId = await SiguienteSecuenciaAsync(seed, transaction, "SEQ_RL_MR_CAT_REVISIONES");
                independentId = await SiguienteSecuenciaAsync(seed, transaction, "SEQ_RL_MR_CATALOGOS");
                independentElementId = await SiguienteSecuenciaAsync(seed, transaction, "SEQ_RL_MR_ELEMENTOS");
                long independentRevisionId = await SiguienteSecuenciaAsync(seed, transaction, "SEQ_RL_MR_CAT_REVISIONES");
                revisionIds.AddRange([retiredRevisionId, activeRevisionId, independentRevisionId]);

                string retiredSnapshot = JsonSerializer.Serialize(new
                {
                    codigo = retiredCode, nombre = name,
                    elementos = new[] { new { codigo = "VALOR", valor = "Histórico", orden = 1, activo = false } }
                });
                string activeSnapshot = JsonSerializer.Serialize(new
                {
                    codigo = activeCode, nombre = name,
                    elementos = new[] { new { codigo = "VALOR", valor = "Vigente", orden = 1, activo = true } }
                });
                string independentCode = "TMR_OTHER_" + suffix;
                string independentName = "Catálogo independiente " + suffix;
                string independentSnapshot = JsonSerializer.Serialize(new
                {
                    codigo = independentCode, nombre = independentName,
                    elementos = new[] { new { codigo = "INDEPENDIENTE", valor = "Disponible", orden = 1, activo = true } }
                });

                await EjecutarAsync(seed, transaction,
                    "INSERT INTO RL_MR_CATALOGOS (CAT_ID,CAT_CODIGO,CAT_NOMBRE,CAT_ACTIVO) VALUES (:id,:code,:name,0)",
                    new OracleParameter("id", retiredId), new OracleParameter("code", retiredCode), new OracleParameter("name", name));
                await EjecutarAsync(seed, transaction,
                    "INSERT INTO RL_MR_CATALOGOS (CAT_ID,CAT_CODIGO,CAT_NOMBRE,CAT_ACTIVO) VALUES (:id,:code,:name,1)",
                    new OracleParameter("id", activeId), new OracleParameter("code", activeCode), new OracleParameter("name", name));
                await EjecutarAsync(seed, transaction,
                    "INSERT INTO RL_MR_ELEMENTOS_CATALOGO (ELE_ID,ELE_CATALOGO_ID,ELE_CODIGO,ELE_VALOR,ELE_ORDEN,ELE_ACTIVO) VALUES (:id,:catalogId,'VALOR','Histórico',1,0)",
                    new OracleParameter("id", retiredElementId), new OracleParameter("catalogId", retiredId));
                await EjecutarAsync(seed, transaction,
                    "INSERT INTO RL_MR_ELEMENTOS_CATALOGO (ELE_ID,ELE_CATALOGO_ID,ELE_CODIGO,ELE_VALOR,ELE_ORDEN,ELE_ACTIVO) VALUES (:id,:catalogId,'VALOR','Vigente',1,1)",
                    new OracleParameter("id", activeElementId), new OracleParameter("catalogId", activeId));
                await EjecutarAsync(seed, transaction,
                    "INSERT INTO RL_MR_CATALOGOS_REVISIONES (CREV_ID,CREV_CATALOGO_ID,CREV_VERSION,CREV_HASH,CREV_SNAPSHOT_JSON,CREV_USR_ID) VALUES (:id,:catalogId,1,:hash,:snapshot,:userId)",
                    new OracleParameter("id", retiredRevisionId), new OracleParameter("catalogId", retiredId), new OracleParameter("hash", HashSha256(JsonNode.Parse(retiredSnapshot)!.ToJsonString())), CrearClob("snapshot", retiredSnapshot), new OracleParameter("userId", userId));
                await EjecutarAsync(seed, transaction,
                    "INSERT INTO RL_MR_CATALOGOS_REVISIONES (CREV_ID,CREV_CATALOGO_ID,CREV_VERSION,CREV_HASH,CREV_SNAPSHOT_JSON,CREV_USR_ID) VALUES (:id,:catalogId,1,:hash,:snapshot,:userId)",
                    new OracleParameter("id", activeRevisionId), new OracleParameter("catalogId", activeId), new OracleParameter("hash", HashSha256(JsonNode.Parse(activeSnapshot)!.ToJsonString())), CrearClob("snapshot", activeSnapshot), new OracleParameter("userId", userId));
                await EjecutarAsync(seed, transaction,
                    "INSERT INTO RL_MR_CATALOGOS (CAT_ID,CAT_CODIGO,CAT_NOMBRE,CAT_ACTIVO) VALUES (:id,:code,:name,1)",
                    new OracleParameter("id", independentId), new OracleParameter("code", independentCode), new OracleParameter("name", independentName));
                await EjecutarAsync(seed, transaction,
                    "INSERT INTO RL_MR_ELEMENTOS_CATALOGO (ELE_ID,ELE_CATALOGO_ID,ELE_CODIGO,ELE_VALOR,ELE_ORDEN,ELE_ACTIVO) VALUES (:id,:catalogId,'INDEPENDIENTE','Disponible',1,1)",
                    new OracleParameter("id", independentElementId), new OracleParameter("catalogId", independentId));
                await EjecutarAsync(seed, transaction,
                    "INSERT INTO RL_MR_CATALOGOS_REVISIONES (CREV_ID,CREV_CATALOGO_ID,CREV_VERSION,CREV_HASH,CREV_SNAPSHOT_JSON,CREV_USR_ID) VALUES (:id,:catalogId,1,:hash,:snapshot,:userId)",
                    new OracleParameter("id", independentRevisionId), new OracleParameter("catalogId", independentId), new OracleParameter("hash", HashSha256(JsonNode.Parse(independentSnapshot)!.ToJsonString())), CrearClob("snapshot", independentSnapshot), new OracleParameter("userId", userId));
                await transaction.CommitAsync();
            }

            var db = new OracleDbContext(_connectionString!);
            var repository = new CatalogoRepository(db, new AuditoriaRepository(db, new HttpContextAccessor()));
            var library = await repository.ListarBibliotecaAprobadaAsync();
            var catalog = Assert.Single(library.Where(item =>
                string.Equals(item.Codigo.Trim(), activeCode, StringComparison.OrdinalIgnoreCase)));
            Assert.Equal(activeId, catalog.Id);
            var independentCatalog = Assert.Single(library.Where(item => item.Id == independentId));
            Assert.Equal("TMR_OTHER_" + suffix, independentCatalog.Codigo);
            Assert.Equal("Catálogo independiente " + suffix, independentCatalog.Nombre);
            Assert.Equal(HashSha256(JsonSerializer.Serialize(new
            {
                codigo = "TMR_OTHER_" + suffix,
                nombre = "Catálogo independiente " + suffix,
                elementos = new[] { new { codigo = "INDEPENDIENTE", valor = "Disponible", orden = 1, activo = true } }
            })), independentCatalog.Hash);
            var independentElement = Assert.Single(independentCatalog.Elementos);
            Assert.Equal("INDEPENDIENTE", independentElement.Codigo);
            Assert.Equal("Disponible", independentElement.Valor);

            await using OracleConnection independent = CrearConexion();
            await independent.OpenAsync();
            Assert.Equal(2, Convert.ToInt32(await ObtenerEscalarAsync(independent,
                "SELECT COUNT(*) FROM RL_MR_CATALOGOS WHERE UPPER(TRIM(CAT_CODIGO))=:code",
                new OracleParameter("code", activeCode))));
            Assert.Equal(1, Convert.ToInt32(await ObtenerEscalarAsync(independent,
                "SELECT COUNT(*) FROM RL_MR_CATALOGOS WHERE UPPER(TRIM(CAT_CODIGO))=:code AND CAT_ACTIVO=1",
                new OracleParameter("code", activeCode))));
            Assert.Equal(1, Convert.ToInt32(await ObtenerEscalarAsync(independent,
                "SELECT COUNT(*) FROM RL_MR_ELEMENTOS_CATALOGO WHERE ELE_ID=:elementId AND ELE_CATALOGO_ID=:catalogId AND ELE_CODIGO='INDEPENDIENTE' AND ELE_VALOR='Disponible' AND ELE_ORDEN=1 AND ELE_ACTIVO=1",
                new OracleParameter("elementId", independentElementId), new OracleParameter("catalogId", independentId))));

            long familyId = await CrearFamiliaSinteticaAsync("TMR_HIST_FORM_FAMILY_" + suffix);
            families.Add(familyId);
            const string emptyDraft = "{\"secciones\":[{\"campos\":[{\"campoCanonicoId\":3,\"clave\":\"area\",\"etiqueta\":\"Área\",\"tipo\":\"texto\"},{\"campoCanonicoId\":14,\"clave\":\"dueno\",\"etiqueta\":\"Dueño\",\"tipo\":\"texto\"}]}],\"catalogos\":[]}";
            var matricesRepository = new MatricesRiesgosRepository(db, new AuditoriaRepository(db, new HttpContextAccessor()));
            long versionId = await matricesRepository.CrearBorradorFormularioAsync(
                familyId, "TMR_HIST_FORM_" + suffix, emptyDraft, 1);
            versions.Add(versionId);
            VersionFormularioDto initial = (await matricesRepository.ObtenerVersionFormularioAsync(versionId))!;
            JsonObject definition = JsonNode.Parse(initial.VerJson)!.AsObject();
            JsonObject draftCatalogSnapshot = definition["catalogos"]!.AsArray().OfType<JsonObject>()
                .Single(item => string.Equals(item["codigo"]?.GetValue<string>()?.Trim(), activeCode, StringComparison.OrdinalIgnoreCase));
            draftCatalogSnapshot["metadatosOriginales"]!["catalogoId"] = retiredId;
            string historicalIdSubstitution = definition.ToJsonString();
            await Assert.ThrowsAsync<InvalidOperationException>(() => matricesRepository.ActualizarBorradorFormularioAsync(
                versionId, historicalIdSubstitution, HashSha256(historicalIdSubstitution), initial.VerHash,
                Array.Empty<BajaCatalogoBorradorDto>(), 1));
            Assert.Equal(initial.VerHash,
                (await matricesRepository.ObtenerVersionFormularioAsync(versionId))!.VerHash);
        }
        finally
        {
            await using OracleConnection cleanup = CrearConexion();
            await cleanup.OpenAsync();
            foreach (long version in versions)
            {
                await EjecutarAsync(cleanup, "DELETE FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_VERSIONES_FORMULARIO' AND AUD_REGISTRO_ID=:id", new OracleParameter("id", version.ToString(System.Globalization.CultureInfo.InvariantCulture)));
                await EjecutarAsync(cleanup, "DELETE FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=:id", new OracleParameter("id", version));
            }
            foreach (long family in families)
                await EjecutarAsync(cleanup, "DELETE FROM RL_MR_FAMILIAS_FORMULARIO WHERE FAM_ID=:id", new OracleParameter("id", family));
            if (revisionIds.Count > 0)
                await EjecutarAsync(cleanup, $"DELETE FROM RL_MR_CATALOGOS_REVISIONES WHERE CREV_ID IN ({string.Join(',', revisionIds)})");
            foreach (long elementId in new[] { retiredElementId, activeElementId, independentElementId }.Where(id => id > 0))
                await EjecutarAsync(cleanup, "DELETE FROM RL_MR_ELEMENTOS_CATALOGO WHERE ELE_ID=:id", new OracleParameter("id", elementId));
            foreach (long catalogId in new[] { retiredId, activeId, independentId }.Where(id => id > 0))
                await EjecutarAsync(cleanup, "DELETE FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", new OracleParameter("id", catalogId));
        }
    }

    [MatricesOracleRequiredFact]
    [Trait("Category", "OracleIntegration")]
    public async Task BibliotecaGlobal_AislaIdentidadConDosActivosYSigueSirviendoLasDemas()
    {
        await ValidarEntornoEjecucionAsync();
        string suffix = Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
        string code = "TMR_AMBIG_" + suffix;
        string name = "Colisión sintética " + suffix;
        long[] catalogIds = [0, 0, 0];
        long[] elementIds = [0, 0, 0];
        long[] revisionIds = [0, 0, 0];
        var families = new List<long>();
        var versions = new List<long>();

        try
        {
            await using (OracleConnection seed = CrearConexion())
            {
                await seed.OpenAsync();
                await using OracleTransaction transaction = seed.BeginTransaction();
                long userId = await ObtenerUsuarioValidoAsync(seed, transaction);
                for (int index = 0; index < 2; index++)
                {
                    catalogIds[index] = await SiguienteSecuenciaAsync(seed, transaction, "SEQ_RL_MR_CATALOGOS");
                    elementIds[index] = await SiguienteSecuenciaAsync(seed, transaction, "SEQ_RL_MR_ELEMENTOS");
                    revisionIds[index] = await SiguienteSecuenciaAsync(seed, transaction, "SEQ_RL_MR_CAT_REVISIONES");
                    string physicalCode = index == 0 ? code.ToLowerInvariant() : " " + code + " ";
                    string snapshot = JsonSerializer.Serialize(new
                    {
                        codigo = physicalCode, nombre = name,
                        elementos = new[] { new { codigo = "VALOR", valor = "Opción " + index, orden = 1, activo = true } }
                    });
                    await EjecutarAsync(seed, transaction,
                        "INSERT INTO RL_MR_CATALOGOS (CAT_ID,CAT_CODIGO,CAT_NOMBRE,CAT_ACTIVO) VALUES (:id,:code,:name,1)",
                        new OracleParameter("id", catalogIds[index]), new OracleParameter("code", physicalCode), new OracleParameter("name", name));
                    await EjecutarAsync(seed, transaction,
                        "INSERT INTO RL_MR_ELEMENTOS_CATALOGO (ELE_ID,ELE_CATALOGO_ID,ELE_CODIGO,ELE_VALOR,ELE_ORDEN,ELE_ACTIVO) VALUES (:id,:catalogId,'VALOR',:value,1,1)",
                        new OracleParameter("id", elementIds[index]), new OracleParameter("catalogId", catalogIds[index]), new OracleParameter("value", "Opción " + index));
                    await EjecutarAsync(seed, transaction,
                        "INSERT INTO RL_MR_CATALOGOS_REVISIONES (CREV_ID,CREV_CATALOGO_ID,CREV_VERSION,CREV_HASH,CREV_SNAPSHOT_JSON,CREV_USR_ID) VALUES (:id,:catalogId,1,:hash,:snapshot,:userId)",
                        new OracleParameter("id", revisionIds[index]), new OracleParameter("catalogId", catalogIds[index]),
                        new OracleParameter("hash", HashSha256(JsonNode.Parse(snapshot)!.ToJsonString())), CrearClob("snapshot", snapshot), new OracleParameter("userId", userId));
                }
                catalogIds[2] = await SiguienteSecuenciaAsync(seed, transaction, "SEQ_RL_MR_CATALOGOS");
                elementIds[2] = await SiguienteSecuenciaAsync(seed, transaction, "SEQ_RL_MR_ELEMENTOS");
                revisionIds[2] = await SiguienteSecuenciaAsync(seed, transaction, "SEQ_RL_MR_CAT_REVISIONES");
                string unrelatedCode = "TMR_OTHER_" + suffix;
                string unrelatedName = "Catálogo independiente " + suffix;
                string unrelatedValue = "Sin conflicto";
                string unrelatedSnapshot = JsonSerializer.Serialize(new
                {
                    codigo = unrelatedCode, nombre = unrelatedName,
                    elementos = new[] { new { codigo = "OTRO", valor = unrelatedValue, orden = 1, activo = true } }
                });
                await EjecutarAsync(seed, transaction,
                    "INSERT INTO RL_MR_CATALOGOS (CAT_ID,CAT_CODIGO,CAT_NOMBRE,CAT_ACTIVO) VALUES (:id,:code,:name,1)",
                    new OracleParameter("id", catalogIds[2]), new OracleParameter("code", unrelatedCode), new OracleParameter("name", unrelatedName));
                await EjecutarAsync(seed, transaction,
                    "INSERT INTO RL_MR_ELEMENTOS_CATALOGO (ELE_ID,ELE_CATALOGO_ID,ELE_CODIGO,ELE_VALOR,ELE_ORDEN,ELE_ACTIVO) VALUES (:id,:catalogId,'OTRO',:value,1,1)",
                    new OracleParameter("id", elementIds[2]), new OracleParameter("catalogId", catalogIds[2]), new OracleParameter("value", unrelatedValue));
                await EjecutarAsync(seed, transaction,
                    "INSERT INTO RL_MR_CATALOGOS_REVISIONES (CREV_ID,CREV_CATALOGO_ID,CREV_VERSION,CREV_HASH,CREV_SNAPSHOT_JSON,CREV_USR_ID) VALUES (:id,:catalogId,1,:hash,:snapshot,:userId)",
                    new OracleParameter("id", revisionIds[2]), new OracleParameter("catalogId", catalogIds[2]),
                    new OracleParameter("hash", HashSha256(JsonNode.Parse(unrelatedSnapshot)!.ToJsonString())), CrearClob("snapshot", unrelatedSnapshot), new OracleParameter("userId", userId));
                await transaction.CommitAsync();
            }

            await using OracleConnection independent = CrearConexion();
            await independent.OpenAsync();
            var db = new OracleDbContext(_connectionString!);
            var repository = new CatalogoRepository(db, new AuditoriaRepository(db, new HttpContextAccessor()));
            var library = await repository.ListarBibliotecaAprobadaAsync();
            Assert.DoesNotContain(library, item => string.Equals(item.Codigo.Trim(), code, StringComparison.OrdinalIgnoreCase));
            var unrelatedCatalog = Assert.Single(library.Where(item => item.Id == catalogIds[2]));
            Assert.Equal("TMR_OTHER_" + suffix, unrelatedCatalog.Codigo);
            Assert.Equal("Catálogo independiente " + suffix, unrelatedCatalog.Nombre);
            Assert.Equal(HashSha256(JsonSerializer.Serialize(new
            {
                codigo = "TMR_OTHER_" + suffix,
                nombre = "Catálogo independiente " + suffix,
                elementos = new[] { new { codigo = "OTRO", valor = "Sin conflicto", orden = 1, activo = true } }
            })), unrelatedCatalog.Hash);
            var unrelatedElement = Assert.Single(unrelatedCatalog.Elementos);
            Assert.Equal("OTRO", unrelatedElement.Codigo);
            Assert.Equal("Sin conflicto", unrelatedElement.Valor);
            Assert.Equal(1, Convert.ToInt32(await ObtenerEscalarAsync(independent,
                "SELECT COUNT(*) FROM RL_MR_ELEMENTOS_CATALOGO WHERE ELE_ID=:elementId AND ELE_CATALOGO_ID=:catalogId AND ELE_CODIGO='OTRO' AND ELE_VALOR='Sin conflicto' AND ELE_ORDEN=1 AND ELE_ACTIVO=1",
                new OracleParameter("elementId", elementIds[2]), new OracleParameter("catalogId", catalogIds[2]))));
            Assert.Equal(2, Convert.ToInt32(await ObtenerEscalarAsync(independent,
                "SELECT COUNT(*) FROM RL_MR_CATALOGOS WHERE UPPER(TRIM(CAT_CODIGO))=:code AND CAT_ACTIVO=1",
                new OracleParameter("code", code))));
            Assert.Equal(2, Convert.ToInt32(await ObtenerEscalarAsync(independent,
                "SELECT COUNT(*) FROM RL_MR_CATALOGOS_REVISIONES WHERE CREV_CATALOGO_ID IN (:id1,:id2)",
                new OracleParameter("id1", catalogIds[0]), new OracleParameter("id2", catalogIds[1]))));

            long familyId = await CrearFamiliaSinteticaAsync("TMR_AMBIG_FAMILY_" + suffix);
            families.Add(familyId);
            const string emptyDraft = "{\"secciones\":[{\"campos\":[{\"campoCanonicoId\":3,\"clave\":\"area\",\"etiqueta\":\"Área\",\"tipo\":\"texto\"},{\"campoCanonicoId\":14,\"clave\":\"dueno\",\"etiqueta\":\"Dueño\",\"tipo\":\"texto\"}]}],\"catalogos\":[]}";
            var matricesRepository = new MatricesRiesgosRepository(db, new AuditoriaRepository(db, new HttpContextAccessor()));
            long versionId = await matricesRepository.CrearBorradorFormularioAsync(
                familyId, "TMR_AMBIG_FORM_" + suffix, emptyDraft, 1);
            versions.Add(versionId);
            JsonArray available = JsonNode.Parse((await matricesRepository.ObtenerVersionFormularioAsync(versionId))!.VerJson)!["catalogos"]!.AsArray();
            Assert.DoesNotContain(available, item =>
                string.Equals(item!["codigo"]!.GetValue<string>().Trim(), code, StringComparison.OrdinalIgnoreCase));
            Assert.NotEmpty(available);

        }
        finally
        {
            await using OracleConnection cleanup = CrearConexion();
            await cleanup.OpenAsync();
            foreach (long version in versions)
            {
                await EjecutarAsync(cleanup, "DELETE FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_VERSIONES_FORMULARIO' AND AUD_REGISTRO_ID=:id", new OracleParameter("id", version.ToString(System.Globalization.CultureInfo.InvariantCulture)));
                await EjecutarAsync(cleanup, "DELETE FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=:id", new OracleParameter("id", version));
            }
            foreach (long family in families)
                await EjecutarAsync(cleanup, "DELETE FROM RL_MR_FAMILIAS_FORMULARIO WHERE FAM_ID=:id", new OracleParameter("id", family));
            foreach (long id in revisionIds.Where(id => id > 0))
                await EjecutarAsync(cleanup, "DELETE FROM RL_MR_CATALOGOS_REVISIONES WHERE CREV_ID=:id", new OracleParameter("id", id));
            foreach (long id in elementIds.Where(id => id > 0))
                await EjecutarAsync(cleanup, "DELETE FROM RL_MR_ELEMENTOS_CATALOGO WHERE ELE_ID=:id", new OracleParameter("id", id));
            foreach (long id in catalogIds.Where(id => id > 0))
                await EjecutarAsync(cleanup, "DELETE FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", new OracleParameter("id", id));
        }
    }

    [MatricesOracleRequiredFact]
    [Trait("Category", "OracleIntegration")]
    public async Task BloqueoBiblioteca_TransaccionalConTablaVaciaYLiberadoPorCommitORollback()
    {
        await ValidarEntornoEjecucionAsync();
        await using (OracleConnection check = CrearConexion())
        {
            await check.OpenAsync();
            Assert.Equal(0, Convert.ToInt32(await ObtenerEscalarAsync(check, "SELECT COUNT(*) FROM RL_MR_CATALOGOS")));
        }

        foreach (bool commit in new[] { false, true })
        {
            await using OracleConnection holder = CrearConexion();
            await holder.OpenAsync();
            await using OracleTransaction holderTransaction = holder.BeginTransaction();
            await CatalogWorkflowSchema.LockCatalogIdentityWritesAsync(holder, holderTransaction);

            await using OracleConnection contender = CrearConexion();
            await contender.OpenAsync();
            await using OracleTransaction contenderTransaction = contender.BeginTransaction();
            Task waitingForLibraryLock = CatalogWorkflowSchema.LockCatalogIdentityWritesAsync(contender, contenderTransaction);
            await Task.Delay(300);
            Assert.False(waitingForLibraryLock.IsCompleted,
                "Una conexión independiente debe esperar el lock exclusivo aunque la biblioteca no tenga filas.");

            if (commit)
                await holderTransaction.CommitAsync();
            else
                await holderTransaction.RollbackAsync();

            await waitingForLibraryLock.WaitAsync(TimeSpan.FromSeconds(15));
            await contenderTransaction.RollbackAsync();
        }
    }

    [MatricesOracleRequiredFact]
    [Trait("Category", "OracleIntegration")]
    public async Task EsquemaModelo17_InventarioIndicesRestriccionesYAusencias_CumplenContrato()
    {
        await ValidarEntornoEjecucionAsync();

        await using OracleConnection conn = CrearConexion();
        await conn.OpenAsync();
        await ValidarContratoFisicoAsync(conn);
    }

    [MatricesOracleRequiredFact]
    [Trait("Category", "OracleIntegration")]
    public async Task RecuperacionMp01V1_MaterializaOnceCatalogosConRollbackExactitudYReintentoIdempotente()
    {
        await ValidarEntornoEjecucionAsync();
        const long usuarioId = 1;
        string sourceJson = CrearFuenteOnceCatalogosSintetica();
        string sourceHash = HashSha256(sourceJson);
        string[] codes = JsonNode.Parse(sourceJson)!["catalogos"]!.AsArray()
            .Select(item => item!["codigo"]!.GetValue<string>()).ToArray();
        long familyId = 0;
        long sourceVersionId = 0;
        long targetVersionId = 0;
        const string targetJson = """
            {"secciones":[{"id":"identificacion","titulo":"Diseño sintético previo","campos":[
              {"campoCanonicoId":3,"clave":"area_principal","tipo":"texto","etiqueta":"Área"},
              {"campoCanonicoId":4,"clave":"area_consolidada","tipo":"selector-catalogo"},
              {"campoCanonicoId":14,"clave":"dueno_riesgo","tipo":"texto","etiqueta":"Responsable"}]}],
             "catalogos":[],"reglas":[{"id":"fixture"}]}
            """;
        string targetHash = HashSha256(targetJson);
        long conflictCatalogId = 0;
        bool sourceSeeded = false;

        try
        {
            await using (OracleConnection seed = CrearConexion())
            {
                await seed.OpenAsync();
                Assert.Equal(0, Convert.ToInt32(await ObtenerEscalarAsync(seed,
                    "SELECT COUNT(*) FROM RL_MR_FAMILIAS_FORMULARIO WHERE FAM_CODIGO='MP01'")));
                Assert.Equal(0, Convert.ToInt32(await ObtenerEscalarAsync(seed,
                    "SELECT COUNT(*) FROM RL_MR_CATALOGOS WHERE CAT_CODIGO IN (" + string.Join(",", codes.Select((_, i) => ":c" + i)) + ")",
                    codes.Select((code, i) => new OracleParameter("c" + i, code)).ToArray())));

                await using OracleTransaction transaction = seed.BeginTransaction();
                familyId = await SiguienteSecuenciaAsync(seed, transaction, "SEQ_RL_MR_FAMILIAS");
                sourceVersionId = await SiguienteSecuenciaAsync(seed, transaction, "SEQ_RL_MR_VERSIONES");
                await EjecutarAsync(seed, transaction,
                    "INSERT INTO RL_MR_FAMILIAS_FORMULARIO (FAM_ID,FAM_CODIGO,FAM_NOMBRE,FAM_ACTIVO,FAM_ARCHIVADA) VALUES (:id,'MP01','Fuente sintética Nivel 3',1,0)",
                    new OracleParameter("id", familyId));
                await EjecutarAsync(seed, transaction,
                    "INSERT INTO RL_MR_VERSIONES_FORMULARIO (VER_ID,VER_FAMILIA_ID,VER_CODIGO,VER_VERSION,VER_JSON,VER_HASH,VER_ESTADO,VER_VIGENTE,VER_USR_CREACION) VALUES (:id,:familia,'MP01',1,:json,:hash,'DRAFT',0,:usuario)",
                    new OracleParameter("id", sourceVersionId), new OracleParameter("familia", familyId),
                    CrearClob("json", sourceJson), new OracleParameter("hash", sourceHash), new OracleParameter("usuario", usuarioId));
                // Seed the pre-existing empty v2 before recovering the physical library.
                // Only the fixture is inserted here; the operation under test is the normal repository recovery.
                targetVersionId = await SiguienteSecuenciaAsync(seed, transaction, "SEQ_RL_MR_VERSIONES");
                await EjecutarAsync(seed, transaction,
                    "INSERT INTO RL_MR_VERSIONES_FORMULARIO (VER_ID,VER_FAMILIA_ID,VER_CODIGO,VER_VERSION,VER_JSON,VER_HASH,VER_ESTADO,VER_VIGENTE,VER_USR_CREACION) VALUES (:id,:familia,'MP01',2,:json,:hash,'DRAFT',0,:usuario)",
                    new OracleParameter("id", targetVersionId), new OracleParameter("familia", familyId),
                    CrearClob("json", targetJson), new OracleParameter("hash", targetHash), new OracleParameter("usuario", usuarioId));
                conflictCatalogId = await SiguienteSecuenciaAsync(seed, transaction, "SEQ_RL_MR_CATALOGOS");
                await EjecutarAsync(seed, transaction,
                    "INSERT INTO RL_MR_CATALOGOS (CAT_ID,CAT_CODIGO,CAT_NOMBRE,CAT_ACTIVO) VALUES (:id,'MON_ESTADO_CONTROL','Homónimo sintético incompatible',1)",
                    new OracleParameter("id", conflictCatalogId));
                await transaction.CommitAsync();
                sourceSeeded = true;
            }

            var db = new OracleDbContext(_connectionString!);
            var repository = new MatricesRiesgosRepository(db, new AuditoriaRepository(db, new HttpContextAccessor()));
            InvalidOperationException conflict = await Assert.ThrowsAsync<InvalidOperationException>(
                () => repository.RecuperarCatalogosLegadosMp01V1Async(usuarioId));
            Assert.Contains("línea base coincidente", conflict.Message);
            await using (OracleConnection afterRollback = CrearConexion())
            {
                await afterRollback.OpenAsync();
                Assert.Equal(1, Convert.ToInt32(await ObtenerEscalarAsync(afterRollback,
                    "SELECT COUNT(*) FROM RL_MR_CATALOGOS WHERE CAT_ID=:id AND CAT_NOMBRE='Homónimo sintético incompatible'",
                    new OracleParameter("id", conflictCatalogId))));
                Assert.Equal(0, Convert.ToInt32(await ObtenerEscalarAsync(afterRollback,
                    "SELECT COUNT(*) FROM RL_MR_CATALOGOS WHERE CAT_CODIGO=:code",
                    new OracleParameter("code", codes[0]))));
            }

            await using (OracleConnection removeConflict = CrearConexion())
            {
                await removeConflict.OpenAsync();
                await EjecutarAsync(removeConflict, "DELETE FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", new OracleParameter("id", conflictCatalogId));
            }
            conflictCatalogId = 0;

            RecuperacionFuenteCatalogosDto recovered = await repository.RecuperarCatalogosLegadosMp01V1Async(usuarioId);
            Assert.Equal(sourceVersionId, recovered.VersionFuenteId);
            Assert.Equal(sourceHash, recovered.HashFuente);
            Assert.Equal(11, recovered.CatalogosVerificados);
            Assert.Equal(103, recovered.ElementosVerificados);
            _output.WriteLine("ISSUE63_MP01_V1_SOURCE_11_CATALOGS_103_ITEMS=PASS");

            await using (OracleConnection persisted = CrearConexion())
            {
                await persisted.OpenAsync();
                Assert.Equal(11, Convert.ToInt32(await ObtenerEscalarAsync(persisted,
                    "SELECT COUNT(*) FROM RL_MR_CATALOGOS WHERE CAT_CODIGO IN (" + string.Join(",", codes.Select((_, i) => ":c" + i)) + ")",
                    codes.Select((code, i) => new OracleParameter("c" + i, code)).ToArray())));
                _output.WriteLine("ISSUE63_PHYSICAL_CATALOG_HEADERS=PASS");
                Assert.Equal(103, Convert.ToInt32(await ObtenerEscalarAsync(persisted,
                    "SELECT COUNT(*) FROM RL_MR_ELEMENTOS_CATALOGO e JOIN RL_MR_CATALOGOS c ON c.CAT_ID=e.ELE_CATALOGO_ID WHERE c.CAT_CODIGO IN (" + string.Join(",", codes.Select((_, i) => ":c" + i)) + ") AND e.ELE_ACTIVO=1",
                    codes.Select((code, i) => new OracleParameter("c" + i, code)).ToArray())));
                _output.WriteLine("ISSUE63_PHYSICAL_103_ITEMS=PASS");
                Assert.Equal(11, Convert.ToInt32(await ObtenerEscalarAsync(persisted,
                    "SELECT COUNT(*) FROM RL_MR_CATALOGOS_REVISIONES r JOIN RL_MR_CATALOGOS c ON c.CAT_ID=r.CREV_CATALOGO_ID WHERE c.CAT_CODIGO IN (" + string.Join(",", codes.Select((_, i) => ":c" + i)) + ") AND r.CREV_VERSION=1",
                    codes.Select((code, i) => new OracleParameter("c" + i, code)).ToArray())));
                _output.WriteLine("ISSUE63_SNAPSHOTS_HASHES_AND_AUDIT=PASS");
                Assert.Equal(11, Convert.ToInt32(await ObtenerEscalarAsync(persisted,
                    "SELECT COUNT(*) FROM RL_AUDITORIA a JOIN RL_MR_CATALOGOS c ON a.AUD_REGISTRO_ID=TO_CHAR(c.CAT_ID) WHERE c.CAT_CODIGO IN (" + string.Join(",", codes.Select((_, i) => ":c" + i)) + ") AND a.AUD_TABLA='RL_MR_CATALOGOS' AND DBMS_LOB.INSTR(a.AUD_DATOS_NVO,'OWNER_MP01_V1_CATALOG_RECOVERED')>0",
                    codes.Select((code, i) => new OracleParameter("c" + i, code)).ToArray())));

                foreach (JsonObject sourceCatalog in JsonNode.Parse(sourceJson)!["catalogos"]!.AsArray().OfType<JsonObject>())
                {
                    string code = sourceCatalog["codigo"]!.GetValue<string>();
                    await using OracleCommand revision = new(
                        "SELECT r.CREV_HASH,r.CREV_SNAPSHOT_JSON FROM RL_MR_CATALOGOS_REVISIONES r JOIN RL_MR_CATALOGOS c ON c.CAT_ID=r.CREV_CATALOGO_ID WHERE c.CAT_CODIGO=:code AND r.CREV_VERSION=1",
                        persisted);
                    revision.Parameters.Add(new OracleParameter("code", code));
                    await using OracleDataReader revisionReader = await revision.ExecuteReaderAsync();
                    Assert.True(await revisionReader.ReadAsync());
                    string snapshotJson = revisionReader.GetString(1);
                    Assert.Equal(revisionReader.GetString(0), HashSha256(JsonNode.Parse(snapshotJson)!.ToJsonString()));
                    Assert.True(JsonNode.DeepEquals(sourceCatalog, JsonNode.Parse(snapshotJson)));
                }

                Assert.Equal(sourceJson, Convert.ToString(await ObtenerEscalarAsync(persisted,
                    "SELECT VER_JSON FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=:id", new OracleParameter("id", sourceVersionId))));
                Assert.Equal(sourceHash, Convert.ToString(await ObtenerEscalarAsync(persisted,
                    "SELECT VER_HASH FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=:id", new OracleParameter("id", sourceVersionId))));
            }

            _ = await repository.RecuperarCatalogosLegadosMp01V1Async(usuarioId);
            await using OracleConnection retry = CrearConexion();
            await retry.OpenAsync();
            Assert.Equal(11, Convert.ToInt32(await ObtenerEscalarAsync(retry,
                "SELECT COUNT(*) FROM RL_MR_CATALOGOS_REVISIONES r JOIN RL_MR_CATALOGOS c ON c.CAT_ID=r.CREV_CATALOGO_ID WHERE c.CAT_CODIGO IN (" + string.Join(",", codes.Select((_, i) => ":c" + i)) + ")",
                codes.Select((code, i) => new OracleParameter("c" + i, code)).ToArray())));
            _output.WriteLine("ISSUE63_CONFLICT_ROLLBACK_AND_IDEMPOTENT_RETRY=PASS");
            Assert.Equal(11, Convert.ToInt32(await ObtenerEscalarAsync(retry,
                "SELECT COUNT(*) FROM RL_AUDITORIA a JOIN RL_MR_CATALOGOS c ON a.AUD_REGISTRO_ID=TO_CHAR(c.CAT_ID) WHERE c.CAT_CODIGO IN (" + string.Join(",", codes.Select((_, i) => ":c" + i)) + ") AND a.AUD_TABLA='RL_MR_CATALOGOS' AND DBMS_LOB.INSTR(a.AUD_DATOS_NVO,'OWNER_MP01_V1_CATALOG_RECOVERED')>0",
                codes.Select((code, i) => new OracleParameter("c" + i, code)).ToArray())));
            // Residual Issue #64: reuse the same 11/103 physical fixture in the
            // same XE, rather than treating a new empty schema as acceptance data.
            VersionFormularioDto before = Assert.IsType<VersionFormularioDto>(await repository.ObtenerVersionFormularioAsync(targetVersionId));
            Assert.Equal(targetHash, before.VerHash);
            Assert.Equal(targetJson, before.VerJson);
            Assert.Equal(2, before.VerVersion);
            Assert.Equal("DRAFT", before.VerEstado);
            Assert.False(before.VerVigente);
            Assert.Empty(JsonNode.Parse(before.VerJson)!["catalogos"]!.AsArray());

            // Even a caller that sends the stored hash must not be allowed to
            // recover a draft whose JSON no longer matches that hash.
            string corruptHash = new string('0', 64);
            await using (OracleConnection corruptFixture = CrearConexion())
            {
                await corruptFixture.OpenAsync();
                await EjecutarAsync(corruptFixture, "UPDATE RL_MR_VERSIONES_FORMULARIO SET VER_HASH=:hash WHERE VER_ID=:id",
                    new OracleParameter("hash", corruptHash), new OracleParameter("id", targetVersionId));
                InvalidOperationException corrupt = await Assert.ThrowsAsync<InvalidOperationException>(
                    () => repository.RecuperarCatalogosAprobadosAsync(targetVersionId, corruptHash, usuarioId));
                Assert.Contains("no coincide con VER_HASH", corrupt.Message, StringComparison.Ordinal);
                Assert.Equal(targetJson, Convert.ToString(await ObtenerEscalarAsync(corruptFixture,
                    "SELECT VER_JSON FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=:id", new OracleParameter("id", targetVersionId))));
                await EjecutarAsync(corruptFixture, "UPDATE RL_MR_VERSIONES_FORMULARIO SET VER_HASH=:hash WHERE VER_ID=:id",
                    new OracleParameter("hash", targetHash), new OracleParameter("id", targetVersionId));
            }

            ResultadoRecuperacionCatalogosDto recovery = Assert.IsType<ResultadoRecuperacionCatalogosDto>(
                await repository.RecuperarCatalogosAprobadosAsync(targetVersionId, before.VerHash, usuarioId));
            Assert.Equal(11, recovery.Agregados);
            Assert.Empty(recovery.Conflictos);
            Assert.NotEqual(targetHash, recovery.Hash);
            VersionFormularioDto after = Assert.IsType<VersionFormularioDto>(await repository.ObtenerVersionFormularioAsync(targetVersionId));
            Assert.Equal(targetVersionId, after.VerId);
            Assert.Equal(familyId, after.VerFamiliaId);
            Assert.Equal(2, after.VerVersion);
            Assert.Equal("DRAFT", after.VerEstado);
            Assert.False(after.VerVigente);
            Assert.Equal(recovery.Hash, after.VerHash);
            Assert.Equal(HashSha256(after.VerJson), after.VerHash);
            JsonNode afterDesign = JsonNode.Parse(after.VerJson)!;
            JsonArray recoveredCatalogs = afterDesign["catalogos"]!.AsArray();
            Assert.Equal(11, recoveredCatalogs.Count);
            Assert.Equal(103, recoveredCatalogs.Sum(catalog => catalog!["elementos"]!.AsArray().Count));
            Assert.Equal(codes.OrderBy(code => code, StringComparer.Ordinal).ToArray(),
                recoveredCatalogs.Select(catalog => catalog!["codigo"]!.GetValue<string>()).OrderBy(code => code, StringComparer.Ordinal).ToArray());
            JsonNode beforeDesign = JsonNode.Parse(targetJson)!;
            beforeDesign.AsObject().Remove("catalogos");
            afterDesign.AsObject().Remove("catalogos");
            Assert.True(JsonNode.DeepEquals(beforeDesign, afterDesign));

            // A stale hash is rejected; a retry using the current hash is read-only.
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => repository.RecuperarCatalogosAprobadosAsync(targetVersionId, targetHash, usuarioId));
            ResultadoRecuperacionCatalogosDto repeated = Assert.IsType<ResultadoRecuperacionCatalogosDto>(
                await repository.RecuperarCatalogosAprobadosAsync(targetVersionId, after.VerHash, usuarioId));
            Assert.Equal(0, repeated.Agregados);
            Assert.Empty(repeated.Conflictos);
            Assert.Equal(after.VerHash, repeated.Hash);
            await using (OracleConnection independent = CrearConexion())
            {
                await independent.OpenAsync();
                Assert.Equal(after.VerJson, Convert.ToString(await ObtenerEscalarAsync(independent,
                    "SELECT VER_JSON FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=:id", new OracleParameter("id", targetVersionId))));
                Assert.Equal(after.VerHash, Convert.ToString(await ObtenerEscalarAsync(independent,
                    "SELECT VER_HASH FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=:id", new OracleParameter("id", targetVersionId))));
                Assert.Equal(1, Convert.ToInt32(await ObtenerEscalarAsync(independent,
                    "SELECT COUNT(*) FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=:id AND VER_FAMILIA_ID=:familia AND VER_VERSION=2 AND VER_ESTADO='DRAFT' AND VER_VIGENTE=0",
                    new OracleParameter("id", targetVersionId), new OracleParameter("familia", familyId))));
                Assert.Equal(1, Convert.ToInt32(await ObtenerEscalarAsync(independent,
                    "SELECT COUNT(*) FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_VERSIONES_FORMULARIO' AND AUD_REGISTRO_ID=:id AND AUD_ACCION='RECUPERAR_CATALOGOS_APROBADOS'",
                    new OracleParameter("id", targetVersionId.ToString(System.Globalization.CultureInfo.InvariantCulture)))));
                foreach (JsonObject catalog in recoveredCatalogs.OfType<JsonObject>())
                {
                    string code = catalog["codigo"]!.GetValue<string>();
                    JsonObject metadata = catalog["metadatosOriginales"]!.AsObject();
                    Assert.Equal(1, Convert.ToInt32(await ObtenerEscalarAsync(independent,
                        "SELECT COUNT(*) FROM RL_MR_CATALOGOS c JOIN RL_MR_CATALOGOS_REVISIONES r ON r.CREV_CATALOGO_ID=c.CAT_ID WHERE c.CAT_CODIGO=:code AND c.CAT_ID=:id AND r.CREV_VERSION=:revision AND r.CREV_HASH=:hash",
                        new OracleParameter("code", code), new OracleParameter("id", metadata["catalogoId"]!.GetValue<long>()),
                        new OracleParameter("revision", metadata["catalogoVersion"]!.GetValue<int>()),
                        new OracleParameter("hash", metadata["catalogoHash"]!.GetValue<string>()))));
                }
                Assert.Equal(sourceJson, Convert.ToString(await ObtenerEscalarAsync(independent,
                    "SELECT VER_JSON FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=:id", new OracleParameter("id", sourceVersionId))));
                Assert.Equal(sourceHash, Convert.ToString(await ObtenerEscalarAsync(independent,
                    "SELECT VER_HASH FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=:id", new OracleParameter("id", sourceVersionId))));
            }
            _output.WriteLine("ISSUE64_V2_PERSISTED_11_103_DESIGN_IDENTITY_HASH_RETRY=PASS");
        }
        finally
        {
            if (sourceSeeded)
            {
                await using OracleConnection cleanup = CrearConexion();
                await cleanup.OpenAsync();
                string binds = string.Join(",", codes.Select((_, i) => ":c" + i));
                OracleParameter[] parameters = codes.Select((code, i) => new OracleParameter("c" + i, code)).ToArray();
                await EjecutarAsync(cleanup, $"DELETE FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_CATALOGOS' AND AUD_REGISTRO_ID IN (SELECT TO_CHAR(CAT_ID) FROM RL_MR_CATALOGOS WHERE CAT_CODIGO IN ({binds}))", parameters);
                await EjecutarAsync(cleanup, $"DELETE FROM RL_MR_CATALOGOS_REVISIONES WHERE CREV_CATALOGO_ID IN (SELECT CAT_ID FROM RL_MR_CATALOGOS WHERE CAT_CODIGO IN ({binds}))", parameters);
                await EjecutarAsync(cleanup, $"DELETE FROM RL_MR_ELEMENTOS_CATALOGO WHERE ELE_CATALOGO_ID IN (SELECT CAT_ID FROM RL_MR_CATALOGOS WHERE CAT_CODIGO IN ({binds}))", parameters);
                await EjecutarAsync(cleanup, $"DELETE FROM RL_MR_CATALOGOS WHERE CAT_CODIGO IN ({binds})", parameters);
                await EjecutarAsync(cleanup, "DELETE FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_VERSIONES_FORMULARIO' AND AUD_REGISTRO_ID=:id",
                    new OracleParameter("id", targetVersionId.ToString(System.Globalization.CultureInfo.InvariantCulture)));
                await EjecutarAsync(cleanup, "DELETE FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=:id", new OracleParameter("id", targetVersionId));
                await EjecutarAsync(cleanup, "DELETE FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=:id", new OracleParameter("id", sourceVersionId));
                await EjecutarAsync(cleanup, "DELETE FROM RL_MR_FAMILIAS_FORMULARIO WHERE FAM_ID=:id", new OracleParameter("id", familyId));
            }
        }
    }

    [MatricesOracleRequiredFact]
    [Trait("Category", "OracleIntegration")]
    public async Task CatalogosBiblioteca_RecuperaInicialesPersisteNuevosYCreceEnVersionesYFamilias()
    {
        await ValidarEntornoEjecucionAsync();
        string suffix = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        long sourceFamilyId = 0, sourceVersionId = 0;
        var targetFamilies = new List<long>();
        var targetVersions = new List<long>();
        var syntheticCatalogIds = new HashSet<long>();
        bool catalogPrecheckPassed = false;
        string sourceJson = CrearFuenteCanonicaSintetica();
        var insertedCatalogCodes = new[] { "MR_AREA_PRINCIPAL", "MR_AREA_RESPONSABLE", "MR_AREA_CONSOLIDADA", "MR_TIPO_RIESGO", "MR_FRECUENCIA_1_5", "MR_IMPACTO_1_5", "MR_REGIMEN_AFECTADO", "MR_EFECTIVIDAD_CONTROLES", "MR_RESPUESTA_RIESGO", "TMR_CAT10_" + suffix, "TMR_CAT11_" + suffix, "TMR_CAT_HEADER_" + suffix, "TMR_CAT_UNTRUSTED_" + suffix, "TMR_LEGACY_RECOVERED_" + suffix, "TMR_CAT_PAIR_A_" + suffix, "TMR_CAT_PAIR_B_" + suffix };

        try
        {
            await using (OracleConnection seed = CrearConexion())
            {
                await seed.OpenAsync();
                Assert.Equal(0, Convert.ToInt32(await ObtenerEscalarAsync(seed,
                    "SELECT COUNT(*) FROM RL_MR_FAMILIAS_FORMULARIO WHERE FAM_CODIGO='MP01'")));
                Assert.Equal(0, Convert.ToInt32(await ObtenerEscalarAsync(seed,
                    "SELECT COUNT(*) FROM RL_MR_CATALOGOS WHERE CAT_CODIGO IN ('MR_AREA_PRINCIPAL','MR_AREA_RESPONSABLE','MR_AREA_CONSOLIDADA','MR_TIPO_RIESGO','MR_FRECUENCIA_1_5','MR_IMPACTO_1_5','MR_REGIMEN_AFECTADO','MR_EFECTIVIDAD_CONTROLES','MR_RESPUESTA_RIESGO')")));
                Assert.Equal(0, Convert.ToInt32(await ObtenerEscalarAsync(seed,
                "SELECT COUNT(*) FROM RL_MR_CATALOGOS WHERE CAT_CODIGO IN (:catalogo10,:catalogo11,:catalogoHeader,:catalogoUntrusted,:catalogoLegacy,:catalogoPairA,:catalogoPairB)",
                    new OracleParameter("catalogo10", insertedCatalogCodes[9]),
                    new OracleParameter("catalogo11", insertedCatalogCodes[10]),
                    new OracleParameter("catalogoHeader", insertedCatalogCodes[11]),
                    new OracleParameter("catalogoUntrusted", insertedCatalogCodes[12]),
                    new OracleParameter("catalogoLegacy", insertedCatalogCodes[13]),
                    new OracleParameter("catalogoPairA", insertedCatalogCodes[14]),
                    new OracleParameter("catalogoPairB", insertedCatalogCodes[15]))));
                catalogPrecheckPassed = true;
                await using OracleTransaction transaction = seed.BeginTransaction();
                sourceFamilyId = await SiguienteSecuenciaAsync(seed, transaction, "SEQ_RL_MR_FAMILIAS");
                sourceVersionId = await SiguienteSecuenciaAsync(seed, transaction, "SEQ_RL_MR_VERSIONES");
                await EjecutarAsync(seed, transaction,
                    "INSERT INTO RL_MR_FAMILIAS_FORMULARIO (FAM_ID,FAM_CODIGO,FAM_NOMBRE,FAM_ACTIVO,FAM_ARCHIVADA) VALUES (:id,'MP01','Fuente inicial sintética',1,0)",
                    new OracleParameter("id", sourceFamilyId));
                const string sourceDraftJson = "{\"secciones\":[{\"campos\":[{\"campoCanonicoId\":3,\"clave\":\"area\",\"etiqueta\":\"Área\",\"tipo\":\"texto\"},{\"campoCanonicoId\":14,\"clave\":\"dueno\",\"etiqueta\":\"Dueño\",\"tipo\":\"texto\"}]}],\"catalogos\":[]}";
                await EjecutarAsync(seed, transaction,
                    "INSERT INTO RL_MR_VERSIONES_FORMULARIO (VER_ID,VER_FAMILIA_ID,VER_CODIGO,VER_VERSION,VER_JSON,VER_HASH,VER_ESTADO,VER_VIGENTE,VER_USR_CREACION) VALUES (:id,:familia,'MP01',1,:json,:hash,'DRAFT',0,1)",
                    new OracleParameter("id", sourceVersionId),
                    new OracleParameter("familia", sourceFamilyId),
                    CrearClob("json", sourceDraftJson),
                    new OracleParameter("hash", HashSha256(sourceDraftJson)));
                await transaction.CommitAsync();
            }

            var db = new OracleDbContext(_connectionString!);
            var repository = new MatricesRiesgosRepository(db, new AuditoriaRepository(db, new HttpContextAccessor()));
            Assert.True(await repository.ActualizarBorradorFormularioAsync(sourceVersionId, sourceJson, HashSha256(sourceJson), 1));
            long family9 = await CrearFamiliaSinteticaAsync("TMR_CAT9_" + suffix);
            targetFamilies.Add(family9);
            const string emptyDraft = "{\"secciones\":[{\"campos\":[{\"campoCanonicoId\":3,\"clave\":\"area\",\"etiqueta\":\"Área\",\"tipo\":\"texto\"},{\"campoCanonicoId\":14,\"clave\":\"dueno\",\"etiqueta\":\"Dueño\",\"tipo\":\"texto\"}]}],\"catalogos\":[]}";
            long version9 = await repository.CrearBorradorFormularioAsync(family9, "TMR_FORM9_" + suffix, emptyDraft, 1);
            targetVersions.Add(version9);
            if (catalogPrecheckPassed)
            {
                await using OracleConnection ownedCatalogs = CrearConexion();
                await ownedCatalogs.OpenAsync();
                foreach (string code in insertedCatalogCodes.Take(9))
                {
                    long id = Convert.ToInt64(await ObtenerEscalarAsync(ownedCatalogs,
                        "SELECT CAT_ID FROM RL_MR_CATALOGOS WHERE CAT_CODIGO=:codigo",
                        new OracleParameter("codigo", code)));
                    syntheticCatalogIds.Add(id);
                }
            }
            VersionFormularioDto read9 = (await repository.ObtenerVersionFormularioAsync(version9))!;
            Assert.Equal(9, JsonNode.Parse(read9.VerJson)!["catalogos"]!.AsArray().Count);
            Assert.Equal(97, JsonNode.Parse(read9.VerJson)!["catalogos"]!.AsArray().Sum(c => c!["elementos"]!.AsArray().Count));
            Assert.Equal("texto", JsonNode.Parse(read9.VerJson)!["secciones"]![0]!["campos"]![0]!["tipo"]!.GetValue<string>());
            Assert.Null(JsonNode.Parse(read9.VerJson)!["secciones"]![0]!["campos"]![0]!["codigoCatalogo"]);
            Assert.Null(JsonNode.Parse(read9.VerJson)!["secciones"]![0]!["campos"]![1]!["codigoCatalogo"]);

            long family9Control = await CrearFamiliaSinteticaAsync("TMR_CAT9C_" + suffix);
            targetFamilies.Add(family9Control);
            long version9Control = await repository.CrearBorradorFormularioAsync(family9Control, "TMR_FORM9_CONTROL_" + suffix, emptyDraft, 1);
            targetVersions.Add(version9Control);
            VersionFormularioDto control9 = (await repository.ObtenerVersionFormularioAsync(version9Control))!;
            Assert.Equal(9, JsonNode.Parse(control9.VerJson)!["catalogos"]!.AsArray().Count);

            // Two independently created catalogs in one draft save must both
            // become reusable physical library entries atomically.
            long familyPair = await CrearFamiliaSinteticaAsync("TMR_CAT_PAIR_" + suffix);
            targetFamilies.Add(familyPair);
            long versionPair = await repository.CrearBorradorFormularioAsync(familyPair, "TMR_FORM_PAIR_" + suffix, emptyDraft, 1);
            targetVersions.Add(versionPair);
            VersionFormularioDto pairDraft = (await repository.ObtenerVersionFormularioAsync(versionPair))!;
            Assert.Equal(9, JsonNode.Parse(pairDraft.VerJson)!["catalogos"]!.AsArray().Count);
            string withPair = AgregarCatalogoEnMapaAnidado(pairDraft.VerJson, insertedCatalogCodes[14]);
            withPair = AgregarCatalogoEnMapaAnidado(withPair, insertedCatalogCodes[15]);
            Assert.Equal(11, JsonNode.Parse(withPair)!["definicionFormulario"]!["catalogos"]!.AsObject().Count);
            Assert.True(await repository.ActualizarBorradorFormularioAsync(versionPair, withPair, HashSha256(withPair), 1));
            VersionFormularioDto savedPair = (await repository.ObtenerVersionFormularioAsync(versionPair))!;
            Assert.Equal(HashSha256(savedPair.VerJson), savedPair.VerHash);
            await using (OracleConnection verifyPair = CrearConexion())
            {
                await verifyPair.OpenAsync();
                await AssertMetadatosCatalogosGuardadosAsync(verifyPair, withPair, savedPair.VerJson, insertedCatalogCodes.Skip(14));
                foreach (string code in insertedCatalogCodes.Skip(14))
                {
                    Assert.Equal(1, Convert.ToInt32(await ObtenerEscalarAsync(verifyPair,
                        "SELECT COUNT(*) FROM RL_MR_CATALOGOS c JOIN RL_MR_CATALOGOS_REVISIONES r ON r.CREV_CATALOGO_ID=c.CAT_ID WHERE c.CAT_CODIGO=:codigo AND c.CAT_ACTIVO=1 AND r.CREV_VERSION=1",
                        new OracleParameter("codigo", code))));
                    Assert.Equal(2, Convert.ToInt32(await ObtenerEscalarAsync(verifyPair,
                        "SELECT COUNT(*) FROM RL_MR_ELEMENTOS_CATALOGO e JOIN RL_MR_CATALOGOS c ON c.CAT_ID=e.ELE_CATALOGO_ID WHERE c.CAT_CODIGO=:codigo AND e.ELE_ACTIVO=1",
                        new OracleParameter("codigo", code))));
                }
            }
            long familyPairReuse = await CrearFamiliaSinteticaAsync("TMR_CAT_PAIR_REUSE_" + suffix);
            targetFamilies.Add(familyPairReuse);
            long versionPairReuse = await repository.CrearBorradorFormularioAsync(familyPairReuse, "TMR_FORM_PAIR_REUSE_" + suffix, emptyDraft, 1);
            targetVersions.Add(versionPairReuse);
            VersionFormularioDto reusedPair = (await repository.ObtenerVersionFormularioAsync(versionPairReuse))!;
            JsonArray reusedPairCatalogs = JsonNode.Parse(reusedPair.VerJson)!["catalogos"]!.AsArray();
            Assert.Equal(11, reusedPairCatalogs.Count);
            Assert.Contains(reusedPairCatalogs, c => c!["codigo"]!.GetValue<string>() == insertedCatalogCodes[14]);
            Assert.Contains(reusedPairCatalogs, c => c!["codigo"]!.GetValue<string>() == insertedCatalogCodes[15]);

            // Reproduce a legitimate prior catalog creation: a durable draft
            // snapshot and hash are necessary but insufficient; its original
            // catalog INSERT audit must also bind the exact version and data.
            long legacyFamilyId = await CrearFamiliaSinteticaAsync("TMR_LEGACY_SOURCE_" + suffix);
            targetFamilies.Add(legacyFamilyId);
            long legacyVersionId = await repository.CrearBorradorFormularioAsync(legacyFamilyId, "TMR_LEGACY_FORM_" + suffix, emptyDraft, 1);
            targetVersions.Add(legacyVersionId);
            const long legacyAuditCatalogId = 900000000000;
            const long retiredAuditCatalogId = 900000000001;
            syntheticCatalogIds.Add(legacyAuditCatalogId);
            syntheticCatalogIds.Add(retiredAuditCatalogId);
            VersionFormularioDto legacyDraft = (await repository.ObtenerVersionFormularioAsync(legacyVersionId))!;
            string legacyJson = AgregarCatalogoEnMapaAnidado(legacyDraft.VerJson, insertedCatalogCodes[13]);
            await using (OracleConnection persistedLegacyDraft = CrearConexion())
            {
                await persistedLegacyDraft.OpenAsync();
                await EjecutarAsync(persistedLegacyDraft,
                    "UPDATE RL_MR_VERSIONES_FORMULARIO SET VER_JSON=:json,VER_HASH=:hash WHERE VER_ID=:id AND VER_ESTADO='DRAFT' AND VER_VIGENTE=0",
                    new OracleParameter("json", OracleDbType.Clob) { Value = legacyJson },
                    new OracleParameter("hash", HashSha256(legacyJson)),
                    new OracleParameter("id", legacyVersionId));
                JsonObject legacyRootForAudit = JsonNode.Parse(legacyJson)!.AsObject();
                JsonObject legacyCatalogMap = legacyRootForAudit["definicionFormulario"]!["catalogos"]!.AsObject();
                JsonObject legacyCatalogSnapshot = legacyCatalogMap[insertedCatalogCodes[13]]!.AsObject();
                // A map key may carry catalog identity without duplicating it
                // in the value. The server-side audit stores the normalized
                // institutional snapshot, which includes the canonical code.
                legacyCatalogSnapshot.Remove("codigo");
                legacyJson = legacyRootForAudit.ToJsonString();
                JsonObject catalogSnapshotForAudit = (JsonObject)legacyCatalogSnapshot.DeepClone();
                catalogSnapshotForAudit["codigo"] = insertedCatalogCodes[13];
                string catalogSnapshot = catalogSnapshotForAudit.ToJsonString();
                await EjecutarAsync(persistedLegacyDraft,
                    "UPDATE RL_MR_VERSIONES_FORMULARIO SET VER_JSON=:json,VER_HASH=:hash WHERE VER_ID=:id AND VER_ESTADO='DRAFT' AND VER_VIGENTE=0",
                    new OracleParameter("json", OracleDbType.Clob) { Value = legacyJson },
                    new OracleParameter("hash", HashSha256(legacyJson)),
                    new OracleParameter("id", legacyVersionId));
                string catalogAudit = JsonSerializer.Serialize(new
                {
                    evento = "CATALOG_CREATED_FROM_DRAFT",
                    codigo = insertedCatalogCodes[13],
                    version = 1,
                    hash = HashSha256(catalogSnapshot),
                    versionFormularioOrigen = legacyVersionId,
                    hashDefinicionOrigen = HashSha256(legacyJson)
                });
                await EjecutarAsync(persistedLegacyDraft,
                    "INSERT INTO RL_AUDITORIA (AUD_ID,AUD_TABLA,AUD_REGISTRO_ID,AUD_ACCION,AUD_DATOS_NVO,AUD_USR_ID,AUD_MODULO) VALUES (SEQ_RL_AUDITORIA.NEXTVAL,'RL_MR_CATALOGOS',:registro,'INSERT',:datos,1,'MATRICES_RIESGOS')",
                    new OracleParameter("registro", legacyAuditCatalogId.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                    new OracleParameter("datos", OracleDbType.Clob) { Value = catalogAudit });
            }

            // Simulate an older draft edit that changed unrelated form content
            // after the catalog audit but before physical recovery. The exact
            // audited catalog snapshot remains intact in the stored draft.
            JsonObject unrelatedLegacyRoot = JsonNode.Parse(legacyJson)!.AsObject();
            unrelatedLegacyRoot["definicionFormulario"]!["secciones"]![0]!["campos"]![1]!["etiqueta"] = "Dueño responsable (edición previa)";
            string unrelatedLegacyJson = unrelatedLegacyRoot.ToJsonString();
            Assert.NotEqual(HashSha256(legacyJson), HashSha256(unrelatedLegacyJson));
            await using (OracleConnection priorDraftEdit = CrearConexion())
            {
                await priorDraftEdit.OpenAsync();
                await EjecutarAsync(priorDraftEdit,
                    "UPDATE RL_MR_VERSIONES_FORMULARIO SET VER_JSON=:json,VER_HASH=:hash WHERE VER_ID=:id AND VER_ESTADO='DRAFT' AND VER_VIGENTE=0",
                    new OracleParameter("json", OracleDbType.Clob) { Value = unrelatedLegacyJson },
                    new OracleParameter("hash", HashSha256(unrelatedLegacyJson)),
                    new OracleParameter("id", legacyVersionId));
            }

            // Now edit the catalog before its first physical recovery. The
            // recovery must persist this new content, not leave the successful
            // draft save as JSON-only.
            JsonObject editedLegacyRoot = JsonNode.Parse(unrelatedLegacyJson)!.AsObject();
            JsonObject editedLegacyCatalog = editedLegacyRoot["definicionFormulario"]!["catalogos"]![insertedCatalogCodes[13]]!.AsObject();
            editedLegacyCatalog["nombre"] = "Catálogo sintético editado antes de recuperación";
            editedLegacyCatalog["elementos"]!.AsArray().Add(new JsonObject
            {
                ["codigo"] = "TRES",
                ["valor"] = "Opción tres editada",
                ["orden"] = 3
            });
            string editedLegacyJson = editedLegacyRoot.ToJsonString();

            Assert.True(await repository.ActualizarBorradorFormularioAsync(legacyVersionId, editedLegacyJson, HashSha256(editedLegacyJson), 1));
            VersionFormularioDto recoveredLegacyDraft = (await repository.ObtenerVersionFormularioAsync(legacyVersionId))!;
            Assert.Equal(HashSha256(recoveredLegacyDraft.VerJson), recoveredLegacyDraft.VerHash);
            await using (OracleConnection recoveredLegacy = CrearConexion())
            {
                await recoveredLegacy.OpenAsync();
                await AssertMetadatosCatalogosGuardadosAsync(recoveredLegacy, editedLegacyJson, recoveredLegacyDraft.VerJson, [insertedCatalogCodes[13]]);
                Assert.Equal(1, Convert.ToInt32(await ObtenerEscalarAsync(recoveredLegacy,
                    "SELECT COUNT(*) FROM RL_MR_CATALOGOS WHERE CAT_CODIGO=:codigo AND CAT_ACTIVO=1",
                    new OracleParameter("codigo", insertedCatalogCodes[13]))));
                await using OracleCommand recoveredRevision = new(
                    "SELECT r.CREV_HASH,r.CREV_SNAPSHOT_JSON FROM RL_MR_CATALOGOS_REVISIONES r JOIN RL_MR_CATALOGOS c ON c.CAT_ID=r.CREV_CATALOGO_ID WHERE c.CAT_CODIGO=:codigo AND r.CREV_VERSION=1",
                    recoveredLegacy);
                recoveredRevision.Parameters.Add(new OracleParameter("codigo", insertedCatalogCodes[13]));
                await using OracleDataReader recoveredRevisionReader = await recoveredRevision.ExecuteReaderAsync();
                Assert.True(await recoveredRevisionReader.ReadAsync());
                Assert.Equal(HashSha256(recoveredRevisionReader.GetString(1)), recoveredRevisionReader.GetString(0));
                JsonObject recoveredSnapshot = JsonNode.Parse(recoveredRevisionReader.GetString(1))!.AsObject();
                Assert.Equal("Catálogo sintético editado antes de recuperación", recoveredSnapshot["nombre"]!.GetValue<string>());
                Assert.Equal(3, recoveredSnapshot["elementos"]!.AsArray().Count);
                Assert.Equal("Opción tres editada", recoveredSnapshot["elementos"]![2]!["valor"]!.GetValue<string>());
                Assert.Equal(3, Convert.ToInt32(await ObtenerEscalarAsync(recoveredLegacy,
                    "SELECT COUNT(*) FROM RL_MR_ELEMENTOS_CATALOGO e JOIN RL_MR_CATALOGOS c ON c.CAT_ID=e.ELE_CATALOGO_ID WHERE c.CAT_CODIGO=:codigo AND e.ELE_ACTIVO=1",
                    new OracleParameter("codigo", insertedCatalogCodes[13]))));
                Assert.Equal(1, Convert.ToInt32(await ObtenerEscalarAsync(recoveredLegacy,
                    "SELECT COUNT(*) FROM RL_AUDITORIA a JOIN RL_MR_CATALOGOS c ON a.AUD_REGISTRO_ID=TO_CHAR(c.CAT_ID) WHERE c.CAT_CODIGO=:codigo AND a.AUD_TABLA='RL_MR_CATALOGOS' AND a.AUD_ACCION='INSERT' AND DBMS_LOB.INSTR(a.AUD_DATOS_NVO,'LEGACY_CATALOG_RECOVERED')>0",
                    new OracleParameter("codigo", insertedCatalogCodes[13]))));
            }

            // Lost-response retry is idempotent: no second revision or
            // recovery audit is created for an already reconciled snapshot.
            Assert.True(await repository.ActualizarBorradorFormularioAsync(legacyVersionId, editedLegacyJson, HashSha256(editedLegacyJson), 1));
            await using (OracleConnection recoveredRetry = CrearConexion())
            {
                await recoveredRetry.OpenAsync();
                Assert.Equal(1, Convert.ToInt32(await ObtenerEscalarAsync(recoveredRetry,
                    "SELECT COUNT(*) FROM RL_MR_CATALOGOS_REVISIONES r JOIN RL_MR_CATALOGOS c ON c.CAT_ID=r.CREV_CATALOGO_ID WHERE c.CAT_CODIGO=:codigo",
                    new OracleParameter("codigo", insertedCatalogCodes[13]))));
                Assert.Equal(1, Convert.ToInt32(await ObtenerEscalarAsync(recoveredRetry,
                    "SELECT COUNT(*) FROM RL_AUDITORIA a JOIN RL_MR_CATALOGOS c ON a.AUD_REGISTRO_ID=TO_CHAR(c.CAT_ID) WHERE c.CAT_CODIGO=:codigo AND a.AUD_TABLA='RL_MR_CATALOGOS' AND a.AUD_ACCION='INSERT' AND DBMS_LOB.INSTR(a.AUD_DATOS_NVO,'LEGACY_CATALOG_RECOVERED')>0",
                    new OracleParameter("codigo", insertedCatalogCodes[13]))));
            }

            // A legacy physical header and elements with no revision may be
            // reconciled only when they exactly match the saved DRAFT snapshot.
            long legacyHeaderId;
            long legacyElement1;
            long legacyElement2;
            await using (OracleConnection legacyHeaderSeed = CrearConexion())
            {
                await legacyHeaderSeed.OpenAsync();
                await using OracleTransaction transaction = legacyHeaderSeed.BeginTransaction();
                legacyHeaderId = await SiguienteSecuenciaAsync(legacyHeaderSeed, transaction, "SEQ_RL_MR_CATALOGOS");
                legacyElement1 = await SiguienteSecuenciaAsync(legacyHeaderSeed, transaction, "SEQ_RL_MR_ELEMENTOS");
                legacyElement2 = await SiguienteSecuenciaAsync(legacyHeaderSeed, transaction, "SEQ_RL_MR_ELEMENTOS");
                await EjecutarAsync(legacyHeaderSeed, transaction,
                    "INSERT INTO RL_MR_CATALOGOS (CAT_ID,CAT_CODIGO,CAT_NOMBRE,CAT_ACTIVO) VALUES (:id,:codigo,:nombre,1)",
                    new OracleParameter("id", legacyHeaderId), new OracleParameter("codigo", insertedCatalogCodes[11]), new OracleParameter("nombre", "Catálogo sintético adicional"));
                await EjecutarAsync(legacyHeaderSeed, transaction,
                    "INSERT INTO RL_MR_ELEMENTOS_CATALOGO (ELE_ID,ELE_CATALOGO_ID,ELE_CODIGO,ELE_VALOR,ELE_ORDEN,ELE_ACTIVO) VALUES (:id,:catalogo,'UNO','Opción uno',1,1)",
                    new OracleParameter("id", legacyElement1), new OracleParameter("catalogo", legacyHeaderId));
                await EjecutarAsync(legacyHeaderSeed, transaction,
                    "INSERT INTO RL_MR_ELEMENTOS_CATALOGO (ELE_ID,ELE_CATALOGO_ID,ELE_CODIGO,ELE_VALOR,ELE_ORDEN,ELE_ACTIVO) VALUES (:id,:catalogo,'DOS','Opción dos',2,1)",
                    new OracleParameter("id", legacyElement2), new OracleParameter("catalogo", legacyHeaderId));
                await transaction.CommitAsync();
            }
            string withLegacyHeader = AgregarCatalogoEnMapaAnidado(editedLegacyJson, insertedCatalogCodes[11]);
            await using (OracleConnection savedLegacyHeader = CrearConexion())
            {
                await savedLegacyHeader.OpenAsync();
                await EjecutarAsync(savedLegacyHeader,
                    "UPDATE RL_MR_VERSIONES_FORMULARIO SET VER_JSON=:json,VER_HASH=:hash WHERE VER_ID=:id",
                    new OracleParameter("json", OracleDbType.Clob) { Value = withLegacyHeader },
                    new OracleParameter("hash", HashSha256(withLegacyHeader)),
                    new OracleParameter("id", legacyVersionId));
            }
            Assert.True(await repository.ActualizarBorradorFormularioAsync(legacyVersionId, withLegacyHeader, HashSha256(withLegacyHeader), 1));
            await using (OracleConnection verifyLegacyHeader = CrearConexion())
            {
                await verifyLegacyHeader.OpenAsync();
                Assert.Equal(1, Convert.ToInt32(await ObtenerEscalarAsync(verifyLegacyHeader,
                    "SELECT COUNT(*) FROM RL_MR_CATALOGOS_REVISIONES WHERE CREV_CATALOGO_ID=:id AND CREV_VERSION=1",
                    new OracleParameter("id", legacyHeaderId))));
                Assert.Equal(2, Convert.ToInt32(await ObtenerEscalarAsync(verifyLegacyHeader,
                    "SELECT COUNT(*) FROM RL_MR_ELEMENTOS_CATALOGO WHERE ELE_CATALOGO_ID=:id AND ELE_ACTIVO=1",
                    new OracleParameter("id", legacyHeaderId))));
            }

            // A valid-looking catalog in JSON cannot recover from a corrupt
            // persisted VER_HASH. No global row may be created on that path.
            long untrustedFamilyId = await CrearFamiliaSinteticaAsync("TMR_UNTRUSTED_SOURCE_" + suffix);
            targetFamilies.Add(untrustedFamilyId);
            long untrustedVersionId = await repository.CrearBorradorFormularioAsync(untrustedFamilyId, "TMR_UNTRUSTED_FORM_" + suffix, emptyDraft, 1);
            targetVersions.Add(untrustedVersionId);
            VersionFormularioDto untrustedDraft = (await repository.ObtenerVersionFormularioAsync(untrustedVersionId))!;
            string untrustedJson = AgregarCatalogoEnMapaAnidado(untrustedDraft.VerJson, insertedCatalogCodes[12]);
            JsonObject unrelatedUntrustedRoot = JsonNode.Parse(untrustedJson)!.AsObject();
            unrelatedUntrustedRoot["definicionFormulario"]!["secciones"]![0]!["campos"]![1]!["etiqueta"] = "Campo no relacionado guardado";
            string unrelatedUntrustedJson = unrelatedUntrustedRoot.ToJsonString();
            JsonObject changedUntrustedRoot = JsonNode.Parse(unrelatedUntrustedJson)!.AsObject();
            changedUntrustedRoot["definicionFormulario"]!["catalogos"]![insertedCatalogCodes[12]]!["elementos"]!.AsArray().Add(new JsonObject
            {
                ["codigo"] = "DOS",
                ["valor"] = "Opción dos sin procedencia",
                ["orden"] = 2
            });
            string changedUntrustedJson = changedUntrustedRoot.ToJsonString();
            await using (OracleConnection untrustedDraftSeed = CrearConexion())
            {
                await untrustedDraftSeed.OpenAsync();
                await EjecutarAsync(untrustedDraftSeed,
                    "UPDATE RL_MR_VERSIONES_FORMULARIO SET VER_JSON=:json,VER_HASH=:hash WHERE VER_ID=:id",
                    new OracleParameter("json", OracleDbType.Clob) { Value = untrustedJson },
                    new OracleParameter("hash", HashSha256(untrustedJson)),
                    new OracleParameter("id", untrustedVersionId));
            }
            Assert.True(await repository.ActualizarBorradorFormularioAsync(untrustedVersionId, unrelatedUntrustedJson, HashSha256(unrelatedUntrustedJson), 1));
            await Assert.ThrowsAsync<InvalidOperationException>(() => repository.ActualizarBorradorFormularioAsync(untrustedVersionId, changedUntrustedJson, HashSha256(changedUntrustedJson), 1));
            await using (OracleConnection verifyUntrustedRollback = CrearConexion())
            {
                await verifyUntrustedRollback.OpenAsync();
                string persistedJson = Convert.ToString(await ObtenerEscalarAsync(verifyUntrustedRollback,
                    "SELECT VER_JSON FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=:id",
                    new OracleParameter("id", untrustedVersionId)))!;
                Assert.Equal(unrelatedUntrustedJson, persistedJson);
                Assert.Equal(0, Convert.ToInt32(await ObtenerEscalarAsync(verifyUntrustedRollback,
                    "SELECT COUNT(*) FROM RL_MR_CATALOGOS WHERE CAT_CODIGO=:codigo",
                    new OracleParameter("codigo", insertedCatalogCodes[12]))));
            }
            await using (OracleConnection corruptDraft = CrearConexion())
            {
                await corruptDraft.OpenAsync();
                await EjecutarAsync(corruptDraft,
                    "UPDATE RL_MR_VERSIONES_FORMULARIO SET VER_JSON=:json,VER_HASH=:hash WHERE VER_ID=:id",
                    new OracleParameter("json", OracleDbType.Clob) { Value = untrustedJson },
                    new OracleParameter("hash", new string('0', 64)),
                    new OracleParameter("id", untrustedVersionId));
            }
            await Assert.ThrowsAsync<InvalidOperationException>(() => repository.ActualizarBorradorFormularioAsync(untrustedVersionId, untrustedJson, HashSha256(untrustedJson), 1));
            await using (OracleConnection verifyUntrusted = CrearConexion())
            {
                await verifyUntrusted.OpenAsync();
                Assert.Equal(0, Convert.ToInt32(await ObtenerEscalarAsync(verifyUntrusted,
                    "SELECT COUNT(*) FROM RL_MR_CATALOGOS WHERE CAT_CODIGO=:codigo",
                    new OracleParameter("codigo", insertedCatalogCodes[12]))));
            }

            // Even a valid DRAFT/hash pair cannot resurrect a catalog with a
            // later explicit DELETE audit event.
            string retiredSnapshot = JsonSerializer.Serialize(new { codigo = insertedCatalogCodes[12], activo = false });
            await using (OracleConnection retiredCatalog = CrearConexion())
            {
                await retiredCatalog.OpenAsync();
                await EjecutarAsync(retiredCatalog,
                    "UPDATE RL_MR_VERSIONES_FORMULARIO SET VER_HASH=:hash WHERE VER_ID=:id",
                    new OracleParameter("hash", HashSha256(untrustedJson)),
                    new OracleParameter("id", untrustedVersionId));
                await EjecutarAsync(retiredCatalog,
                    "INSERT INTO RL_AUDITORIA (AUD_ID,AUD_TABLA,AUD_REGISTRO_ID,AUD_ACCION,AUD_DATOS_ANT,AUD_USR_ID,AUD_MODULO) VALUES (SEQ_RL_AUDITORIA.NEXTVAL,'RL_MR_CATALOGOS',:registro,'DELETE',:datos,1,'MATRICES_RIESGOS')",
                    new OracleParameter("registro", retiredAuditCatalogId.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                    new OracleParameter("datos", OracleDbType.Clob) { Value = retiredSnapshot });
            }
            Assert.True(await repository.ActualizarBorradorFormularioAsync(untrustedVersionId, untrustedJson, HashSha256(untrustedJson), 1));
            await using (OracleConnection verifyRetired = CrearConexion())
            {
                await verifyRetired.OpenAsync();
                Assert.Equal(0, Convert.ToInt32(await ObtenerEscalarAsync(verifyRetired,
                    "SELECT COUNT(*) FROM RL_MR_CATALOGOS WHERE CAT_CODIGO=:codigo",
                    new OracleParameter("codigo", insertedCatalogCodes[12]))));
            }

            string legacyCode = "TMR_LEGACY_" + suffix;
            string withTen = AgregarCatalogoEnMapaAnidado(read9.VerJson, insertedCatalogCodes[9]);
            Assert.True(await repository.ActualizarBorradorFormularioAsync(version9, withTen, HashSha256(withTen), 1));
            Assert.True(await repository.ActualizarBorradorFormularioAsync(version9, withTen, HashSha256(withTen), 1));
            VersionFormularioDto saved9 = (await repository.ObtenerVersionFormularioAsync(version9))!;
            JsonObject savedRoot = JsonNode.Parse(saved9.VerJson)!.AsObject();
            Assert.Null(savedRoot["catalogos"]);
            JsonObject savedDefinition = savedRoot["definicionFormulario"]!.AsObject();
            JsonObject savedCatalogMap = savedDefinition["catalogos"]!.AsObject();
            Assert.Equal(10, savedCatalogMap.Count);
            Assert.Equal(2, savedCatalogMap[insertedCatalogCodes[9]]!["elementos"]!.AsArray().Count);
            Assert.DoesNotContain(savedCatalogMap, item => item.Key == legacyCode);
            Assert.Equal(HashSha256(saved9.VerJson), saved9.VerHash);

            // A legacy JSON-only snapshot in v1 must not be promoted into the
            // institutional library or inherited by another version/family.
            JsonObject legacyRoot = JsonNode.Parse(saved9.VerJson)!.AsObject();
            legacyRoot["definicionFormulario"]!["catalogos"]!.AsObject().Add(legacyCode, new JsonObject
            {
                ["codigo"] = legacyCode,
                ["nombre"] = "Snapshot histórico solo JSON",
                ["elementos"] = new JsonArray(new JsonObject { ["codigo"] = "UNO", ["valor"] = "Uno", ["orden"] = 1 })
            });
            string withLegacy = legacyRoot.ToJsonString();
            await using (OracleConnection legacy = CrearConexion())
            {
                await legacy.OpenAsync();
                await EjecutarAsync(legacy,
                    "UPDATE RL_MR_VERSIONES_FORMULARIO SET VER_JSON=:json,VER_HASH=:hash WHERE VER_ID=:id",
                    new OracleParameter("json", OracleDbType.Clob) { Value = withLegacy },
                    new OracleParameter("hash", HashSha256(withLegacy)),
                    new OracleParameter("id", version9));
            }
            saved9 = (await repository.ObtenerVersionFormularioAsync(version9))!;
            Assert.Contains(JsonNode.Parse(saved9.VerJson)!["definicionFormulario"]!["catalogos"]!.AsObject(),
                item => item.Key == legacyCode);
            await using (OracleConnection ownedNewCatalog = CrearConexion())
            {
                await ownedNewCatalog.OpenAsync();
                long id = Convert.ToInt64(await ObtenerEscalarAsync(ownedNewCatalog,
                    "SELECT CAT_ID FROM RL_MR_CATALOGOS WHERE CAT_CODIGO=:codigo",
                    new OracleParameter("codigo", insertedCatalogCodes[9])));
                syntheticCatalogIds.Add(id);
            }
            await using (OracleConnection idempotency = CrearConexion())
            {
                await idempotency.OpenAsync();
                int revisionCount = Convert.ToInt32(await ObtenerEscalarAsync(idempotency,
                    "SELECT COUNT(*) FROM RL_MR_CATALOGOS_REVISIONES r JOIN RL_MR_CATALOGOS c ON c.CAT_ID=r.CREV_CATALOGO_ID WHERE c.CAT_CODIGO=:codigo",
                    new OracleParameter("codigo", insertedCatalogCodes[9])));
                Assert.Equal(1, revisionCount);
                await using (OracleCommand revision = new(
                    "SELECT r.CREV_HASH,r.CREV_SNAPSHOT_JSON FROM RL_MR_CATALOGOS_REVISIONES r JOIN RL_MR_CATALOGOS c ON c.CAT_ID=r.CREV_CATALOGO_ID WHERE c.CAT_CODIGO=:codigo AND r.CREV_VERSION=1",
                    idempotency))
                {
                    revision.Parameters.Add(new OracleParameter("codigo", insertedCatalogCodes[9]));
                    await using OracleDataReader revisionReader = await revision.ExecuteReaderAsync();
                    Assert.True(await revisionReader.ReadAsync());
                    string revisionHash = revisionReader.GetString(0);
                    string revisionJson = revisionReader.GetString(1);
                    Assert.Equal(HashSha256(revisionJson), revisionHash);
                    Assert.Equal(insertedCatalogCodes[9], JsonNode.Parse(revisionJson)!["codigo"]!.GetValue<string>());
                    Assert.Equal(2, JsonNode.Parse(revisionJson)!["elementos"]!.AsArray().Count);
                }
                int elementCount = Convert.ToInt32(await ObtenerEscalarAsync(idempotency,
                    "SELECT COUNT(*) FROM RL_MR_ELEMENTOS_CATALOGO e JOIN RL_MR_CATALOGOS c ON c.CAT_ID=e.ELE_CATALOGO_ID WHERE c.CAT_CODIGO=:codigo AND e.ELE_ACTIVO=1",
                    new OracleParameter("codigo", insertedCatalogCodes[9])));
                Assert.Equal(2, elementCount);
                int headerCount = Convert.ToInt32(await ObtenerEscalarAsync(idempotency,
                    "SELECT COUNT(*) FROM RL_MR_CATALOGOS WHERE CAT_CODIGO=:codigo AND CAT_ACTIVO=1",
                    new OracleParameter("codigo", insertedCatalogCodes[9])));
                Assert.Equal(1, headerCount);
                int auditCount = Convert.ToInt32(await ObtenerEscalarAsync(idempotency,
                    "SELECT COUNT(*) FROM RL_AUDITORIA a JOIN RL_MR_CATALOGOS c ON a.AUD_REGISTRO_ID=TO_CHAR(c.CAT_ID) WHERE c.CAT_CODIGO=:codigo AND a.AUD_TABLA='RL_MR_CATALOGOS' AND a.AUD_ACCION='INSERT'",
                    new OracleParameter("codigo", insertedCatalogCodes[9])));
                Assert.Equal(1, auditCount);
                int legacyRows = Convert.ToInt32(await ObtenerEscalarAsync(idempotency,
                    "SELECT COUNT(*) FROM RL_MR_CATALOGOS WHERE CAT_CODIGO=:codigo",
                    new OracleParameter("codigo", legacyCode)));
                Assert.Equal(0, legacyRows);
            }

            long version9b = await repository.CrearBorradorFormularioAsync(family9, "TMR_FORM9B_" + suffix, emptyDraft, 1);
            targetVersions.Add(version9b);
            VersionFormularioDto read9b = (await repository.ObtenerVersionFormularioAsync(version9b))!;
            JsonArray catalogs9b = JsonNode.Parse(read9b.VerJson)!["catalogos"]!.AsArray();
            Assert.Equal(14, catalogs9b.Count);
            JsonObject catalog10v2 = Assert.Single(catalogs9b.Where(c => c!["codigo"]!.GetValue<string>() == insertedCatalogCodes[9]))!.AsObject();
            Assert.Equal(2, catalog10v2["elementos"]!.AsArray().Count);
            Assert.Equal("Opción dos", catalog10v2["elementos"]![1]!["valor"]!.GetValue<string>());
            Assert.Contains(catalogs9b, c => c!["codigo"]!.GetValue<string>() == insertedCatalogCodes[11]);
            Assert.Contains(catalogs9b, c => c!["codigo"]!.GetValue<string>() == insertedCatalogCodes[13]);
            Assert.DoesNotContain(catalogs9b, c => c!["codigo"]!.GetValue<string>() == legacyCode);

            long family10 = await CrearFamiliaSinteticaAsync("TMR_CAT10F_" + suffix);
            targetFamilies.Add(family10);
            long version10 = await repository.CrearBorradorFormularioAsync(family10, "TMR_FORM10_" + suffix, emptyDraft, 1);
            targetVersions.Add(version10);
            VersionFormularioDto read10 = (await repository.ObtenerVersionFormularioAsync(version10))!;
            Assert.Equal(14, JsonNode.Parse(read10.VerJson)!["catalogos"]!.AsArray().Count);
            Assert.Contains(JsonNode.Parse(read10.VerJson)!["catalogos"]!.AsArray(), c => c!["codigo"]!.GetValue<string>() == insertedCatalogCodes[9]);
            Assert.Contains(JsonNode.Parse(read10.VerJson)!["catalogos"]!.AsArray(), c => c!["codigo"]!.GetValue<string>() == insertedCatalogCodes[11]);
            Assert.Contains(JsonNode.Parse(read10.VerJson)!["catalogos"]!.AsArray(), c => c!["codigo"]!.GetValue<string>() == insertedCatalogCodes[13]);
            Assert.DoesNotContain(JsonNode.Parse(read10.VerJson)!["catalogos"]!.AsArray(), c => c!["codigo"]!.GetValue<string>() == legacyCode);

            string withEleven = AgregarCatalogoEnMapaAnidado(read10.VerJson, insertedCatalogCodes[10]);
            Assert.Equal(15, JsonNode.Parse(withEleven)!["definicionFormulario"]!["catalogos"]!.AsObject().Count);
            Assert.True(await repository.ActualizarBorradorFormularioAsync(version10, withEleven, HashSha256(withEleven), 1));
            long version10b = await repository.CrearBorradorFormularioAsync(family10, "TMR_FORM10B_" + suffix, emptyDraft, 1);
            targetVersions.Add(version10b);
            VersionFormularioDto read10b = (await repository.ObtenerVersionFormularioAsync(version10b))!;
            JsonArray catalogs10b = JsonNode.Parse(read10b.VerJson)!["catalogos"]!.AsArray();
            Assert.Equal(15, catalogs10b.Count);
            JsonObject catalog11v3 = Assert.Single(catalogs10b.Where(c => c!["codigo"]!.GetValue<string>() == insertedCatalogCodes[10]))!.AsObject();
            Assert.Equal(2, catalog11v3["elementos"]!.AsArray().Count);
            long family11 = await CrearFamiliaSinteticaAsync("TMR_CAT11F_" + suffix);
            targetFamilies.Add(family11);
            long version11 = await repository.CrearBorradorFormularioAsync(family11, "TMR_FORM11_" + suffix, emptyDraft, 1);
            targetVersions.Add(version11);
            VersionFormularioDto read11 = (await repository.ObtenerVersionFormularioAsync(version11))!;
            Assert.Equal(15, JsonNode.Parse(read11.VerJson)!["catalogos"]!.AsArray().Count);
            Assert.Contains(JsonNode.Parse(read11.VerJson)!["catalogos"]!.AsArray(), c => c!["codigo"]!.GetValue<string>() == insertedCatalogCodes[10]);
            // Read both historical versions again from Oracle after later
            // catalog growth; neither is reconstructed from an earlier DTO.
            VersionFormularioDto read9AfterGrowth = (await repository.ObtenerVersionFormularioAsync(version9))!;
            VersionFormularioDto control9AfterGrowth = (await repository.ObtenerVersionFormularioAsync(version9Control))!;
            JsonObject read9Catalogs = JsonNode.Parse(read9AfterGrowth.VerJson)!["definicionFormulario"]!["catalogos"]!.AsObject();
            Assert.Contains(read9Catalogs, item => item.Key == insertedCatalogCodes[9]);
            Assert.Equal(HashSha256(control9AfterGrowth.VerJson), control9AfterGrowth.VerHash);
            Assert.Equal(9, JsonNode.Parse(control9AfterGrowth.VerJson)!["catalogos"]!.AsArray().Count);
            Assert.Equal(0, JsonNode.Parse(control9AfterGrowth.VerJson)!["catalogos"]!.AsArray().Count(c => c!["codigo"]!.GetValue<string>() == insertedCatalogCodes[9]));
        }
        finally
        {
            await using OracleConnection cleanup = CrearConexion();
            await cleanup.OpenAsync();
            if (catalogPrecheckPassed)
            {
                // Resolve only codes generated by this invocation, then clean
                // by the exact physical identities. The uniqueness precheck
                // ensures an interrupted post-commit assertion cannot orphan
                // or accidentally remove another fixture's catalog.
                foreach (string code in insertedCatalogCodes)
                {
                    object? id = await ObtenerEscalarAsync(cleanup,
                        "SELECT CAT_ID FROM RL_MR_CATALOGOS WHERE CAT_CODIGO=:codigo",
                        new OracleParameter("codigo", code));
                    if (id is not null && id != DBNull.Value)
                        syntheticCatalogIds.Add(Convert.ToInt64(id));
                }
            }
            foreach (long versionId in targetVersions.Append(sourceVersionId).Where(id => id > 0))
                await EjecutarAsync(cleanup, "DELETE FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_VERSIONES_FORMULARIO' AND AUD_REGISTRO_ID=:id", new OracleParameter("id", versionId.ToString()));
            foreach (long versionId in targetVersions.Append(sourceVersionId).Where(id => id > 0))
                await EjecutarAsync(cleanup, "DELETE FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=:id", new OracleParameter("id", versionId));
            foreach (long familyId in targetFamilies.Append(sourceFamilyId).Where(id => id > 0))
                await EjecutarAsync(cleanup, "DELETE FROM RL_MR_FAMILIAS_FORMULARIO WHERE FAM_ID=:id", new OracleParameter("id", familyId));
            foreach (long catalogoId in syntheticCatalogIds)
            {
                await EjecutarAsync(cleanup, "DELETE FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_CATALOGOS' AND AUD_REGISTRO_ID=:id", new OracleParameter("id", catalogoId.ToString()));
                await EjecutarAsync(cleanup, "DELETE FROM RL_MR_CATALOGOS_REVISIONES WHERE CREV_CATALOGO_ID=:id", new OracleParameter("id", catalogoId));
                await EjecutarAsync(cleanup, "DELETE FROM RL_MR_ELEMENTOS_CATALOGO WHERE ELE_CATALOGO_ID=:id", new OracleParameter("id", catalogoId));
                await EjecutarAsync(cleanup, "DELETE FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", new OracleParameter("id", catalogoId));
            }
        }
    }

    [MatricesOracleRequiredFact]
    [Trait("Category", "OracleIntegration")]
    public async Task CatalogoRetirado_ActualizaBibliotecaGlobalYElRetryExactoEsIdempotente()
    {
        await ValidarEntornoEjecucionAsync();
        string suffix = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        string code = "TMR_RETIRE_" + suffix;
        var families = new List<long>();
        var versions = new List<long>();
        long catalogId = 0;
        long formulaId = 0, formulaVersionId = 0, formulaUsageId = 0;
        long evaluationId = 0, riskId = 0;
        long formulaUserId = 0;
        try
        {
            var db = new OracleDbContext(_connectionString!);
            var auditRepository = new AuditoriaRepository(db, new HttpContextAccessor());
            var repository = new MatricesRiesgosRepository(db, auditRepository);
            var calculationRepository = new CalculoConfiguracionRepository(db, auditRepository);
            const string emptyDraft = "{\"secciones\":[{\"campos\":[{\"campoCanonicoId\":3,\"clave\":\"area\",\"etiqueta\":\"Área\",\"tipo\":\"texto\"},{\"campoCanonicoId\":14,\"clave\":\"dueno\",\"etiqueta\":\"Dueño\",\"tipo\":\"texto\"}]}],\"catalogos\":[]}";

            long familyA = await CrearFamiliaSinteticaAsync("TMR_RETIRE_A_" + suffix);
            families.Add(familyA);
            long versionA = await repository.CrearBorradorFormularioAsync(familyA, "TMR_RETIRE_FORM_A_" + suffix, emptyDraft, 1);
            versions.Add(versionA);
            VersionFormularioDto initial = (await repository.ObtenerVersionFormularioAsync(versionA))!;
            string withCatalog = AgregarCatalogo(initial.VerJson, code);
            Assert.True(await repository.ActualizarBorradorFormularioAsync(versionA, withCatalog,
                HashSha256(withCatalog), initial.VerHash, Array.Empty<BajaCatalogoBorradorDto>(), 1));

            long familyB = await CrearFamiliaSinteticaAsync("TMR_RETIRE_B_" + suffix);
            families.Add(familyB);
            long versionB = await repository.CrearBorradorFormularioAsync(familyB, "TMR_RETIRE_FORM_B_" + suffix, emptyDraft, 1);
            versions.Add(versionB);
            VersionFormularioDto secondFamily = (await repository.ObtenerVersionFormularioAsync(versionB))!;
            Assert.Contains(JsonNode.Parse(secondFamily.VerJson)!["catalogos"]!.AsArray(), item =>
                string.Equals(item!["codigo"]!.GetValue<string>(), code, StringComparison.Ordinal));
            JsonObject secondFamilyCatalog = JsonNode.Parse(secondFamily.VerJson)!["catalogos"]!.AsArray().OfType<JsonObject>()
                .Single(item => string.Equals(item["codigo"]?.GetValue<string>(), code, StringComparison.OrdinalIgnoreCase));
            Assert.Equal("dynamic-growth", secondFamilyCatalog["extension"]!["fixture"]!.GetValue<string>());
            Assert.True((secondFamilyCatalog["metadatosOriginales"]?["catalogoId"]?.GetValue<long>() ?? 0) > 0);
            JsonObject associatedFamilyB = JsonNode.Parse(secondFamily.VerJson)!.AsObject();
            associatedFamilyB["secciones"]!.AsArray()[0]!["campos"]!.AsArray().Add(new JsonObject
            {
                ["clave"] = "campo_sintetico_catalogo_b",
                ["etiqueta"] = "Campo sintético asociado en otra familia",
                ["tipo"] = "selector-catalogo",
                ["codigoCatalogo"] = code
            });
            string associatedFamilyBJson = associatedFamilyB.ToJsonString();
            Assert.True(await repository.ActualizarBorradorFormularioAsync(versionB, associatedFamilyBJson,
                HashSha256(associatedFamilyBJson), secondFamily.VerHash, Array.Empty<BajaCatalogoBorradorDto>(), 1));
            VersionFormularioDto associatedFamilyBSaved = (await repository.ObtenerVersionFormularioAsync(versionB))!;

            JsonObject associatedRoot = JsonNode.Parse(withCatalog)!.AsObject();
            associatedRoot["secciones"]!.AsArray()[0]!["campos"]!.AsArray().Add(new JsonObject
            {
                ["clave"] = "campo_sintetico_catalogo",
                ["etiqueta"] = "Campo sintético asociado",
                ["tipo"] = "selector-catalogo",
                ["codigoCatalogo"] = code
            });
            string associatedJson = associatedRoot.ToJsonString();
            VersionFormularioDto catalogSaved = (await repository.ObtenerVersionFormularioAsync(versionA))!;
            Assert.True(await repository.ActualizarBorradorFormularioAsync(versionA, associatedJson,
                HashSha256(associatedJson), catalogSaved.VerHash, Array.Empty<BajaCatalogoBorradorDto>(), 1));

            int revision;
            string revisionHash;
            await using (OracleConnection read = CrearConexion())
            {
                await read.OpenAsync();
                await using var command = new OracleCommand(@"SELECT c.CAT_ID,r.CREV_VERSION,r.CREV_HASH
                    FROM RL_MR_CATALOGOS c JOIN RL_MR_CATALOGOS_REVISIONES r ON r.CREV_CATALOGO_ID=c.CAT_ID
                    WHERE c.CAT_CODIGO=:code AND r.CREV_VERSION=(SELECT MAX(r2.CREV_VERSION) FROM RL_MR_CATALOGOS_REVISIONES r2 WHERE r2.CREV_CATALOGO_ID=c.CAT_ID)", read);
                command.Parameters.Add(new OracleParameter("code", code));
                await using var reader = await command.ExecuteReaderAsync();
                Assert.True(await reader.ReadAsync());
                catalogId = reader.GetInt64(0);
                revision = reader.GetInt32(1);
                revisionHash = reader.GetString(2);
            }

            JsonObject savedA = JsonNode.Parse((await repository.ObtenerVersionFormularioAsync(versionA))!.VerJson)!.AsObject();
            JsonObject savedCatalogA = savedA["catalogos"]!.AsArray().OfType<JsonObject>()
                .Single(item => string.Equals(item["codigo"]?.GetValue<string>(), code, StringComparison.OrdinalIgnoreCase));
            JsonObject savedMetadataA = savedCatalogA["metadatosOriginales"]!.AsObject();
            Assert.Equal(catalogId, savedMetadataA["catalogoId"]!.GetValue<long>());
            Assert.Equal(revision, savedMetadataA["catalogoVersion"]!.GetValue<int>());
            Assert.Equal(revisionHash, savedMetadataA["catalogoHash"]!.GetValue<string>());
            await using (OracleConnection independentDraft = CrearConexion())
            {
                await independentDraft.OpenAsync();
                await using var command = new OracleCommand(
                    "SELECT VER_JSON,VER_HASH FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=:id", independentDraft);
                command.Parameters.Add(new OracleParameter("id", versionA));
                await using var reader = await command.ExecuteReaderAsync();
                Assert.True(await reader.ReadAsync());
                string persistedJson = reader.GetString(0);
                Assert.Equal(reader.GetString(1), HashSha256(persistedJson));
                JsonObject persistedRoot = JsonNode.Parse(persistedJson)!.AsObject();
                JsonObject persistedCatalog = persistedRoot["catalogos"]!.AsArray().OfType<JsonObject>()
                    .Single(item => string.Equals(item["codigo"]?.GetValue<string>(), code, StringComparison.OrdinalIgnoreCase));
                Assert.Equal(catalogId, persistedCatalog["metadatosOriginales"]!["catalogoId"]!.GetValue<long>());
            }

            JsonObject removedRoot = JsonNode.Parse(associatedJson)!.AsObject();
            JsonArray catalogs = removedRoot["catalogos"]!.AsArray();
            JsonNode catalogNode = Assert.Single(catalogs.Where(item => item!["codigo"]!.GetValue<string>() == code))!;
            catalogs.Remove(catalogNode);
            string removedJson = removedRoot.ToJsonString();
            VersionFormularioDto beforeRetire = (await repository.ObtenerVersionFormularioAsync(versionA))!;
            var intent = new BajaCatalogoBorradorDto { CatalogoId = catalogId, Codigo = code, Revision = revision, Hash = revisionHash };
            await Assert.ThrowsAsync<InvalidOperationException>(() => repository.ActualizarBorradorFormularioAsync(
                versionA, removedJson, HashSha256(removedJson), beforeRetire.VerHash, new[] { intent }, 1));
            await using (OracleConnection stillActive = CrearConexion())
            {
                await stillActive.OpenAsync();
                Assert.Equal(1, Convert.ToInt32(await ObtenerEscalarAsync(stillActive,
                    "SELECT CAT_ACTIVO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", new OracleParameter("id", catalogId))));
            }
            removedRoot["secciones"]!.AsArray()[0]!["campos"]!.AsArray().RemoveAt(2);
            removedJson = removedRoot.ToJsonString();
            await Assert.ThrowsAsync<InvalidOperationException>(() => repository.ActualizarBorradorFormularioAsync(
                versionA, removedJson, HashSha256(removedJson), beforeRetire.VerHash, new[] { intent }, 1));
            await using (OracleConnection stillReferenced = CrearConexion())
            {
                await stillReferenced.OpenAsync();
                Assert.Equal(1, Convert.ToInt32(await ObtenerEscalarAsync(stillReferenced,
                    "SELECT CAT_ACTIVO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", new OracleParameter("id", catalogId))));
            }
            JsonObject unbindFamilyB = JsonNode.Parse(associatedFamilyBJson)!.AsObject();
            unbindFamilyB["secciones"]!.AsArray()[0]!["campos"]!.AsArray().RemoveAt(2);
            string unboundFamilyBJson = unbindFamilyB.ToJsonString();
            Assert.True(await repository.ActualizarBorradorFormularioAsync(versionB, unboundFamilyBJson,
                HashSha256(unboundFamilyBJson), associatedFamilyBSaved.VerHash, Array.Empty<BajaCatalogoBorradorDto>(), 1));
            JsonObject originalFamilyBSnapshot = JsonNode.Parse(unboundFamilyBJson)!["catalogos"]!.AsArray().OfType<JsonObject>()
                .Single(item => string.Equals(item["codigo"]?.GetValue<string>(), code, StringComparison.OrdinalIgnoreCase));

            // Evaluations are immutable historical dependencies and must block
            // retirement without changing the draft hash or catalog state.
            await using (OracleConnection evaluationSeed = CrearConexion())
            {
                await evaluationSeed.OpenAsync();
                await using OracleTransaction transaction = evaluationSeed.BeginTransaction();
                long userId = await ObtenerUsuarioValidoAsync(evaluationSeed, transaction);
                riskId = await SiguienteSecuenciaAsync(evaluationSeed, transaction, "SEQ_RL_MR_RIESGOS");
                evaluationId = await SiguienteSecuenciaAsync(evaluationSeed, transaction, "SEQ_RL_MR_EVALUACIONES");
                await EjecutarAsync(evaluationSeed, transaction,
                    "INSERT INTO RL_MR_RIESGOS (RIE_ID,RIE_CODIGO,RIE_NOMBRE,RIE_ACTIVO,RIE_USR_CREACION) VALUES (:id,:code,'Fixture retiro',1,:userId)",
                    new OracleParameter("id", riskId), new OracleParameter("code", "TMR_RETIRE_RISK_" + suffix), new OracleParameter("userId", userId));
                await EjecutarAsync(evaluationSeed, transaction,
                    "INSERT INTO RL_MR_EVALUACIONES_RIESGO (EVA_ID,EVA_RIESGO_ID,EVA_VERSION_ID,EVA_DATOS_JSON,EVA_CALCULOS_JSON,EVA_USR_REGISTRO,EVA_VERSION_ROW,EVA_ACTIVO) VALUES (:id,:riskId,:versionId,'{}','{}',:userId,1,1)",
                    new OracleParameter("id", evaluationId), new OracleParameter("riskId", riskId),
                    new OracleParameter("versionId", versionA), new OracleParameter("userId", userId));
                await transaction.CommitAsync();
            }
            VersionFormularioDto beforeEvaluationBlockedRetire = (await repository.ObtenerVersionFormularioAsync(versionA))!;
            await Assert.ThrowsAsync<InvalidOperationException>(() => repository.ActualizarBorradorFormularioAsync(
                versionA, removedJson, HashSha256(removedJson), beforeEvaluationBlockedRetire.VerHash, new[] { intent }, 1));
            Assert.Equal(beforeEvaluationBlockedRetire.VerHash, (await repository.ObtenerVersionFormularioAsync(versionA))!.VerHash);
            await using (OracleConnection evaluationProtected = CrearConexion())
            {
                await evaluationProtected.OpenAsync();
                Assert.Equal(1, Convert.ToInt32(await ObtenerEscalarAsync(evaluationProtected,
                    "SELECT CAT_ACTIVO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", new OracleParameter("id", catalogId))));
                await EjecutarAsync(evaluationProtected, "DELETE FROM RL_MR_EVALUACIONES_RIESGO WHERE EVA_ID=:id", new OracleParameter("id", evaluationId));
                await EjecutarAsync(evaluationProtected, "DELETE FROM RL_MR_RIESGOS WHERE RIE_ID=:id", new OracleParameter("id", riskId));
            }
            evaluationId = riskId = 0;

            // A persisted formula usage in the field bound by the original draft
            // must protect the catalog, even when another family was unbound.
            await using (OracleConnection formulaSeed = CrearConexion())
            {
                await formulaSeed.OpenAsync();
                await using OracleTransaction transaction = formulaSeed.BeginTransaction();
                formulaUserId = await ObtenerUsuarioValidoAsync(formulaSeed, transaction);
                formulaId = await SiguienteSecuenciaAsync(formulaSeed, transaction, "SEQ_RL_MR_FORMULAS");
                formulaVersionId = await SiguienteSecuenciaAsync(formulaSeed, transaction, "SEQ_RL_MR_FORMULA_VERSIONES");
                await EjecutarAsync(formulaSeed, transaction,
                    "INSERT INTO RL_MR_FORMULAS (FOR_ID,FOR_CODIGO,FOR_NOMBRE,FOR_USR_CREACION) VALUES (:id,:code,'Fixture retiro',:userId)",
                    new OracleParameter("id", formulaId), new OracleParameter("code", "TMR_RETIRE_FORMULA_" + suffix), new OracleParameter("userId", formulaUserId));
                await EjecutarAsync(formulaSeed, transaction,
                    "INSERT INTO RL_MR_FORMULA_VERSIONES (FOV_ID,FOV_FORMULA_ID,FOV_VERSION,FOV_EXPRESION,FOV_TIPO_RESULTADO,FOV_ESTADO,FOV_HASH,FOV_USR_CREACION) VALUES (:id,:formulaId,1,'1','DECIMAL','PUBLISHED',:hash,:userId)",
                    new OracleParameter("id", formulaVersionId), new OracleParameter("formulaId", formulaId),
                    new OracleParameter("hash", HashSha256("1|DECIMAL")), new OracleParameter("userId", formulaUserId));
                await transaction.CommitAsync();
            }
            Assert.True(await calculationRepository.CrearFormulaUsoAsync(new CrearFormulaUsoDto
            {
                VersionFormularioId = versionA,
                CampoClave = "campo_sintetico_catalogo",
                FormulaVersionId = formulaVersionId
            }, formulaUserId, null));
            await using (OracleConnection formulaUsageRead = CrearConexion())
            {
                await formulaUsageRead.OpenAsync();
                formulaUsageId = Convert.ToInt64(await ObtenerEscalarAsync(formulaUsageRead,
                    "SELECT FUS_ID FROM RL_MR_FORMULA_USOS WHERE FUS_VERSION_FORMULARIO_ID=:versionId AND FUS_CAMPO_CLAVE=:fieldKey",
                    new OracleParameter("versionId", versionA), new OracleParameter("fieldKey", "campo_sintetico_catalogo")));
            }
            VersionFormularioDto beforeFormulaBlockedRetire = (await repository.ObtenerVersionFormularioAsync(versionA))!;
            await Assert.ThrowsAsync<InvalidOperationException>(() => repository.ActualizarBorradorFormularioAsync(
                versionA, removedJson, HashSha256(removedJson), beforeFormulaBlockedRetire.VerHash, new[] { intent }, 1));
            Assert.Equal(beforeFormulaBlockedRetire.VerHash, (await repository.ObtenerVersionFormularioAsync(versionA))!.VerHash);
            await using (OracleConnection formulaProtected = CrearConexion())
            {
                await formulaProtected.OpenAsync();
                Assert.Equal(1, Convert.ToInt32(await ObtenerEscalarAsync(formulaProtected,
                    "SELECT CAT_ACTIVO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", new OracleParameter("id", catalogId))));
                await EjecutarAsync(formulaProtected,
                    "DELETE FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_FORMULA_USOS' AND AUD_REGISTRO_ID=:id",
                    new OracleParameter("id", formulaUsageId.ToString(System.Globalization.CultureInfo.InvariantCulture)));
                await EjecutarAsync(formulaProtected, "DELETE FROM RL_MR_FORMULA_USOS WHERE FUS_ID=:id", new OracleParameter("id", formulaUsageId));
            }

            // Race a new persistent usage against retirement on independent
            // connections. Exactly one operation may commit: either retirement
            // observes and rejects the usage, or the resumed usage writer sees
            // that its field was removed and rejects without a ghost FUS row.
            static async Task<Exception?> CaptureAsync(Func<Task> operation)
            {
                try { await operation(); return null; }
                catch (Exception exception) { return exception; }
            }
            Task<Exception?> usageRace = CaptureAsync(async () =>
            {
                if (!await calculationRepository.CrearFormulaUsoAsync(new CrearFormulaUsoDto
                {
                    VersionFormularioId = versionA,
                    CampoClave = "campo_sintetico_catalogo",
                    FormulaVersionId = formulaVersionId
                }, formulaUserId, null))
                    throw new InvalidOperationException("La creación de la dependencia de fórmula devolvió false.");
            });
            Task<Exception?> retirementRace = CaptureAsync(async () =>
            {
                if (!await repository.ActualizarBorradorFormularioAsync(versionA, removedJson, HashSha256(removedJson),
                    beforeRetire.VerHash, new[] { intent }, 1))
                    throw new InvalidOperationException("El retiro del catálogo devolvió false.");
            });
            await Task.WhenAll(usageRace, retirementRace).WaitAsync(TimeSpan.FromSeconds(45));
            Exception? usageRaceError = await usageRace;
            Exception? retirementRaceError = await retirementRace;
            Assert.NotEqual(usageRaceError is null, retirementRaceError is null);
            if (usageRaceError is null)
            {
                Assert.IsType<InvalidOperationException>(retirementRaceError);
                await using OracleConnection usageWins = CrearConexion();
                await usageWins.OpenAsync();
                Assert.Equal(1, Convert.ToInt32(await ObtenerEscalarAsync(usageWins,
                    "SELECT CAT_ACTIVO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", new OracleParameter("id", catalogId))));
                Assert.Equal(1, Convert.ToInt32(await ObtenerEscalarAsync(usageWins,
                    "SELECT COUNT(*) FROM RL_MR_FORMULA_USOS WHERE FUS_VERSION_FORMULARIO_ID=:versionId AND FUS_CAMPO_CLAVE=:fieldKey",
                    new OracleParameter("versionId", versionA), new OracleParameter("fieldKey", "campo_sintetico_catalogo"))));
                formulaUsageId = Convert.ToInt64(await ObtenerEscalarAsync(usageWins,
                    "SELECT FUS_ID FROM RL_MR_FORMULA_USOS WHERE FUS_VERSION_FORMULARIO_ID=:versionId AND FUS_CAMPO_CLAVE=:fieldKey",
                    new OracleParameter("versionId", versionA), new OracleParameter("fieldKey", "campo_sintetico_catalogo")));
                await EjecutarAsync(usageWins,
                    "DELETE FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_FORMULA_USOS' AND AUD_REGISTRO_ID=:id",
                    new OracleParameter("id", formulaUsageId.ToString(System.Globalization.CultureInfo.InvariantCulture)));
                await EjecutarAsync(usageWins, "DELETE FROM RL_MR_FORMULA_USOS WHERE FUS_VERSION_FORMULARIO_ID=:versionId AND FUS_CAMPO_CLAVE=:fieldKey",
                    new OracleParameter("versionId", versionA), new OracleParameter("fieldKey", "campo_sintetico_catalogo"));
            }
            else
            {
                Assert.IsType<InvalidOperationException>(usageRaceError);
                Assert.Null(retirementRaceError);
                formulaUsageId = 0;
                await using OracleConnection retirementWins = CrearConexion();
                await retirementWins.OpenAsync();
                Assert.Equal(0, Convert.ToInt32(await ObtenerEscalarAsync(retirementWins,
                    "SELECT CAT_ACTIVO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", new OracleParameter("id", catalogId))));
                Assert.Equal(0, Convert.ToInt32(await ObtenerEscalarAsync(retirementWins,
                    "SELECT COUNT(*) FROM RL_MR_FORMULA_USOS WHERE FUS_VERSION_FORMULARIO_ID=:versionId AND FUS_CAMPO_CLAVE=:fieldKey",
                    new OracleParameter("versionId", versionA), new OracleParameter("fieldKey", "campo_sintetico_catalogo"))));
            }
            if (formulaUsageId > 0)
                await using (OracleConnection clearUsage = CrearConexion())
                {
                    await clearUsage.OpenAsync();
                    await EjecutarAsync(clearUsage, "DELETE FROM RL_MR_FORMULA_USOS WHERE FUS_ID=:id", new OracleParameter("id", formulaUsageId));
                }
            await using (OracleConnection clearFormula = CrearConexion())
            {
                await clearFormula.OpenAsync();
                await EjecutarAsync(clearFormula, "DELETE FROM RL_MR_FORMULA_VERSIONES WHERE FOV_ID=:id", new OracleParameter("id", formulaVersionId));
                await EjecutarAsync(clearFormula, "DELETE FROM RL_MR_FORMULAS WHERE FOR_ID=:id", new OracleParameter("id", formulaId));
            }
            formulaUsageId = formulaVersionId = formulaId = 0;

            if (usageRaceError is null)
                Assert.True(await repository.ActualizarBorradorFormularioAsync(versionA, removedJson, HashSha256(removedJson),
                    beforeRetire.VerHash, new[] { intent }, 1));
            else
                await using (OracleConnection alreadyRetired = CrearConexion())
                {
                    await alreadyRetired.OpenAsync();
                    Assert.Equal(0, Convert.ToInt32(await ObtenerEscalarAsync(alreadyRetired,
                        "SELECT CAT_ACTIVO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", new OracleParameter("id", catalogId))));
                }

            await using (OracleConnection independent = CrearConexion())
            {
                await independent.OpenAsync();
                Assert.Equal(0, Convert.ToInt32(await ObtenerEscalarAsync(independent,
                    "SELECT CAT_ACTIVO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", new OracleParameter("id", catalogId))));
                Assert.Equal(0, Convert.ToInt32(await ObtenerEscalarAsync(independent,
                    "SELECT COUNT(*) FROM RL_MR_ELEMENTOS_CATALOGO WHERE ELE_CATALOGO_ID=:id AND ELE_ACTIVO=1", new OracleParameter("id", catalogId))));
                Assert.Equal(1, Convert.ToInt32(await ObtenerEscalarAsync(independent,
                    "SELECT COUNT(*) FROM RL_MR_CATALOGOS_REVISIONES WHERE CREV_CATALOGO_ID=:id AND CREV_VERSION=:version AND CREV_HASH=:hash",
                    new OracleParameter("id", catalogId), new OracleParameter("version", revision), new OracleParameter("hash", revisionHash))));
                Assert.Equal(1, Convert.ToInt32(await ObtenerEscalarAsync(independent,
                    "SELECT COUNT(*) FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_CATALOGOS' AND AUD_REGISTRO_ID=:id AND DBMS_LOB.INSTR(AUD_DATOS_NVO,'CATALOG_RETIRED_FROM_DRAFT')>0",
                    new OracleParameter("id", catalogId.ToString(System.Globalization.CultureInfo.InvariantCulture)))));
            }

            VersionFormularioDto committed = (await repository.ObtenerVersionFormularioAsync(versionA))!;
            Assert.Equal(HashSha256(removedJson), committed.VerHash);
            Assert.NotEqual(beforeRetire.VerHash, committed.VerHash);
            Assert.True(await repository.ActualizarBorradorFormularioAsync(versionA, removedJson, HashSha256(removedJson),
                beforeRetire.VerHash, new[] { intent }, 1));
            Assert.Equal(committed.VerHash, (await repository.ObtenerVersionFormularioAsync(versionA))!.VerHash);

            long familyC = await CrearFamiliaSinteticaAsync("TMR_RETIRE_C_" + suffix);
            families.Add(familyC);
            long versionC = await repository.CrearBorradorFormularioAsync(familyC, "TMR_RETIRE_FORM_C_" + suffix, emptyDraft, 1);
            versions.Add(versionC);
            Assert.DoesNotContain(JsonNode.Parse((await repository.ObtenerVersionFormularioAsync(versionC))!.VerJson)!["catalogos"]!.AsArray(), item =>
                string.Equals(item!["codigo"]!.GetValue<string>(), code, StringComparison.Ordinal));
            JsonObject variantAttempt = JsonNode.Parse((await repository.ObtenerVersionFormularioAsync(versionC))!.VerJson)!.AsObject();
            variantAttempt["catalogos"]!.AsArray().Add(new JsonObject
            {
                ["codigo"] = code.ToLowerInvariant(),
                ["nombre"] = "Catálogo sintético retirado",
                ["elementos"] = new JsonArray(new JsonObject
                {
                    ["codigo"] = "A", ["valor"] = "No debe reactivarse", ["orden"] = 1, ["activo"] = true
                })
            });
            string variantJson = variantAttempt.ToJsonString();
            VersionFormularioDto beforeVariantAttempt = (await repository.ObtenerVersionFormularioAsync(versionC))!;
            await Assert.ThrowsAsync<InvalidOperationException>(() => repository.ActualizarBorradorFormularioAsync(
                versionC, variantJson, HashSha256(variantJson), beforeVariantAttempt.VerHash,
                Array.Empty<BajaCatalogoBorradorDto>(), 1));
            Assert.Equal(beforeVariantAttempt.VerHash,
                (await repository.ObtenerVersionFormularioAsync(versionC))!.VerHash);
            await using (OracleConnection verifyReservedIdentity = CrearConexion())
            {
                await verifyReservedIdentity.OpenAsync();
                Assert.Equal(1, Convert.ToInt32(await ObtenerEscalarAsync(verifyReservedIdentity,
                    "SELECT COUNT(*) FROM RL_MR_CATALOGOS WHERE UPPER(TRIM(CAT_CODIGO))=UPPER(TRIM(:code))",
                    new OracleParameter("code", code))));
                Assert.Equal(0, Convert.ToInt32(await ObtenerEscalarAsync(verifyReservedIdentity,
                    "SELECT COUNT(*) FROM RL_MR_CATALOGOS WHERE UPPER(TRIM(CAT_CODIGO))=UPPER(TRIM(:code)) AND CAT_ACTIVO=1",
                    new OracleParameter("code", code))));
            }
            var catalogDb = new OracleDbContext(_connectionString!);
            var catalogRepository = new CatalogoRepository(catalogDb,
                new AuditoriaRepository(catalogDb, new HttpContextAccessor()));
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                catalogRepository.CrearCatalogoMatricesAsync("  " + code.ToLowerInvariant() + "  ",
                    "Intento de recrear catálogo retirado", null, 1));
            await using (OracleConnection verifyNoVariantRecreation = CrearConexion())
            {
                await verifyNoVariantRecreation.OpenAsync();
                Assert.Equal(1, Convert.ToInt32(await ObtenerEscalarAsync(verifyNoVariantRecreation,
                    "SELECT COUNT(*) FROM RL_MR_CATALOGOS WHERE UPPER(TRIM(CAT_CODIGO))=UPPER(TRIM(:code))",
                    new OracleParameter("code", code))));
            }
            long cloneId = await repository.ClonarVersionFormularioAsync(versionB, 1);
            versions.Add(cloneId);
            string cloneJson = (await repository.ObtenerVersionFormularioAsync(cloneId))!.VerJson;
            JsonObject clonedSnapshot = JsonNode.Parse(cloneJson)!["catalogos"]!.AsArray().OfType<JsonObject>()
                .Single(item => string.Equals(item["codigo"]?.GetValue<string>(), code, StringComparison.OrdinalIgnoreCase));
            Assert.True(JsonNode.DeepEquals(originalFamilyBSnapshot, clonedSnapshot),
                "La clonación exacta debe preservar el snapshot, aunque el catálogo esté retirado globalmente.");

            JsonObject staleRoot = JsonNode.Parse(removedJson)!.AsObject();
            staleRoot["residualStaleWrite"] = true;
            string staleDifferentJson = staleRoot.ToJsonString();
            Assert.NotEqual(removedJson, staleDifferentJson);
            Assert.NotEqual(committed.VerHash, HashSha256(staleDifferentJson));
            await Assert.ThrowsAsync<InvalidOperationException>(() => repository.ActualizarBorradorFormularioAsync(
                versionA, staleDifferentJson, HashSha256(staleDifferentJson), beforeRetire.VerHash, Array.Empty<BajaCatalogoBorradorDto>(), 1));
            Assert.Equal(committed.VerHash, (await repository.ObtenerVersionFormularioAsync(versionA))!.VerHash);
        }
        finally
        {
            await using OracleConnection cleanup = CrearConexion();
            await cleanup.OpenAsync();
            if (evaluationId > 0)
                await EjecutarAsync(cleanup, "DELETE FROM RL_MR_EVALUACIONES_RIESGO WHERE EVA_ID=:id", new OracleParameter("id", evaluationId));
            if (riskId > 0)
                await EjecutarAsync(cleanup, "DELETE FROM RL_MR_RIESGOS WHERE RIE_ID=:id", new OracleParameter("id", riskId));
            if (formulaUsageId > 0)
            {
                await EjecutarAsync(cleanup, "DELETE FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_FORMULA_USOS' AND AUD_REGISTRO_ID=:id",
                    new OracleParameter("id", formulaUsageId.ToString(System.Globalization.CultureInfo.InvariantCulture)));
                await EjecutarAsync(cleanup, "DELETE FROM RL_MR_FORMULA_USOS WHERE FUS_ID=:id", new OracleParameter("id", formulaUsageId));
            }
            if (formulaVersionId > 0)
                await EjecutarAsync(cleanup, "DELETE FROM RL_MR_FORMULA_VERSIONES WHERE FOV_ID=:id", new OracleParameter("id", formulaVersionId));
            if (formulaId > 0)
                await EjecutarAsync(cleanup, "DELETE FROM RL_MR_FORMULAS WHERE FOR_ID=:id", new OracleParameter("id", formulaId));
            foreach (long version in versions)
            {
                await EjecutarAsync(cleanup, "DELETE FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_VERSIONES_FORMULARIO' AND AUD_REGISTRO_ID=:id", new OracleParameter("id", version.ToString()));
                await EjecutarAsync(cleanup, "DELETE FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=:id", new OracleParameter("id", version));
            }
            foreach (long family in families)
                await EjecutarAsync(cleanup, "DELETE FROM RL_MR_FAMILIAS_FORMULARIO WHERE FAM_ID=:id", new OracleParameter("id", family));
            if (catalogId > 0)
            {
                await EjecutarAsync(cleanup, "DELETE FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_CATALOGOS' AND AUD_REGISTRO_ID=:id", new OracleParameter("id", catalogId.ToString(System.Globalization.CultureInfo.InvariantCulture)));
                await EjecutarAsync(cleanup, "DELETE FROM RL_MR_CATALOGOS_REVISIONES WHERE CREV_CATALOGO_ID=:id", new OracleParameter("id", catalogId));
                await EjecutarAsync(cleanup, "DELETE FROM RL_MR_ELEMENTOS_CATALOGO WHERE ELE_CATALOGO_ID=:id", new OracleParameter("id", catalogId));
                await EjecutarAsync(cleanup, "DELETE FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", new OracleParameter("id", catalogId));
            }
        }
    }

    [MatricesOracleRequiredFact]
    [Trait("Category", "OracleIntegration")]
    public async Task BibliotecaGlobal_CreceIncrementalmenteEntreFamiliasYSobreviveNuevoRepositorio()
    {
        await ValidarEntornoEjecucionAsync();
        string suffix = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        string[] codes = Enumerable.Range(1, 13).Select(i => $"TMR_GROW_{suffix}_{i:D2}").ToArray();
        var families = new List<long>();
        var versions = new List<long>();
        var catalogIds = new HashSet<long>();
        int baselineActiveCatalogCount;
        await using (OracleConnection precheck = CrearConexion())
        {
            await precheck.OpenAsync();
            Assert.Equal(0, Convert.ToInt32(await ObtenerEscalarAsync(precheck,
                "SELECT COUNT(*) FROM RL_MR_CATALOGOS WHERE CAT_CODIGO LIKE :prefix",
                new OracleParameter("prefix", $"TMR_GROW_{suffix}_%"))));
            baselineActiveCatalogCount = Convert.ToInt32(await ObtenerEscalarAsync(precheck,
                "SELECT COUNT(*) FROM RL_MR_CATALOGOS WHERE CAT_ACTIVO=1"));
        }

        try
        {
            var db = new OracleDbContext(_connectionString!);
            var repository = new MatricesRiesgosRepository(db, new AuditoriaRepository(db, new HttpContextAccessor()));
            const string emptyDraft = "{\"secciones\":[{\"campos\":[{\"campoCanonicoId\":3,\"clave\":\"area\",\"etiqueta\":\"Área\",\"tipo\":\"texto\"},{\"campoCanonicoId\":14,\"clave\":\"dueno\",\"etiqueta\":\"Dueño\",\"tipo\":\"texto\"}]}],\"catalogos\":[]}";

            long familyA = await CrearFamiliaSinteticaAsync("TMR_GROW_A_" + suffix);
            families.Add(familyA);
            long versionA = await repository.CrearBorradorFormularioAsync(familyA, "TMR_GROW_FORM_A_" + suffix, emptyDraft, 1);
            versions.Add(versionA);
            VersionFormularioDto draftA = (await repository.ObtenerVersionFormularioAsync(versionA))!;
            string eleven = draftA.VerJson;
            for (int i = 0; i < 11; i++) eleven = AgregarCatalogo(eleven, codes[i]);
            Assert.True(await repository.ActualizarBorradorFormularioAsync(versionA, eleven, HashSha256(eleven), 1));
            await VerificarBibliotecaFisicaAsync(codes.Take(11).ToArray());

            long familyB = await CrearFamiliaSinteticaAsync("TMR_GROW_B_" + suffix);
            families.Add(familyB);
            long versionB = await repository.CrearBorradorFormularioAsync(familyB, "TMR_GROW_FORM_B_" + suffix, emptyDraft, 1);
            versions.Add(versionB);
            VersionFormularioDto draftB = (await repository.ObtenerVersionFormularioAsync(versionB))!;
            Assert.Equal(baselineActiveCatalogCount + 11, JsonNode.Parse(draftB.VerJson)!["catalogos"]!.AsArray().Count);
            string twelve = AgregarCatalogo(draftB.VerJson, codes[11]);
            Assert.True(await repository.ActualizarBorradorFormularioAsync(versionB, twelve, HashSha256(twelve), 1));
            await VerificarBibliotecaFisicaAsync(codes.Take(12).ToArray());

            // Re-instantiating the repository and opening new connections is the
            // persistence boundary used by the API after a process restart.
            repository = new MatricesRiesgosRepository(db, new AuditoriaRepository(db, new HttpContextAccessor()));
            long familyC = await CrearFamiliaSinteticaAsync("TMR_GROW_C_" + suffix);
            families.Add(familyC);
            long versionC = await repository.CrearBorradorFormularioAsync(familyC, "TMR_GROW_FORM_C_" + suffix, emptyDraft, 1);
            versions.Add(versionC);
            VersionFormularioDto draftC = (await repository.ObtenerVersionFormularioAsync(versionC))!;
            Assert.Equal(baselineActiveCatalogCount + 12, JsonNode.Parse(draftC.VerJson)!["catalogos"]!.AsArray().Count);
            string thirteen = AgregarCatalogo(draftC.VerJson, codes[12]);
            Assert.True(await repository.ActualizarBorradorFormularioAsync(versionC, thirteen, HashSha256(thirteen), 1));
            await VerificarBibliotecaFisicaAsync(codes);

            long familyD = await CrearFamiliaSinteticaAsync("TMR_GROW_D_" + suffix);
            families.Add(familyD);
            long versionD = await repository.CrearBorradorFormularioAsync(familyD, "TMR_GROW_FORM_D_" + suffix, emptyDraft, 1);
            versions.Add(versionD);
            VersionFormularioDto draftD = (await repository.ObtenerVersionFormularioAsync(versionD))!;
            Assert.Equal(baselineActiveCatalogCount + 13, JsonNode.Parse(draftD.VerJson)!["catalogos"]!.AsArray().Count);
            Assert.All(codes, code => Assert.Contains(JsonNode.Parse(draftD.VerJson)!["catalogos"]!.AsArray(),
                catalog => string.Equals(catalog!["codigo"]!.GetValue<string>(), code, StringComparison.Ordinal)));

            async Task VerificarBibliotecaFisicaAsync(string[] expectedCodes)
            {
                await using OracleConnection verify = CrearConexion();
                await verify.OpenAsync();
                Assert.Equal(expectedCodes.Length, Convert.ToInt32(await ObtenerEscalarAsync(verify,
                    "SELECT COUNT(*) FROM RL_MR_CATALOGOS WHERE CAT_CODIGO LIKE :prefix AND CAT_ACTIVO=1",
                    new OracleParameter("prefix", $"TMR_GROW_{suffix}_%"))));
                foreach (string code in expectedCodes)
                {
                    long id;
                    int revision;
                    string storedHash;
                    string snapshot;
                    int activeElements;
                    await using (var cmd = new OracleCommand(@"SELECT c.CAT_ID,r.CREV_VERSION,r.CREV_HASH,r.CREV_SNAPSHOT_JSON,
                            (SELECT COUNT(*) FROM RL_MR_ELEMENTOS_CATALOGO e WHERE e.ELE_CATALOGO_ID=c.CAT_ID AND e.ELE_ACTIVO=1)
                        FROM RL_MR_CATALOGOS c JOIN RL_MR_CATALOGOS_REVISIONES r ON r.CREV_CATALOGO_ID=c.CAT_ID
                        WHERE c.CAT_CODIGO=:code AND r.CREV_VERSION=(SELECT MAX(r2.CREV_VERSION) FROM RL_MR_CATALOGOS_REVISIONES r2 WHERE r2.CREV_CATALOGO_ID=c.CAT_ID)", verify))
                    {
                        cmd.Parameters.Add(new OracleParameter("code", code));
                        await using OracleDataReader reader = await cmd.ExecuteReaderAsync();
                        Assert.True(await reader.ReadAsync());
                        id = reader.GetInt64(0);
                        revision = reader.GetInt32(1);
                        storedHash = reader.GetString(2);
                        snapshot = reader.GetString(3);
                        activeElements = reader.GetInt32(4);
                    }
                    catalogIds.Add(id);
                    Assert.Equal(1, revision);
                    Assert.Equal(HashSha256(snapshot), storedHash);
                    Assert.Equal(2, activeElements);
                    Assert.Equal(1, Convert.ToInt32(await ObtenerEscalarAsync(verify,
                        "SELECT COUNT(*) FROM RL_MR_CATALOGOS c JOIN RL_AUDITORIA a ON a.AUD_REGISTRO_ID=TO_CHAR(c.CAT_ID) WHERE c.CAT_CODIGO=:code AND a.AUD_TABLA='RL_MR_CATALOGOS' AND a.AUD_ACCION='INSERT' AND DBMS_LOB.INSTR(a.AUD_DATOS_NVO,'CATALOG_CREATED_FROM_DRAFT')>0",
                        new OracleParameter("code", code))));
                }
            }
        }
        finally
        {
            await using OracleConnection cleanup = CrearConexion();
            await cleanup.OpenAsync();
            foreach (string code in codes)
            {
                object? id = await ObtenerEscalarAsync(cleanup, "SELECT CAT_ID FROM RL_MR_CATALOGOS WHERE CAT_CODIGO=:code", new OracleParameter("code", code));
                if (id is not null && id != DBNull.Value) catalogIds.Add(Convert.ToInt64(id));
            }
            foreach (long version in versions)
            {
                await EjecutarAsync(cleanup, "DELETE FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_VERSIONES_FORMULARIO' AND AUD_REGISTRO_ID=:id", new OracleParameter("id", version.ToString()));
                await EjecutarAsync(cleanup, "DELETE FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=:id", new OracleParameter("id", version));
            }
            foreach (long family in families)
                await EjecutarAsync(cleanup, "DELETE FROM RL_MR_FAMILIAS_FORMULARIO WHERE FAM_ID=:id", new OracleParameter("id", family));
            foreach (long catalog in catalogIds)
            {
                await EjecutarAsync(cleanup, "DELETE FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_CATALOGOS' AND AUD_REGISTRO_ID=:id", new OracleParameter("id", catalog.ToString()));
                await EjecutarAsync(cleanup, "DELETE FROM RL_MR_CATALOGOS_REVISIONES WHERE CREV_CATALOGO_ID=:id", new OracleParameter("id", catalog));
                await EjecutarAsync(cleanup, "DELETE FROM RL_MR_ELEMENTOS_CATALOGO WHERE ELE_CATALOGO_ID=:id", new OracleParameter("id", catalog));
                await EjecutarAsync(cleanup, "DELETE FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", new OracleParameter("id", catalog));
            }
        }
    }

    [MatricesOracleRequiredFact]
    [Trait("Category", "OracleIntegration")]
    public async Task CicloCompleto_Commit_PersisteFamiliaVersionRiesgoEvaluacionProyeccionFlujoEvidenciaVinculoYAuditoria()
    {
        await ValidarEntornoEjecucionAsync();

        DatosCiclo datos = await CrearCicloConfirmadoAsync("COMMIT");
        try
        {
            var db = new OracleDbContext(_connectionString!);
            var auditoria = new AuditoriaRepository(db, new HttpContextAccessor());
            var repository = new MatricesRiesgosRepository(db, auditoria);

            bool vinculado = await repository.VincularEvidenciaAsync(
                new VincularEvidenciaDto
                {
                    EvidenciaId = datos.EvidenciaId,
                    TipoEntidad = TipoEntidadEvidencia.Evaluacion,
                    EntidadId = datos.EvaluacionId
                },
                datos.UsuarioId,
                "127.0.0.1");

            Assert.True(vinculado);

            await using OracleConnection conn = CrearConexion();
            await conn.OpenAsync();

            Assert.Equal(1, await ContarPorIdAsync(conn, "RL_MR_FAMILIAS_FORMULARIO", "FAM_ID", datos.FamiliaId));
            Assert.Equal(1, await ContarPorIdAsync(conn, "RL_MR_VERSIONES_FORMULARIO", "VER_ID", datos.VersionId));
            Assert.Equal(1, await ContarPorIdAsync(conn, "RL_MR_RIESGOS", "RIE_ID", datos.RiesgoId));
            Assert.Equal(1, await ContarPorIdAsync(conn, "RL_MR_EVALUACIONES_RIESGO", "EVA_ID", datos.EvaluacionId));
            Assert.Equal(1, await ContarPorIdAsync(conn, "RL_MR_PROYECCIONES_EVALUACION", "PROY_ID", datos.ProyeccionId));
            Assert.Equal(1, await ContarPorIdAsync(conn, "RL_MR_FLUJOS_EVALUACION", "FLU_ID", datos.FlujoId));
            Assert.Equal(1, await ContarPorIdAsync(conn, "RL_MR_EVIDENCIAS", "EVI_ID", datos.EvidenciaId));

            long vinculoId = await ObtenerVinculoIdAsync(conn, datos);
            Assert.True(vinculoId > 0);
            Assert.Equal(1, await ContarAuditoriaAsync(conn, vinculoId));
        }
        finally
        {
            await LimpiarCicloAsync(datos);
        }
    }

    [MatricesOracleRequiredFact]
    [Trait("Category", "OracleIntegration")]
    public async Task CicloCompleto_Rollback_NoPersisteRegistrosBase()
    {
        await ValidarEntornoEjecucionAsync();

        await using OracleConnection conn = CrearConexion();
        await conn.OpenAsync();
        await using OracleTransaction transaction = conn.BeginTransaction();

        DatosCiclo datos = await InsertarCicloAsync(conn, transaction, "ROLLBACK_BASE");
        await transaction.RollbackAsync();

        Assert.Equal(0, await ContarPorIdAsync(conn, "RL_MR_FAMILIAS_FORMULARIO", "FAM_ID", datos.FamiliaId));
        Assert.Equal(0, await ContarPorIdAsync(conn, "RL_MR_VERSIONES_FORMULARIO", "VER_ID", datos.VersionId));
        Assert.Equal(0, await ContarPorIdAsync(conn, "RL_MR_RIESGOS", "RIE_ID", datos.RiesgoId));
        Assert.Equal(0, await ContarPorIdAsync(conn, "RL_MR_EVALUACIONES_RIESGO", "EVA_ID", datos.EvaluacionId));
        Assert.Equal(0, await ContarPorIdAsync(conn, "RL_MR_PROYECCIONES_EVALUACION", "PROY_ID", datos.ProyeccionId));
        Assert.Equal(0, await ContarPorIdAsync(conn, "RL_MR_FLUJOS_EVALUACION", "FLU_ID", datos.FlujoId));
        Assert.Equal(0, await ContarPorIdAsync(conn, "RL_MR_EVIDENCIAS", "EVI_ID", datos.EvidenciaId));
    }

    [MatricesOracleRequiredFact]
    [Trait("Category", "OracleIntegration")]
    public async Task Vigencia_ArchivadaBloqueaAmbosSentidos_YSolicitudRepetidaNoReescribeFechaHistorica()
    {
        await ValidarEntornoEjecucionAsync();

        long familiaId;
        long versionId;
        await using (OracleConnection seed = CrearConexion())
        {
            await seed.OpenAsync();
            await using OracleTransaction transaction = seed.BeginTransaction();
            familiaId = await SiguienteSecuenciaAsync(seed, transaction, "SEQ_RL_MR_FAMILIAS");
            versionId = await SiguienteSecuenciaAsync(seed, transaction, "SEQ_RL_MR_VERSIONES");
            string suffix = Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
            await EjecutarAsync(seed, transaction,
                "INSERT INTO RL_MR_FAMILIAS_FORMULARIO (FAM_ID,FAM_CODIGO,FAM_NOMBRE,FAM_ACTIVO,FAM_ARCHIVADA,FAM_FECHA_CREACION) VALUES (:id,:codigo,:nombre,1,0,SYSDATE)",
                new OracleParameter("id", familiaId),
                new OracleParameter("codigo", PrefijoPrueba + suffix),
                new OracleParameter("nombre", "Familia H01 " + suffix));
            await EjecutarAsync(seed, transaction,
                "INSERT INTO RL_MR_VERSIONES_FORMULARIO (VER_ID,VER_FAMILIA_ID,VER_CODIGO,VER_VERSION,VER_JSON,VER_HASH,VER_ESTADO,VER_VIGENTE,VER_FECHA_INICIO,VER_FECHA_FIN,VER_FECHA_CREACION,VER_USR_CREACION) VALUES (:id,:familia,:codigo,1,:json,:hash,'PUBLISHED',1,SYSDATE,NULL,SYSDATE,1)",
                new OracleParameter("id", versionId),
                new OracleParameter("familia", familiaId),
                new OracleParameter("codigo", "H01_" + suffix),
                CrearClob("json", "{\"sections\":[]}"),
                new OracleParameter("hash", suffix.PadRight(64, '0')));
            await transaction.CommitAsync();
        }

        try
        {
            IAuditoriaRepository auditoria = InterfaceStub.Create<IAuditoriaRepository>(out InterfaceStub auditoriaStub);
            auditoriaStub.On("RegistrarAsync", _ => Task.CompletedTask);
            var repository = new MatricesRiesgosRepository(
                new OracleDbContext(_connectionString!),
                auditoria);

            Assert.True(await repository.CambiarEstadoVigenciaFormularioAsync(versionId, false, 1));
            await using OracleConnection verify = CrearConexion();
            await verify.OpenAsync();
            DateTime firstEndDate = Convert.ToDateTime(await ObtenerEscalarAsync(verify,
                "SELECT VER_FECHA_FIN FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=:id",
                new OracleParameter("id", versionId)));

            Assert.True(await repository.CambiarEstadoVigenciaFormularioAsync(versionId, false, 1));
            DateTime repeatedEndDate = Convert.ToDateTime(await ObtenerEscalarAsync(verify,
                "SELECT VER_FECHA_FIN FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=:id",
                new OracleParameter("id", versionId)));
            Assert.Equal(firstEndDate, repeatedEndDate);

            await EjecutarAsync(verify,
                "UPDATE RL_MR_FAMILIAS_FORMULARIO SET FAM_ARCHIVADA=1 WHERE FAM_ID=:id",
                new OracleParameter("id", familiaId));
            Assert.False(await repository.CambiarEstadoVigenciaFormularioAsync(versionId, true, 1));
            Assert.False(await repository.CambiarEstadoVigenciaFormularioAsync(versionId, false, 1));
        }
        finally
        {
            await using OracleConnection cleanup = CrearConexion();
            await cleanup.OpenAsync();
            await EjecutarAsync(cleanup, "DELETE FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=:id", new OracleParameter("id", versionId));
            await EjecutarAsync(cleanup, "DELETE FROM RL_MR_FAMILIAS_FORMULARIO WHERE FAM_ID=:id", new OracleParameter("id", familiaId));
        }
    }

    [MatricesOracleRequiredFact]
    [Trait("Category", "OracleIntegration")]
    public async Task VersionLifecycle_AuditaPublicacionActivacionDesactivacionYReemplazoEnLaMismaTransaccion()
    {
        await ValidarEntornoEjecucionAsync();

        long familiaId;
        long versionActualId;
        long versionBorradorId;
        long usuarioId;
        string codigoFamilia;
        await using (OracleConnection seed = CrearConexion())
        {
            await seed.OpenAsync();
            await using OracleTransaction transaction = seed.BeginTransaction();
            familiaId = await SiguienteSecuenciaAsync(seed, transaction, "SEQ_RL_MR_FAMILIAS");
            versionActualId = await SiguienteSecuenciaAsync(seed, transaction, "SEQ_RL_MR_VERSIONES");
            versionBorradorId = await SiguienteSecuenciaAsync(seed, transaction, "SEQ_RL_MR_VERSIONES");
            usuarioId = await ObtenerUsuarioValidoAsync(seed, transaction);
            string suffix = Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
            codigoFamilia = PrefijoPrueba + "AUD_" + suffix;

            await EjecutarAsync(seed, transaction,
                "INSERT INTO RL_MR_FAMILIAS_FORMULARIO (FAM_ID,FAM_CODIGO,FAM_NOMBRE,FAM_ACTIVO,FAM_ARCHIVADA,FAM_FECHA_CREACION) VALUES (:id,:codigo,:nombre,1,0,SYSDATE)",
                new OracleParameter("id", familiaId),
                new OracleParameter("codigo", codigoFamilia),
                new OracleParameter("nombre", "Familia H05 " + suffix));
            await EjecutarAsync(seed, transaction,
                "INSERT INTO RL_MR_VERSIONES_FORMULARIO (VER_ID,VER_FAMILIA_ID,VER_CODIGO,VER_VERSION,VER_JSON,VER_HASH,VER_ESTADO,VER_VIGENTE,VER_FECHA_INICIO,VER_FECHA_CREACION,VER_USR_CREACION) VALUES (:id,:familia,:codigo,1,:json,:hash,'PUBLISHED',1,SYSDATE,SYSDATE,:usr)",
                new OracleParameter("id", versionActualId),
                new OracleParameter("familia", familiaId),
                new OracleParameter("codigo", "H05_CURRENT_" + suffix),
                CrearClob("json", "{\"sections\":[]}"),
                new OracleParameter("hash", ("CURRENT_" + suffix).PadRight(64, '0')),
                new OracleParameter("usr", usuarioId));
            await EjecutarAsync(seed, transaction,
                "INSERT INTO RL_MR_VERSIONES_FORMULARIO (VER_ID,VER_FAMILIA_ID,VER_CODIGO,VER_VERSION,VER_JSON,VER_HASH,VER_ESTADO,VER_VIGENTE,VER_FECHA_CREACION,VER_USR_CREACION) VALUES (:id,:familia,:codigo,2,:json,:hash,'DRAFT',0,SYSDATE,:usr)",
                new OracleParameter("id", versionBorradorId),
                new OracleParameter("familia", familiaId),
                new OracleParameter("codigo", "H05_DRAFT_" + suffix),
                CrearClob("json", "{\"sections\":[{\"id\":\"h05\"}]}"),
                new OracleParameter("hash", ("DRAFT_" + suffix).PadRight(64, '0')),
                new OracleParameter("usr", usuarioId));
            await transaction.CommitAsync();
        }

        try
        {
            var repository = new MatricesRiesgosRepository(
                new OracleDbContext(_connectionString!),
                new AuditoriaRepository(new OracleDbContext(_connectionString!), new HttpContextAccessor()));

            Assert.True(await repository.PublicarVersionFormularioAsync(versionBorradorId, "H05".PadRight(64, '0'), usuarioId));
            Assert.Equal(1, await ContarVersionAuditAsync(versionActualId, "VERSION_DEACTIVATED"));
            Assert.Equal(1, await ContarVersionAuditAsync(versionBorradorId, "VERSION_PUBLISHED"));
            Assert.Equal(1, await ContarVersionAuditAsync(versionBorradorId, "VERSION_ACTIVATED"));

            Assert.True(await repository.CambiarEstadoVigenciaFormularioAsync(versionBorradorId, false, usuarioId));
            Assert.True(await repository.CambiarEstadoVigenciaFormularioAsync(versionBorradorId, true, usuarioId));
            Assert.Equal(1, await ContarVersionAuditAsync(versionBorradorId, "VERSION_DEACTIVATED"));
            Assert.Equal(2, await ContarVersionAuditAsync(versionBorradorId, "VERSION_ACTIVATED"));
        }
        finally
        {
            await using OracleConnection cleanup = CrearConexion();
            await cleanup.OpenAsync();
            await EjecutarAsync(cleanup,
                "DELETE FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_VERSIONES_FORMULARIO' AND AUD_REGISTRO_ID IN (:actual,:borrador)",
                new OracleParameter("actual", versionActualId.ToString()),
                new OracleParameter("borrador", versionBorradorId.ToString()));
            await EjecutarAsync(cleanup, "DELETE FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_FAMILIA_ID=:id", new OracleParameter("id", familiaId));
            await EjecutarAsync(cleanup, "DELETE FROM RL_MR_FAMILIAS_FORMULARIO WHERE FAM_ID=:id", new OracleParameter("id", familiaId));
        }

        async Task<int> ContarVersionAuditAsync(long versionId, string action)
        {
            await using OracleConnection connection = CrearConexion();
            await connection.OpenAsync();
            return Convert.ToInt32(await ObtenerEscalarAsync(
                connection,
                "SELECT COUNT(*) FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_VERSIONES_FORMULARIO' AND AUD_REGISTRO_ID=:id AND AUD_ACCION IN ('UPDATE','DELETE') AND DBMS_LOB.INSTR(COALESCE(AUD_DATOS_NVO, AUD_DATOS_ANT), :evento) > 0",
                new OracleParameter("id", versionId.ToString()),
                new OracleParameter("evento", action)));
        }
    }

    [MatricesOracleRequiredFact]
    [Trait("Category", "OracleIntegration")]
    public async Task Borrador_ArchivadoConcurrenteBloqueaEliminacionYActualizacion()
    {
        await ValidarEntornoEjecucionAsync();

        DraftRaceFixture deleteFixture = await CrearDraftRaceFixtureAsync("DELETE");
        try
        {
            await using OracleConnection blocker = CrearConexion();
            await blocker.OpenAsync();
            await using OracleTransaction blockerTransaction = blocker.BeginTransaction();
            await BloquearFamiliaAsync(blocker, blockerTransaction, deleteFixture.FamiliaId);

            IAuditoriaRepository auditoriaDelete = InterfaceStub.Create<IAuditoriaRepository>(out InterfaceStub stubDelete);
            stubDelete.On("RegistrarAsync", _ => Task.CompletedTask);
            var repository = new MatricesRiesgosRepository(
                new OracleDbContext(_connectionString!),
                auditoriaDelete);
            Task<bool> deleteTask = repository.EliminarVersionFormularioAsync(deleteFixture.VersionId);
            await Task.Delay(250);
            await EjecutarAsync(blocker, blockerTransaction,
                "UPDATE RL_MR_FAMILIAS_FORMULARIO SET FAM_ARCHIVADA=1 WHERE FAM_ID=:id",
                new OracleParameter("id", deleteFixture.FamiliaId));
            await blockerTransaction.CommitAsync();

            Assert.False(await deleteTask);
            await using OracleConnection verify = CrearConexion();
            await verify.OpenAsync();
            Assert.Equal(1, await ContarPorIdAsync(verify, "RL_MR_VERSIONES_FORMULARIO", "VER_ID", deleteFixture.VersionId));
        }
        finally
        {
            await LimpiarDraftRaceFixtureAsync(deleteFixture);
        }

        DraftRaceFixture updateFixture = await CrearDraftRaceFixtureAsync("UPDATE");
        try
        {
            await using OracleConnection blocker = CrearConexion();
            await blocker.OpenAsync();
            await using OracleTransaction blockerTransaction = blocker.BeginTransaction();
            await BloquearFamiliaAsync(blocker, blockerTransaction, updateFixture.FamiliaId);

            IAuditoriaRepository auditoriaDelete = InterfaceStub.Create<IAuditoriaRepository>(out InterfaceStub stubDelete);
            stubDelete.On("RegistrarAsync", _ => Task.CompletedTask);
            var repository = new MatricesRiesgosRepository(
                new OracleDbContext(_connectionString!),
                auditoriaDelete);
            const string updateJson = "{\"sections\":[{\"id\":\"should-not-commit\"}]}";
            Task<bool> updateTask = repository.ActualizarBorradorFormularioAsync(
                updateFixture.VersionId,
                updateJson,
                HashSha256(updateJson),
                updateFixture.UsuarioId);
            await Task.Delay(250);
            await EjecutarAsync(blocker, blockerTransaction,
                "UPDATE RL_MR_FAMILIAS_FORMULARIO SET FAM_ARCHIVADA=1 WHERE FAM_ID=:id",
                new OracleParameter("id", updateFixture.FamiliaId));
            await blockerTransaction.CommitAsync();

            Assert.False(await updateTask);
            await using OracleConnection verify = CrearConexion();
            await verify.OpenAsync();
            Assert.Equal("{\"sections\":[]}", await ObtenerEscalarAsync(
                verify,
                "SELECT VER_JSON FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=:id",
                new OracleParameter("id", updateFixture.VersionId)));
        }
        finally
        {
            await LimpiarDraftRaceFixtureAsync(updateFixture);
        }
    }

    [MatricesOracleRequiredFact]
    [Trait("Category", "OracleIntegration")]
    public async Task Bloques4y6_ColumnasNuevasPersistenYSeProyectanDesdeOracle()
    {
        await ValidarEntornoEjecucionAsync();

        (long UsuarioId, long RolId) identidad = await CrearUsuarioIntegracionAsync();
        DatosCiclo? datos = null;
        DatosCiclo? datosOtraEvaluacion = null;
        var evidenciaExtraIds = new List<long>();
        try
        {
            datos = await CrearCicloConfirmadoAsync("BLOQUE4_BLOQUE6_DB_ROUNDTRIP", identidad.UsuarioId);
            datosOtraEvaluacion = await CrearCicloConfirmadoAsync("BLOQUE6_ALERT_ISOLATION", identidad.UsuarioId);
            var db = new OracleDbContext(_connectionString!);
            var auditoria = new AuditoriaRepository(db, new HttpContextAccessor());
            var mitigacion = new MatricesRiesgosMitigacionRepository(db, auditoria);
            var monitoreo = new MatricesRiesgosMonitoreoRepository(db, auditoria);
            var matriz = new MatricesRiesgosRepository(db, auditoria);

            var planDto = new PlanMitigacionGuardarDto
            {
                PlaEvaluacionId = datos.EvaluacionId,
                PlaDescripcion = "Plan Oracle de certificación",
                PlaAvance = 10,
                PlaPresupuesto = 12500.50m,
                PlaFechaInicio = DateTime.Today,
                PlaFechaFin = DateTime.Today.AddDays(30),
                PlaEstado = "PENDIENTE",
                PlaMonitoreoSeguimiento = "Seguimiento inicial",
                PlaResponsables = "Unidad QA",
                PlaRecursos = "Recursos de integración"
            };
            long planId = await mitigacion.CrearPlanAsync(planDto, datos.UsuarioId, "127.0.0.1");
            var planCreado = Assert.Single((await mitigacion.ObtenerBloque4Async(datos.EvaluacionId))!.Planes);
            Assert.Equal("Recursos de integración", planCreado.PlaRecursos);
            Assert.Equal("Unidad QA", planCreado.PlaResponsables);
            Assert.Equal("Seguimiento inicial", planCreado.PlaMonitoreoSeguimiento);

            planDto.PlaRecursos = "Recursos actualizados";
            planDto.PlaResponsables = "Unidad QA y Operaciones";
            planDto.PlaMonitoreoSeguimiento = "Seguimiento posterior";
            Assert.True(await mitigacion.ActualizarPlanAsync(planId, planDto, datos.UsuarioId, "127.0.0.1"));
            var planActualizado = Assert.Single((await mitigacion.ObtenerBloque4Async(datos.EvaluacionId))!.Planes);
            Assert.Equal("Recursos actualizados", planActualizado.PlaRecursos);
            Assert.Equal("Unidad QA y Operaciones", planActualizado.PlaResponsables);
            Assert.Equal("Seguimiento posterior", planActualizado.PlaMonitoreoSeguimiento);
            Assert.Equal(12500.50m, planActualizado.PlaPresupuesto);

            var controlesEsperados = new[]
            {
                new { Tipo = "PREVENTIVO", Estado = "EN_SEGUIMIENTO", Efectividad = 80m, Base = 75m },
                new { Tipo = "DETECTIVO", Estado = "REVISADO", Efectividad = 70m, Base = 65m },
                new { Tipo = "CORRECTIVO", Estado = "FINALIZADO", Efectividad = 60m, Base = 55m }
            };
            var controlPorTipo = new Dictionary<string, long>(StringComparer.Ordinal);
            for (int index = 0; index < controlesEsperados.Length; index++)
            {
                var esperado = controlesEsperados[index];
                long controlId = await mitigacion.CrearControlAsync(new ControlRiesgoGuardarDto
                {
                    ConEvaluacionId = datos.EvaluacionId,
                    ConTipo = esperado.Tipo,
                    ConDescripcion = "Control " + esperado.Tipo + " Oracle",
                    ConAutomatizacion = "MANUAL",
                    ConEstado = "ACTIVO",
                    ConEstadoMonitoreo = esperado.Estado,
                    ConEfectividadMonitoreo = esperado.Efectividad
                }, datos.UsuarioId, "127.0.0.1");
                controlPorTipo.Add(esperado.Tipo, controlId);
                await mitigacion.RegistrarEvaluacionControlAsync(controlId,
                    new EvaluacionControlGuardarDto { EcoEfectividad = esperado.Base, EcoComentario = "Efectividad base" },
                    datos.UsuarioId, "127.0.0.1");
            }

            long evidenciaPreventivaExtraId = await CrearEvidenciaExtraAsync(datos.UsuarioId, "preventiva");
            long evidenciaDetectivaId = await CrearEvidenciaExtraAsync(datos.UsuarioId, "detectiva");
            long evidenciaDetectivaExtraId = await CrearEvidenciaExtraAsync(datos.UsuarioId, "detectiva");
            long evidenciaCorrectivaId = await CrearEvidenciaExtraAsync(datos.UsuarioId, "correctiva");
            long evidenciaCorrectivaExtraId = await CrearEvidenciaExtraAsync(datos.UsuarioId, "correctiva");
            evidenciaExtraIds.AddRange(new[]
            {
                evidenciaPreventivaExtraId,
                evidenciaDetectivaId,
                evidenciaDetectivaExtraId,
                evidenciaCorrectivaId,
                evidenciaCorrectivaExtraId
            });

            var evidenciasPorTipo = new Dictionary<string, long[]>(StringComparer.Ordinal)
            {
                ["PREVENTIVO"] = new[] { datos.EvidenciaId, evidenciaPreventivaExtraId },
                ["DETECTIVO"] = new[] { evidenciaDetectivaId, evidenciaDetectivaExtraId },
                ["CORRECTIVO"] = new[] { evidenciaCorrectivaId, evidenciaCorrectivaExtraId }
            };
            foreach ((string tipo, long[] evidenciaIds) in evidenciasPorTipo)
            {
                foreach (long evidenciaId in evidenciaIds)
                {
                    Assert.True(await matriz.VincularEvidenciaAsync(new VincularEvidenciaDto
                    {
                        EvidenciaId = evidenciaId,
                        TipoEntidad = TipoEntidadEvidencia.Control,
                        EntidadId = controlPorTipo[tipo]
                    }, datos.UsuarioId, "127.0.0.1"));
                }
            }

            string sufijo = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
            await monitoreo.CrearAlertaAsync(new SenalAlertaGuardarDto
            {
                AleEvaluacionId = datos.EvaluacionId,
                AleCodigo = "ORACLE_" + sufijo + "_A",
                AleIndicador = "Alerta de integración A",
                AleEstado = "ACTIVO"
            }, datos.UsuarioId, "127.0.0.1");
            await monitoreo.CrearAlertaAsync(new SenalAlertaGuardarDto
            {
                AleEvaluacionId = datos.EvaluacionId,
                AleCodigo = "ORACLE_" + sufijo + "_B",
                AleIndicador = "Alerta de integración B",
                AleEstado = "INACTIVO"
            }, datos.UsuarioId, "127.0.0.1");
            await monitoreo.CrearAlertaAsync(new SenalAlertaGuardarDto
            {
                AleEvaluacionId = datosOtraEvaluacion.EvaluacionId,
                AleCodigo = "ORACLE_" + sufijo + "_OTHER_EVALUATION",
                AleIndicador = "Alerta de otra evaluación",
                AleEstado = "ACTIVO"
            }, datos.UsuarioId, "127.0.0.1");
            await monitoreo.RegistrarAutomonitoreoAsync(new AutomonitoreoGuardarDto
            {
                MonEvaluacionId = datos.EvaluacionId,
                MonEstadoRiesgo = "ALTO",
                MonEstadoContr = "EN_SEGUIMIENTO",
                MonResultado = "Evento de integración"
            }, datos.UsuarioId, "127.0.0.1");

            await AsignarCapacidadesIntegracionAsync(datos.UsuarioId, false, false);
            var sinPermisos = await monitoreo.ObtenerBloque6Async(datos.EvaluacionId, datos.UsuarioId);
            Assert.False(sinPermisos.PuedeEditarObservacionesArea);
            Assert.False(sinPermisos.PuedeEditarObservacionesUgr);
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => monitoreo.ActualizarObservacionAsync(
                datos.EvaluacionId, true, "Debe denegarse", datos.UsuarioId, "127.0.0.1"));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => monitoreo.ActualizarObservacionAsync(
                datos.EvaluacionId, false, "Debe denegarse", datos.UsuarioId, "127.0.0.1"));

            await AsignarCapacidadesIntegracionAsync(datos.UsuarioId, true, false);
            Assert.True(await monitoreo.ActualizarObservacionAsync(datos.EvaluacionId, true,
                "Observación Área intermedia", datos.UsuarioId, "127.0.0.1"));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => monitoreo.ActualizarObservacionAsync(
                datos.EvaluacionId, false, "Intento Área hacia UGR", datos.UsuarioId, "127.0.0.1"));
            var soloArea = await monitoreo.ObtenerBloque6Async(datos.EvaluacionId, datos.UsuarioId);
            Assert.Equal("Observación Área intermedia", soloArea.ObservacionesArea);
            Assert.Null(soloArea.ObservacionesUgr);

            await AsignarCapacidadesIntegracionAsync(datos.UsuarioId, false, true);
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => monitoreo.ActualizarObservacionAsync(
                datos.EvaluacionId, true, "Intento UGR hacia Área", datos.UsuarioId, "127.0.0.1"));
            Assert.True(await monitoreo.ActualizarObservacionAsync(datos.EvaluacionId, false,
                "Observación UGR intermedia", datos.UsuarioId, "127.0.0.1"));
            var soloUgr = await monitoreo.ObtenerBloque6Async(datos.EvaluacionId, datos.UsuarioId);
            Assert.Equal("Observación Área intermedia", soloUgr.ObservacionesArea);
            Assert.Equal("Observación UGR intermedia", soloUgr.ObservacionesUgr);

            await AsignarCapacidadesIntegracionAsync(datos.UsuarioId, true, true);
            Assert.True(await monitoreo.ActualizarObservacionAsync(datos.EvaluacionId, true,
                "Observación Área Oracle", datos.UsuarioId, "127.0.0.1"));
            Assert.True(await monitoreo.ActualizarObservacionAsync(datos.EvaluacionId, false,
                "Observación UGR Oracle", datos.UsuarioId, "127.0.0.1"));

            var bloque6 = await monitoreo.ObtenerBloque6Async(datos.EvaluacionId, datos.UsuarioId);
            Assert.Equal("ALTO", bloque6.EstadoRiesgo);
            Assert.Equal("Observación Área Oracle", bloque6.ObservacionesArea);
            Assert.Equal("Observación UGR Oracle", bloque6.ObservacionesUgr);
            Assert.True(bloque6.PuedeEditarObservacionesArea);
            Assert.True(bloque6.PuedeEditarObservacionesUgr);
            Assert.Equal(2, bloque6.SenalesAlerta.Count);
            Assert.DoesNotContain(bloque6.SenalesAlerta, alerta => alerta.AleIndicador == "Alerta de otra evaluación");
            Assert.Equal(3, bloque6.Controles.Count);
            foreach (var esperado in controlesEsperados)
            {
                var control = Assert.Single(bloque6.Controles.Where(item => item.Tipo == esperado.Tipo));
                Assert.Equal(esperado.Estado, control.EstadoMonitoreo);
                Assert.Equal(esperado.Efectividad, control.EfectividadMonitoreo);
                long[] evidenciaEsperada = evidenciasPorTipo[esperado.Tipo];
                Assert.Equal(2, control.Evidencias.Count);
                Assert.Equal(evidenciaEsperada.OrderBy(id => id), control.Evidencias.Select(evidencia => evidencia.Id).OrderBy(id => id));
                Assert.DoesNotContain(control.Evidencias,
                    evidencia => evidenciasPorTipo.Where(pair => pair.Key != esperado.Tipo)
                        .SelectMany(pair => pair.Value).Contains(evidencia.Id));
            }

            foreach (var esperado in controlesEsperados)
            {
                var controlLeido = await mitigacion.ObtenerControlAsync(controlPorTipo[esperado.Tipo]);
                Assert.NotNull(controlLeido);
                Assert.Equal("ACTIVO", controlLeido.ConEstado);
                Assert.Equal(esperado.Base, Assert.Single(await mitigacion.ListarEvaluacionesControlAsync(controlPorTipo[esperado.Tipo])).EcoEfectividad);
            }

            await UsarNuevaSesionAsync();
            var bloque6Releido = await monitoreo.ObtenerBloque6Async(datos.EvaluacionId, datos.UsuarioId);
            Assert.Equal("Observación Área Oracle", bloque6Releido.ObservacionesArea);
            Assert.Equal("Observación UGR Oracle", bloque6Releido.ObservacionesUgr);
            Assert.Equal("Recursos actualizados",
                Assert.Single((await mitigacion.ObtenerBloque4Async(datos.EvaluacionId))!.Planes).PlaRecursos);
        }
        finally
        {
            if (datos is not null)
            {
                await LimpiarDatosBloque4y6Async(datos, evidenciaExtraIds);
                await LimpiarCicloAsync(datos);
            }
            if (datosOtraEvaluacion is not null)
            {
                await LimpiarDatosBloque4y6Async(datosOtraEvaluacion, Array.Empty<long>());
                await LimpiarCicloAsync(datosOtraEvaluacion);
            }
            await EliminarUsuarioIntegracionAsync(identidad.UsuarioId, identidad.RolId);
        }
    }

    [MatricesOracleRequiredFact]
    [Trait("Category", "OracleIntegration")]
    public async Task VinculoGenericoYAuditoria_FalloPosteriorAInsertarAuditoria_RevierteAmbosRegistros()
    {
        await ValidarEntornoEjecucionAsync();

        DatosCiclo datos = await CrearCicloConfirmadoAsync("ROLLBACK_AUD");
        try
        {
            var db = new OracleDbContext(_connectionString!);
            var auditoriaReal = new AuditoriaRepository(db, new HttpContextAccessor());
            var auditoriaConFallo = new AuditoriaFallaDespuesDeInsertar(auditoriaReal);
            var repository = new MatricesRiesgosRepository(db, auditoriaConFallo);

            int auditoriasAntes = await ContarAuditoriasVinculoAsync();

            InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                repository.VincularEvidenciaAsync(
                    new VincularEvidenciaDto
                    {
                        EvidenciaId = datos.EvidenciaId,
                        TipoEntidad = TipoEntidadEvidencia.Evaluacion,
                        EntidadId = datos.EvaluacionId
                    },
                    datos.UsuarioId,
                    "127.0.0.1"));

            Assert.Contains("Fallo controlado posterior a la auditoría", error.Message);

            await using OracleConnection conn = CrearConexion();
            await conn.OpenAsync();

            Assert.Equal(0, await ContarVinculosAsync(conn, datos));
            Assert.Equal(auditoriasAntes, await ContarAuditoriasVinculoAsync());
        }
        finally
        {
            await LimpiarCicloAsync(datos);
        }
    }

    private async Task ValidarEntornoEjecucionAsync()
    {
        if (!_integrationRequired)
        {
            Assert.Fail("RL_ORACLE_INTEGRATION_REQUIRED debe ser true.");
        }

        if (string.IsNullOrWhiteSpace(_connectionString))
        {
            Assert.Fail(
                "RL_ORACLE_INTEGRATION_REQUIRED=true, pero Database:Profile=LOCAL_XE y ConnectionStrings:OracleDB_LocalXE deben estar configurados.");
        }

        try
        {
            // La suite puede ejecutarse después de otra clase Oracle dentro del
            // mismo proceso. El timeout observado era una solicitud al pool,
            // no una consulta lenta ni un fallo del esquema.
            OracleConnection.ClearAllPools();
            await using OracleConnection conn = CrearConexion();
            await conn.OpenAsync();

            await using var schemaCmd = new OracleCommand(
                "SELECT SYS_CONTEXT('USERENV', 'CURRENT_SCHEMA') FROM DUAL",
                conn);
            string esquema = Convert.ToString(await schemaCmd.ExecuteScalarAsync()) ?? string.Empty;

            string[] esquemasAutorizados = ["RIESGO_LAVADO", "SYSTEM"];
            if (!esquemasAutorizados.Contains(esquema, StringComparer.OrdinalIgnoreCase))
            {
                Assert.Fail($"Esquema Oracle no autorizado para certificación: {esquema}.");
            }

            await MatricesOracleBootstrap.EnsureSchemaAsync(conn);
            await ValidarContratoFisicoAsync(conn);
        }
        catch (Exception ex)
        {
            Assert.Fail($"No fue posible validar de forma segura el entorno Oracle: {ex.Message}");
        }
    }

    private static async Task ValidarContratoFisicoAsync(OracleConnection conn)
    {
        string[] tablasActuales = (await ObtenerNombresAsync(
            conn,
            "SELECT TABLE_NAME FROM USER_TABLES WHERE TABLE_NAME LIKE 'RL_MR_%' ORDER BY TABLE_NAME"))
            .OrderBy(x => x, StringComparer.Ordinal)
            .ToArray();
        string[] tablasEsperadas = TablasModelo17
            .Concat(TablasConfiguracionCalculo)
            .OrderBy(x => x, StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(tablasEsperadas, tablasActuales);

        string[] secuenciasActuales = (await ObtenerNombresAsync(
            conn,
            "SELECT SEQUENCE_NAME FROM USER_SEQUENCES WHERE SEQUENCE_NAME LIKE 'SEQ_RL_MR_%' ORDER BY SEQUENCE_NAME"))
            .OrderBy(x => x, StringComparer.Ordinal)
            .ToArray();
        string[] secuenciasEsperadas = SecuenciasModelo17
            .Concat(SecuenciasConfiguracionCalculo)
            .OrderBy(x => x, StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(secuenciasEsperadas, secuenciasActuales);

        Assert.Equal(1, await ContarObjetoAsync(conn, "USER_TABLES", "TABLE_NAME", "RL_USUARIOS"));
        Assert.Equal(1, await ContarObjetoAsync(conn, "USER_TABLES", "TABLE_NAME", "RL_AUDITORIA"));
        Assert.Equal(1, await ContarObjetoAsync(conn, "USER_SEQUENCES", "SEQUENCE_NAME", "SEQ_RL_AUDITORIA"));

        foreach (string tabla in TablasRetiradas)
        {
            Assert.Equal(0, await ContarObjetoAsync(conn, "USER_TABLES", "TABLE_NAME", tabla));
        }

        foreach (string secuencia in SecuenciasRetiradas)
        {
            Assert.Equal(0, await ContarObjetoAsync(conn, "USER_SEQUENCES", "SEQUENCE_NAME", secuencia));
        }

        foreach (string indice in IndicesPrincipales)
        {
            Assert.Equal(1, await ContarObjetoAsync(conn, "USER_INDEXES", "INDEX_NAME", indice));
        }

        foreach (string restriccion in RestriccionesPrincipales)
        {
            await using var cmd = new OracleCommand(@"
                SELECT COUNT(*)
                  FROM USER_CONSTRAINTS
                 WHERE CONSTRAINT_NAME = :nombre
                   AND STATUS = 'ENABLED'", conn)
            {
                BindByName = true
            };
            cmd.Parameters.Add(new OracleParameter("nombre", restriccion));
            Assert.Equal(1, Convert.ToInt32(await cmd.ExecuteScalarAsync()));
        }
    }

    private async Task<DatosCiclo> CrearCicloConfirmadoAsync(string escenario, long? usuarioId = null)
    {
        await using OracleConnection conn = CrearConexion();
        await conn.OpenAsync();
        await using OracleTransaction transaction = conn.BeginTransaction();

        try
        {
            DatosCiclo datos = await InsertarCicloAsync(conn, transaction, escenario, usuarioId);
            await transaction.CommitAsync();
            return datos;
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    private static async Task<DatosCiclo> InsertarCicloAsync(
        OracleConnection conn,
        OracleTransaction transaction,
        string escenario,
        long? usuarioId = null)
    {
        long usuarioFixtureId = usuarioId ?? await ObtenerUsuarioValidoAsync(conn, transaction);
        long familiaId = await SiguienteSecuenciaAsync(conn, transaction, "SEQ_RL_MR_FAMILIAS");
        long versionId = await SiguienteSecuenciaAsync(conn, transaction, "SEQ_RL_MR_VERSIONES");
        long riesgoId = await SiguienteSecuenciaAsync(conn, transaction, "SEQ_RL_MR_RIESGOS");
        long evaluacionId = await SiguienteSecuenciaAsync(conn, transaction, "SEQ_RL_MR_EVALUACIONES");
        long proyeccionId = await SiguienteSecuenciaAsync(conn, transaction, "SEQ_RL_MR_PROYECCIONES");
        long flujoId = await SiguienteSecuenciaAsync(conn, transaction, "SEQ_RL_MR_FLUJOS");
        long evidenciaId = await SiguienteSecuenciaAsync(conn, transaction, "SEQ_RL_MR_EVIDENCIAS");
        string sufijo = Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
        string codigoBase = PrefijoPrueba + sufijo;

        await EjecutarAsync(
            conn,
            transaction,
            @"INSERT INTO RL_MR_FAMILIAS_FORMULARIO (
                  FAM_ID, FAM_CODIGO, FAM_NOMBRE, FAM_DESCRIPCION, FAM_ACTIVO
              ) VALUES (
                  :id, :codigo, :nombre, :descripcion, 1
              )",
            new OracleParameter("id", familiaId),
            new OracleParameter("codigo", codigoBase),
            new OracleParameter("nombre", "Familia certificación " + escenario),
            new OracleParameter("descripcion", "Registro aislado de certificación Oracle"));

        await EjecutarAsync(
            conn,
            transaction,
            @"INSERT INTO RL_MR_VERSIONES_FORMULARIO (
                  VER_ID, VER_FAMILIA_ID, VER_CODIGO, VER_VERSION, VER_JSON, VER_HASH,
                  VER_ESTADO, VER_VIGENTE, VER_FECHA_INICIO, VER_USR_CREACION
              ) VALUES (
                  :id, :familiaId, :codigo, 1, :json, :hash,
                  'PUBLISHED', 1, SYSDATE, :usuarioId
              )",
            new OracleParameter("id", versionId),
            new OracleParameter("familiaId", familiaId),
            new OracleParameter("codigo", "V_" + sufijo),
            CrearClob("json", "{\"sections\":[]}"),
            new OracleParameter("hash", sufijo.PadRight(64, '0')),
            new OracleParameter("usuarioId", usuarioFixtureId));

        await EjecutarAsync(
            conn,
            transaction,
            @"INSERT INTO RL_MR_RIESGOS (
                  RIE_ID, RIE_CODIGO, RIE_NOMBRE, RIE_DESCRIPCION,
                  RIE_ACTIVO, RIE_USR_CREACION
              ) VALUES (
                  :id, :codigo, :nombre, :descripcion, 1, :usuarioId
              )",
            new OracleParameter("id", riesgoId),
            new OracleParameter("codigo", "R_" + sufijo),
            new OracleParameter("nombre", "Riesgo certificación " + escenario),
            new OracleParameter("descripcion", "Riesgo aislado para validar el modelo de 17 tablas"),
            new OracleParameter("usuarioId", usuarioFixtureId));

        await EjecutarAsync(
            conn,
            transaction,
            @"INSERT INTO RL_MR_EVALUACIONES_RIESGO (
                  EVA_ID, EVA_RIESGO_ID, EVA_VERSION_ID, EVA_DATOS_JSON,
                  EVA_CALCULOS_JSON, EVA_USR_REGISTRO, EVA_VERSION_ROW, EVA_ACTIVO
              ) VALUES (
                  :id, :riesgoId, :versionId, :datosJson,
                  :calculosJson, :usuarioId, 1, 1
              )",
            new OracleParameter("id", evaluacionId),
            new OracleParameter("riesgoId", riesgoId),
            new OracleParameter("versionId", versionId),
            CrearClob("datosJson", "{\"area\":\"PRUEBAS\",\"dueno\":\"CERTIFICACION\"}"),
            CrearClob("calculosJson", "{\"reglaCodigo\":\"CALCULO_VRI_VRR\",\"reglaVersion\":\"1.0\",\"algoritmoId\":\"MATRICES_VRI_ADITIVO_1_9\",\"vri\":7,\"vrr\":4}"),
            new OracleParameter("usuarioId", usuarioFixtureId));

        await EjecutarAsync(
            conn,
            transaction,
            @"INSERT INTO RL_MR_PROYECCIONES_EVALUACION (
                  PROY_ID, PROY_EVALUACION_ID, PROY_CODIGO_RIESGO,
                  PROY_AREA_PRINCIPAL, PROY_VRI, PROY_VRR,
                  PROY_NIVEL_INHERENTE, PROY_NIVEL_RESIDUAL,
                  PROY_RESPUESTA_RIESGO, PROY_ESTADO_EVALUACION,
                  PROY_DUENO_RIESGO, PROY_FECHA_EVAL
              ) VALUES (
                  :id, :evaluacionId, :codigoRiesgo,
                  'PRUEBAS', 7, 4,
                  'ALTO', 'MEDIO',
                  'MITIGAR', 'BORRADOR',
                  'CERTIFICACION', SYSDATE
              )",
            new OracleParameter("id", proyeccionId),
            new OracleParameter("evaluacionId", evaluacionId),
            new OracleParameter("codigoRiesgo", "R_" + sufijo));

        await EjecutarAsync(
            conn,
            transaction,
            @"INSERT INTO RL_MR_FLUJOS_EVALUACION (
                  FLU_ID, FLU_EVALUACION_ID, FLU_ESTADO, FLU_MOTIVO, FLU_USR_ID
              ) VALUES (
                  :id, :evaluacionId, 'BORRADOR', :motivo, :usuarioId
              )",
            new OracleParameter("id", flujoId),
            new OracleParameter("evaluacionId", evaluacionId),
            new OracleParameter("motivo", "Captura inicial de certificación"),
            new OracleParameter("usuarioId", usuarioFixtureId));

        await EjecutarAsync(
            conn,
            transaction,
            @"INSERT INTO RL_MR_EVIDENCIAS (
                  EVI_ID, EVI_NOMBRE_ARCHIVO, EVI_EXTENSION, EVI_TAMANO,
                  EVI_HASH, EVI_RUTA, EVI_USR_CREACION
              ) VALUES (
                  :id, :nombre, 'txt', 1,
                  :hash, :ruta, :usuarioId
              )",
            new OracleParameter("id", evidenciaId),
            new OracleParameter("nombre", codigoBase + ".txt"),
            new OracleParameter("hash", (escenario + sufijo).PadRight(64, '0')[..64]),
            new OracleParameter("ruta", "/certificacion-oracle/" + codigoBase),
            new OracleParameter("usuarioId", usuarioFixtureId));

        return new DatosCiclo(
            familiaId,
            versionId,
            riesgoId,
            evaluacionId,
            proyeccionId,
            flujoId,
            evidenciaId,
            usuarioFixtureId);
    }

    private async Task LimpiarCicloAsync(DatosCiclo datos)
    {
        if (string.IsNullOrWhiteSpace(_connectionString))
        {
            return;
        }

        await using OracleConnection conn = CrearConexion();
        await conn.OpenAsync();
        await using OracleTransaction transaction = conn.BeginTransaction();

        try
        {
            var vinculos = new List<long>();
            await using (var buscarCmd = new OracleCommand(@"
                SELECT EVV_ID
                  FROM RL_MR_EVIDENCIAS_VINCULOS
                 WHERE EVV_EVIDENCIA_ID = :evidenciaId", conn)
            {
                BindByName = true,
                Transaction = transaction
            })
            {
                buscarCmd.Parameters.Add(new OracleParameter("evidenciaId", datos.EvidenciaId));
                await using OracleDataReader reader = await buscarCmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    vinculos.Add(reader.GetInt64(0));
                }
            }

            foreach (long vinculoId in vinculos)
            {
                await EjecutarAsync(
                    conn,
                    transaction,
                    "DELETE FROM RL_AUDITORIA WHERE AUD_TABLA = 'RL_MR_EVIDENCIAS_VINCULOS' AND AUD_REGISTRO_ID = :id",
                    new OracleParameter("id", vinculoId.ToString()));
            }

            await EjecutarAsync(conn, transaction,
                "DELETE FROM RL_MR_EVIDENCIAS_VINCULOS WHERE EVV_EVIDENCIA_ID = :id",
                new OracleParameter("id", datos.EvidenciaId));
            await EjecutarAsync(conn, transaction,
                "DELETE FROM RL_MR_EVIDENCIAS WHERE EVI_ID = :id",
                new OracleParameter("id", datos.EvidenciaId));
            await EjecutarAsync(conn, transaction,
                "DELETE FROM RL_MR_FLUJOS_EVALUACION WHERE FLU_EVALUACION_ID = :id",
                new OracleParameter("id", datos.EvaluacionId));
            await EjecutarAsync(conn, transaction,
                "DELETE FROM RL_MR_PROYECCIONES_EVALUACION WHERE PROY_EVALUACION_ID = :id",
                new OracleParameter("id", datos.EvaluacionId));
            await EjecutarAsync(conn, transaction,
                "DELETE FROM RL_MR_EVALUACIONES_RIESGO WHERE EVA_ID = :id",
                new OracleParameter("id", datos.EvaluacionId));
            await EjecutarAsync(conn, transaction,
                "DELETE FROM RL_MR_RIESGOS WHERE RIE_ID = :id",
                new OracleParameter("id", datos.RiesgoId));
            await EjecutarAsync(conn, transaction,
                "DELETE FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID = :id",
                new OracleParameter("id", datos.VersionId));
            await EjecutarAsync(conn, transaction,
                "DELETE FROM RL_MR_FAMILIAS_FORMULARIO WHERE FAM_ID = :id",
                new OracleParameter("id", datos.FamiliaId));

            await transaction.CommitAsync();
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            _output.WriteLine($"[ADVERTENCIA] Limpieza Oracle incompleta: {ex.Message}");
        }
    }

    private async Task<(long UsuarioId, long RolId)> CrearUsuarioIntegracionAsync()
    {
        await using OracleConnection conn = CrearConexion();
        await conn.OpenAsync();
        await using OracleTransaction transaction = conn.BeginTransaction();
        string sufijo = Guid.NewGuid().ToString("N")[..12];
        long rolId = await SiguienteIdentidadAsync(conn, transaction, "RL_ROLES", "ROL_ID");
        long usuarioId = await SiguienteIdentidadAsync(conn, transaction, "RL_USUARIOS", "USR_ID");
        await using (var role = new OracleCommand(
            "INSERT INTO RL_ROLES (ROL_ID, ROL_NOMBRE, ROL_DESCRIPCION, ROL_ACTIVO) VALUES (:id, :nombre, :descripcion, 1)",
            conn)
        {
            BindByName = true,
            Transaction = transaction
        })
        {
            role.Parameters.Add(new OracleParameter("nombre", "IT_B6_" + sufijo));
            role.Parameters.Add(new OracleParameter("descripcion", "Usuario temporal de integración Oracle"));
            role.Parameters.Add(new OracleParameter("id", rolId));
            await role.ExecuteNonQueryAsync();
        }

        await using (var user = new OracleCommand(@"
            INSERT INTO RL_USUARIOS (
                USR_ID, USR_NOMBRE, USR_APELLIDO, USR_EMAIL, USR_PASSWORD_HASH,
                USR_PASSWORD_SALT, USR_ROL_ID, USR_ACTIVO, ES_USUARIO_DOMINIO
            ) VALUES (:id, 'Integración', 'Bloque 6', :email,
                      'TEST_ONLY', 'TEST_ONLY', :rolId, 1, 0)", conn)
        {
            BindByName = true,
            Transaction = transaction
        })
        {
            user.Parameters.Add(new OracleParameter("email", $"oracle-b6-{sufijo}@example.invalid"));
            user.Parameters.Add(new OracleParameter("rolId", rolId));
            user.Parameters.Add(new OracleParameter("id", usuarioId));
            await user.ExecuteNonQueryAsync();
        }

        await transaction.CommitAsync();
        return (usuarioId, rolId);
    }

    private static async Task<long> SiguienteIdentidadAsync(
        OracleConnection conn,
        OracleTransaction transaction,
        string tableName,
        string columnName)
    {
        await using var command = new OracleCommand(
            $"SELECT NVL(MAX({columnName}), 0) + 1 FROM {tableName}",
            conn)
        {
            BindByName = true,
            Transaction = transaction
        };

        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    private async Task AsignarCapacidadesIntegracionAsync(long usuarioId, bool area, bool ugr)
    {
        await using OracleConnection conn = CrearConexion();
        await conn.OpenAsync();
        await using OracleTransaction transaction = conn.BeginTransaction();
        await EjecutarAsync(conn, transaction,
            "DELETE FROM RL_USUARIO_CAPACIDADES WHERE UCP_USR_ID = :id",
            new OracleParameter("id", usuarioId));
        if (area)
        {
            await EjecutarAsync(conn, transaction, @"
                INSERT INTO RL_USUARIO_CAPACIDADES (UCP_USR_ID, UCP_CAPACIDAD, UCP_ACTIVO)
                VALUES (:id, 'MATRICES_RIESGO_OBSERVACIONES_AREA_EDITAR', 1)",
                new OracleParameter("id", usuarioId));
        }
        if (ugr)
        {
            await EjecutarAsync(conn, transaction, @"
                INSERT INTO RL_USUARIO_CAPACIDADES (UCP_USR_ID, UCP_CAPACIDAD, UCP_ACTIVO)
                VALUES (:id, 'MATRICES_RIESGO_OBSERVACIONES_UGR_EDITAR', 1)",
                new OracleParameter("id", usuarioId));
        }
        await transaction.CommitAsync();
    }

    private async Task<long> CrearEvidenciaExtraAsync(long usuarioId, string tipo)
    {
        await using OracleConnection conn = CrearConexion();
        await conn.OpenAsync();
        await using OracleTransaction transaction = conn.BeginTransaction();
        long evidenciaId = await SiguienteSecuenciaAsync(conn, transaction, "SEQ_RL_MR_EVIDENCIAS");
        string sufijo = Guid.NewGuid().ToString("N");
        await EjecutarAsync(conn, transaction, @"
            INSERT INTO RL_MR_EVIDENCIAS (
                EVI_ID, EVI_NOMBRE_ARCHIVO, EVI_EXTENSION, EVI_TAMANO,
                EVI_HASH, EVI_RUTA, EVI_USR_CREACION
            ) VALUES (
                :id, :nombre, 'txt', 1, :hash, :ruta, :usuarioId
            )",
            new OracleParameter("id", evidenciaId),
            new OracleParameter("nombre", "bloque6-" + tipo + "-" + sufijo + ".txt"),
            new OracleParameter("hash", sufijo.PadRight(64, '0')),
            new OracleParameter("ruta", "/certificacion-oracle/bloque6/" + tipo + "/" + sufijo),
            new OracleParameter("usuarioId", usuarioId));
        await transaction.CommitAsync();

        return evidenciaId;
    }

    private async Task LimpiarDatosBloque4y6Async(DatosCiclo datos, IReadOnlyCollection<long> evidenciaExtraIds)
    {
        await using OracleConnection conn = CrearConexion();
        await conn.OpenAsync();
        await using OracleTransaction transaction = conn.BeginTransaction();
        try
        {
            await EjecutarAsync(conn, transaction, "DELETE FROM RL_AUDITORIA WHERE AUD_USR_ID = :id",
                new OracleParameter("id", datos.UsuarioId));
            await EjecutarAsync(conn, transaction, @"
                DELETE FROM RL_MR_EVIDENCIAS_VINCULOS
                 WHERE EVV_TIPO_ENTIDAD = 'CONTROL'
                   AND EVV_ENTIDAD_ID IN (SELECT CON_ID FROM RL_MR_CONTROLES_RIESGO WHERE CON_EVALUACION_ID = :id)",
                new OracleParameter("id", datos.EvaluacionId));
            foreach (long evidenciaId in evidenciaExtraIds)
            {
                await EjecutarAsync(conn, transaction, "DELETE FROM RL_MR_EVIDENCIAS WHERE EVI_ID = :id",
                    new OracleParameter("id", evidenciaId));
            }
            await EjecutarAsync(conn, transaction, @"
                DELETE FROM RL_MR_EVALUACIONES_CONTROL
                 WHERE ECO_CONTROL_ID IN (SELECT CON_ID FROM RL_MR_CONTROLES_RIESGO WHERE CON_EVALUACION_ID = :id)",
                new OracleParameter("id", datos.EvaluacionId));
            await EjecutarAsync(conn, transaction, @"
                DELETE FROM RL_MR_ACTIVIDADES
                 WHERE ACT_PLAN_ID IN (SELECT PLA_ID FROM RL_MR_PLANES WHERE PLA_EVALUACION_ID = :id)",
                new OracleParameter("id", datos.EvaluacionId));
            await EjecutarAsync(conn, transaction, "DELETE FROM RL_MR_PLANES WHERE PLA_EVALUACION_ID = :id",
                new OracleParameter("id", datos.EvaluacionId));
            await EjecutarAsync(conn, transaction, "DELETE FROM RL_MR_SENALES_ALERTA WHERE ALE_EVALUACION_ID = :id",
                new OracleParameter("id", datos.EvaluacionId));
            await EjecutarAsync(conn, transaction, "DELETE FROM RL_MR_AUTOMONITOREO WHERE MON_EVALUACION_ID = :id",
                new OracleParameter("id", datos.EvaluacionId));
            await EjecutarAsync(conn, transaction, "DELETE FROM RL_MR_CONTROLES_RIESGO WHERE CON_EVALUACION_ID = :id",
                new OracleParameter("id", datos.EvaluacionId));
            await EjecutarAsync(conn, transaction, "DELETE FROM RL_USUARIO_CAPACIDADES WHERE UCP_USR_ID = :id",
                new OracleParameter("id", datos.UsuarioId));
            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    private async Task EliminarUsuarioIntegracionAsync(long usuarioId, long rolId)
    {
        if (string.IsNullOrWhiteSpace(_connectionString)) return;
        await using OracleConnection conn = CrearConexion();
        await conn.OpenAsync();
        await using OracleTransaction transaction = conn.BeginTransaction();
        try
        {
            await EjecutarAsync(conn, transaction, "DELETE FROM RL_USUARIOS WHERE USR_ID = :id",
                new OracleParameter("id", usuarioId));
            await EjecutarAsync(conn, transaction, "DELETE FROM RL_ROLES WHERE ROL_ID = :id",
                new OracleParameter("id", rolId));
            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    private static Task UsarNuevaSesionAsync()
    {
        OracleConnection.ClearAllPools();
        return Task.CompletedTask;
    }

    private static async Task<string[]> ObtenerNombresAsync(OracleConnection conn, string sql)
    {
        var nombres = new List<string>();
        await using var cmd = new OracleCommand(sql, conn);
        await using OracleDataReader reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            nombres.Add(reader.GetString(0));
        }

        return nombres.ToArray();
    }

    private static async Task<int> ContarObjetoAsync(
        OracleConnection conn,
        string vista,
        string columna,
        string nombre)
    {
        if ((vista, columna) is not
            ("USER_TABLES", "TABLE_NAME") and not
            ("USER_SEQUENCES", "SEQUENCE_NAME") and not
            ("USER_INDEXES", "INDEX_NAME"))
        {
            throw new InvalidOperationException("Vista de metadatos no autorizada en la certificación.");
        }

        await using var cmd = new OracleCommand(
            $"SELECT COUNT(*) FROM {vista} WHERE {columna} = :nombre",
            conn)
        {
            BindByName = true
        };
        cmd.Parameters.Add(new OracleParameter("nombre", nombre));
        return Convert.ToInt32(await cmd.ExecuteScalarAsync());
    }

    private static async Task<int> ContarPorIdAsync(
        OracleConnection conn,
        string tabla,
        string columna,
        long id)
    {
        var destinos = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["RL_MR_FAMILIAS_FORMULARIO"] = "FAM_ID",
            ["RL_MR_VERSIONES_FORMULARIO"] = "VER_ID",
            ["RL_MR_RIESGOS"] = "RIE_ID",
            ["RL_MR_EVALUACIONES_RIESGO"] = "EVA_ID",
            ["RL_MR_PROYECCIONES_EVALUACION"] = "PROY_ID",
            ["RL_MR_FLUJOS_EVALUACION"] = "FLU_ID",
            ["RL_MR_EVIDENCIAS"] = "EVI_ID"
        };

        if (!destinos.TryGetValue(tabla, out string? columnaPermitida) ||
            !string.Equals(columnaPermitida, columna, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Destino no autorizado en la certificación Oracle.");
        }

        await using var cmd = new OracleCommand(
            $"SELECT COUNT(*) FROM {tabla} WHERE {columna} = :id",
            conn)
        {
            BindByName = true
        };
        cmd.Parameters.Add(new OracleParameter("id", id));
        return Convert.ToInt32(await cmd.ExecuteScalarAsync());
    }

    private static async Task<long> ObtenerVinculoIdAsync(OracleConnection conn, DatosCiclo datos)
    {
        await using var cmd = new OracleCommand(@"
            SELECT EVV_ID
              FROM RL_MR_EVIDENCIAS_VINCULOS
             WHERE EVV_EVIDENCIA_ID = :evidenciaId
               AND EVV_TIPO_ENTIDAD = 'EVALUACION'
               AND EVV_ENTIDAD_ID = :evaluacionId", conn)
        {
            BindByName = true
        };
        cmd.Parameters.Add(new OracleParameter("evidenciaId", datos.EvidenciaId));
        cmd.Parameters.Add(new OracleParameter("evaluacionId", datos.EvaluacionId));
        object? resultado = await cmd.ExecuteScalarAsync();
        return resultado is null ? 0 : Convert.ToInt64(resultado);
    }

    private static async Task<int> ContarVinculosAsync(OracleConnection conn, DatosCiclo datos)
    {
        await using var cmd = new OracleCommand(@"
            SELECT COUNT(*)
              FROM RL_MR_EVIDENCIAS_VINCULOS
             WHERE EVV_EVIDENCIA_ID = :evidenciaId
               AND EVV_TIPO_ENTIDAD = 'EVALUACION'
               AND EVV_ENTIDAD_ID = :evaluacionId", conn)
        {
            BindByName = true
        };
        cmd.Parameters.Add(new OracleParameter("evidenciaId", datos.EvidenciaId));
        cmd.Parameters.Add(new OracleParameter("evaluacionId", datos.EvaluacionId));
        return Convert.ToInt32(await cmd.ExecuteScalarAsync());
    }

    private static async Task<int> ContarAuditoriaAsync(OracleConnection conn, long vinculoId)
    {
        await using var cmd = new OracleCommand(@"
            SELECT COUNT(*)
              FROM RL_AUDITORIA
             WHERE AUD_TABLA = 'RL_MR_EVIDENCIAS_VINCULOS'
               AND AUD_REGISTRO_ID = :registroId
               AND AUD_ACCION = 'INSERT'", conn)
        {
            BindByName = true
        };
        cmd.Parameters.Add(new OracleParameter("registroId", vinculoId.ToString()));
        return Convert.ToInt32(await cmd.ExecuteScalarAsync());
    }

    private async Task<int> ContarAuditoriasVinculoAsync()
    {
        await using OracleConnection conn = CrearConexion();
        await conn.OpenAsync();
        await using var cmd = new OracleCommand(@"
            SELECT COUNT(*)
              FROM RL_AUDITORIA
             WHERE AUD_TABLA = 'RL_MR_EVIDENCIAS_VINCULOS'
               AND AUD_ACCION = 'VINCULAR_EVIDENCIA'", conn);
        return Convert.ToInt32(await cmd.ExecuteScalarAsync());
    }

    private static async Task<long> ObtenerUsuarioValidoAsync(
        OracleConnection conn,
        OracleTransaction transaction)
    {
        await using var cmd = new OracleCommand(@"
            SELECT USR_ID
              FROM RL_USUARIOS
             WHERE ROWNUM = 1", conn)
        {
            Transaction = transaction
        };
        object? resultado = await cmd.ExecuteScalarAsync();
        return resultado is null
            ? throw new InvalidOperationException("No existe un usuario válido para la certificación Oracle.")
            : Convert.ToInt64(resultado);
    }

    private static async Task<long> SiguienteSecuenciaAsync(
        OracleConnection conn,
        OracleTransaction transaction,
        string secuencia)
    {
        if (!SecuenciasModelo17.Contains(secuencia, StringComparer.Ordinal)
            && !SecuenciasConfiguracionCalculo.Contains(secuencia, StringComparer.Ordinal))
        {
            throw new InvalidOperationException("Secuencia no autorizada en la certificación Oracle.");
        }

        await using var cmd = new OracleCommand($"SELECT {secuencia}.NEXTVAL FROM DUAL", conn)
        {
            Transaction = transaction
        };
        return Convert.ToInt64(await cmd.ExecuteScalarAsync());
    }

    private async Task<DraftRaceFixture> CrearDraftRaceFixtureAsync(string escenario)
    {
        await using OracleConnection connection = CrearConexion();
        await connection.OpenAsync();
        await using OracleTransaction transaction = connection.BeginTransaction();
        long familiaId = await SiguienteSecuenciaAsync(connection, transaction, "SEQ_RL_MR_FAMILIAS");
        long versionId = await SiguienteSecuenciaAsync(connection, transaction, "SEQ_RL_MR_VERSIONES");
        long usuarioId = await ObtenerUsuarioValidoAsync(connection, transaction);
        string suffix = Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
        await EjecutarAsync(connection, transaction,
            "INSERT INTO RL_MR_FAMILIAS_FORMULARIO (FAM_ID,FAM_CODIGO,FAM_NOMBRE,FAM_ACTIVO,FAM_ARCHIVADA,FAM_FECHA_CREACION) VALUES (:id,:codigo,:nombre,1,0,SYSDATE)",
            new OracleParameter("id", familiaId),
            new OracleParameter("codigo", PrefijoPrueba + "RACE_" + escenario + "_" + suffix),
            new OracleParameter("nombre", "Familia race " + escenario));
        await EjecutarAsync(connection, transaction,
            "INSERT INTO RL_MR_VERSIONES_FORMULARIO (VER_ID,VER_FAMILIA_ID,VER_CODIGO,VER_VERSION,VER_JSON,VER_HASH,VER_ESTADO,VER_VIGENTE,VER_FECHA_CREACION,VER_USR_CREACION) VALUES (:id,:familia,:codigo,1,:json,:hash,'DRAFT',0,SYSDATE,:usr)",
            new OracleParameter("id", versionId),
            new OracleParameter("familia", familiaId),
            new OracleParameter("codigo", "RACE_" + escenario + "_" + suffix),
            CrearClob("json", "{\"sections\":[]}"),
            new OracleParameter("hash", ("RACE_" + suffix).PadRight(64, '0')),
            new OracleParameter("usr", usuarioId));
        await transaction.CommitAsync();
        return new DraftRaceFixture(familiaId, versionId, usuarioId);
    }

    private static async Task BloquearFamiliaAsync(
        OracleConnection connection,
        OracleTransaction transaction,
        long familiaId)
    {
        await using var command = new OracleCommand(
            "SELECT FAM_ID FROM RL_MR_FAMILIAS_FORMULARIO WHERE FAM_ID=:id FOR UPDATE",
            connection)
        {
            BindByName = true,
            Transaction = transaction
        };
        command.Parameters.Add(new OracleParameter("id", familiaId));
        Assert.Equal(familiaId, Convert.ToInt64(await command.ExecuteScalarAsync()));
    }

    private async Task LimpiarDraftRaceFixtureAsync(DraftRaceFixture fixture)
    {
        await using OracleConnection connection = CrearConexion();
        await connection.OpenAsync();
        await EjecutarAsync(connection,
            "DELETE FROM RL_AUDITORIA WHERE AUD_TABLA='RL_MR_VERSIONES_FORMULARIO' AND AUD_REGISTRO_ID=:id",
            new OracleParameter("id", fixture.VersionId.ToString()));
        await EjecutarAsync(connection,
            "DELETE FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=:id",
            new OracleParameter("id", fixture.VersionId));
        await EjecutarAsync(connection,
            "DELETE FROM RL_MR_FAMILIAS_FORMULARIO WHERE FAM_ID=:id",
            new OracleParameter("id", fixture.FamiliaId));
    }

    private async Task<long> CrearFamiliaSinteticaAsync(string codigo)
    {
        await using OracleConnection conn = CrearConexion();
        await conn.OpenAsync();
        await using OracleTransaction trans = conn.BeginTransaction();
        long id = await SiguienteSecuenciaAsync(conn, trans, "SEQ_RL_MR_FAMILIAS");
        await EjecutarAsync(conn, trans,
            "INSERT INTO RL_MR_FAMILIAS_FORMULARIO (FAM_ID,FAM_CODIGO,FAM_NOMBRE,FAM_ACTIVO,FAM_ARCHIVADA) VALUES (:id,:codigo,:nombre,1,0)",
            new OracleParameter("id", id), new OracleParameter("codigo", codigo), new OracleParameter("nombre", "Familia sintética " + codigo));
        await trans.CommitAsync();
        return id;
    }

    private static string CrearFuenteCanonicaSintetica()
    {
        (string Code, int Count)[] inventory =
        [
            ("MR_AREA_PRINCIPAL", 22), ("MR_AREA_RESPONSABLE", 35), ("MR_AREA_CONSOLIDADA", 1),
            ("MR_TIPO_RIESGO", 12), ("MR_FRECUENCIA_1_5", 5), ("MR_IMPACTO_1_5", 5),
            ("MR_REGIMEN_AFECTADO", 7), ("MR_EFECTIVIDAD_CONTROLES", 6), ("MR_RESPUESTA_RIESGO", 4)
        ];
        var catalogs = new JsonArray();
        foreach ((string code, int count) in inventory)
        {
            var items = new JsonArray();
            for (int i = 1; i <= count; i++)
                items.Add(new JsonObject { ["codigo"] = code + "_" + i.ToString("D2"), ["valor"] = "Synthetic " + i, ["orden"] = i, ["metadata"] = new JsonObject { ["source"] = "Oracle XE integration fixture" } });
            catalogs.Add(new JsonObject { ["codigo"] = code, ["nombre"] = "Synthetic " + code, ["elementos"] = items, ["metadata"] = new JsonObject { ["fixture"] = true } });
        }
        var fields = new JsonArray(
            new JsonObject { ["campoCanonicoId"] = 3, ["clave"] = "area", ["etiqueta"] = "Área", ["tipo"] = "selector-catalogo", ["codigoCatalogo"] = "MR_AREA_PRINCIPAL" },
            new JsonObject { ["campoCanonicoId"] = 14, ["clave"] = "dueno", ["etiqueta"] = "Dueño", ["tipo"] = "texto" });
        return new JsonObject { ["secciones"] = new JsonArray(new JsonObject { ["campos"] = fields }), ["catalogos"] = catalogs }.ToJsonString();
    }

    private static string CrearFuenteOnceCatalogosSintetica()
    {
        (string Code, int Count)[] inventory =
        [
            ("MR_AREA_PRINCIPAL", 22), ("MR_AREA_RESPONSABLE", 35), ("MR_AREA_CONSOLIDADA", 1),
            ("MR_TIPO_RIESGO", 12), ("MR_FRECUENCIA_1_5", 5), ("MR_IMPACTO_1_5", 5),
            ("MR_REGIMEN_AFECTADO", 7), ("MR_EFECTIVIDAD_CONTROLES", 6), ("MR_RESPUESTA_RIESGO", 4),
            ("MON_ESTADO_RIESGO", 3), ("MON_ESTADO_CONTROL", 3)
        ];
        var catalogs = new JsonArray();
        foreach ((string code, int count) in inventory)
        {
            var elements = new JsonArray();
            for (int index = 1; index <= count; index++)
                elements.Add(new JsonObject
                {
                    ["codigo"] = code + "_" + index.ToString("D2"),
                    ["valor"] = "Synthetic " + index,
                    ["orden"] = index,
                    ["metadata"] = new JsonObject { ["source"] = "Oracle XE Level 3 fixture" }
                });
            catalogs.Add(new JsonObject
            {
                ["codigo"] = code,
                ["nombre"] = "Synthetic " + code,
                ["elementos"] = elements,
                ["metadata"] = new JsonObject { ["fixture"] = true }
            });
        }
        return new JsonObject { ["catalogos"] = catalogs }.ToJsonString();
    }

    private static string AgregarCatalogo(string definicionJson, string codigo)
    {
        JsonObject root = JsonNode.Parse(definicionJson)!.AsObject();
        root["catalogos"]!.AsArray().Add(new JsonObject
        {
            ["codigo"] = codigo,
            ["nombre"] = "Catálogo sintético adicional",
            ["extension"] = new JsonObject { ["fixture"] = "dynamic-growth" },
            ["elementos"] = new JsonArray(
                new JsonObject { ["codigo"] = "UNO", ["valor"] = "Opción uno", ["orden"] = 1 },
                new JsonObject { ["codigo"] = "DOS", ["valor"] = "Opción dos", ["orden"] = 2 })
        });
        return root.ToJsonString();
    }

    private static string AgregarCatalogoEnMapaAnidado(string definicionJson, string codigo)
    {
        JsonObject root = JsonNode.Parse(definicionJson)!.AsObject();
        if (root["definicionFormulario"] is JsonObject definicion
            && definicion["catalogos"] is JsonObject catalogosAnidados)
        {
            catalogosAnidados.Add(codigo, new JsonObject
            {
                ["codigo"] = codigo,
                ["nombre"] = "Catálogo sintético adicional",
                ["extension"] = new JsonObject { ["fixture"] = "dynamic-growth" },
                ["elementos"] = new JsonArray(
                    new JsonObject { ["codigo"] = "UNO", ["valor"] = "Opción uno", ["orden"] = 1 },
                    new JsonObject { ["codigo"] = "DOS", ["valor"] = "Opción dos", ["orden"] = 2 })
            });
            return root.ToJsonString();
        }

        JsonArray catalogosOriginales = (JsonArray)root["catalogos"]!.DeepClone();
        JsonNode secciones = root["secciones"]!.DeepClone();
        root.Remove("catalogos");
        root.Remove("secciones");

        var catalogos = new JsonObject();
        foreach (JsonObject catalogo in catalogosOriginales.Select(item => item!.AsObject()))
            catalogos.Add(catalogo["codigo"]!.GetValue<string>(), catalogo.DeepClone());

        catalogos.Add(codigo, new JsonObject
        {
            ["codigo"] = codigo,
            ["nombre"] = "Catálogo sintético adicional",
            ["extension"] = new JsonObject { ["fixture"] = "dynamic-growth" },
            ["elementos"] = new JsonArray(
                new JsonObject { ["codigo"] = "UNO", ["valor"] = "Opción uno", ["orden"] = 1 },
                new JsonObject { ["codigo"] = "DOS", ["valor"] = "Opción dos", ["orden"] = 2 })
        });

        root["definicionFormulario"] = new JsonObject
        {
            ["secciones"] = secciones,
            ["catalogos"] = catalogos
        };
        return root.ToJsonString();
    }

    private static async Task AssertMetadatosCatalogosGuardadosAsync(
        OracleConnection connection, string submitted, string stored, IEnumerable<string> newCodes)
    {
        JsonNode expected = JsonNode.Parse(submitted)!;
        foreach (string code in newCodes)
        {
            await using var lookup = new OracleCommand(
                """
                SELECT c.CAT_ID, r.CREV_VERSION, r.CREV_HASH, r.CREV_SNAPSHOT_JSON
                  FROM RL_MR_CATALOGOS c
                  JOIN RL_MR_CATALOGOS_REVISIONES r ON r.CREV_CATALOGO_ID=c.CAT_ID
                 WHERE c.CAT_CODIGO=:codigo AND c.CAT_ACTIVO=1
                """, connection);
            lookup.Parameters.Add(new OracleParameter("codigo", code));
            await using OracleDataReader reader = await lookup.ExecuteReaderAsync();
            Assert.True(await reader.ReadAsync());
            Assert.Equal(1, reader.GetInt32(1));
            Assert.Equal(HashSha256(reader.GetString(3)), reader.GetString(2));
            expected["definicionFormulario"]!["catalogos"]![code]!["metadatosOriginales"] = new JsonObject
            {
                ["catalogoId"] = reader.GetInt64(0),
                ["catalogoVersion"] = reader.GetInt32(1),
                ["catalogoHash"] = reader.GetString(2)
            };
            Assert.False(await reader.ReadAsync());
        }
        Assert.True(JsonNode.DeepEquals(expected, JsonNode.Parse(stored)),
            "El JSON guardado debe conservar exactamente el diseño y añadir solo la identidad física verificada.");
    }

    private static string HashSha256(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();

    private OracleConnection CrearConexion()
    {
        var builder = new OracleConnectionStringBuilder(_connectionString!)
        {
            ConnectionTimeout = 30
        };
        return new OracleConnection(builder.ConnectionString);
    }

    private static OracleParameter CrearClob(string nombre, string valor) =>
        new(nombre, OracleDbType.Clob) { Value = valor };

    private static async Task EjecutarAsync(
        OracleConnection conn,
        OracleTransaction transaction,
        string sql,
        params OracleParameter[] parameters)
    {
        await using var cmd = new OracleCommand(sql, conn)
        {
            BindByName = true,
            Transaction = transaction
        };
        cmd.Parameters.AddRange(parameters);
        await cmd.ExecuteNonQueryAsync();
    }

    private static async Task EjecutarAsync(
        OracleConnection conn,
        string sql,
        params OracleParameter[] parameters)
    {
        await using var cmd = new OracleCommand(sql, conn) { BindByName = true };
        cmd.Parameters.AddRange(parameters);
        await cmd.ExecuteNonQueryAsync();
    }

    private static async Task<object?> ObtenerEscalarAsync(
        OracleConnection conn,
        string sql,
        params OracleParameter[] parameters)
    {
        await using var cmd = new OracleCommand(sql, conn) { BindByName = true };
        cmd.Parameters.AddRange(parameters);
        return await cmd.ExecuteScalarAsync();
    }

    private sealed record DatosCiclo(
        long FamiliaId,
        long VersionId,
        long RiesgoId,
        long EvaluacionId,
        long ProyeccionId,
        long FlujoId,
        long EvidenciaId,
        long UsuarioId);

    private sealed record DraftRaceFixture(long FamiliaId, long VersionId, long UsuarioId);

    private sealed class AuditoriaFallaDespuesDeInsertar : IAuditoriaRepository
    {
        private readonly IAuditoriaRepository _inner;

        public AuditoriaFallaDespuesDeInsertar(IAuditoriaRepository inner)
        {
            _inner = inner;
        }

        public Task RegistrarAsync(
            string tabla,
            string registroId,
            string accion,
            string? datosAnt,
            string? datosNvo,
            long? usrId,
            string? email,
            string? ip,
            string? modulo) =>
            _inner.RegistrarAsync(
                tabla,
                registroId,
                accion,
                datosAnt,
                datosNvo,
                usrId,
                email,
                ip,
                modulo);

        public async Task RegistrarAsync(
            OracleConnection connection,
            OracleTransaction? transaction,
            string tabla,
            string registroId,
            string accion,
            string? datosAnt,
            string? datosNvo,
            long? usrId,
            string? email,
            string? ip,
            string? modulo)
        {
            await _inner.RegistrarAsync(
                connection,
                transaction,
                tabla,
                registroId,
                accion,
                datosAnt,
                datosNvo,
                usrId,
                email,
                ip,
                modulo);

            throw new InvalidOperationException("Fallo controlado posterior a la auditoría.");
        }

        public Task<(List<AuditoriaDto> Datos, int Total)> ObtenerBitacoraPaginadaAsync(
            int pagina,
            int limite,
            string? buscar,
            string? accion,
            string? modulo,
            string? tabla,
            DateTime? fechaInicio,
            DateTime? fechaFin) =>
            _inner.ObtenerBitacoraPaginadaAsync(
                pagina,
                limite,
                buscar,
                accion,
                modulo,
                tabla,
                fechaInicio,
                fechaFin);
    }
}

[AttributeUsage(AttributeTargets.Method)]
public sealed class MatricesOracleRequiredFactAttribute : FactAttribute
{
    public MatricesOracleRequiredFactAttribute()
    {
        if (!string.Equals(Environment.GetEnvironmentVariable("RL_ORACLE_INTEGRATION_REQUIRED"), "true", StringComparison.OrdinalIgnoreCase))
        {
            Skip = "Requiere el paso de integración Oracle XE de Matrices (RL_ORACLE_INTEGRATION_REQUIRED=true).";
        }
    }
}

