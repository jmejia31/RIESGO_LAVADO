using RL.API.Features.MatricesRiesgos.Application;
using RL.API.Features.MatricesRiesgos.Contracts;
using Xunit;

namespace RL.API.Tests.Features.MatricesRiesgos;

public sealed class CierreFinalLimitesYEtiquetasTests
{
    [Fact]
    public void DynamicEvaluationProjectionMapper_ResuelveEtiquetasHistoricasDeControlesYConservaCodigosOriginales()
    {
        var mapper = new DynamicEvaluationProjectionMapper();
        var baseProjection = new DynamicEvaluationProjectionDto(
            EvaluationId: 116,
            RiskId: 113,
            RiskCode: "RO-001",
            RiskName: "Incumplimiento de procedimientos institucionales",
            RiskDescription: null,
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
            TotalCampos: 4,
            TotalCamposVisibles: 4,
            Secciones:
            [
                new DynamicEvaluationSectionDto(
                    SeccionId: "bloque_6",
                    Orden: 6,
                    Titulo: "6. Señales de alerta y automonitoreo",
                    Descripcion: null,
                    Campos:
                    [
                        CrearCampo("estado_riesgo", "Estado del Riesgo", 71),
                        CrearCampo("estado_ctrl_prev", "Estado del Control Preventivo", 72),
                        CrearCampo("estado_ctrl_det", "Estado del Control Detectivo", 75),
                        CrearCampo("estado_ctrl_corr", "Estado del Control Correctivo", 78)
                    ])
            ],
            ResumenCalculosPersistidos: new Dictionary<string, object?>(),
            DatosComplementarios: new DynamicEvaluationComplementaryDto(3, 1, true));

        var canonicalValues = new Dictionary<long, DynamicCanonicalFieldValue>
        {
            [71] = new("MITIGADO", "VALUE", "MONITORING"),
            [72] = new("SE_MANTIENE", "VALUE", "MONITORING"),
            [75] = new("NO_SE_MANTIENE", "VALUE", "MONITORING"),
            [78] = new("REQUIERE_ACTUALIZACIÓN", "VALUE", "MONITORING")
        };

        var projected = mapper.ApplyCanonicalFields(baseProjection, canonicalValues);
        var fields = projected.Secciones[0].Campos;

        Assert.Equal("MITIGADO", fields[0].Valor);
        Assert.Equal("Mitigado", fields[0].ValorVisible);

        Assert.Equal("SE_MANTIENE", fields[1].Valor);
        Assert.Equal("Se mantiene", fields[1].ValorVisible);

        Assert.Equal("NO_SE_MANTIENE", fields[2].Valor);
        Assert.Equal("No se mantiene", fields[2].ValorVisible);

        Assert.Equal("REQUIERE_ACTUALIZACIÓN", fields[3].Valor);
        Assert.Equal("Requiere actualización", fields[3].ValorVisible);

        // Variante histórica sin tilde y código histórico desconocido preservado sin inventar etiqueta
        var canonicalAscii = new Dictionary<long, DynamicCanonicalFieldValue>
        {
            [78] = new("REQUIERE_ACTUALIZACION", "VALUE", "MONITORING"),
            [71] = new("CODIGO_HISTORICO_NO_CATALOGADO", "VALUE", "MONITORING")
        };
        var projectedAscii = mapper.ApplyCanonicalFields(baseProjection, canonicalAscii);
        Assert.Equal("REQUIERE_ACTUALIZACION", projectedAscii.Secciones[0].Campos[3].Valor);
        Assert.Equal("Requiere actualización", projectedAscii.Secciones[0].Campos[3].ValorVisible);
        Assert.Equal("CODIGO_HISTORICO_NO_CATALOGADO", projectedAscii.Secciones[0].Campos[0].ValorVisible);
    }

    private static DynamicEvaluationFieldDto CrearCampo(string clave, string etiqueta, long canonicoId) =>
        new(clave, clave, etiqueta, canonicoId, "catalogo", (int)canonicoId, false, false, true, true,
            "SCALAR", "MONITORING", null, null, "OPERATIONAL_PENDING", null, null, null);
}
