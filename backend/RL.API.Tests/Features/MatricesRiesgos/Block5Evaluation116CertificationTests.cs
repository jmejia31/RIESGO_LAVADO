using System.Globalization;
using System.Text.Json;
using RL.API.Features.MatricesRiesgos.Domain;
using Xunit;

namespace RL.API.Tests.Features.MatricesRiesgos;

/// <summary>
/// Certificación matemática independiente del Bloque 5 (Cálculos auxiliares y verificaciones,
/// 20 campos F15..F34) reproduciendo en memoria los insumos reales de Evaluación #116
/// (RO-001, MRI01 v1, frecuencia=3, impacto=4, escalas 4/2/3 -> ETP=0.715) sin modificar Oracle.
/// </summary>
public sealed class Block5Evaluation116CertificationTests
{
    private static readonly string DefinitionJson = JsonSerializer.Serialize(new
    {
        secciones = new[]
        {
            new
            {
                campos = InstitutionalFormulaDataset.All.Select(f => new
                {
                    clave = f.TargetField,
                    formula = f.SemanticExpression
                })
            }
        }
    });

    private static readonly string Evaluation116ResponsesJson = JsonSerializer.Serialize(new
    {
        frecuencia_inherente = 3,
        impacto_inherente = 4,
        riesgo_inherente_descripcion = "Incumplimiento de procedimientos institucionales",
        control_preventivo = "Aplicación de procedimientos institucionales",
        escala_preventivo = "Moderado",
        control_detectivo = "Supervisión periódica de operaciones",
        escala_detectivo = "Razonable",
        control_correctivo = "Implementación de planes de mejora",
        escala_correctivo = "Parcialmente Efectivo"
    });

    private static FormulaRuntimeOptions BuildInstitutionalRuntimeOptions()
    {
        CatalogSnapshot riskLevels = MatrizRiesgosCatalogoCanonico.CrearSnapshotNivelRiesgo("CAT_NIVEL_RIESGO");
        CatalogSnapshot scale = new("CAT_EFECTIVIDAD_ESCALA", true,
        [
            new(1, "Inexistente", "Inexistente", 1, true),
            new(2, "Inefectivo", "Inefectivo", 2, true),
            new(3, "Razonable", "Razonable", 3, true),
            new(4, "Parcialmente Efectivo", "Parcialmente Efectivo", 4, true),
            new(5, "Moderado", "Moderado", 5, true),
            new(6, "Alta Efectividad", "Alta Efectividad", 6, true)
        ]);
        CatalogSnapshot level = new("CAT_EFECTIVIDAD_NIVEL", true,
        [
            new(11, "Inexistente", "0", 1, true),
            new(12, "Inefectivo", "1", 2, true),
            new(13, "Razonable", "2", 3, true),
            new(14, "Parcialmente Efectivo", "3", 4, true),
            new(15, "Moderado", "4", 5, true),
            new(16, "Alta Efectividad", "5", 6, true)
        ]);
        CatalogSnapshot percentage = new("CAT_EFECTIVIDAD_PORCENTAJE", true,
        [
            new(21, "Inexistente", "0", 1, true),
            new(22, "Inefectivo", "0", 2, true),
            new(23, "Razonable", "0.3", 3, true),
            new(24, "Parcialmente Efectivo", "0.5", 4, true),
            new(25, "Moderado", "0.85", 5, true),
            new(26, "Alta Efectividad", "0.9", 6, true)
        ]);

        var catalogs = new[] { riskLevels, scale, level, percentage };
        var catalogPins = catalogs.ToDictionary(c => c.Code, CatalogSnapshotHasher.Compute, StringComparer.OrdinalIgnoreCase);
        var defaultDefs = NativeFunctionCatalog.CreateDefaultDefinitions();
        var functions = new InMemoryFunctionRegistry(defaultDefs);
        var functionPins = defaultDefs.ToDictionary(f => f.Code, f => f.Version, StringComparer.OrdinalIgnoreCase);
        var parameters = new Dictionary<string, FormulaValue>(StringComparer.OrdinalIgnoreCase)
        {
            ["PESO_PREVENTIVO"] = FormulaValue.NumberValue(0.70),
            ["PESO_DETECTIVO"] = FormulaValue.NumberValue(0.15),
            ["PESO_CORRECTIVO"] = FormulaValue.NumberValue(0.15)
        };
        var parameterPins = parameters.Keys.ToDictionary(k => k, _ => 1, StringComparer.OrdinalIgnoreCase);
        var pinning = new CalculationPinning(functionPins, parameterPins, catalogPins, published: true);
        return new FormulaRuntimeOptions(functions, parameters, new CatalogCalculationLookup(catalogs), pinning);
    }

    [Fact]
    public void Evaluation116_Block5All20Fields_MatchIndependentExactArithmeticAndRemainStable()
    {
        var engine = new FormulaEngine();
        FormulaRuntimeOptions options = BuildInstitutionalRuntimeOptions();

        // Ejecutar 3 evaluaciones consecutivas para confirmar determinismo y estabilidad tras múltiples guardados
        FormulaEvaluationResult? previous = null;
        for (int run = 0; run < 3; run++)
        {
            FormulaEvaluationResult result = engine.Evaluate(DefinitionJson, Evaluation116ResponsesJson, options);
            Assert.True(result.Success, string.Join("; ", result.Errors.Select(e => $"{e.Code}:{e.Field}:{e.Message}")));

            // Consistencia Bloques 1, 2 y 3
            Assert.Equal(6d, AsDouble(result, "valor_riesgo_inherente"), 12);
            Assert.Equal("Riesgo Alto", Convert.ToString(result.Values["nivel_riesgo_inherente"], CultureInfo.InvariantCulture));
            Assert.Equal(4d, AsDouble(result, "nivel_control_preventivo"), 12);
            Assert.Equal(0.85d, AsDouble(result, "porcentaje_control_preventivo"), 12);
            Assert.Equal(2d, AsDouble(result, "nivel_control_detectivo"), 12);
            Assert.Equal(0.30d, AsDouble(result, "porcentaje_control_detectivo"), 12);
            Assert.Equal(3d, AsDouble(result, "nivel_control_correctivo"), 12);
            Assert.Equal(0.50d, AsDouble(result, "porcentaje_control_correctivo"), 12);
            Assert.Equal(0.715d, AsDouble(result, "efectividad_total_ponderada"), 12);
            Assert.Equal(2d, AsDouble(result, "frecuencia_residual"), 12);
            Assert.Equal(1d, AsDouble(result, "impacto_residual"), 12);
            Assert.Equal(2d, AsDouble(result, "valor_riesgo_residual"), 12);
            Assert.Equal("Riesgo no significativo", Convert.ToString(result.Values["nivel_riesgo_residual"], CultureInfo.InvariantCulture));

            // Certificación exacta de los 20 campos del Bloque 5 (F15..F34)
            Assert.Equal(0.855d, AsDouble(result, "frecuencia_residual_aux"), 12);
            Assert.Equal(1.14d, AsDouble(result, "impacto_residual_aux"), 12);
            Assert.Equal(3d, AsDouble(result, "suma_residual_redondeada_aux"), 12);
            Assert.Equal(1d, AsDouble(result, "f_base"), 12);
            Assert.Equal(1d, AsDouble(result, "i_base"), 12);
            Assert.Equal(3d, AsDouble(result, "tope_f"), 12);
            Assert.Equal(4d, AsDouble(result, "tope_i"), 12);
            Assert.Equal(2d, AsDouble(result, "capacidad_f_aux"), 12);
            Assert.Equal(3d, AsDouble(result, "capacidad_i_aux"), 12);
            Assert.Equal(1d, AsDouble(result, "resto_aux"), 12);
            Assert.Equal(0d, AsDouble(result, "prefiere_i_aux"), 12);
            Assert.Equal(0d, AsDouble(result, "incremento_i_aux"), 12);
            Assert.Equal(1d, AsDouble(result, "incremento_f_aux"), 12);
            Assert.Equal(2d, AsDouble(result, "valor_riesgo_residual_aux"), 12);
            Assert.Equal(0d, AsDouble(result, "verificacion"), 12);
            Assert.Equal(2d, AsDouble(result, "vrr_2"), 12);
            Assert.Equal(0d, AsDouble(result, "verificar_vrr_2"), 12);
            Assert.Equal(1d, AsDouble(result, "verificar_frecuencia"), 12);
            Assert.Equal(3d, AsDouble(result, "verificar_impacto"), 12);
            Assert.Equal(4d, AsDouble(result, "diferencia_vri_vrr"), 12);

            if (previous is not null)
            {
                Assert.Equal(JsonSerializer.Serialize(previous.Values), JsonSerializer.Serialize(result.Values));
            }
            previous = result;
        }
    }

    [Fact]
    public void Block5_BoundaryAndMissingInputCases_DoNotSilentlySubstituteZero()
    {
        var engine = new FormulaEngine();
        FormulaRuntimeOptions options = BuildInstitutionalRuntimeOptions();

        // Sin controles (ETP = 0): frecuencia_residual = 3, impacto_residual = 4 -> verificar_frecuencia=0, verificar_impacto=0, diferencia=0
        string noControlsJson = JsonSerializer.Serialize(new
        {
            frecuencia_inherente = 3,
            impacto_inherente = 4,
            riesgo_inherente_descripcion = "Sin controles",
            control_preventivo = "N/A",
            escala_preventivo = "Inexistente",
            control_detectivo = "N/A",
            escala_detectivo = "Inexistente",
            control_correctivo = "N/A",
            escala_correctivo = "Inexistente"
        });

        FormulaEvaluationResult noCtrl = engine.Evaluate(DefinitionJson, noControlsJson, options);
        Assert.True(noCtrl.Success);
        Assert.Equal(0d, AsDouble(noCtrl, "efectividad_total_ponderada"), 12);
        Assert.Equal(6d, AsDouble(noCtrl, "valor_riesgo_residual"), 12);
        Assert.Equal(0d, AsDouble(noCtrl, "verificacion"), 12);
        Assert.Equal(0d, AsDouble(noCtrl, "verificar_vrr_2"), 12);
        Assert.Equal(0d, AsDouble(noCtrl, "verificar_frecuencia"), 12);
        Assert.Equal(0d, AsDouble(noCtrl, "verificar_impacto"), 12);
        Assert.Equal(0d, AsDouble(noCtrl, "diferencia_vri_vrr"), 12);

        // Si faltan frecuencia e impacto inherente sin allowPendingDependencies -> rechaza, NO sustituye por 0
        FormulaEvaluationResult missing = engine.Evaluate(DefinitionJson, "{}", options, allowPendingDependencies: false);
        Assert.False(missing.Success);
        Assert.Contains(missing.Errors, e => e.Code == FormulaErrorCode.FORMULA_REFERENCE_UNKNOWN);
    }

    private static double AsDouble(FormulaEvaluationResult result, string key)
    {
        Assert.True(result.Values.TryGetValue(key, out object? raw), $"Falta el campo calculado '{key}'.");
        Assert.NotNull(raw);
        return Convert.ToDouble(raw, CultureInfo.InvariantCulture);
    }
}
