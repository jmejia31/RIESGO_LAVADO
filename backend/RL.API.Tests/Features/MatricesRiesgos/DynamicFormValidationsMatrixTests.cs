using System.Text.Json;
using RL.API.Features.MatricesRiesgos.Domain;
using Xunit;

namespace RL.API.Tests.Features.MatricesRiesgos;

/// <summary>
/// Matriz técnica de validaciones y dependencias dinámicas (P16: VD-01 a VD-30).
/// Verifica que los formularios dinámicos validen únicamente los campos, condiciones y
/// dependencias declaradas en su versión publicada sin imponer plantillas fijas de 82 campos.
/// </summary>
public sealed class DynamicFormValidationsMatrixTests
{
    private readonly FormularioValidador _validador = new();
    private readonly FormulaEngine _engine = new();

    [Fact]
    public async Task VD01_VD02_VD03_VD11_FormularioUnCampoOBloquesIndependientes_NoExigeCamposAjenosNiCalculos()
    {
        const string unCampoJson = """
        {
          "codigoFormulario": "VD01_SINGLE",
          "secciones": [
            {
              "clave": "s1",
              "titulo": "Única",
              "campos": [
                { "clave": "observacion_simple", "etiqueta": "Observación", "tipo": "texto", "obligatorio": true }
              ]
            }
          ],
          "catalogos": []
        }
        """;

        Assert.Equal(
            EvaluationCalculationMode.SinCalculo,
            EvaluationCalculationContractClassifier.Classify(unCampoJson, hasGovernedBindings: false).Mode);

        FormularioValidationResult r1 = await _validador.ValidarRespuestasAsync(
            JsonSerializer.Serialize(new { observacion_simple = "Registro independiente" }),
            unCampoJson);
        Assert.True(r1.Valido);

        // VD-02 / VD-11: campos de bloques distintos (ej. bloque 4, 5 y 6) con opcional vacío
        const string bloquesDistintosJson = """
        {
          "codigoFormulario": "VD02_MIXED",
          "secciones": [
            { "clave": "b4", "titulo": "Bloque 4", "campos": [{ "clave": "respuesta_riesgo", "etiqueta": "Respuesta", "tipo": "texto", "obligatorio": true }] },
            { "clave": "b5", "titulo": "Bloque 5", "campos": [{ "clave": "nota_opcional", "etiqueta": "Nota opcional", "tipo": "texto", "obligatorio": false }] },
            { "clave": "b6", "titulo": "Bloque 6", "campos": [{ "clave": "observaciones_area", "etiqueta": "Observaciones del Área", "tipo": "texto-largo", "obligatorio": true }] }
          ],
          "catalogos": []
        }
        """;

        Assert.Equal(
            EvaluationCalculationMode.SinCalculo,
            EvaluationCalculationContractClassifier.Classify(bloquesDistintosJson, hasGovernedBindings: false).Mode);

        FormularioValidationResult r2 = await _validador.ValidarRespuestasAsync(
            JsonSerializer.Serialize(new { respuesta_riesgo = "MITIGAR", nota_opcional = "", observaciones_area = "OK" }),
            bloquesDistintosJson);
        Assert.True(r2.Valido);
    }

    [Fact]
    public async Task VD04_VD05_VD26_CombinacionesParcialesConInherenteSinResidual_ClasificaSinCalculoYValidaCatalogos()
    {
        const string partialInherenteJson = """
        {
          "codigoFormulario": "VD05_PARTIAL",
          "secciones": [
            {
              "clave": "s1",
              "titulo": "Inherente",
              "campos": [
                { "clave": "frecuencia_inherente", "etiqueta": "Frecuencia", "tipo": "selector-catalogo", "obligatorio": true, "codigoCatalogo": "MR_FRECUENCIA_1_5" },
                { "clave": "impacto_inherente", "etiqueta": "Impacto", "tipo": "selector-catalogo", "obligatorio": true, "codigoCatalogo": "MR_IMPACTO_1_5" }
              ]
            }
          ],
          "catalogos": [
            { "codigo": "MR_FRECUENCIA_1_5", "elementos": [{ "codigo": "1", "valor": "1" }, { "codigo": "3", "valor": "3" }, { "codigo": "5", "valor": "5" }] },
            { "codigo": "MR_IMPACTO_1_5", "elementos": [{ "codigo": "1", "valor": "1" }, { "codigo": "4", "valor": "4" }, { "codigo": "5", "valor": "5" }] }
          ]
        }
        """;

        Assert.Equal(
            EvaluationCalculationMode.SinCalculo,
            EvaluationCalculationContractClassifier.Classify(partialInherenteJson, hasGovernedBindings: false).Mode);

        FormularioValidationResult valid = await _validador.ValidarRespuestasAsync(
            JsonSerializer.Serialize(new { frecuencia_inherente = "3", impacto_inherente = "4" }),
            partialInherenteJson);
        Assert.True(valid.Valido);

        FormularioValidationResult invalidCatalog = await _validador.ValidarRespuestasAsync(
            JsonSerializer.Serialize(new { frecuencia_inherente = "9", impacto_inherente = "4" }),
            partialInherenteJson);
        Assert.False(invalidCatalog.Valido);
    }

    [Fact]
    public void VD07_VD08_VD09_VD28_MotorCalculo_ResuelveDirectasYTransitivas_YRechazaFaltantesOCiclos()
    {
        // VD-07 y VD-08: dependencia directa (b = a * 2) y transitiva (c = b + 5)
        const string transitiveFormJson = """
        {
          "codigoFormulario": "VD08_TRANSITIVE",
          "secciones": [
            {
              "clave": "s1",
              "titulo": "Cálculos",
              "campos": [
                { "clave": "a", "etiqueta": "A", "tipo": "numero", "obligatorio": true },
                { "clave": "b", "etiqueta": "B", "tipo": "formula", "formula": "a * 2", "soloLectura": true },
                { "clave": "c", "etiqueta": "C", "tipo": "formula", "formula": "b + 5", "soloLectura": true }
              ]
            }
          ]
        }
        """;

        FormulaEvaluationResult ok = _engine.Evaluate(transitiveFormJson, JsonSerializer.Serialize(new { a = 4 }));
        Assert.True(ok.Success);
        Assert.Equal(8m, Convert.ToDecimal(ok.Values["b"]));
        Assert.Equal(13m, Convert.ToDecimal(ok.Values["c"]));

        // VD-09: dependencia faltante sin modo borrador -> no inventa 0 ni ignora silenciosamente
        FormulaEvaluationResult missing = _engine.Evaluate(transitiveFormJson, "{}", allowPendingDependencies: false);
        Assert.False(missing.Success);
        Assert.Contains(missing.Errors, e => e.Code == FormulaErrorCode.FORMULA_REFERENCE_UNKNOWN);

        // VD-28: dependencia circular -> rechazo controlado FORMULA_CYCLE
        const string cyclicFormJson = """
        {
          "codigoFormulario": "VD28_CYCLE",
          "secciones": [
            {
              "clave": "s1",
              "titulo": "Ciclo",
              "campos": [
                { "clave": "x", "etiqueta": "X", "tipo": "formula", "formula": "y + 1", "soloLectura": true },
                { "clave": "y", "etiqueta": "Y", "tipo": "formula", "formula": "x + 1", "soloLectura": true }
              ]
            }
          ]
        }
        """;

        FormulaEvaluationResult cycle = _engine.Evaluate(cyclicFormJson, "{}");
        Assert.False(cycle.Success);
        Assert.Contains(cycle.Errors, e => e.Code == FormulaErrorCode.FORMULA_CYCLE);
    }

    [Fact]
    public async Task VD10_VD12_VD13_VD24_CamposCondicionalesOcultosNoBloquean_YAlVolverseVisiblesSiSeExigen()
    {
        const string conditionalFormJson = """
        {
          "codigoFormulario": "VD12_COND",
          "secciones": [
            {
              "clave": "s1",
              "titulo": "Condicional",
              "campos": [
                { "clave": "requiere_justificacion", "etiqueta": "Requiere justificación", "tipo": "texto", "obligatorio": true },
                {
                  "clave": "justificacion_obligatoria",
                  "etiqueta": "Justificación",
                  "tipo": "texto",
                  "obligatorio": true,
                  "mostrarSi": { "campo": "requiere_justificacion", "operador": "igual", "valor": "SI" }
                },
                { "clave": "monto_estimado", "etiqueta": "Monto", "tipo": "numero", "obligatorio": false }
              ]
            }
          ],
          "catalogos": []
        }
        """;

        // VD-12: campo obligatorio oculto por condición ("NO" != "SI") -> NO debe exigir valor
        FormularioValidationResult hiddenOk = await _validador.ValidarRespuestasAsync(
            JsonSerializer.Serialize(new { requiere_justificacion = "NO" }),
            conditionalFormJson);
        Assert.True(hiddenOk.Valido);

        // VD-13 + VD-10: al cambiar condición a "SI", el campo se vuelve visible y SÍ se exige
        FormularioValidationResult visibleMissing = await _validador.ValidarRespuestasAsync(
            JsonSerializer.Serialize(new { requiere_justificacion = "SI" }),
            conditionalFormJson);
        Assert.False(visibleMissing.Valido);
        Assert.Contains(visibleMissing.Errores, e => e.Campo == "justificacion_obligatoria");

        // VD-13 positivo: cuando es visible y se completa -> válido
        FormularioValidationResult visibleFilled = await _validador.ValidarRespuestasAsync(
            JsonSerializer.Serialize(new { requiere_justificacion = "SI", justificacion_obligatoria = "Sustento técnico" }),
            conditionalFormJson);
        Assert.True(visibleFilled.Valido);

        // VD-24: entrada numérica inválida -> rechazo controlado
        FormularioValidationResult invalidNumeric = await _validador.ValidarRespuestasAsync(
            JsonSerializer.Serialize(new { requiere_justificacion = "NO", monto_estimado = "no-es-numero" }),
            conditionalFormJson);
        Assert.False(invalidNumeric.Valido);
        Assert.Contains(invalidNumeric.Errores, e => e.Campo == "monto_estimado");
    }

    [Fact]
    public async Task VD22_VD23_CamposControlesMitigacionNoPersistibles_NoExigenEntradasEscalaresNiCamposAjenos()
    {
        const string controlsAndMonitoringJson = """
        {
          "codigoFormulario": "VD22_LINKED",
          "secciones": [
            {
              "clave": "s1",
              "titulo": "Seguimiento",
              "campos": [
                { "clave": "controles_vinculados", "etiqueta": "Controles", "tipo": "controles-vinculados", "obligatorio": false, "persistirRespuesta": false },
                { "clave": "mitigacion_vinculada", "etiqueta": "Planes", "tipo": "mitigacion-vinculada", "obligatorio": false, "persistirRespuesta": false },
                { "clave": "observaciones_ugr", "etiqueta": "Observaciones UGR", "tipo": "texto-largo", "obligatorio": false }
              ]
            }
          ],
          "catalogos": []
        }
        """;

        Assert.Equal(
            EvaluationCalculationMode.SinCalculo,
            EvaluationCalculationContractClassifier.Classify(controlsAndMonitoringJson, hasGovernedBindings: false).Mode);

        FormularioValidationResult result = await _validador.ValidarRespuestasAsync(
            JsonSerializer.Serialize(new { observaciones_ugr = "Monitoreo sin dependencias ajenas" }),
            controlsAndMonitoringJson);
        Assert.True(result.Valido);
    }
}
