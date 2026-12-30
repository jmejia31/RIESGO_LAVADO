using System.IO.Compression;
using System.Text;
using RL.API.Features.MatricesRiesgos.Application;
using RL.API.Features.MatricesRiesgos.Contracts;
using RL.API.Features.MatricesRiesgos.Persistence;
using Xunit;

namespace RL.API.Tests.Features.MatricesRiesgos;

public sealed class MatricesRiesgosReportExportBloqueATests
{
    [Fact]
    public async Task ExportarPdfYExcel_NormalizaEstadosTecnicosYPreservaTextosDe2000CaracteresConContinuacionAsociada()
    {
        var service = new MatricesRiesgosReportExportService();
        string indicadorLargo = "Señal institucional LA/FT con tildes, eñes (diseño, verificación, 85 %)\n"
            + string.Join(" ", Enumerable.Range(1, 140).Select(i => $"segmento_{i:D3}"));
        Assert.True(indicadorLargo.Length > 1500 && indicadorLargo.Length <= 2000);

        string resultadoLargo = "Resultado de automonitoreo con tildes y eñes (evaluación, actualización, 71.5 %)\n"
            + string.Join(" ", Enumerable.Range(1, 140).Select(i => $"detalle_{i:D3}"));
        Assert.True(resultadoLargo.Length > 1500 && resultadoLargo.Length <= 2000);

        var evaluacion = new EvaluacionConsolidadaItemDto
        {
            EvaId = 116,
            EvaRiesgoId = 113,
            EvaVersionId = 168,
            RiesgoCodigo = "RO-001",
            RiesgoNombre = "Incumplimiento de procedimientos institucionales",
            FamiliaId = 48,
            FamiliaCodigo = "MRI01",
            FamiliaNombre = "Matriz Institucional LA/FT",
            FamiliaActiva = true,
            FamiliaArchivada = false,
            VersionCodigo = "MRI01",
            VersionNumero = 1,
            VersionEstado = "PUBLISHED",
            VersionVigente = true,
            RegistradorId = 4,
            RegistradorNombre = "Javier Mejía",
            RegistradorEmail = "javier@ihss.local",
            FechaRegistro = new DateTime(2026, 12, 30, 7, 47, 0),
            Estado = "BORRADOR"
        };

        var proyeccion = new DynamicEvaluationProjectionDto(
            EvaluationId: 116,
            RiskId: 113,
            RiskCode: "RO-001",
            RiskName: "Incumplimiento de procedimientos institucionales",
            RiskDescription: "Descripción del riesgo",
            FamilyId: 48,
            FamilyCode: "MRI01",
            FamilyName: "Matriz Institucional LA/FT",
            FamilyActive: true,
            FamilyArchived: false,
            VersionId: 168,
            VersionCode: "MRI01",
            VersionNumber: 1,
            VersionState: "PUBLISHED",
            VersionHash: new string('a', 64),
            VersionCurrent: true,
            RegistradorId: 4,
            RegistradorNombre: "Javier Mejía",
            RegistradorEmail: "javier@ihss.local",
            Estado: "BORRADOR",
            FechaRegistro: new DateTime(2026, 12, 30, 7, 47, 0),
            VersionRow: 11,
            TotalSecciones: 1,
            TotalCampos: 5,
            TotalCamposVisibles: 5,
            Secciones:
            [
                new DynamicEvaluationSectionDto(
                    SeccionId: "bloque_6",
                    Orden: 6,
                    Titulo: "6. Señales de alerta y automonitoreo",
                    Descripcion: null,
                    Campos:
                    [
                        CrearCampo("senales_alerta", "Señales de Alerta", 70, $"1. {indicadorLargo}"),
                        CrearCampo("estado_riesgo_monitoreo", "Estado del Riesgo", 71, "MITIGADO"),
                        CrearCampo("estado_control_preventivo", "Estado del Control Preventivo", 72, "SE_MANTIENE"),
                        CrearCampo("estado_control_detectivo", "Estado del Control Detectivo", 75, "NO_SE_MANTIENE"),
                        CrearCampo("estado_control_correctivo", "Estado del Control Correctivo", 78, "REQUIERE_ACTUALIZACION")
                    ]) { ColumnasPorFila = 2 }
            ],
            ResumenCalculosPersistidos: new Dictionary<string, object?>(),
            DatosComplementarios: new DynamicEvaluationComplementaryDto(3, 1, true));

        var snapshot = new InstitutionalProjectionSnapshot(
            Evaluation: new EvaluacionRiesgoDto
            {
                EvaId = 116, EvaRiesgoId = 113, EvaVersionId = 168, EvaEstado = "BORRADOR",
                EvaDataJson = "{}", EvaDataCalcJson = "{}", EvaFechaEval = new DateTime(2026, 12, 30, 7, 47, 0),
                EvaUsrEval = 4, EvaActivo = true
            },
            Risk: new RiesgoDto
            {
                RieId = 113, RieCodigo = "RO-001", RieNombre = "Incumplimiento de procedimientos institucionales",
                RieDescripcion = "Descripción", RieActivo = true
            },
            AllRisks: [],
            Controls:
            [
                new ControlRiesgoDto
                {
                    ConId = 10053, ConEvaluacionId = 116, ConTipo = "PREVENTIVO",
                    ConDescripcion = "Control preventivo", ConAutomatizacion = "MANUAL",
                    ConEstado = "ACTIVO", ConEstadoMonitoreo = "SE_MANTIENE", ConEfectividadMonitoreo = 85m
                },
                new ControlRiesgoDto
                {
                    ConId = 10055, ConEvaluacionId = 116, ConTipo = "CORRECTIVO",
                    ConDescripcion = "Control correctivo", ConAutomatizacion = "SEMIAUTOMATIZADO",
                    ConEstado = "ACTIVO", ConEstadoMonitoreo = "REQUIERE_ACTUALIZACION", ConEfectividadMonitoreo = 50m
                }
            ],
            Mitigation: new MitigacionBloque4Dto(),
            Monitoring: new MatrizBloque6Dto
            {
                SenalesAlerta =
                [
                    new SenalAlertaDto
                    {
                        AleId = 1, AleEvaluacionId = 116, AleCodigo = "RO001-SA-001",
                        AleIndicador = indicadorLargo, AleEstado = "ACTIVO",
                        AleFechaDisparo = new DateTime(2026, 12, 30, 7, 47, 0)
                    }
                ],
                EstadoRiesgo = "MITIGADO"
            },
            QueryCount: 1)
        {
            Automonitoreos =
            [
                new AutomonitoreoDto
                {
                    MonId = 5, MonEvaluacionId = 116, MonEstadoRiesgo = "PENDIENTE",
                    MonEstadoContr = "PENDIENTE", MonResultado = "Observación registrada",
                    MonUsrId = 4, MonFecha = new DateTime(2026, 12, 30, 2, 37, 2)
                },
                new AutomonitoreoDto
                {
                    MonId = 6, MonEvaluacionId = 116, MonEstadoRiesgo = "NUEVO",
                    MonEstadoContr = "REQUIERE_ACTUALIZACION", MonResultado = resultadoLargo,
                    MonUsrId = 4, MonFecha = new DateTime(2026, 12, 30, 2, 38, 32)
                },
                new AutomonitoreoDto
                {
                    MonId = 7, MonEvaluacionId = 116, MonEstadoRiesgo = "MITIGADO",
                    MonEstadoContr = "NO_SE_MANTIENE", MonResultado = "Seguimiento operativo",
                    MonUsrId = 4, MonFecha = new DateTime(2026, 12, 30, 2, 40, 0), MonActivo = false
                }
            ]
        };

        var proyecciones = new Dictionary<long, DynamicEvaluationProjectionDto> { [116] = proyeccion };
        var snapshots = new Dictionary<long, InstitutionalProjectionSnapshot> { [116] = snapshot };

        ArchivoReporteDto pdf = await service.CrearPdfEvaluacionesConsolidadasAsync(
            [evaluacion], proyecciones, snapshots, "RO-001", "Javier Mejía");
        ArchivoReporteDto excel = await service.CrearExcelEvaluacionesConsolidadasAsync(
            [evaluacion], proyecciones, snapshots, "RO-001", "Javier Mejía");

        // Verificar PDF físico válido y sin truncamiento
        Assert.True(pdf.Contenido.Length > 1000);
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(pdf.Contenido, 0, 5));

        // Verificar Excel físico (.xlsx OpenXML) con etiquetas institucionales y textos completos hasta 2,000 caracteres
        string excelXml = ExtraerTextoXmlExcel(excel.Contenido);
        Assert.Contains("Mitigado", excelXml);
        Assert.Contains("Se mantiene", excelXml);
        Assert.Contains("No se mantiene", excelXml);
        Assert.Contains("Requiere actualización", excelXml);
        Assert.Contains("Pendiente", excelXml);
        Assert.Contains("Nuevo", excelXml);
        Assert.Contains("Estado administrativo", excelXml);
        Assert.Contains("Activo", excelXml);
        Assert.Contains("Inactivo", excelXml);
        Assert.Contains("segmento_140", excelXml);
        Assert.Contains("detalle_140", excelXml);
        Assert.DoesNotContain("NO_SE_MANTIENE", excelXml);
        Assert.DoesNotContain("SE_MANTIENE", excelXml);
        Assert.DoesNotContain("REQUIERE_ACTUALIZACION", excelXml);
        Assert.DoesNotContain("Etiqueta no disponible", excelXml);
    }

    private static string ExtraerTextoXmlExcel(byte[] xlsxBytes)
    {
        var sb = new StringBuilder();
        using var ms = new MemoryStream(xlsxBytes);
        using var zip = new ZipArchive(ms, ZipArchiveMode.Read);
        foreach (ZipArchiveEntry entry in zip.Entries)
        {
            if (entry.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
            {
                using var reader = new StreamReader(entry.Open(), Encoding.UTF8);
                sb.AppendLine(reader.ReadToEnd());
            }
        }
        return sb.ToString();
    }

    private static DynamicEvaluationFieldDto CrearCampo(string clave, string etiqueta, long canonicoId, string valor) =>
        new(
            CampoId: clave,
            Clave: clave,
            Etiqueta: etiqueta,
            CampoCanonicoId: canonicoId,
            Tipo: "texto",
            Orden: (int)canonicoId,
            Requerido: false,
            EsCalculado: false,
            SoloLectura: true,
            Visible: true,
            Cardinalidad: "SCALAR",
            Origen: "MONITORING",
            Valor: valor,
            ValorVisible: valor,
            Estado: "VALUE",
            CatalogoCodigo: null,
            CatalogoRevisionId: null,
            CatalogoNombre: null);
}
