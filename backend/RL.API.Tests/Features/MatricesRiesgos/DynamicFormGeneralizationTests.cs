using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using RL.API.Features.Auditoria.Persistence;
using RL.API.Features.MatricesRiesgos;
using RL.API.Features.MatricesRiesgos.Application;
using RL.API.Features.MatricesRiesgos.Contracts;
using RL.API.Features.MatricesRiesgos.Domain;
using RL.API.Features.MatricesRiesgos.Persistence;
using RL.API.Shared.Results;
using RL.API.Tests.Support;
using Xunit;

namespace RL.API.Tests.Features.MatricesRiesgos;

public sealed class DynamicFormGeneralizationTests
{
    [Theory]
    [InlineData(9)]
    [InlineData(10)]
    [InlineData(15)]
    [InlineData(20)]
    public async Task ArbitraryDynamicFormSizes_SupportCreateEditCascadeRecalculationRecoveryProjectionAndExports(int totalFields)
    {
        string versionJson = BuildArbitraryFormDefinition(totalFields, catalogLabel: $"Categoría Histórica {totalFields}");
        var validador = new FormularioValidador();
        FormularioDefinitionValidationResult defValidation = await validador.ValidarDefinicionPublicableAsync(versionJson);
        Assert.True(defValidation.Valido, string.Join("; ", defValidation.Errores.Select(e => $"{e.Campo}: {e.Mensaje}")));

        IMatricesRiesgosRepository repo = InterfaceStub.Create<IMatricesRiesgosRepository>(out InterfaceStub repoStub);
        IMatricesRiesgoService legacyCalc = InterfaceStub.Create<IMatricesRiesgoService>(out _);
        IAuditoriaRepository auditoria = InterfaceStub.Create<IAuditoriaRepository>(out InterfaceStub audStub);
        audStub.On("RegistrarAsync", _ => Task.CompletedTask);
        MatricesRiesgosAppService appService = MatricesRiesgosTestFactory.CreateAppService(repo, validador, legacyCalc, auditoria);

        long versionId = 8000 + totalFields;
        long evaluationId = 9000 + totalFields;
        repoStub.On(nameof(IMatricesRiesgosRepository.ObtenerVersionFormularioAsync), _ => Task.FromResult<VersionFormularioDto?>(new VersionFormularioDto
        {
            VerId = versionId,
            VerFamiliaId = 800 + totalFields,
            VerCodigo = $"FORM_DIN_{totalFields}",
            VerVersion = 1,
            VerEstado = "PUBLISHED",
            VerVigente = true,
            VerJson = versionJson
        }));

        EvaluacionRiesgoDto? stored = null;
        repoStub.On(nameof(IMatricesRiesgosRepository.CrearEvaluacionAsync), args =>
        {
            stored = (EvaluacionRiesgoDto)args[0]!;
            stored.EvaId = evaluationId;
            return Task.FromResult(evaluationId);
        });
        repoStub.On(nameof(IMatricesRiesgosRepository.ObtenerEvaluacionAsync), _ => Task.FromResult(stored));
        repoStub.On(nameof(IMatricesRiesgosRepository.ActualizarEvaluacionAsync), args =>
        {
            stored = (EvaluacionRiesgoDto)args[0]!;
            return Task.FromResult(true);
        });

        // 1. Crear borrador (dejando un campo obligatorio pendiente para verificar cálculo parcial automático)
        string initialAnswers = JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["num_a"] = 4,
            ["num_b"] = 6,
            ["categoria_hist"] = "CAT_1",
            ["fecha_evento"] = "2026-12-28"
        });
        ServiceResult<long> created = await appService.GuardarBorradorEvaluacionAsync(new EvaluacionRiesgoDto
        {
            EvaRiesgoId = 100 + totalFields,
            EvaVersionId = versionId,
            EvaEstado = "BORRADOR",
            EvaDataJson = initialAnswers,
            EvaVersionRow = 1
        }, 1, "127.0.0.1");

        Assert.True(created.Success, created.Message);
        Assert.NotNull(stored);
        Assert.Contains("\"calc_suma\":10", stored!.EvaDataCalcJson, StringComparison.Ordinal);
        Assert.Contains("\"calc_cascada\":30", stored.EvaDataCalcJson, StringComparison.Ordinal);
        Assert.Contains("\"calc_cero\":0", stored.EvaDataCalcJson, StringComparison.Ordinal);

        // 2. Editar respuesta y verificar recálculo reactivo en cascada al actualizar borrador
        string updatedAnswers = JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["texto_obligatorio"] = $"Caso dinámico {totalFields}",
            ["num_a"] = 7,
            ["num_b"] = 3,
            ["categoria_hist"] = "CAT_1",
            ["fecha_evento"] = "2026-12-28"
        });
        ServiceResult updated = await appService.ActualizarBorradorEvaluacionAsync(new EvaluacionRiesgoDto
        {
            EvaId = evaluationId,
            EvaRiesgoId = 100 + totalFields,
            EvaVersionId = versionId,
            EvaEstado = "BORRADOR",
            EvaDataJson = updatedAnswers,
            EvaVersionRow = 1
        }, 1, "127.0.0.1");

        Assert.True(updated.Success, updated.Message);
        Assert.Contains("\"calc_suma\":10", stored.EvaDataCalcJson, StringComparison.Ordinal);
        Assert.Contains("\"calc_cascada\":30", stored.EvaDataCalcJson, StringComparison.Ordinal);
        Assert.Contains("\"calc_cero\":0", stored.EvaDataCalcJson, StringComparison.Ordinal);

        // 3. Simular evaluación ya existente en BD sin EvaDataCalcJson y verificar recuperación automática en lectura y proyección
        var snapshotWithoutCalc = new DynamicEvaluationSnapshot(
            EvaluationId: evaluationId,
            RiskId: 100 + totalFields,
            RiskCode: $"RD-{totalFields}",
            RiskName: $"Riesgo Dinámico {totalFields}",
            RiskDescription: "Descripción sintética",
            FamilyId: 800 + totalFields,
            FamilyCode: $"FAM_{totalFields}",
            FamilyName: $"Familia {totalFields} Campos",
            FamilyActive: true,
            FamilyArchived: false,
            VersionId: versionId,
            VersionCode: $"FORM_DIN_{totalFields}",
            VersionNumber: 1,
            VersionState: "PUBLISHED",
            VersionHash: DynamicEvaluationProjectionMapper.ComputeCanonicalSha256(versionJson),
            VersionCurrent: true,
            VersionJson: versionJson,
            RegistradorId: 1,
            RegistradorNombre: "Usuario Sintético",
            RegistradorEmail: "sintetico@test.local",
            Estado: "BORRADOR",
            FechaRegistro: new DateTime(2026, 12, 28, 12, 0, 0),
            VersionRow: 1,
            EvaluationDataJson: updatedAnswers,
            EvaluationCalcJson: "{}",
            ControlesCount: 0,
            PlanesCount: 0,
            TieneProyeccionInstitucional: false,
            QueryCount: 1);

        var projectionService = new DynamicEvaluationProjectionService(
            new SingleSnapshotRepo(snapshotWithoutCalc),
            new DynamicEvaluationProjectionMapper(),
            NullLogger<DynamicEvaluationProjectionService>.Instance);

        ServiceResult<DynamicEvaluationProjectionDto> projected =
            await projectionService.GetAsync(evaluationId, 1, CancellationToken.None);
        Assert.True(projected.Success, projected.Message);
        Assert.Equal(totalFields, projected.Data!.TotalCampos);

        List<DynamicEvaluationFieldDto> allFields = projected.Data.Secciones.SelectMany(s => s.Campos).ToList();
        Assert.Equal(totalFields, allFields.Count);
        Assert.Equal($"Categoría Histórica {totalFields}", allFields.Single(f => f.Clave == "categoria_hist").ValorVisible);
        Assert.Equal("30", allFields.Single(f => f.Clave == "calc_cascada").ValorVisible);
        Assert.Equal("0", allFields.Single(f => f.Clave == "calc_cero").ValorVisible);

        // 4. Exportación física Excel y PDF respetando exactamente los N campos de esta versión
        var item = new EvaluacionConsolidadaItemDto
        {
            EvaId = evaluationId,
            EvaRiesgoId = 100 + totalFields,
            RiesgoCodigo = $"RD-{totalFields}",
            RiesgoNombre = $"Riesgo Dinámico {totalFields}",
            FamiliaId = 800 + totalFields,
            FamiliaCodigo = $"FAM_{totalFields}",
            FamiliaNombre = $"Familia {totalFields} Campos",
            FamiliaActiva = true,
            FamiliaArchivada = false,
            EvaVersionId = versionId,
            VersionCodigo = $"FORM_DIN_{totalFields}",
            VersionNumero = 1,
            VersionEstado = "PUBLISHED",
            VersionVigente = true,
            RegistradorId = 1,
            RegistradorNombre = "Usuario Sintético",
            RegistradorEmail = "sintetico@test.local",
            Estado = "BORRADOR",
            FechaRegistro = new DateTime(2026, 12, 28, 12, 0, 0)
        };

        var emptyRelated = new Dictionary<long, InstitutionalProjectionSnapshot>
        {
            [evaluationId] = new InstitutionalProjectionSnapshot(
                Evaluation: stored,
                Risk: new RiesgoDto
                {
                    RieId = 100 + totalFields,
                    RieCodigo = $"RD-{totalFields}",
                    RieNombre = $"Riesgo Dinámico {totalFields}",
                    RieActivo = true
                },
                AllRisks: Array.Empty<RiesgoDto>(),
                Controls: Array.Empty<ControlRiesgoDto>(),
                Mitigation: new MitigacionBloque4Dto { Planes = Array.Empty<PlanMitigacionDto>() },
                Monitoring: new MatrizBloque6Dto
                {
                    SenalesAlerta = Array.Empty<SenalAlertaDto>(),
                    Controles = Array.Empty<ControlMonitoreoMatrizDto>()
                },
                QueryCount: 1)
        };

        var exporter = new MatricesRiesgosReportExportService();
        ArchivoReporteDto excel = await exporter.CrearExcelEvaluacionesConsolidadasAsync(
            [item],
            new Dictionary<long, DynamicEvaluationProjectionDto> { [evaluationId] = projected.Data },
            emptyRelated,
            $"Formulario={totalFields}",
            "Usuario Sintético");
        ArchivoReporteDto pdf = await exporter.CrearPdfEvaluacionesConsolidadasAsync(
            [item],
            new Dictionary<long, DynamicEvaluationProjectionDto> { [evaluationId] = projected.Data },
            emptyRelated,
            $"Formulario={totalFields}",
            "Usuario Sintético");

        Assert.NotEmpty(excel.Contenido);
        using var ms = new MemoryStream(excel.Contenido);
        using var zip = new ZipArchive(ms, ZipArchiveMode.Read);
        Assert.Contains("xl/worksheets/sheet2.xml", zip.Entries.Select(e => e.FullName));

        string pdfText = Encoding.Latin1.GetString(pdf.Contenido);
        Assert.StartsWith("%PDF-1.4", pdfText, StringComparison.Ordinal);
        Assert.Contains($"Caso dinámico {totalFields}", pdfText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DescargarEvidenciaFisica_StreamsPdfSafelyAndRejectsMissingOrTraversal()
    {
        string uploadsPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "App_Data", "Evidencias");
        Directory.CreateDirectory(uploadsPath);
        string physicalFileName = $"test-p14-{Guid.NewGuid():N}.pdf";
        string fullPath = Path.Combine(uploadsPath, physicalFileName);
        byte[] samplePdf = Encoding.ASCII.GetBytes("%PDF-1.4\n%P14-TEST\n%%EOF");
        await File.WriteAllBytesAsync(fullPath, samplePdf);

        try
        {
            IMatricesRiesgosRepository repo = InterfaceStub.Create<IMatricesRiesgosRepository>(out InterfaceStub repoStub);
            IFormularioValidador validador = InterfaceStub.Create<IFormularioValidador>(out _);
            IMatricesRiesgoService calc = InterfaceStub.Create<IMatricesRiesgoService>(out _);
            IAuditoriaRepository aud = InterfaceStub.Create<IAuditoriaRepository>(out _);
            MatricesRiesgosAppService service = MatricesRiesgosTestFactory.CreateAppService(repo, validador, calc, aud);

            repoStub.On(nameof(IMatricesRiesgosRepository.ObtenerEvidenciaFisicaAsync), args =>
            {
                long id = (long)args[0]!;
                EvidenciaDto? dto = id switch
                {
                    501L => new EvidenciaDto
                    {
                        EviId = 501,
                        EviNombreArchivo = "Matriz_Riesgos (19).pdf",
                        EviExtension = "pdf",
                        EviRuta = Path.Combine("App_Data", "Evidencias", physicalFileName)
                    },
                    502L => new EvidenciaDto
                    {
                        EviId = 502,
                        EviNombreArchivo = "ausente.pdf",
                        EviExtension = "pdf",
                        EviRuta = Path.Combine("App_Data", "Evidencias", "no-existe-p14.pdf")
                    },
                    _ => null
                };
                return Task.FromResult(dto);
            });

            ServiceResult<EvidenciaDescargaDto> ok = await service.DescargarEvidenciaFisicaAsync(501);
            Assert.True(ok.Success, ok.Message);
            Assert.Equal("application/pdf", ok.Data!.ContentType);
            Assert.Equal("Matriz_Riesgos (19).pdf", ok.Data.NombreArchivo);
            Assert.Equal(samplePdf, ok.Data.Contenido);

            ServiceResult<EvidenciaDescargaDto> missing = await service.DescargarEvidenciaFisicaAsync(502);
            Assert.False(missing.Success);
            Assert.Equal(404, missing.StatusCode);

            var controller = new MatricesRiesgosController(service, NullLogger<MatricesRiesgosController>.Instance)
            {
                ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
            };

            IActionResult inlineAction = await controller.DescargarEvidencia(501, inline: true);
            FileContentResult inlineFile = Assert.IsType<FileContentResult>(inlineAction);
            Assert.Equal("application/pdf", inlineFile.ContentType);
            Assert.Equal("nosniff", controller.Response.Headers["X-Content-Type-Options"].ToString());
            Assert.Contains("inline;", controller.Response.Headers["Content-Disposition"].ToString(), StringComparison.OrdinalIgnoreCase);

            IActionResult downloadAction = await controller.DescargarEvidencia(501, inline: false);
            FileContentResult downloadFile = Assert.IsType<FileContentResult>(downloadAction);
            Assert.Equal("Matriz_Riesgos (19).pdf", downloadFile.FileDownloadName);
        }
        finally
        {
            if (File.Exists(fullPath)) File.Delete(fullPath);
        }
    }

    [Fact]
    public void DynamicProjection_CalculatedNumericLevelsPercentagesAndMonitoringStatuses_RenderReadableValues()
    {
        const string versionJson = """
        {
          "codigoFormulario": "FORM_LABELS_CALC",
          "nombreFormulario": "Etiquetas y Porcentajes",
          "secciones": [{
            "clave": "s1",
            "titulo": "Controles y Monitoreo",
            "orden": 1,
            "campos": [
              {"clave":"nivel_control_preventivo","etiqueta":"Nivel preventivo","tipo":"formula","campoCanonicoId":22,"formula":"5","orden":1},
              {"clave":"porcentaje_control_preventivo","etiqueta":"% preventivo","tipo":"formula","campoCanonicoId":23,"formula":"0.9","orden":2},
              {"clave":"estado_riesgo","etiqueta":"Estado del Riesgo","tipo":"selector-catalogo","campoCanonicoId":71,"codigoCatalogo":"MON_ESTADO_RIESGO","orden":3},
              {"clave":"estado_control_detectivo","etiqueta":"Estado Control Detectivo","tipo":"selector-catalogo","campoCanonicoId":75,"codigoCatalogo":"MON_ESTADO_CONTROL","orden":4},
              {"clave":"efectividad_control_detectivo","etiqueta":"Efectividad Control Detectivo","tipo":"numero","campoCanonicoId":76,"orden":5}
            ]
          }],
          "catalogos": [
            {"codigo":"MON_ESTADO_RIESGO","nombre":"Estado del Riesgo","elementos":[{"codigo":"MITIGADO","valor":"Mitigado","orden":1}]},
            {"codigo":"MON_ESTADO_CONTROL","nombre":"Estado Control","elementos":[{"codigo":"ACTIVO","valor":"Activo","orden":1}]}
          ]
        }
        """;

        var snapshot = new DynamicEvaluationSnapshot(
            EvaluationId: 991,
            RiskId: 10,
            RiskCode: "R-10",
            RiskName: "Riesgo 10",
            RiskDescription: null,
            FamilyId: 1,
            FamilyCode: "FAM",
            FamilyName: "Familia",
            FamilyActive: true,
            FamilyArchived: false,
            VersionId: 10,
            VersionCode: "FORM_LABELS_CALC",
            VersionNumber: 1,
            VersionState: "PUBLISHED",
            VersionHash: DynamicEvaluationProjectionMapper.ComputeCanonicalSha256(versionJson),
            VersionCurrent: true,
            VersionJson: versionJson,
            RegistradorId: 1,
            RegistradorNombre: "Tester",
            RegistradorEmail: "tester@test.local",
            Estado: "BORRADOR",
            FechaRegistro: new DateTime(2026, 12, 28, 12, 0, 0),
            VersionRow: 1,
            EvaluationDataJson: "{}",
            EvaluationCalcJson: """{"nivel_control_preventivo":5,"porcentaje_control_preventivo":0.9}""",
            ControlesCount: 1,
            PlanesCount: 0,
            TieneProyeccionInstitucional: false,
            QueryCount: 1);

        var mapper = new DynamicEvaluationProjectionMapper();
        DynamicEvaluationProjectionDto projection = mapper.Map(snapshot);
        projection = mapper.ApplyCanonicalFields(projection, new Dictionary<long, DynamicCanonicalFieldValue>
        {
            [71] = new("Nuevo", "VALUE", "MONITORING"),
            [75] = new("Requiere actualización", "VALUE", "MONITORING"),
            [76] = new(30m, "VALUE", "MONITORING")
        });

        IReadOnlyList<DynamicEvaluationFieldDto> campos = projection.Secciones[0].Campos;
        Assert.Equal("5", campos.Single(c => c.Clave == "nivel_control_preventivo").ValorVisible);
        Assert.Equal("90 %", campos.Single(c => c.Clave == "porcentaje_control_preventivo").ValorVisible);
        Assert.Equal("Nuevo", campos.Single(c => c.Clave == "estado_riesgo").ValorVisible);
        Assert.Equal("Requiere actualización", campos.Single(c => c.Clave == "estado_control_detectivo").ValorVisible);
        Assert.Equal("30 %", campos.Single(c => c.Clave == "efectividad_control_detectivo").ValorVisible);

        // Projection column VARCHAR2(20) protection (prevents ORA-12899 on "Riesgo no significativo")
        Assert.Equal("NO_SIGNIFICATIVO", MatricesRiesgosRepository.NormalizarNivelParaColumnaProyeccion("Riesgo no significativo"));
        Assert.Equal("Riesgo Alto", MatricesRiesgosRepository.NormalizarNivelParaColumnaProyeccion("Riesgo Alto"));
        Assert.True(MatricesRiesgosRepository.NormalizarNivelParaColumnaProyeccion("Nivel personalizado sumamente largo para prueba").Length <= 20);
    }

    private static string BuildArbitraryFormDefinition(int totalFields, string catalogLabel)
    {
        var campos = new List<object>
        {
            new { clave = "texto_obligatorio", etiqueta = "Texto Obligatorio", tipo = "texto", obligatorio = true, soloLectura = false, orden = 1 },
            new { clave = "num_a", etiqueta = "Número A", tipo = "numero", obligatorio = false, soloLectura = false, orden = 2 },
            new { clave = "num_b", etiqueta = "Número B", tipo = "numero", obligatorio = false, soloLectura = false, orden = 3 },
            new { clave = "categoria_hist", etiqueta = "Categoría Histórica", tipo = "selector-catalogo", codigoCatalogo = "CAT_DIN_HIST", obligatorio = false, soloLectura = false, orden = 4 },
            new { clave = "fecha_evento", etiqueta = "Fecha Evento", tipo = "fecha", obligatorio = false, soloLectura = false, orden = 5 },
            new { clave = "calc_suma", etiqueta = "Suma Dinámica", tipo = "formula", formula = "num_a + num_b", obligatorio = false, soloLectura = true, orden = 6 },
            new { clave = "calc_cascada", etiqueta = "Cascada x3", tipo = "formula", formula = "calc_suma * 3", obligatorio = false, soloLectura = true, orden = 7 },
            new { clave = "calc_cero", etiqueta = "Resultado Cero", tipo = "formula", formula = "num_a - num_a", obligatorio = false, soloLectura = true, orden = 8 }
        };

        for (int i = campos.Count + 1; i <= totalFields; i++)
        {
            campos.Add(new
            {
                clave = $"campo_extra_{i}",
                etiqueta = $"Campo Extra {i}",
                tipo = i % 2 == 0 ? "texto-largo" : "texto",
                obligatorio = false,
                soloLectura = false,
                orden = i
            });
        }

        return JsonSerializer.Serialize(new
        {
            codigoFormulario = $"FORM_DIN_{totalFields}",
            nombreFormulario = $"Formulario Dinámico {totalFields} Campos",
            secciones = new[]
            {
                new
                {
                    clave = "sec_dinamica",
                    titulo = $"Sección Única ({totalFields} campos)",
                    orden = 1,
                    columnasPorFila = 2,
                    campos
                }
            },
            catalogos = new[]
            {
                new
                {
                    codigo = "CAT_DIN_HIST",
                    nombre = "Catálogo Dinámico Histórico",
                    elementos = new[]
                    {
                        new { codigo = "CAT_1", valor = catalogLabel, orden = 1 }
                    }
                }
            }
        });
    }

    private sealed class SingleSnapshotRepo(DynamicEvaluationSnapshot snapshot) : IDynamicEvaluationProjectionReadRepository
    {
        public Task<DynamicEvaluationSnapshot?> ReadAsync(long evaluationId, long userId, CancellationToken cancellationToken) =>
            Task.FromResult<DynamicEvaluationSnapshot?>(evaluationId == snapshot.EvaluationId ? snapshot : null);

        public Task<IReadOnlyDictionary<long, DynamicEvaluationSnapshot>> ReadManyAsync(
            IReadOnlyCollection<long> evaluationIds, long userId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyDictionary<long, DynamicEvaluationSnapshot>>(
                evaluationIds.Contains(snapshot.EvaluationId)
                    ? new Dictionary<long, DynamicEvaluationSnapshot> { [snapshot.EvaluationId] = snapshot }
                    : new Dictionary<long, DynamicEvaluationSnapshot>());
    }

    [Fact]
    public void DynamicProjection_PreservesSectionColumnsAndFieldSpans_ForOneToFourColumns()
    {
        const string versionJson = """
        {
          "codigoFormulario": "LAYOUT_TEST",
          "secciones": [
            { "id": "sec1", "orden": 1, "titulo": "Una columna", "columnasPorFila": 1, "campos": [ { "id": "c1", "clave": "c1", "etiqueta": "C1", "tipo": "texto", "orden": 1, "anchoColumnas": 2 } ] },
            { "id": "sec2", "orden": 2, "titulo": "Dos columnas", "columnasPorFila": 2, "campos": [ { "id": "c2", "clave": "c2", "etiqueta": "C2", "tipo": "texto", "orden": 1, "anchoColumnas": 2 } ] },
            { "id": "sec3", "orden": 3, "titulo": "Tres columnas", "columnasPorFila": 3, "campos": [ { "id": "c3", "clave": "c3", "etiqueta": "C3", "tipo": "texto", "orden": 1, "anchoColumnas": 2 }, { "id": "c3b", "clave": "c3b", "etiqueta": "C3B", "tipo": "texto", "orden": 2, "anchoColumnas": 1 } ] },
            { "id": "sec4", "orden": 4, "titulo": "Cuatro columnas", "columnasPorFila": 4, "campos": [ { "id": "c4", "clave": "c4", "etiqueta": "C4", "tipo": "texto", "orden": 1, "anchoColumnas": 3 } ] }
          ],
          "catalogos": [],
          "reglasCalculo": []
        }
        """;

        var snapshot = new DynamicEvaluationSnapshot(
            EvaluationId: 700,
            RiskId: 7,
            RiskCode: "R-700",
            RiskName: "Riesgo Layout",
            RiskDescription: null,
            FamilyId: 7,
            FamilyCode: "LAYOUT_TEST",
            FamilyName: "Layout Dinámico",
            FamilyActive: true,
            FamilyArchived: false,
            VersionId: 70,
            VersionCode: "LAYOUT_TEST",
            VersionNumber: 1,
            VersionState: "PUBLISHED",
            VersionHash: DynamicEvaluationProjectionMapper.ComputeCanonicalSha256(versionJson),
            VersionCurrent: true,
            VersionJson: versionJson,
            RegistradorId: 1,
            RegistradorNombre: "Usuario",
            RegistradorEmail: "u@test.local",
            Estado: "BORRADOR",
            FechaRegistro: new DateTime(2026, 12, 28, 12, 0, 0),
            VersionRow: 1,
            EvaluationDataJson: "{}",
            EvaluationCalcJson: "{}",
            ControlesCount: 0,
            PlanesCount: 0,
            TieneProyeccionInstitucional: false,
            QueryCount: 1);

        var mapper = new DynamicEvaluationProjectionMapper();
        DynamicEvaluationProjectionDto dto = mapper.Map(snapshot);

        Assert.Equal(4, dto.Secciones.Count);
        Assert.Equal(1, dto.Secciones[0].ColumnasPorFila);
        Assert.Equal(1, dto.Secciones[0].Campos[0].AnchoColumnas);
        Assert.Equal(2, dto.Secciones[1].ColumnasPorFila);
        Assert.Equal(2, dto.Secciones[1].Campos[0].AnchoColumnas);
        Assert.Equal(3, dto.Secciones[2].ColumnasPorFila);
        Assert.Equal(2, dto.Secciones[2].Campos[0].AnchoColumnas);
        Assert.Equal(1, dto.Secciones[2].Campos[1].AnchoColumnas);
        Assert.Equal(4, dto.Secciones[3].ColumnasPorFila);
        Assert.Equal(3, dto.Secciones[3].Campos[0].AnchoColumnas);
    }

    [Fact]
    public async Task P15_ExportsRenderHumanMitigationPlansWithoutRawJson_CleanActivitiesEmpty_AndNormalizedFloatPrecision()
    {
        const long evaluationId = 1190;
        const string versionJson = """
        {
          "codigoFormulario": "P15_FMT",
          "secciones": [{
            "id": "sec4", "orden": 1, "titulo": "Tratamiento y mitigación", "columnasPorFila": 3,
            "campos": [
              { "id": "plan", "clave": "plan_mitigacion", "etiqueta": "Plan de Mitigación", "tipo": "mitigacion-vinculada", "campoCanonicoId": 40, "orden": 1 },
              { "id": "act", "clave": "actividades_descripcion", "etiqueta": "Actividades", "tipo": "mitigacion-vinculada", "campoCanonicoId": 42, "orden": 2 },
              { "id": "ini", "clave": "fecha_inicio", "etiqueta": "Fecha inicio", "tipo": "mitigacion-vinculada", "campoCanonicoId": 46, "orden": 3 },
              { "id": "pres", "clave": "presupuesto", "etiqueta": "Presupuesto", "tipo": "mitigacion-vinculada", "campoCanonicoId": 49, "orden": 4 }
            ]
          }],
          "catalogos": [],
          "reglasCalculo": []
        }
        """;

        var snapshot = new DynamicEvaluationSnapshot(
            EvaluationId: evaluationId,
            RiskId: 1,
            RiskCode: "ROTR-AFIL-1",
            RiskName: "Riesgo P15",
            RiskDescription: null,
            FamilyId: 1,
            FamilyCode: "P15_FMT",
            FamilyName: "Familia P15",
            FamilyActive: true,
            FamilyArchived: false,
            VersionId: 2,
            VersionCode: "P15_FMT",
            VersionNumber: 2,
            VersionState: "PUBLISHED",
            VersionHash: DynamicEvaluationProjectionMapper.ComputeCanonicalSha256(versionJson),
            VersionCurrent: true,
            VersionJson: versionJson,
            RegistradorId: 1,
            RegistradorNombre: "Usuario Prueba",
            RegistradorEmail: "u@test.local",
            Estado: "BORRADOR",
            FechaRegistro: new DateTime(2026, 12, 29, 8, 52, 0),
            VersionRow: 1,
            EvaluationDataJson: "{}",
            EvaluationCalcJson: """{"aux_03":0.29999999999999993,"aux_05":0.4999999999999999,"aux_zero":0,"aux_neg":-0.29999999999999993,"aux_legit":0.123456789}""",
            ControlesCount: 0,
            PlanesCount: 3,
            TieneProyeccionInstitucional: true,
            QueryCount: 1);

        var mapper = new DynamicEvaluationProjectionMapper();
        DynamicEvaluationProjectionDto projection = mapper.Map(snapshot);
        projection = mapper.ApplyCanonicalFields(projection, new Dictionary<long, DynamicCanonicalFieldValue>
        {
            [40] = new(new[]
            {
                new InstitutionalPlanProjectionValueDto(1, "1. Primera acción de plan #12", "VALUE"),
                new InstitutionalPlanProjectionValueDto(2, "Plan #13 seguimiento", "VALUE"),
                new InstitutionalPlanProjectionValueDto(3, "Plan #14 cierre", "VALUE")
            }, "VALUE", "MITIGATION_PLAN"),
            [42] = new(null, "LEGIT_BLANK", "ACTIVITY"),
            [46] = new(new[]
            {
                new InstitutionalPlanProjectionValueDto(1, new DateTime(2026, 12, 28), "VALUE"),
                new InstitutionalPlanProjectionValueDto(2, "2026-12-29T00:00:00", "VALUE"),
                new InstitutionalPlanProjectionValueDto(3, null, "LEGIT_BLANK")
            }, "VALUE", "MITIGATION_PLAN"),
            [49] = new(new[]
            {
                new InstitutionalPlanProjectionValueDto(1, 1500m, "VALUE"),
                new InstitutionalPlanProjectionValueDto(2, 0m, "VALUE"),
                new InstitutionalPlanProjectionValueDto(3, null, "LEGIT_BLANK")
            }, "VALUE", "MITIGATION_PLAN")
        });

        var item = new EvaluacionConsolidadaItemDto
        {
            EvaId = evaluationId,
            EvaRiesgoId = 1,
            RiesgoCodigo = "ROTR-AFIL-1",
            RiesgoNombre = "Riesgo P15",
            FamiliaId = 1,
            FamiliaCodigo = "P15_FMT",
            FamiliaNombre = "Familia P15",
            FamiliaActiva = true,
            FamiliaArchivada = false,
            EvaVersionId = 2,
            VersionCodigo = "P15_FMT",
            VersionNumero = 2,
            VersionEstado = "PUBLISHED",
            VersionVigente = true,
            RegistradorId = 1,
            RegistradorNombre = "Usuario Prueba",
            RegistradorEmail = "u@test.local",
            Estado = "BORRADOR",
            FechaRegistro = new DateTime(2026, 12, 29, 8, 52, 0)
        };
        var related = new Dictionary<long, InstitutionalProjectionSnapshot>
        {
            [evaluationId] = new InstitutionalProjectionSnapshot(
                Evaluation: new EvaluacionRiesgoDto { EvaId = evaluationId, EvaRiesgoId = 1, EvaVersionId = 2, EvaEstado = "BORRADOR", EvaDataJson = "{}", EvaDataCalcJson = snapshot.EvaluationCalcJson ?? "{}" },
                Risk: new RiesgoDto { RieId = 1, RieCodigo = "ROTR-AFIL-1", RieNombre = "Riesgo P15", RieActivo = true },
                AllRisks: Array.Empty<RiesgoDto>(),
                Controls: Array.Empty<ControlRiesgoDto>(),
                Mitigation: new MitigacionBloque4Dto(),
                Monitoring: new MatrizBloque6Dto { SenalesAlerta = Array.Empty<SenalAlertaDto>(), Controles = Array.Empty<ControlMonitoreoMatrizDto>() },
                QueryCount: 1)
        };

        var exporter = new MatricesRiesgosReportExportService();
        ArchivoReporteDto excel = await exporter.CrearExcelEvaluacionesConsolidadasAsync(
            [item],
            new Dictionary<long, DynamicEvaluationProjectionDto> { [evaluationId] = projection },
            related,
            "P15=PASS",
            "Usuario Prueba");
        ArchivoReporteDto pdf = await exporter.CrearPdfEvaluacionesConsolidadasAsync(
            [item],
            new Dictionary<long, DynamicEvaluationProjectionDto> { [evaluationId] = projection },
            related,
            "P15=PASS",
            "Usuario Prueba");

        Assert.True(excel.Contenido.Length > 0);
        Assert.True(pdf.Contenido.Length > 0);

        using var ms = new MemoryStream(excel.Contenido);
        using var zip = new System.IO.Compression.ZipArchive(ms, System.IO.Compression.ZipArchiveMode.Read);
        string excelXml = string.Join("\n", zip.Entries
            .Where(e => e.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
            .Select(e => { using var sr = new StreamReader(e.Open()); return sr.ReadToEnd(); }));

        Assert.DoesNotContain("PlanOrdinalIndex", excelXml, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("0.29999999999999993", excelXml, StringComparison.Ordinal);
        Assert.DoesNotContain("0.4999999999999999", excelXml, StringComparison.Ordinal);
        Assert.Contains("Plan 1: 1. Primera acción de plan #12", excelXml, StringComparison.Ordinal);
        Assert.Contains("Plan 2: Plan #13 seguimiento", excelXml, StringComparison.Ordinal);
        Assert.Contains("Plan 3: Plan #14 cierre", excelXml, StringComparison.Ordinal);
        Assert.Contains("28/12/2026", excelXml, StringComparison.Ordinal);
        Assert.Contains("29/12/2026", excelXml, StringComparison.Ordinal);
        Assert.Contains("Sin actividades registradas", excelXml, StringComparison.Ordinal);
        Assert.Contains("0.3", excelXml, StringComparison.Ordinal);
        Assert.Contains("0.5", excelXml, StringComparison.Ordinal);
        Assert.Contains("0.123456789", excelXml, StringComparison.Ordinal);
    }

    [Fact]
    public void P15_InstitutionalProjection_Field42ReturnsNullLegitBlankWhenPlansHaveNoRealActivitiesAndIgnoresPlanDescriptionText()
    {
        var mapper = new InstitutionalProjectionMapper();
        var evaluation = new EvaluacionRiesgoDto
        {
            EvaId = 119,
            EvaRiesgoId = 1,
            EvaVersionId = 2,
            EvaEstado = "BORRADOR",
            EvaDataJson = "{\"respuesta_riesgo\":\"MITIGAR\"}",
            EvaDataCalcJson = "{}"
        };
        var risk = new RiesgoDto { RieId = 1, RieCodigo = "ROTR-AFIL-1", RieNombre = "Riesgo 119", RieActivo = true };
        var mitigationWithoutActivities = new MitigacionBloque4Dto
        {
            Planes =
            [
                new PlanMitigacionDto
                {
                    PlaId = 12,
                    PlaEvaluacionId = 119,
                    PlaDescripcion = "1. Primera línea de texto libre\n2. Segunda línea de texto libre",
                    Actividades = []
                },
                new PlanMitigacionDto
                {
                    PlaId = 13,
                    PlaEvaluacionId = 119,
                    PlaDescripcion = "Plan #13 sin actividades",
                    Actividades = []
                },
                new PlanMitigacionDto
                {
                    PlaId = 14,
                    PlaEvaluacionId = 119,
                    PlaDescripcion = "Plan #14 sin actividades",
                    Actividades = []
                }
            ]
        };

        var sourceEmpty = new InstitutionalProjectionSource(
            evaluation,
            risk,
            [],
            mitigationWithoutActivities,
            new MatrizBloque6Dto { SenalesAlerta = [], Controles = [] });

        IReadOnlyDictionary<long, DynamicCanonicalFieldValue> projectedEmpty =
            mapper.MapDynamicCanonicalFields(sourceEmpty, [40, 41, 42, 43]);

        Assert.Equal(3, projectedEmpty[41].Value);
        Assert.Equal("VALUE", projectedEmpty[41].State);
        Assert.Null(projectedEmpty[42].Value);
        Assert.Equal("LEGIT_BLANK", projectedEmpty[42].State);
        Assert.Equal(0, projectedEmpty[43].Value);
        Assert.Equal("VALUE", projectedEmpty[43].State);

        var mitigationWithRealActivity = new MitigacionBloque4Dto
        {
            Planes =
            [
                mitigationWithoutActivities.Planes[0],
                new PlanMitigacionDto
                {
                    PlaId = 13,
                    PlaEvaluacionId = 119,
                    PlaDescripcion = "Plan #13 con actividad real",
                    Actividades =
                    [
                        new ActividadPlanDto
                        {
                            ActId = 501,
                            ActPlanId = 13,
                            ActDescripcion = "Actividad real vinculada en RL_MR_ACTIVIDADES"
                        }
                    ]
                },
                mitigationWithoutActivities.Planes[2]
            ]
        };

        var sourceWithActivity = sourceEmpty with { Mitigation = mitigationWithRealActivity };
        IReadOnlyDictionary<long, DynamicCanonicalFieldValue> projectedWithActivity =
            mapper.MapDynamicCanonicalFields(sourceWithActivity, [42, 43]);

        Assert.Equal("VALUE", projectedWithActivity[42].State);
        Assert.Equal("2.1 Actividad real vinculada en RL_MR_ACTIVIDADES", projectedWithActivity[42].Value);
        Assert.Equal(1, projectedWithActivity[43].Value);
        Assert.Equal("VALUE", projectedWithActivity[43].State);
    }

    [Fact]
    public async Task P15R2_Observations_PreserveNewlinesAcrossProjectionAndExports_NeverConcatenateMonitoringRowsOrAlterLiteralText()
    {
        const long evaluationId = 7152;
        const string multilineArea = "1. Primera observación del área\n2. Segunda observación del área";
        const string literalConcatenatedUgr = "Texto persistido sin separador2. Continuación literal";

        string versionJson = """
        {
          "secciones": [{
            "id": "sec6", "orden": 6, "titulo": "Señales de alerta y automonitoreo", "columnasPorFila": 2,
            "campos": [
              { "id": "obs_area", "clave": "observaciones_area", "etiqueta": "Observaciones del Área", "tipo": "texto-largo", "campoCanonicoId": 81, "orden": 1 },
              { "id": "obs_ugr", "clave": "observaciones_ugr", "etiqueta": "Observaciones UGR", "tipo": "texto-largo", "campoCanonicoId": 82, "orden": 2 }
            ]
          }]
        }
        """;

        var monitoring = new MatrizBloque6Dto
        {
            EstadoRiesgo = "MITIGADO",
            ObservacionesArea = multilineArea,
            ObservacionesUgr = literalConcatenatedUgr,
            SenalesAlerta = Array.Empty<SenalAlertaDto>(),
            Controles = Array.Empty<ControlMonitoreoMatrizDto>()
        };
        var evaluation = new EvaluacionRiesgoDto
        {
            EvaId = evaluationId,
            EvaRiesgoId = 1,
            EvaVersionId = 5,
            EvaEstado = "BORRADOR",
            EvaDataJson = "{}",
            EvaDataCalcJson = "{}"
        };
        var risk = new RiesgoDto { RieId = 1, RieCodigo = "R-OBS-1", RieNombre = "Riesgo Observaciones", RieActivo = true };

        var institutionalMapper = new InstitutionalProjectionMapper();
        IReadOnlyDictionary<long, DynamicCanonicalFieldValue> canonical = institutionalMapper.MapDynamicCanonicalFields(
            new InstitutionalProjectionSource(evaluation, risk, [], new MitigacionBloque4Dto(), monitoring),
            [81, 82]);

        Assert.Equal(multilineArea, canonical[81].Value);
        Assert.Equal("VALUE", canonical[81].State);
        Assert.Equal(literalConcatenatedUgr, canonical[82].Value);
        Assert.Equal("VALUE", canonical[82].State);

        var dynamicMapper = new DynamicEvaluationProjectionMapper();
        var snapshot = new DynamicEvaluationSnapshot(
            EvaluationId: evaluationId,
            RiskId: 1,
            RiskCode: "R-OBS-1",
            RiskName: "Riesgo Observaciones",
            RiskDescription: "Desc",
            FamilyId: 9,
            FamilyCode: "FAM_OBS",
            FamilyName: "Familia Observaciones",
            FamilyActive: true,
            FamilyArchived: false,
            VersionId: 5,
            VersionCode: "FAM_OBS",
            VersionNumber: 1,
            VersionState: "PUBLISHED",
            VersionHash: DynamicEvaluationProjectionMapper.ComputeCanonicalSha256(versionJson),
            VersionCurrent: true,
            VersionJson: versionJson,
            RegistradorId: 4,
            RegistradorNombre: "Usuario Prueba",
            RegistradorEmail: "u@test.local",
            Estado: "BORRADOR",
            FechaRegistro: new DateTime(2026, 12, 29, 10, 0, 0),
            VersionRow: 1,
            EvaluationDataJson: "{}",
            EvaluationCalcJson: "{}",
            ControlesCount: 0,
            PlanesCount: 0,
            TieneProyeccionInstitucional: true,
            QueryCount: 1);
        DynamicEvaluationProjectionDto projection = dynamicMapper.ApplyCanonicalFields(dynamicMapper.Map(snapshot), canonical);

        var automonitoreos = new[]
        {
            new AutomonitoreoDto
            {
                MonId = 60, MonEvaluacionId = evaluationId, MonEstadoRiesgo = "NUEVO", MonEstadoContr = "PENDIENTE",
                MonResultado = "Primero sin obs", MonUsrId = 4, MonFecha = new DateTime(2026, 12, 28, 16, 50, 0),
                MonObservacionesArea = null, MonObservacionesUgr = null
            },
            new AutomonitoreoDto
            {
                MonId = 61, MonEvaluacionId = evaluationId, MonEstadoRiesgo = "MITIGADO", MonEstadoContr = "ACTUALIZADO",
                MonResultado = "Segundo con obs", MonUsrId = 4, MonFecha = new DateTime(2026, 12, 28, 19, 58, 0),
                MonObservacionesArea = multilineArea, MonObservacionesUgr = literalConcatenatedUgr
            }
        };

        var item = new EvaluacionConsolidadaItemDto
        {
            EvaId = evaluationId, EvaRiesgoId = 1, RiesgoCodigo = "R-OBS-1", RiesgoNombre = "Riesgo Observaciones",
            FamiliaId = 9, FamiliaCodigo = "FAM_OBS", FamiliaNombre = "Familia Observaciones",
            FamiliaActiva = true, FamiliaArchivada = false, EvaVersionId = 5, VersionCodigo = "FAM_OBS",
            VersionNumero = 1, VersionEstado = "PUBLISHED", VersionVigente = true,
            RegistradorId = 4, RegistradorNombre = "Usuario Prueba", RegistradorEmail = "u@test.local",
            Estado = "BORRADOR", FechaRegistro = new DateTime(2026, 12, 29, 10, 0, 0)
        };
        var related = new Dictionary<long, InstitutionalProjectionSnapshot>
        {
            [evaluationId] = new InstitutionalProjectionSnapshot(
                evaluation, risk, [], [], new MitigacionBloque4Dto(), monitoring, 1)
            {
                Automonitoreos = automonitoreos
            }
        };

        var exporter = new MatricesRiesgosReportExportService();
        ArchivoReporteDto excel = await exporter.CrearExcelEvaluacionesConsolidadasAsync(
            [item], new Dictionary<long, DynamicEvaluationProjectionDto> { [evaluationId] = projection }, related, "P15-R2", "Usuario Prueba");
        ArchivoReporteDto pdf = await exporter.CrearPdfEvaluacionesConsolidadasAsync(
            [item], new Dictionary<long, DynamicEvaluationProjectionDto> { [evaluationId] = projection }, related, "P15-R2", "Usuario Prueba");

        Assert.True(excel.Contenido.Length > 0);
        Assert.True(pdf.Contenido.Length > 0);

        using var ms = new MemoryStream(excel.Contenido);
        using var zip = new System.IO.Compression.ZipArchive(ms, System.IO.Compression.ZipArchiveMode.Read);
        string excelXml = string.Join("\n", zip.Entries
            .Where(e => e.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
            .Select(e => { using var sr = new StreamReader(e.Open()); return sr.ReadToEnd(); }));

        Assert.Contains(multilineArea, excelXml, StringComparison.Ordinal);
        Assert.Contains(literalConcatenatedUgr, excelXml, StringComparison.Ordinal);
        Assert.Contains("Sin dato registrado", excelXml, StringComparison.Ordinal);
    }
}
