#pragma warning disable CA1416
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Oracle.ManagedDataAccess.Client;
using RL.API.Features.Auditoria.Persistence;
using RL.API.Features.MatricesRiesgos.Application;
using RL.API.Features.MatricesRiesgos.Contracts;
using RL.API.Features.MatricesRiesgos.Domain;
using RL.API.Features.MatricesRiesgos.Persistence;
using RL.API.Infrastructure.Database;
using RL.API.Shared.Results;
using RL.API.Tests.Support;
using Xunit;

namespace RL.API.Tests.Features.MatricesRiesgos;

[Collection("MatricesRiesgosOracle")]
public sealed class MatricesRiesgosP05OracleIntegrationTests
{
    private const string Prefijo = "P05XE_";

    [MatricesOracleRequiredFact]
    public async Task P05_EvaluacionesConsolidadas_CertificacionFisicaOracleXe11g()
    {
        (OracleDbContext db, string connString) = CrearContextoOracleLocalXe();
        OracleConnection.ClearAllPools();

        await using var conn = new OracleConnection(connString);
        await conn.OpenAsync();
        await MatricesOracleBootstrap.EnsureSchemaAsync(conn);

        string runTag = $"{Prefijo}{Guid.NewGuid():N}"[..16].ToUpperInvariant();
        IAuditoriaRepository auditoria = InterfaceStub.Create<IAuditoriaRepository>(out InterfaceStub audStub);
        audStub.On("RegistrarAsync", _ => Task.CompletedTask);
        var repo = new MatricesRiesgosRepository(db, auditoria);
        IFormularioValidador validador = InterfaceStub.Create<IFormularioValidador>(out _);
        IMatricesRiesgoService calculador = InterfaceStub.Create<IMatricesRiesgoService>(out _);
        var appService = MatricesRiesgosTestFactory.CreateAppService(repo, validador, calculador, auditoria);

        var createdEvaIds = new List<long>();
        var createdRieIds = new List<long>();
        var createdVerIds = new List<long>();
        var createdFamIds = new List<long>();
        var createdUsrIds = new List<long>();
        long? previousDefaultFamId = null;

        try
        {
            // Guardar familia predeterminada previa (si existe) para restaurarla en finally
            previousDefaultFamId = await ObtenerScalarNullableLongAsync(
                conn,
                "SELECT FAM_ID FROM RL_MR_FAMILIAS_FORMULARIO WHERE FAM_PREDETERMINADA = 1 AND ROWNUM = 1");

            if (previousDefaultFamId.HasValue)
            {
                await EjecutarAsync(conn, "UPDATE RL_MR_FAMILIAS_FORMULARIO SET FAM_PREDETERMINADA = 0 WHERE FAM_ID = :id", ("id", previousDefaultFamId.Value));
            }

            // Crear 2 registradores sintéticos
            long usrA = await CrearUsuarioSinteticoAsync(conn, $"{runTag}_UA", "Ana", "Registradora");
            long usrB = await CrearUsuarioSinteticoAsync(conn, $"{runTag}_UB", "Bruno", "Analista");
            createdUsrIds.AddRange([usrA, usrB]);

            // Crear 4 familias: A (default), B (activa), C (activa), D (archivada)
            long famA = await CrearFamiliaAsync(conn, $"{runTag}_FAMA", $"Familia A {runTag}", activo: 1, archivada: 0, predeterminada: 1);
            long famB = await CrearFamiliaAsync(conn, $"{runTag}_FAMB", $"Familia B {runTag}", activo: 1, archivada: 0, predeterminada: 0);
            long famC = await CrearFamiliaAsync(conn, $"{runTag}_FAMC", $"Familia C {runTag}", activo: 1, archivada: 0, predeterminada: 0);
            long famD = await CrearFamiliaAsync(conn, $"{runTag}_FAMD", $"Familia Archivada {runTag}", activo: 0, archivada: 1, predeterminada: 0);
            createdFamIds.AddRange([famA, famB, famC, famD]);

            // Crear versiones: A v1 (RETIRED) y v2 (PUBLISHED vigente), B v1, C v1, D v1 (ARCHIVED)
            long verAv1 = await CrearVersionAsync(conn, famA, $"{runTag}_AV1", 1, "RETIRED", 0, usrA);
            long verAv2 = await CrearVersionAsync(conn, famA, $"{runTag}_AV2", 2, "PUBLISHED", 1, usrA);
            long verBv1 = await CrearVersionAsync(conn, famB, $"{runTag}_BV1", 1, "PUBLISHED", 1, usrB);
            long verCv1 = await CrearVersionAsync(conn, famC, $"{runTag}_CV1", 1, "PUBLISHED", 1, usrA);
            long verDv1 = await CrearVersionAsync(conn, famD, $"{runTag}_DV1", 1, "ARCHIVED", 0, usrB);
            createdVerIds.AddRange([verAv1, verAv2, verBv1, verCv1, verDv1]);

            // Riesgo compartido con 2 evaluaciones distintas (A v1 y A v2) para probar TotalEvaluaciones != TotalRiesgos
            long rieCompartido = await CrearRiesgoAsync(conn, $"{runTag}_R000", $"Riesgo Compartido {runTag}", usrA);
            createdRieIds.Add(rieCompartido);

            // Familia A v1: 10 evaluaciones (incluye rieCompartido + fechas de borde año/mes)
            var fechaEmpate = new DateTime(2026, 3, 15, 10, 0, 0, DateTimeKind.Unspecified);
            long evaMultiFlujo = await CrearEvaluacionAsync(
                conn,
                rieCompartido,
                verAv1,
                usrA,
                new DateTime(2025, 12, 31, 23, 59, 59, DateTimeKind.Unspecified),
                conProyeccion: true,
                proyFechaEval: new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Unspecified));
            createdEvaIds.Add(evaMultiFlujo);

            // Múltiples flujos para evaMultiFlujo: debe devolver 1 sola fila con APROBADA
            await InsertarFlujoAsync(conn, evaMultiFlujo, "BORRADOR", usrA, new DateTime(2025, 12, 31, 10, 0, 0, DateTimeKind.Unspecified));
            await InsertarFlujoAsync(conn, evaMultiFlujo, "EN_REVISION", usrA, new DateTime(2025, 12, 31, 11, 0, 0, DateTimeKind.Unspecified));
            await InsertarFlujoAsync(conn, evaMultiFlujo, "APROBADA", usrB, new DateTime(2025, 12, 31, 12, 0, 0, DateTimeKind.Unspecified));

            for (int i = 1; i < 10; i++)
            {
                long rieId = await CrearRiesgoAsync(conn, $"{runTag}_AV1_{i:D2}", $"Riesgo Av1 {i}", usrA);
                createdRieIds.Add(rieId);
                DateTime fecha = i == 1
                    ? new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Unspecified)
                    : fechaEmpate;
                long evaId = await CrearEvaluacionAsync(conn, rieId, verAv1, i % 2 == 0 ? usrA : usrB, fecha, conProyeccion: true);
                createdEvaIds.Add(evaId);
            }

            // Familia A v2: 15 evaluaciones (incluye 2da evaluación del mismo rieCompartido + 1 sin PROY + bordes 2026-03-31 / 2026-04-01)
            long evaSinProy = await CrearEvaluacionAsync(
                conn,
                rieCompartido,
                verAv2,
                usrB,
                new DateTime(2026, 3, 31, 23, 59, 59, DateTimeKind.Unspecified),
                conProyeccion: false);
            createdEvaIds.Add(evaSinProy);

            for (int i = 1; i < 15; i++)
            {
                long rieId = await CrearRiesgoAsync(conn, $"{runTag}_AV2_{i:D2}", $"Riesgo Av2 {i}", usrB);
                createdRieIds.Add(rieId);
                DateTime fecha = i switch
                {
                    1 => new DateTime(2026, 3, 31, 0, 0, 0, DateTimeKind.Unspecified),
                    2 => new DateTime(2026, 4, 1, 0, 0, 0, DateTimeKind.Unspecified),
                    _ => fechaEmpate
                };
                long evaId = await CrearEvaluacionAsync(conn, rieId, verAv2, i % 2 == 0 ? usrA : usrB, fecha, conProyeccion: true);
                createdEvaIds.Add(evaId);
            }

            // Familia B v1: 25 evaluaciones
            for (int i = 0; i < 25; i++)
            {
                long rieId = await CrearRiesgoAsync(conn, $"{runTag}_BV1_{i:D2}", $"Riesgo Bv1 {i}", usrB);
                createdRieIds.Add(rieId);
                long evaId = await CrearEvaluacionAsync(conn, rieId, verBv1, usrB, fechaEmpate, conProyeccion: true);
                createdEvaIds.Add(evaId);
            }

            // Familia C v1: 150 evaluaciones (con fechaEmpate para probar >200 filas + empates de orden)
            for (int i = 0; i < 150; i++)
            {
                long rieId = await CrearRiesgoAsync(conn, $"{runTag}_CV1_{i:D3}", $"Riesgo Cv1 {i}", usrA);
                createdRieIds.Add(rieId);
                long evaId = await CrearEvaluacionAsync(conn, rieId, verCv1, usrA, fechaEmpate, conProyeccion: true);
                createdEvaIds.Add(evaId);
            }

            // Familia D archivada v1: 2 evaluaciones históricas consultables en solo lectura
            for (int i = 0; i < 2; i++)
            {
                long rieId = await CrearRiesgoAsync(conn, $"{runTag}_DV1_{i:D2}", $"Riesgo Dv1 {i}", usrB);
                createdRieIds.Add(rieId);
                long evaId = await CrearEvaluacionAsync(conn, rieId, verDv1, usrB, fechaEmpate, conProyeccion: false);
                createdEvaIds.Add(evaId);
            }

            // 1. PREDETERMINADA (Familia A): 25 evaluaciones (10 v1 + 15 v2), 24 riesgos distintos (rieCompartido tiene 2 EVA_ID)
            ServiceResult<EvaluacionesConsolidadasPaginadasDto> rPred = await appService.ListarEvaluacionesConsolidadasAsync(
                new ConsultaEvaluacionesConsolidadasDto { Modo = "PREDETERMINADA", Pagina = 1, RegistrosPorPagina = 50 });
            Assert.True(rPred.Success, rPred.Message);
            Assert.Equal(famA, rPred.Data!.FamiliaResueltaId);
            Assert.False(rPred.Data.SinFamiliaPredeterminada);
            Assert.Equal(25, rPred.Data.TotalEvaluaciones);
            Assert.Equal(24, rPred.Data.TotalRiesgos);
            Assert.Equal(25, rPred.Data.Items.Count);
            // Verificar evaluación sin PROY incluida con TieneProyeccion=false y múltiples FLU en 1 fila con APROBADA
            EvaluacionConsolidadaItemDto itemSinProy = Assert.Single(rPred.Data.Items, x => x.EvaId == evaSinProy);
            Assert.False(itemSinProy.TieneProyeccion);
            Assert.Equal("v2", itemSinProy.VersionEtiqueta);
            EvaluacionConsolidadaItemDto itemMultiFlujo = Assert.Single(rPred.Data.Items, x => x.EvaId == evaMultiFlujo);
            Assert.Equal("APROBADA", itemMultiFlujo.Estado);
            Assert.Equal("v1", itemMultiFlujo.VersionEtiqueta);
            Assert.False(itemMultiFlujo.VersionVigente);

            // 2. H01=A: PREDETERMINADA + VersionId histórica (verAv1) = 10 evaluaciones; versión cruzada (verBv1) = 400
            ServiceResult<EvaluacionesConsolidadasPaginadasDto> rH01 = await appService.ListarEvaluacionesConsolidadasAsync(
                new ConsultaEvaluacionesConsolidadasDto { Modo = "PREDETERMINADA", VersionId = verAv1, RegistrosPorPagina = 50 });
            Assert.True(rH01.Success, rH01.Message);
            Assert.Equal(10, rH01.Data!.TotalEvaluaciones);
            Assert.All(rH01.Data.Items, item =>
            {
                Assert.Equal(verAv1, item.EvaVersionId);
                Assert.Equal("v1", item.VersionEtiqueta);
                Assert.False(item.VersionVigente);
            });

            ServiceResult<EvaluacionesConsolidadasPaginadasDto> rCruzada = await appService.ListarEvaluacionesConsolidadasAsync(
                new ConsultaEvaluacionesConsolidadasDto { Modo = "PREDETERMINADA", VersionId = verBv1 });
            Assert.False(rCruzada.Success);
            Assert.Equal(400, rCruzada.StatusCode);

            // 3. H04=A Fechas: mismo día 2026-03-31 (incluye 00:00:00 y 23:59:59, excluye 2026-04-01 00:00:00)
            //    y cambio de año 2025-12-31 a 2026-01-01 (verifica EVA_FECHA_REGISTRO, NO PROY_FECHA_EVAL=2026-06-01)
            ServiceResult<EvaluacionesConsolidadasPaginadasDto> rMismoDia = await appService.ListarEvaluacionesConsolidadasAsync(
                new ConsultaEvaluacionesConsolidadasDto
                {
                    Modo = "PREDETERMINADA",
                    FechaRegistroDesde = "2026-03-31",
                    FechaRegistroHasta = "2026-03-31",
                    RegistrosPorPagina = 50
                });
            Assert.True(rMismoDia.Success, rMismoDia.Message);
            Assert.Equal(2, rMismoDia.Data!.TotalEvaluaciones);
            Assert.Contains(rMismoDia.Data.Items, x => x.EvaId == evaSinProy);

            ServiceResult<EvaluacionesConsolidadasPaginadasDto> rCambioAnio = await appService.ListarEvaluacionesConsolidadasAsync(
                new ConsultaEvaluacionesConsolidadasDto
                {
                    Modo = "PREDETERMINADA",
                    FechaRegistroDesde = "2025-12-31",
                    FechaRegistroHasta = "2026-01-01",
                    RegistrosPorPagina = 50
                });
            Assert.True(rCambioAnio.Success, rCambioAnio.Message);
            Assert.Equal(2, rCambioAnio.Data!.TotalEvaluaciones);
            Assert.Contains(rCambioAnio.Data.Items, x => x.EvaId == evaMultiFlujo);

            // 4. FAMILIA B (25) y FAMILIA D archivada (2) consultable en solo lectura
            ServiceResult<EvaluacionesConsolidadasPaginadasDto> rFamB = await appService.ListarEvaluacionesConsolidadasAsync(
                new ConsultaEvaluacionesConsolidadasDto { Modo = "FAMILIA", FamiliaId = famB, RegistrosPorPagina = 50 });
            Assert.True(rFamB.Success, rFamB.Message);
            Assert.Equal(25, rFamB.Data!.TotalEvaluaciones);

            ServiceResult<EvaluacionesConsolidadasPaginadasDto> rFamD = await appService.ListarEvaluacionesConsolidadasAsync(
                new ConsultaEvaluacionesConsolidadasDto { Modo = "FAMILIA", FamiliaId = famD, RegistrosPorPagina = 50 });
            Assert.True(rFamD.Success, rFamD.Message);
            Assert.Equal(2, rFamD.Data!.TotalEvaluaciones);
            Assert.All(rFamD.Data.Items, item => Assert.True(item.FamiliaArchivada));

            // 5. Filtro por registrador (no es ACL)
            ServiceResult<EvaluacionesConsolidadasPaginadasDto> rRegB = await appService.ListarEvaluacionesConsolidadasAsync(
                new ConsultaEvaluacionesConsolidadasDto
                {
                    Modo = "FAMILIA",
                    FamiliaId = famB,
                    RegistradorId = usrB,
                    RegistrosPorPagina = 50
                });
            Assert.True(rRegB.Success, rRegB.Message);
            Assert.Equal(25, rRegB.Data!.TotalEvaluaciones);
            Assert.All(rRegB.Data.Items, item => Assert.Equal(usrB, item.RegistradorId));

            // 6. TODAS_AUTORIZADAS con >200 filas (202 evaluaciones de este runTag) y paginación completa sin duplicados/omisiones
            var seenIds = new HashSet<long>();
            int totalReportado = 0;
            int totalPaginas = 1;
            for (int page = 1; page <= totalPaginas; page++)
            {
                ServiceResult<EvaluacionesConsolidadasPaginadasDto> rAll = await appService.ListarEvaluacionesConsolidadasAsync(
                    new ConsultaEvaluacionesConsolidadasDto
                    {
                        Modo = "TODAS_AUTORIZADAS",
                        Buscar = runTag,
                        OrdenarPor = "fechaRegistro",
                        Orden = "desc",
                        Pagina = page,
                        RegistrosPorPagina = 50,
                        IncluirOpciones = page == 1
                    });
                Assert.True(rAll.Success, rAll.Message);
                if (page == 1)
                {
                    totalReportado = rAll.Data!.TotalEvaluaciones;
                    totalPaginas = rAll.Data.TotalPaginas;
                    Assert.Equal(202, totalReportado);
                    Assert.Equal(201, rAll.Data.TotalRiesgos);
                    Assert.Equal(5, totalPaginas);
                    Assert.NotNull(rAll.Data.Opciones);
                    Assert.Contains(rAll.Data.Opciones!.Familias, f => f.FamiliaId == famA && f.TotalEvaluaciones == 25);
                    Assert.Contains(rAll.Data.Opciones.Familias, f => f.FamiliaId == famC && f.TotalEvaluaciones == 150);
                    Assert.Contains(rAll.Data.Opciones.Registradores, r => r.RegistradorId == usrA);
                    Assert.Contains(rAll.Data.Opciones.Registradores, r => r.RegistradorId == usrB);
                }

                foreach (EvaluacionConsolidadaItemDto item in rAll.Data!.Items)
                {
                    Assert.True(seenIds.Add(item.EvaId), $"EVA_ID duplicado entre páginas: {item.EvaId}");
                }
            }

            Assert.Equal(202, seenIds.Count);

            // 7. Búsqueda parametrizada con payload de inyección SQL: no rompe y devuelve 0
            ServiceResult<EvaluacionesConsolidadasPaginadasDto> rSqli = await appService.ListarEvaluacionesConsolidadasAsync(
                new ConsultaEvaluacionesConsolidadasDto
                {
                    Modo = "TODAS_AUTORIZADAS",
                    Buscar = "' OR 1=1 --"
                });
            Assert.True(rSqli.Success, rSqli.Message);
            Assert.Equal(0, rSqli.Data!.TotalEvaluaciones);
            Assert.Empty(rSqli.Data.Items);

            // 8. Sin familia predeterminada: estado explícito, 0 filas, SIN fallback silencioso a todas
            await EjecutarAsync(conn, "UPDATE RL_MR_FAMILIAS_FORMULARIO SET FAM_PREDETERMINADA = 0 WHERE FAM_ID = :id", ("id", famA));
            ServiceResult<EvaluacionesConsolidadasPaginadasDto> rSinDef = await appService.ListarEvaluacionesConsolidadasAsync(
                new ConsultaEvaluacionesConsolidadasDto { Modo = "PREDETERMINADA" });
            Assert.True(rSinDef.Success, rSinDef.Message);
            Assert.True(rSinDef.Data!.SinFamiliaPredeterminada);
            Assert.Equal(0, rSinDef.Data.TotalEvaluaciones);
            Assert.Equal(0, rSinDef.Data.TotalRiesgos);
            Assert.Empty(rSinDef.Data.Items);
            Assert.NotNull(rSinDef.Data.Opciones);
            Assert.NotEmpty(rSinDef.Data.Opciones!.Familias);
            Assert.Empty(rSinDef.Data.Opciones.Versiones);
            Assert.Empty(rSinDef.Data.Opciones.Registradores);

            // 9. P09: Inventario físico de índices C2, EXPLAIN PLAN, mediciones XE, batch >1000 (límite IN Oracle),
            //    CLOB >32K Unicode, cancelación y solo lectura sin mutaciones.
            await EjecutarAsync(conn, "UPDATE RL_MR_FAMILIAS_FORMULARIO SET FAM_PREDETERMINADA = 1 WHERE FAM_ID = :id", ("id", famA));

            long validC2Indexes = await ObtenerScalarLongAsync(
                conn,
                @"SELECT COUNT(*)
                    FROM USER_INDEXES
                   WHERE INDEX_NAME IN (
                         'IDX_RL_MR_EVA_VER',
                         'IDX_RL_MR_EVA_RIE',
                         'IDX_RL_MR_VER_VIG',
                         'IDX_RL_MR_FLU_EVA_FEC',
                         'IDX_RL_MR_PROY_BUSQ',
                         'IDX_RL_MR_EVV_ENTIDAD'
                   )
                     AND STATUS = 'VALID'");
            Assert.Equal(6, validC2Indexes);
            Console.WriteLine("P09_XE_INDEXES=6/6");

            string planQ1 = await ExplicarConsultaXeAsync(
                conn,
                $"P09Q1_{runTag[..8]}",
                @"SELECT COUNT(*), COUNT(DISTINCT e.EVA_RIESGO_ID)
                    FROM RL_MR_EVALUACIONES_RIESGO e
                    JOIN RL_MR_RIESGOS r ON r.RIE_ID = e.EVA_RIESGO_ID
                    JOIN RL_MR_VERSIONES_FORMULARIO v ON v.VER_ID = e.EVA_VERSION_ID
                    JOIN RL_MR_FAMILIAS_FORMULARIO fam ON fam.FAM_ID = v.VER_FAMILIA_ID
                    LEFT JOIN RL_MR_PROYECCIONES_EVALUACION p ON p.PROY_EVALUACION_ID = e.EVA_ID
                   WHERE e.EVA_ACTIVO = 1 AND v.VER_FAMILIA_ID = :familiaId");
            string planQ2 = await ExplicarConsultaXeAsync(
                conn,
                $"P09Q2_{runTag[..8]}",
                @"SELECT * FROM (
                    SELECT q.*, ROWNUM NUMERO_FILA FROM (
                      SELECT e.EVA_ID, fam.FAM_ID, v.VER_ID, v.VER_VERSION, e.EVA_USR_REGISTRO, e.EVA_FECHA_REGISTRO
                        FROM RL_MR_EVALUACIONES_RIESGO e
                        JOIN RL_MR_VERSIONES_FORMULARIO v ON v.VER_ID = e.EVA_VERSION_ID
                        JOIN RL_MR_FAMILIAS_FORMULARIO fam ON fam.FAM_ID = v.VER_FAMILIA_ID
                       WHERE e.EVA_ACTIVO = 1 AND v.VER_FAMILIA_ID = :familiaId
                       ORDER BY e.EVA_FECHA_REGISTRO DESC, e.EVA_ID DESC
                    ) q WHERE ROWNUM <= :filaFinal
                  ) WHERE NUMERO_FILA > :filaInicial");
            string planQ3 = await ExplicarConsultaXeAsync(
                conn,
                $"P09Q3_{runTag[..8]}",
                @"SELECT e.EVA_ID, v.VER_ID, fam.FAM_ID
                    FROM RL_MR_EVALUACIONES_RIESGO e
                    JOIN RL_MR_VERSIONES_FORMULARIO v ON v.VER_ID = e.EVA_VERSION_ID
                    JOIN RL_MR_FAMILIAS_FORMULARIO fam ON fam.FAM_ID = v.VER_FAMILIA_ID
                   WHERE e.EVA_ACTIVO = 1 AND e.EVA_ID IN (:eva0, :eva1)");
            Assert.Contains("RL_MR_EVALUACIONES_RIESGO", planQ1, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("COUNT STOPKEY", planQ2, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("RL_MR_EVALUACIONES_RIESGO", planQ3, StringComparison.OrdinalIgnoreCase);
            Console.WriteLine($"P09_XE_EXPLAIN_Q1={CompactarPlan(planQ1)}");
            Console.WriteLine($"P09_XE_EXPLAIN_Q2={CompactarPlan(planQ2)}");
            Console.WriteLine($"P09_XE_EXPLAIN_Q3={CompactarPlan(planQ3)}");

            var swPage = Stopwatch.StartNew();
            ServiceResult<EvaluacionesConsolidadasPaginadasDto> rTimed = await appService.ListarEvaluacionesConsolidadasAsync(
                new ConsultaEvaluacionesConsolidadasDto
                {
                    Modo = "TODAS_AUTORIZADAS",
                    Buscar = runTag,
                    Pagina = 1,
                    RegistrosPorPagina = 50,
                    IncluirOpciones = true
                });
            swPage.Stop();
            Assert.True(rTimed.Success, rTimed.Message);
            Assert.Equal(202, rTimed.Data!.TotalEvaluaciones);

            var dynRepo = new DynamicEvaluationProjectionReadRepository(db);
            var instRepo = new InstitutionalProjectionReadRepository(db);
            long[] ids1050 = createdEvaIds
                .Concat(Enumerable.Range(1, 848).Select(i => 990_000_000L + i))
                .ToArray();
            Assert.Equal(1050, ids1050.Length);

            var swDynBatch = Stopwatch.StartNew();
            IReadOnlyDictionary<long, DynamicEvaluationSnapshot> dynBatch =
                await dynRepo.ReadManyAsync(ids1050, usrA, CancellationToken.None);
            swDynBatch.Stop();
            Assert.Equal(202, dynBatch.Count);
            Assert.All(dynBatch.Values, snap => Assert.Equal(9, snap.QueryCount));

            var swInstBatch = Stopwatch.StartNew();
            IReadOnlyDictionary<long, InstitutionalProjectionSnapshot> instBatch =
                await instRepo.ReadManyAsync(ids1050, usrA, CancellationToken.None);
            swInstBatch.Stop();
            Assert.Equal(202, instBatch.Count);
            Assert.All(instBatch.Values, snap => Assert.Equal(23, snap.QueryCount));
            Console.WriteLine("P09_XE_BATCH_1050_IN_LIMIT=PASS DYN_Q=9 INST_Q=23");
            Console.WriteLine($"P09_XE_TIMING_MS PAGE_202={swPage.ElapsedMilliseconds} DYN_BATCH_1050={swDynBatch.ElapsedMilliseconds} INST_BATCH_1050={swInstBatch.ElapsedMilliseconds}");

            string unicodeBlock = string.Concat(Enumerable.Repeat("IHSS-P09-áéíóúñÜ¿¡—€-", 1850));
            string largeVerJson = $"{{\"version\":\"P09\",\"payload\":\"{unicodeBlock}\"}}";
            string largeDatosJson = $"{{\"campo_unicode\":\"{unicodeBlock}\"}}";
            string largeCalcJson = $"{{\"resultado_unicode\":\"{unicodeBlock}\"}}";
            Assert.True(largeVerJson.Length > 36_000);
            Assert.True(largeDatosJson.Length > 36_000);

            long verClob = await ObtenerScalarLongAsync(conn, "SELECT SEQ_RL_MR_VERSIONES.NEXTVAL FROM DUAL");
            await using (var cmdVerClob = new OracleCommand(
                @"INSERT INTO RL_MR_VERSIONES_FORMULARIO
                  (VER_ID, VER_FAMILIA_ID, VER_CODIGO, VER_VERSION, VER_JSON, VER_HASH, VER_ESTADO, VER_VIGENTE, VER_FECHA_CREACION, VER_USR_CREACION)
                  VALUES (:id, :famId, :codigo, 99, :verJson, LPAD('C', 64, 'C'), 'PUBLISHED', 0, SYSDATE, :usrId)",
                conn) { BindByName = true })
            {
                cmdVerClob.Parameters.Add(new OracleParameter("id", verClob));
                cmdVerClob.Parameters.Add(new OracleParameter("famId", famB));
                cmdVerClob.Parameters.Add(new OracleParameter("codigo", $"{runTag}_CLOB"));
                cmdVerClob.Parameters.Add(new OracleParameter("verJson", OracleDbType.Clob) { Value = largeVerJson });
                cmdVerClob.Parameters.Add(new OracleParameter("usrId", usrA));
                await cmdVerClob.ExecuteNonQueryAsync();
            }
            createdVerIds.Add(verClob);

            long evaClob = await ObtenerScalarLongAsync(conn, "SELECT SEQ_RL_MR_EVALUACIONES.NEXTVAL FROM DUAL");
            await using (var cmdEvaClob = new OracleCommand(
                @"INSERT INTO RL_MR_EVALUACIONES_RIESGO
                  (EVA_ID, EVA_RIESGO_ID, EVA_VERSION_ID, EVA_DATOS_JSON, EVA_CALCULOS_JSON, EVA_FECHA_REGISTRO, EVA_USR_REGISTRO, EVA_VERSION_ROW, EVA_ACTIVO)
                  VALUES (:id, :rieId, :verId, :datosJson, :calcJson, SYSDATE, :usrId, 1, 1)",
                conn) { BindByName = true })
            {
                cmdEvaClob.Parameters.Add(new OracleParameter("id", evaClob));
                cmdEvaClob.Parameters.Add(new OracleParameter("rieId", rieCompartido));
                cmdEvaClob.Parameters.Add(new OracleParameter("verId", verClob));
                cmdEvaClob.Parameters.Add(new OracleParameter("datosJson", OracleDbType.Clob) { Value = largeDatosJson });
                cmdEvaClob.Parameters.Add(new OracleParameter("calcJson", OracleDbType.Clob) { Value = largeCalcJson });
                cmdEvaClob.Parameters.Add(new OracleParameter("usrId", usrA));
                await cmdEvaClob.ExecuteNonQueryAsync();
            }
            createdEvaIds.Add(evaClob);

            DynamicEvaluationSnapshot? clobSnap = await dynRepo.ReadAsync(evaClob, usrA, CancellationToken.None);
            Assert.NotNull(clobSnap);
            Assert.Equal(largeVerJson, clobSnap!.VersionJson);
            Assert.Equal(largeDatosJson, clobSnap.EvaluationDataJson);
            Assert.Equal(largeCalcJson, clobSnap.EvaluationCalcJson);
            Assert.Equal(1, clobSnap.VersionRow);
            Assert.Null(await dynRepo.ReadAsync(evaClob, 0, CancellationToken.None));
            Console.WriteLine($"P09_XE_CLOB_38K_UNICODE=PASS LEN={clobSnap.EvaluationDataJson.Length}");

            using var cancelledCts = new CancellationTokenSource();
            cancelledCts.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => dynRepo.ReadAsync(evaClob, usrA, cancelledCts.Token));
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => instRepo.ReadManyAsync([evaClob], usrA, cancelledCts.Token));
            Console.WriteLine("P09_XE_CANCEL_READONLY=PASS");
        }
        finally
        {
            // Limpieza estricta de todos los registros sintéticos del run y restauración de FAM_PREDETERMINADA previa
            foreach (long evaId in createdEvaIds)
            {
                await EjecutarIgnorandoErrorAsync(conn, "DELETE FROM RL_MR_FLUJOS_EVALUACION WHERE FLU_EVALUACION_ID = :id", ("id", evaId));
                await EjecutarIgnorandoErrorAsync(conn, "DELETE FROM RL_MR_PROYECCIONES_EVALUACION WHERE PROY_EVALUACION_ID = :id", ("id", evaId));
                await EjecutarIgnorandoErrorAsync(conn, "DELETE FROM RL_MR_EVALUACIONES_RIESGO WHERE EVA_ID = :id", ("id", evaId));
            }

            foreach (long rieId in createdRieIds)
            {
                await EjecutarIgnorandoErrorAsync(conn, "DELETE FROM RL_MR_RIESGOS WHERE RIE_ID = :id", ("id", rieId));
            }

            foreach (long verId in createdVerIds)
            {
                await EjecutarIgnorandoErrorAsync(conn, "DELETE FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID = :id", ("id", verId));
            }

            foreach (long famId in createdFamIds)
            {
                await EjecutarIgnorandoErrorAsync(conn, "DELETE FROM RL_MR_FAMILIAS_FORMULARIO WHERE FAM_ID = :id", ("id", famId));
            }

            foreach (long usrId in createdUsrIds)
            {
                await EjecutarIgnorandoErrorAsync(conn, "DELETE FROM RL_USUARIOS WHERE USR_ID = :id", ("id", usrId));
            }

            if (previousDefaultFamId.HasValue)
            {
                await EjecutarIgnorandoErrorAsync(conn, "UPDATE RL_MR_FAMILIAS_FORMULARIO SET FAM_PREDETERMINADA = 1 WHERE FAM_ID = :id", ("id", previousDefaultFamId.Value));
            }
        }
    }

    private static (OracleDbContext db, string connString) CrearContextoOracleLocalXe()
    {
        var config = new ConfigurationBuilder()
            .AddEnvironmentVariables()
            .Build();
        string? connString = config.GetConnectionString("OracleDB_LocalXE");
        Assert.False(string.IsNullOrWhiteSpace(connString), "ConnectionStrings__OracleDB_LocalXE es requerida.");
        return (new OracleDbContext(connString!), connString!);
    }

    private static async Task<long> CrearUsuarioSinteticoAsync(OracleConnection conn, string tag, string nombre, string apellido)
    {
        long id = await ObtenerScalarLongAsync(conn, "SELECT NVL(MAX(USR_ID), 900000) + 1 FROM RL_USUARIOS");
        await EjecutarAsync(
            conn,
            @"INSERT INTO RL_USUARIOS (USR_ID, USR_NOMBRE, USR_APELLIDO, USR_EMAIL, USR_ACTIVO)
              VALUES (:id, :nombre, :apellido, :email, 1)",
            ("id", id),
            ("nombre", nombre),
            ("apellido", apellido),
            ("email", $"{tag.ToLowerInvariant()}@test.local"));
        return id;
    }

    private static async Task<long> CrearFamiliaAsync(OracleConnection conn, string codigo, string nombre, int activo, int archivada, int predeterminada)
    {
        long id = await ObtenerScalarLongAsync(conn, "SELECT SEQ_RL_MR_FAMILIAS.NEXTVAL FROM DUAL");
        await EjecutarAsync(
            conn,
            @"INSERT INTO RL_MR_FAMILIAS_FORMULARIO (FAM_ID, FAM_CODIGO, FAM_NOMBRE, FAM_DESCRIPCION, FAM_ACTIVO, FAM_ARCHIVADA, FAM_PREDETERMINADA, FAM_FECHA_CREACION)
              VALUES (:id, :codigo, :nombre, 'Fixture P05', :activo, :archivada, :predeterminada, SYSDATE)",
            ("id", id),
            ("codigo", codigo),
            ("nombre", nombre),
            ("activo", activo),
            ("archivada", archivada),
            ("predeterminada", predeterminada));
        return id;
    }

    private static async Task<long> CrearVersionAsync(OracleConnection conn, long famId, string codigo, int numero, string estado, int vigente, long usrId)
    {
        long id = await ObtenerScalarLongAsync(conn, "SELECT SEQ_RL_MR_VERSIONES.NEXTVAL FROM DUAL");
        await EjecutarAsync(
            conn,
            @"INSERT INTO RL_MR_VERSIONES_FORMULARIO (VER_ID, VER_FAMILIA_ID, VER_CODIGO, VER_VERSION, VER_JSON, VER_HASH, VER_ESTADO, VER_VIGENTE, VER_FECHA_CREACION, VER_USR_CREACION)
              VALUES (:id, :famId, :codigo, :numero, '{}', LPAD('A', 64, 'A'), :estado, :vigente, SYSDATE, :usrId)",
            ("id", id),
            ("famId", famId),
            ("codigo", codigo),
            ("numero", numero),
            ("estado", estado),
            ("vigente", vigente),
            ("usrId", usrId));
        return id;
    }

    private static async Task<long> CrearRiesgoAsync(OracleConnection conn, string codigo, string nombre, long usrId)
    {
        long id = await ObtenerScalarLongAsync(conn, "SELECT SEQ_RL_MR_RIESGOS.NEXTVAL FROM DUAL");
        await EjecutarAsync(
            conn,
            @"INSERT INTO RL_MR_RIESGOS (RIE_ID, RIE_CODIGO, RIE_NOMBRE, RIE_DESCRIPCION, RIE_ACTIVO, RIE_USR_CREACION, RIE_FECHA_CREACION)
              VALUES (:id, :codigo, :nombre, 'Fixture P05', 1, :usrId, SYSDATE)",
            ("id", id),
            ("codigo", codigo),
            ("nombre", nombre),
            ("usrId", usrId));
        return id;
    }

    private static async Task<long> CrearEvaluacionAsync(
        OracleConnection conn,
        long rieId,
        long verId,
        long usrId,
        DateTime fechaRegistro,
        bool conProyeccion,
        DateTime? proyFechaEval = null)
    {
        long evaId = await ObtenerScalarLongAsync(conn, "SELECT SEQ_RL_MR_EVALUACIONES.NEXTVAL FROM DUAL");
        await using (var cmd = new OracleCommand(
            @"INSERT INTO RL_MR_EVALUACIONES_RIESGO (EVA_ID, EVA_RIESGO_ID, EVA_VERSION_ID, EVA_DATOS_JSON, EVA_CALCULOS_JSON, EVA_FECHA_REGISTRO, EVA_USR_REGISTRO, EVA_VERSION_ROW, EVA_ACTIVO)
              VALUES (:id, :rieId, :verId, '{}', '{}', :fechaReg, :usrId, 1, 1)",
            conn)
        { BindByName = true })
        {
            cmd.Parameters.Add(new OracleParameter("id", evaId));
            cmd.Parameters.Add(new OracleParameter("rieId", rieId));
            cmd.Parameters.Add(new OracleParameter("verId", verId));
            cmd.Parameters.Add(new OracleParameter("fechaReg", OracleDbType.Date) { Value = fechaRegistro });
            cmd.Parameters.Add(new OracleParameter("usrId", usrId));
            await cmd.ExecuteNonQueryAsync();
        }

        if (conProyeccion)
        {
            long proyId = await ObtenerScalarLongAsync(conn, "SELECT SEQ_RL_MR_PROYECCIONES.NEXTVAL FROM DUAL");
            await using var cmdProy = new OracleCommand(
                @"INSERT INTO RL_MR_PROYECCIONES_EVALUACION
                  (PROY_ID, PROY_EVALUACION_ID, PROY_CODIGO_RIESGO, PROY_AREA_PRINCIPAL, PROY_VRI, PROY_VRR, PROY_NIVEL_INHERENTE, PROY_NIVEL_RESIDUAL, PROY_RESPUESTA_RIESGO, PROY_ESTADO_EVALUACION, PROY_DUENO_RIESGO, PROY_FECHA_EVAL)
                  VALUES (:proyId, :evaId, 'R-P05', 'AREA_TEST', 12, 6, 'ALTO', 'MODERADO', 'MITIGAR', 'BORRADOR', 'DUENO_TEST', :proyFecha)",
                conn)
            { BindByName = true };
            cmdProy.Parameters.Add(new OracleParameter("proyId", proyId));
            cmdProy.Parameters.Add(new OracleParameter("evaId", evaId));
            cmdProy.Parameters.Add(new OracleParameter("proyFecha", OracleDbType.Date) { Value = proyFechaEval ?? fechaRegistro });
            await cmdProy.ExecuteNonQueryAsync();
        }

        return evaId;
    }

    private static async Task InsertarFlujoAsync(OracleConnection conn, long evaId, string estado, long usrId, DateTime fecha)
    {
        long fluId = await ObtenerScalarLongAsync(conn, "SELECT SEQ_RL_MR_FLUJOS.NEXTVAL FROM DUAL");
        await using var cmd = new OracleCommand(
            @"INSERT INTO RL_MR_FLUJOS_EVALUACION (FLU_ID, FLU_EVALUACION_ID, FLU_ESTADO, FLU_MOTIVO, FLU_USR_ID, FLU_FECHA)
              VALUES (:id, :evaId, :estado, 'Fixture P05', :usrId, :fecha)",
            conn)
        { BindByName = true };
        cmd.Parameters.Add(new OracleParameter("id", fluId));
        cmd.Parameters.Add(new OracleParameter("evaId", evaId));
        cmd.Parameters.Add(new OracleParameter("estado", estado));
        cmd.Parameters.Add(new OracleParameter("usrId", usrId));
        cmd.Parameters.Add(new OracleParameter("fecha", OracleDbType.Date) { Value = fecha });
        await cmd.ExecuteNonQueryAsync();
    }

    private static async Task<string> ExplicarConsultaXeAsync(OracleConnection conn, string statementId, string querySql)
    {
        try
        {
            await EjecutarAsync(conn, $"EXPLAIN PLAN SET STATEMENT_ID = '{statementId}' FOR {querySql}");
            var lines = new List<string>();
            await using var cmd = new OracleCommand(
                "SELECT PLAN_TABLE_OUTPUT FROM TABLE(DBMS_XPLAN.DISPLAY(NULL, :stmtId, 'BASIC +PREDICATE'))",
                conn) { BindByName = true };
            cmd.Parameters.Add(new OracleParameter("stmtId", statementId));
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                if (!reader.IsDBNull(0))
                {
                    lines.Add(reader.GetString(0));
                }
            }

            return string.Join("\n", lines);
        }
        finally
        {
            await EjecutarIgnorandoErrorAsync(conn, "DELETE FROM PLAN_TABLE WHERE STATEMENT_ID = :stmtId", ("stmtId", statementId));
        }
    }

    private static string CompactarPlan(string planOutput) =>
        string.Join(
            " | ",
            planOutput
                .Split('\n', StringSplitOptions.RemoveEmptyEntries)
                .Select(line => line.Trim())
                .Where(line => line.StartsWith('|') && !line.StartsWith("| Id", StringComparison.OrdinalIgnoreCase)));

    private static async Task<long> ObtenerScalarLongAsync(OracleConnection conn, string sql)
    {
        await using var cmd = new OracleCommand(sql, conn) { BindByName = true };
        return Convert.ToInt64(await cmd.ExecuteScalarAsync());
    }

    private static async Task<long?> ObtenerScalarNullableLongAsync(OracleConnection conn, string sql)
    {
        await using var cmd = new OracleCommand(sql, conn) { BindByName = true };
        object? result = await cmd.ExecuteScalarAsync();
        return result is null || result == DBNull.Value ? null : Convert.ToInt64(result);
    }

    private static async Task EjecutarAsync(OracleConnection conn, string sql, params (string Name, object Value)[] parameters)
    {
        await using var cmd = new OracleCommand(sql, conn) { BindByName = true };
        foreach ((string name, object value) in parameters)
        {
            cmd.Parameters.Add(new OracleParameter(name, value));
        }

        await cmd.ExecuteNonQueryAsync();
    }

    private static async Task EjecutarIgnorandoErrorAsync(OracleConnection conn, string sql, params (string Name, object Value)[] parameters)
    {
        try
        {
            await EjecutarAsync(conn, sql, parameters);
        }
        catch
        {
            // Limpieza best-effort de fixture sintético
        }
    }
}
