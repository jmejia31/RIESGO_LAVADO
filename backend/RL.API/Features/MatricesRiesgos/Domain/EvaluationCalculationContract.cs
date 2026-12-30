using System.Text.Json;

namespace RL.API.Features.MatricesRiesgos.Domain;

public enum EvaluationCalculationMode
{
    SinCalculo,
    InstitucionalLegacy,
    InlineDsl,
    Gobernado,
    Inconsistente
}

public sealed record EvaluationCalculationClassification(
    EvaluationCalculationMode Mode,
    string? ErrorMessage = null);

/// <summary>
/// Clasifica de forma determinista y fail-closed el contrato de cálculo de una versión de formulario
/// a partir de su VER_JSON y de la presencia de vinculaciones gobernadas, sin inferir por nombre de familia.
/// </summary>
public static class EvaluationCalculationContractClassifier
{
    private static readonly string[] GovernedDeclarationProperties =
    [
        "formulaUsages",
        "formula_usages",
        "calculationBindings",
        "calculation_bindings"
    ];

    private static readonly string[] InlineFormulaCollectionProperties =
    [
        "formulas",
        "calculos"
    ];

    public static EvaluationCalculationClassification Classify(
        string? definitionJson,
        bool hasGovernedBindings,
        string? answersJson = null)
    {
        if (string.IsNullOrWhiteSpace(definitionJson))
        {
            return new EvaluationCalculationClassification(
                EvaluationCalculationMode.Inconsistente,
                "La definición del formulario está vacía.");
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(definitionJson);
        }
        catch (JsonException)
        {
            return new EvaluationCalculationClassification(
                EvaluationCalculationMode.Inconsistente,
                "La definición del formulario no contiene un JSON válido.");
        }

        using (document)
        {
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return new EvaluationCalculationClassification(
                    EvaluationCalculationMode.Inconsistente,
                    "La definición del formulario debe ser un objeto JSON.");
            }

            JsonElement definitionRoot = root;
            if (TryGetPropertyIgnoreCase(root, "definicionFormulario", out JsonElement nested))
            {
                if (nested.ValueKind != JsonValueKind.Object)
                {
                    return new EvaluationCalculationClassification(
                        EvaluationCalculationMode.Inconsistente,
                        "La propiedad definicionFormulario debe ser un objeto JSON.");
                }
                definitionRoot = nested;
            }

            if (hasGovernedBindings || HasGovernedDeclarations(root) || HasGovernedDeclarations(definitionRoot))
            {
                return new EvaluationCalculationClassification(EvaluationCalculationMode.Gobernado);
            }

            if (HasMalformedRuleDeclaration(root, out string? ruleError)
                || HasMalformedRuleDeclaration(definitionRoot, out ruleError))
            {
                return new EvaluationCalculationClassification(
                    EvaluationCalculationMode.Inconsistente,
                    ruleError);
            }

            bool hasInlineFormula = false;
            bool hasBrokenFormulaField = false;
            bool hasFrecuenciaInherente = false;
            bool hasImpactoInherente = false;
            bool hasFrecuenciaResidual = false;
            bool hasImpactoResidual = false;
            int declaredFieldCount = 0;

            if (TryGetPropertyIgnoreCase(definitionRoot, "secciones", out JsonElement secciones)
                && secciones.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement seccion in secciones.EnumerateArray())
                {
                    if (seccion.ValueKind != JsonValueKind.Object) continue;
                    if (!TryGetPropertyIgnoreCase(seccion, "campos", out JsonElement campos)
                        || campos.ValueKind != JsonValueKind.Array) continue;

                    foreach (JsonElement campo in campos.EnumerateArray())
                    {
                        if (campo.ValueKind != JsonValueKind.Object) continue;
                        declaredFieldCount++;
                        string clave = ReadString(campo, "clave") ?? ReadString(campo, "key") ?? string.Empty;
                        string tipo = (ReadString(campo, "tipo") ?? ReadString(campo, "type") ?? string.Empty).Trim();

                        if (clave.Equals("frecuencia_inherente", StringComparison.OrdinalIgnoreCase))
                        {
                            hasFrecuenciaInherente = true;
                        }
                        else if (clave.Equals("impacto_inherente", StringComparison.OrdinalIgnoreCase))
                        {
                            hasImpactoInherente = true;
                        }
                        else if (clave.Equals("frecuencia_residual", StringComparison.OrdinalIgnoreCase))
                        {
                            hasFrecuenciaResidual = true;
                        }
                        else if (clave.Equals("impacto_residual", StringComparison.OrdinalIgnoreCase))
                        {
                            hasImpactoResidual = true;
                        }

                        bool isFormulaType = tipo.Equals("formula", StringComparison.OrdinalIgnoreCase)
                            || tipo.Equals("calculado", StringComparison.OrdinalIgnoreCase);
                        string? expression = ReadString(campo, "formula")
                            ?? ReadString(campo, "expresion")
                            ?? ReadString(campo, "expression");
                        bool hasCentralRef = !string.IsNullOrWhiteSpace(ReadString(campo, "formulaId"))
                            || !string.IsNullOrWhiteSpace(ReadString(campo, "formulaCodigo"))
                            || !string.IsNullOrWhiteSpace(ReadString(campo, "formulaVersionId"));

                        if (hasCentralRef)
                        {
                            return new EvaluationCalculationClassification(
                                EvaluationCalculationMode.Inconsistente,
                                $"El campo calculado '{clave}' declara una fórmula central sin vinculación gobernada válida.");
                        }

                        if (!string.IsNullOrWhiteSpace(expression))
                        {
                            hasInlineFormula = true;
                        }
                        else if (isFormulaType)
                        {
                            hasBrokenFormulaField = true;
                        }
                    }
                }
            }

            if (HasTopLevelInlineFormulas(root, out bool malformedTopLevel)
                || HasTopLevelInlineFormulas(definitionRoot, out malformedTopLevel))
            {
                if (malformedTopLevel)
                {
                    return new EvaluationCalculationClassification(
                        EvaluationCalculationMode.Inconsistente,
                        "La sección de fórmulas del formulario contiene una declaración inválida.");
                }
                hasInlineFormula = true;
            }

            if (hasBrokenFormulaField)
            {
                return new EvaluationCalculationClassification(
                    EvaluationCalculationMode.Inconsistente,
                    "El formulario declara un campo de tipo fórmula sin expresión ni vinculación gobernada.");
            }

            if (hasInlineFormula)
            {
                return new EvaluationCalculationClassification(EvaluationCalculationMode.InlineDsl);
            }

            if ((hasFrecuenciaInherente && hasImpactoInherente && hasFrecuenciaResidual && hasImpactoResidual)
                || declaredFieldCount == 0)
            {
                return new EvaluationCalculationClassification(EvaluationCalculationMode.InstitucionalLegacy);
            }

            return new EvaluationCalculationClassification(EvaluationCalculationMode.SinCalculo);
        }
    }

    private static bool HasGovernedDeclarations(JsonElement root)
    {
        foreach (string propertyName in GovernedDeclarationProperties)
        {
            if (TryGetPropertyIgnoreCase(root, propertyName, out JsonElement element)
                && element.ValueKind == JsonValueKind.Array
                && element.GetArrayLength() > 0)
            {
                return true;
            }
        }
        return false;
    }

    private static bool HasTopLevelInlineFormulas(JsonElement root, out bool malformed)
    {
        malformed = false;
        foreach (string propertyName in InlineFormulaCollectionProperties)
        {
            if (!TryGetPropertyIgnoreCase(root, propertyName, out JsonElement element)) continue;
            if (element.ValueKind == JsonValueKind.Null) continue;
            if (element.ValueKind == JsonValueKind.Array)
            {
                if (element.GetArrayLength() == 0) continue;
                foreach (JsonElement item in element.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object)
                    {
                        malformed = true;
                        return true;
                    }
                    string? expr = ReadString(item, "formula")
                        ?? ReadString(item, "expresion")
                        ?? ReadString(item, "expression");
                    if (string.IsNullOrWhiteSpace(expr))
                    {
                        malformed = true;
                        return true;
                    }
                }
                return true;
            }
            if (element.ValueKind == JsonValueKind.Object)
            {
                int count = 0;
                foreach (JsonProperty prop in element.EnumerateObject())
                {
                    count++;
                    if (prop.Value.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(prop.Value.GetString()))
                    {
                        malformed = true;
                        return true;
                    }
                }
                if (count > 0) return true;
            }
        }
        return false;
    }

    private static bool HasMalformedRuleDeclaration(JsonElement root, out string? error)
    {
        error = null;
        foreach (string propertyName in new[] { "reglaCalculo", "regla_calculo" })
        {
            if (!TryGetPropertyIgnoreCase(root, propertyName, out JsonElement regla)) continue;
            if (regla.ValueKind == JsonValueKind.Null) continue;
            if (regla.ValueKind != JsonValueKind.Object)
            {
                error = "La declaración de regla de cálculo debe ser un objeto JSON válido.";
                return true;
            }
            string? codigo = ReadString(regla, "codigo") ?? ReadString(regla, "regCodigo");
            string? version = ReadString(regla, "version") ?? ReadString(regla, "regVersion");
            bool hasCodigo = !string.IsNullOrWhiteSpace(codigo);
            bool hasVersion = !string.IsNullOrWhiteSpace(version);
            if (hasCodigo != hasVersion)
            {
                error = "La declaración de regla de cálculo debe especificar tanto código como versión.";
                return true;
            }
        }
        return false;
    }

    private static bool TryGetPropertyIgnoreCase(JsonElement element, string propertyName, out JsonElement value)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonProperty property in element.EnumerateObject())
            {
                if (property.Name.Equals(propertyName, StringComparison.OrdinalIgnoreCase))
                {
                    value = property.Value;
                    return true;
                }
            }
        }
        value = default;
        return false;
    }

    private static string? ReadString(JsonElement element, string propertyName)
    {
        if (!TryGetPropertyIgnoreCase(element, propertyName, out JsonElement value)) return null;
        return value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    }
}
