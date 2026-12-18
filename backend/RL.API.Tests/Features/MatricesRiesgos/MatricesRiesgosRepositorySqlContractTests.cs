using System;
using System.IO;
using Xunit;

namespace RL.API.Tests.Features.MatricesRiesgos;

public sealed class MatricesRiesgosRepositorySqlContractTests
{
    [Fact]
    public void OpcionesDeEvaluaciones_ClasificanElContratoExactoDeCadaVersion()
    {
        string source = LeerRepositorioMatrices();
        int start = source.IndexOf(
            "private async Task<EvaluacionesConsolidadasOpcionesDto> CargarOpcionesEvaluacionesConsolidadasAsync",
            StringComparison.Ordinal);
        Assert.True(start >= 0, "No se encontró la consulta de opciones de Evaluaciones.");

        int end = source.IndexOf("\n    private ", start + 1, StringComparison.Ordinal);
        string method = end > start ? source[start..end] : source[start..];
        Assert.Contains("v.VER_JSON", method, StringComparison.Ordinal);
        Assert.Contains("FUS_VERSION_FORMULARIO_ID = v.VER_ID", method, StringComparison.Ordinal);
        Assert.Contains("EvaluationCalculationContractClassifier", method, StringComparison.Ordinal);
        Assert.Contains("IncluyeIndicadoresCalculoInstitucional = calculationMode == EvaluationCalculationMode.InstitucionalLegacy", method, StringComparison.Ordinal);
        Assert.Contains("WHERE v.VER_FAMILIA_ID = :familiaId", method, StringComparison.Ordinal);
        Assert.DoesNotContain("MATRIZ_RIESGOS_LAFT", method, StringComparison.Ordinal);
    }

    [Fact]
    public void ActualizarEvaluacion_NoUsaNombreLegacySingularDeFlujos()
    {
        string source = LeerRepositorioMatrices();

        Assert.DoesNotContain("RL_MR_FLUJO_EVALUACION", source, StringComparison.Ordinal);
        Assert.Contains("RL_MR_FLUJOS_EVALUACION", source, StringComparison.Ordinal);
    }

    [Fact]
    public void CrearBorrador_RespetaOrdenDeLocksYNoCopiaBibliotecaAutomaticamente()
    {
        string source = LeerRepositorioMatrices();
        int crear = source.IndexOf("public Task<long> CrearBorradorFormularioAsync", StringComparison.Ordinal);
        int lockBiblioteca = source.IndexOf("LockCatalogIdentityWritesAsync(", crear, StringComparison.Ordinal);
        int lockFamilia = source.IndexOf("FROM RL_MR_FAMILIAS_FORMULARIO", crear, StringComparison.Ordinal);
        int insertar = source.IndexOf("INSERT INTO RL_MR_VERSIONES_FORMULARIO", crear, StringComparison.Ordinal);
        string cuerpoCrear = source[crear..insertar];

        Assert.True(crear >= 0 && lockBiblioteca > crear && lockFamilia > lockBiblioteca && insertar > lockFamilia,
            "La creación/clonación debe respetar el orden biblioteca -> familia -> inserción.");
        Assert.DoesNotContain("FusionarBibliotecaAprobadaAsync(", cuerpoCrear, StringComparison.Ordinal);
        Assert.Contains("BloquearAsociacionesCatalogoAsync(", cuerpoCrear, StringComparison.Ordinal);
        Assert.DoesNotContain("AsegurarBibliotecaCanonicaAsync", source, StringComparison.Ordinal);
        Assert.DoesNotContain("WHERE f.FAM_CODIGO = 'MP01' AND v.VER_VERSION = 1", source, StringComparison.Ordinal);
        Assert.Contains("c.CAT_ACTIVO=1 AND c.CAT_ESTADO IN ('APPROVED','LEGACY_REVIEW')", source, StringComparison.Ordinal);
        Assert.DoesNotContain("c.CAT_ESTADO IN ('APPROVED','LEGACY_REVIEW','DRAFT')", source, StringComparison.Ordinal);
    }

    [Fact]
    public void GuardadoDeBorrador_PersisteCatalogosEnLaMismaTransaccionYProtegeRevisionesObsoletas()
    {
        string source = LeerRepositorioMatrices();
        int actualizar = source.IndexOf("public async Task<bool> ActualizarBorradorFormularioAsync", StringComparison.Ordinal);
        Assert.True(actualizar >= 0, "No se encontró el método de guardado del borrador.");
        int fin = source.IndexOf("private static async Task BloquearCatalogosDelGuardadoAsync", actualizar, StringComparison.Ordinal);
        Assert.True(fin > actualizar, "No se encontró el límite del método de guardado.");

        // Comparar el contrato dentro del método, sin depender de saltos de línea o indentación.
        string guardado = string.Concat(source[actualizar..fin].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        const string llamada = "awaitPersistirCambiosCatalogoAsync(conn,trans,jsonAnterior,jsonConfig,usuarioId,versionId,hashPersistido,cancellationToken:cancellationToken);";
        const string cancelar = "cancellationToken.ThrowIfCancellationRequested();";
        const string commit = "awaittrans.CommitAsync();";

        Assert.Equal(1, Cuenta(guardado, llamada));
        Assert.Equal(2, Cuenta(guardado, commit));
        int transaccion = guardado.IndexOf("awaitusingvartrans=conn.BeginTransaction();", StringComparison.Ordinal);
        int hashPersistido = guardado.IndexOf("SELECTVER_FAMILIA_ID,VER_ESTADO,VER_VIGENTE,VER_JSON,VER_HASH", StringComparison.Ordinal);
        int validarHash = guardado.IndexOf("if(!string.Equals(hashPersistido,CalcularHash(jsonAnterior),StringComparison.OrdinalIgnoreCase))", StringComparison.Ordinal);
        int hashEsperado = guardado.IndexOf("if(!string.Equals(hashPersistido,hashEsperado,StringComparison.OrdinalIgnoreCase))", StringComparison.Ordinal);
        int verificarReintento = guardado.IndexOf("&&awaitBajasYaConfirmadasAsync(", StringComparison.Ordinal);
        int retornoReintento = guardado.IndexOf("awaittrans.RollbackAsync();returntrue;", StringComparison.Ordinal);
        int bloquear = guardado.IndexOf("awaitBloquearCatalogosDelGuardadoAsync(conn,trans,", StringComparison.Ordinal);
        int retirar = guardado.IndexOf("awaitRetirarCatalogosSolicitadosAsync(conn,trans,", StringComparison.Ordinal);
        int persistir = guardado.IndexOf(llamada, StringComparison.Ordinal);
        int proyectar = guardado.IndexOf("stringjsonPersistido=awaitAgregarMetadatosPersistidosAsync(conn,trans,", StringComparison.Ordinal);
        int actualizarJson = guardado.IndexOf("UPDATERL_MR_VERSIONES_FORMULARIOSETVER_JSON=:jsonConfig,VER_HASH=:hash", StringComparison.Ordinal);
        int comandoJson = guardado.IndexOf("awaitusingvarcmd=CrearComando(sql,conn,trans);", StringComparison.Ordinal);
        int ejecutarJson = guardado.IndexOf("awaitcmd.ExecuteNonQueryAsync(cancellationToken)", StringComparison.Ordinal);
        int cancelarSinCambios = guardado.IndexOf(cancelar, persistir + llamada.Length, StringComparison.Ordinal);
        int commitSinCambios = guardado.IndexOf(commit, StringComparison.Ordinal);
        int cancelarGuardado = guardado.LastIndexOf(cancelar, StringComparison.Ordinal);
        int commitGuardado = guardado.LastIndexOf(commit, StringComparison.Ordinal);

        Assert.True(transaccion >= 0 && hashPersistido > transaccion && validarHash > hashPersistido
            && hashEsperado > validarHash && verificarReintento > hashEsperado && retornoReintento > verificarReintento
            && bloquear > retornoReintento && retirar > bloquear && persistir > retirar && proyectar > persistir
            && cancelarSinCambios > proyectar && commitSinCambios > cancelarSinCambios && actualizarJson > commitSinCambios
            && comandoJson > actualizarJson && ejecutarJson > comandoJson
            && cancelarGuardado > ejecutarJson && commitGuardado > cancelarGuardado,
            "El reintento y el guardado deben validar VER_HASH, persistir catálogos y comprobar cancelación antes de confirmar la misma transacción.");
        Assert.Contains("catch{awaittrans.RollbackAsync();throw;}", guardado, StringComparison.Ordinal);
        Assert.Contains("SnapshotsEquivalentes(nuevo.Codigo, anterior.Snapshot, nuevo.Snapshot)", source, StringComparison.Ordinal);
        Assert.DoesNotContain("InventarioCatalogosInicial", source, StringComparison.Ordinal);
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
        int fusion = source.IndexOf("FusionarBibliotecaAprobadaAsync(", StringComparison.Ordinal);
        int physicalLibrary = source.IndexOf("FROM RL_MR_CATALOGOS c JOIN RL_MR_CATALOGOS_REVISIONES", fusion, StringComparison.Ordinal);
        Assert.True(fusion >= 0 && physicalLibrary > fusion,
            "Las nuevas versiones deben consultar la biblioteca física global, no inferirla de otra familia.");
    }

    [Fact]
    public void AltaCatalogo_ReservaCodigosRetiradosYRechazaVariantesFisicas()
    {
        string source = LeerRepositorioCatalogos();
        int start = source.IndexOf("public async Task<long> CrearCatalogoMatricesAsync", StringComparison.Ordinal);
        int end = source.IndexOf("public async Task<long> CrearVersionCatalogoAsync", start, StringComparison.Ordinal);
        string create = source[start..end];

        Assert.Contains("UPPER(TRIM(CAT_CODIGO))=UPPER(TRIM(:codigo))", create, StringComparison.Ordinal);
        Assert.Contains("otra variante física", create, StringComparison.Ordinal);
        Assert.Contains("está retirado y permanece reservado", create, StringComparison.Ordinal);
        Assert.Contains("ya existe activo", create, StringComparison.Ordinal);
        Assert.Contains("LockCatalogIdentityWritesAsync", create, StringComparison.Ordinal);
    }

    [Fact]
    public void AliasHistorico_IDInactivoNuncaSeReasignaPorCodigoYSnapshotEquivalente()
    {
        string source = LeerRepositorioMatrices();
        Assert.Contains("EsVersionHistoricaRetiradaAsync", source, StringComparison.Ordinal);
        Assert.Contains("LeerRevisionCoincidenteAsync(", source, StringComparison.Ordinal);
        Assert.Contains("metadataCatalogId, catalogo, cancellationToken", source, StringComparison.Ordinal);
        Assert.Contains("historicalRevision is null", source, StringComparison.Ordinal);
        Assert.Contains("metadata.ContainsKey(\"catalogoId\") && !TryReadCatalogId", source, StringComparison.Ordinal);
        Assert.Contains("EnsureCatalogIdentityConsistencyAsync(conn, trans, code, schemaState", source, StringComparison.Ordinal);
        Assert.Contains("metadataCatalogId != persistido.Id", source, StringComparison.Ordinal);
        Assert.Contains("Preserve only a revision-verified snapshot pinned to its historical physical ID", source, StringComparison.Ordinal);
        Assert.Contains("no se reasignó el snapshot a otra identidad", source, StringComparison.Ordinal);
        Assert.Contains("El snapshot histórico", source, StringComparison.Ordinal);
        Assert.Contains("UPPER(TRIM(CAT_CODIGO))=UPPER(TRIM(:codigo))", source, StringComparison.Ordinal);
    }

    [Fact]
    public void RetiroGlobal_ValidaTodaVersionYFallaCerradoAnteJsonNoVerificable()
    {
        string source = LeerRepositorioMatrices();
        int start = source.IndexOf("private async Task<bool> ExisteDependenciaActivaCatalogoAsync", StringComparison.Ordinal);
        int end = source.IndexOf("private async Task BloquearAsociacionesCatalogoAsync", start, StringComparison.Ordinal);
        string dependencies = source[start..end];

        Assert.Contains("FROM RL_MR_VERSIONES_FORMULARIO", dependencies, StringComparison.Ordinal);
        Assert.Contains("No se pudo verificar de forma segura el uso de catálogos", dependencies, StringComparison.Ordinal);
        Assert.Contains("Una versión no contiene una definición de formulario verificable", dependencies, StringComparison.Ordinal);
        Assert.Contains("UPPER(TRIM(d.RCD_CODIGO))=UPPER(TRIM(:catalogCode))", source, StringComparison.Ordinal);
        Assert.Contains("esquema de pins de publicación de recursos de cálculo está incompleto", source, StringComparison.Ordinal);
    }

    [Fact]
    public void RetiroGlobal_ProtegePinsDirectosYTransitivosYBloqueaEsquemaParcial()
    {
        string source = LeerRepositorioMatrices();
        int start = source.IndexOf("private async Task ValidarDependenciasPersistidasCatalogoAsync", StringComparison.Ordinal);
        int end = source.IndexOf("private static async Task<bool> EsVersionHistoricaRetiradaAsync", start, StringComparison.Ordinal);
        Assert.True(start >= 0 && end > start, "No se encontró el guard de dependencias persistidas.");
        string guard = source[start..end];

        Assert.Contains("FROM RL_MR_FORMULA_USOS u", guard, StringComparison.Ordinal);
        Assert.Contains("LEFT JOIN RL_MR_VERSIONES_FORMULARIO v", guard, StringComparison.Ordinal);
        Assert.Contains("FROM RL_MR_EVALUACIONES_RIESGO e", guard, StringComparison.Ordinal);
        Assert.Contains("USER_TABLES", guard, StringComparison.Ordinal);
        Assert.Contains("pinTables == 1", guard, StringComparison.Ordinal);
        Assert.Contains("reader.GetInt32(0) != 11 || reader.GetInt32(1) != 9", guard, StringComparison.Ordinal);
        Assert.Contains("if (pinTables == 2)", guard, StringComparison.Ordinal);
        Assert.Contains("d.RCD_VERSION_ID=:catalogId", guard, StringComparison.Ordinal);
        Assert.Contains("WHERE d.RCD_TIPO='CATALOG'", guard, StringComparison.Ordinal);
        Assert.Contains("UPPER(TRIM(d.RCD_CODIGO))=UPPER(TRIM(:catalogCode))", guard, StringComparison.Ordinal);
        Assert.Contains("d.RCD_REVISION_ID IN (SELECT r.CREV_ID FROM RL_MR_CATALOGOS_REVISIONES r WHERE r.CREV_CATALOGO_ID=:catalogRevisionId)", guard, StringComparison.Ordinal);
        Assert.DoesNotContain("DELETE FROM RL_MR_CALC_PUBLICACION_DEPS", guard, StringComparison.Ordinal);
        Assert.DoesNotContain("UPDATE RL_MR_CALC_PUBLICACION_DEPS", guard, StringComparison.Ordinal);
        Assert.Contains("LockCatalogDependencyWritesAsync", source, StringComparison.Ordinal);
    }

    [Fact]
    public void DependenciasDeCatalogo_ObtienenBloqueoCompatibleAntesDeBloquearElRecurso()
    {
        string calculation = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "backend", "RL.API", "Features", "MatricesRiesgos", "Persistence", "CalculoConfiguracionRepository.cs"));
        foreach (string methodName in new[] { "CrearFormulaUsoAsync", "ReemplazarFormulaUsosAsync", "PublicarRecursoCalculoAsync" })
        {
            int start = calculation.IndexOf(methodName, StringComparison.Ordinal);
            int end = calculation.IndexOf("\n    public ", start + methodName.Length, StringComparison.Ordinal);
            if (end < 0) end = calculation.Length;
            Assert.True(start >= 0, $"No se encontró {methodName}.");
            string method = calculation[start..end];
            int dependencyLock = method.IndexOf("LockCatalogDependencyWritesAsync", StringComparison.Ordinal);
            int rowLock = method.IndexOf("FOR UPDATE", StringComparison.Ordinal);
            Assert.True(dependencyLock >= 0 && rowLock > dependencyLock,
                $"{methodName} debe tomar el lock compatible de catálogo antes de bloquear el recurso.");
        }
    }

    [Fact]
    public void BibliotecaGlobal_RechazaEsquemaParcialYUsaConsultaSegunModelo()
    {
        string source = LeerRepositorioMatrices();
        int inicio = source.IndexOf("private static async Task<CatalogMergeResult> FusionarBibliotecaAprobadaAsync", StringComparison.Ordinal);
        int fin = source.IndexOf("public async Task<ResultadoRecuperacionCatalogosDto?> RecuperarCatalogosAprobadosAsync", inicio, StringComparison.Ordinal);
        string fusion = source[inicio..fin];

        Assert.Contains("CatalogWorkflowSchema.InspectAsync(conn, trans)", fusion, StringComparison.Ordinal);
        Assert.Contains("CatalogWorkflowSchema.EnsureLibraryAvailable(schemaState)", fusion, StringComparison.Ordinal);
        Assert.Contains("CatalogWorkflowSchema.EnsureCatalogRevisionsCompleteAsync(conn, trans)", fusion, StringComparison.Ordinal);
        Assert.DoesNotContain("EnsureCanonicalIdentityConsistencyAsync(conn, trans, schemaState)", fusion, StringComparison.Ordinal);
        Assert.Contains("UPPER(TRIM(identity_row.CAT_CODIGO))=UPPER(TRIM(c.CAT_CODIGO)))=1", fusion, StringComparison.Ordinal);
        Assert.Contains("schemaState == CatalogLibrarySchemaState.Governed", fusion, StringComparison.Ordinal);
        Assert.Contains("'PERSISTED' AS CAT_ESTADO", fusion, StringComparison.Ordinal);
        Assert.Contains("CAST(NULL AS VARCHAR2(80)) AS CAT_ROL_SEMANTICO", fusion, StringComparison.Ordinal);
        Assert.Contains("c.CAT_ESTADO IN ('APPROVED','LEGACY_REVIEW')", fusion, StringComparison.Ordinal);
        Assert.DoesNotContain("c.CAT_ESTADO IN ('APPROVED','LEGACY_REVIEW','DRAFT')", fusion, StringComparison.Ordinal);
    }

    [Fact]
    public void BibliotecaGlobal_AislaColisionesActivasSinBloquearCatalogosNoAmbiguos()
    {
        string matrices = LeerRepositorioMatrices();
        string catalogs = LeerRepositorioCatalogos();
        Assert.Contains("UPPER(TRIM(identity_row.CAT_CODIGO))=UPPER(TRIM(c.CAT_CODIGO)))=1", matrices, StringComparison.Ordinal);
        Assert.Contains("UPPER(TRIM(identity_row.CAT_CODIGO))=UPPER(TRIM(c.CAT_CODIGO)))=1", catalogs, StringComparison.Ordinal);
        Assert.DoesNotContain("EnsureCanonicalIdentityConsistencyAsync(conn, null, schemaState)", catalogs, StringComparison.Ordinal);
        Assert.Contains("EnsureCatalogIdentityConsistencyAsync(conn, trans, code, schemaState", matrices, StringComparison.Ordinal);
    }

    [Fact]
    public void LectoresDeBiblioteca_CompartenClasificacionBasePersistidaOGobernada()
    {
        string matrices = LeerRepositorioMatrices();
        string catalogos = LeerRepositorioCatalogos();

        Assert.Contains("CatalogWorkflowSchema.InspectAsync(conn, trans)", matrices, StringComparison.Ordinal);
        Assert.Contains("CatalogWorkflowSchema.EnsureLibraryAvailable(schemaState)", matrices, StringComparison.Ordinal);
        Assert.Contains("CatalogWorkflowSchema.InspectAsync(conn)", catalogos, StringComparison.Ordinal);
        Assert.Contains("CatalogWorkflowSchema.EnsureLibraryAvailable(schemaState)", catalogos, StringComparison.Ordinal);
        Assert.Contains("CatalogWorkflowSchema.EnsureCatalogRevisionsCompleteAsync(conn)", catalogos, StringComparison.Ordinal);
        Assert.Contains("'PERSISTED' AS CAT_ESTADO", catalogos, StringComparison.Ordinal);
        Assert.Contains("CAT_ESTADO,CAT_ROL_SEMANTICO", catalogos, StringComparison.Ordinal);
        Assert.DoesNotContain("AgregarSnapshotsMp01Async", catalogos, StringComparison.Ordinal);
        Assert.DoesNotContain("OWNER_LEGACY", catalogos, StringComparison.Ordinal);
        Assert.Contains("LegacyCatalogSnapshotSource.Select(candidates)", matrices, StringComparison.Ordinal);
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

    private static string LeerRepositorioCatalogos()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "RIESGO_LAVADO.sln")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        string path = Path.Combine(directory!.FullName, "backend", "RL.API", "Features", "Catalogos", "Persistence", "CatalogoRepository.cs");
        Assert.True(File.Exists(path), $"No se encontró el repositorio de Catálogos en {path}.");
        return File.ReadAllText(path);
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "RIESGO_LAVADO.sln")))
            directory = directory.Parent;
        Assert.NotNull(directory);
        return directory!.FullName;
    }

}
