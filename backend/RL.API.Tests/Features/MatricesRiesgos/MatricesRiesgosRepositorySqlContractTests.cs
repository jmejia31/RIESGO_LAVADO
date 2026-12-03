using System;
using System.IO;
using Xunit;

namespace RL.API.Tests.Features.MatricesRiesgos;

public sealed class MatricesRiesgosRepositorySqlContractTests
{
    [Fact]
    public void ActualizarEvaluacion_NoUsaNombreLegacySingularDeFlujos()
    {
        string source = LeerRepositorioMatrices();

        Assert.DoesNotContain("RL_MR_FLUJO_EVALUACION", source, StringComparison.Ordinal);
        Assert.Contains("RL_MR_FLUJOS_EVALUACION", source, StringComparison.Ordinal);
    }

    [Fact]
    public void CrearBorrador_UsaBibliotecaPersistenteYReservaMP01V1ParaBootstrapInicial()
    {
        string source = LeerRepositorioMatrices();
        int crear = source.IndexOf("public Task<long> CrearBorradorFormularioAsync", StringComparison.Ordinal);
        int insertar = source.IndexOf("INSERT INTO RL_MR_VERSIONES_FORMULARIO", crear, StringComparison.Ordinal);
        int biblioteca = source.IndexOf("LeerCatalogosBibliotecaAsync(conn, trans)", crear, StringComparison.Ordinal);
        int bootstrap = source.IndexOf("AsegurarBibliotecaCanonicaAsync(conn, trans, usuarioId)", crear, StringComparison.Ordinal);

        Assert.True(crear >= 0 && bootstrap > crear && biblioteca > bootstrap && insertar > biblioteca,
            "La creación de versión debe leer la biblioteca persistente e integrarla antes de insertar el borrador.");
        Assert.Contains("AsegurarBibliotecaCanonicaAsync", source, StringComparison.Ordinal);
        Assert.Contains("CatalogosPlantillaInstitucional.SeleccionarFuente(candidatas)", source, StringComparison.Ordinal);
        Assert.Contains("InventarioCatalogosInicial.Keys.All(disponibles.Contains)", source, StringComparison.Ordinal);
        Assert.Contains("v.VER_VERSION = :version", source, StringComparison.Ordinal);
        Assert.Contains("new OracleParameter(\"familiaCodigo\", \"MP01\")", source, StringComparison.Ordinal);
        Assert.Contains("new OracleParameter(\"version\", 1)", source, StringComparison.Ordinal);
        Assert.Contains("incorporarCatalogosInstitucionales: false", source, StringComparison.Ordinal);
    }

    [Fact]
    public void GuardadoDeBorrador_PersisteCatalogosEnLaMismaTransaccionYProtegeRevisionesObsoletas()
    {
        string source = LeerRepositorioMatrices();
        int actualizar = source.IndexOf("public async Task<bool> ActualizarBorradorFormularioAsync", StringComparison.Ordinal);
        int hashPersistido = source.IndexOf("SELECT VER_FAMILIA_ID, VER_ESTADO, VER_VIGENTE, VER_JSON, VER_HASH", actualizar, StringComparison.Ordinal);
        int recuperarReintento = source.IndexOf("PersistirCambiosCatalogoAsync(conn, trans, jsonAnterior, jsonConfig, usuarioId, versionId, hashPersistido)", actualizar, StringComparison.Ordinal);
        int guard = source.IndexOf("CatalogosTienenCambios(jsonAnterior, jsonConfig, out bool requiereBootstrapCanonico)", actualizar, StringComparison.Ordinal);
        int bootstrapGuard = source.IndexOf("if (requiereBootstrapCanonico)", guard, StringComparison.Ordinal);
        int bootstrap = source.IndexOf("AsegurarBibliotecaCanonicaAsync(conn, trans, usuarioId)", bootstrapGuard, StringComparison.Ordinal);
        int persistir = source.IndexOf("await PersistirCambiosCatalogoAsync(conn, trans, jsonAnterior, jsonConfig, usuarioId, versionId, hashPersistido)", bootstrapGuard, StringComparison.Ordinal);
        int actualizarJson = source.IndexOf("UPDATE RL_MR_VERSIONES_FORMULARIO", persistir, StringComparison.Ordinal);
        int helper = source.IndexOf("private static bool CatalogosTienenCambios", StringComparison.Ordinal);
        Assert.True(actualizar >= 0 && hashPersistido > actualizar && recuperarReintento > hashPersistido && guard > recuperarReintento && bootstrapGuard > guard && bootstrap > bootstrapGuard
            && persistir > bootstrap && actualizarJson > persistir && helper > 0,
            "El guardado y el reintento deben verificar VER_HASH y reconciliar snapshots del borrador dentro de la transacción, reservando el bootstrap MP01 para cambios canónicos.");
        Assert.Contains("SnapshotsEquivalentes(nuevo.Codigo, anterior.Snapshot, nuevo.Snapshot)", source, StringComparison.Ordinal);
        Assert.Contains("InventarioCatalogosInicial.ContainsKey(nuevo.Codigo)", source, StringComparison.Ordinal);
        Assert.Contains("InsertarRevisionCatalogoAsync", source, StringComparison.Ordinal);
        Assert.Contains("RegistrarAuditoriaCatalogoAsync", source, StringComparison.Ordinal);
        Assert.Contains("hashPersistido, CalcularHash(jsonAnterior)", source, StringComparison.Ordinal);
        Assert.Contains("versionId, hashPersistido", source, StringComparison.Ordinal);
        Assert.Contains("ExisteAltaCatalogoAutorizadaAsync", source, StringComparison.Ordinal);
        Assert.Contains("CATALOG_CREATED_FROM_DRAFT", source, StringComparison.Ordinal);
        Assert.Contains("hashDefinicionOrigen", source, StringComparison.Ordinal);
        Assert.Contains("accion is \"INSERT\" or \"UPDATE\"", source, StringComparison.Ordinal);
        Assert.Contains("vuelva a abrir la versión antes de actualizarlo", source, StringComparison.Ordinal);
        Assert.Contains("await trans.RollbackAsync()", source, StringComparison.Ordinal);
    }

    [Fact]
    public void CrearVersion_NoPromueveSnapshotsJsonDeLaUltimaVersionDeLaFamilia()
    {
        string source = LeerRepositorioMatrices();

        Assert.DoesNotContain("LeerUltimaDefinicionFamiliaAsync", source, StringComparison.Ordinal);
        Assert.DoesNotContain("CombinarFaltantes", source, StringComparison.Ordinal);
        Assert.Contains("LeerCatalogosBibliotecaAsync(conn, trans)", source, StringComparison.Ordinal);
    }

    [Fact]
    public void BibliotecaCatalogos_SeleccionaUltimaRevisionConSintaxisOracleXe11g()
    {
        string source = LeerRepositorioMatrices();
        int inicio = source.IndexOf("private async Task<IReadOnlyList<string>> LeerCatalogosBibliotecaAsync", StringComparison.Ordinal);
        int fin = source.IndexOf("private sealed record RevisionCatalogo", inicio, StringComparison.Ordinal);
        string consultaBiblioteca = source[inicio..fin];

        Assert.DoesNotContain("FETCH FIRST", source, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("ROW_NUMBER() OVER (PARTITION BY r.CREV_CATALOGO_ID", source, StringComparison.Ordinal);
        Assert.Contains("SELECT MAX(r2.CREV_VERSION)", source, StringComparison.Ordinal);
        Assert.Contains("r2.CREV_CATALOGO_ID = r.CREV_CATALOGO_ID", source, StringComparison.Ordinal);
        Assert.Contains("EXISTS (SELECT 1 FROM RL_MR_CATALOGOS_REVISIONES r", consultaBiblioteca, StringComparison.Ordinal);
    }

    [Fact]
    public void ActualizarEvaluacion_ObtieneEstadoPersistidoConHelperCanonicoDespuesDelLock()
    {
        string source = LeerRepositorioMatrices();

        Assert.Contains(
            "string estadoPersistido = await ObtenerEstadoActualAsync(conn, trans, dto.EvaId);",
            source,
            StringComparison.Ordinal);
        Assert.Contains("FOR UPDATE", source, StringComparison.Ordinal);
    }

    [Fact]
    public void ConsolidadoNormalizaPaginaAntesDeConstruirOffset()
    {
        string source = LeerRepositorioMatrices();
        int normalizacion = source.IndexOf("PaginacionEvaluacionesHelper.CalcularPaginaEfectiva", StringComparison.Ordinal);
        int offset = source.IndexOf("int offset = (paginaNormalizada - 1) * tamanoPagina;", StringComparison.Ordinal);

        Assert.True(normalizacion >= 0);
        Assert.True(offset >= 0);
        Assert.True(normalizacion < offset);
    }

    [Fact]
    public void ConsolidadoPaginado_ProyectaLaConsultaInternaSinAliasFueraDeAlcance()
    {
        string source = LeerRepositorioMatrices();

        Assert.Contains(
            "SELECT base.*, ROWNUM AS CONSOLIDADO_ROWNUM",
            source,
            StringComparison.Ordinal);
        Assert.Contains(") base", source, StringComparison.Ordinal);
        Assert.DoesNotContain(
            "SELECT {columnas}, ROWNUM AS CONSOLIDADO_ROWNUM",
            source,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Consolidado_ProyectaTodasLasEvaluacionesActivasConSuEstadoActual()
    {
        string source = LeerRepositorioMatrices();
        int selectorStart = source.IndexOf("ConstruirFuenteConsolidado() =>", StringComparison.Ordinal);
        Assert.True(selectorStart >= 0);
        string selector = source[selectorStart..];

        Assert.Contains("FROM RL_MR_EVALUACIONES_RIESGO e", selector, StringComparison.Ordinal);
        Assert.Contains("JOIN RL_MR_RIESGOS r", selector, StringComparison.Ordinal);
        Assert.Contains("LEFT JOIN RL_MR_PROYECCIONES_EVALUACION p", selector, StringComparison.Ordinal);
        Assert.Contains("LEFT JOIN (", selector, StringComparison.Ordinal);
        Assert.Contains("e.EVA_ID AS PROY_EVALUACION_ID", selector, StringComparison.Ordinal);
        Assert.Contains("NVL(p.PROY_CODIGO_RIESGO, r.RIE_CODIGO)", selector, StringComparison.Ordinal);
        Assert.Contains("NVL(f.FLU_ESTADO, 'BORRADOR') AS PROY_ESTADO_EVALUACION", selector, StringComparison.Ordinal);
        Assert.Contains("PARTITION BY flujo.FLU_EVALUACION_ID", selector, StringComparison.Ordinal);
        Assert.Contains("ORDER BY flujo.FLU_FECHA DESC, flujo.FLU_ID DESC", selector, StringComparison.Ordinal);
        Assert.Contains("WHERE estado_actual.FLUJO_RN = 1", selector, StringComparison.Ordinal);
        Assert.Contains("WHERE e.EVA_ACTIVO = 1", selector, StringComparison.Ordinal);
        Assert.DoesNotContain("WHERE estado_actual.FLU_ESTADO = 'APROBADA'", selector, StringComparison.Ordinal);
        Assert.DoesNotContain("PARTITION BY candidatas.EVA_RIESGO_ID", selector, StringComparison.Ordinal);
        Assert.DoesNotContain("WHERE aprobadas.APROBADA_RN = 1", selector, StringComparison.Ordinal);
    }

    [Fact]
    public void Consolidado_ListaYExportacionCompartenFuenteOficial()
    {
        string source = LeerRepositorioMatrices();
        Assert.Equal(3, Cuenta(source, "ConstruirFuenteConsolidado()"));
    }

    [Fact]
    public void ResumenOperativo_ConservaSuFuenteDeEvaluacionesActivasSeparadaDelConsolidadoBlock10()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "RIESGO_LAVADO.sln"))) directory = directory.Parent;
        Assert.NotNull(directory);
        string source = File.ReadAllText(Path.Combine(directory!.FullName, "backend", "RL.API", "Features", "MatricesRiesgos", "Persistence", "MatricesRiesgosMonitoreoRepository.cs"));
        Assert.Contains("WITH CONSOLIDADO_OFICIAL AS {MatricesRiesgosRepository.ConstruirFuenteMonitoreo()}", source, StringComparison.Ordinal);
        Assert.Contains("FROM CONSOLIDADO_OFICIAL WHERE UPPER(PROY_NIVEL_RESIDUAL)", source, StringComparison.Ordinal);

        string repository = LeerRepositorioMatrices();
        Assert.Contains("internal static string ConstruirFuenteMonitoreo()", repository, StringComparison.Ordinal);
        Assert.DoesNotContain("AND estado_actual.FLU_ESTADO = 'APROBADA'", repository[repository.IndexOf("ConstruirFuenteMonitoreo()", StringComparison.Ordinal)..], StringComparison.Ordinal);
    }

    private static int Cuenta(string source, string value)
    {
        int count = 0;
        int index = 0;
        while ((index = source.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }
        return count;
    }

    private static string LeerRepositorioMatrices()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "RIESGO_LAVADO.sln")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        string path = Path.Combine(
            directory!.FullName,
            "backend",
            "RL.API",
            "Features",
            "MatricesRiesgos",
            "Persistence",
            "MatricesRiesgosRepository.cs");

        Assert.True(File.Exists(path), $"No se encontró el repositorio de Matrices en {path}.");
        return File.ReadAllText(path);
    }
}
